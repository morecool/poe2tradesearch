using System;
using System.Text.RegularExpressions;

namespace Poe2TradeSearch
{
    /// <summary>게임에서 복사한 아이템 글자 읽기</summary>
    internal static class ItemText
    {
        private static readonly Regex RequirementHeader = new Regex(@"^(?:요구 ?사항|Requirements|Requires)\s*:?(?=\s|$)", RegexOptions.IgnoreCase);
        private static readonly Regex Level = new Regex(@"(?:레벨|\bLevel)\s*:?\s*([0-9]+)", RegexOptions.IgnoreCase);

        /// <summary>
        /// 착용에 필요한 레벨. 없으면 빈 문자열. "요구 사항: 레벨 55, 힘 70"처럼 한 줄인 형식과
        /// "요구 사항:" 아래에 "레벨: 55"가 오는 형식을 모두 읽는다.
        /// </summary>
        internal static string RequiredLevel(string itemText)
        {
            foreach (string section in (itemText ?? "").Split(new[] { "--------" }, StringSplitOptions.None))
            {
                string text = section.Trim();
                if (!RequirementHeader.IsMatch(text)) continue;
                Match level = Level.Match(text);
                return level.Success ? level.Groups[1].Value : "";
            }
            return "";
        }
    }
}
