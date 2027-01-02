using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Poe2TradeSearch
{
    /// <summary>
    /// 거래소 요청 횟수 제한을 넘지 않게 보낼 시각을 정한다. 보낸 시각을 모두 기억해 "최근 P초에 몇 번"을 직접 센다.
    /// 규칙과 상태는 응답 헤더로 온다: "최대요청:기간초:차단초", "현재요청:기간초:차단남은초".
    /// </summary>
    internal sealed class RateLimiter
    {
        internal const string Search = "trade-search-request-limit", Fetch = "trade-fetch-request-limit";

        private const double PadSeconds = 1;        // 거래소와 시각이 어긋나는 만큼의 여유
        private const int LongPeriodSeconds = 600;  // 이보다 긴 기간(6시간)은 거의 다 썼을 때만 늦춘다

        private sealed class Rule { internal int Max, Period; }

        private sealed class Policy
        {
            internal DateTime BlockedUntil = DateTime.MinValue;
            internal string RuleText = "";
            internal List<Rule> Rules = new List<Rule>();          // 기간이 짧은 것부터
            internal readonly List<DateTime> Sent = new List<DateTime>(); // 오래된 것부터
        }

        private readonly object mLock = new object();
        private readonly Dictionary<string, Policy> mPolicies = new Dictionary<string, Policy>();

        internal RateLimiter()
        {
            // 첫 응답을 받기 전에 쓸 규칙 (2027-01-02 확인)
            SetRules(Get(Search), "5:10:60,15:60:300,30:300:1800,300:21600:3600");
            SetRules(Get(Fetch), "12:4:10,16:12:300,50:300:300,1000:21600:1800");
        }

        /// <summary>지금 보내도 되면 보낸 것으로 기록하고 0을, 아니면 기다릴 초를 돌려준다.</summary>
        internal double TryAcquire(string policyName, DateTime now)
        {
            lock (mLock)
            {
                Policy policy = Get(policyName);
                Prune(policy, now);

                double wait = (BlockedUntil() - now).TotalSeconds;
                foreach (Rule rule in policy.Rules) wait = Math.Max(wait, SecondsToWait(policy.Sent, rule, now));
                if (wait > 0) return wait;

                policy.Sent.Add(now);
                return 0;
            }
        }

        private static double SecondsToWait(List<DateTime> sent, Rule rule, DateTime now)
        {
            double period = rule.Period + PadSeconds;
            int first = sent.FindIndex(t => t > now.AddSeconds(-period));
            if (first < 0) return 0;

            int used = sent.Count - first, limit = SafeLimit(rule.Max);
            if (used >= limit) return (sent[sent.Count - limit].AddSeconds(period) - now).TotalSeconds;

            // 남은 횟수를 가장 오래된 요청이 빠질 때까지 나눠 쓴다. 한꺼번에 오래 멈추지 않게 하려는 것이다.
            if (rule.Period < 60) return 0;
            if (used < limit * (rule.Period > LongPeriodSeconds ? 0.9 : 0.5)) return 0;
            double gap = (sent[first].AddSeconds(period) - now).TotalSeconds / (limit - used);
            return (sent[sent.Count - 1].AddSeconds(gap) - now).TotalSeconds;
        }

        // 같은 IP의 브라우저가 함께 쓸 수 있으므로 한도를 다 채우지 않는다.
        private static int SafeLimit(int max) { return Math.Max(1, Math.Min(max - 1, (int)Math.Floor(max * 0.95))); }

        /// <summary>거래소가 막고 있으면 남은 초, 아니면 0.</summary>
        internal double BlockedSeconds(DateTime now)
        {
            lock (mLock) return Math.Max(0, (BlockedUntil() - now).TotalSeconds);
        }

        // 막힌 동안 다른 종류의 요청을 보내면 차단이 길어질 수 있어 함께 멈춘다.
        private DateTime BlockedUntil() { return mPolicies.Values.Max(p => p.BlockedUntil); }

        /// <summary>응답 헤더를 반영한다. retryAfter는 429 응답이 알려 준 초(없으면 null).</summary>
        internal void Update(string policyName, string ruleText, string stateText, string retryAfter, bool is429, DateTime now)
        {
            lock (mLock)
            {
                Policy policy = Get(policyName);
                Prune(policy, now);

                double blocked = 0;
                double.TryParse(retryAfter ?? "", NumberStyles.Any, CultureInfo.InvariantCulture, out blocked);
                if (!string.IsNullOrEmpty(ruleText)) SetRules(policy, ruleText);

                int shorter = 0;
                foreach (int[] state in Parse(stateText).OrderBy(s => s[1]))
                {
                    blocked = Math.Max(blocked, state[2]);
                    AddUnseen(policy, state[0], state[1], shorter, now);
                    shorter = state[1];
                }

                if (is429 && blocked <= 0) blocked = 60;
                if (blocked > 0)
                {
                    DateTime until = now.AddSeconds(blocked + PadSeconds);
                    if (until > policy.BlockedUntil) policy.BlockedUntil = until;
                }
            }
        }

        // 거래소가 센 횟수가 더 많으면(브라우저 등) 모자란 만큼 채운다. 언제 보낸 것인지 모르므로 늦게 빠지도록 최근으로 친다.
        private static void AddUnseen(Policy policy, int count, int period, int shorterPeriod, DateTime now)
        {
            int missing = count - policy.Sent.Count(t => t > now.AddSeconds(-period));
            if (missing <= 0) return;
            double newest = shorterPeriod == 0 ? 0 : Math.Min(shorterPeriod + PadSeconds, period - 1);
            for (int i = 0; i < missing; i++)
            {
                // 긴 기간은 고르게 나눈다. 모두 최근으로 치면 몇 시간을 기다리게 된다.
                double age = period > LongPeriodSeconds ? newest + (period - newest) * (i + 0.5) / missing : newest;
                policy.Sent.Add(now.AddSeconds(-age));
            }
            policy.Sent.Sort();
        }

        private Policy Get(string name)
        {
            if (string.IsNullOrEmpty(name)) name = "default";
            Policy policy;
            if (!mPolicies.TryGetValue(name, out policy)) mPolicies[name] = policy = new Policy();
            return policy;
        }

        private static void SetRules(Policy policy, string text)
        {
            if (policy.RuleText == text) return;
            List<Rule> rules = Parse(text).Where(r => r[0] > 0).Select(r => new Rule { Max = r[0], Period = r[1] }).OrderBy(r => r.Period).ToList();
            if (rules.Count == 0) return;
            policy.RuleText = text;
            policy.Rules = rules;
        }

        private static void Prune(Policy policy, DateTime now)
        {
            double longest = (policy.Rules.Count == 0 ? 0 : policy.Rules.Max(r => r.Period)) + PadSeconds;
            policy.Sent.RemoveAll(t => t > now || t <= now.AddSeconds(-longest)); // 미래 = PC 시계를 뒤로 돌린 경우
        }

        private static List<int[]> Parse(string text)
        {
            List<int[]> result = new List<int[]>();
            foreach (string part in (text ?? "").Split(','))
            {
                string[] items = part.Trim().Split(':');
                int a, b, c;
                if (items.Length >= 3 && int.TryParse(items[0], out a) && int.TryParse(items[1], out b) && int.TryParse(items[2], out c) && b > 0)
                    result.Add(new[] { a, b, c });
            }
            return result;
        }

        // ── 프로그램을 다시 켜도 이어 가도록 저장한다 ──

        internal string Save()
        {
            lock (mLock)
            {
                StringBuilder text = new StringBuilder();
                foreach (KeyValuePair<string, Policy> pair in mPolicies)
                    text.Append(pair.Key).Append('\t').Append(pair.Value.BlockedUntil.Ticks).Append('\t').Append(pair.Value.RuleText).Append('\t')
                        .Append(string.Join(",", pair.Value.Sent.Select(t => t.Ticks))).Append('\n');
                return text.ToString();
            }
        }

        /// <summary>저장한 기록을 읽는다. 잘못된 줄은 건너뛴다.</summary>
        internal void Load(string text, DateTime now)
        {
            lock (mLock)
            {
                foreach (string line in (text ?? "").Split('\n'))
                {
                    string[] parts = line.TrimEnd('\r').Split('\t');
                    DateTime blocked;
                    if (parts.Length != 4 || !TryReadTime(parts[1], out blocked)) continue;

                    Policy policy = Get(parts[0]);
                    SetRules(policy, parts[2]);
                    // 거래소의 차단은 길어야 몇 시간이다. 더 길면 PC 시계가 바뀐 것이다.
                    if (blocked < now.AddHours(6)) policy.BlockedUntil = blocked;
                    policy.Sent.Clear();
                    foreach (string item in parts[3].Split(','))
                    {
                        DateTime time;
                        if (TryReadTime(item, out time)) policy.Sent.Add(time);
                    }
                    policy.Sent.Sort();
                    Prune(policy, now);
                }
            }
        }

        private static bool TryReadTime(string text, out DateTime time)
        {
            long ticks;
            bool ok = long.TryParse(text, out ticks) && ticks >= 0 && ticks <= DateTime.MaxValue.Ticks;
            time = ok ? new DateTime(ticks, DateTimeKind.Utc) : DateTime.MinValue;
            return ok;
        }

        /// <summary>"8초", "12분"</summary>
        internal static string Describe(double seconds)
        {
            return seconds < 120 ? (int)Math.Ceiling(seconds) + "초" : (int)Math.Ceiling(seconds / 60) + "분";
        }
    }
}
