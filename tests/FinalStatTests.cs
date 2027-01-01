using System.Linq;
using Xunit;

namespace Poe2TradeSearch.Tests
{
    public class FinalStatTests
    {
        // 거래소 매물의 표시값과 거래소가 비교하는 값 (2027-01-01)
        [Theory]
        [InlineData(206, "5", false, 235)]
        [InlineData(202, "10", false, 221)]
        [InlineData(619, "11", false, 670)]
        [InlineData(189, "6", false, 214)]
        [InlineData(723, "20", false, 723)]
        [InlineData(258, "", false, 309)]
        [InlineData(258, "", false, 310)]
        [InlineData(254, "", false, 305)]
        [InlineData(206, "10", true, 206)]
        public void 거래소_값이_검색_범위에_들어온다(double shown, string quality, bool corrupted, double trade)
        {
            FinalStat stat = Assert.Single(FinalStat.Parse("에너지 보호막: " + shown + " (augmented)", quality, corrupted));
            Assert.InRange(trade, stat.SearchMin, stat.GetExactMax(stat.SearchMin));
            Assert.InRange(stat.SearchMin, trade - 2, trade);
        }

        [Fact]
        public void 최종_수치만_읽는다()
        {
            string text = "퀄리티: +6% (augmented)\n막기 확률: 31%\n방어도: 1,190 (augmented)\n회피: 175\n치명타 명중 확률: 8.12% (augmented)\n정신력: 153 (augmented)\n결속됨: 생명력 최대치 +20 (rune)\n요구 사항: 레벨 65\n에너지 보호막 최대치 +45";
            Assert.Equal(new[] { "block=31", "ar=1347.17", "ev=198.11", "crit=8.12", "spirit=153" },
                FinalStat.Parse(text, "6", false).Select(s => s.Id + "=" + System.Math.Round(s.Value, 2).ToString(System.Globalization.CultureInfo.InvariantCulture)));
            Assert.Equal(new[] { "ar", "ev", "es", "crit" }, FinalStat.Parse("Armour: 10\nEvasion Rating: 20\nEnergy Shield: 30\nCritical Hit Chance: 5.00%", "20", false).Select(s => s.Id));
        }
    }
}
