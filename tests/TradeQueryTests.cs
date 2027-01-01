using System.Linq;
using Xunit;

namespace Poe2TradeSearch.Tests
{
    public class TradeQueryTests
    {
        private static q_Query Item(string name, string type, string category, bool isUnique, bool byType)
        {
            q_Query query = new q_Query();
            TradeQuery.SetItem(query, name, type, category, isUnique, byType);
            return query;
        }

        // 이름 / 베이스 / 종류 중 무엇을 보내는지
        [Theory]
        [InlineData("파멸 고리", "루비 반지", "accessory.ring", false, true, null, null, "accessory.ring")]  // 희귀: 기본
        [InlineData("파멸 고리", "루비 반지", "accessory.ring", false, false, null, "루비 반지", null)]      // 희귀: 동일베이스
        [InlineData("천둥주먹", "장갑", "armour.gloves", true, false, "천둥주먹", "장갑", null)]             // 고유
        [InlineData("고유 주얼", "루비", "jewel", true, false, "고유 주얼", "루비", null)]
        [InlineData("희귀 주얼", "루비", "jewel", false, false, null, null, "jewel")]
        [InlineData("", "경로석 (15등급)", "map.waystone", false, false, null, "경로석 (15등급)", null)]
        [InlineData("", "", "weapon.bow", false, false, null, null, "weapon.bow")]
        [InlineData("", "", "any", false, false, null, null, null)]
        public void 아이템_조건은_필요한_것만_보낸다(string name, string type, string category, bool isUnique, bool byType,
            string expectedName, string expectedType, string expectedCategory)
        {
            q_Query query = Item(name, type, category, isUnique, byType);
            Assert.Equal(expectedName, query.Name);
            Assert.Equal(expectedType, query.Type);
            Assert.Equal(expectedCategory, query.Filters.Type.Filters.Category?.Option);
        }

        // 이름으로 찾는 고유 아이템은 희귀도를 보내지 않는다. 이름을 모르는 미확인 고유는 보낸다.
        [Theory]
        [InlineData("천둥주먹", "장갑", "unique", null)]
        [InlineData("", "장갑", "unique", "unique")]
        [InlineData("", "장갑", "magic", "magic")]
        [InlineData("", "장갑", "rare", "rare")] // 사용자가 직접 고른 경우
        [InlineData("", "장갑", null, null)]
        public void 희귀도는_필요할_때만_보낸다(string name, string type, string rarity, string expected)
        {
            q_Query query = Item(name, type, "armour.gloves", rarity == "unique", false);
            TradeQuery.SetRarity(query, rarity);
            Assert.Equal(expected, query.Filters.Type.Filters.Rarity?.Option);
        }

        [Theory]
        [InlineData("rare", "weapon", false, true)]
        [InlineData("rare", "jewel", false, true)]
        [InlineData("rare", "weapon", true, false)]
        [InlineData("rare", "map", false, false)]
        [InlineData("magic", "weapon", false, false)]
        [InlineData("normal", "armour", false, false)]
        [InlineData("unique", "armour", false, false)]
        public void 희귀_장비만_희귀도를_모두로_둔다(string rarity, string root, bool isUnidentified, bool expected)
        {
            Assert.Equal(expected, TradeQuery.IsAnyRarityByDefault(rarity, root, isUnidentified));
        }

        [Fact]
        public void 착용_레벨은_요구사항_조건으로_보낸다()
        {
            JsonData data = new JsonData { Query = Item("", "", "weapon.twosword", false, true) };
            data.Query.Stats = new[] { new q_Stats { Type = "and", Filters = new q_Stats_filters[0] } };
            int before = TradeQuery.EstimateScore(data);
            Assert.DoesNotContain("req_filters", TradeQuery.ToJson(data));

            data.Query.Filters.Req = new q_Req_filters();
            data.Query.Filters.Req.Filters.Level = TradeQuery.Range(TradeQuery.NoValue, 55);
            Assert.Contains("\"req_filters\":{\"disabled\":false,\"filters\":{\"lvl\":{\"max\":55}}}", TradeQuery.ToJson(data));
            Assert.Equal(before + 10, TradeQuery.EstimateScore(data));
        }

        // 조건이 많아 거절당하면 같은 조건을 브라우저로 연다. 윈도우는 약 2,080자를 넘는 주소를 열지 못한다.
        [Fact]
        public void 브라우저_주소에는_켜진_조건만_짧게_넣는다()
        {
            q_Stats_filters Stat(int n, bool disabled) => new q_Stats_filters
            {
                Id = "explicit.stat_" + (1000000000 + n), Disabled = disabled,
                Value = new q_Min_And_Max { Min = n, Max = TradeQuery.NoValue }
            };
            JsonData data = new JsonData { Query = Item("", "지휘관 검", "weapon.twosword", false, false) };
            data.Query.Status.Option = "securable";
            data.Query.Stats = new[]
            {
                new q_Stats { Type = "and", Filters = Enumerable.Range(0, 10).Select(n => Stat(n, n == 3 || n == 9)).ToArray() },
                new q_Stats { Type = "count", Value = new q_Min_And_Max { Min = 1, Max = TradeQuery.NoValue }, Filters = Enumerable.Range(20, 6).Select(n => Stat(n, false)).ToArray() }
            };

            string url = TradeQuery.BrowserUrl("https://www.pathofexile.com/trade2/search/poe2/Conquerors%20of%20Wraeclast", TradeQuery.ToJson(data));
            Assert.True(url.Length < 2000, url.Length.ToString());

            using (var json = System.Text.Json.JsonDocument.Parse(System.Uri.UnescapeDataString(url.Substring(url.IndexOf("?q=") + 3))))
            {
                var query = json.RootElement.GetProperty("query");
                Assert.Equal("지휘관 검", query.GetProperty("type").GetString());
                var stats = query.GetProperty("stats");
                Assert.Equal(new[] { 0, 1, 2, 4, 5, 6, 7, 8 }, stats[0].GetProperty("filters").EnumerateArray().Select(x => x.GetProperty("value").GetProperty("min").GetInt32()));
                Assert.Equal(6, stats[1].GetProperty("filters").GetArrayLength());
                Assert.Equal(1, stats[1].GetProperty("value").GetProperty("min").GetInt32());
            }
        }

        // 2027-01-01에 거래소가 실제로 매긴 점수와 같은지
        [Fact]
        public void 점수를_거래소와_똑같이_계산한다()
        {
            q_Min_And_Max one = new q_Min_And_Max { Min = 1, Max = TradeQuery.NoValue };
            JsonData Query(string category, int and, params int[] counts)
            {
                JsonData data = new JsonData { Query = Item("", "", category, false, true) };
                data.Query.Filters.Trade = null;
                q_Stats Group(string type, int n) => new q_Stats { Type = type, Filters = Enumerable.Range(0, n).Select(x => new q_Stats_filters { Id = "a" }).ToArray() };
                data.Query.Stats = new[] { Group("and", and) }.Concat(counts.Select(n => Group("count", n))).ToArray();
                return data;
            }

            Assert.Equal(35, TradeQuery.EstimateScore(Query("weapon.twosword", 0)));

            JsonData date = Query("weapon.twosword", 0);
            date.Query.Filters.Trade = new q_Trade_filters();
            Assert.Equal(45, TradeQuery.EstimateScore(date));
            date.Query.Filters.Trade.Filters.Price = one;
            Assert.Equal(45, TradeQuery.EstimateScore(date));

            JsonData misc = Query("weapon.twosword", 0);
            misc.Query.Filters.Misc = new q_Misc_filters();
            misc.Query.Filters.Misc.Filters.Corrupted = misc.Query.Filters.Misc.Filters.Identified = new q_Option();
            misc.Query.Filters.Misc.Filters.Ilvl = one;
            Assert.Equal(55, TradeQuery.EstimateScore(misc));

            JsonData equipment = Query("weapon.twosword", 0);
            equipment.Query.Filters.Type.Filters.Quality = one;
            equipment.Query.Filters.Equipment = new q_Equipment_filters();
            equipment.Query.Filters.Equipment.Filters.RuneSockets = equipment.Query.Filters.Equipment.Filters.Pdps = equipment.Query.Filters.Equipment.Filters.Dps = one;
            Assert.Equal(60, TradeQuery.EstimateScore(equipment));

            JsonData map = Query("map.waystone", 0);
            map.Query.Filters.Map = new q_Map_filters();
            map.Query.Filters.Map.Filters.Tier = map.Query.Filters.Map.Filters.Iir = one;
            Assert.Equal(50, TradeQuery.EstimateScore(map));

            // 사진의 검: 옵션 4개 75점, 겹치는 옵션 2개를 묶어 보내던 예전 방식(희귀도 포함)은 110점으로 거절
            JsonData sword = Query("weapon.twosword", 4);
            sword.Query.Filters.Trade = new q_Trade_filters();
            sword.Query.Filters.Misc = new q_Misc_filters();
            sword.Query.Filters.Misc.Filters.Corrupted = new q_Option();
            Assert.Equal(75, TradeQuery.EstimateScore(sword));
            sword.Query.Stats = Query("weapon.twosword", 2, 2, 2).Query.Stats;
            sword.Query.Filters.Type.Filters.Rarity = new q_Option();
            Assert.Equal(110, TradeQuery.EstimateScore(sword));

            // 체크를 끈 옵션은 0점
            sword.Query.Stats = Query("weapon.twosword", 4).Query.Stats;
            sword.Query.Stats[0].Filters[0].Disabled = true;
            Assert.Equal(75, TradeQuery.EstimateScore(sword));
        }

        // 값이 없는 조건도 거래소 한도(100점)에 들어가므로 보내면 안 된다.
        [Fact]
        public void 쓰지_않는_조건은_보내지_않는다()
        {
            JsonData data = new JsonData { Query = Item("", "루비 반지", "accessory.ring", false, true) };
            data.Sort.Price = "asc";
            data.Query.Status.Option = "securable";
            data.Query.Stats = new[] { new q_Stats { Type = "and", Filters = new[] {
                new q_Stats_filters { Id = "a", Value = new q_Min_And_Max { Min = 60, Max = TradeQuery.NoValue } },
                new q_Stats_filters { Id = "b", Value = new q_Min_And_Max { Min = TradeQuery.NoValue, Max = TradeQuery.NoValue } } } } };
            data.Query.Filters.Trade.Filters.Indexed.Option = "1week";
            data.Query.Filters.Misc = new q_Misc_filters();
            data.Query.Filters.Misc.Filters.Corrupted = new q_Option { Option = "false" };

            Assert.Equal("{\"query\":{\"filters\":{\"misc_filters\":{\"disabled\":false,\"filters\":{\"corrupted\":{\"option\":\"false\"}}},"
                + "\"trade_filters\":{\"disabled\":false,\"filters\":{\"indexed\":{\"option\":\"1week\"}}},"
                + "\"type_filters\":{\"filters\":{\"category\":{\"option\":\"accessory.ring\"}}}},"
                + "\"stats\":[{\"filters\":[{\"disabled\":false,\"id\":\"a\",\"value\":{\"min\":60}},{\"disabled\":false,\"id\":\"b\",\"value\":{}}],\"type\":\"and\"}],"
                + "\"status\":{\"option\":\"securable\"}},\"sort\":{\"price\":\"asc\"}}", TradeQuery.ToJson(data));
        }

        [Fact]
        public void 빈_범위는_null이다()
        {
            Assert.Null(TradeQuery.Range(TradeQuery.NoValue, TradeQuery.NoValue));
            Assert.Equal(20, TradeQuery.Range(20, TradeQuery.NoValue).Min);
        }

        // 2027-01-01에 한국·글로벌 거래소가 실제로 준 답
        [Theory]
        [InlineData(400, "{\"error\":{\"code\":2,\"message\":\"쿼리가 너무 복잡합니다. 사용하는 필터 개수를 줄이십시오.\\n로그인 시, 이 제한 수치가 증가합니다.\"}}", false, "옵션을 줄여주세요")]
        [InlineData(400, "{\"error\":{\"code\":2,\"message\":\"Query is too complex. Please reduce the amount of filters used.\"}}", false, "옵션을 줄여주세요")]
        [InlineData(400, "{\"error\":{\"code\":2,\"message\":\"Invalid query\"}}", false, "리그를 확인")]
        [InlineData(400, "{\"error\":{\"code\":2,\"message\":\"Unknown item base type\"}}", false, "아이템 이름")]
        [InlineData(400, "{\"error\":{\"code\":2,\"message\":\"Unknown stat provided: explicit.stat_1\"}}", false, "옵션이 있습니다")]
        [InlineData(400, "{\"error\":{\"code\":9,\"message\":\"Something new\"}}", false, "Something new")]
        [InlineData(403, "<html>blocked</html>", false, "차단")]
        [InlineData(404, "<html>", false, "(404)")]
        [InlineData(503, null, false, "서버 오류")]
        [InlineData(0, null, true, "응답이 늦습니다")]
        [InlineData(0, null, false, "인터넷 연결")]
        public void 실패한_이유를_구분한다(int status, string body, bool isTimeout, string expected)
        {
            Assert.Contains(expected, TradeError.Describe(status, body, isTimeout));
        }
    }
}
