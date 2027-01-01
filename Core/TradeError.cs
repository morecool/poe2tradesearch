using System;
using System.Runtime.Serialization;

namespace Poe2TradeSearch
{
    /// <summary>거래소 요청이 실패한 이유를 사용자에게 보여 줄 문구로 바꾼다.</summary>
    internal static class TradeError
    {
        internal const string TooManyConditions = "검색 조건이 너무 많습니다. 체크한 옵션을 줄여주세요";

        /// <param name="status">HTTP 상태 코드. 응답을 받지 못했으면 0</param>
        /// <param name="body">응답 본문. 없으면 null</param>
        internal static string Describe(int status, string body, bool isTimeout)
        {
            if (isTimeout) return "거래소 응답이 늦습니다. 클릭하여 다시 시도해주세요";
            if (status == 0) return "거래소에 연결하지 못했습니다. 인터넷 연결을 확인해주세요";
            if (status >= 500) return "거래소 서버 오류입니다 (" + status + "). 잠시 후 다시 시도해주세요";
            if (status == 401 || status == 403) return "거래소가 접속을 차단했습니다 (" + status + ")";

            string message = GetMessage(body);
            if (Has(message, "too complex") || Has(message, "너무 복잡")) return TooManyConditions;
            if (Has(message, "Unknown item")) return "거래소가 아이템 이름을 인식하지 못했습니다";
            if (Has(message, "Unknown stat")) return "거래소가 인식하지 못하는 옵션이 있습니다";
            // 종료된 리그로 검색해도 이 답이 온다.
            if (Has(message, "Invalid query")) return "검색 조건 오류입니다. 설정에서 리그를 확인해주세요";
            return "거래소가 검색을 거절했습니다 (" + status + ")" + (message == "" ? "" : ": " + message);
        }

        private static bool Has(string text, string part)
        {
            return text.IndexOf(part, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static string GetMessage(string body)
        {
            if (string.IsNullOrEmpty(body)) return "";
            try { return Json.Deserialize<TradeErrorResponse>(body)?.Error?.Message ?? ""; }
            catch (SerializationException) { return ""; } // HTML 오류 페이지 등
        }
    }

    [DataContract]
    internal class TradeErrorResponse
    {
        [DataMember(Name = "error")]
        internal TradeErrorDetail Error = null;
    }

    [DataContract]
    internal class TradeErrorDetail
    {
        [DataMember(Name = "message")]
        internal string Message = null;
    }
}
