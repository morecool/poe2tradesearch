using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.Serialization.Json;
using Xunit;

namespace Poe2TradeSearch.Tests
{
    public class StatMatcherTests
    {
        private static readonly PoeData sFilters = LoadFilters();
        private static readonly StatMatcher sKorean = new StatMatcher(sFilters);

        private static string DataPath(string name)
        {
            return Path.Combine(AppContext.BaseDirectory, "Data", name);
        }

        private static PoeData LoadFilters()
        {
            using (FileStream file = File.OpenRead(DataPath("FiltersKO.json.gz")))
            using (GZipStream gzip = new GZipStream(file, CompressionMode.Decompress))
                return (PoeData)new DataContractJsonSerializer(typeof(PoeData)).ReadObject(gzip);
        }

        public static IEnumerable<object[]> TradeStats()
        {
            return File.ReadAllLines(DataPath("trade_stats.tsv")).Where(l => l != "" && !l.StartsWith("#"))
                .Select(l => l.Split('\t')).Select(c => new object[] { c[0], c[1] == "1", c[2], c[3], c[4], c.Length > 5 });
        }

        // 거래소 매물의 옵션 문구를 넣었을 때, 거래소가 알려 준 ID로 검색되어야 한다.
        [Theory]
        [MemberData(nameof(TradeStats))]
        public void 거래소_정답과_같은_옵션을_찾는다(string category, bool isQuiver, string kind, string line, string statId, bool knownIssue)
        {
            string[] found = SearchedIds(sKorean.Find(line.Replace("\\n", "\n"), category, isQuiver));
            bool correct = found.Contains(statId.Split('.').Last());
            if (knownIssue)
                Assert.False(correct, "알려진 문제가 해결됐습니다. trade_stats.tsv에서 표시를 지우세요: " + line);
            else
                Assert.True(correct, "[" + category + "/" + kind + "] " + line + " → " + (found.Length == 0 ? "찾지 못함" : string.Join(", ", found)) + " (정답 " + statId + ")");
        }

        [Theory]
        [InlineData("플라스크 충전 소모량 25% 감소", "stat_644456512", 25)] // 거래소에 "감소"로 있는 옵션
        [InlineData("능력치 요구사항 35% 감소", "stat_3639275092", -35)]    // "증가"의 음수로만 있는 옵션
        public void 감소_옵션의_부호가_맞는다(string line, string statId, double min)
        {
            StatMatch match = sKorean.Find(line, "armour", false);
            Assert.EndsWith(statId, match.Entry.Id);
            Assert.Equal(min, match.Min);
        }

        [Theory]
        [InlineData("정신력 45(39-50)% 증가", "정신력 39% 증가")]
        [InlineData("냉기 저항 +20%(18-24%)", "냉기 저항 +18%")]
        [InlineData("플라스크 충전 소모량 24(25-23)% 감소", "플라스크 충전 소모량 23% 감소")]
        [InlineData("능력치 요구사항 35% 감소", "능력치 요구사항 35% 감소")]
        public void 최저값으로_바꾼다(string line, string expected)
        {
            Assert.Equal(expected, sKorean.ToLowestRoll(line));
        }

        // 같은 문구가 무기용과 캐릭터 전체용으로 나뉜다. 주얼은 전체용이어야 한다.
        [Theory]
        [InlineData("weapon", "stat_210067635")]
        [InlineData("jewel", "stat_681332047")]
        public void 공격_속도는_부위에_맞게_고른다(string category, string statId)
        {
            Assert.EndsWith(statId, sKorean.Find("공격 속도 10% 증가", category, false).Entry.Id);
        }

        // 묶음 검색은 점수가 비싸다. 그 종류의 아이템에 매물이 없는 ID는 빼고 보낸다 (2027-01-01 전수 조회).
        [Theory]
        [InlineData("치명타 확률 #% 증가", "weapon.twosword", "stat_2375316951")]
        [InlineData("치명타 확률 #% 증가", "accessory.ring", "stat_587431675")]
        [InlineData("치명타 확률 #% 증가", "jewel", "stat_2375316951 stat_587431675")]
        [InlineData("물리 공격 피해의 #%를 마나로 흡수", "weapon.twosword", "stat_669069897")]
        [InlineData("물리 공격 피해의 #%를 마나로 흡수", "armour.gloves", "stat_707457662")]
        [InlineData("물리 공격 피해의 #%를 마나로 흡수", "armour.quiver", "stat_669069897")]
        [InlineData("물리 공격 피해의 #%를 생명력으로 흡수", "weapon.bow", "stat_55876295")]
        [InlineData("물리 공격 피해의 #%를 생명력으로 흡수", "armour.gloves", "stat_2557965901")]
        [InlineData("정신력 #", "accessory.amulet", "stat_3981240776")]
        [InlineData("정신력 #% 증가", "weapon.sceptre", "stat_3984865854")]
        [InlineData("정신력 #% 증가", "accessory.amulet", "stat_1416406066")]
        [InlineData("모든 능력치 #", "accessory.amulet", "stat_1379411836")]
        [InlineData("모든 능력치 #", "weapon.twosword", "stat_1379411836 stat_2897413282")]
        [InlineData("주문 피해 #% 증폭", "weapon.wand", "stat_586295982")]
        [InlineData("주문 피해 #% 증폭", "weapon.staff", "stat_2886964002 stat_586295982")]
        [InlineData("주문 피해 #% 증폭", "armour.helmet", "stat_3217704906")]
        public void 종류에_없는_ID는_묶음에서_뺀다(string text, string category, string expected)
        {
            DataEntrie[] entries = sFilters.Result.First(r => r.Entries.Any(e => e.Type == "explicit")).Entries;
            DataEntrie[] twins = entries.Where(e => e.Text == text).GroupBy(e => e.Id).Select(g => g.First()).ToArray();
            Assert.True(twins.Length > 1);
            string[] sent = StatMatcher.RemoveAbsentStats(twins, category).Select(e => e.Id.Split('.').Last()).OrderBy(x => x, System.StringComparer.Ordinal).ToArray();
            Assert.Equal(expected, string.Join(" ", sent));
        }

        // 표가 낡아 모두 빠지게 되면 원래 묶음을 그대로 쓴다.
        [Fact]
        public void 모두_빠지면_묶음을_그대로_쓴다()
        {
            DataEntrie[] only = { new DataEntrie { Id = "explicit.stat_2704225257", Text = "정신력 #", Type = "explicit" } };
            Assert.Same(only, StatMatcher.RemoveAbsentStats(only, "armour.chest"));
        }

        // 앱은 문구가 같은 stat을 묶어서 "하나 이상 일치"로 검색한다(CreateJson). 묶인 ID까지 모두 돌려준다.
        private static string[] SearchedIds(StatMatch match)
        {
            if (match == null) return new string[0];
            return match.Candidates.SelectMany(candidate =>
            {
                DataResult group = sFilters.Result.First(r => r.Entries.Any(e => e.Id == candidate.ID));
                return StatMatcher.FindSameTextStats(group.Entries.First(e => e.Id == candidate.ID), group.Entries);
            }).Select(e => e.Id.Split('.').Last()).Distinct().ToArray();
        }
    }
}
