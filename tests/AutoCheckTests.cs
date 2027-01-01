using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;

namespace Poe2TradeSearch.Tests
{
    public class AutoCheckTests
    {
        private static readonly AutoCheckData sData = Json.Deserialize<AutoCheckData>(
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "DefaultData", "AutoCheck.txt")));
        private static readonly AutoCheck sKo = new AutoCheck(sData, 0), sEn = new AutoCheck(sData, 1);

        private static OptionRow P(string text, int tier = 0, string mod = "") { return Row(OptionKind.Prefix, text, tier, mod); }
        private static OptionRow S(string text, int tier = 0, string mod = "") { return Row(OptionKind.Suffix, text, tier, mod); }
        private static OptionRow Row(OptionKind kind, string text, int tier = 0, string mod = "")
        {
            return new OptionRow { Kind = kind, Text = text, Tier = tier, ModText = mod == "" ? text : mod, ElementalCount = !text.Contains("저항 +") || text.StartsWith("카오스") ? 0 : text.StartsWith("모든 원소") ? 3 : 1, ChaosCount = text.Contains("카오스 저항 +") ? 1 : 0 };
        }

        private static string[] Picked(string itemClass, AutoCheckMode mode, params OptionRow[] rows)
        {
            return sKo.Rank(rows, itemClass, mode).Select(p => string.Join("+", p.Rows.Select(r => r.Text))).ToArray();
        }

        [Theory]
        [InlineData("{ 접두어 속성 부여 \"접미어의\" (등급: 2) — 피해 }", OptionKind.Prefix)]
        [InlineData("{ 훼손된 접미어 속성 부여 \"- 짐승\" (등급: 1) }", OptionKind.Suffix)]
        [InlineData("{ Prefix Modifier \"of Suffix\" (Tier: 1) }", OptionKind.Prefix)]
        [InlineData("{ Desecrated Suffix Modifier \"a\" (Tier: 1) }", OptionKind.Suffix)]
        [InlineData("{ 고유 속성 부여 }", OptionKind.Other)]
        internal void 머리글에서_접두어와_접미어를_구분한다(string header, OptionKind expected)
        {
            Assert.Equal(expected, AutoCheck.AffixOf(header));
        }

        [Fact]
        public void 원소_저항은_합치고_카오스_저항은_따로_앞에_둔다()
        {
            Assert.Equal(new[] { "생명력 최대치 +143", "카오스 저항 +20%", "화염 저항 +40%+냉기 저항 +30%" },
                Picked("accessory.belt", AutoCheckMode.Recommended, P("생명력 최대치 +143", 1), S("화염 저항 +40%", 2), S("냉기 저항 +30%", 4), S("카오스 저항 +20%", 2)));
        }

        [Fact]
        public void 원소와_카오스가_한_줄이면_양쪽_합계에_모두_넣는다()
        {
            OptionRow fire = S("화염 저항 +38%"), both = S("냉기 및 카오스 저항 +15%");
            List<AutoCheckPick> picks = sKo.Rank(new[] { fire, both }, "armour.helmet", AutoCheckMode.Recommended);
            Assert.Equal(2, picks.Count);
            Assert.Equal(new[] { both }, picks[0].Rows); // 카오스
            Assert.Equal(new[] { fire, both }, picks[1].Rows);
            Assert.All(picks, p => Assert.True(p.NeedsTotal));
            Assert.Equal(new[] { both, fire }, AutoCheck.Arrange(new[] { fire, both }, picks, 10));
        }

        [Fact]
        public void 저항이_하나뿐이면_합계로_찾지_않는다()
        {
            Assert.True(sKo.Rank(new[] { S("모든 원소 저항 +15%") }, "accessory.ring", AutoCheckMode.Recommended)[0].NeedsTotal);
            Assert.False(sKo.Rank(new[] { S("화염 저항 +38%") }, "armour.helmet", AutoCheckMode.Recommended)[0].NeedsTotal);
            Assert.All(sKo.Rank(new[] { S("화염 저항 +38%"), S("카오스 저항 +20%") }, "armour.helmet", AutoCheckMode.Recommended), p => Assert.False(p.NeedsTotal));
        }

        [Fact]
        public void 같은_옵션_두_줄은_한_조건으로_센다()
        {
            string hybrid = "에너지 보호막 42% 증가\n생명력 최대치 +40";
            string[] picked = Picked("armour.helmet", AutoCheckMode.Recommended,
                P("에너지 보호막 69% 증가", 3), P("에너지 보호막 42% 증가", 1, hybrid), P("생명력 최대치 +40", 1, hybrid));
            Assert.Contains("에너지 보호막 69% 증가+에너지 보호막 42% 증가", picked);
        }

        // 10등급 중 2등급은 좋은 옵션이고 3등급 중 2등급은 중간이다.
        [Fact]
        public void 전체_등급_수에_비추어_등급을_평가한다()
        {
            OptionRow es = P("에너지 보호막 최대치 +80", 2), spirit = P("정신력 +40", 4), rarity = S("발견하는 아이템 희귀도 12% 증가", 2), life = P("생명력 최대치 +110", 2);
            List<AutoCheckPick> picks = sKo.Rank(new[] { es, spirit, rarity, life }, "accessory.amulet", AutoCheckMode.Recommended);
            Assert.Equal(10, es.TierCount);
            Assert.Equal(3, rarity.TierCount);
            Assert.Equal(4, picks.Single(p => p.Rows.Contains(es)).Score);     // 핵심 3 + 1
            Assert.Equal(2, picks.Single(p => p.Rows.Contains(rarity)).Score); // 보통 2 그대로
        }

        [Fact]
        public void 점수가_같으면_상대_등급이_좋은_쪽이_먼저다()
        {
            Assert.Equal("에너지 보호막 최대치 +90", Picked("accessory.amulet", AutoCheckMode.Recommended,
                P("생명력 최대치 +100", 3), P("에너지 보호막 최대치 +90", 1))[0]);
        }

        [Fact]
        public void 공격_무기는_총_DPS를_먼저_체크하고_피해_옵션은_빼_둔다()
        {
            OptionRow dps = new OptionRow { Kind = OptionKind.TotalDps, Text = "총 DPS" };
            foreach (AutoCheckMode mode in new[] { AutoCheckMode.Recommended, AutoCheckMode.Rarity })
            {
                string[] picked = Picked("weapon.twosword", mode, P("물리 피해 11~20 추가", 5), S("모든 근접 스킬 레벨 +3", 2), S("치명타 확률 46% 증가", 3), S("물리 공격 피해의 7.52%를 마나로 흡수", 2), dps);
                Assert.Equal("총 DPS", picked[0]);
                Assert.DoesNotContain("물리 피해 11~20 추가", picked);
                Assert.Contains("모든 근접 스킬 레벨 +3", picked);
            }
            Assert.DoesNotContain("총 DPS", Picked("weapon.wand", AutoCheckMode.Recommended, dps));
        }

        private static OptionRow Final(string id) { return new OptionRow { Kind = OptionKind.Final, FinalId = id, Text = "최종 " + id }; }

        [Fact]
        public void 방어구는_최종_수치를_먼저_고르고_거기_든_옵션은_빼_둔다()
        {
            string hybrid = "에너지 보호막 42% 증가\n생명력 최대치 +40";
            foreach (AutoCheckMode mode in new[] { AutoCheckMode.Recommended, AutoCheckMode.Rarity })
            {
                string[] picked = Picked("armour.helmet", mode, P("에너지 보호막 최대치 +45", 1), P("방어도 및 에너지 보호막 60% 증가", 2), P("에너지 보호막 42% 증가", 1, hybrid), P("생명력 최대치 +40", 1, hybrid),
                    S("에너지 보호막 재충전 속도 19% 증가", 1), S("치명타 확률 20% 증가", 2), Final("ar"), Final("es"));
                Assert.Equal(new[] { "최종 ar", "최종 es" }, picked.Take(2));
                Assert.Equal(new[] { "생명력 최대치 +40", "에너지 보호막 재충전 속도 19% 증가", "치명타 확률 20% 증가" }, picked.Skip(2).OrderBy(x => x, StringComparer.Ordinal));
            }
        }

        [Fact]
        public void 치명타와_막기는_옵션이_있을_때만_최종_수치로_고른다()
        {
            OptionRow dps = new OptionRow { Kind = OptionKind.TotalDps, Text = "총 DPS" };
            Assert.Equal(new[] { "총 DPS", "최종 crit" }, Picked("weapon.bow", AutoCheckMode.Recommended, S("치명타 확률 30% 증가", 1), dps, Final("crit")));
            Assert.Equal(new[] { "총 DPS" }, Picked("weapon.bow", AutoCheckMode.Recommended, dps, Final("crit")));
            Assert.Equal(new[] { "최종 ar", "최종 block" }, Picked("armour.shield", AutoCheckMode.Recommended, P("막기 확률 30% 증가", 1), Final("ar"), Final("block")));
            Assert.Equal(new[] { "최종 spirit" }, Picked("weapon.sceptre", AutoCheckMode.Recommended, P("정신력 50% 증가", 1), Final("spirit")));
        }

        private static OptionRow U(string text) { OptionRow row = Row(OptionKind.Other, text); row.IsVariable = StatMatcher.HasRollRange(text); return row; }

        private static string[] Variable(params OptionRow[] rows)
        {
            return sKo.PickVariable(rows).Select(p => string.Join("+", p.Rows.Select(r => r.Text))).ToArray();
        }

        [Theory]
        [InlineData("생명력 최대치 +44(40-60)", true)]
        [InlineData("화염 저항 +20(18-24)%", true)]
        [InlineData("화염 저항 +20%(18-24%)", true)]
        [InlineData("물리 피해 10(9-11)~15(14-17) 추가", true)]
        [InlineData("플라스크 충전 소모량 24(25-23)% 감소", true)]
        [InlineData("힘 -12(-20--10)", true)]
        [InlineData("금(자수정-토파즈)의 유산", true)]
        [InlineData("소환수의 부활 속도 50% 가속", false)]
        [InlineData("소환수의 부활 속도 50(50-50)% 가속", false)]
        [InlineData("이동 속도 20% 증가 (desecrated)", false)]
        public void 굴림_범위로_변동_옵션을_구분한다(string line, bool expected)
        {
            Assert.Equal(expected, StatMatcher.HasRollRange(line));
        }

        [Fact]
        public void 고유_아이템은_값이_변하는_옵션만_고른다()
        {
            OptionRow life = U("생명력 최대치 +44(40-60)"), mana = U("마나 최대치 +32(30-50)"), shield = U("소환수가 자신의 최대 생명력의 30(20-30)%를 추가 에너지 보호막 최대치로 획득"),
                chaos = U("소환수의 카오스 저항 +22(17-23)%"), speed = U("소환수의 부활 속도 50% 가속"), fixedRow = Row(OptionKind.Implicit, "고정 +5(4-6)");
            fixedRow.IsVariable = true; chaos.ChaosCount = 0;
            Assert.Equal(new[] { life.Text, mana.Text, shield.Text, chaos.Text }, Variable(fixedRow, life, mana, shield, chaos, speed, Final("es")));
            Assert.Empty(Variable(speed, Final("es")));
        }

        [Fact]
        public void 고유_아이템도_최종_수치에_든_변동_옵션은_그_수치로_찾는다()
        {
            OptionRow dps = new OptionRow { Kind = OptionKind.TotalDps, Text = "총 DPS" };
            Assert.Equal(new[] { "최종 ar", "최종 es", "생명력 최대치 +44(40-60)" }, Variable(U("생명력 최대치 +44(40-60)"), U("방어도 및 에너지 보호막 80(60-100)% 증가"), Final("ar"), Final("es")));
            Assert.Equal(new[] { "총 DPS" }, Variable(U("물리 피해 110(100-120)% 증가"), U("공격 속도 10(8-12)% 증가"), U("치명타 확률 30% 증가"), dps, Final("crit")));
        }

        [Fact]
        public void 희소성은_같은_쪽_가중치로_계산한다()
        {
            OptionRow cast = S("시전 속도 22% 증가", 3), skill = P("모든 카오스 주문 스킬 레벨 +4", 1), mana = P("마나 최대치 +100", 3);
            AutoCheckPick[] picks = sKo.Rank(new[] { cast, skill, mana }, "weapon.wand", AutoCheckMode.Rarity).ToArray();
            Assert.Same(skill, picks[0].Rows[0]);
            AutoCheckData.PoolData pool = sData.Pools.Single(p => p.Id == "Wands");
            Func<string, bool, AutoCheckData.ModData> find = (text, suffix) => pool.Mods.Single(m => sData.Texts[m.Text][0] == text && m.IsSuffix == suffix);
            Assert.Equal(find("시전 속도 #% 증가", true).Weights.Take(3).Sum() / pool.Suffix, picks.Single(p => p.Rows[0] == cast).Chance, 9);
            Assert.Equal(find("마나 최대치 #", false).Weights.Take(3).Sum() / pool.Prefix, picks.Single(p => p.Rows[0] == mana).Chance, 9);
        }

        [Fact]
        public void 개수와_등급에_상관없이_전부_고르고_중요한_것을_앞에_둔다()
        {
            string[] picked = Picked("accessory.amulet", AutoCheckMode.Recommended,
                P("마나 최대치 +150", 2), P("에너지 보호막 최대치 +90", 1), P("정신력 +50", 1), S("힘 +5", 8), S("모든 능력치 +20", 3), S("치명타 확률 30% 증가", 1), S("시전 속도 20% 증가", 1));
            Assert.Equal(7, picked.Length);
            Assert.Equal("힘 +5", picked.Last());
        }

        [Fact]
        public void 드물지만_찾지_않는_옵션은_희소성에서도_맨_뒤다()
        {
            Assert.Equal("능력치 요구사항 35% 감소", Picked("armour.boots", AutoCheckMode.Rarity, S("능력치 요구사항 35% 감소", 1), S("힘 +5", 8), P("마나 최대치 +12", 9)).Last());
        }

        [Fact]
        public void 단계표에_없는_옵션은_뒤에_둔다()
        {
            OptionRow[] rows = { S("알 수 없는 옵션", 1), S("힘 +5", 8), S("능력치 요구사항 35% 감소", 1), P("마나 최대치 +12", 9), P("이동 속도 35% 증가", 1),
                S("화염 저항 +40%", 2), S("냉기 저항 +30%", 4), Row(OptionKind.Implicit, "고정") };
            string[] all = sKo.Rank(rows, "armour.boots", AutoCheckMode.Recommended).Select(p => string.Join("+", p.Rows.Select(r => r.Text))).ToArray();
            Assert.Equal(new[] { "이동 속도 35% 증가", "화염 저항 +40%+냉기 저항 +30%", "힘 +5" }, all.Take(3)); // 표에 없는 옵션은 뒤로 가서 먼저 빠진다
            Assert.Equal(new[] { "능력치 요구사항 35% 감소", "마나 최대치 +12", "알 수 없는 옵션" }, all.Skip(3).OrderBy(x => x, StringComparer.Ordinal));
        }

        [Fact]
        public void 총_DPS에_든_피해_옵션은_따로_고르지_않는다()
        {
            OptionRow dps = new OptionRow { Kind = OptionKind.TotalDps, Text = "총 DPS" };
            OptionRow[] mods = { P("물리 피해 11~20 추가", 5), P("물리 피해 100% 증가", 3), S("공격 속도 10% 증가", 3), S("힘 +5", 8), S("처치한 적 하나당 생명력 5 획득", 3) };
            Assert.Equal(3, sKo.Rank(mods.Concat(new[] { dps }).ToList(), "weapon.twosword", AutoCheckMode.Recommended).Count);
            Assert.Equal(5, sKo.Rank(mods, "weapon.twosword", AutoCheckMode.Recommended).Count); // 총 DPS 줄이 없으면 모두 고른다
        }

        [Fact]
        public void 접두어_접미어_표시가_없으면_자료로_구분한다()
        {
            OptionRow speed = Row(OptionKind.Other, "이동 속도 35% 증가"), res = Row(OptionKind.Other, "화염 저항 +40%"), rarity = Row(OptionKind.Other, "발견하는 아이템 희귀도 15% 증가");
            sKo.Rank(new[] { speed, res }, "armour.boots", AutoCheckMode.Listed);
            sKo.Rank(new[] { rarity }, "accessory.ring", AutoCheckMode.Listed);
            Assert.Equal(new[] { OptionKind.Prefix, OptionKind.Suffix, OptionKind.Other }, new[] { speed.Kind, res.Kind, rarity.Kind }); // 희귀도는 양쪽에 다 있다
        }

        [Fact]
        public void 영문_아이템도_고른다()
        {
            OptionRow[] rows = { P("35% increased Movement Speed", 1), S("+40% to Fire Resistance", 2) };
            Assert.Equal(2, sEn.Rank(rows, "armour.boots", AutoCheckMode.Recommended).Count);
        }

        [Fact]
        public void 묶음_순서로_보이고_먼저_체크되는_줄이_위에_온다()
        {
            OptionRow empty = new OptionRow { Kind = OptionKind.Empty }, fire = S("화염 저항 +40%", 2), strength = S("힘 +30", 1), stun = P("알 수 없는 옵션"),
                life = P("생명력 최대치 +143", 1), fixedRow = Row(OptionKind.Implicit, "고정"), cold = S("냉기 저항 +30%", 3);
            OptionRow[] rows = { empty, strength, fire, stun, life, fixedRow, cold };
            List<AutoCheckPick> ranked = sKo.Rank(rows, "armour.boots", AutoCheckMode.Recommended);
            Assert.Equal(new[] { fixedRow, life, stun, fire, cold, strength, empty }, AutoCheck.Arrange(rows, ranked, 10));
            Assert.Equal(new[] { fixedRow, stun, life, strength, fire, cold, empty }, AutoCheck.Arrange(rows, new List<AutoCheckPick>(), 10));
        }

        [Fact]
        public void 줄이_넘치면_빈_칸과_세부_DPS부터_뺀다()
        {
            OptionRow total = new OptionRow { Kind = OptionKind.TotalDps }, physical = new OptionRow { Kind = OptionKind.Dps }, empty = new OptionRow { Kind = OptionKind.Empty };
            OptionRow[] mods = Enumerable.Range(0, 9).Select(i => P("옵션 " + i)).ToArray();
            List<OptionRow> shown = AutoCheck.Arrange(mods.Concat(new[] { empty, total, physical }).ToList(), new List<AutoCheckPick>(), 10);
            Assert.Equal(new[] { total }.Concat(mods), shown);
        }

        // 자료의 모든 문구를 거래소에서 찾을 수 있어야 체크해도 검색된다.
        [Fact]
        public void 단계표의_옵션은_모두_거래소에_있다()
        {
            for (int language = 0; language < 2; language++)
            {
                StatMatcher matcher = new StatMatcher(Json.Deserialize<PoeData>(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "DefaultData", language == 0 ? "FiltersKO.txt" : "FiltersEN.txt"))));
                int lang = language;
                string[] missing = sData.Groups.SelectMany(g => g.Core.Concat(g.Normal).Concat(g.Minor)).Distinct().Select(i => sData.Texts[i][lang]).Where(t => !matcher.Contains(t)).ToArray();
                Assert.True(missing.Length == 0, string.Join(" / ", missing));
            }
        }

        [Fact]
        public void 거래소_장비_종류를_모두_안다()
        {
            Assert.All(new[] { "jewel", "armour.boots", "armour.targe", "armour.buckler", "weapon.sceptre", "weapon.flail", "accessory.ring" }, c => Assert.True(sKo.Knows(c)));
            Assert.False(sKo.Knows("")); Assert.False(sKo.Knows(null)); Assert.False(sKo.Knows("map"));
        }
    }
}
