using Xunit;

namespace Poe2TradeSearch.Tests
{
    public class LeagueNameTests
    {
        [Theory]
        [InlineData("Conquerors of Wraeclast", "레이클라스트의 정복자들")]
        [InlineData("HC Conquerors of Wraeclast", "하드코어 레이클라스트의 정복자들")]
        [InlineData("Standard", "스탠다드")]
        [InlineData("Hardcore", "하드코어")]
        [InlineData("Unknown League", "Unknown League")] // 모르는 이름은 ID 그대로
        [InlineData("HC Unknown League", "HC Unknown League")]
        [InlineData(null, "")]
        public void 리그를_한글로_보여_준다(string id, string expected)
        {
            Assert.Equal(expected, LeagueName.ToKorean(id));
        }

        [Fact]
        public void 새_시즌은_한국_거래소가_준_이름을_쓴다()
        {
            Assert.False(LeagueName.IsKnown("Test Season"));
            LeagueName.Learn("Test Season", "시험 시즌");
            LeagueName.Learn("HC Test Season", "HC Test Season"); // 거래소는 하드코어를 영문으로 준다
            LeagueName.Learn("Test Season", "Test Season");       // 글로벌 거래소의 영문 이름
            Assert.Equal("시험 시즌", LeagueName.ToKorean("Test Season"));
            Assert.Equal("하드코어 시험 시즌", LeagueName.ToKorean("HC Test Season"));
        }
    }
}
