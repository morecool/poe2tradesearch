using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Poe2TradeSearch
{
    /// <summary>
    /// 베이스와 옵션이 모두 반영된 최종 수치(방어도, 치명타 확률 등). 거래소 장비 필터(equipment_filters)로 검색한다.
    /// 2027-01-01 매물로 확인: 방어도·회피·에너지 보호막은 타락하지 않은 퀄리티 20% 미만이면 퀄리티 20%로 환산한 값과 비교된다.
    /// </summary>
    internal sealed class FinalStat
    {
        internal const string Armour = "ar", Evasion = "ev", EnergyShield = "es", Block = "block", Critical = "crit", Spirit = "spirit";

        // 거래소 id, 화면 이름, 복사한 글의 이름들
        private static readonly string[][] sStats =
        {
            new[] { Armour, "방어도", "방어도", "Armour" },
            new[] { Evasion, "회피", "회피", "Evasion Rating", "Evasion" },
            new[] { EnergyShield, "에너지 보호막", "에너지 보호막", "Energy Shield" },
            new[] { Block, "막기 확률", "막기 확률", "Block chance", "Block Chance" },
            new[] { Critical, "치명타 확률", "치명타 명중 확률", "치명타 확률", "Critical Hit Chance" },
            new[] { Spirit, "정신력", "정신력", "Spirit" }
        };

        internal string Id { get; private set; }
        internal string Label { get; private set; }
        internal double Shown { get; private set; }     // 게임에 보이는 값
        internal double Value { get; private set; }     // 거래소가 비교하는 값
        internal bool IsConverted { get; private set; } // 퀄리티 20%로 환산했는지

        /// <summary>검색 최솟값. 거래소는 반올림 전 값으로 환산하므로 자기 자신이 빠지지 않게 1을 더 뺀다.</summary>
        internal double SearchMin { get { return IsConverted ? Math.Max(0, Math.Floor(Value) - 1) : Value; } }

        /// <summary>"정확히" 검색의 최댓값. 환산했으면 위아래 오차 1과 내림을 더한다.</summary>
        internal double GetExactMax(double min) { return IsConverted ? min + 3 : min; }

        /// <summary>복사한 글에서 최종 수치를 읽는다. quality는 숫자만 남긴 퀄리티("" = 없음).</summary>
        internal static List<FinalStat> Parse(string itemText, string quality, bool corrupted)
        {
            double.TryParse(quality, NumberStyles.Any, CultureInfo.InvariantCulture, out double qualityValue);
            List<FinalStat> result = new List<FinalStat>();
            foreach (string line in (itemText ?? "").Split('\n'))
            {
                Match match = Regex.Match(line.Trim(), @"^([^:]+): ([0-9][0-9,]*(?:\.[0-9]+)?)%?(?: \(augmented\))?$");
                if (!match.Success) continue;
                string[] stat = Array.Find(sStats, s => Array.IndexOf(s, match.Groups[1].Value, 2) > 0);
                if (stat == null || result.Exists(r => r.Id == stat[0])) continue;

                double shown = double.Parse(match.Groups[2].Value.Replace(",", ""), CultureInfo.InvariantCulture);
                if (shown <= 0) continue;
                bool convert = IsDefence(stat[0]) && !corrupted && qualityValue < 20;
                result.Add(new FinalStat { Id = stat[0], Label = stat[1], Shown = shown, IsConverted = convert, Value = convert ? shown * 120 / (100 + qualityValue) : shown });
            }
            return result;
        }

        internal static bool IsDefence(string id) { return id == Armour || id == Evasion || id == EnergyShield; }
    }
}
