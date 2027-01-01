using System;
using System.Globalization;

namespace Poe2TradeSearch
{
    /// <summary>매물이 올라온 시각 → "5분 전". 화면 코드를 쓰지 않으므로 tests/에서 검사한다.</summary>
    internal static class LapsedTime
    {
        /// <summary>거래소 시각(ISO 8601)을 읽지 못하면 빈 문자열. 시각 때문에 시세 표시가 멈추면 안 된다.</summary>
        internal static string Describe(string listedAt, DateTime utcNow)
        {
            DateTime time;
            if (!DateTime.TryParse(listedAt, CultureInfo.InvariantCulture,
                DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out time)) return "";
            return Describe(time, utcNow);
        }

        internal static string Describe(DateTime time, DateTime utcNow)
        {
            TimeSpan elapsed = utcNow - time;
            if (elapsed.TotalMinutes < 1) return "방금"; // PC 시계가 느리면 음수일 수도 있다
            if (elapsed.TotalHours < 1) return (int)elapsed.TotalMinutes + "분 전";
            if (elapsed.TotalDays < 1) return (int)elapsed.TotalHours + "시간 전";
            if (elapsed.TotalDays < 7) return (int)elapsed.TotalDays + "일 전";
            return time.ToLocalTime().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        }
    }
}
