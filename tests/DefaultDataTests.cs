using System;
using System.IO;
using System.Linq;
using Xunit;

namespace Poe2TradeSearch.Tests
{
    /// <summary>앱과 함께 배포하는 기본 데이터. 첫 실행 때 거래소에 접속하지 못하면 이것만으로 동작해야 한다.</summary>
    public class DefaultDataTests
    {
        private static PoeData Read(string name)
        {
            return Json.Deserialize<PoeData>(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "DefaultData", name + ".txt")));
        }

        [Theory]
        [InlineData("Filters", 9000)]
        [InlineData("Items", 2000)]
        [InlineData("Static", 500)]
        public void 한글과_영문이_짝을_이룬다(string prefix, int minEntries)
        {
            PoeData ko = Read(prefix + "KO"), en = Read(prefix + "EN");
            Assert.Equal(en.Result.Select(x => x.Id), ko.Result.Select(x => x.Id));
            foreach (PoeData data in new[] { ko, en })
                Assert.True(data.Result.Sum(x => x.Entries.Length) >= minEntries);
        }

        [Fact]
        public void 옵션을_찾을_수_있다()
        {
            StatMatch match = new StatMatcher(Read("FiltersKO")).Find("생명력 최대치 +98", "armour", false);
            Assert.Equal("explicit.stat_3299347043", match.Candidates.First(x => x.ID.StartsWith("explicit.")).ID);
        }

        [Fact]
        public void 빈_그룹이_와도_옵션_목록을_다듬는다()
        {
            PoeData data = new PoeData { Result = new[] { new DataResult { Id = "a" }, new DataResult { Id = "b", Entries = new DataEntrie[0] }, null,
                new DataResult { Id = "explicit", Entries = new[] { new DataEntrie { Id = "explicit." + RS.lParticular.Keys.First(), Text = "옵션(특정)", Type = "explicit" } } } } };
            StatData.Prepare(data, true);
            Assert.Equal("옵션", data.Result[3].Entries[0].Text);
            Assert.NotEqual("", data.Result[3].Entries[0].Part);
        }
    }
}
