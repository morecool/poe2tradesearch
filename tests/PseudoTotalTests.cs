using System;
using System.IO;
using System.Linq;
using Xunit;

namespace Poe2TradeSearch.Tests
{
    public class PseudoTotalTests
    {
        private static readonly StatMatcher sMatcher = new StatMatcher(Json.Deserialize<PoeData>(
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "DefaultData", "FiltersKO.txt"))));

        private static ItemMod[] Mods(params string[] lines)
        {
            return lines.Select(l => sMatcher.Find(l, "armour", false)).Where(m => m != null).Select(m => new ItemMod { Stat = m.StatId, Value = m.Min, IsHidden = true }).ToArray();
        }

        // 거래소 매물의 옵션과 거래소가 표시한 총합으로 확인한 규칙 (2027-01-01)
        [Theory]
        [InlineData("pseudo_total_elemental_resistance", 53, "화염 저항 +38%", "냉기 및 카오스 저항 +15%")]
        [InlineData("pseudo_total_chaos_resistance", 15, "화염 저항 +38%", "냉기 및 카오스 저항 +15%")]
        [InlineData("pseudo_total_elemental_resistance", 32, "냉기 저항 +20%", "모든 원소 저항 +4%")]
        [InlineData("pseudo_total_elemental_resistance", 9, "카오스 저항 +10%", "모든 원소 저항 +3%")]
        [InlineData("pseudo_total_life", 155, "생명력 최대치 +75", "결속됨: 생명력 최대치 +20", "생명력 최대치 +50", "힘 +15")]
        [InlineData("pseudo_total_life", 56, "생명력 최대치 +30", "생명력 최대치 +14", "힘 +6")]
        [InlineData("pseudo_total_cold_resistance", 19, "냉기 및 카오스 저항 +15%", "모든 원소 저항 +4%", "화염 저항 +38%")]
        public void 거래소와_같은_총합을_낸다(string pseudo, double expected, params string[] lines)
        {
            Assert.Equal(expected, PseudoTotal.Extra(pseudo, Mods(lines), new int[0]));
        }

        [Fact]
        public void 체크한_줄과_체크를_끈_같은_옵션은_얹지_않는다()
        {
            ItemMod[] mods = Mods("화염 저항 +38%", "냉기 저항 +20%", "번개 저항 +18%");
            mods[0].Row = 0; mods[1].Row = 1; mods[0].IsHidden = mods[1].IsHidden = false; // 셋째는 룬
            Assert.Equal(18, PseudoTotal.Extra("pseudo_total_elemental_resistance", mods, new[] { 0 }));
        }

        [Fact]
        public void 힘은_생명력_총합에_얹는다()
        {
            ItemMod[] mods = Mods("생명력 최대치 +50", "힘 +15");
            mods[0].Row = 0; mods[1].Row = 1; mods[0].IsHidden = mods[1].IsHidden = false;
            Assert.Equal(30, PseudoTotal.Extra("pseudo_total_life", mods, new[] { 0 }));
            Assert.Equal(0, PseudoTotal.Extra("pseudo_total_strength", mods, new[] { 1 }));
        }
    }
}
