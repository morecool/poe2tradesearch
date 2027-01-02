using Xunit;

namespace Poe2TradeSearch.Tests
{
    public class WindowPlaceTests
    {
        [Theory]
        [InlineData(2600, 40)]
        [InlineData(-1900, -200)]
        public void RestoresSavedPixels(int left, int top)
        {
            Assert.True(WindowPlace.TryParse(WindowPlace.Format(left, top), 1.25, out int l, out int t));
            Assert.Equal(left, l);
            Assert.Equal(top, t);
        }

        [Fact]
        public void ConvertsPositionSavedByOlderVersions()
        {
            Assert.True(WindowPlace.TryParse("2068,30", 1.25, out int left, out int top));
            Assert.Equal(2585, left);
            Assert.Equal(38, top);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("10")]
        [InlineData("a,b")]
        [InlineData("1,2,3")]
        [InlineData("1,2,px,4")]
        public void RejectsBrokenText(string text)
        {
            Assert.False(WindowPlace.TryParse(text, 1, out _, out _));
        }

        [Theory]
        [InlineData(2600, 2600)]
        [InlineData(100, 2560)]
        [InlineData(5000, 4380)]
        public void KeepsWindowOnTheMonitor(int value, int expected)
        {
            Assert.Equal(expected, WindowPlace.Clamp(value, 2560, 4480, 100));
        }

        [Fact]
        public void CentersOnOwnerWithinTheMonitor()
        {
            Assert.Equal(2735, WindowPlace.Center(2600, 3350, 480, 2560, 4480));
            Assert.Equal(2560, WindowPlace.Center(2560, 3310, 900, 2560, 4480));
            Assert.Equal(0, WindowPlace.Center(0, 500, 2000, 0, 1080)); // 모니터보다 크면 제목 줄이 보이게
        }
    }
}
