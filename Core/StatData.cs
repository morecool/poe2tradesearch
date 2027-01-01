using System;
using System.Collections.Generic;

namespace Poe2TradeSearch
{
    /// <summary>거래소에서 받은 옵션 목록(data/stats)을 앱에서 쓰는 형태로 다듬는다.</summary>
    internal static class StatData
    {
        internal static void Prepare(PoeData data, bool isKorean)
        {
            // 빈 그룹이 와도 나머지는 처리한다. 여기서 실패하면 자동 갱신이 매번 실패한다.
            DataResult[] groups = Array.FindAll(data.Result, x => x?.Entries != null && x.Entries.Length > 0);

            foreach (DataResult group in groups)
            {
                string type = group.Entries[0].Type ?? "";
                if (RS.lFilterType.ContainsKey(type)) group.Label = RS.lFilterType[type];
                if (type != "monster") continue;
                foreach (DataEntrie entry in group.Entries) entry.Text = entry.Text.Replace(" (×#)", "");
            }

            string local = isKorean ? "(특정)" : " (Local)";
            foreach (KeyValuePair<string, byte> stat in RS.lParticular)
                foreach (DataResult group in groups)
                {
                    DataEntrie entry = Find(group, stat.Key);
                    if (entry == null) continue;
                    entry.Text = entry.Text.Replace(local, "");
                    entry.Part = stat.Value == 1 ? "weapon" : "armour";
                }

            foreach (string stat in RS.lDisable.Keys)
                foreach (DataResult group in groups)
                {
                    DataEntrie entry = Find(group, stat);
                    if (entry == null) continue;
                    entry.Text = "__DISABLE__";
                    entry.Part = "Disable";
                }
        }

        private static DataEntrie Find(DataResult group, string stat)
        {
            return Array.Find(group.Entries, x => x.Id.Substring(x.Id.IndexOf(".") + 1) == stat);
        }
    }
}
