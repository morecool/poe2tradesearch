using System;
using System.Linq;
using Xunit;

namespace Poe2TradeSearch.Tests
{
    public class PriceSearchTests
    {
        private static readonly DateTime Now = new DateTime(2027, 1, 1, 12, 0, 0, DateTimeKind.Utc);

        private static PriceSearch Search(string url = "kr/league", string query = "{}", string id = "abc", int pages = 2, bool isComplete = true)
        {
            return new PriceSearch { Url = url, Query = query, Id = id, Pages = pages, SearchedAt = Now, IsComplete = isComplete };
        }

        private static PriceSearchCache Cache(params PriceSearch[] searches)
        {
            PriceSearchCache cache = new PriceSearchCache();
            foreach (PriceSearch search in searches) cache.Add(search);
            return cache;
        }

        [Fact]
        public void 같은_조건은_2분_동안만_다시_쓴다()
        {
            PriceSearchCache cache = Cache(Search());
            Assert.NotNull(cache.FindPrices("kr/league", "{}", 2, Now.AddSeconds(119)));
            Assert.Null(cache.FindPrices("kr/league", "{}", 2, Now.AddSeconds(120)));
            Assert.Null(cache.FindPrices("kr/league", "{}", 2, Now.AddHours(-1))); // PC 시계를 뒤로 돌린 경우
        }

        [Fact]
        public void 서버_리그_조건_목록수가_다르면_새로_찾는다()
        {
            PriceSearchCache cache = Cache(Search());
            Assert.Null(cache.FindPrices("en/league", "{}", 2, Now));
            Assert.Null(cache.FindPrices("kr/league", "{\"a\":1}", 2, Now));
            Assert.Null(cache.FindPrices("kr/league", "{}", 4, Now));
        }

        [Fact]
        public void 끝내지_못한_검색은_시세로_쓰지_않고_결과_페이지만_연다()
        {
            PriceSearchCache cache = Cache(Search(isComplete: false));
            Assert.Null(cache.FindPrices("kr/league", "{}", 2, Now));
            Assert.Equal("abc", cache.FindPageId("kr/league", "{}", Now.AddMinutes(29)));
            Assert.Null(cache.FindPageId("kr/league", "{}", Now.AddMinutes(30)));
        }

        [Fact]
        public void 최근_결과를_먼저_쓰고_오래된_것은_버린다()
        {
            PriceSearchCache cache = Cache(Search(id: "old"), Search(id: "new"), Search(id: ""));
            Assert.Equal("new", cache.FindPageId("kr/league", "{}", Now));

            for (int i = 0; i < 30; i++) cache.Add(Search(query: i.ToString()));
            Assert.Null(cache.FindPageId("kr/league", "{}", Now));
            Assert.Equal("abc", cache.FindPageId("kr/league", "0", Now));
        }

        [Theory]
        [InlineData("", "")]
        [InlineData("5 엑잘", "최저가 5 엑잘")]
        [InlineData("2 엑잘|5 엑잘|5 엑잘|5.1 엑잘|1 카오스", "최저가 2 엑잘 ~ 1 카오스\n많은 가격 5 엑잘(3개)")]
        [InlineData("1 신성|1 신성|3 신성|3 신성|3 신성|4 신성|4 신성", "최저가 1 신성 ~ 4 신성\n많은 가격 3 신성(3개), 1 신성(2개)")]
        [InlineData("0.25 신성|0.001 신성", "최저가 0.25 신성 ~ 0.001 신성")]
        public void Summarize(string prices, string expected)
        {
            PriceListing[] listings = prices.Split('|', StringSplitOptions.RemoveEmptyEntries).Select(x => x.Split(' '))
                .Select(x => new PriceListing { Amount = double.Parse(x[0], System.Globalization.CultureInfo.InvariantCulture), ShortCurrency = x[1] }).ToArray();
            Assert.Equal(expected, PriceSearch.Summarize(listings));
        }
    }
}
