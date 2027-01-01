using System;
using System.Collections.Generic;
using Xunit;

namespace Poe2TradeSearch.Tests
{
    public class ThemeTests
    {
        private static double Contrast(string a, string b)
        {
            double x = Theme.Luminance(a), y = Theme.Luminance(b);
            return (Math.Max(x, y) + 0.05) / (Math.Min(x, y) + 0.05);
        }

        // 예전 설정 파일에 저장된 기본값은 사용자가 고른 색이 아니다.
        [Theory]
        [InlineData("#F0F0F0", "#000000")]
        [InlineData("", "")]
        [InlineData(null, null)]
        [InlineData("잘못된 값", "#12345")]
        public void 고른_색이_없으면_기본_색을_쓴다(string background, string text)
        {
            Dictionary<string, string> colors = Theme.Build(background, text);
            Assert.Equal("#231D19", colors["AppBackground"]);
            Assert.Equal("#A9BAFF", colors["AppOptionText"]);
        }

        [Fact]
        public void 고른_색을_그대로_쓴다()
        {
            Dictionary<string, string> colors = Theme.Build("#102030", "#FFCC00");
            Assert.Equal("#102030", colors["AppBackground"]);
            Assert.Equal("#FFCC00", colors["AppTextBoxText"]);
            Assert.Equal("#FFCC00", colors["AppOptionText"]);
        }

        // 어떤 배경색을 골라도 글자가 읽혀야 한다.
        [Theory]
        [InlineData("")]
        [InlineData("#000000")]
        [InlineData("#1B2A3A")]
        [InlineData("#FFFFFF")]
        [InlineData("#E8F0E0")]
        public void 배경색에_맞춰_읽히는_글자색을_고른다(string background)
        {
            Dictionary<string, string> colors = Theme.Build(background, "");
            foreach (string key in new[] { "AppText", "AppSubText", "AppDimText", "AppOptionText", "AppAccent", "AppDanger" })
                Assert.True(Contrast(colors[key], colors["AppBackground"]) >= 4.5, key + " " + Contrast(colors[key], colors["AppBackground"]));
            foreach (string key in new[] { "AppText", "AppSubText", "AppPrice", "AppTextBoxText", "AppDanger" })
                Assert.True(Contrast(colors[key], colors["AppPanel"]) >= 4.5, key);
            // 접두어·접미어 막대는 글자가 아니므로 3:1이면 된다.
            foreach (string key in new[] { "AppPrefix", "AppSuffix", "AppImplicit" })
                Assert.True(Contrast(colors[key], colors["AppBackground"]) >= 3, key + " " + Contrast(colors[key], colors["AppBackground"]));
            Assert.True(Contrast(colors["AppAccentText"], colors["AppAccent"]) >= 4.5);
            Assert.True(Contrast(colors["AppText"], colors["AppButton"]) >= 4.5);
        }

        [Theory]
        [InlineData("normal")]
        [InlineData("magic")]
        [InlineData("rare")]
        [InlineData("unique")]
        [InlineData("gem")]
        [InlineData("currency")]
        public void 이름_띠의_글자가_읽힌다(string rarity)
        {
            string[] colors = Theme.ItemBand(rarity);
            Assert.True(Contrast(colors[0], colors[1]) >= 4.5);
        }
    }
}
