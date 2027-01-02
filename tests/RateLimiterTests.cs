using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Poe2TradeSearch.Tests
{
    public class RateLimiterTests
    {
        private static readonly DateTime Start = new DateTime(2027, 1, 2, 12, 0, 0, DateTimeKind.Utc);
        private const string SearchRules = "5:10:60,15:60:300,30:300:1800,300:21600:3600", FetchRules = "12:4:10,16:12:300,50:300:300,1000:21600:1800";

        // 규칙대로 세는 거래소. 넘으면 시험을 실패시킨다.
        private sealed class Server
        {
            private readonly int[][] mRules;
            private readonly string mText;
            internal readonly List<double> Times = new List<double>();
            internal Server(string rules) { mText = rules; mRules = rules.Split(',').Select(r => r.Split(':').Select(int.Parse).ToArray()).ToArray(); }

            internal string Receive(double time)
            {
                Times.Add(time);
                return string.Join(",", mRules.Select(r =>
                {
                    int count = Times.Count(t => t > time - r[1]);
                    Assert.True(count <= r[0], time + "초에 " + mText + " 중 " + r[1] + "초 한도를 넘음");
                    return count + ":" + r[1] + ":0";
                }));
            }
        }

        private static double Wait(RateLimiter limiter, string policy, ref double time)
        {
            double total = 0, wait;
            while ((wait = limiter.TryAcquire(policy, Start.AddSeconds(time))) > 0) { time += wait + 0.01; total += wait; }
            return total;
        }

        // 사용자가 think초마다 검색(매물 2묶음)한다. browserEvery번마다 브라우저로도 한 번 찾는다. (검색 시각, 가장 긴 대기)
        private static KeyValuePair<List<double>, double> Run(double think, double seconds, int browserEvery = 0, int restartEvery = 0)
        {
            RateLimiter limiter = new RateLimiter();
            Server search = new Server(SearchRules), fetch = new Server(FetchRules);
            Random random = new Random(1);
            double time = 0, longest = 0;
            List<double> times = new List<double>();
            for (int n = 1; time < seconds; n++)
            {
                longest = Math.Max(longest, Wait(limiter, RateLimiter.Search, ref time));
                times.Add(time);
                time += random.NextDouble() * 0.8; // 거래소까지 가는 시간이 들쭉날쭉하다
                limiter.Update(RateLimiter.Search, SearchRules, search.Receive(time), null, false, Start.AddSeconds(time));
                for (int page = 0; page < 2; page++)
                {
                    longest = Math.Max(longest, Wait(limiter, RateLimiter.Fetch, ref time));
                    time += random.NextDouble() * 0.8;
                    limiter.Update(RateLimiter.Fetch, FetchRules, fetch.Receive(time), null, false, Start.AddSeconds(time));
                }
                if (browserEvery > 0 && n % browserEvery == 0) search.Receive(time);
                if (restartEvery > 0 && n % restartEvery == 0)
                {
                    string saved = limiter.Save();
                    limiter = new RateLimiter();
                    limiter.Load(saved, Start.AddSeconds(time));
                }
                time += think;
            }
            return new KeyValuePair<List<double>, double>(times, longest);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(3)]
        [InlineData(5)]
        [InlineData(8)]
        [InlineData(10)]
        [InlineData(15)]
        public void 일곱_시간_내내_검색해도_한도를_넘지_않는다(double think) { Run(think, 7 * 3600); }

        [Theory]
        [InlineData(0)]
        [InlineData(3)]
        [InlineData(5)]
        [InlineData(10)]
        public void 몰아서_검색해도_오래_멈추지_않는다(double think)
        {
            KeyValuePair<List<double>, double> run = Run(think, 1800);
            Assert.True(run.Value < 40, "가장 긴 대기 " + run.Value);
            Assert.InRange(run.Key.Count(t => t < 300), 18, 30);
            Assert.InRange(run.Key.Count, 110, 180);

            // 6시간 한도를 거의 다 써도 몇 시간씩 멈추지 않고 몇 분에 한 번은 검색할 수 있다.
            KeyValuePair<List<double>, double> day = Run(think, 12 * 3600);
            Assert.True(day.Value < 12 * 60, "가장 긴 대기 " + day.Value);
        }

        [Fact]
        public void 드물게_검색하면_기다리지_않는다() { Assert.Equal(0, Run(30, 3600).Value); }

        [Fact]
        public void 브라우저로_함께_찾아도_한도를_넘지_않는다() { Run(3, 2 * 3600, 3); }

        [Fact]
        public void 프로그램을_다시_켜도_횟수를_이어_센다() { Run(3, 3600, 0, 7); }

        [Fact]
        public void 차단되면_모든_요청을_멈추고_다시_켜도_기억한다()
        {
            RateLimiter limiter = new RateLimiter();
            limiter.Update(RateLimiter.Search, SearchRules, "6:10:60,6:60:0,6:300:0,6:21600:0", "600", true, Start);
            Assert.Equal(601, limiter.BlockedSeconds(Start));
            Assert.Equal(601, limiter.TryAcquire(RateLimiter.Fetch, Start));

            RateLimiter restarted = new RateLimiter();
            restarted.Load(limiter.Save(), Start.AddSeconds(100));
            Assert.Equal(501, restarted.BlockedSeconds(Start.AddSeconds(100)));
            Assert.Equal(0, restarted.TryAcquire(RateLimiter.Fetch, Start.AddSeconds(602)));
        }

        [Fact]
        public void 차단_시간을_모르면_1분을_쉰다()
        {
            RateLimiter limiter = new RateLimiter();
            limiter.Update(null, null, null, null, true, Start);
            Assert.Equal(61, limiter.BlockedSeconds(Start));
        }

        [Fact]
        public void 깨진_기록과_미래_시각은_무시한다()
        {
            RateLimiter limiter = new RateLimiter();
            string future = Start.AddDays(30).Ticks.ToString();
            limiter.Load("쓰레기\n\t\t\t\n" + RateLimiter.Search + "\t" + future + "\tabc\t" + string.Join(",", Enumerable.Repeat(future, 40)) + ",x,-5\n", Start);
            Assert.Equal(0, limiter.TryAcquire(RateLimiter.Search, Start));
        }

        [Theory]
        [InlineData(7.2, "8초")]
        [InlineData(119.5, "120초")]
        [InlineData(601, "11분")]
        public void 남은_시간을_읽기_쉽게_쓴다(double seconds, string expected) { Assert.Equal(expected, RateLimiter.Describe(seconds)); }
    }
}
