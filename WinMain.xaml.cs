// 0.5.22 (2026-12-30): 거래소 옵션 목록 자동 갱신 수정
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace Poe2TradeSearch
{
    /// <summary>
    /// WinMain.xaml에 대한 상호 작용 논리
    /// </summary>
    public partial class WinMain : Window
    {
        private static IntPtr mMainHwnd;
        private bool mClipboardListenerRegistered = false;
        private static bool mInstalledHotKey = false;
        public static bool mPausedHotKey = false;
        private Thread mGamePadThread;
        private bool mGamePadThreadRunning = false;

        public static DateTime mMouseHookCallbackTime;
        private bool mHotkeyProcBlock = false;
        private bool mClipboardBlock = false;
        private bool mIsProcessingClipboard = false;
        private bool mIsEscHiding = false;
        private volatile bool mLockUpdatePrice = false;
        private HwndSource mHwndSource = null;

        DispatcherTimer mAutoSearchTimer;
        private readonly DispatcherTimer mRepaintTimer = new DispatcherTimer();
        private bool mRepaintPending = false;

        public WinMain()
        {
            InitializeComponent();

            // 거래소/ninja API는 TLS 1.2+ 요구. .NET 4.6 기본값은 구버전 TLS를 포함할 수 있어 명시.
            System.Net.ServicePointManager.SecurityProtocol =
                System.Net.SecurityProtocolType.Tls12 | System.Net.SecurityProtocolType.Tls13;

            mAdministrator = IsAdministrator();
            mAutoSearchTimer = new DispatcherTimer();
            mAutoSearchTimer.Interval = TimeSpan.FromSeconds(1);
            mAutoSearchTimer.Tick += new EventHandler(AutoSearchTimer_Tick);
            tkPriceInfo.Tag = tkPriceInfo.Text = "다시 검색을 누르면 시세를 찾습니다";
            AttachExactRowHandlers();

            mRepaintTimer.Interval = TimeSpan.FromMilliseconds(300);
            mRepaintTimer.Tick += (s, ev) => { mRepaintTimer.Stop(); Repaint(); };
            this.DpiChanged += (s, ev) => RepaintSoon();

            // 트레이에서 다시 열 때도 숨길 시간을 처음부터 잰다
            this.IsVisibleChanged += (s, ev) =>
            {
                if (!this.IsVisible) return;
                RepaintSoon();
                mRepaintTimer.Stop();
                mRepaintTimer.Start(); // 늦게 빠지는 경우를 위해 잠시 뒤 한 번 더
                RestartHideTimer();
                mAutoHide.NoteGame(IsGameInFront() ?? true);
            };
        }

        // 창을 띄울 때 첫 화면이 모니터에 나오지 않으면, WPF는 그 뒤로 바뀐 부분만 그려서 창의 일부만 보인다.
        // 내용이 바뀌지 않았어도 창 전체를 다시 그리게 한다. 여러 번 불러도 화면 갱신이 끝난 뒤 한 번만 한다.
        private void RepaintSoon()
        {
            if (mRepaintPending) return;
            mRepaintPending = true;
            Dispatcher.BeginInvoke(DispatcherPriority.ContextIdle, new Action(() =>
            {
                mRepaintPending = false;
                Repaint();
            }));
        }

        private void Repaint()
        {
            if (this.IsVisible) Native.InvalidateRect(new WindowInteropHelper(this).Handle, IntPtr.Zero, false);
        }

        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            tbVersion.Text = "v" + AppVersion.Display(System.Reflection.Assembly.GetExecutingAssembly().GetName().Version);

            if (!Setting())
            {
                Application.Current.Shutdown(0xD); //ERROR_INVALID_DATA
                return;
            }

            Browser.SelectedId = mConfigData.Options.Browser ?? "";
            ckMinTier.IsChecked = mConfigData.Options.SearchMinTier;

            // 저장된 창 위치 복원 (없으면 XAML 기본값 30,30 유지)
            RestoreWindowPosition();

            // 저장된 UI 배율(글자 크기) 적용
            ApplyUiScale();

            // 저장된 배경색·글자색 적용
            ApplyTheme();

            string outString = "";

            if (!LoadData(out outString))
            {
                this.Visibility = Visibility.Hidden;
                Application.Current.Shutdown(0xD); //ERROR_INVALID_DATA
                return;
            }

            /////////////
            RS.ServerType = RS.ServerType == "" ? mConfigData.Options.League : RS.ServerType;
            RS.ServerType = RS.ServerType.Replace(" ", "%20");
            RS.ServerLang = (byte)(mConfigData.Options.TradeServer == 1 ? 1 : 0); // 0=한국(카카오), 1=글로벌

            ComboBox[] cbs = { cbOrbs, cbSplinters, cbCorrupt, cbInfluence1, cbInfluence2 };
            foreach (ComboBox cb in cbs)
            {
                ControlTemplate ct = cb.Template;
                Popup popup = ct.FindName("PART_Popup", cb) as Popup;
                if (popup != null)
                    popup.Placement = PlacementMode.Top;
            }

            foreach (ParserDictionary item in mParserData.Currency.Entries)
            {
                if (item.Hidden == false)
                    cbOrbs.Items.Add(item.Text[0]);
            }
            // 기본값: 엑잘티드 오브
            int exaltedIdx = cbOrbs.Items.IndexOf("엑잘티드 오브");
            cbOrbs.SelectedIndex = exaltedIdx >= 0 ? exaltedIdx : 0;

            UpdateTitle();
            this.Visibility = Visibility.Hidden;

            // poe.ninja 시세 백그라운드 프리로드
            System.Threading.Tasks.Task.Run(() => FetchNinjaPrices());

            // 거래소 데이터가 24시간 지났으면 백그라운드 갱신
            RefreshDataIfStale();

            // 새 버전 확인 (백그라운드, 실패는 조용히 무시). 게임 중에 꺼지지 않도록 자동 설치는 시작할 때만 한다.
            CheckUpdate(false, mConfigData.Options.AutoUpdate);

            // 1시간마다 새 버전과 오래된 거래소 데이터를 확인
            DispatcherTimer updateCheckTimer = new DispatcherTimer();
            updateCheckTimer.Interval = TimeSpan.FromHours(1);
            updateCheckTimer.Tick += (s, ev) =>
            {
                CheckUpdate(false);
                RefreshDataIfStale();
            };
            updateCheckTimer.Start();

            /////////////////
            mMainHwnd = new WindowInteropHelper(this).Handle;
            mHwndSource = HwndSource.FromHwnd(mMainHwnd);
            mHwndSource.AddHook(new HwndSourceHook(WndProc));
            // 우리 창(드롭다운 목록 포함)이 받은 클릭을 기억한다
            InputManager.Current.PreProcessInput += (s, ev) =>
            {
                MouseButtonEventArgs click = ev.StagingItem.Input as MouseButtonEventArgs;
                if (click == null || click.ChangedButton != MouseButton.Left || click.ButtonState != MouseButtonState.Pressed) return;
                mOwnClick = MouseHook.LeftDownCount;
                mOwnClickTime = mHideClock.Elapsed;
            };

            if (mAdministrator)
            {
                foreach (var item in mConfigData.Shortcuts)
                {
                    if (item.Keycode > 0 && (item.Value ?? "") != "")
                    {
                        if (!mDisableClip && item.Value.ToLower() == "{run}")
                            mDisableClip = true;
                        else if (item.Value.ToLower() == "{close}")
                            closeKeyCode = item.Keycode;
                    }
                }

                // 창 활성화 후킹 사용시 가끔 꼬여서 타이머로 교체
                //InstallRegisterHotKey();
                //EventHook.EventAction += new EventHandler(WinEvent);
                //EventHook.Start();

                MouseHook.CtrlWheelEnabled = mConfigData.Options.UseCtrlWheel;
                MouseHook.MouseAction += new EventHandler(MouseEvent);
            }

            // 마우스 훅은 게임 화면 클릭으로 시세 창을 숨기는 데도 쓰므로 권한과 관계없이 등록한다.
            // 게임만 관리자 권한이면 Windows가 클릭을 알려 주지 않는다.
            MouseHook.GameClicked += new EventHandler(GameClickEvent);
            mMouseHookCallbackTime = DateTime.Now;
            MouseHook.Start();

            DispatcherTimer timer = new DispatcherTimer();
            timer.Interval = TimeSpan.FromMilliseconds(1000);
            timer.Tick += new EventHandler(Timer_Tick);
            timer.Start();

            // 게임으로 돌아가거나 지정한 시간(HideDelay)이 지나면 시세 창을 숨긴다.
            mHideTimer = new DispatcherTimer();
            mHideTimer.Interval = TimeSpan.FromMilliseconds(200);
            mHideTimer.Tick += new EventHandler(HideTimer_Tick);
            mHideTimer.Start();

            if (!mDisableClip)
            {
                mClipboardListenerRegistered = Native.AddClipboardFormatListener(mMainHwnd);
            }

            mGamePadThreadRunning = true;
            mGamePadThread = new Thread(GamePadPollingLoop);
            mGamePadThread.IsBackground = true;
            mGamePadThread.Start();

            // 활성 거래소 리그 목록 백그라운드 프리페치 및 만료 리그 자동 전환
            // 못 받으면 종료된 리그로 계속 검색해 모두 실패하므로, 받을 때까지 간격을 늘려 가며 다시 시도한다.
            System.Threading.Tasks.Task.Run(async () =>
            {
                for (int delay = 10; ; delay = Math.Min(delay * 2, 300))
                {
                    bool success;
                    var list = FetchLeagues(mConfigData?.Options?.TradeServer ?? 0, out success);
                    if (success)
                    {
                        EnsureValidLeague(list);
                        _ = Dispatcher.BeginInvoke(new Action(UpdateTitle)); // 방금 받은 한글 이름 반영
                        return;
                    }
                    await System.Threading.Tasks.Task.Delay(TimeSpan.FromSeconds(delay));
                }
            });
        }

        private void Window_Activated(object sender, EventArgs e)
        {

        }

        private void Window_Deactivated(object sender, EventArgs e)
        {
            WindowInteropHelper helper = new WindowInteropHelper(this);
            long ip = Native.SetWindowLong(
                helper.Handle,
                Native.GWL_EXSTYLE,
                Native.GetWindowLong(helper.Handle, Native.GWL_EXSTYLE) | Native.WS_EX_NOACTIVATE
            );
        }

        private void TbOpt0_0_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (!this.IsFocused)
            {
                WindowInteropHelper helper = new WindowInteropHelper(this);
                long ip = Native.SetWindowLong(
                    helper.Handle,
                    Native.GWL_EXSTYLE,
                    Native.GetWindowLong(helper.Handle, Native.GWL_EXSTYLE) & ~Native.WS_EX_NOACTIVATE
                );
                Native.SetForegroundWindow(helper.Handle);
            }
        }

        private async void Button_Click(object sender, RoutedEventArgs e)
        {
            string sEntity;
            string[] exchange = null;

            if (bdExchange.Visibility == Visibility.Visible && cbOrbs.SelectedIndex >= 0)
            {
                exchange = new string[2];

                ParserDictionary exchange_item1 = (!string.IsNullOrEmpty(mItemBaseName.NameKR) ? GetExchangeItem(0, mItemBaseName.NameKR) : null)
                                                  ?? GetExchangeItem(0, mItemBaseName.TypeKR);
                ParserDictionary exchange_item2 = GetExchangeItem(0, (string)cbOrbs.SelectedValue);

                if (exchange_item1 == null || exchange_item2 == null)
                {
                    ForegroundMessage("선택한 교환 아이템 코드가 잘못되었습니다.", "에러", MessageBoxButton.OK, MessageBoxImage.Error);
                    return;
                }

                exchange[0] = exchange_item1.Id;
                exchange[1] = exchange_item2.Id;

                if (!OpenBrowser(
                        RS.ExchangeUrl[RS.ServerLang] + RS.ServerType + "/?q="
                        + Uri.EscapeDataString(
                            "{\"exchange\":{\"status\":{\"option\":\"online\"},\"have\":[\"" + exchange[0] + "\"],\"want\":[\"" + exchange[1] + "\"]}}"
                        )
                    )) return;
            }
            else
            {
                sEntity = CreateJson(GetItemOptions(), false);

                if (sEntity == null || sEntity == "")
                {
                    ForegroundMessage("Json 생성을 실패했습니다.", "에러", MessageBoxButton.OK, MessageBoxImage.Error);
                    return;
                }

                string tradeUrl = RS.TradeUrl[RS.ServerLang] + RS.ServerType;
                string apiUrl = RS.TradeApi[RS.ServerLang] + RS.ServerType;
                string pageId = mPriceCache.FindPageId(apiUrl, sEntity, DateTime.UtcNow);
                if (mConfigData.Options.ServerRedirect || sEntity == mComplexQuery)
                {
                    if (!OpenBrowser(TradeQuery.BrowserUrl(tradeUrl, sEntity))) return;
                }
                else if (pageId != null)
                {
                    // 방금 시세를 찾은 조건이면 그 결과 페이지를 연다. 같은 검색을 한 번 더 보내지 않는다.
                    if (!OpenBrowser(tradeUrl + "/" + pageId)) return;
                }
                else
                {
                    double blockedSec;
                    if (RateLimit.IsBlocked(out blockedSec))
                    {
                        ForegroundMessage(
                            "너무 잦은 검색으로 인해 거래소 요청이 일시 제한되었습니다.\n" + RateLimiter.Describe(blockedSec) + " 후에 다시 시도해주세요. (Rate Limit)",
                            "거래소 요청 제한",
                            MessageBoxButton.OK, MessageBoxImage.Warning
                        );
                        return;
                    }

                    // 응답을 기다리는 동안 UI를 막지 않는다. 버튼은 중복 요청을 막기 위해 잠근다.
                    ItemBaseName searchedItem = mItemBaseName;
                    string request_result = null;
                    string error = "";
                    string searchId = null;
                    btnSearch.IsEnabled = false;
                    try
                    {
                        double wait;
                        while ((wait = RateLimit.TryAcquire(RateLimiter.Search)) > 0)
                        {
                            if (wait > 30)
                            {
                                ForegroundMessage("거래소 요청 제한에 걸리지 않도록 잠시 쉬고 있습니다.\n" + RateLimiter.Describe(wait) + " 후에 다시 시도해주세요.",
                                    "요청 속도 조절", MessageBoxButton.OK, MessageBoxImage.Information);
                                return;
                            }
                            btnSearch.Content = RateLimiter.Describe(wait) + " 뒤에 엽니다";
                            await System.Threading.Tasks.Task.Delay(wait > 1 ? 1000 : (int)(wait * 1000) + 50);
                            if (!ReferenceEquals(searchedItem, mItemBaseName)) return; // 다른 아이템을 복사했으면 그만둔다

                            // 기다리는 사이 시세 창이 같은 조건을 찾았으면 그 결과를 연다.
                            pageId = mPriceCache.FindPageId(apiUrl, sEntity, DateTime.UtcNow);
                            if (pageId != null)
                            {
                                if (OpenBrowser(tradeUrl + "/" + pageId)) Hide();
                                return;
                            }
                        }

                        request_result = await System.Threading.Tasks.Task.Run(() =>
                        {
                            string response = SendHTTP(sEntity, apiUrl, mConfigData.Options.ServerTimeout, out error);
                            if (!string.IsNullOrEmpty(response))
                            {
                                try
                                {
                                    ResultData resultData = Json.Deserialize<ResultData>(response);
                                    // API 응답 id를 브라우저로 열기 전 검증 (URL 조작/명령 탈취 방지)
                                    if (IsSafeTradeId(resultData.ID)) searchId = resultData.ID;
                                }
                                catch (Exception ex) { AppLog.Write("[BROWSER] 응답 읽기 실패: " + ex.Message + "\r\n"); }
                            }
                            return response;
                        });
                    }
                    finally
                    {
                        btnSearch.IsEnabled = true;
                        SetSearchButtonText(RS.ServerLang == 0);
                    }

                    if ((request_result ?? "") == "")
                    {
                        if (RateLimit.IsBlocked(out blockedSec))
                        {
                            ForegroundMessage(
                                "너무 잦은 검색으로 인해 거래소 요청이 일시 제한되었습니다.\n" + RateLimiter.Describe(blockedSec) + " 후에 다시 시도해주세요. (Rate Limit)",
                                "거래소 요청 제한",
                                MessageBoxButton.OK, MessageBoxImage.Warning
                            );
                        }
                        else if (error == TradeError.TooManyConditions)
                        {
                            // 로그인한 브라우저는 조건을 더 많이 쓸 수 있으므로 같은 조건을 넘긴다.
                            if (ReferenceEquals(searchedItem, mItemBaseName) && OpenBrowser(TradeQuery.BrowserUrl(tradeUrl, sEntity))) Hide();
                        }
                        else
                        {
                            ForegroundMessage(
                                string.IsNullOrEmpty(error) ? "거래소가 빈 응답을 보냈습니다. 다시 시도해주세요." : error,
                                "검색 실패",
                                MessageBoxButton.OK, MessageBoxImage.Information
                            );
                        }
                        return;
                    }

                    if (searchId == null)
                    {
                        ForegroundMessage("거래소 응답을 읽지 못했습니다. 다시 시도해주세요.", "검색 실패", MessageBoxButton.OK, MessageBoxImage.Information);
                        return;
                    }
                    mPriceCache.Add(new PriceSearch { Url = apiUrl, Query = sEntity, Id = searchId, SearchedAt = DateTime.UtcNow });
                    if (!OpenBrowser(tradeUrl + "/" + searchId)) return;

                    // 기다리는 사이 다른 아이템을 복사했으면 그 시세 창은 닫지 않는다.
                    if (!ReferenceEquals(searchedItem, mItemBaseName)) return;
                }
            }

            Hide();
        }

        private bool OpenBrowser(string url)
        {
            try
            {
                Browser.Open(url);
                return true;
            }
            catch (Exception ex)
            {
                AppLog.Write("[BROWSER] 열기 실패: " + ex.Message + "\r\n");
                ForegroundMessage("웹 페이지를 열지 못했습니다. 기본 브라우저를 확인해주세요.", "에러", MessageBoxButton.OK, MessageBoxImage.Error);
                return false;
            }
        }

        private void Button_Click_1(object sender, RoutedEventArgs e)
        {
            // "최소화" 버튼: 트레이로 숨김 (완전 종료는 창 오른쪽 위 X 버튼에서만).
            SaveWindowPosition(); // 숨김 전 위치 저장
            Hide();
        }

        private void tbVersion_MouseLeftButtonDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            if (mLatestRelease != null) AskUpdate();
            else CheckUpdate(true);
        }

        // 현재 창 위치를 Config에 화면 픽셀로 저장.
        private void SaveWindowPosition()
        {
            try
            {
                if (mConfigData?.Options == null) return;
                IntPtr hwnd = new WindowInteropHelper(this).Handle;
                if (hwnd == IntPtr.Zero || Native.IsIconic(hwnd) || !Native.GetWindowRect(hwnd, out Native.RECT rect)) return;
                mConfigData.Options.Position = WindowPlace.Format(rect.Left, rect.Top);
                SaveConfig();
            }
            catch { /* 위치 저장 실패는 무시 (UX 비핵심) */ }
        }

        // 저장된 Position을 창 위치로 복원. 모니터를 분리했거나 해상도가 바뀌었으면 가까운 모니터 안으로 옮긴다.
        private void RestoreWindowPosition()
        {
            try
            {
                double scale = VisualTreeHelper.GetDpi(this).DpiScaleX;
                if (!WindowPlace.TryParse(mConfigData?.Options?.Position, scale, out int left, out int top)) return;

                IntPtr hwnd = new WindowInteropHelper(this).Handle;
                Native.RECT target = new Native.RECT { Left = left, Top = top, Right = left + 100, Bottom = top + 100 };
                if (!Native.TryGetWorkArea(target, out Native.RECT work)) return;

                // 최소 100px는 화면 안에 보이도록 (완전 화면 밖 방지)
                Native.MoveWindowTo(hwnd, WindowPlace.Clamp(left, work.Left, work.Right, 100), WindowPlace.Clamp(top, work.Top, work.Bottom, 100));
            }
            catch { /* 복원 실패 시 XAML 기본 위치 사용 */ }
        }

        private void cbAiiCheck_Checked(object sender, RoutedEventArgs e)
        {
            bool is_checked = e.RoutedEvent.Name == "Checked";

            for (int i = 0; i < 10; i++)
            {
                if (((CheckBox)this.FindName("tbOpt" + i + "_2")).IsEnabled == true)
                    ((CheckBox)this.FindName("tbOpt" + i + "_2")).IsChecked = is_checked;
            }
        }

        private void CbOrbs_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (((ComboBox)sender).Name == "cbOrbs")
            {
                cbSplinters.SelectionChanged -= CbOrbs_SelectionChanged;
                cbSplinters.SelectedIndex = 0;
                cbSplinters.SelectionChanged += CbOrbs_SelectionChanged;
                cbSplinters.FontWeight = FontWeights.Normal;
            }
            else
            {
                cbOrbs.SelectionChanged -= CbOrbs_SelectionChanged;
                cbOrbs.SelectedIndex = 0;
                cbOrbs.SelectionChanged += CbOrbs_SelectionChanged;
                cbOrbs.FontWeight = FontWeights.Normal;
            }

            ((ComboBox)sender).FontWeight = ((ComboBox)sender).SelectedIndex == 0 ? FontWeights.Normal : FontWeights.SemiBold;

            SetSearchButtonText(RS.ServerLang == 0);
            TkPrice_MouseLeftButtonDown(null, null);
        }

        private void TkPrice_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            // 화폐 시세는 ninja 캐시에서 자동으로 표시하므로 새로 찾을 것이 없다.
            if (bdExchange.Visibility == Visibility.Visible && cbOrbs.SelectedIndex >= 0) return;

            UpdatePriceThreadWorker(GetItemOptions(), null, false); // 직접 누르면 항상 새로 찾는다
        }

        private void tkPriceInfo_MouseRightButtonDown(object sender, MouseButtonEventArgs e)
        {
            ToggleDetail();
        }

        // 최저값 검색 토글: 설정에 저장. 파싱 시점(Ctrl+C)에 반영되므로 다음 복사부터 적용.
        private void ckMinTier_Changed(object sender, RoutedEventArgs e)
        {
            if (mConfigData == null) return;
            mConfigData.Options.SearchMinTier = ckMinTier.IsChecked == true;
            SaveConfig();
            if (ckMinTier.IsChecked == true) ckExact.IsChecked = false; // 서로 반대 기능
        }

        // "정확히" 토글: 조건만 바꾸고 검색은 하지 않는다. 자동 체크된 옵션이 많으면 0건이 되기 쉬워,
        // 비교할 옵션을 고른 뒤 시세 글자를 클릭해 검색하게 한다. 설정에는 저장하지 않는다.
        private void ckExact_Changed(object sender, RoutedEventArgs e)
        {
            if (mExactUpdating) return;

            bool isExact = ckExact.IsChecked == true;
            if (isExact)
            {
                ckMinTier.IsChecked = false;
                // 최저값으로 파싱한 행에는 실제 수치가 없으므로 원문을 다시 파싱한다.
                if (mParsedWithMinTier && !string.IsNullOrEmpty(mLastItemText))
                {
                    bool sameBase = ckSameBase.IsChecked == true;
                    mSkipAutoSearch = true;
                    try { ItemTextParser(mLastItemText); }
                    finally { mSkipAutoSearch = false; }
                    SetExactChecked(true); // 파싱이 꺼 놓은 체크를 되돌린다
                    ckSameBase.IsChecked = sameBase;
                }
            }
            ApplyExactRows(isExact);
            if (bdExchange.Visibility == Visibility.Visible) return; // 화폐는 옵션 조건이 없다 → 떠 있는 시세를 유지

            // 이전 조건의 결과가 새 조건의 시세로 보이지 않게 지운다.
            ShowTooManyConditions(false);
            mPriceCts?.Cancel();
            mLockUpdatePrice = false;
            mAutoSearchTimer.Stop();
            liPrice.Items.Clear();
            tkPriceCount.Text = "";
            cbPriceListTotal.Text = "0/0 검색";
            SetPriceStatus(isExact ? "다시 검색을 누르면 똑같은 수치만 찾습니다" : (string)tkPriceInfo.Tag);
            tkPrice_ReSet(null, null);
        }

        // 사용자가 검색 조건을 바꿨을 때 바로 다시 검색 (자동 검색을 끈 경우와 화폐는 제외)
        private void RestartPriceSearch()
        {
            if (mItemBaseName == null || mConfigData == null || mConfigData.Options.AutoSearchDelay <= 0) return;
            if (this.Visibility != Visibility.Visible || bdExchange.Visibility == Visibility.Visible) return;

            mPriceCts?.Cancel();
            mLockUpdatePrice = false;
            mAutoSearchTimer.Stop();
            UpdatePriceThreadWorker(GetItemOptions(), null);
        }

        private void tkPrice_ReSet(object sender, RoutedEventArgs e)
        {
            try
            {
                if (tkPriceCount != null)
                {
                    SetPriceStale(true);
                    RefreshScoreLater();
                }
            }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine("가격 정보 색상 변경 실패: " + ex.Message); }
        }

        private void btnDetail_Click(object sender, RoutedEventArgs e)
        {
            ToggleDetail();
        }

        // 옵션 화면과 매물 목록 화면을 바꾼다.
        private void ToggleDetail()
        {
            tabControl1.SelectedIndex = tabControl1.SelectedIndex == 0 ? 1 : 0;
        }

        // 안쪽 콤보박스의 선택 변경도 여기로 올라오므로, 탭 자체가 바뀐 경우만 처리한다.
        private void tabControl1_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!ReferenceEquals(e.OriginalSource, tabControl1) || btnDetail == null) return;
            btnDetail.Content = tabControl1.SelectedIndex == 1 ? "옵션 보기" : "자세히";
        }

        private void btnRefresh_Click(object sender, RoutedEventArgs e)
        {
            TkPrice_MouseLeftButtonDown(null, null);
        }

        // 제목 줄을 직접 그리므로 창 이동도 직접 처리한다.
        private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ButtonState == MouseButtonState.Pressed) DragMove();
        }

        private void btnExit_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }

        // 사용자가 누를 때만 온다 (파싱 중 코드로 바꾸는 것은 Click이 아니다).
        private void ckSameBase_Click(object sender, RoutedEventArgs e)
        {
            tkPrice_ReSet(null, null);
            RestartPriceSearch();
        }

        private void Button_Click_3(object sender, RoutedEventArgs e)
        {
            MessageBox.Show(Application.Current.MainWindow,
                "단축키는 관리자 권한이 필요합니다." + '\n'
                + "동작하지 않으면 종료한 뒤 관리자 권한으로 다시 실행해주세요." + '\n' + '\n'
                + "버전: " + GetFileVersion() + " (DATA." + mFilterData[0].Upddate + ")" + '\n' + '\n'
                + "원작: https://github.com/phiDelPark/PoeTradeSearch" + '\n'
                + "POE2 포팅: https://poe2tools.net/" + '\n' + '\n'
                + "시세 보는법:" + '\n'
                + "  큰 글자는 가장 싼 매물, 그 아래는 다음으로 싼 매물입니다." + '\n'
                + "  많은 가격 20 신성(8개) = 조회한 매물 중 8개가 약 20 신성" + '\n' + '\n'
                + "저항 합산: 앞 체크 시 원소와 카오스를 각각 총합으로 검색 (화염20+냉기20 → 원소 40↑)" + '\n'
                + "           체크 해제 시 각 저항 개별 검색" + '\n' + '\n'
                + ShortcutHelp()
                + "리그/검색 옵션은 ⚙ 버튼으로 설정 가능합니다.",
                "POE2 거래소 검색"
                );

            BringGameToFront();
        }

        // 설정에서 바꿀 수 있으므로 지금 쓰는 키를 보여 준다. 없음으로 둔 기능은 뺀다.
        private string ShortcutHelp()
        {
            string[,] labels =
            {
                { "{run}", "아이템 시세 검색" }, { "/hideout", "은신처로 이동" }, { "/remaining", "맵 내의 남은 몬스터 수 표시" },
                { "{pause}", "일시 중지" }, { "{close}", "창 숨기기" }
            };

            string help = "";
            for (int i = 0; mConfigData.Shortcuts != null && i < labels.GetLength(0); i++)
            {
                ConfigShortcut shortcut = Array.Find(mConfigData.Shortcuts, x => (x.Value ?? "").ToLower().Contains(labels[i, 0]));
                if (shortcut == null || shortcut.Keycode <= 0) continue;
                help += "   " + (shortcut.Ctrl ? "Ctrl+" : "") + KeyInterop.KeyFromVirtualKey(shortcut.Keycode) + ") " + labels[i, 1] + '\n';
            }
            return help == "" ? "" : help + '\n';
        }

        private void Button_Click_Setting(object sender, RoutedEventArgs e)
        {
            // 현재 {Run} 단축키 항목 찾기
            ConfigShortcut runShortcut = null;
            if (mConfigData.Shortcuts != null)
                runShortcut = System.Array.Find(mConfigData.Shortcuts, x => (x.Value ?? "").ToLower() == "{run}");

            bool useAutoClip = !mDisableClip;
            int currentKeycode = runShortcut?.Keycode ?? 0;
            bool currentCtrl = runShortcut?.Ctrl ?? false;

            int currentHideDelay = mConfigData.Options.HideDelay;

            int hideoutKeycode = 0, remainingKeycode = 0;
            if (mConfigData.Shortcuts != null)
            {
                var hideoutShortcut = System.Array.Find(mConfigData.Shortcuts, x => (x.Value ?? "").ToLower().Contains("/hideout"));
                var remainingShortcut = System.Array.Find(mConfigData.Shortcuts, x => (x.Value ?? "").ToLower().Contains("/remaining"));
                hideoutKeycode = hideoutShortcut?.Keycode ?? 0;
                remainingKeycode = remainingShortcut?.Keycode ?? 0;
            }

            WinSetting dlg = new WinSetting(useAutoClip, currentKeycode, currentCtrl, currentHideDelay, mConfigData.Options.League, mConfigData.Options.TradeServer, mConfigData.Options.UseCtrlWheel, mConfigData.Options.UiScale, mConfigData.Options.GamePadEnabled, mConfigData.Options.GamePadButton, hideoutKeycode, remainingKeycode, mConfigData.Options.BackgroundColor, mConfigData.Options.TextColor, mConfigData.Options.CustomCommands, mConfigData.Options.Browser, mConfigData.Options.AutoCheckMode) { AutoUpdate = mConfigData.Options.AutoUpdate };
            dlg.Owner = this;

            if (dlg.ShowDialog() == true)
            {
                mConfigData.Options.HideDelay = dlg.HideDelay;
                mConfigData.Options.AutoCheckMode = dlg.AutoCheckMode;
                ApplyShortcutSetting(dlg.UseAutoClip, dlg.CapturedKeycode, dlg.UseCtrl);

                if (mConfigData.Options.League != dlg.League)
                {
                    mConfigData.Options.League = dlg.League;
                    RS.ServerType = dlg.League.Replace(" ", "%20");
                    mNinjaLastFetch = DateTime.MinValue; // 리그 변경 시 캐시 즉시 무효화
                }
                else
                {
                    mConfigData.Options.League = dlg.League;
                    RS.ServerType = dlg.League.Replace(" ", "%20");
                }
                UpdateTitle();

                // 거래소 서버 전환 (0=한국, 1=글로벌)
                mConfigData.Options.TradeServer = dlg.TradeServer;
                RS.ServerLang = (byte)dlg.TradeServer;
                SetSearchButtonText(RS.ServerLang == 0);

                // 훅 자체는 클릭 감지용으로 상시 유지 — 휠 처리만 플래그로 on/off
                mConfigData.Options.UseCtrlWheel = dlg.UseCtrlWheel;
                mConfigData.Options.AutoUpdate = dlg.AutoUpdate;
                MouseHook.CtrlWheelEnabled = mAdministrator && dlg.UseCtrlWheel;

                mConfigData.Options.Browser = Browser.SelectedId = dlg.BrowserId;

                mConfigData.Options.UiScale = dlg.UiScale;
                ApplyUiScale();

                mConfigData.Options.GamePadEnabled = dlg.GamePadEnabled;
                mConfigData.Options.GamePadButton = dlg.GamePadButton;

                mConfigData.Options.BackgroundColor = dlg.BackgroundColor;
                mConfigData.Options.TextColor = dlg.TextColor;
                ApplyTheme();

                if (mConfigData.Shortcuts != null)
                {
                    var hideoutShortcut = System.Array.Find(mConfigData.Shortcuts, x => (x.Value ?? "").ToLower().Contains("/hideout"));
                    var remainingShortcut = System.Array.Find(mConfigData.Shortcuts, x => (x.Value ?? "").ToLower().Contains("/remaining"));
                    if (hideoutShortcut != null) hideoutShortcut.Keycode = dlg.HideoutKeycode;
                    if (remainingShortcut != null) remainingShortcut.Keycode = dlg.RemainingKeycode;
                }

                // 이전 키를 모두 해제한다. 새 키는 게임 창이 앞에 오면 Timer_Tick이 등록한다.
                // 여기서 바로 등록하면 게임 밖에서도 ESC·F2 등을 가로챈다.
                mConfigData.Options.CustomCommands = dlg.CustomCommands;
                RemoveRegisterHotKey();

                SaveConfig();
            }
        }

        // UI 배율 적용: 루트 Grid에 ScaleTransform → 레이아웃 통째 비례 확대(어긋남 없음).
        // SizeToContent="WidthAndHeight"라 창 크기도 자동 반영.
        private void ApplyUiScale()
        {
            double scale = mConfigData.Options.UiScale;
            if (scale <= 0) scale = 1.0;
            if (rootGrid != null)
                rootGrid.LayoutTransform = new System.Windows.Media.ScaleTransform(scale, scale);
        }

        // 설정의 배경색·글자색에 맞춰 모든 색을 정한다. XAML은 DynamicResource로 참조하므로 여기서만 바꾸면 전부 바뀐다.
        private void ApplyTheme()
        {
            foreach (KeyValuePair<string, string> color in Theme.Build(mConfigData.Options.BackgroundColor, mConfigData.Options.TextColor))
                System.Windows.Application.Current.Resources[color.Key] = ToBrush(color.Value);
        }

        private void ApplyShortcutSetting(bool useAutoClip, int keycode, bool useCtrl)
        {
            // {Run} 항목 업데이트
            if (mConfigData.Shortcuts != null)
            {
                ConfigShortcut runShortcut = System.Array.Find(mConfigData.Shortcuts, x => (x.Value ?? "").ToLower() == "{run}");
                if (runShortcut != null)
                {
                    runShortcut.Keycode = useAutoClip ? 0 : keycode;
                    runShortcut.Ctrl = useAutoClip ? false : useCtrl;
                }
            }

            // 클립보드 감지 모드 전환
            bool wasAutoClip = !mDisableClip;
            mDisableClip = !useAutoClip;

            if (useAutoClip && wasAutoClip == false)
            {
                // 수동 → 자동: 클립보드 감시 등록
                if (!mClipboardListenerRegistered)
                    mClipboardListenerRegistered = Native.AddClipboardFormatListener(mMainHwnd);
            }
            else if (!useAutoClip && wasAutoClip)
            {
                // 자동 → 수동: 클립보드 감시 해제
                if (mClipboardListenerRegistered)
                {
                    Native.RemoveClipboardFormatListener(mMainHwnd);
                    mClipboardListenerRegistered = false;
                }
            }

            // Config.txt 저장
            SaveConfig();

            string msg = "설정이 저장되었습니다.";
            if (!mAdministrator && !useAutoClip)
                msg += "\n단축키는 관리자 권한이 없어 작동하지 않습니다.\n프로그램을 관리자 권한으로 다시 실행해주세요.";
            MessageBox.Show(this, msg, "설정 완료");
        }

        private void cbPriceListCount_DropDownOpened(object sender, EventArgs e)
        {
            // 탭 컨트로 뒤에 있어서 Window_Loaded 에서 작동안해 여기서 처리
            if (cbPriceListCount.Tag == null)
            {
                ControlTemplate ct = cbPriceListCount.Template;
                Popup popup = ct.FindName("PART_Popup", cbPriceListCount) as Popup;
                if (popup != null)
                    popup.Placement = PlacementMode.Top;
                cbPriceListCount.Tag = 1;
            }
        }

        private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            int virtualKey = KeyInterop.VirtualKeyFromKey(e.Key);
            if ((closeKeyCode > 0 && virtualKey == closeKeyCode) || (closeKeyCode <= 0 && e.Key == Key.Escape))
            {
                mIsEscHiding = true;
                Close();
                e.Handled = true;
            }
        }

        private void Window_Closing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            if (mIsEscHiding)
            {
                mIsEscHiding = false;
                e.Cancel = true;
                SaveWindowPosition(); // 숨김 시에도 위치 저장
                Keyboard.ClearFocus();
                this.Visibility = Visibility.Hidden;
                // 자동 시세 검색으로 바뀐 텍스트 닫을때 초기화
                tkPriceCount.Text = "";
                SetPriceStatus((string)tkPriceInfo.Tag);
                return;
            }

            if (mIsRestarting)
            {
                SaveWindowPosition();
                return;
            }

            // 오른쪽 위 X 버튼: 종료 확인 후 완전 종료. (최소화 버튼은 Hide()만 함)
            MessageBoxResult result = MessageBox.Show(this, "프로그램을 종료하시겠습니까?", "종료 확인",
                MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (result == MessageBoxResult.Yes)
            {
                SaveWindowPosition(); // 종료 전 현재 창 위치 저장
                e.Cancel = false;
                Application.Current.Shutdown();
                return;
            }

            e.Cancel = true;
            SaveWindowPosition(); // 숨김 시에도 위치 저장
            Keyboard.ClearFocus();
            this.Visibility = Visibility.Hidden;
            // 자동 시세 검색으로 바뀐 텍스트 닫을때 초기화
            tkPriceCount.Text = "";
            SetPriceStatus((string)tkPriceInfo.Tag);
        }

        private void Window_Closed(object sender, EventArgs e)
        {
            mGamePadThreadRunning = false;

            // 메시지 훅 해제 (상주 앱 자원 정리)
            if (mHwndSource != null)
            {
                mHwndSource.RemoveHook(new HwndSourceHook(WndProc));
                mHwndSource = null;
            }

            if (mClipboardListenerRegistered)
            {
                Native.RemoveClipboardFormatListener(mMainHwnd);
                mClipboardListenerRegistered = false;
            }

            if (mAdministrator && mConfigData != null)
            {
                if (mInstalledHotKey)
                    RemoveRegisterHotKey();
            }
            MouseHook.Stop();
        }

        private bool mGamePadLTAprevPressed = false;

        private void GamePadPollingLoop()
        {
            while (mGamePadThreadRunning)
            {
                int delay = 100;
                try
                {
                    bool pressed = false;
                    if (!mConfigData.Options.GamePadEnabled) delay = 1000;
                    // 나중에 연결해도 인식하도록 계속 확인한다. 연결되지 않은 패드 조회는 느리므로 간격을 둔다.
                    else if (!GamePad.TryGetButtonPressed(mConfigData.Options.GamePadButton, out pressed)) delay = 2000;

                    if (pressed && !mGamePadLTAprevPressed && !mPausedHotKey
                        && Native.GetForegroundWindow().Equals(Native.FindWindow(RS.PoeClass, RS.PoeCaption)))
                    {
                        Dispatcher.BeginInvoke(new Action(CopyAndSearchAsync));
                    }
                    mGamePadLTAprevPressed = pressed;
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine("게임패드 확인 실패: " + ex.Message);
                    delay = 2000;
                }

                Thread.Sleep(delay);
            }
        }

        private void UpdateTitle()
        {
            string leagueName = mConfigData?.Options?.League;
            if (string.IsNullOrEmpty(leagueName))
            {
                leagueName = RS.DefaultLeague;
            }
            tbLeague.Text = LeagueName.ToKorean(leagueName);
            this.Title = "POE2 거래소 검색 - " + tbLeague.Text;
        }

        /// <summary>
        /// 현재 설정된 리그가 공식 활성 리그 목록에 없으면(시즌 종료/만료 등) 최신 시즌으로 자동 전환
        /// </summary>
        private void EnsureValidLeague(List<LeagueEntry> activeLeagues)
        {
            if (activeLeagues == null || activeLeagues.Count == 0) return;

            string currentLeague = mConfigData?.Options?.League;
            if (string.IsNullOrEmpty(currentLeague))
            {
                currentLeague = RS.DefaultLeague;
            }

            // 현재 리그가 공식 활성 목록에 존재하는지 확인 (대소문자 무시)
            bool exists = false;
            foreach (var entry in activeLeagues)
            {
                if (!string.IsNullOrEmpty(entry.Id) && entry.Id.Equals(currentLeague, StringComparison.OrdinalIgnoreCase))
                {
                    exists = true;
                    // 공식 Id 대소문자로 정규화
                    if (entry.Id != currentLeague && mConfigData?.Options != null)
                    {
                        mConfigData.Options.League = entry.Id;
                        RS.ServerType = entry.Id.Replace(" ", "%20");
                    }
                    break;
                }
            }

            if (exists) return; // 기존 리그가 여전히 유효하므로 유지

            // 유효하지 않은 경우: 시즌 만료 -> 최신 리그 자동 선정
            bool isHardcore = currentLeague.IndexOf("HC", StringComparison.OrdinalIgnoreCase) >= 0 ||
                             currentLeague.IndexOf("Hardcore", StringComparison.OrdinalIgnoreCase) >= 0;

            LeagueEntry target = null;
            if (isHardcore)
            {
                // 최신 하드코어 리그 탐색 (Standard/Hardcore 제외한 HC 리그 우선)
                foreach (var entry in activeLeagues)
                {
                    if (!string.IsNullOrEmpty(entry.Id) &&
                        !entry.Id.Equals("Hardcore", StringComparison.OrdinalIgnoreCase) &&
                        !entry.Id.Equals("Standard", StringComparison.OrdinalIgnoreCase) &&
                        (entry.Id.StartsWith("HC ", StringComparison.OrdinalIgnoreCase) ||
                         entry.Id.IndexOf("HC", StringComparison.OrdinalIgnoreCase) >= 0))
                    {
                        target = entry;
                        break;
                    }
                }
                // 없으면 영구 Hardcore
                if (target == null)
                {
                    target = activeLeagues.Find(l => "Hardcore".Equals(l.Id, StringComparison.OrdinalIgnoreCase));
                }
            }

            // 일반 리그이거나 하드코어 대상을 못 찾았으면 최신 챌린지 리그(목록 첫 번째 항목)
            if (target == null && activeLeagues.Count > 0)
            {
                target = activeLeagues[0];
            }

            if (target != null && !string.IsNullOrEmpty(target.Id))
            {
                string oldLeague = mConfigData?.Options?.League ?? "";
                string newLeague = target.Id;

                System.Diagnostics.Debug.WriteLine($"[League Auto-Migrate] 만료된 리그 '{oldLeague}' -> 최신 시즌 '{newLeague}'(으)로 자동 전환됨");

                if (mConfigData?.Options != null)
                {
                    mConfigData.Options.League = newLeague;
                }
                RS.ServerType = newLeague.Replace(" ", "%20");
                SaveConfig();

                // UI 스레드에서 창 타이틀 갱신
                Dispatcher.BeginInvoke(new Action(UpdateTitle));

                // ninja 시세 캐시 무효화 및 새 리그로 재조회
                mNinjaLastFetch = DateTime.MinValue;
                System.Threading.Tasks.Task.Run(() => FetchNinjaPrices());
            }
        }
    }
}