using System;
using System.Collections.Concurrent;

namespace Poe2TradeSearch
{
    /// <summary>
    /// 리그 ID(영문) → 화면에 보여 줄 한글 이름. 거래소 요청과 설정 저장에는 항상 영문 ID를 쓴다.
    /// </summary>
    internal static class LeagueName
    {
        private const string HardcorePrefix = "HC ";

        // 목록을 받기 전이나 받지 못했을 때 쓰는 이름. 이후 한국 거래소에서 받은 이름으로 채운다.
        private static readonly ConcurrentDictionary<string, string> sKorean =
            new ConcurrentDictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["Conquerors of Wraeclast"] = "레이클라스트의 정복자들",
                ["Standard"] = "스탠다드",
                ["Hardcore"] = "하드코어"
            };

        /// <summary>한국 거래소가 준 이름을 기억한다. 영문 그대로인 이름(예: HC 시즌)은 무시한다.</summary>
        internal static void Learn(string id, string text)
        {
            if (!string.IsNullOrEmpty(id) && HasHangul(text)) sKorean[id] = text;
        }

        internal static bool IsKnown(string id)
        {
            return HasHangul(ToKorean(id));
        }

        /// <summary>한글 이름을 모르면 ID를 그대로 돌려준다.</summary>
        internal static string ToKorean(string id)
        {
            if (string.IsNullOrEmpty(id)) return "";
            if (sKorean.TryGetValue(id, out string name)) return name;

            // 거래소는 하드코어 시즌의 한글 이름을 주지 않는다 → 일반 시즌 이름으로 만든다.
            if (id.StartsWith(HardcorePrefix, StringComparison.OrdinalIgnoreCase)
                && sKorean.TryGetValue(id.Substring(HardcorePrefix.Length), out name))
                return "하드코어 " + name;

            return id;
        }

        private static bool HasHangul(string text)
        {
            foreach (char c in text ?? "")
                if (c >= '가' && c <= '힣') return true;
            return false;
        }
    }
}
