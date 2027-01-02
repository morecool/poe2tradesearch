using System;
using System.Globalization;

namespace Poe2TradeSearch
{
    /// <summary>
    /// 저장한 창 위치. 모니터마다 배율이 다르면 WPF 좌표는 창이 어느 모니터에 있느냐에 따라 뜻이 달라지므로 화면의 실제 픽셀로 저장한다.
    /// </summary>
    internal static class WindowPlace
    {
        private const string PixelMark = "px";

        internal static string Format(int left, int top)
        {
            return left.ToString(CultureInfo.InvariantCulture) + "," + top.ToString(CultureInfo.InvariantCulture) + "," + PixelMark;
        }

        /// <summary>이전 버전이 저장한 값("왼쪽,위")은 WPF 좌표이므로 배율을 곱해 픽셀로 바꾼다.</summary>
        internal static bool TryParse(string text, double oldScale, out int left, out int top)
        {
            left = top = 0;
            string[] parts = (text ?? "").Split(',');
            bool isPixel = parts.Length == 3 && parts[2].Trim() == PixelMark;
            if (parts.Length != 2 && !isPixel) return false;
            if (!int.TryParse(parts[0].Trim(), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out left)) return false;
            if (!int.TryParse(parts[1].Trim(), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out top)) return false;
            if (!isPixel)
            {
                left = (int)Math.Round(left * oldScale);
                top = (int)Math.Round(top * oldScale);
            }
            return true;
        }

        /// <summary>한 방향의 위치를 모니터 안으로 옮긴다. 시작이 모니터 안이고 적어도 visible만큼 보이게 한다.</summary>
        internal static int Clamp(int value, int start, int end, int visible)
        {
            return Math.Max(start, Math.Min(value, end - visible));
        }

        /// <summary>한 방향에서 창을 기준 창의 가운데에 두되 모니터를 벗어나지 않게 한다.</summary>
        internal static int Center(int ownerStart, int ownerEnd, int size, int start, int end)
        {
            return Clamp(ownerStart + (ownerEnd - ownerStart - size) / 2, start, end, size);
        }
    }
}
