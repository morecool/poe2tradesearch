using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace Poe2TradeSearch
{
    public partial class WinMain : Window
    {
        private void ResetControls()
        {
            tbLinksMin.Text = "";
            tbSocketMin.Text = "";
            tbLinksMax.Text = "";
            tbSocketMax.Text = "";
            tbLvMin.Text = "";
            tbLvMax.Text = "";
            tbReqLvMin.Text = "";
            tbReqLvMax.Text = "";
            tbQualityMin.Text = "";
            tbQualityMax.Text = "";
            tkDetail.Text = "";

            lbDPS.Content = "";
            Synthesis.Content = "결합";

            cbRarity.Items.Clear();
            cbRarity.Items.Add("모두");
            cbRarity.Items.Add(mParserData.Rarity.Entries[0].Text[0]);
            cbRarity.Items.Add(mParserData.Rarity.Entries[1].Text[0]);
            cbRarity.Items.Add(mParserData.Rarity.Entries[2].Text[0]);
            cbRarity.Items.Add(mParserData.Rarity.Entries[3].Text[0]);

            cbAiiCheck.IsChecked = false;
            ckLv.IsChecked = false;
            ckReqLv.IsChecked = false;
            ckQuality.IsChecked = false;
            ckSocket.IsChecked = false;
            ckUnidentify.IsChecked = false;
            Synthesis.IsChecked = false;

            cbInfluence1.SelectedIndex = 0;
            cbInfluence2.SelectedIndex = 0;
            cbInfluence1.BorderThickness = new Thickness(1);
            cbInfluence2.BorderThickness = new Thickness(1);

            cbCorrupt.SelectedIndex = 0;
            cbCorrupt.BorderThickness = new Thickness(1);
            cbCorrupt.FontWeight = FontWeights.Normal;
            cbCorrupt.ClearValue(Control.ForegroundProperty);

            cbOrbs.SelectionChanged -= CbOrbs_SelectionChanged;
            int exIdx = cbOrbs.Items.IndexOf("엑잘티드 오브");
            cbOrbs.SelectedIndex = exIdx >= 0 ? exIdx : 0;
            cbOrbs.SelectionChanged += CbOrbs_SelectionChanged;

            cbOrbs.FontWeight = FontWeights.Normal;
            cbSplinters.FontWeight = FontWeights.Normal;

            ckLv.Content = "아이템 레벨";
            ckLv.FontWeight = FontWeights.Normal;
            ckLv.ClearValue(Control.ForegroundProperty);
            ckLv.ClearValue(Control.BorderBrushProperty);
            ckQuality.FontWeight = FontWeights.Normal;
            ckQuality.ClearValue(Control.ForegroundProperty);
            ckQuality.ClearValue(Control.BorderBrushProperty);

            tabControl1.SelectedIndex = 0;
            cbPriceListCount.SelectedIndex = (int)Math.Ceiling(mConfigData.Options.SearchPriceCount / 20) - 1;
            tbPriceFilterMin.Text = mConfigData.Options.SearchPriceMin > 0 ? mConfigData.Options.SearchPriceMin.ToString() : "";

            mItemMods.Clear();
            for (int i = 0; i < 10; i++)
            {
                ((ComboBox)this.FindName("cbOpt" + i)).Items.Clear();
                // ((ComboBox)this.FindName("cbOpt" + i)).ItemsSource = new List<FilterEntrie>();
                ((ComboBox)this.FindName("cbOpt" + i)).DisplayMemberPath = "Name";
                ((ComboBox)this.FindName("cbOpt" + i)).SelectedValuePath = "Name";

                ((TextBox)this.FindName("tbOpt" + i)).Text = "";
                ((TextBox)this.FindName("tbOpt" + i)).ClearValue(Control.BackgroundProperty);
                ((TextBox)this.FindName("tbOpt" + i)).ToolTip = ((TextBox)this.FindName("tbOpt" + i + "_0")).ToolTip = null;
                ((TextBox)this.FindName("tbOpt" + i + "_0")).Text = "";
                ((TextBox)this.FindName("tbOpt" + i + "_1")).Text = "";
                ((CheckBox)this.FindName("tbOpt" + i + "_2")).IsEnabled = true;
                ((CheckBox)this.FindName("tbOpt" + i + "_2")).IsChecked = false;
                ((TextBlock)this.FindName("tbOpt" + i + "_T")).Text = ""; // 등급 컬럼 초기화
                ((CheckBox)this.FindName("tbOpt" + i + "_3")).IsChecked = false;
                ((CheckBox)this.FindName("tbOpt" + i + "_3")).Visibility = Visibility.Hidden;
                ((CheckBox)this.FindName("tbOpt" + i + "_3")).ToolTip = TotalResistanceTip;
                ((FrameworkElement)this.FindName("tbOpt" + i + "_T")).ToolTip = null;
                SetFilterObjectColor(i, null);
                ShowOptionBar(i, OptionKind.Other);
            }
        }

        // 옵션 줄 맨 앞의 색 막대. 공식 거래소처럼 접두어는 빨강, 접미어는 파랑이다.
        private void ShowOptionBar(int index, OptionKind kind, string tip = null)
        {
            Border bar = (Border)this.FindName("tbOpt" + index + "_B");
            string color = kind == OptionKind.Prefix ? "AppPrefix" : kind == OptionKind.Suffix ? "AppSuffix" : kind == OptionKind.Implicit ? "AppImplicit" : null;
            bar.Visibility = color == null ? Visibility.Collapsed : Visibility.Visible;
            if (color == null) return;
            bar.SetResourceReference(Border.BackgroundProperty, color);
            bar.ToolTip = tip ?? (kind == OptionKind.Prefix ? "접두어" : kind == OptionKind.Suffix ? "접미어" : "고정");
        }

        // resourceKey = 테마 색 이름 (App.xaml). null이면 기본 테두리로 되돌린다.
        private void SetFilterObjectColor(int index, string resourceKey)
        {
            foreach (string suffix in new[] { "_0", "_1", "_2", "_3" })
            {
                Control control = (Control)this.FindName("tbOpt" + index + suffix);
                if (resourceKey == null) control.ClearValue(Control.BorderBrushProperty);
                else control.SetResourceReference(Control.BorderBrushProperty, resourceKey);
            }
        }

        // 내용이 없는 옵션 줄은 접어서 창 높이를 줄인다.
        private void UpdateOptionRows()
        {
            bool any = false;
            for (int i = 0; i < 10; i++)
            {
                bool used = ((ComboBox)this.FindName("cbOpt" + i)).Items.Count > 0 || ((TextBox)this.FindName("tbOpt" + i)).Text != "";
                ((UIElement)this.FindName("rowOpt" + i)).Visibility = used ? Visibility.Visible : Visibility.Collapsed;
                any |= used;
            }
            rowOptHeader.Visibility = any ? Visibility.Visible : Visibility.Collapsed;
        }

        private static System.Windows.Media.SolidColorBrush ToBrush(string hex)
        {
            var brush = new System.Windows.Media.SolidColorBrush((System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(hex));
            brush.Freeze();
            return brush;
        }

        // 위쪽 이름 띠. 이름이 없는 아이템(일반·화폐 등)은 베이스 한 줄만 보여 준다.
        private void ShowItemName(string name, string type, string rarityId)
        {
            string[] colors = Theme.ItemBand(rarityId);
            bdItem.Background = ToBrush(colors[0]);
            tbItemName.Foreground = tbItemType.Foreground = ToBrush(colors[1]);
            bdItem.BorderBrush = ToBrush(colors[2]);

            bool isBoth = name != "" && type != "" && name != type;
            tbItemName.Text = name != "" ? name : type;
            tbItemType.Text = isBoth ? type : "";
            tbItemType.Visibility = isBoth ? Visibility.Visible : Visibility.Collapsed;
        }

        // ── 가격 칸 ──

        /// <summary>검색 중, 오류, 안내처럼 가격이 아닌 문구를 보여 준다.</summary>
        private void SetPriceStatus(string text)
        {
            tkPriceAmount.Visibility = Visibility.Collapsed;
            tkPriceInfo.Text = text;
            tkPriceInfo.FontSize = 15;
            tkPriceNext.Text = "";
            tkPriceSummary.Text = "";
            RepaintSoon();
        }

        /// <summary>최저가를 크게, 다음으로 싼 매물 4개를 한 줄로 보여 준다.</summary>
        private void ShowPrice(List<PriceTag> prices, int total, string summary)
        {
            tkPriceAmount.Text = prices[0].Amount;
            tkPriceAmount.Visibility = Visibility.Visible;
            tkPriceInfo.Text = prices[0].Currency;
            tkPriceInfo.FontSize = 20;
            tkPriceNext.Text = string.Join("    ", prices.Skip(1).Take(4).Select(x => x.Amount + " " + ShortenCurrencyName(x.Currency)));
            tkPriceCount.Text = "매물 " + total.ToString("N0") + (total >= 100000 ? "개 이상" : "개");
            tkPriceSummary.Text = summary;
            RepaintSoon();
        }

        // 조건을 바꾼 뒤에는 떠 있는 시세가 이전 조건의 것이므로 흐리게 한다.
        private void SetPriceStale(bool isStale)
        {
            pnPrice.Opacity = tkPriceNext.Opacity = tkPriceCount.Opacity = isStale ? 0.45 : 1;
        }

        private sealed class PriceTag
        {
            internal string Amount;
            internal string Currency;
        }

        // ── 검색 조건 막대 ──

        private bool mScorePending = false;

        // 여러 칸이 한꺼번에 바뀌어도 한 번만 계산하도록 미뤄서 부른다.
        private void RefreshScoreLater()
        {
            if (mScorePending) return;
            mScorePending = true;
            Dispatcher.BeginInvoke(DispatcherPriority.Background, (Action)delegate ()
            {
                mScorePending = false;
                RefreshScore();
            });
        }

        private void RefreshScore()
        {
            bool canSearch = mItemBaseName != null && mItemBaseName.Ids != null && bdExchange.Visibility != Visibility.Visible;
            JsonData data = null;
            try
            {
                bool hasUnknownStat;
                if (canSearch) data = BuildQuery(GetItemOptions(), out hasUnknownStat);
            }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine("점수 계산 실패: " + ex.Message); }

            pnScore.Visibility = data == null ? Visibility.Collapsed : Visibility.Visible;
            if (data == null) return;

            int score = TradeQuery.EstimateScore(data);
            bool isOver = score > TradeQuery.ScoreLimit || mTooManyConditions;
            tkScore.Text = "검색 조건 " + score + " / " + TradeQuery.ScoreLimit + (isOver ? "  옵션을 줄이세요" : "");
            tkScore.SetResourceReference(TextBlock.ForegroundProperty, isOver ? "AppDanger" : "AppSubText");
            bdScore.SetResourceReference(Border.BackgroundProperty, isOver ? "AppDanger" : "AppAccent");
            double used = Math.Min(score, TradeQuery.ScoreLimit);
            colScoreUsed.Width = new GridLength(used, GridUnitType.Star);
            colScoreLeft.Width = new GridLength(TradeQuery.ScoreLimit - used, GridUnitType.Star);
        }

        private void SetSearchButtonText(bool is_kor)
        {
            bool isExchange = bdExchange.Visibility == Visibility.Visible && (cbOrbs.SelectedIndex > 0 || cbSplinters.SelectedIndex > 0);
            btnSearch.Content = (is_kor ? "" : "글로벌 ") + "거래소에서 " + (isExchange ? "대량 " : "") + "찾기";
        }

        private readonly List<FinalStat> mFinalStats = new List<FinalStat>(); // 화면에 표시 중인 장비의 최종 수치
        private WeaponDps mWeaponDps = null; // 화면에 표시 중인 무기의 DPS

        private void ShowWeaponDps(WeaponDps dps)
        {
            mWeaponDps = dps;
            int digits = dps.IsConvertedToQuality20 ? 1 : 2;
            lbDPS.Content = "물리 " + Math.Round(dps.Physical, digits).ToString() +
                            " + 원소 " + Math.Round(dps.Elemental, digits).ToString() +
                            " = DPS " + Math.Round(dps.Total, digits).ToString() +
                            (dps.IsConvertedToQuality20 ? " (퀄리티 20 기준)" : "");
        }

        /// <summary>
        /// 베이스명 → 카테고리. Parser.txt는 고정 목록이라 신규 베이스(예: 시간 셉터)가 빠져 있으므로,
        /// 없으면 자동 갱신되는 거래소 아이템 목록에서 찾는다.
        /// 장비 외에는 희귀도가 화폐/젬일 때만 해당 목록을 본다. 지도류는 카테고리 유무로 다른 처리 경로를 타므로 제외한다.
        /// </summary>
        private ParserDictionary FindCategory(string baseName, byte z, string rarityId)
        {
            if (string.IsNullOrEmpty(baseName)) return null;

            ParserDictionary known = Array.Find(mParserData.Category.Entries, x => x.Text[z] == baseName);
            if (known != null) return known;

            DataResult[] groups = mItemsData[z]?.Result;
            if (groups == null) return null;

            foreach (DataResult group in groups)
            {
                bool isEquipment = group.Id == "weapon" || group.Id == "armour" || group.Id == "accessory";
                bool isCurrencyOrGem = (group.Id == "currency" || group.Id == "gem") && group.Id == rarityId;
                if (!isEquipment && !isCurrencyOrGem) continue;
                if (group.Entries != null && Array.Exists(group.Entries, x => x.Type == baseName))
                    return new ParserDictionary { Id = group.Id, Key = group.Id, Text = new string[] { baseName, baseName } };
            }
            return null;
        }

        // 한/영 아이템 목록의 위치 대응표 (KO 위치 → EN 위치, 모르면 -1). 목록이 갱신되면 다시 만든다.
        private readonly Dictionary<string, int[]> mItemIndexMaps = new Dictionary<string, int[]>();
        private PoeData[] mItemIndexMapSource = null;

        /// <summary>
        /// 아이템 목록 위치를 반대 언어 목록의 위치로 바꾼다. 대응을 확신할 수 없으면 -1.
        /// </summary>
        private int ToOtherLangIndex(int cateIdx, int itemIdx, byte z)
        {
            if (cateIdx < 0 || itemIdx < 0) return -1;

            if (!ReferenceEquals(mItemIndexMapSource, mItemsData))
            {
                mItemIndexMaps.Clear();
                mItemIndexMapSource = mItemsData;
            }

            string groupId = mItemsData[z].Result[cateIdx].Id;
            int[] map;
            if (!mItemIndexMaps.TryGetValue(groupId, out map))
            {
                DataResult ko = Array.Find(mItemsData[0].Result, x => x.Id == groupId);
                DataResult en = Array.Find(mItemsData[1].Result, x => x.Id == groupId);
                map = BuildItemIndexMap(ko?.Entries, en?.Entries);
                mItemIndexMaps[groupId] = map;
            }

            if (z == 0) return itemIdx < map.Length ? map[itemIdx] : -1;
            return Array.IndexOf(map, itemIdx);
        }

        /// <summary>
        /// 영문은 다르지만 한글 번역이 같은 베이스(예: Tense/Taut Crossbow)는 한국 목록에서 하나로 합쳐져 뒤쪽 위치가 밀린다.
        /// 고유 아이템의 베이스와 화폐 ID로 확실한 짝(기준점)을 잡고, 그 사이는 밀린 양으로 채운다.
        /// </summary>
        private int[] BuildItemIndexMap(DataEntrie[] ko, DataEntrie[] en)
        {
            if (ko == null || en == null) return new int[0];

            int[] map = new int[ko.Length];
            for (int i = 0; i < map.Length; i++) map[i] = ko.Length == en.Length ? i : -1;
            if (ko.Length == en.Length) return map;

            List<int> koBase = new List<int>(), koUnique = new List<int>(), enBase = new List<int>(), enUnique = new List<int>();
            for (int i = 0; i < ko.Length; i++) (string.IsNullOrEmpty(ko[i].Name) ? koBase : koUnique).Add(i);
            for (int i = 0; i < en.Length; i++) (string.IsNullOrEmpty(en[i].Name) ? enBase : enUnique).Add(i);

            Dictionary<string, string> pairs = new Dictionary<string, string>(); // KO 베이스명 → EN 베이스명
            if (koUnique.Count == enUnique.Count)
            {
                for (int i = 0; i < koUnique.Count; i++)
                {
                    map[koUnique[i]] = enUnique[i];
                    pairs[ko[koUnique[i]].Type ?? ""] = en[enUnique[i]].Type ?? "";
                }
            }

            if (mStaticData[0]?.Result != null && mStaticData[1]?.Result != null)
            {
                Dictionary<string, string> enTextById = new Dictionary<string, string>();
                foreach (DataResult group in mStaticData[1].Result)
                    foreach (DataEntrie entry in group.Entries ?? new DataEntrie[0])
                        if (!string.IsNullOrEmpty(entry.Id)) enTextById[entry.Id] = entry.Text ?? "";
                foreach (DataResult group in mStaticData[0].Result)
                    foreach (DataEntrie entry in group.Entries ?? new DataEntrie[0])
                    {
                        string enText;
                        if (!string.IsNullOrEmpty(entry.Id) && !string.IsNullOrEmpty(entry.Text) && !pairs.ContainsKey(entry.Text)
                            && enTextById.TryGetValue(entry.Id, out enText)) pairs[entry.Text] = enText;
                    }
            }

            Dictionary<string, int> enPos = new Dictionary<string, int>();
            for (int i = 0; i < enBase.Count; i++) enPos[en[enBase[i]].Type ?? ""] = i;

            int prev = -1, prevOffset = 0;
            for (int i = 0; i <= koBase.Count; i++)
            {
                int offset;
                if (i == koBase.Count)
                {
                    offset = enBase.Count - koBase.Count;
                }
                else
                {
                    string enType;
                    int pos;
                    if (!pairs.TryGetValue(ko[koBase[i]].Type ?? "", out enType) || !enPos.TryGetValue(enType, out pos)) continue;
                    offset = pos - i;
                    map[koBase[i]] = enBase[pos];
                }
                FillBetweenAnchors(map, ko, en, koBase, enBase, prev + 1, i, prevOffset, offset);
                prev = i;
                prevOffset = offset;
            }

            // 위 방법으로 갈리지 않는 이름은 확인된 영문명으로 잇는다.
            foreach (int i in koBase)
            {
                string enType;
                int pos;
                if (map[i] == -1 && RS.lBaseNameEN.TryGetValue(ko[i].Type ?? "", out enType) && enPos.TryGetValue(enType, out pos))
                    map[i] = enBase[pos];
            }

            return map;
        }

        // 기준점 사이 [from, to) 채우기. 양 끝의 밀린 양이 같으면 그대로, 1칸 차이면 이름 형태가 가장 잘 맞는 경계를 찾는다.
        // 경계 후보가 여럿이라 갈리는 항목은 엉뚱한 아이템으로 검색되지 않도록 -1로 둔다.
        private static void FillBetweenAnchors(int[] map, DataEntrie[] ko, DataEntrie[] en, List<int> koBase, List<int> enBase, int from, int to, int offset1, int offset2)
        {
            if (offset1 == offset2)
            {
                for (int i = from; i < to; i++)
                    if (i + offset1 >= 0 && i + offset1 < enBase.Count) map[koBase[i]] = enBase[i + offset1];
                return;
            }
            if (offset2 - offset1 != 1) return;

            Func<int, int, int> mismatch = (i, offset) =>
                i + offset < 0 || i + offset >= enBase.Count
                || BaseNameShape(ko[koBase[i]].Type) != BaseNameShape(en[enBase[i + offset]].Type) ? 1 : 0;

            int cost = 0;
            for (int i = from; i < to; i++) cost += mismatch(i, offset2);

            // cut 앞은 offset1, cut부터는 offset2
            int best = cost, firstCut = from, lastCut = from;
            for (int cut = from + 1; cut <= to; cut++)
            {
                cost += mismatch(cut - 1, offset1) - mismatch(cut - 1, offset2);
                if (cost < best) { best = cost; firstCut = cut; lastCut = cut; }
                else if (cost == best) lastCut = cut;
            }

            for (int i = from; i < firstCut; i++) map[koBase[i]] = enBase[i + offset1];
            for (int i = lastCut; i < to; i++) map[koBase[i]] = enBase[i + offset2];
        }

        // 언어와 무관하게 비교할 수 있는 이름의 형태: 룬벼림/룬숙련 접두, 끝의 로마 숫자(젬 단계).
        private static string BaseNameShape(string type)
        {
            string name = type ?? "";
            if (name.StartsWith("룬벼림 ") || name.StartsWith("Runeforged ")) return "forged";
            if (name.StartsWith("룬숙련 ") || name.StartsWith("Runemastered ")) return "mastered";
            return Regex.Match(name, @" (I{1,3}|IV|V)$").Value;
        }

        // "최저값"에서 "정확히"로 바꿀 때 실제 수치를 되찾기 위한 원문
        private string mLastItemText = "";
        private bool mParsedWithMinTier = false;

        // "정확히"를 끌 때 되돌릴 행별 원래 상태
        private sealed class ExactRowState
        {
            internal string Max;
            internal int TypeIndex;      // 바꾸기 전 옵션 종류
            internal int ExactTypeIndex; // "정확히"가 고른 종류. 그 뒤 사용자가 바꿨으면 되돌리지 않는다.
            internal bool? TotalResistance;
            internal string ExactMax;    // 자동으로 채운 최대값. 칸의 값이 이와 다르면 사용자가 고친 것이다.
        }
        private readonly ExactRowState[] mExactRows = new ExactRowState[10];
        private bool mExactUpdating = false; // 코드가 ckExact를 바꾸는 중 (토글 처리 생략)
        private bool mSkipAutoSearch = false; // 다시 파싱만 하고 검색은 하지 않는다

        private void SetExactChecked(bool value)
        {
            mExactUpdating = true;
            try { ckExact.IsChecked = value; }
            finally { mExactUpdating = false; }
        }

        // 유사(pseudo)는 다른 옵션까지 더한 총합이라 이 줄의 수치로 상한을 두지 않는다.
        private string GetExactMax(ComboBox cbOpt, string minText)
        {
            string id = (cbOpt.SelectedItem as FilterEntrie)?.ID ?? "";
            if (minText == "" || id.StartsWith("pseudo.")) return "";
            if (!id.StartsWith("equip.")) return minText;
            FinalStat stat = mFinalStats.Find(f => "equip." + f.Id == id);
            if (stat != null) return stat.GetExactMax(StrToDouble(minText)).ToString();
            return mWeaponDps.GetExactMax(id.Substring("equip.".Length), StrToDouble(minText)).ToString();
        }

        // "정확히"가 켜진 동안 최소값이나 옵션 종류를 바꾸면 최대값도 맞춘다. 직접 고친 최대값은 그대로 둔다.
        private void AttachExactRowHandlers()
        {
            for (int i = 0; i < mExactRows.Length; i++)
            {
                int row = i;
                ComboBox cbOpt = (ComboBox)this.FindName("cbOpt" + i);
                TextBox tbMin = (TextBox)this.FindName("tbOpt" + i + "_0");
                TextBox tbMax = (TextBox)this.FindName("tbOpt" + i + "_1");

                Action sync = () =>
                {
                    ExactRowState state = mExactRows[row];
                    if (state == null || tbMax.Text != state.ExactMax) return;
                    tbMax.Text = state.ExactMax = GetExactMax(cbOpt, tbMin.Text.Trim());
                };
                tbMin.TextChanged += (s, e) => sync();
                cbOpt.SelectionChanged += (s, e) => sync();
            }
        }

        /// <summary>
        /// 옵션 행의 최대값을 최소값과 같게 채우거나(on) 원래대로 되돌린다(off).
        /// </summary>
        private void ApplyExactRows(bool on)
        {
            for (int i = 0; i < mExactRows.Length; i++)
            {
                ComboBox cbOpt = (ComboBox)this.FindName("cbOpt" + i);
                TextBox tbMax = (TextBox)this.FindName("tbOpt" + i + "_1");
                CheckBox ckTotalRes = (CheckBox)this.FindName("tbOpt" + i + "_3");

                if (!on)
                {
                    ExactRowState saved = mExactRows[i];
                    mExactRows[i] = null;
                    if (saved == null) continue;
                    tbMax.Text = saved.Max;
                    if (cbOpt.SelectedIndex == saved.ExactTypeIndex && saved.TypeIndex < cbOpt.Items.Count) cbOpt.SelectedIndex = saved.TypeIndex;
                    ckTotalRes.IsChecked = saved.TotalResistance;
                    continue;
                }

                string minText = ((TextBox)this.FindName("tbOpt" + i + "_0")).Text.Trim();
                if (mExactRows[i] != null || cbOpt.SelectedIndex < 0 || minText == "") continue;

                ExactRowState state = new ExactRowState { Max = tbMax.Text, TypeIndex = cbOpt.SelectedIndex, TotalResistance = ckTotalRes.IsChecked };

                // 유사(pseudo)와 저항 합산은 고정·증강 옵션까지 더한 총합이라 이 줄의 수치와 다를 수 있다 → 실제 옵션으로 검색.
                ckTotalRes.IsChecked = false;
                if (((FilterEntrie)cbOpt.SelectedItem).ID.StartsWith("pseudo."))
                {
                    int real = -1;
                    for (int n = 0; n < cbOpt.Items.Count; n++)
                    {
                        string id = ((FilterEntrie)cbOpt.Items[n]).ID;
                        if (id.StartsWith("explicit.")) { real = n; break; }
                        if (real == -1 && !id.StartsWith("pseudo.")) real = n;
                    }
                    if (real > -1) cbOpt.SelectedIndex = real;
                }
                state.ExactTypeIndex = cbOpt.SelectedIndex;
                mExactRows[i] = state;
                tbMax.Text = state.ExactMax = GetExactMax(cbOpt, minText);
            }
        }

        /// <summary>
        /// 같은 stat이 여러 줄이면(예: 정확도 218 + 60) 거래소에는 합계(278)로 저장된다.
        /// 비고정(explicit) 조건은 분열·훼손·제작까지 더한 값과 비교된다(2027-01-01 실측).
        /// 정확히 검색에서는 체크하지 않은 줄까지, 평소에는 체크한 줄끼리만 더해 한 조건으로 만든다.
        /// </summary>
        private static void MergeSameStats(List<Itemfilter> filters, bool includeUnchecked)
        {
            for (int i = 0; i < filters.Count; i++)
            {
                Itemfilter target = filters[i];
                if (target.disabled || target.min == 99999) continue;

                for (int j = 0; j < filters.Count; j++)
                {
                    Itemfilter other = filters[j];
                    if (i == j || other.id != target.id || other.min == 99999 || (other.disabled && !includeUnchecked)) continue;
                    target.min += other.min;
                    if (target.max != 99999) target.max = other.max == 99999 ? 99999 : target.max + other.max;
                    other.disabled = other.isMerged = true;
                    other.min = other.max = 99999; // 다시 더해지지 않게
                }
            }
        }

        // 복사한 글에서 읽은 옵션 한 줄. 순서를 정한 뒤 화면에 채운다.
        private sealed class ParsedRow
        {
            internal OptionRow Option;
            internal Itemfilter Filter;
            internal StatMatch Match;          // 아이템 옵션
            internal bool IsCrafted;
            internal string StatId, StatLabel; // 옵션이 아닌 줄(DPS, 경로석 속성, 빈 칸)의 조건
            internal OptionKind BarKind = OptionKind.Other; // 빈 접두어·접미어 줄의 막대 색
            internal int Index = -1;           // 화면의 몇 번째 줄인지. 자리가 없어 빠졌으면 -1
        }

        private void FillOptionRow(ParsedRow row, bool useCraftedType)
        {
            // FindName은 WPF 네임스코프를 매번 뒤지는 비싼 호출 → 컨트롤별 1회만 찾아 재사용. (docs/ctrlc-freeze-parsing-perf.md)
            string name = "tbOpt" + row.Index;
            ComboBox cbOpt = (ComboBox)this.FindName("cbOpt" + row.Index);
            Itemfilter filter = row.Filter;
            StatMatch match = row.Match;

            ((TextBox)this.FindName(name)).Text = filter.text;
            ((TextBox)this.FindName(name + "_0")).Text = filter.min == 99999 ? "" : filter.min.ToString();
            ((TextBox)this.FindName(name + "_1")).Text = filter.max == 99999 ? "" : filter.max.ToString();

            if (match == null)
            {
                cbOpt.Items.Add(new FilterEntrie(row.StatId, row.StatLabel));
                cbOpt.SelectedIndex = 0;
                ((CheckBox)this.FindName(name + "_2")).IsChecked = !filter.disabled;
                ShowOptionBar(row.Index, row.BarKind);
                FinalStat stat = mFinalStats.Find(f => "equip." + f.Id == row.StatId);
                if (stat != null)
                    ((TextBox)this.FindName(name)).ToolTip = ((TextBox)this.FindName(name + "_0")).ToolTip = "베이스와 옵션을 모두 반영한 최종 수치로 찾습니다\n게임 표시 " + stat.Shown
                        + (stat.IsConverted ? ", 퀄리티 20% 환산 " + Math.Round(stat.Value) + " (거래소 기준)" : "");
                return;
            }

            foreach (FilterEntrie candidate in match.Candidates) cbOpt.Items.Add(candidate);

            cbOpt.SelectedValue = RS.lFilterType["crafted"];
            if (!(row.IsCrafted && useCraftedType && cbOpt.SelectedIndex > -1))
            {
                cbOpt.SelectedValue = RS.lFilterType["pseudo"];
                if (cbOpt.SelectedIndex == -1 && cbOpt.Items.Count > 0)
                {
                    string[] id_split = ((FilterEntrie)cbOpt.Items[0]).ID.Split('.');
                    if (id_split.Length == 2 && RS.lPseudo.ContainsKey(id_split[1]))
                        cbOpt.Items.Add(new FilterEntrie("pseudo." + RS.lPseudo[id_split[1]], RS.lFilterType["pseudo"]));
                }

                int selidx = cbOpt.Items.Count == 1 ? 0 : -1;
                // 인첸트, 제작은 다른 곳에서 다시 체크함
                string[] tmps = { !match.HasLocal && mConfigData.Options.AutoSelectPseudo ? "pseudo" : "explicit", "explicit", "fractured" };
                foreach (string tmp in tmps)
                {
                    cbOpt.SelectedValue = RS.lFilterType[tmp];
                    if (cbOpt.SelectedIndex > -1)
                    {
                        selidx = cbOpt.SelectedIndex;
                        break;
                    }
                }
                cbOpt.SelectedIndex = selidx;
            }

            CheckBox chkRes = (CheckBox)this.FindName(name + "_3");
            chkRes.Visibility = match.IsResistance ? Visibility.Visible : Visibility.Hidden;
            if (match.IsResistance && mConfigData.Options.AutoCheckTotalres) chkRes.IsChecked = true;

            // 등급(Tier) 표시: 체크박스(_2) 오른쪽 별도 컬럼 TextBlock(_T)에.
            TextBlock tkTier = (TextBlock)this.FindName(name + "_T");
            tkTier.Text = row.Option.Tier > 0 ? "T" + row.Option.Tier : "";
            if (row.Option.TierCount > 0) tkTier.ToolTip = "전체 " + row.Option.TierCount + "등급 중 " + row.Option.Tier + "등급 (1등급이 최고)";

            ShowOptionBar(row.Index, row.Option.Kind, filter.id == "enchant" ? "인챈트" : null);
        }

        // keep = 계속 체크해 둘 조건. 두 조건에 걸친 저항 줄은 한쪽을 빼도 끄지 않는다.
        private void SetPickChecked(List<ParsedRow> rows, AutoCheckPick pick, bool value, IEnumerable<AutoCheckPick> keep = null)
        {
            foreach (ParsedRow row in rows)
            {
                if (row.Index < 0 || !pick.Rows.Contains(row.Option)) continue;
                if (!value && keep != null && keep.Any(p => p.Rows.Contains(row.Option))) continue;
                ((CheckBox)this.FindName("tbOpt" + row.Index + "_2")).IsChecked = value;
                row.Filter.disabled = !value;
                // 저항이 두 가지 이상이면 합계 하나로 찾아야 조건 하나로 센다.
                if (pick.NeedsTotal) ((CheckBox)this.FindName("tbOpt" + row.Index + "_3")).IsChecked = value;
            }
        }

        // 현재 아이템의 거래소 세부 종류(예: "weapon.twosword"). 유형 검색을 쓸 수 없으면 "".
        private string mItemTypeOption = "";

        private void ItemTextParser(string itemText, bool isWinShow = true)
        {
            string item_category = "";
            string item_name = "";
            string item_type = "";
            string item_rarity = "";
            ParserData PS = mParserData;

            try
            {
                string itemTextNorm = (itemText ?? "").Replace("\r\n", "\n");
                string[] asData = itemTextNorm.Trim().Split(new string[] { "--------" }, StringSplitOptions.None);

                if (asData.Length > 1 && (asData[0].IndexOf(PS.Category.Text[0] + ": ") == 0 || asData[0].IndexOf(PS.Category.Text[1] + ": ") == 0))
                {
                    byte z = (byte)(asData[0].IndexOf(PS.Category.Text[0] + ": ") == 0 ? 0 : 1);
                    // 서버는 항상 한국(0) 고정

                    // 새 아이템은 항상 평소 조건으로 시작한다 (켜 둔 채 잊으면 매물이 없는 것으로 오해하기 쉽다).
                    // ResetControls가 칸을 비우기 전에 행 상태부터 지운다.
                    Array.Clear(mExactRows, 0, mExactRows.Length);
                    SetExactChecked(false);
                    ResetControls();
                    mLastItemText = itemText;
                    mParsedWithMinTier = ckMinTier.IsChecked == true;
                    mItemBaseName = new ItemBaseName();
                    mItemBaseName.LangType = z;

                    string[] asOpt = asData[0].Trim().Split(new string[] { "\r\n", "\n" }, StringSplitOptions.None);

                    item_category = asOpt[0].Split(':')[1].Trim();
                    item_rarity = asOpt[1].Split(':')[1].Trim();

                    item_name = Regex.Replace(asOpt[2] ?? "", @"<<set:[A-Z]+>>", "");
                    if (asOpt.Length > 3 && asOpt[3] != "")
                    {
                        item_type = Regex.Replace(asOpt[3] ?? "", @"<<set:[A-Z]+>>", "");
                    }
                    else
                    {
                        item_type = item_name;
                        item_name = "";
                    }

                    ParserDictionary rarity = Array.Find(PS.Rarity.Entries, x => x.Text[z] == item_rarity);
                    string rarity_id = rarity != null ? rarity.Id : "";

                    ParserDictionary category = FindCategory(item_type, z, rarity_id) ?? FindCategory(item_name, z, rarity_id);

                    // 마법(magic) 아이템은 이름이 "접두 + 베이스 + 접미"라 풀네임으론 category 매칭 실패.
                    // 일반(normal)도 "특출난" 등 품질 접두가 붙어 풀네임 매칭 실패할 수 있음.
                    // 접미(" - "/" of ")를 떼고 접두 토큰을 앞에서 하나씩 벗기며 베이스로 재매칭한다.
                    if (category == null && (rarity_id == "magic" || rarity_id == "normal"))
                    {
                        string baseName = item_type.Split(new string[] { z == 1 ? " of " : " - " }, StringSplitOptions.None)[0].Trim();
                        string[] toks = baseName.Split(' ');
                        for (int i = 0; i < toks.Length && category == null; i++)
                        {
                            string cand = string.Join(" ", toks, i, toks.Length - i);
                            category = FindCategory(cand, z, rarity_id);
                        }
                    }

                    string[] cate_ids = category != null ? category.Id.Split('.') : new string[] { "" };

                    item_rarity = rarity != null ? rarity.Text[0] : item_rarity;

                    string currentTier = "";
                    OptionKind currentAffix = OptionKind.Other; // 현재 { } 헤더의 접두어/접미어
                    string currentModText = "";                 // 현재 { } 헤더에 딸린 모든 줄
                    bool is_prophecy = false;
                    int prefixCount = 0, suffixCount = 0;
                    string currentSectionType = "explicit"; // 현재 { } 헤더 기반 섹션 타입

                    List<Itemfilter> itemfilters = new List<Itemfilter>();          // 화면의 줄과 번호가 같다
                    List<ParsedRow> parsedRows = new List<ParsedRow>();
                    List<AutoCheckPick> autoPicks = new List<AutoCheckPick>();      // 자동으로 체크한 조건 (중요한 순서)
                    bool checkVariable = false;                                     // 고유 아이템: 값이 변하는 옵션만 체크한다
                    List<AutoCheckPick> trimPicks = autoPicks;                      // 한도를 넘으면 뒤에서부터 뺄 조건

                    // 등급과 드문 정도를 아는 마법·희귀 장비만 중요도 순서로 고른다. 나머지는 지정 목록(Parser.txt의 checked)에 있는 옵션을 체크한다.
                    AutoCheckMode checkMode = (AutoCheckMode)mConfigData.Options.AutoCheckMode;
                    List<KeyValuePair<string, double>> waystoneProps = new List<KeyValuePair<string, double>>(); // (클립보드 라벨, 값)

                    Dictionary<string, string> lItemOption = new Dictionary<string, string>()
                    {
                        { PS.Quality.Text[z], "" }, { PS.Level.Text[z], "" }, { PS.ItemLevel.Text[z], "" }, { PS.TalismanTier.Text[z], "" }, { PS.MapTier.Text[z], "" },
                        { PS.Sockets.Text[z], "" }, { PS.PhysicalDamage.Text[z], "" }, { PS.ElementalDamage.Text[z], "" }, { PS.ChaosDamage.Text[z], "" },
                        { PS.AttacksPerSecond.Text[z], "" }, { PS.ShaperItem.Text[z], "" }, { PS.ElderItem.Text[z], "" }, { PS.CrusaderItem.Text[z], "" },
                        { PS.RedeemerItem.Text[z], "" }, { PS.HunterItem.Text[z], "" }, { PS.WarlordItem.Text[z], "" }, { PS.SynthesisedItem.Text[z], "" },
                        { PS.Corrupted.Text[z], "" }, { PS.Unidentified.Text[z], "" }, { PS.MonsterGenus.Text[z], "" }, { PS.MonsterGroup.Text[z], "" },
                        { PS.Vaal.Text[z] + " " + item_type, "" }
                    };
                    string twiceCorruptedKey = z == 1 ? "Twice Corrupted" : "두 번 타락";
                    lItemOption[twiceCorruptedKey] = "";

                    // ── 1) mod 구획 파싱: "--------" 구획별 라인 → 옵션 dict + 필터 UI + itemfilters ──
                    void ParseModSections()
                    {
                    for (int i = 1; i < asData.Length; i++)
                    {
                        currentTier = ""; // Reset tier for each section
                        currentAffix = OptionKind.Other;
                        currentModText = "";
                        asOpt = asData[i].Trim().Split(new string[] { "\r\n", "\n" }, StringSplitOptions.None);

                        // POE2: 같은 섹션에 메타정보+옵션이 함께 있을 수 있으므로 먼저 전체 스캔
                        foreach (string line in asOpt)
                        {
                            if (System.Text.RegularExpressions.Regex.IsMatch(line.Trim(), @"^\{.*접두어")) prefixCount++;
                            else if (System.Text.RegularExpressions.Regex.IsMatch(line.Trim(), @"^\{.*접미어")) suffixCount++;
                            if (line.Trim() == "" || line.Trim().StartsWith("{")) continue;
                            if (line.IndexOf("(rune)") > -1) continue;
                            string[] preTmp = Regex.Replace(line, @" \([\w\s]+\)\: ", ": ").Split(':');
                            if (preTmp.Length > 1)
                            {
                                string pKey = preTmp[0].Trim();
                                string elemDmgKey = PS.ElementalDamage.Text[z];
                                if (pKey == "화염 피해" || pKey == "냉기 피해" || pKey == "번개 피해" ||
                                    pKey == "Fire Damage" || pKey == "Cold Damage" || pKey == "Lightning Damage" ||
                                    pKey == elemDmgKey)
                                {
                                    string val = preTmp[1].Trim();
                                    if (string.IsNullOrEmpty(lItemOption[elemDmgKey]))
                                        lItemOption[elemDmgKey] = val;
                                    else if (!lItemOption[elemDmgKey].Contains(val))
                                        lItemOption[elemDmgKey] += ", " + val;
                                }
                                else if (lItemOption.ContainsKey(pKey) && lItemOption[pKey] == "")
                                    lItemOption[pKey] = preTmp[1].Trim();
                            }
                            else if (lItemOption.ContainsKey(preTmp[0]) && lItemOption[preTmp[0]] == "")
                                lItemOption[preTmp[0]] = "_TRUE_";
                        }

                        for (int j = 0; j < asOpt.Length; j++)
                        {
                            if (asOpt[j].Trim() == "") continue;
                            if (asOpt[j].Trim().StartsWith("{"))
                            {
                                string hdr = asOpt[j].Trim();
                                if (hdr == "{ 향상 }") currentSectionType = "enchant";
                                else if (hdr.StartsWith("{ 고정 속성 부여")) currentSectionType = "implicit";
                                else currentSectionType = "explicit"; // 고유/접두어/접미어 등 나머지는 모두 explicit

                                currentAffix = AutoCheck.AffixOf(hdr);
                                currentModText = "";
                                for (int n = j + 1; n < asOpt.Length && !asOpt[n].Trim().StartsWith("{"); n++)
                                    if (asOpt[n].Trim() != "" && !asOpt[n].Trim().StartsWith("(")) currentModText += (currentModText == "" ? "" : "\n") + asOpt[n].Trim();

                                // Extract tier if present (e.g. "(등급: 6)" or "(Tier: 6)")
                                Match mTier = Regex.Match(hdr, @"\((?:등급|Tier):\s*(\d+)\)", RegexOptions.IgnoreCase);
                                if (mTier.Success)
                                {
                                    currentTier = "T" + mTier.Groups[1].Value;
                                }
                                else
                                {
                                    currentTier = "";
                                }
                                continue;
                            }
                            if (asOpt[j].IndexOf("(rune)") > -1)
                            {
                                // 룬은 줄로 보여 주지 않지만 유사 총합에는 들어간다. "결속됨:" 효과는 다른 stat이라 저절로 빠진다.
                                StatMatch rune = mStatMatchers[z]?.Find(asOpt[j].Replace("(rune)", "").Trim(), cate_ids[0], false);
                                if (rune != null && rune.Min != StatMatch.None) mItemMods.Add(new ItemMod { Stat = rune.StatId, Value = rune.Min, IsHidden = true });
                                continue;
                            }

                            string optLine = Regex.Replace(asOpt[j], @"\s*—\s*변경이 불가능한 값$", "");

                            // 멀티라인 mod: 일부 stat은 거래소 데이터에 2~3줄로 저장됨.
                            // 다음 줄을 하나씩 붙여가며, 데이터에 존재하는 가장 긴 조합을 찾으면 병합.
                            {
                                string accum = optLine.Trim();
                                int consumed = 0; // 채택된, 추가 병합 줄 수 (가장 긴 일치)
                                // 데이터 최대 3줄이지만 여유로 최대 4줄까지 붙여본다.
                                // 중간 조합이 데이터에 없어도(3줄 stat은 앞2줄이 없음) 끝까지 시도.
                                for (int nj = j + 1; nj < asOpt.Length && nj - j <= 4; nj++)
                                {
                                    string nextTrim = asOpt[nj].Trim();
                                    if (nextTrim == "" || nextTrim.StartsWith("{")) break;
                                    accum = accum + "\n" + Regex.Replace(asOpt[nj], @"\s*—\s*변경이 불가능한 값$", "").Trim();
                                    // 색인 조회: accum(원문) 또는 candNorm(숫자→#)이 데이터에 존재하는지.
                                    // 색인 키는 숫자→# + 끝(접미)제거 + 소문자 → 두 형태 모두 같은 키로 귀결.
                                    bool exists = mStatMatchers[z] != null && mStatMatchers[z].Contains(accum);
                                    if (exists) consumed = nj - j; // 일치하면 여기까지 채택 (계속 더 길게도 시도)
                                }
                                if (consumed > 0)
                                {
                                    // 채택된 길이만큼만 다시 병합 (accum이 초과 병합됐을 수 있으므로 재구성)
                                    string merged = optLine.Trim();
                                    for (int m = 1; m <= consumed; m++)
                                        merged += "\n" + Regex.Replace(asOpt[j + m], @"\s*—\s*변경이 불가능한 값$", "").Trim();
                                    optLine = merged;
                                    j += consumed; // 병합한 줄들 건너뜀
                                }
                            }

                            bool isVariable = StatMatcher.HasRollRange(optLine);

                            // 최저값 검색: 같은 등급(tier)의 최소 굴림값으로 바꾼다.
                            if (ckMinTier.IsChecked == true && mStatMatchers[z] != null)
                                optLine = mStatMatchers[z].ToLowestRoll(optLine);

                            string[] asTmp = Regex.Replace(optLine, @" \([\w\s]+\)\: ", ": ").Split(':');
                            string asKey = asTmp[0].Trim();
                            string elemDmgKeyOpt = PS.ElementalDamage.Text[z];
                            if (asTmp.Length > 1 && (asKey == "화염 피해" || asKey == "냉기 피해" || asKey == "번개 피해" ||
                                asKey == "Fire Damage" || asKey == "Cold Damage" || asKey == "Lightning Damage" ||
                                asKey == elemDmgKeyOpt))
                            {
                                string val = asTmp[1].Trim();
                                if (string.IsNullOrEmpty(lItemOption[elemDmgKeyOpt]))
                                    lItemOption[elemDmgKeyOpt] = val;
                                else if (!lItemOption[elemDmgKeyOpt].Contains(val))
                                    lItemOption[elemDmgKeyOpt] += ", " + val;
                            }
                            else if (lItemOption.ContainsKey(asKey))
                            {
                                if (lItemOption[asKey] == "")
                                    lItemOption[asKey] = asTmp.Length > 1 ? asTmp[1].Trim() : "_TRUE_";
                            }
                            else if (cate_ids[0] == "map" && asTmp.Length > 1 && RS.lWaystoneProperty.ContainsKey(asKey))
                            {
                                // 경로석 상단 속성은 아이템 레벨보다 앞 구획이라 stat 매칭을 못 탐 → map_filters 행으로 따로 추가.
                                // 행은 mod 뒤에 붙인다(AddWaystonePropertyRows): 먼저 붙이면 10줄 한도에 mod가 잘린다.
                                Match mVal = Regex.Match(asTmp[1], @"[+-]?[0-9]+(?:\.[0-9]+)?");
                                double val = mVal.Success ? StrToDouble(mVal.Value, 99999) : 99999;
                                waystoneProps.Add(new KeyValuePair<string, double>(asKey, val));
                            }
                            else
                            {
                                if (!is_prophecy && PS.ProphecyItem?.Text != null && asTmp[0].IndexOf(PS.ProphecyItem.Text[z]) == 0)
                                    is_prophecy = true;
                                else if (lItemOption[PS.ItemLevel.Text[z]] != "")
                                {
                                    bool isQuiver = item_category == "화살통" || item_category == "Quiver"
                                                    || item_type.EndsWith("화살통") || item_type.EndsWith("Quiver");
                                    StatMatch match = mStatMatchers[z]?.Find(optLine, cate_ids[0], isQuiver);
                                    if (match != null)
                                    {
                                        bool isFixed = currentSectionType != "explicit";
                                        int tier;
                                        int.TryParse(currentTier.TrimStart('T'), out tier);
                                        parsedRows.Add(new ParsedRow
                                        {
                                            Option = new OptionRow { Kind = isFixed ? OptionKind.Implicit : currentAffix, Text = optLine, ModText = currentModText, Tier = tier, ElementalCount = match.ElementalCount, ChaosCount = match.ChaosCount, IsVariable = isVariable },
                                            Match = match,
                                            IsCrafted = optLine.IndexOf("(crafted)") > -1,
                                            Filter = new Itemfilter { id = currentSectionType, text = match.Entry.Text, max = match.Max, min = match.Min, disabled = true }
                                        });
                                    }
                                }
                            }
                        }
                    }
                    }
                    ParseModSections();

                    // ── 1-1) 경로석 상단 속성 행 ──
                    foreach (KeyValuePair<string, double> prop in waystoneProps)
                        parsedRows.Add(new ParsedRow
                        {
                            Option = new OptionRow { Kind = OptionKind.Property },
                            StatId = "map." + RS.lWaystoneProperty[prop.Key],
                            StatLabel = "경로석",
                            Filter = new Itemfilter { id = "map", text = prop.Key, min = prop.Value, max = 99999, disabled = false }
                        });

                    // ── 2) 빈 접두어/접미어 슬롯 자동 추가 ──
                    // 희귀 장비는 최대 3개씩, 주얼은 최대 2개씩. 마법은 접두/접미 각 1개. 지도는 제외.
                    if ((rarity_id == "rare" || rarity_id == "magic") && cate_ids[0] != "map")
                    {
                        int maxAffix = rarity_id == "magic" ? 1 : (cate_ids[0] == "jewel" ? 2 : 3);
                        Action<int, string, string, OptionKind> addEmpty = (count, id, label, kind) =>
                        {
                            if (count > 0)
                                parsedRows.Add(new ParsedRow
                                {
                                    Option = new OptionRow { Kind = OptionKind.Empty },
                                    BarKind = kind,
                                    StatId = id,
                                    StatLabel = RS.lFilterType["pseudo"],
                                    Filter = new Itemfilter { id = "empty", text = label, min = count, max = 99999, disabled = true }
                                });
                        };
                        addEmpty(maxAffix - prefixCount, "pseudo.pseudo_number_of_empty_prefix_mods", "# 빈 접두어 속성 부여", OptionKind.Prefix);
                        addEmpty(maxAffix - suffixCount, "pseudo.pseudo_number_of_empty_suffix_mods", "# 빈 접미어 속성 부여", OptionKind.Suffix);
                    }

                    int alt_quality = 0;
                    bool is_blight = false;

                    /*
                    //if (is_map || is_currency) is_map_fragment = false;
                    */
                    bool is_map = cate_ids[0] == "map"; // || lItemOption[PS.MapTier.Text[z]] != "";
                    bool is_currency = rarity_id == "currency";
                    bool is_divinationCard = rarity_id == "card";
                    bool is_gem = rarity_id == "gem";
                    // 보조 젬(POE2 신규): "아이템 종류: 보조 젬". trade에 안 잡히고 poe.ninja(LineageSupportGems)에 시세 존재.
                    // → 이름(item_name)으로 ninja/static 매칭되면 화폐처럼 ninja 단일 시세 표시.
                    bool is_supportgem = is_gem && item_category == "보조 젬" && GetExchangeItem(z, item_name) != null;
                    bool is_vaal_gem = is_gem && lItemOption[PS.Vaal.Text[z] + " " + item_type] == "_TRUE_";
                    bool is_detail = is_gem || is_currency || is_divinationCard || is_prophecy;
                    bool is_unIdentify = lItemOption[PS.Unidentified.Text[z]] == "_TRUE_";
                    // 클립보드에 "미확인" 줄 있으면 미확인 체크박스 자동 체크
                    ckUnidentify.IsChecked = is_unIdentify;

                    if (lItemOption.ContainsKey(PS.Sockets.Text[z]) && lItemOption[PS.Sockets.Text[z]] != "")
                    {
                        // POE2: "홈: S S" 형식 — S 개수 = 소켓 수
                        string socket = lItemOption[PS.Sockets.Text[z]];
                        int sckcnt = Regex.Matches(socket, @"\bS\b").Count;
                        if (sckcnt == 0) sckcnt = socket.Trim().Split(new char[]{' '}, StringSplitOptions.RemoveEmptyEntries).Length;
                        tbSocketMin.Text = sckcnt.ToString();
                        tbLinksMin.Text = "";
                        // 홈은 자동 체크하지 않음 (개수만 칸에 채우고, 검색 포함은 사용자가 수동 선택).
                        ckSocket.IsChecked = false;
                    }

                    int item_idx = -1;
                    int cate_idx = category != null ? Array.FindIndex(mItemsData[z].Result, x => x.Id.Equals(category.Key)) : -1;

                    // ── 3) 카테고리/이름 확정: 예언·괴수·일반 분기 → mItemBaseName 채움 ──
                    void ResolveItemBaseName()
                    {
                    if (is_prophecy)
                    {
                        cate_ids = new string[] { "prophecy" };
                        item_rarity = Array.Find(PS.Category.Entries, x => x.Key == "prophecies").Text[z];
                        item_idx = Array.FindIndex(mItemsData[z].Result[cate_idx].Entries, x => x.Type == item_type);
                    }
                    else if (lItemOption[PS.MonsterGenus.Text[z]] != "" && lItemOption[PS.MonsterGroup.Text[z]] != "")
                    {
                        cate_ids = new string[] { "monster", "beast" };
                        cate_idx = Array.FindIndex(mItemsData[z].Result, x => x.Id.Equals("monsters"));
                        item_idx = Array.FindIndex(mItemsData[z].Result[cate_idx].Entries, x => x.Text == item_type);
                        item_rarity = Array.Find(PS.Category.Entries, x => x.Id == "monster.beast").Text[z];
                        item_type = z == 1 || item_idx == -1 ? item_type : mItemsData[1].Result[cate_idx].Entries[item_idx].Type;
                        item_idx = -1; // 야수는 영어로만 검색됨...
                    }
                    else if(cate_idx > -1)
                    {
                        DataResult data = mItemsData[z].Result[cate_idx];

                        if ((is_unIdentify || rarity_id == "normal") && item_type.Length > 4 && item_type.IndexOf(PS.Superior.Text[z] + " ") == 0)
                        {
                            item_type = item_type.Substring(z == 1 ? 9 : 3);
                        }
                        else if (rarity_id == "magic")
                        {
                            item_type = item_type.Split(new string[] { z == 1 ? " of " : " - " }, StringSplitOptions.None)[0].Trim();
                            // 경로석 마법: "산산조각의 경로석 (15등급) 감전의" 처럼 접두+접미가 모두 있으면 " - " 없이 붙음.
                            // "(숫자등급)" 뒤의 접미어만 제거해 "산산조각의 경로석 (15등급)"만 남긴다.
                            item_type = Regex.Replace(item_type, @"(\(\d+등급\))\s+\S+.*$", "$1").Trim();
                        }

                        if (is_gem)
                        {
                            for (int i = 0; i < PS.Gems.Entries.Length; i++)
                            {
                                int pos = item_type.IndexOf(PS.Gems.Entries[i].Text[z] + " ");
                                if (pos == 0)
                                {
                                    alt_quality = i + 1;
                                    item_type = item_type.Substring(PS.Gems.Entries[i].Text[z].Length + 1);
                                }
                            }

                            if (is_vaal_gem && lItemOption[PS.Corrupted.Text[z]] == "_TRUE_")
                            {
                                DataEntrie entries = Array.Find(data.Entries, x => x.Text.Equals(PS.Vaal.Text[z] + " " + item_type));
                                if (entries != null) item_type = entries.Type;
                            }
                        }
                        else if (is_map && item_type.Length > 5)
                        {
                            if (item_type.IndexOf(PS.Blighted.Text[z] + " ") == 0)
                            {
                                is_blight = true;
                                item_type = item_type.Substring(z == 1 ? 9 : 6);
                            }

                            if (item_type.Substring(0, z == 1 ? 7 : 4) == PS.Shaped.Text[z] + " ")
                                item_type = item_type.Substring(z == 1 ? 7 : 4);
                        }
                        else if (lItemOption[PS.SynthesisedItem.Text[z]] == "_TRUE_")
                        {
                            if (item_type.Substring(0, z == 1 ? 12 : 4) == PS.Synthesised.Text[z] + " ")
                                item_type = item_type.Substring(z == 1 ? 12 : 4);
                        }

                        // magic은 접두/접미, normal은 "특출난" 등 품질 접두를 앞에서 벗기며 베이스 재매칭.
                        if (!is_unIdentify && (rarity_id == "magic" || rarity_id == "normal"))
                        {
                            string[] tmp = item_type.Split(' ');

                            if (data != null && tmp.Length > 1)
                            {
                                for (int i = 0; i < tmp.Length - 1; i++)
                                {
                                    tmp[i] = "";
                                    string tmp2 = string.Join(" ", tmp).Trim();

                                    DataEntrie entries = Array.Find(data.Entries, x => x.Type.Equals(tmp2));
                                    if (entries != null)
                                    {
                                        item_type = entries.Type;
                                        break;
                                    }
                                }
                            }
                        }

                        item_idx = Array.FindIndex(mItemsData[z].Result[cate_idx].Entries, x => (x.Type == item_type && (rarity_id != "unique" || x.Name == item_name)));
                    }


                    // 한/영 목록은 길이가 다를 수 있어 같은 위치가 같은 아이템이 아니다. 짝을 모르면 원래 이름을 그대로 쓴다.
                    int other_idx = ToOtherLangIndex(cate_idx, item_idx, z);

                    mItemBaseName.Ids = cate_ids;
                    mItemBaseName.NameEN = z == 1 || other_idx == -1 || rarity_id != "unique" ? item_name : mItemsData[1].Result[cate_idx].Entries[other_idx].Name;
                    mItemBaseName.NameKR = z == 0 || other_idx == -1 || rarity_id != "unique" ? item_name : mItemsData[0].Result[cate_idx].Entries[other_idx].Name;
                    mItemBaseName.TypeEN = z == 1 || other_idx == -1 ? item_type : mItemsData[1].Result[cate_idx].Entries[other_idx].Type;
                    mItemBaseName.TypeKR = z == 0 || other_idx == -1 ? item_type : mItemsData[0].Result[cate_idx].Entries[other_idx].Type;
                    }
                    ResolveItemBaseName();

                    string item_quality = Regex.Replace(lItemOption[PS.Quality.Text[z]], "[^0-9]", "");
                    bool by_type = cate_ids.Length > 1 && (cate_ids[0] == "weapon" || cate_ids[0] == "armour" || cate_ids[0] == "accessory");

                    bool is_fragment = cate_ids.Length > 1 && cate_ids[1] == "fragment";

                    // ── 3-1) 무기 DPS 행 (거래소 equipment_filters). 최솟값은 내림해서 자기 자신이 빠지지 않게. ──
                    if (!is_unIdentify && !is_detail && !is_fragment && cate_ids[0] == "weapon")
                    {
                        WeaponDps dps = WeaponDps.Calculate(
                                lItemOption[PS.PhysicalDamage.Text[z]], lItemOption[PS.ElementalDamage.Text[z]], lItemOption[PS.ChaosDamage.Text[z]],
                                lItemOption[PS.AttacksPerSecond.Text[z]], item_quality,
                                lItemOption[PS.Corrupted.Text[z]] == "_TRUE_" || lItemOption[twiceCorruptedKey] == "_TRUE_"
                            );
                        ShowWeaponDps(dps);

                        string[] dpsIds = { WeaponDps.TotalId, WeaponDps.PhysicalId, WeaponDps.ElementalId };
                        string[] dpsLabels = { "총 DPS", "물리 DPS", "원소 DPS" };
                        for (int d = 0; d < dpsIds.Length; d++)
                        {
                            if (dps.Get(dpsIds[d]) <= 0) continue;
                            parsedRows.Add(new ParsedRow
                            {
                                Option = new OptionRow { Kind = d == 0 ? OptionKind.TotalDps : OptionKind.Dps },
                                StatId = "equip." + dpsIds[d],
                                StatLabel = "DPS",
                                Filter = new Itemfilter { id = "equip", text = dpsLabels[d], min = dps.GetSearchMin(dpsIds[d]), max = 99999, disabled = true }
                            });
                        }
                    }

                    // 방어도·치명타 확률 등의 최종 수치 행
                    mFinalStats.Clear();
                    if (!is_unIdentify && !is_detail && !is_fragment && (cate_ids[0] == "weapon" || cate_ids[0] == "armour"))
                    {
                        mFinalStats.AddRange(FinalStat.Parse(itemTextNorm, item_quality, lItemOption[PS.Corrupted.Text[z]] == "_TRUE_" || lItemOption[twiceCorruptedKey] == "_TRUE_"));
                        foreach (FinalStat stat in mFinalStats)
                            parsedRows.Add(new ParsedRow
                            {
                                Option = new OptionRow { Kind = OptionKind.Final, FinalId = stat.Id },
                                StatId = "equip." + stat.Id,
                                StatLabel = "최종",
                                Filter = new Itemfilter { id = "equip", text = stat.Label, min = stat.SearchMin, max = 99999, disabled = true }
                            });
                    }

                    // ── 3-2) 줄 순서를 정해 화면에 채운다: DPS → 고정 → 접두어 → 접미어 → 나머지 ──
                    void FillOptionRows()
                    {
                        string checkClass;
                        if (cate_ids[0] == "jewel") checkClass = "jewel";
                        else if (!RS.lItemClass.TryGetValue(item_category.Replace(" ", ""), out checkClass)) checkClass = "";

                        AutoCheck autoCheck = mAutoChecks[z];
                        List<OptionRow> options = parsedRows.ConvertAll(r => r.Option);
                        bool canRank = autoCheck != null && autoCheck.Knows(checkClass) && !is_unIdentify && (rarity_id == "rare" || rarity_id == "magic");
                        List<AutoCheckPick> ranked = canRank ? autoCheck.Rank(options, checkClass, checkMode) : new List<AutoCheckPick>();
                        if (!canRank) checkMode = AutoCheckMode.Listed;
                        if (checkMode == AutoCheckMode.Listed) ranked.Clear(); // 접두어·접미어 구분과 등급 수만 쓴다
                        autoPicks = ranked;
                        // 지정 목록은 최종 수치 대신 옵션을 하나씩 체크하므로, 그 옵션도 뺄 수 있게 최종 수치 없이 순서를 매긴다.
                        trimPicks = canRank && checkMode == AutoCheckMode.Listed
                            ? autoCheck.Rank(options.FindAll(o => o.Kind != OptionKind.TotalDps && o.Kind != OptionKind.Final), checkClass, AutoCheckMode.Recommended) : autoPicks;

                        // 옵션 설명({ … })이 없는 글에는 굴림 범위도 없어 구분할 수 없다 → 그때는 모두 체크한다.
                        checkVariable = autoCheck != null && rarity_id == "unique" && mConfigData.Options.AutoCheckUnique && Regex.IsMatch(itemTextNorm, @"^\{ .+ \}", RegexOptions.Multiline);
                        if (checkVariable) autoPicks = trimPicks = autoCheck.PickVariable(options);

                        foreach (OptionRow option in AutoCheck.Arrange(options, ranked, 10))
                        {
                            ParsedRow row = parsedRows.Find(r => r.Option == option);
                            row.Index = itemfilters.Count;
                            FillOptionRow(row, checkMode == AutoCheckMode.Listed && !checkVariable);
                            itemfilters.Add(row.Filter);
                        }
                        foreach (ParsedRow row in parsedRows)
                            if (row.Match != null && row.Filter.min != 99999)
                                mItemMods.Add(new ItemMod { Stat = row.Match.StatId, Value = row.Filter.min, IsHidden = row.Option.Kind == OptionKind.Implicit || row.Index < 0, Row = row.Index });
                        ShowTotalTips();
                    }
                    FillOptionRows();

                    // ── 4) 필터 상세: 디테일 텍스트 or 자동체크/중복제거/DPS ──
                    void ApplyModFilterUi()
                    {
                    if (is_detail || is_fragment)
                    {
                        try
                        {
                            int i = is_fragment ? 1 : (is_gem ? 3 : 2);
                            tkDetail.Text = asData.Length > (i + 1) ? asData[i] + asData[i + 1] : asData[asData.Length - 1];

                            tkDetail.Text = Regex.Replace(
                                tkDetail.Text.Replace(PS.UnstackItems.Text[z], ""),
                                "<(uniqueitem|prophecy|divination|gemitem|magicitem|rareitem|whiteitem|corrupted|default|normal|augmented|size:[0-9]+)>",
                                ""
                            );
                        }
                        catch (Exception ex) { System.Diagnostics.Debug.WriteLine("디테일 텍스트 처리 실패: " + ex.Message); }
                    }
                    else
                    {
                        for (int i = 0; i < itemfilters.Count; i++)
                        {
                            Itemfilter ifilter = itemfilters[i];
                            if (ifilter.id == "equip" || ifilter.id == "empty") continue;
                            bool isNonExplicit = ifilter.id == "implicit" || ifilter.id == "enchant";
                            // 서판 잔여 횟수는 항상 체크한다: 쓰던 서판의 싼 매물이 시세에 섞이지 않게.
                            bool isTabletUses = cate_ids[0] == "map" && ifilter.min != 99999
                                && (ifilter.text.Contains("잔여 사용 횟수") || Regex.IsMatch(ifilter.text, @"# uses? remaining", RegexOptions.IgnoreCase));

                            if (isNonExplicit)
                            {
                                ((ComboBox)this.FindName("cbOpt" + i)).SelectedValue = RS.lFilterType[ifilter.id];
                                if (((ComboBox)this.FindName("cbOpt" + i)).SelectedIndex == -1)
                                {
                                    SetFilterObjectColor(i, "AppDanger");
                                    ((ComboBox)this.FindName("cbOpt" + i)).SelectedValue = RS.lFilterType["implicit"];
                                }

                                ((CheckBox)this.FindName("tbOpt" + i + "_2")).IsChecked = isTabletUses;
                                itemfilters[i].disabled = !isTabletUses;
                            }
                            else if (checkMode == AutoCheckMode.Listed && cate_ids[0] != "" && ((ComboBox)this.FindName("cbOpt" + i)).SelectedIndex > -1)
                            {
                                if ((string)((ComboBox)this.FindName("cbOpt" + i)).SelectedValue != RS.lFilterType["crafted"]
                                    && (isTabletUses || !checkVariable && ((mConfigData.Options.AutoCheckUnique && rarity_id == "unique")
                                    || (Array.Find(mParserData.Checked.Entries, x => {
                                        string cleanIfilterText = ifilter.text.Replace("(특정)", "").Replace(" (Local)", "").Trim();
                                        return (x.Text[z] == ifilter.text || x.Text[z] == cleanIfilterText) && x.Id.IndexOf(cate_ids[0] + "/") > -1;
                                    }) != null))))
                                {
                                    ((CheckBox)this.FindName("tbOpt" + i + "_2")).IsChecked = true;
                                    itemfilters[i].disabled = false;
                                }
                            }
                        }

                        foreach (AutoCheckPick pick in autoPicks) SetPickChecked(parsedRows, pick, true);

                        // 장기는 중복 옵션 제거
                        if (cate_ids.Length > 1 && cate_ids[0] == "monster" && cate_ids[1] == "sample")
                        {
                            for (int i = 0; i < itemfilters.Count; i++)
                            {
                                string txt = ((TextBox)this.FindName("tbOpt" + i)).Text;
                                if (((CheckBox)this.FindName("tbOpt" + i + "_2")).IsEnabled == false) continue;
                                for (int j = 0; j < itemfilters.Count; j++)
                                {
                                    if (i == j) continue;
                                    if (((TextBox)this.FindName("tbOpt" + j)).Text == txt)
                                    {
                                        ((CheckBox)this.FindName("tbOpt" + j + "_2")).IsChecked = false;
                                        ((CheckBox)this.FindName("tbOpt" + j + "_2")).IsEnabled = false;
                                        itemfilters[j].disabled = true;
                                    }
                                }
                            }
                        }
                    }
                    }
                    ApplyModFilterUi();

                    // ── 5) 이름/희귀도/교환·기타 UI 세팅 ──
                    void ApplyItemInfoUi()
                    {
                    ShowItemName(Regex.Replace(mItemBaseName.NameKR, @"\([a-zA-Z\,\s']+\)$", "").Trim(),
                        Regex.Replace(mItemBaseName.TypeKR, @"\([a-zA-Z\,\s']+\)$", "").Trim(), rarity_id);
                    // 거래소 종류를 아는 장비만 종류로 검색할 수 있다. 고유 아이템은 이름이 빠지면 의미가 없어 제외.
                    if (rarity_id == "unique" || !RS.lItemClass.TryGetValue(item_category.Replace(" ", ""), out mItemTypeOption))
                        mItemTypeOption = "";

                    // 마법·희귀 장비는 종류로 검색하는 것이 기본이다. 일반·미확인 장비는 베이스가 가격을 정하므로 켜 둔다.
                    ckSameBase.IsEnabled = mItemTypeOption != "";
                    ckSameBase.IsChecked = mItemTypeOption != "" && (is_unIdentify || (rarity_id != "magic" && rarity_id != "rare"));

                    cbRarity.SelectedValue = item_rarity;
                    if (cbRarity.SelectedIndex == -1)
                    {
                        cbRarity.Items.Clear();
                        cbRarity.Items.Add(item_rarity);
                        cbRarity.SelectedIndex = 0;
                    }
                    else if (TradeQuery.IsAnyRarityByDefault(rarity_id, cate_ids[0], is_unIdentify))
                    {
                        cbRarity.SelectedIndex = 0;
                    }

                    bool Is_exchangeCurrency = ((cate_ids[0] == "currency" || item_category == "지도 조각") && GetExchangeItem(z, item_type) != null) || is_supportgem;
                    // 보조 젬도 ninja 시세 대상 → exchange UI 표시/활성 (일반 젬은 제외)
                    bdExchange.Visibility = (!is_gem || is_supportgem) && (is_detail || Is_exchangeCurrency) ? Visibility.Visible : Visibility.Collapsed;
                    bdExchange.IsEnabled = Is_exchangeCurrency;
                    // 화폐는 조건 칸이 없고, 시세를 자동으로 보여 주므로 다시 검색할 필요도 없다.
                    pnConditions.Visibility = btnRefresh.Visibility = bdExchange.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;

                    if (bdExchange.Visibility != Visibility.Visible)
                    {
                        tbLvMin.Text = Regex.Replace(lItemOption[is_gem ? PS.Level.Text[z] : PS.ItemLevel.Text[z]], "[^0-9]", "");
                        tbReqLvMax.Text = ItemText.RequiredLevel(itemText); // 값만 채우고 체크는 사용자가 한다
                        tbQualityMin.Text = item_quality;

                        string[] Influences = { PS.ShaperItem.Text[z], PS.ElderItem.Text[z], PS.CrusaderItem.Text[z], PS.RedeemerItem.Text[z], PS.HunterItem.Text[z], PS.WarlordItem.Text[z] };
                        for (int i = 0; i < Influences.Length; i++)
                        {
                            if (lItemOption[Influences[i]] == "_TRUE_")
                                cbInfluence1.SelectedIndex = i + 1;
                        }

                        for (int i = 0; i < Influences.Length; i++)
                        {
                            if (cbInfluence1.SelectedIndex != (i + 1) && lItemOption[Influences[i]] == "_TRUE_")
                                cbInfluence2.SelectedIndex = i + 1;
                        }

                        if (lItemOption[PS.Corrupted.Text[z]] == "_TRUE_")
                        {
                            cbCorrupt.BorderThickness = new Thickness(2);
                            cbCorrupt.FontWeight = FontWeights.Bold;
                            cbCorrupt.SetResourceReference(Control.ForegroundProperty, "AppDanger");
                        }
                        else
                        {
                            cbCorrupt.SelectedIndex = 2; // 타락 없음 → "아니오" 자동 설정
                        }

                        Synthesis.IsChecked = (is_map && is_blight) || lItemOption[PS.SynthesisedItem.Text[z]] == "_TRUE_";

                        if (cbInfluence1.SelectedIndex > 0) cbInfluence1.BorderThickness = new Thickness(2);
                        if (cbInfluence2.SelectedIndex > 0) cbInfluence2.BorderThickness = new Thickness(2);

                        if (is_map)
                        {
                            tbLvMin.Text = tbLvMax.Text = lItemOption[PS.MapTier.Text[z]];
                            ckLv.Content = "등급";
                            ckLv.IsChecked = true;
                            Synthesis.Content = "역병";
                        }
                        else if (is_gem)
                        {
                            ckLv.Content = "젬 레벨";
                            ckLv.IsChecked = lItemOption[PS.Level.Text[z]].IndexOf(" (" + PS.Max.Text[z]) > 0;
                            ckQuality.IsChecked = ckLv.IsChecked == true && item_quality != "" && int.Parse(item_quality) > 19;
                        }
                        else if (by_type || cate_ids[0] == "flask")
                        {
                            if (tbQualityMin.Text != "" && int.Parse(tbQualityMin.Text) > (cate_ids[0] == "accessory" ? 4 : 20))
                            {
                                ckQuality.FontWeight = FontWeights.Bold;
                                ckQuality.SetResourceReference(Control.ForegroundProperty, "AppDanger");
                                ckQuality.SetResourceReference(Control.BorderBrushProperty, "AppDanger");
                            }

                            if (by_type)
                            {
                                if (tbLvMin.Text != "" && int.Parse(tbLvMin.Text) > 82)
                                {
                                    ckLv.FontWeight = FontWeights.Bold;
                                    ckLv.SetResourceReference(Control.ForegroundProperty, "AppDanger");
                                    ckLv.SetResourceReference(Control.BorderBrushProperty, "AppDanger");
                                }

                                cbCorrupt.SelectedIndex = mConfigData.Options.AutoSelectCorrupt == "no" ? 2 : (mConfigData.Options.AutoSelectCorrupt == "yes" ? 1 : 0);
                            }
                        }
                    }
                    }
                    ApplyItemInfoUi();

                    // 자동으로 체크한 조건이 거래소 한도를 넘으면 덜 중요한 것부터 뺀다.
                    bool isOverLimit()
                    {
                        bool hasUnknownStat;
                        return TradeQuery.EstimateScore(BuildQuery(GetItemOptions(), out hasUnknownStat)) > TradeQuery.ScoreLimit;
                    }
                    List<AutoCheckPick> kept = new List<AutoCheckPick>(trimPicks);
                    while (kept.Count > 1 && isOverLimit())
                    {
                        AutoCheckPick last = kept[kept.Count - 1];
                        kept.RemoveAt(kept.Count - 1);
                        SetPickChecked(parsedRows, last, false, kept);
                    }
                    // 점수가 큰 조건이 빠져 자리가 남으면, 먼저 뺀 것 중 들어가는 것을 다시 넣는다.
                    int firstRemoved = kept.Count;
                    for (int i = firstRemoved + 1; i < autoPicks.Count; i++)
                    {
                        SetPickChecked(parsedRows, autoPicks[i], true);
                        if (isOverLimit()) SetPickChecked(parsedRows, autoPicks[i], false, kept);
                        else kept.Add(autoPicks[i]);
                    }

                    bdDetail.Visibility = is_detail ? Visibility.Visible : Visibility.Collapsed;
                    UpdateOptionRows();
                    RefreshScoreLater();

                    // ── 6) 검색 실행 + 시세 창 표시 ──
                    void StartSearchAndShow()
                    {
                    if (isWinShow || this.Visibility == Visibility.Visible)
                    {
                        ShowTooManyConditions(false);
                        SetPriceStale(false);

                        // 이전 아이템의 검색을 취소한다. 여기서 취소해야 자동검색이 꺼져 있어도 이전 시세가 새 아이템에 표시되지 않는다.
                        mPriceCts?.Cancel();
                        mLockUpdatePrice = false;

                        // 새 아이템 Ctrl+C → 이전 자동검색 타이머를 멈추고 무조건 새로 검색한다.
                        // (rate limit은 UpdatePrice 내 WaitForRateLimit가 보내기 전에 강제하므로 안전)
                        mAutoSearchTimer.Stop();
                        mAutoSearchTimerCount = 0;

                        // 이전 아이템부터 잰 시간으로 새 결과가 사라지지 않게 한다.
                        RestartHideTimer();
                        mAutoHide.NoteGame(IsGameInFront() ?? true);

                        // 장비에 자동 체크된 옵션이 없으면 시세가 의미 없으므로 사용자가 고른 뒤 검색하게 한다.
                        // 고유(이름)와 경로석(등급)은 옵션이 없어도 조건이 분명하고, 미확인은 고를 옵션이 없다.
                        bool needsManualSearch = (rarity_id == "magic" || rarity_id == "rare") && !is_unIdentify && !is_map
                            && bdExchange.Visibility != Visibility.Visible && !HasCheckedOption();

                        if (mConfigData.Options.AutoSearchDelay > 0 && !mSkipAutoSearch && !needsManualSearch)
                        {
                            if (bdExchange.Visibility == Visibility.Visible && cbOrbs.SelectedIndex >= 0 && mItemBaseName != null)
                            {
                                // 보조 젬은 이름(NameKR)으로 ninja 매칭, 일반 화폐는 TypeKR. NameKR 우선 폴백.
                                ParserDictionary ei1 = (!string.IsNullOrEmpty(mItemBaseName.NameKR) ? GetExchangeItem(0, mItemBaseName.NameKR) : null)
                                                       ?? GetExchangeItem(0, mItemBaseName.TypeKR);
                                ParserDictionary ei2 = GetExchangeItem(0, (string)cbOrbs.SelectedValue);
                                if (ei1 != null && ei2 != null)
                                    UpdatePriceThreadWorker(null, new string[] { ei1.Id, ei2.Id });
                                else
                                    UpdatePriceThreadWorker(GetItemOptions(), null);
                            }
                            else
                            {
                                UpdatePriceThreadWorker(GetItemOptions(), null);
                            }
                        }
                        else
                        {
                            liPrice.Items.Clear();
                            tkPriceCount.Text = "";
                            cbPriceListTotal.Text = "0/0 검색";
                            // 이전 아이템의 시세를 지운다
                            SetPriceStatus(needsManualSearch ? "자동으로 체크된 옵션이 없습니다.\n옵션을 고르고 다시 검색을 누르세요" : (string)tkPriceInfo.Tag);
                        }

                        SetSearchButtonText(RS.ServerLang == 0);
                        this.ShowActivated = false;
                        this.Visibility = Visibility.Visible;
                    }
                    }
                    StartSearchAndShow();
                }
            }
            catch (Exception ex)
            {
                Exception cur = ex;
                while (cur != null)
                {
                    AppLog.Write(string.Format("[PARSER] {0}: {1}\r\n{2}\r\n\r\n", cur.GetType().Name, cur.Message, cur.StackTrace));
                    cur = cur.InnerException;
                }
                ForegroundMessage(String.Format("{0} 에러:  {1}\r\n\r\n", ex.Source, ex.Message), "에러", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private bool HasCheckedOption()
        {
            for (int i = 0; i < 10; i++)
                if (((CheckBox)this.FindName("tbOpt" + i + "_2")).IsChecked == true) return true;
            return false;
        }

        private ItemOption GetItemOptions()
        {
            ItemOption itemOption = new ItemOption();

            itemOption.Corrupt = (byte)cbCorrupt.SelectedIndex;
            itemOption.ChkSocket = ckSocket.IsChecked == true;
            itemOption.ChkQuality = ckQuality.IsChecked == true;
            itemOption.ChkUnidentify = ckUnidentify.IsChecked == true;
            itemOption.ChkLv = ckLv.IsChecked == true;
            itemOption.ChkReqLv = ckReqLv.IsChecked == true;
            itemOption.ByType = mItemTypeOption != "" && ckSameBase.IsChecked != true;

            itemOption.SocketMin = StrToDouble(tbSocketMin.Text, 99999);
            itemOption.SocketMax = StrToDouble(tbSocketMax.Text, 99999);
            itemOption.LinkMin = StrToDouble(tbLinksMin.Text, 99999);
            itemOption.LinkMax = StrToDouble(tbLinksMax.Text, 99999);
            itemOption.QualityMin = StrToDouble(tbQualityMin.Text, 99999);
            itemOption.QualityMax = StrToDouble(tbQualityMax.Text, 99999);
            itemOption.LvMin = StrToDouble(tbLvMin.Text, 99999);
            itemOption.LvMax = StrToDouble(tbLvMax.Text, 99999);
            itemOption.ReqLvMin = StrToDouble(tbReqLvMin.Text, 99999);
            itemOption.ReqLvMax = StrToDouble(tbReqLvMax.Text, 99999);

            itemOption.PriceMin = tbPriceFilterMin.Text == "" ? 0 : StrToDouble(tbPriceFilterMin.Text, 99999);
            itemOption.RarityAt = (byte)(cbRarity.Items.Count > 1 ? cbRarity.SelectedIndex : 0);

            Dictionary<string, List<int>> totalRows = new Dictionary<string, List<int>>(); // 유사 총합 → 그 조건으로 체크한 줄
            List<Itemfilter> secondTotals = new List<Itemfilter>(); // 한 줄이 두 총합에 들어갈 때의 둘째 조건. 앞 조건들의 순서가 밀리지 않게 맨 뒤에 둔다

            for (int i = 0; i < 10; i++)
            {
                ComboBox comboBox = (ComboBox)this.FindName("cbOpt" + i);
                if (comboBox.SelectedIndex == -1) continue;

                Itemfilter itemfilter = new Itemfilter
                {
                    id = ((FilterEntrie)comboBox.SelectedItem).ID,
                    text = ((TextBox)this.FindName("tbOpt" + i)).Text.Trim(),
                    disabled = ((CheckBox)this.FindName("tbOpt" + i + "_2")).IsChecked != true,
                    min = StrToDouble(((TextBox)this.FindName("tbOpt" + i + "_0")).Text, 99999),
                    max = StrToDouble(((TextBox)this.FindName("tbOpt" + i + "_1")).Text, 99999)
                };
                itemOption.itemfilters.Add(itemfilter);

                if (!itemfilter.disabled && ((CheckBox)this.FindName("tbOpt" + i + "_3")).IsChecked == true)
                {
                    // 저항 합산: 원소와 카오스를 따로 찾는다. 같은 총합끼리는 아래 MergeSameStats가 더한다.
                    string stat = itemfilter.id.Substring(itemfilter.id.IndexOf('.') + 1);
                    ItemMod mod = mItemMods.Find(m => m.Row == i);
                    if (mod != null) stat = mod.Stat;
                    double min = itemfilter.min, max = itemfilter.max;
                    bool isFirst = true;
                    foreach (string pseudo in PseudoTotal.Resistances)
                    {
                        int count = PseudoTotal.Weight(pseudo, stat);
                        if (count == 0) continue;
                        Itemfilter total = isFirst ? itemfilter : new Itemfilter { text = itemfilter.text };
                        total.id = "pseudo." + pseudo;
                        total.min = min == 99999 ? 99999 : min * count;
                        total.max = max == 99999 ? 99999 : max * count;
                        if (!isFirst) secondTotals.Add(total);
                        isFirst = false;
                        AddTotalRow(totalRows, total.id, i);
                    }
                }
                else if (!itemfilter.disabled) AddTotalRow(totalRows, itemfilter.id, i);
            }
            itemOption.itemfilters.AddRange(secondTotals);

            MergeSameStats(itemOption.itemfilters, ckExact.IsChecked == true);

            // 유사 조건은 고정·룬 등까지 더한 총합과 비교된다.
            foreach (Itemfilter filter in itemOption.itemfilters)
            {
                if (filter.disabled || !totalRows.TryGetValue(filter.id, out List<int> rows)) continue;
                double extra = PseudoTotal.Extra(filter.id.Substring("pseudo.".Length), mItemMods, rows);
                if (filter.min != 99999) filter.min += extra;
                if (filter.max != 99999) filter.max += extra;
            }

            return itemOption;
        }

        private static void AddTotalRow(Dictionary<string, List<int>> totalRows, string id, int row)
        {
            if (!id.StartsWith("pseudo.")) return;
            if (!totalRows.TryGetValue(id, out List<int> rows)) totalRows[id] = rows = new List<int>();
            rows.Add(row);
        }

        // 이 아이템의 옵션 값. 유사 총합을 계산할 때 쓴다.
        private readonly List<ItemMod> mItemMods = new List<ItemMod>();
        private const string TotalResistanceTip = "체크하면 원소 저항과 카오스 저항을 각각 합산해서 찾습니다";

        // 저항 합산 체크박스에 마우스를 올리면 무엇이 더해지는지 보여 준다.
        private void ShowTotalTips()
        {
            string tip = TotalResistanceTip;
            foreach (string pseudo in PseudoTotal.Resistances)
            {
                double hidden = PseudoTotal.Extra(pseudo, mItemMods, new int[0]), total = hidden;
                foreach (ItemMod mod in mItemMods)
                    if (!mod.IsHidden) total += mod.Value * PseudoTotal.Weight(pseudo, mod.Stat);
                if (total != 0)
                    tip += (pseudo == PseudoTotal.Elemental ? "\n원소 저항 총 " : "\n카오스 저항 총 ") + total + "%" + (hidden != 0 ? " (고정·룬 " + hidden + "% 포함)" : "");
            }
            foreach (ItemMod mod in mItemMods)
                if (mod.Row >= 0 && PseudoTotal.Resistances.Any(p => PseudoTotal.Weight(p, mod.Stat) > 0))
                    ((CheckBox)this.FindName("tbOpt" + mod.Row + "_3")).ToolTip = tip;
        }

        /// <summary>
        /// 화면의 조건으로 거래소 검색 요청을 만든다. 아이템이 없으면 null.
        /// hasUnknownStat = 거래소 옵션 목록에서 찾지 못한 행이 있음 (그 행의 isNull도 켠다)
        /// </summary>
        private JsonData BuildQuery(ItemOption itemOptions, out bool hasUnknownStat)
        {
            hasUnknownStat = false;

            string BeforeDayToString(int day)
            {
                if (day < 1)
                    return "any";
                else if (day < 3)
                    return "1day";
                else if (day < 7)
                    return "3days";
                else if (day < 14)
                    return "1week";
                return "2weeks";
            }

            JsonData jsonData = new JsonData();
            jsonData.Query = new q_Query();
            q_Query JQ = jsonData.Query;

            jsonData.Sort.Price = "asc";

            if (mItemBaseName == null || mItemBaseName.Ids == null) return null;
            byte lang_type = mItemBaseName.LangType;
            string Inherit = mItemBaseName.Ids.Length > 0 ? mItemBaseName.Ids[0] : "any";

            JQ.Stats = new q_Stats[1] { new q_Stats { Type = "and", Filters = new q_Stats_filters[0] } };
            JQ.Status.Option = "securable";

            string rarityId = itemOptions.RarityAt > 0 ? mParserData.Rarity.Entries[itemOptions.RarityAt - 1].Id : null;
            string categoryOption = Inherit == "jewel" ? Inherit : string.Join(".", mItemBaseName.Ids);
            if (itemOptions.ByType) categoryOption = mItemTypeOption;
            // 글로벌 서버는 영문 이름/타입으로 검색해야 함
            bool isGlobal = RS.ServerLang == 1;
            TradeQuery.SetItem(JQ, isGlobal ? mItemBaseName.NameEN : mItemBaseName.NameKR, isGlobal ? mItemBaseName.TypeEN : mItemBaseName.TypeKR,
                categoryOption, rarityId == "unique", itemOptions.ByType);
            TradeQuery.SetRarity(JQ, rarityId);

            JQ.Filters.Trade.Disabled = mConfigData.Options.SearchBeforeDay == 0;
            JQ.Filters.Trade.Filters.Indexed.Option = BeforeDayToString(mConfigData.Options.SearchBeforeDay);
            if (itemOptions.PriceMin > 0)
                JQ.Filters.Trade.Filters.Price = TradeQuery.Range(itemOptions.PriceMin, TradeQuery.NoValue);

            // equipment_filters: 홈(rune_sockets) 체크 또는 DPS(equip.*) 행이 체크됐을 때만 포함
            List<Itemfilter> equipProps = itemOptions.itemfilters.FindAll(f => f.id.StartsWith("equip.") && !f.disabled);
            if (itemOptions.ChkSocket == true || equipProps.Count > 0)
            {
                JQ.Filters.Equipment = new q_Equipment_filters();
                if (itemOptions.ChkSocket == true)
                    JQ.Filters.Equipment.Filters.RuneSockets = new q_Min_And_Max { Min = itemOptions.SocketMin, Max = itemOptions.SocketMax };
                foreach (Itemfilter f in equipProps)
                    JQ.Filters.Equipment.Filters.Set(f.id.Substring(6), new q_Min_And_Max { Min = f.min, Max = f.max });
            }

            if (itemOptions.ChkQuality)
                JQ.Filters.Type.Filters.Quality = TradeQuery.Range(itemOptions.QualityMin, itemOptions.QualityMax);

            // misc_filters: 타락/미확인/레벨을 쓸 때만 포함
            q_Misc_filters_filters misc = new q_Misc_filters_filters();
            if (itemOptions.ChkLv && Inherit != "map")
            {
                q_Min_And_Max level = TradeQuery.Range(itemOptions.LvMin, itemOptions.LvMax);
                if (Inherit == "gem") misc.Gem_level = level;
                else misc.Ilvl = level;
            }
            if (itemOptions.Corrupt != 0) misc.Corrupted = new q_Option { Option = itemOptions.Corrupt == 1 ? "true" : "false" };
            if (itemOptions.ChkUnidentify) misc.Identified = new q_Option { Option = "false" };
            if (misc.Ilvl != null || misc.Gem_level != null || misc.Corrupted != null || misc.Identified != null)
                JQ.Filters.Misc = new q_Misc_filters { Filters = misc };

            q_Min_And_Max reqLevel = itemOptions.ChkReqLv ? TradeQuery.Range(itemOptions.ReqLvMin, itemOptions.ReqLvMax) : null;
            if (reqLevel != null)
            {
                JQ.Filters.Req = new q_Req_filters();
                JQ.Filters.Req.Filters.Level = reqLevel;
            }

            // map_filters: 맵 티어 체크 또는 경로석 속성(map.*) 행이 체크됐을 때만 포함
            bool useMapTier = Inherit == "map" && itemOptions.ChkLv == true;
            List<Itemfilter> mapProps = itemOptions.itemfilters.FindAll(f => f.id.StartsWith("map.") && !f.disabled);
            if (useMapTier || mapProps.Count > 0)
            {
                JQ.Filters.Map = new q_Map_filters();
                if (useMapTier)
                    JQ.Filters.Map.Filters.Tier = new q_Min_And_Max { Min = itemOptions.LvMin, Max = itemOptions.LvMax };
                foreach (Itemfilter f in mapProps)
                    JQ.Filters.Map.Filters.Set(f.id.Substring(4), new q_Min_And_Max { Min = f.min, Max = f.max });
            }

            // map.* / equip.* 행은 위 map_filters / equipment_filters로 갔으므로 stats에서는 제외
            int statCount = itemOptions.itemfilters.FindAll(f => !f.isMerged && !f.id.StartsWith("map.") && !f.id.StartsWith("equip.")).Count;

                        if (statCount > 0)
            {
                List<q_Stats_filters> andFilters = new List<q_Stats_filters>();
                List<q_Stats> countGroups = new List<q_Stats>();

                for (int i = 0; i < itemOptions.itemfilters.Count; i++)
                {
                    string input = itemOptions.itemfilters[i].text;
                    string id = itemOptions.itemfilters[i].id;
                    string type = itemOptions.itemfilters[i].id.Split('.')[0];
                    if (type == "map" || type == "equip" || itemOptions.itemfilters[i].isMerged) continue;

                    if (input.Trim() != "")
                    {
                        string type_name = RS.lFilterType[type];

                        DataResult filterResult = Array.Find(mFilterData[lang_type].Result, x => x.Label == type_name);

                        // 무기에 경우 pseudo_adds_[a-z]+_damage 옵션은 공격 시 가 붙음
                        if (type == "pseudo" && Inherit == "weapon" && Regex.IsMatch(id, @"^pseudo.pseudo_adds_[a-z]+_damage$"))
                        {
                            id = id + "_to_attacks";
                        }

                        if (filterResult == null)
                        {
                            continue;
                        }

                        DataEntrie filter = Array.Find(filterResult.Entries, x => x.Id == id && x.Type == type);

                        if (filter != null && (filter.Id ?? "").Trim() != "")
                        {
                            Itemfilter row = itemOptions.itemfilters[i];
                            q_Stats_filters ToStatFilter(string statId) => new q_Stats_filters
                            {
                                Id = statId,
                                Disabled = row.disabled,
                                Value = new q_Min_And_Max { Min = row.min, Max = row.max }
                            };

                            // 문구가 완전히 같은 stat이 여럿이면(예: "주문 피해 #% 증폭" 3개) 텍스트만으로는
                            // 아이템의 실제 ID를 알 수 없다 → "그중 1개 이상 일치"(count) 그룹으로 검색.
                            // 묶음은 점수가 비싸므로, 이 종류의 아이템에 없는 ID는 미리 뺀다.
                            DataEntrie[] twins = row.disabled ? new DataEntrie[] { filter }
                                : StatMatcher.RemoveAbsentStats(StatMatcher.FindSameTextStats(filter, filterResult.Entries), categoryOption);
                            if (twins.Length > 1)
                            {
                                countGroups.Add(new q_Stats
                                {
                                    Type = "count",
                                    Value = new q_Min_And_Max { Min = 1, Max = 99999 },
                                    Filters = Array.ConvertAll(twins, t => ToStatFilter(t.Id))
                                });
                            }
                            else
                            {
                                andFilters.Add(ToStatFilter(twins[0].Id));
                            }
                        }
                        else
                        {
                            hasUnknownStat = true;
                            itemOptions.itemfilters[i].isNull = true;
                        }
                    }
                }

                countGroups.Insert(0, new q_Stats { Type = "and", Filters = andFilters.ToArray() });
                JQ.Stats = countGroups.ToArray();
            }

            return jsonData;
        }

        private string CreateJson(ItemOption itemOptions, bool useSaleType)
        {
            try
            {
                bool error_filter;
                JsonData jsonData = BuildQuery(itemOptions, out error_filter);
                if (jsonData == null) return "";

                string sEntity = TradeQuery.ToJson(jsonData);

                if (error_filter)
                {
                    Application.Current.Dispatcher.BeginInvoke(DispatcherPriority.Background,
                        (ThreadStart)delegate ()
                        {
                            for (int i = 0; i < itemOptions.itemfilters.Count; i++)
                            {
                                if (itemOptions.itemfilters[i].isNull)
                                {
                                    ((TextBox)this.FindName("tbOpt" + i)).SetResourceReference(Control.BackgroundProperty, "AppDanger");
                                    ((TextBox)this.FindName("tbOpt" + i + "_0")).Text = "error";
                                    ((TextBox)this.FindName("tbOpt" + i + "_1")).Text = "error";
                                    ((CheckBox)this.FindName("tbOpt" + i + "_2")).IsChecked = false;
                                    ((CheckBox)this.FindName("tbOpt" + i + "_2")).IsEnabled = false;
                                    ((CheckBox)this.FindName("tbOpt" + i + "_3")).Visibility = Visibility.Hidden;
                                }
                            }
                        }
                    );
                }

                return sEntity;
            }
            catch (Exception ex)
            {
                Exception cur = ex;
                while (cur != null)
                {
                    AppLog.Write(string.Format("[CREATEJSON] {0}: {1}\r\n{2}\r\n\r\n", cur.GetType().Name, cur.Message, cur.StackTrace));
                    cur = cur.InnerException;
                }
                return "";
            }
        }

        // 취소는 UI 스레드에서만 일어나므로, UI 스레드에서 취소 여부를 확인한 뒤 갱신하면
        // 취소된 검색이 새 아이템의 화면을 덮어쓸 수 없다.
        private void UpdatePriceUi(System.Threading.CancellationToken ct, Action update)
        {
            Dispatcher.BeginInvoke(DispatcherPriority.Background, (Action)delegate ()
            {
                if (!ct.IsCancellationRequested) update();
            });
        }

        // 최근 검색 결과. 같은 조건을 다시 묻지 않게 한다.
        private readonly PriceSearchCache mPriceCache = new PriceSearchCache();

        /// <param name="useCache">조금 전 같은 조건으로 찾은 결과가 있으면 거래소에 묻지 않고 보여 준다</param>
        private void UpdatePrice(string[] entity, int listCount, bool useCache, System.Threading.CancellationToken ct)
        {
            string msg = "정보가 없습니다";
            PriceSearch search = null;

            try
            {
                if (entity.Length > 1)
                {
                    msg = DescribeExchangePrice(entity[0], entity[1]);
                    UpdatePriceUi(ct, () => cbPriceListTotal.Text = "");
                }
                else if (!string.IsNullOrEmpty(entity[0]))
                {
                    search = SearchPrices(entity[0], listCount, useCache, ct, ref msg);
                }
            }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                Exception cur = ex;
                while (cur != null)
                {
                    AppLog.Write(string.Format("[UPDATEPRICE] {0}: {1}\r\n{2}\r\n\r\n", cur.GetType().Name, cur.Message, cur.StackTrace));
                    cur = cur.InnerException;
                }
            }
            finally
            {
                UpdatePriceUi(ct, delegate ()
                {
                    mLockUpdatePrice = false; // 취소된 검색이 새 검색의 잠금을 풀지 않도록 여기서 해제
                    if (tkPriceCount.Text == ".") tkPriceCount.Text = ""; // 값 . 이면 읽는중 표시 끝나면 처리

                    if (search != null && search.Listings.Count > 0) ShowSearch(search, search.Listings, false);
                    else
                    {
                        SetPriceStatus(msg);
                        liPrice.Items.Clear();
                        liPrice.Items.Add(msg);
                    }
                    // 결과가 나온 때부터 숨길 시간을 잰다
                    RestartHideTimer();
                });
            }
        }

        // 화폐 시세 (poe.ninja)
        private string DescribeExchangePrice(string have, string want)
        {
            // 캐시가 없거나 오래됐거나 리그가 바뀌었으면 갱신 (유효하면 바로 돌아옴)
            FetchNinjaPrices();

            double haveVal = GetNinjaDivineValue(have);
            double wantVal = GetNinjaDivineValue(want);

            ParserDictionary haveItem = GetExchangeItem(have);
            string haveName = ShortenCurrencyName(haveItem != null ? haveItem.Text[0] : have);

            if (haveVal <= 0) return haveName + " 시세 정보 없음";
            if (wantVal <= 0) return "정보가 없습니다";

            double haveEx = haveVal * mNinjaExaltedRate;
            string text = "1 " + haveName + " ≈ "
                + (haveEx >= 1 ? Math.Round(haveEx, 1) : Math.Round(haveEx, 2)).ToString(System.Globalization.CultureInfo.InvariantCulture) + " 엑잘";
            // 신성 이상이면 신성으로도 표시
            return haveVal < 1 ? text : text + " = " + Math.Round(haveVal, 2).ToString(System.Globalization.CultureInfo.InvariantCulture) + " 신성";
        }

        /// <summary>
        /// 거래소에서 매물을 찾는다. 첫 묶음을 받으면 최저가부터 보여 주고 나머지를 마저 받는다.
        /// 보여 줄 매물이 없으면 이유를 msg에 담는다.
        /// </summary>
        private PriceSearch SearchPrices(string query, int pages, bool useCache, System.Threading.CancellationToken ct, ref string msg)
        {
            string url = RS.TradeApi[RS.ServerLang] + RS.ServerType;

            PriceSearch search = useCache ? mPriceCache.FindPrices(url, query, pages, DateTime.UtcNow) : null;
            if (search != null)
            {
                if (search.Total == 0) msg = "해당 물품의 거래가 없습니다 (" + LapsedTime.Describe(search.SearchedAt, DateTime.UtcNow) + " 조회)";
                return search;
            }

            // search 보내기 전 강제 throttle: 한도 근접/차단이면 안전해질 때까지 대기.
            WaitForRateLimit(RateLimiter.Search, ct, SetPriceStatus);

            string error;
            string response = SendHTTP(query, url, mConfigData.Options.ServerTimeout, out error);
            ct.ThrowIfCancellationRequested();
            double remain;
            if (response == null)
            {
                msg = error;
                if (RateLimit.IsBlocked(out remain)) msg = BlockedMessage(remain);
                else if (error == TradeError.TooManyConditions)
                {
                    msg = "조건이 너무 많습니다. 옵션을 줄이거나\n거래소에서 찾기를 누르세요";
                    UpdatePriceUi(ct, delegate ()
                    {
                        mComplexQuery = query;
                        ShowTooManyConditions(true);
                    });
                }
                return null;
            }

            ResultData result = Json.Deserialize<ResultData>(response);
            string[] ids = result.Result ?? new string[0];
            search = new PriceSearch
            {
                Url = url,
                Query = query,
                Id = IsSafeTradeId(result.ID) ? result.ID : "",
                Pages = pages,
                Total = result.Total,
                Found = ids.Length,
                SearchedAt = DateTime.UtcNow
            };
            mPriceCache.Add(search); // 매물을 다 받기 전에도 결과 페이지는 열 수 있다

            bool failed = false;
            for (int page = 0; page < pages && page * 10 < ids.Length; page++)
            {
                // listing id를 URL 경로에 넣기 전 검증 (URL 조작 방지). 비정상 id는 제외.
                string[] pageIds = ids.Skip(page * 10).Take(10).Where(IsSafeTradeId).ToArray();
                if (pageIds.Length == 0) continue;

                // fetch 보내기 전 강제 throttle. 이미 보여 준 가격은 지우지 않는다.
                bool hasPrice = search.Listings.Count > 0;
                WaitForRateLimit(RateLimiter.Fetch, ct, hasPrice ? (Action<string>)(text => tkPriceCount.Text = text) : SetPriceStatus);

                List<PriceListing> listings = FetchListings(RS.FetchApi[RS.ServerLang] + string.Join(",", pageIds)
                    + (search.Id != "" ? "?query=" + Uri.EscapeDataString(search.Id) : ""));
                ct.ThrowIfCancellationRequested();
                // 앞 묶음이 빠지면 뒤 묶음의 가격이 최저가로 보이므로 멈춘다.
                if (listings == null) { failed = true; break; }
                search.Listings.AddRange(listings);

                bool hasMore = page + 1 < pages && (page + 1) * 10 < ids.Length;
                if (hasMore && search.Listings.Count > 0)
                {
                    PriceSearch current = search;
                    PriceListing[] soFar = search.Listings.ToArray();
                    UpdatePriceUi(ct, () => ShowSearch(current, soFar, true));
                }
            }
            search.IsComplete = !failed;

            if (search.Total == 0) msg = "해당 물품의 거래가 없습니다";
            else if (RateLimit.IsBlocked(out remain)) msg = BlockedMessage(remain);
            else msg = "시세 조회 실패: 클릭하여 다시 시도해주세요";
            return search;
        }

        private static string BlockedMessage(double remain)
        {
            return "너무 잦은 검색으로 일시 제한 — " + RateLimiter.Describe(remain) + " 후 가능";
        }

        /// <summary>매물 한 묶음. 받지 못하면 null.</summary>
        private List<PriceListing> FetchListings(string url)
        {
            // 차단(429) 시각은 SendHTTP가 반영한다.
            string response = SendHTTP(null, url, mConfigData.Options.ServerTimeout);
            if (string.IsNullOrEmpty(response)) return null;

            FetchData data;
            try { data = Json.Deserialize<FetchData>(response); }
            catch (Exception ex)
            {
                AppLog.Write("[FETCH] 응답 읽기 실패: " + ex.Message + "\r\n");
                return null;
            }

            List<PriceListing> listings = new List<PriceListing>();
            foreach (FetchDataInfo info in data?.Result ?? new FetchDataInfo[0])
            {
                // 조회하는 사이 팔리거나 내려간 매물은 null로 온다.
                FetchDataListing listing = info?.Listing;
                if (listing?.Price == null || listing.Price.Amount <= 0) continue;

                ParserDictionary currencyItem = GetExchangeItem(listing.Price.Currency);
                string currency = currencyItem != null ? currencyItem.Text[0] : listing.Price.Currency ?? "";
                listings.Add(new PriceListing
                {
                    ListedAt = listing.Indexed,
                    Account = listing.Account?.Name ?? "",
                    Amount = listing.Price.Amount,
                    Currency = currency,
                    ShortCurrency = ShortenCurrencyName(currency)
                });
            }
            return listings;
        }

        private void ShowSearch(PriceSearch search, IList<PriceListing> listings, bool isLoading)
        {
            DateTime now = DateTime.UtcNow;
            liPrice.Items.Clear();
            foreach (PriceListing x in listings)
                liPrice.Items.Add(String.Format("{0} {1} [{2}]",
                    LapsedTime.Describe(x.ListedAt, now).PadRight(10, ' '), (x.Amount + " " + x.ShortCurrency).PadRight(12, ' '), x.Account));
            cbPriceListTotal.Text = listings.Count + "/" + search.Found + " 검색";

            List<PriceTag> prices = listings.Take(5).Select(x => new PriceTag
            {
                Amount = x.Amount.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture),
                Currency = x.Currency
            }).ToList();
            ShowPrice(prices, search.Total, PriceSearch.Summarize(listings));

            if (isLoading) tkPriceCount.Text += ", 더 찾는 중…";
            else if ((now - search.SearchedAt).TotalMinutes >= 1) tkPriceCount.Text += " (" + LapsedTime.Describe(search.SearchedAt, now) + ")";
        }

        private Thread priceThread = null;
        private System.Threading.CancellationTokenSource mPriceCts = null;
        private string mComplexQuery = null; // 조건이 많아 거절당한 요청. 같은 조건이면 다시 묻지 않고 브라우저로 연다.
        private bool mTooManyConditions = false; // 조건이 많아 거래소가 거절한 상태. UI 스레드에서만 쓴다.

        private void ShowTooManyConditions(bool on)
        {
            if (mTooManyConditions == on) return;
            mTooManyConditions = on;
            tkPriceInfo.SetResourceReference(TextBlock.ForegroundProperty, on ? "AppDanger" : "AppPrice");
            RefreshScoreLater();
        }

        private void UpdatePriceThreadWorker(ItemOption itemOptions, string[] exchange, bool useCache = true)
        {
            if (!mLockUpdatePrice)
            {
                mLockUpdatePrice = true;
                ShowTooManyConditions(false);

                int listCount = (cbPriceListCount.SelectedIndex + 1) * 2;

                liPrice.Items.Clear();
                tkPriceCount.Text = ".";
                SetPriceStale(false);
                SetPriceStatus("시세 확인중...");
                cbPriceListTotal.Text = "0/0 검색";

                // 이전 토큰 소스 취소 후 해제 (WaitHandle 커널 핸들 누수 방지)
                if (mPriceCts != null)
                {
                    mPriceCts.Cancel();
                    mPriceCts.Dispose();
                }
                mPriceCts = new System.Threading.CancellationTokenSource();
                var token = mPriceCts.Token;

                priceThread = new Thread(() =>
                {
                    try
                    {
                        UpdatePrice(
                            exchange != null ? exchange : new string[1] { CreateJson(itemOptions, true) },
                            listCount,
                            useCache,
                            token
                        );

                        if (!token.IsCancellationRequested && mConfigData.Options.AutoSearchDelay > 0 && exchange == null)
                        {
                            // 거래소가 차단 중이면 다음 자동검색을 차단 해제 후로 미룬다(무의미한 대기-검색 반복 방지).
                            double remain;
                            int blockSec = RateLimit.IsBlocked(out remain) ? (int)Math.Ceiling(remain) : 0;
                            int delay = Math.Max(mConfigData.Options.AutoSearchDelay, blockSec);
                            UpdatePriceUi(token, delegate ()
                            {
                                mAutoSearchTimer.Stop();
                                mAutoSearchTimerCount = delay;
                                mAutoSearchTimer.Start();
                            });
                        }
                    }
                    catch (OperationCanceledException) { }
                    catch (Exception ex)
                    {
                        Exception cur = ex;
                        while (cur != null)
                        {
                            AppLog.Write(string.Format("[THREAD] {0}: {1}\r\n{2}\r\n\r\n", cur.GetType().Name, cur.Message, cur.StackTrace));
                            cur = cur.InnerException;
                        }
                    }
                });
                priceThread.IsBackground = true;
                priceThread.Start();
            }
        }

        // 요청 보내기 전 거래소 rate limit에 맞춰 강제 대기.
        // 백그라운드 검색 스레드에서 호출된다(UI 스레드 아님 → Sleep 허용).
        // 대기 중에는 show로 남은 초를 표시하고, 취소되면 즉시 중단한다.
        private void WaitForRateLimit(string policy, System.Threading.CancellationToken ct, Action<string> show)
        {
            bool waited = false;
            while (true)
            {
                ct.ThrowIfCancellationRequested();
                double wait = RateLimit.TryAcquire(policy); // 0이면 보낸 것으로 기록된다
                if (wait <= 0) break;

                waited = true;
                // 너무 긴 대기는 1초 단위로 쪼개 카운트다운 표시 + 취소 반응.
                string shown = RateLimiter.Describe(wait);
                string label = RateLimit.IsBlocked(out _)
                    ? "너무 잦은 검색으로 일시 제한 — " + shown + " 후 재개"
                    : "요청 속도 조절 중 — " + shown + " 대기";
                UpdatePriceUi(ct, delegate ()
                {
                    show(label);
                });

                System.Threading.Thread.Sleep(wait > 1 ? 1000 : (int)(wait * 1000) + 50);
            }

            if (waited)
            {
                UpdatePriceUi(ct, delegate ()
                {
                    show("시세 확인중...");
                });
            }
        }

        private int mAutoSearchTimerCount;
        private void AutoSearchTimer_Tick(object sender, EventArgs e)
        {
            // DispatcherTimer.Tick은 이미 UI 스레드 — 추가 BeginInvoke 불필요
            if (mAutoSearchTimerCount < 1)
            {
                mAutoSearchTimer.Stop();
                if (liPrice.Items.Count == 0 && tkPriceCount.Text != ".")
                    SetPriceStatus((string)tkPriceInfo.Tag);
            }
            else
            {
                mAutoSearchTimerCount--;
                if (liPrice.Items.Count == 0 && tkPriceCount.Text != ".")
                    SetPriceStatus((string)tkPriceInfo.Tag + " (" + mAutoSearchTimerCount + ")");
            }
        }

        private List<string> ExtractListingBlocks(string json)
        {
            var blocks = new List<string>();
            int search = 0;
            while (true)
            {
                int idx = json.IndexOf("\"listing\"", search);
                if (idx < 0) break;
                int brace = json.IndexOf('{', idx + 9);
                if (brace < 0) break;
                int depth = 0, i = brace;
                bool inStr = false, esc = false;
                while (i < json.Length)
                {
                    char c = json[i];
                    if (esc) { esc = false; }
                    else if (c == '\\' && inStr) { esc = true; }
                    else if (c == '"') { inStr = !inStr; }
                    else if (!inStr)
                    {
                        if (c == '{') depth++;
                        else if (c == '}') { depth--; if (depth == 0) { blocks.Add(json.Substring(brace, i - brace + 1)); search = i + 1; break; } }
                    }
                    i++;
                }
                if (depth != 0) break;
            }
            return blocks;
        }

private ParserDictionary GetExchangeItem(string id)
        {
            ParserDictionary item = Array.Find(mParserData.Currency.Entries, x => x.Id == id);
            if (item == null)
                item = Array.Find(mParserData.Exchange.Entries, x => x.Id == id);

            if (item == null && mStaticData[0]?.Result != null)
            {
                foreach (var group in mStaticData[0].Result)
                {
                    var entry = Array.Find(group.Entries, x => x.Id == id);
                    if (entry != null)
                    {
                        item = new ParserDictionary { Text = new string[] { entry.Text, entry.Text } };
                        break;
                    }
                }
            }

            return item;
        }

        private ParserDictionary GetExchangeItem(int index, string text)
        {
            ParserDictionary item = Array.Find(mParserData.Currency.Entries, x => x.Text[index] == text);
            if (item == null)
                item = Array.Find(mParserData.Exchange.Entries, x => x.Text[index] == text);

            if (item == null && mStaticData[0]?.Result != null)
            {
                foreach (var group in mStaticData[0].Result)
                {
                    var entry = Array.Find(group.Entries, x => x.Text == text);
                    if (entry != null)
                    {
                        item = new ParserDictionary { Id = entry.Id, Text = new string[] { entry.Text, entry.Text } };
                        break;
                    }
                }
            }

            return item;
        }

        private void Timer_Tick(object sender, EventArgs e)
        {
            // 단축키는 관리자 권한에서만 쓴다
            if (mAdministrator && Native.GetForegroundWindow().Equals(Native.FindWindow(RS.PoeClass, RS.PoeCaption)))
            {
                if (!mInstalledHotKey)
                    InstallRegisterHotKey();
            }
            else
            {
                if (mInstalledHotKey)
                    RemoveRegisterHotKey();
            }

            if (!mPausedHotKey)
            {
                TimeSpan diff = DateTime.Now - mMouseHookCallbackTime;
                if (diff.Ticks > 3000000000) // 5분간 콜백 없으면 훅 재등록
                {
                    mMouseHookCallbackTime = DateTime.Now;
                    MouseHook.Start();
                }
            }
        }

        // 마우스 훅 스레드에서 호출된다 → 키 전송은 UI 스레드로 넘겨 훅을 바로 돌려준다.
        private void MouseEvent(object sender, EventArgs e)
        {
            int zDelta = ((MouseHook.MouseEventArgs)e).zDelta;
            if (zDelta == 0) return;

            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (mHotkeyProcBlock) return;
                mHotkeyProcBlock = true;
                try { System.Windows.Forms.SendKeys.SendWait(zDelta > 0 ? "{Left}" : "{Right}"); }
                catch { }
                mHotkeyProcBlock = false;
            }));
        }

        // 시세 창이 떠 있는 동안 게임(POE2) 화면 클릭 → 창 자동 숨김.
        // 훅이 창보다 먼저 클릭을 알게 되므로 잠깐 기다렸다가, 우리 창이 그 클릭을 받았으면 숨기지 않는다.
        private void GameClickEvent(object sender, EventArgs e)
        {
            int click = MouseHook.LeftDownCount;
            Dispatcher.BeginInvoke(new Action(async () =>
            {
                await System.Threading.Tasks.Task.Delay(100);
                await Dispatcher.InvokeAsync(() => { }, DispatcherPriority.Background); // 밀린 클릭부터 처리
                if (mOwnClick >= click) return;
                // 설정이나 알림 창이 열려 있으면(시세 창이 비활성) 함께 사라지므로 숨기지 않는다
                if (this.Visibility == Visibility.Visible && Native.IsWindowEnabled(mMainHwnd))
                    this.Visibility = Visibility.Hidden;
            }));
        }

        private static readonly System.Collections.Generic.Dictionary<string, string> sCurrencyShortNames
            = new System.Collections.Generic.Dictionary<string, string>
        {
            { "연금술의 오브", "연금" },
            { "진화의 오브",   "진화" },
            { "바알 오브",     "바알" },
            { "제왕의 오브",   "제왕" },
            { "카오스 오브",   "카오스" },
            { "확장의 오브",   "확장" },
            { "신성한 오브",   "신성" },
            { "엑잘티드 오브", "엑잘" },
        };

        private static string ShortenCurrencyName(string name)
        {
            string result;
            return sCurrencyShortNames.TryGetValue(name, out result) ? result : name;
        }

        // 숨길 시간을 처음부터 다시 잰다 (새 검색, 시세 표시가 끝났을 때).
        private void RestartHideTimer()
        {
            mAutoHide.Restart(mHideClock.Elapsed);
        }

        // 앱이 직접 게임을 앞으로 보낼 때 쓴다. 사용자가 게임으로 돌아간 것이 아니므로 시세 창을 숨기지 않는다.
        private void BringGameToFront()
        {
            Native.SetForegroundWindow(Native.FindWindow(RS.PoeClass, RS.PoeCaption));
            mAutoHide.NoteGame(true);
        }

        // 맨 앞 창이 게임인지. 창이 바뀌는 순간에는 맨 앞 창이 없어 null.
        private static bool? IsGameInFront()
        {
            IntPtr front = Native.GetForegroundWindow();
            if (front == IntPtr.Zero) return null;
            return front == Native.FindWindow(RS.PoeClass, RS.PoeCaption);
        }

        // 드롭다운 목록과 툴팁은 별도 창이므로 같은 스레드의 창인지로 판단한다.
        private bool IsPointerOnWindow()
        {
            IntPtr hwnd = Native.WindowFromPoint(System.Windows.Forms.Cursor.Position);
            return hwnd != IntPtr.Zero && Native.GetWindowThreadProcessId(hwnd, IntPtr.Zero)
                   == Native.GetWindowThreadProcessId(mMainHwnd, IntPtr.Zero);
        }

        // 게임이 앞에 있어도 WPF의 포커스는 남아 있을 수 있으므로 맨 앞 창도 함께 본다.
        private bool IsTyping()
        {
            return System.Windows.Input.Keyboard.FocusedElement is TextBox && Native.GetForegroundWindow() == mMainHwnd;
        }

        private void HideTimer_Tick(object sender, EventArgs e)
        {
            if (this.Visibility != Visibility.Visible) return;

            // 설정이나 알림 창이 열려 있으면 시세 창이 비활성 상태다. 숨기면 그 창까지 사라진다.
            if (!Native.IsWindowEnabled(mMainHwnd))
            {
                RestartHideTimer();
                return;
            }

            bool ownClick = mOwnClick == MouseHook.LeftDownCount && mHideClock.Elapsed - mOwnClickTime < TimeSpan.FromSeconds(1);
            bool inUse = mLockUpdatePrice || IsPointerOnWindow() || IsTyping();
            if (mAutoHide.ShouldHide(mHideClock.Elapsed, IsGameInFront(), inUse, ownClick, mConfigData.Options.HideDelay))
                this.Visibility = Visibility.Hidden;
        }

        // "{ENTER}본문{ENTER}" 형식이면 본문만 반환(IME 우회 주입 대상). 본문에 {..} 특수토큰이
        // 더 있거나 형식이 다르면 null → 호출부가 기존 SendKeys로 처리.
        private static string ExtractChatBody(string value)
        {
            if (string.IsNullOrEmpty(value)) return null;
            const string head = "{ENTER}";
            const string tail = "{ENTER}";
            if (!value.StartsWith(head, StringComparison.OrdinalIgnoreCase)) return null;
            if (!value.EndsWith(tail, StringComparison.OrdinalIgnoreCase)) return null;
            if (value.Length <= head.Length + tail.Length) return null;
            string body = value.Substring(head.Length, value.Length - head.Length - tail.Length);
            if (body.IndexOf('{') >= 0 || body.IndexOf('}') >= 0) return null; // 본문에 특수토큰이 더 있으면 제외
            return body;
        }

        // 등록한 키의 번호. 설정이 바뀐 뒤에도 등록했던 그대로 해제하기 위해 기억한다.
        private readonly List<int> mHotKeyIds = new List<int>();

        private void AddHotKey(int id, uint modifiers, int keycode)
        {
            if (Native.RegisterHotKey(mMainHwnd, id, modifiers, (uint)Math.Abs(keycode))) mHotKeyIds.Add(id);
        }

        private void InstallRegisterHotKey()
        {
            mInstalledHotKey = true;

            // 0x0: None, 0x1: Alt, 0x2: Ctrl, 0x3: Shift
            for (int i = 0; mConfigData.Shortcuts != null && i < mConfigData.Shortcuts.Length; i++)
            {
                ConfigShortcut shortcut = mConfigData.Shortcuts[i];
                if (shortcut.Keycode > 0 && (shortcut.Value ?? "") != "")
                    AddHotKey(10001 + i, (uint)(shortcut.Ctrl ? 0x2 : 0x0), shortcut.Keycode);
            }

            // 커스텀 채팅 명령어: 핫키 ID 영역 20001+i 로 분리 등록
            var customCmds = mConfigData.Options?.CustomCommands;
            if (customCmds != null)
            {
                for (int i = 0; i < customCmds.Length; i++)
                {
                    var cc = customCmds[i];
                    if (cc != null && cc.Keycode > 0 && !string.IsNullOrEmpty(cc.Command))
                        AddHotKey(20001 + i, 0x0, cc.Keycode);
                }
            }
        }

        private void RemoveRegisterHotKey()
        {
            foreach (int id in mHotKeyIds) Native.UnregisterHotKey(mMainHwnd, id);
            mHotKeyIds.Clear();
            mInstalledHotKey = false;
        }

        private async void ProcessClipboardAsync()
        {
            if (mIsProcessingClipboard) return;
            mIsProcessingClipboard = true;

            try
            {
                string text = string.Empty;
                // 최대 15번 재시도 (10ms 간격으로 총 150ms 대기)
                for (int i = 0; i < 15; i++)
                {
                    try
                    {
                        if (Clipboard.ContainsText(TextDataFormat.UnicodeText))
                        {
                            text = Clipboard.GetText(TextDataFormat.UnicodeText);
                            if (!string.IsNullOrEmpty(text))
                                break;
                        }
                        else if (Clipboard.ContainsText(TextDataFormat.Text))
                        {
                            text = Clipboard.GetText(TextDataFormat.Text);
                            if (!string.IsNullOrEmpty(text))
                                break;
                        }
                    }
                    catch
                    {
                        // 클립보드 락 등으로 실패한 경우 대기
                    }
                    await Task.Delay(10);
                }

                // 15번(150ms) 시도해서 모두 실패했을 때 실행되는 최종 지연 폴백
                if (string.IsNullOrEmpty(text))
                {
                    await Task.Delay(100); // 100ms(0.1초) 추가 지연
                    try
                    {
                        if (Clipboard.ContainsText(TextDataFormat.UnicodeText))
                        {
                            text = Clipboard.GetText(TextDataFormat.UnicodeText);
                        }
                        else if (Clipboard.ContainsText(TextDataFormat.Text))
                        {
                            text = Clipboard.GetText(TextDataFormat.Text);
                        }
                    }
                    catch
                    {
                        // 최종 시도 실패는 무시
                    }
                }

                if (!string.IsNullOrEmpty(text))
                {
                    ItemTextParser(text);
                }
            }
            catch (Exception ex)
            {
                Exception cur = ex;
                while (cur != null)
                {
                    AppLog.Write(string.Format("[CLIPBOARD_ASYNC] {0}: {1}\r\n{2}\r\n\r\n", cur.GetType().Name, cur.Message, cur.StackTrace));
                    cur = cur.InnerException;
                }
            }
            finally
            {
                mIsProcessingClipboard = false;
            }
        }

        // {Run} 단축키: 게임에 Ctrl+C를 보내고 클립보드가 채워지기를 기다렸다 검색한다. 기다리는 동안 UI를 막지 않는다.
        private async void CopyAndSearchAsync()
        {
            if (mClipboardBlock) return; // 이미 처리 중
            mClipboardBlock = true;
            try
            {
                System.Windows.Forms.SendKeys.SendWait("^{c}");
                await Task.Delay(300);

                if (Clipboard.ContainsText(TextDataFormat.UnicodeText) || Clipboard.ContainsText(TextDataFormat.Text))
                    ItemTextParser(GetClipText(Clipboard.ContainsText(TextDataFormat.UnicodeText)));
            }
            catch (Exception ex) { AppLog.Write("[HOTKEY] " + ex.Message + "\r\n"); }
            finally { mClipboardBlock = false; }
        }

        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == Native.WM_SYSCOMMAND && (wParam.ToInt32() & 0xFFF0) == Native.SC_MINIMIZE)
            {
                Hide();
                handled = true;
                return IntPtr.Zero;
            }

            if (msg == Native.WM_CLIPBOARDUPDATE)
            {
                if (!mPausedHotKey && !mClipboardBlock)
                {
                    if (Native.GetForegroundWindow().Equals(Native.FindWindow(RS.PoeClass, RS.PoeCaption)))
                    {
                        ProcessClipboardAsync();
                    }
                }
            }
            else if (!mHotkeyProcBlock && msg == (int)0x312) //WM_HOTKEY
            {
                mHotkeyProcBlock = true;

                IntPtr findHwnd = Native.FindWindow(RS.PoeClass, RS.PoeCaption);

                if (Native.GetForegroundWindow().Equals(findHwnd))
                {
                    int hotkeyId = wParam.ToInt32();
                    if (hotkeyId >= 20001)
                    {
                        int ci = hotkeyId - 20001;
                        var customCmds = mConfigData.Options?.CustomCommands;
                        if (!mPausedHotKey && customCmds != null && ci >= 0 && ci < customCmds.Length)
                        {
                            var cc = customCmds[ci];
                            if (cc != null && cc.Keycode > 0 && !string.IsNullOrEmpty(cc.Command))
                                Native.SendChatCommand(cc.Command);
                        }
                        mHotkeyProcBlock = false;
                        return IntPtr.Zero;
                    }

                    int key_idx = wParam.ToInt32() - 10001;

                    try
                    {
                        ConfigShortcut shortcut = mConfigData.Shortcuts[key_idx];

                        if (shortcut != null && shortcut.Value != null)
                        {
                            string valueLower = shortcut.Value.ToLower();

                            if (valueLower == "{pause}")
                            {
                                mPausedHotKey = !mPausedHotKey;

                                if (mPausedHotKey)
                                {
                                    MessageBox.Show(Application.Current.MainWindow, "프로그램 동작을 일시 중지합니다." + '\n'
                                                    + "다시 시작하려면 일시 중지 단축키를 한번더 누르세요.", "POE 거래소 검색");
                                }
                                else
                                {
                                    MessageBox.Show(Application.Current.MainWindow, "프로그램 동작을 다시 시작합니다.", "POE 거래소 검색");
                                }

                                BringGameToFront();
                            }
                            else if (valueLower == "{close}")
                            {
                                if (this.Visibility == Visibility.Hidden)
                                {
                                    Native.SendMessage(findHwnd, 0x0101, new IntPtr(shortcut.Keycode), IntPtr.Zero);
                                }
                                else if (this.Visibility == Visibility.Visible)
                                {
                                    mIsEscHiding = true;
                                    Close();
                                }
                            }
                            else if (!mPausedHotKey)
                            {
                                if (valueLower == "{run}")
                                {
                                    CopyAndSearchAsync();
                                }
                                else
                                {
                                    // 채팅 명령어 전송 (예: {ENTER}/hideout{ENTER}).
                                    // {ENTER}본문{ENTER} 형식이면 본문만 추출해 SendInput 유니코드 주입(IME 우회).
                                    string val = shortcut.Value;
                                    string body = ExtractChatBody(val);
                                    if (body != null)
                                        Native.SendChatCommand(body);
                                    else
                                        System.Windows.Forms.SendKeys.SendWait(val);
                                }
                            }
                        }
                    }
                    catch (Exception)
                    {
                        ForegroundMessage("잘못된 단축키 명령입니다.", "단축키 에러", MessageBoxButton.OK, MessageBoxImage.Error);
                    }

                    handled = true;
                }

                mHotkeyProcBlock = false;
            }

            return IntPtr.Zero;
        }
    }
}
