using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using System.Text.RegularExpressions;

namespace Poe2TradeSearch
{
    /// <summary>자동 체크 방식. 숫자는 설정 파일(auto_check_mode)에 저장된다.</summary>
    internal enum AutoCheckMode { Recommended = 0, Rarity = 1, Listed = 2 }

    /// <summary>옵션 줄의 종류. 화면에 보이는 순서이기도 하다.</summary>
    internal enum OptionKind { TotalDps, Final, Dps, Implicit, Prefix, Suffix, Other, Property, Empty }

    /// <summary>화면의 옵션 한 줄</summary>
    internal sealed class OptionRow
    {
        internal OptionKind Kind = OptionKind.Other;
        internal string FinalId = "";   // Kind가 Final이면 FinalStat의 id
        internal string Text = "";      // 게임에서 복사한 문구 (숫자가 있어도 된다)
        internal string ModText = "";   // 한 옵션이 여러 줄이면 모두 합친 문구
        internal int Tier;              // 1이 최고, 0 = 모름
        internal bool IsVariable;       // 값이 변하는 옵션 (굴림 범위가 표시됨)
        internal int TierCount;         // 전체 등급 수, 0 = 모름
        internal int ElementalCount;    // 원소 저항 총합에 몇 번 더해지는지 (모든 원소 저항은 3). 원소 저항이 아니면 0
        internal int ChaosCount;        // 카오스 저항 총합에 몇 번 더해지는지
        internal bool IsResistance { get { return ElementalCount + ChaosCount > 0; } }
    }

    /// <summary>체크할 조건 하나. 같은 옵션이 두 줄이거나 저항이 여러 줄이면 여러 줄을 묶는다.</summary>
    internal sealed class AutoCheckPick
    {
        internal readonly List<OptionRow> Rows = new List<OptionRow>();
        internal OptionKind Kind;
        internal bool IsElemental, IsChaos; // 저항 합계. "냉기 및 카오스 저항" 같은 줄은 양쪽에 모두 들어간다
        internal bool IsUnwanted;       // 찾는 사람이 거의 없는 옵션 (자료의 skip)
        internal bool IsResistance { get { return IsElemental || IsChaos; } }
        internal bool NeedsTotal { get { return IsResistance && Rows.Sum(r => r.ElementalCount + r.ChaosCount) > 1; } } // 합계로 찾아야 하는지
        internal int Score;             // 추천 순서: 단계(핵심 3, 보통 2, 보조 1)에 등급을 반영한 점수
        internal int Stage;
        internal double TierRatio = 0.5; // 등급 / 전체 등급 수. 작을수록 좋다
        internal double Chance = 1;     // 이 등급 이상이 붙을 확률
    }

    /// <summary>
    /// 장비를 복사했을 때 어떤 옵션을 먼저 체크할지 정한다. 접두어와 접미어는 서로 다른 칸에서 뽑히므로 따로 계산한다.
    /// 자료는 _POE_Data/AutoCheck.txt. 화면 코드를 쓰지 않으므로 tests/에서 그대로 검사한다.
    /// </summary>
    internal sealed class AutoCheck
    {
        // 최종 수치에 이미 들어 있는 옵션. 그 수치를 체크하면 따로 체크하지 않는다.
        private static readonly Dictionary<string, string[]> sCovered = new Dictionary<string, string[]>()
        {
            { "dps", new[] { "물리 피해 #% 증가", "물리 피해 #~# 추가", "화염 피해 #~# 추가", "냉기 피해 #~# 추가", "번개 피해 #~# 추가", "카오스 피해 #~# 추가", "공격 속도 #% 증가" } },
            { FinalStat.Armour, new[] { "방어도 #", "방어도 및 회피 #", "방어도 #% 증가", "방어도 및 회피 #% 증가", "방어도 및 에너지 보호막 #% 증가", "방어도, 회피, 에너지 보호막 #% 증가" } },
            { FinalStat.Evasion, new[] { "회피 #", "방어도 및 회피 #", "회피 #% 증가", "방어도 및 회피 #% 증가", "회피 및 에너지 보호막 #% 증가", "방어도, 회피, 에너지 보호막 #% 증가" } },
            { FinalStat.EnergyShield, new[] { "에너지 보호막 최대치 #", "에너지 보호막 #% 증가", "방어도 및 에너지 보호막 #% 증가", "회피 및 에너지 보호막 #% 증가", "방어도, 회피, 에너지 보호막 #% 증가" } },
            { FinalStat.Block, new[] { "막기 확률 #% 증가" } },
            { FinalStat.Critical, new[] { "치명타 확률 #% 증가", "치명타 확률 #%" } },
            { FinalStat.Spirit, new[] { "정신력 #% 증가", "정신력 #" } }
        };
        private readonly Dictionary<string, HashSet<string>> mCovered = new Dictionary<string, HashSet<string>>();

        private sealed class Option
        {
            internal bool IsSuffix;
            internal double[] Chances; // [등급-1] = 그 등급 이상이 붙을 확률
        }

        private sealed class Group
        {
            internal bool UseDps;
            internal Dictionary<string, int> Stages = new Dictionary<string, int>();
            internal HashSet<string> Skip = new HashSet<string>();
        }

        private sealed class ItemClass
        {
            internal Group Group;
            internal List<Dictionary<string, List<Option>>> Pools;
        }

        private readonly Dictionary<string, ItemClass> mClasses = new Dictionary<string, ItemClass>();

        /// <summary>language: 0 = 한국어, 1 = 영어</summary>
        internal AutoCheck(AutoCheckData data, int language)
        {
            string[] texts = data.Texts.Select(t => t[language]).ToArray();
            string[] keys = texts.Select(KeyOf).ToArray();

            foreach (KeyValuePair<string, string[]> covered in sCovered)
                mCovered[covered.Key] = new HashSet<string>(keys.Where((k, i) => covered.Value.Contains(data.Texts[i][0])));

            Dictionary<string, Group> groups = new Dictionary<string, Group>();
            foreach (AutoCheckData.GroupData g in data.Groups)
            {
                Group group = new Group { UseDps = g.Dps };
                foreach (int i in g.Minor) group.Stages[keys[i]] = 1;
                foreach (int i in g.Normal) group.Stages[keys[i]] = 2;
                foreach (int i in g.Core) group.Stages[keys[i]] = 3;
                foreach (int i in g.Skip) group.Skip.Add(keys[i]);
                groups[g.Id] = group;
            }

            Dictionary<string, Dictionary<string, List<Option>>> pools = new Dictionary<string, Dictionary<string, List<Option>>>();
            foreach (AutoCheckData.PoolData p in data.Pools)
            {
                Dictionary<string, List<Option>> pool = new Dictionary<string, List<Option>>();
                foreach (AutoCheckData.ModData m in p.Mods)
                {
                    double total = m.IsSuffix ? p.Suffix : p.Prefix, sum = 0;
                    if (!pool.TryGetValue(keys[m.Text], out List<Option> options)) pool[keys[m.Text]] = options = new List<Option>();
                    options.Add(new Option { IsSuffix = m.IsSuffix, Chances = m.Weights.Select(w => (sum += w) / total).ToArray() });
                }
                pools[p.Id] = pool;
            }

            foreach (AutoCheckData.ClassData c in data.Classes)
                mClasses[c.Id] = new ItemClass { Group = groups[c.Group], Pools = c.Pools.Select(id => pools[id]).ToList() };
        }

        internal bool Knows(string itemClass) { return itemClass != null && mClasses.ContainsKey(itemClass); }

        /// <summary>문구를 비교용으로 바꾼다. 여러 줄은 순서와 무관하게 비교한다.</summary>
        internal static string KeyOf(string text)
        {
            return string.Join("\n", (text ?? "").Replace("\r", "").Split('\n').Select(l => StatMatcher.FilterIndexKey(l)).OrderBy(l => l, StringComparer.Ordinal));
        }

        /// <summary>"{ 접두어 속성 부여 "이름" (등급: 2) — … }" → 접두어/접미어. 둘 다 아니면 Other.</summary>
        internal static OptionKind AffixOf(string header)
        {
            string text = Regex.Replace(header ?? "", "\"[^\"]*\"", ""); // 옵션 이름에 든 낱말은 보지 않는다
            if (text.Contains("접두어") || text.Contains("Prefix")) return OptionKind.Prefix;
            if (text.Contains("접미어") || text.Contains("Suffix")) return OptionKind.Suffix;
            return OptionKind.Other;
        }

        /// <summary>
        /// 체크할 조건을 먼저 체크할 순서로 모두 돌려준다. 접두어·접미어를 모르던 줄과 전체 등급 수도 자료로 채운다.
        /// </summary>
        internal List<AutoCheckPick> Rank(IList<OptionRow> rows, string itemClass, AutoCheckMode mode)
        {
            List<AutoCheckPick> picks = new List<AutoCheckPick>();
            if (!Knows(itemClass)) return picks;
            ItemClass cls = mClasses[itemClass];

            List<OptionRow> mods = rows.Where(r => r.Kind == OptionKind.Prefix || r.Kind == OptionKind.Suffix || r.Kind == OptionKind.Other).ToList();
            // 같은 종류라도 힘·민첩·지능 계열마다 붙는 옵션이 다르다 → 이 아이템의 옵션이 가장 많이 있는 계열을 쓴다.
            List<int> found = cls.Pools.Select(p => mods.Count(r => FindOption(p, r) != null)).ToList();
            List<Dictionary<string, List<Option>>> pools = cls.Pools.Where((p, i) => found[i] == found.Max()).ToList();

            // 공격 무기의 가격은 피해 옵션 하나하나보다 총 DPS가 정한다.
            OptionRow dps = cls.Group.UseDps ? rows.FirstOrDefault(r => r.Kind == OptionKind.TotalDps) : null;
            List<OptionRow> finals = rows.Where(r => r.Kind == OptionKind.Final).ToList();

            Dictionary<string, AutoCheckPick> byKey = new Dictionary<string, AutoCheckPick>();
            foreach (OptionRow row in mods)
            {
                string key = KeyOf(row.Text);
                List<Option> options = pools.Select(p => FindOption(p, row)).Where(o => o != null).ToList();
                if (options.Count > 0)
                {
                    if (row.Kind == OptionKind.Other && options.All(o => o.IsSuffix == options[0].IsSuffix))
                        row.Kind = options[0].IsSuffix ? OptionKind.Suffix : OptionKind.Prefix;
                    if (row.Tier > 0 && options.All(o => o.Chances.Length == options[0].Chances.Length) && row.Tier <= options[0].Chances.Length)
                        row.TierCount = options[0].Chances.Length;
                }

                int stage;
                if (!cls.Group.Stages.TryGetValue(key, out stage)) stage = row.IsResistance ? 2 : 0;
                if (dps != null && mCovered["dps"].Contains(key)) continue;
                OptionRow final = finals.Find(f => mCovered[f.FinalId].Contains(key));
                if (final != null && !IsOptional(final)) continue;

                OptionRow picked = row;
                int score = stage;
                if (row.TierCount >= 3)
                    score += row.Tier * 3 <= row.TierCount ? 1 : row.Tier * 3 > row.TierCount * 2 ? -1 : 0;
                double chance = options.Count == 0 ? 1 : options.Max(o => o.Chances[row.Tier > 0 && row.Tier <= o.Chances.Length ? row.Tier - 1 : o.Chances.Length - 1]);
                double ratio = row.TierCount >= 3 ? (double)row.Tier / row.TierCount : 0.5;

                if (final != null)
                {
                    // 치명타 확률·막기 확률은 옵션이 붙었을 때만 그 옵션 대신 최종 수치로 찾는다.
                    key = "#" + final.FinalId;
                    picked = final;
                }
                foreach (string group in row.IsResistance ? new[] { "#elemental", "#chaos" } : new[] { key })
                {
                    if (group == "#elemental" && row.ElementalCount == 0 || group == "#chaos" && row.ChaosCount == 0) continue;
                    AutoCheckPick pick;
                    if (!byKey.TryGetValue(group, out pick))
                    {
                        byKey[group] = pick = new AutoCheckPick { Kind = row.Kind, IsElemental = group == "#elemental", IsChaos = group == "#chaos",
                            IsUnwanted = stage == 0 && cls.Group.Skip.Contains(key), Stage = stage, Score = score, TierRatio = ratio, Chance = chance };
                        picks.Add(pick);
                    }
                    if (!pick.Rows.Contains(picked)) pick.Rows.Add(picked);
                    pick.Score = Math.Max(pick.Score, score);
                    pick.TierRatio = Math.Min(pick.TierRatio, ratio);
                    pick.Chance = Math.Min(pick.Chance, chance);
                }
            }

            // 저항은 종류별 등급보다 합계가 중요하다 → 두 가지 이상이면 한 단계 올린다. 카오스 저항은 항상 원소 저항보다 앞에 둔다.
            foreach (AutoCheckPick pick in picks.Where(p => p.IsResistance))
            {
                pick.Stage = pick.IsChaos ? 3 : 2;
                pick.Score = pick.IsChaos || pick.NeedsTotal ? 3 : 2;
                pick.TierRatio = 0.5;
            }

            // 찾는 사람이 거의 없는 옵션은 드물어도 맨 뒤에 둔다. 거래소 한도를 넘으면 뒤에서부터 빠진다.
            IEnumerable<AutoCheckPick> sorted = mode == AutoCheckMode.Rarity
                ? picks.OrderBy(p => p.IsUnwanted).ThenBy(p => p.Chance).ThenByDescending(p => p.Score)
                : picks.OrderBy(p => p.IsUnwanted).ThenBy(p => p.Stage == 0).ThenByDescending(p => p.Score).ThenByDescending(p => p.Stage).ThenBy(p => p.TierRatio).ThenBy(p => p.Chance);
            List<AutoCheckPick> result = sorted.ToList();

            List<OptionRow> first = finals.FindAll(f => !IsOptional(f));
            if (dps != null) first.Insert(0, dps);
            for (int i = 0; i < first.Count; i++)
            {
                AutoCheckPick pick = new AutoCheckPick { Kind = OptionKind.Prefix, Stage = 3, Score = 3 };
                pick.Rows.Add(first[i]);
                result.Insert(i, pick);
            }
            return result;
        }

        /// <summary>
        /// 고유 아이템: 값이 변하는 옵션만 화면 순서대로 고른다. 고정 옵션은 같은 이름이면 똑같아 조건으로 쓸모가 없다.
        /// 최종 수치에 들어 있는 옵션은 그 수치로 대신한다.
        /// </summary>
        internal List<AutoCheckPick> PickVariable(IList<OptionRow> rows)
        {
            OptionRow dps = rows.FirstOrDefault(r => r.Kind == OptionKind.TotalDps);
            List<OptionRow> finals = rows.Where(r => r.Kind == OptionKind.Final).ToList();
            List<AutoCheckPick> first = new List<AutoCheckPick>(), rest = new List<AutoCheckPick>();
            Dictionary<string, AutoCheckPick> byKey = new Dictionary<string, AutoCheckPick>();

            Action<List<AutoCheckPick>, string, OptionRow> add = (list, group, row) =>
            {
                AutoCheckPick pick;
                if (!byKey.TryGetValue(group, out pick))
                {
                    byKey[group] = pick = new AutoCheckPick { Kind = row.Kind, IsElemental = group == "#elemental", IsChaos = group == "#chaos" };
                    list.Add(pick);
                }
                if (!pick.Rows.Contains(row)) pick.Rows.Add(row);
            };

            foreach (OptionRow row in rows)
            {
                if (!row.IsVariable || row.Kind != OptionKind.Prefix && row.Kind != OptionKind.Suffix && row.Kind != OptionKind.Other) continue;
                string key = KeyOf(row.Text);
                List<OptionRow> covering = finals.FindAll(f => mCovered[f.FinalId].Contains(key));
                if (dps != null && mCovered["dps"].Contains(key)) covering.Add(dps);

                foreach (OptionRow final in covering) add(first, "#" + final.Kind + final.FinalId, final);
                if (covering.Count > 0) continue;
                if (row.ElementalCount > 0) add(rest, "#elemental", row);
                if (row.ChaosCount > 0) add(rest, "#chaos", row);
                if (!row.IsResistance) add(rest, key, row);
            }
            return first.Concat(rest).ToList();
        }

        // 베이스에 늘 있는 수치라 옵션이 붙지 않았으면 조건으로 쓸 만하지 않은 것
        private static bool IsOptional(OptionRow final) { return final.FinalId == FinalStat.Critical || final.FinalId == FinalStat.Block; }

        /// <summary>
        /// 화면에 보일 순서. 종류별로 묶고, 묶음 안에서는 먼저 체크되는 줄을 위에 둔다(ranked가 비면 복사한 순서).
        /// max줄을 넘으면 없어도 되는 줄부터 뺀다.
        /// </summary>
        internal static List<OptionRow> Arrange(IList<OptionRow> rows, List<AutoCheckPick> ranked, int max)
        {
            Dictionary<OptionRow, int> rank = new Dictionary<OptionRow, int>();
            for (int i = 0; i < ranked.Count; i++)
                foreach (OptionRow row in ranked[i].Rows)
                    if (!rank.ContainsKey(row)) rank[row] = i; // 두 조건에 걸친 저항 줄은 앞선 쪽을 따른다

            Func<OptionRow, int> rankOf = r => rank.TryGetValue(r, out int at) ? at : int.MaxValue;
            List<OptionRow> result = rows.OrderBy(r => (int)r.Kind).ThenBy(rankOf).ToList(); // OrderBy는 같은 값의 순서를 지킨다

            // 덜 중요한 것부터. 옵션과 총 DPS는 마지막까지 남긴다.
            OptionKind[] removable = { OptionKind.Empty, OptionKind.Property, OptionKind.Dps };
            while (result.Count > max)
            {
                int at = -1;
                foreach (OptionKind kind in removable)
                    if (at < 0) at = result.FindLastIndex(r => r.Kind == kind);
                if (at < 0 && ranked.Count > 0) at = result.FindLastIndex(r => r.Kind != OptionKind.TotalDps && r.Kind != OptionKind.Final && !rank.ContainsKey(r));
                result.RemoveAt(at < 0 ? result.Count - 1 : at);
            }
            return result;
        }

        private static Option FindOption(Dictionary<string, List<Option>> pool, OptionRow row)
        {
            List<Option> options;
            if (row.ModText == "" || !pool.TryGetValue(KeyOf(row.ModText), out options))
                if (!pool.TryGetValue(KeyOf(row.Text), out options)) return null;
            if (row.Kind == OptionKind.Other) return options.Count == 1 ? options[0] : null;
            // 자료와 게임 표시가 어긋나도(패치 등) 한쪽에만 있는 옵션이면 그 등급 정보를 쓴다.
            return options.Find(o => o.IsSuffix == (row.Kind == OptionKind.Suffix)) ?? (options.Count == 1 ? options[0] : null);
        }
    }

    /// <summary>_POE_Data/AutoCheck.txt의 내용. texts는 [한국어, 영어]이고 나머지는 그 번호로 가리킨다.</summary>
    [DataContract]
    internal class AutoCheckData
    {
        [DataMember(Name = "texts")] internal string[][] Texts = null;
        [DataMember(Name = "groups")] internal GroupData[] Groups = null;
        [DataMember(Name = "classes")] internal ClassData[] Classes = null;
        [DataMember(Name = "pools")] internal PoolData[] Pools = null;

        [DataContract]
        internal class GroupData
        {
            [DataMember(Name = "id")] internal string Id = null;
            [DataMember(Name = "dps")] internal bool Dps = false;
            [DataMember(Name = "core")] internal int[] Core = null;
            [DataMember(Name = "normal")] internal int[] Normal = null;
            [DataMember(Name = "minor")] internal int[] Minor = null;
            [DataMember(Name = "skip")] internal int[] Skip = null;
        }

        [DataContract]
        internal class ClassData
        {
            [DataMember(Name = "id")] internal string Id = null;       // 거래소 종류 (예: armour.boots)
            [DataMember(Name = "group")] internal string Group = null;
            [DataMember(Name = "pools")] internal string[] Pools = null;
        }

        [DataContract]
        internal class PoolData
        {
            [DataMember(Name = "id")] internal string Id = null;
            [DataMember(Name = "prefix")] internal double Prefix = 0;  // 접두어 가중치의 합
            [DataMember(Name = "suffix")] internal double Suffix = 0;
            [DataMember(Name = "mods")] internal ModData[] Mods = null;
        }

        [DataContract]
        internal class ModData
        {
            [DataMember(Name = "t")] internal int Text = 0;
            [DataMember(Name = "s")] internal bool IsSuffix = false;
            [DataMember(Name = "w")] internal double[] Weights = null; // 1등급부터
        }
    }
}
