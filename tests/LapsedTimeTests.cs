using System;
using Xunit;

namespace Poe2TradeSearch.Tests
{
    public class LapsedTimeTests
    {
        private static readonly DateTime Now = new DateTime(2027, 1, 10, 12, 0, 0, DateTimeKind.Utc);

        [Theory]
        [InlineData("2027-01-10T11:59:30Z", "방금")]
        [InlineData("2027-01-10T12:05:00Z", "방금")]          // PC 시계가 느린 경우
        [InlineData("2027-01-10T11:55:00Z", "5분 전")]
        [InlineData("2027-01-10T09:00:00Z", "3시간 전")]
        [InlineData("2027-01-10T18:00:00+09:00", "3시간 전")]
        [InlineData("2027-01-07T12:00:00Z", "3일 전")]
        [InlineData("2027-01-10T11:55:00.123Z", "4분 전")]    // 예전 코드는 이 형식에서 오류가 났다
        [InlineData("2026-12-20T12:00:00Z", "2026-12-20")]
        [InlineData("알 수 없음", "")]
        [InlineData("", "")]
        [InlineData(null, "")]
        public void Describe(string listedAt, string expected)
        {
            Assert.Equal(expected, LapsedTime.Describe(listedAt, Now));
        }
    }
}
