using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Poe2TradeSearch
{
    /// <summary>매물 한 개. 값은 만든 뒤 바꾸지 않는다.</summary>
    internal sealed class PriceListing
    {
        internal string ListedAt = "";
        internal string Account = "";
        internal double Amount;
        internal string Currency = "";      // 화폐의 전체 이름
        internal string ShortCurrency = ""; // 줄인 이름. 예: 엑잘
    }

    /// <summary>거래소 검색 한 번의 결과</summary>
    internal sealed class PriceSearch
    {
        internal string Url = "";    // 서버와 리그가 들어 있는 검색 주소
        internal string Query = "";
        internal string Id = "";     // 거래소의 결과 페이지 번호
        internal int Pages;          // 조회하기로 한 묶음 수 (묶음당 10개)
        internal int Total;          // 조건에 맞는 전체 매물 수
        internal int Found;          // 거래소가 번호를 알려 준 매물 수
        internal DateTime SearchedAt;
        internal List<PriceListing> Listings = new List<PriceListing>(); // 싼 순서

        /// <summary>묶음을 모두 조회했는지. 도중에 취소되거나 실패한 결과는 다시 쓰지 않는다.</summary>
        internal volatile bool IsComplete;

        /// <summary>"최저가 2 엑잘 ~ 5 카오스", 둘째 줄은 "많은 가격 5 엑잘(3개)"</summary>
        internal static string Summarize(IList<PriceListing> listings)
        {
            if (listings.Count == 0) return "";
            List<string> prices = listings.Select(ToPrice).ToList();
            string first = prices[0], last = prices.Distinct().Last();
            // 싼 순서로 앞쪽 매물만 조회하므로 last는 전체 최고가가 아니다.
            string text = "최저가 " + (first == last ? first : first + " ~ " + last);

            string[] common = prices.GroupBy(x => x).Where(x => x.Count() >= 2).OrderByDescending(x => x.Count())
                .Take(2).Select(x => x.Key + "(" + x.Count() + "개)").ToArray();
            return common.Length == 0 ? text : text + "\n많은 가격 " + string.Join(", ", common);
        }

        // 비슷한 가격끼리 묶는다. 1 미만을 반올림하면 "0 엑잘"이 되므로 소수점을 그대로 둔다.
        private static string ToPrice(PriceListing x)
        {
            double shown = x.Amount < 1 ? Math.Round(x.Amount, 2) : Math.Round(x.Amount - 0.1);
            return (shown > 0 ? shown : x.Amount).ToString(CultureInfo.InvariantCulture) + " " + x.ShortCurrency;
        }
    }

    /// <summary>최근 검색 결과. 같은 조건을 다시 물어 거래소 조회 한도를 쓰지 않게 한다. 여러 스레드에서 불러도 된다.</summary>
    internal sealed class PriceSearchCache
    {
        internal static readonly TimeSpan PriceLifetime = TimeSpan.FromMinutes(2);
        internal static readonly TimeSpan PageLifetime = TimeSpan.FromMinutes(30);
        private const int Capacity = 30;

        private readonly List<PriceSearch> mSearches = new List<PriceSearch>(); // 최근 것이 앞

        internal void Add(PriceSearch search)
        {
            lock (mSearches)
            {
                mSearches.Insert(0, search);
                if (mSearches.Count > Capacity) mSearches.RemoveAt(Capacity);
            }
        }

        /// <summary>그대로 보여 줘도 되는 최근 시세. 없으면 null.</summary>
        internal PriceSearch FindPrices(string url, string query, int pages, DateTime utcNow)
        {
            return Find(url, query, utcNow, PriceLifetime, x => x.IsComplete && x.Pages == pages);
        }

        /// <summary>같은 조건으로 만든 거래소 결과 페이지 번호. 없으면 null. 페이지를 열면 거래소가 매물을 새로 보여 준다.</summary>
        internal string FindPageId(string url, string query, DateTime utcNow)
        {
            return Find(url, query, utcNow, PageLifetime, x => x.Id != "")?.Id;
        }

        private PriceSearch Find(string url, string query, DateTime utcNow, TimeSpan lifetime, Predicate<PriceSearch> match)
        {
            lock (mSearches)
                return mSearches.Find(x =>
                {
                    TimeSpan age = utcNow - x.SearchedAt;
                    return x.Url == url && x.Query == query && age >= TimeSpan.Zero && age < lifetime && match(x);
                });
        }
    }
}
