using System;
using System.Collections.Generic;
using System.Globalization;

namespace Poe2TradeSearch
{
    /// <summary>
    /// 화면 색. 사용자가 배경색을 고르면 밝기에 맞춰 나머지 색을 정한다.
    /// 키는 App.xaml의 브러시 이름이다.
    /// </summary>
    internal static class Theme
    {
        // 예전 버전이 설정 파일에 저장한 기본값. 사용자가 고른 색이 아니므로 새 기본 색을 쓴다.
        internal const string OldBackground = "#F0F0F0";
        internal const string OldText = "#000000";

        internal static bool IsDefaultBackground(string hex) { return !IsColor(hex) || string.Equals(hex, OldBackground, StringComparison.OrdinalIgnoreCase); }
        internal static bool IsDefaultText(string hex) { return !IsColor(hex) || string.Equals(hex, OldText, StringComparison.OrdinalIgnoreCase); }

        internal static Dictionary<string, string> Build(string backgroundHex, string textHex)
        {
            bool isDefault = IsDefaultBackground(backgroundHex);
            bool isDark = isDefault || Luminance(backgroundHex) < 0.18;

            Dictionary<string, string> colors = isDark
                ? new Dictionary<string, string>
                {
                    { "AppBackground", "#231D19" }, { "AppPanel", "#15110F" }, { "AppButton", "#3A312A" }, { "AppButtonHover", "#4A3F36" },
                    { "AppBorder", "#5A4D40" }, { "AppLine", "#3A312A" }, { "AppText", "#EFE6D6" }, { "AppSubText", "#B9AB97" }, { "AppDimText", "#A3978A" },
                    { "AppTextBoxText", "#EFE6D6" }, { "AppOptionText", "#A9BAFF" }, { "AppAccent", "#E3C565" }, { "AppAccentText", "#241C08" },
                    { "AppPrice", "#FFE38A" }, { "AppDanger", "#FF8F7A" }, { "AppImplicit", "#9A9087" },
                    { "AppPrefix", "#E5484D" }, { "AppSuffix", "#4C8DFF" }
                }
                : new Dictionary<string, string>
                {
                    { "AppBackground", "#F4F1EC" }, { "AppPanel", "#FFFFFF" }, { "AppButton", "#E2DCD2" }, { "AppButtonHover", "#D3CBBE" },
                    { "AppBorder", "#A89C8B" }, { "AppLine", "#CFC6B8" }, { "AppText", "#1E1712" }, { "AppSubText", "#3F362D" }, { "AppDimText", "#4A4036" },
                    { "AppTextBoxText", "#1E1712" }, { "AppOptionText", "#1C2F8A" }, { "AppAccent", "#6E4E00" }, { "AppAccentText", "#FFFFFF" },
                    { "AppPrice", "#5E4200" }, { "AppDanger", "#9B1C15" }, { "AppImplicit", "#7A7067" },
                    { "AppPrefix", "#C4262E" }, { "AppSuffix", "#1F5FD0" }
                };

            if (!isDefault) colors["AppBackground"] = backgroundHex;
            if (!IsDefaultText(textHex)) colors["AppTextBoxText"] = colors["AppOptionText"] = textHex;
            return colors;
        }

        /// <summary>아이템 이름 띠의 배경, 글자, 테두리 색</summary>
        internal static string[] ItemBand(string rarityId)
        {
            switch (rarityId)
            {
                case "magic": return new[] { "#1F2A4A", "#B3C1FF", "#4D62A8" };
                case "rare": return new[] { "#4A3D17", "#FFE38A", "#A98F45" };
                case "unique": return new[] { "#4A2A14", "#FFB27A", "#A8622C" };
                case "gem": return new[] { "#123D3A", "#7FE3D5", "#2F8A80" };
                case "currency": return new[] { "#3F3623", "#E6D5A8", "#8C7A4E" };
                default: return new[] { "#3A3633", "#F0EBE2", "#7B736A" };
            }
        }

        internal static bool IsColor(string hex)
        {
            int value;
            return hex != null && hex.Length == 7 && hex[0] == '#'
                && int.TryParse(hex.Substring(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out value);
        }

        // WCAG 상대 휘도 (0 = 검정, 1 = 흰색)
        internal static double Luminance(string hex)
        {
            Func<int, double> channel = at =>
            {
                double c = int.Parse(hex.Substring(at, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture) / 255.0;
                return c <= 0.03928 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
            };
            return 0.2126 * channel(1) + 0.7152 * channel(3) + 0.0722 * channel(5);
        }
    }
}
