using System;
using Xunit;

namespace Poe2TradeSearch.Tests
{
    public class AppVersionTests
    {
        private static Version Parse(string text)
        {
            Assert.True(AppVersion.TryParse(text, out Version version), text);
            return version;
        }

        [Theory]
        [InlineData("v0.5.23.1", "0.5.23.1")]
        [InlineData("0.5.23.0", "0.5.23")]
        [InlineData("v0.5.23", "0.5.23")]
        [InlineData("0.6-beta", "0.6.0")]
        public void 버전을_읽고_표시한다(string text, string expected)
        {
            Assert.Equal(expected, AppVersion.Display(Parse(text)));
        }

        [Fact]
        public void 새_버전인지_비교한다()
        {
            Assert.Equal(Parse("0.5.23"), Parse("0.5.23.0")); // 같은 버전에 업데이트 알림이 뜨면 안 된다
            Assert.True(Parse("v0.5.23.1") > Parse("0.5.23"));
            Assert.True(Parse("v0.5.23.2") > Parse("0.5.23.1"));
            Assert.True(Parse("v0.5.24") > Parse("0.5.23.1"));
        }

        [Theory]
        [InlineData("")]
        [InlineData(null)]
        [InlineData("latest")]
        public void 버전이_아니면_무시한다(string text)
        {
            Assert.False(AppVersion.TryParse(text, out _));
        }

        [Theory]
        [InlineData("https://github.com/morecool/poe2tradesearch/releases/tag/v0.5.23.2", "https://github.com/morecool/poe2tradesearch/releases/tag/v0.5.23.2")]
        [InlineData("https://github.com.example.com/morecool/poe2tradesearch/", AppVersion.ReleasePage)]
        [InlineData("https://github.com/morecool/poe2tradesearch/../../other/repo", AppVersion.ReleasePage)]
        [InlineData("http://github.com/morecool/poe2tradesearch/releases", AppVersion.ReleasePage)]
        [InlineData("file:///C:/Windows/notepad.exe", AppVersion.ReleasePage)]
        [InlineData("", AppVersion.ReleasePage)]
        [InlineData(null, AppVersion.ReleasePage)]
        public void ReleaseUrl(string htmlUrl, string expected)
        {
            Assert.Equal(expected, AppVersion.ReleaseUrl(htmlUrl));
        }
    }
}
