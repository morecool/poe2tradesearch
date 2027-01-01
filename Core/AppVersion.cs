using System;

namespace Poe2TradeSearch
{
    /// <summary>
    /// 앱 버전 비교와 표시. 이 포크는 원본 버전 뒤에 번호를 하나 더 붙인다 (원본 0.5.23 → 0.5.23.1).
    /// </summary>
    internal static class AppVersion
    {
        /// <summary>"v0.5.1", "0.5.1.0", "0.5.1-beta" 등을 읽는다. 빠진 자리는 0으로 본다.</summary>
        internal static bool TryParse(string raw, out Version version)
        {
            version = null;
            if (string.IsNullOrEmpty(raw)) return false;

            string s = raw.Trim().TrimStart('v', 'V');
            int cut = s.IndexOf('-');
            if (cut > 0) s = s.Substring(0, cut);

            Version parsed;
            if (!Version.TryParse(s, out parsed)) return false;
            version = new Version(parsed.Major, parsed.Minor, Math.Max(parsed.Build, 0), Math.Max(parsed.Revision, 0));
            return true;
        }

        internal const string ReleasePage = "https://github.com/morecool/poe2tradesearch/releases/latest";

        /// <summary>응답에 담긴 릴리스 주소. 이 포크의 GitHub 주소가 아니면 최신 릴리스 주소를 쓴다.</summary>
        internal static string ReleaseUrl(string htmlUrl)
        {
            Uri uri;
            return Uri.TryCreate(htmlUrl, UriKind.Absolute, out uri)
                && uri.AbsoluteUri.StartsWith("https://github.com/morecool/poe2tradesearch/", StringComparison.OrdinalIgnoreCase)
                ? uri.AbsoluteUri : ReleasePage;
        }

        /// <summary>네 번째 자리는 0이 아닐 때만 보여 준다.</summary>
        internal static string Display(Version version)
        {
            return version.ToString(version.Revision > 0 ? 4 : 3);
        }
    }
}
