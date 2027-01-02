// 0.5.22 (2026-12-30): 거래소 옵션 목록 자동 갱신 수정
using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text;
using System.Threading;
using System.Windows;

namespace Poe2TradeSearch
{
    public partial class WinMain : Window
    {

        private string SendHTTPWithRetry(string entity, string urlString, int timeout = 5, int maxRetries = 3, int delayMs = 1000)
        {
            for (int attempt = 1; attempt <= maxRetries; attempt++)
            {
                string result = SendHTTP(entity, urlString, timeout);
                if (!string.IsNullOrEmpty(result))
                {
                    return result;
                }

                if (attempt < maxRetries)
                {
                    Thread.Sleep(delayMs);
                }
            }
            return null;
        }

        private bool FilterDataUpdate(string path)
        {
            return DataPairUpdate(path, "stats", "Filters", StatData.Prepare);
        }

        private bool ItemDataUpdate(string path)
        {
            return DataPairUpdate(path, "items", "Items", null);
        }

        private bool StaticDataUpdate(string path)
        {
            return DataPairUpdate(path, "static", "Static", null);
        }

        // 거래소 data/{api}를 KR/EN 받아 {prefix}KO.txt / {prefix}EN.txt로 저장.
        // 둘 다 받고 파싱까지 성공한 뒤에만 쓴다 (한쪽만 덮어써지는 것 방지).
        // 예외는 여기서 막는다: 스레드에서 새면 앱이 종료된다 (응답이 오류 페이지인 경우 등).
        private bool DataPairUpdate(string path, string api, string prefix, Action<PoeData, bool> process)
        {
            bool success = false;
            string krUrl = "https://poe.kakaogames.com/api/trade2/data/" + api;
            string enUrl = "https://www.pathofexile.com/api/trade2/data/" + api;

            Thread thread = new Thread(() =>
            {
                try
                {
                    string krResult = SendHTTPWithRetry(null, krUrl, 5, 3, 1000);
                    if (string.IsNullOrEmpty(krResult)) return;

                    string enResult = SendHTTPWithRetry(null, enUrl, 5, 3, 1000);
                    if (string.IsNullOrEmpty(enResult)) return;

                    PoeData krData = Json.Deserialize<PoeData>(krResult);
                    PoeData enData = Json.Deserialize<PoeData>(enResult);
                    if (krData?.Result == null || enData?.Result == null) return;

                    process?.Invoke(krData, true);
                    process?.Invoke(enData, false);

                    string now = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ");
                    krData.Upddate = now;
                    enData.Upddate = now;
                    string krJson = Json.Serialize<PoeData>(krData);
                    string enJson = Json.Serialize<PoeData>(enData);

                    SafeFile.WriteAllText(path + prefix + "KO.txt", krJson);
                    SafeFile.WriteAllText(path + prefix + "EN.txt", enJson);

                    success = true;
                }
                catch (Exception ex) { AppLog.Write("[REFRESH] " + prefix + " 데이터 받기 실패: " + ex.Message + "\r\n"); }
            });

            thread.IsBackground = true;
            thread.Start();
            thread.Join();

            return success;
        }

        // 거래소 데이터(Filters/Items/Static)가 이 시간보다 오래됐으면 다시 받는다.
        private const double DataRefreshHours = 24;

        // 갱신이 겹치지 않게 막는다. UI 스레드에서만 읽고 쓴다.
        private bool mDataRefreshing = false;

        // 앱 시작 시와 1시간마다 호출. 패치로 추가된 mod/베이스가 옛 목록 때문에 매칭되지 않는 시간을 줄인다.
        // 백그라운드에서 받고, 성공한 데이터만 메모리에 교체한다. 실패하면 기존 파일을 그대로 쓰고 다음 시간에 다시 시도한다.
        private void RefreshDataIfStale()
        {
#if DEBUG
            string path = System.IO.Path.GetFullPath(@"..\..\") + "_POE_Data\\";
#else
            string path = System.IO.Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location) + "\\data\\";
#endif
            if (mDataRefreshing) return;
            if (!IsDataStale(path, "Filters") && !IsDataStale(path, "Items") && !IsDataStale(path, "Static")) return;

            mDataRefreshing = true;
            ShowDataState("거래소 데이터 갱신 중…", "최신 옵션 목록을 받고 있습니다. 끝나기 전에는 새로 추가된 옵션이 인식되지 않을 수 있습니다.");

            System.Threading.Tasks.Task.Run(() =>
            {
                // 하나가 실패해도 나머지는 받는다. 옵션 목록(Filters)이 가장 중요하므로 먼저 받아 바로 적용한다.
                bool filters = RefreshPair(path, "Filters", FilterDataUpdate, data =>
                {
                    mFilterData = data;
                    BuildFilterIndex(0);
                    BuildFilterIndex(1);
                });
                bool items = RefreshPair(path, "Items", ItemDataUpdate, data => mItemsData = data);
                bool statics = RefreshPair(path, "Static", StaticDataUpdate, data => mStaticData = data);

                Dispatcher.BeginInvoke((Action)(() =>
                {
                    mDataRefreshing = false;
                    if (filters && items && statics) ShowDataState("", null);
                    else ShowDataState("⚠ 거래소 데이터 갱신 실패", "이전에 받은 목록을 사용합니다. 새로 추가된 옵션이 인식되지 않을 수 있습니다.\n1시간 안에 자동으로 다시 시도하며, 앱을 다시 켜면 바로 시도합니다.");
                }));
            });
        }

        // 파일 수정 시각 기준: 기존 파일엔 upddate가 없는 경우가 있어 신뢰할 수 없다.
        private static bool IsDataStale(string path, string prefix)
        {
            return Array.Exists(new[] { "KO.txt", "EN.txt" }, x =>
                !File.Exists(path + prefix + x)
                || (DateTime.UtcNow - File.GetLastWriteTimeUtc(path + prefix + x)).TotalHours >= DataRefreshHours);
        }

        // 오래된 데이터만 받아 교체한다. 받을 필요가 없었거나 성공하면 true.
        private bool RefreshPair(string path, string prefix, Func<string, bool> download, Action<PoeData[]> apply)
        {
            try
            {
                if (!IsDataStale(path, prefix)) return true;
                if (!download(path)) return false;

                PoeData[] data = ReadDataPair(path, prefix);
                // 파싱(UI 스레드)과 겹치지 않게 교체는 UI 스레드에서.
                Dispatcher.BeginInvoke((Action)(() => apply(data)));
                return true;
            }
            catch (Exception ex)
            {
                AppLog.Write("[REFRESH] " + prefix + " 갱신 실패: " + ex.Message + "\r\n");
                return false;
            }
        }

        private void ShowDataState(string text, string toolTip)
        {
            tbDataState.Text = text;
            tbDataState.ToolTip = toolTip;
        }

        // {prefix}KO.txt, {prefix}EN.txt → [0]=KO, [1]=EN
        private PoeData[] ReadDataPair(string path, string prefix)
        {
            return new PoeData[]
            {
                Json.Deserialize<PoeData>(File.ReadAllText(path + prefix + "KO.txt", Encoding.UTF8)),
                Json.Deserialize<PoeData>(File.ReadAllText(path + prefix + "EN.txt", Encoding.UTF8))
            };
        }

        // 시작 시 GitHub 최신 릴리스와 현재 버전을 비교해 새 버전이 있으면 알림.
        // 네트워크 오류 등은 조용히 무시 (업데이트 확인 실패가 앱 사용을 막지 않도록).
        // 이 포크의 릴리스를 본다. 원본의 릴리스를 받으면 포크의 수정이 사라진다.
        private const string ReleaseLatestApi = "https://api.github.com/repos/morecool/poe2tradesearch/releases/latest";
        private GithubRelease mLatestRelease = null; // 지금보다 새 버전. 없으면 null
        private bool mIsRestarting = false;          // 업데이트를 마치고 다시 시작하는 중. 종료할지 묻지 않는다
        private int mUpdating = 0;                   // 설치하는 동안 1

        /// <param name="install">새 버전이 있으면 묻지 않고 설치한다 (설정에서 켠 경우, 시작할 때만)</param>
        private void CheckUpdate(bool manualClick = false, bool install = false)
        {
            // 마우스 훅 딜레이 회피 위해 다른 데이터 갱신과 동일하게 쓰레드 처리.
            Thread thread = new Thread(() =>
            {
                try
                {
                    string sResult = SendHTTP(null, ReleaseLatestApi, 5);
                    if (string.IsNullOrEmpty(sResult))
                    {
                        if (manualClick)
                        {
                            Dispatcher.BeginInvoke((Action)delegate ()
                            {
                                MessageBox.Show(
                                    Application.Current.MainWindow,
                                    "업데이트 정보를 가져올 수 없습니다.\n네트워크 연결을 확인해주세요.",
                                    "업데이트 확인",
                                    MessageBoxButton.OK,
                                    MessageBoxImage.Warning);
                            });
                        }
                        return;
                    }

                    GithubRelease release = Json.Deserialize<GithubRelease>(sResult);
                    if (release == null || release.Prerelease || string.IsNullOrEmpty(release.TagName))
                    {
                        if (manualClick)
                        {
                            Dispatcher.BeginInvoke((Action)delegate ()
                            {
                                MessageBox.Show(
                                    Application.Current.MainWindow,
                                    "최신 버전을 사용 중입니다.",
                                    "업데이트 확인",
                                    MessageBoxButton.OK,
                                    MessageBoxImage.Information);
                            });
                        }
                        return;
                    }

                    if (!AppVersion.TryParse(release.TagName, out Version latest)) return;
                    if (!AppVersion.TryParse(GetFileVersion(), out Version current)) return;

                    if (latest <= current)
                    {
                        if (manualClick)
                        {
                            Dispatcher.BeginInvoke((Action)delegate ()
                            {
                                MessageBox.Show(
                                    Application.Current.MainWindow,
                                    "최신 버전을 사용 중입니다.",
                                    "업데이트 확인",
                                    MessageBoxButton.OK,
                                    MessageBoxImage.Information);
                            });
                        }
                        return;
                    }

                    Dispatcher.BeginInvoke((Action)delegate ()
                    {
                        if (mUpdating != 0) return;
                        mLatestRelease = release;
                        // 구버전인 경우 눈에 확 띄는 문구와 굵은 글씨로 변경
                        tbVersion.Text = "🔔 새 버전(v" + AppVersion.Display(latest) + ") 업데이트 가능! [클릭하여 설치]";
                        tbVersion.SetResourceReference(System.Windows.Controls.TextBlock.ForegroundProperty, "AppDanger");
                        tbVersion.FontWeight = FontWeights.Bold;
                        tbVersion.ToolTip = "클릭하면 새 버전을 설치하고 다시 시작합니다.\n(현재: v" + AppVersion.Display(current) + " → 최신: v" + AppVersion.Display(latest) + ")";

                        if (install) InstallUpdate(true);
                        else if (manualClick) AskUpdate();
                    });
                }
                catch
                {
                    if (manualClick)
                    {
                        Dispatcher.BeginInvoke((Action)delegate ()
                        {
                            MessageBox.Show(
                                Application.Current.MainWindow,
                                "업데이트 확인 중 오류가 발생했습니다.",
                                "업데이트 확인",
                                MessageBoxButton.OK,
                                MessageBoxImage.Error);
                        });
                    }
                }
            });

            thread.IsBackground = true;
            thread.Start();
        }

        private void AskUpdate()
        {
            if (mUpdating != 0 || mLatestRelease == null) return;
            MessageBoxResult r = MessageBox.Show(
                Application.Current.MainWindow,
                "새 버전이 있습니다.\n\n현재: v" + GetFileVersion() + "\n최신: " + mLatestRelease.TagName
                    + "\n\n지금 업데이트할까요?\n설치가 끝나면 프로그램이 다시 시작됩니다. 설정은 유지됩니다.",
                "업데이트", MessageBoxButton.YesNo, MessageBoxImage.Information);
            if (r == MessageBoxResult.Yes) InstallUpdate(false);
        }

        /// <summary>새 버전을 받아 파일을 바꾸고 다시 시작한다. 실패하면 쓰던 버전을 그대로 둔다.</summary>
        private void InstallUpdate(bool quiet)
        {
            if (Interlocked.Exchange(ref mUpdating, 1) != 0) return;
            GithubRelease release = mLatestRelease;
            string label = tbVersion.Text;
            tbVersion.Text = release.TagName + " 설치 중… 끝나면 다시 시작합니다";

            Thread thread = new Thread(() =>
            {
                try
                {
                    DownloadAndReplace(release);
                    Dispatcher.BeginInvoke((Action)delegate ()
                    {
                        mIsRestarting = true;
                        Application.Current.Shutdown();
                    });
                }
                catch (Exception ex)
                {
                    AppLog.Write("[UPDATE] " + ex + "\r\n");
                    Dispatcher.BeginInvoke((Action)delegate ()
                    {
                        mUpdating = 0;
                        tbVersion.Text = label;
                        tbVersion.ToolTip = "업데이트하지 못했습니다: " + ex.Message + "\n클릭하면 다시 시도합니다";
                        if (quiet) return;
                        MessageBoxResult r = MessageBox.Show(
                            Application.Current.MainWindow,
                            "업데이트하지 못했습니다. 쓰던 버전은 그대로입니다.\n\n" + ex.Message + "\n\n다운로드 페이지를 열어 직접 설치할까요?",
                            "업데이트", MessageBoxButton.YesNo, MessageBoxImage.Warning);
                        if (r == MessageBoxResult.Yes) OpenBrowser(AppVersion.ReleaseUrl(release.HtmlUrl));
                    });
                }
            });
            thread.IsBackground = true;
            thread.Start();
        }

        private static void DownloadAndReplace(GithubRelease release)
        {
            GithubAsset asset = Array.Find(release.Assets ?? new GithubAsset[0], a => a.Name == UpdatePackage.AssetName);
            if (asset == null || string.IsNullOrEmpty(asset.Digest) || !UpdatePackage.IsTrustedUrl(asset.Url))
                throw new InvalidDataException("설치할 파일을 찾지 못했습니다");

            // 관리자 권한으로 실행할 파일이므로, 확인한 뒤 바뀌지 않도록 디스크를 거치지 않고 메모리에서 푼다.
            UpdatePackage package = UpdatePackage.Read(Download(asset.Url), asset.Digest);

            string exe = System.Reflection.Assembly.GetExecutingAssembly().Location, folder = Path.GetDirectoryName(exe);
            package.Install(folder, Path.GetFileName(exe), path =>
            {
                Version actual, expected;
                if (!AppVersion.TryParse(System.Diagnostics.FileVersionInfo.GetVersionInfo(path).ProductVersion, out actual)
                    || !AppVersion.TryParse(release.TagName, out expected) || actual != expected)
                    throw new InvalidDataException("받은 프로그램의 버전이 다릅니다");
            });

            try
            {
                // 새 프로그램은 이 프로그램이 끝나기를 기다린다. 그 전에 꺼졌으면 실행되지 않는 파일이다.
                using (package.LockPlaced())
                using (var started = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(exe, App.UpdatedArgument)
                    { UseShellExecute = false, WorkingDirectory = folder }))
                    if (started.WaitForExit(3000)) throw new InvalidOperationException("새 버전이 실행되지 않아 되돌렸습니다");
            }
            catch
            {
                package.Rollback();
                throw;
            }
        }

        private static byte[] Download(string url)
        {
            HttpWebRequest request = (HttpWebRequest)WebRequest.Create(url);
            request.UserAgent = RS.UserAgent;
            request.Timeout = request.ReadWriteTimeout = 30000;
            using (WebResponse response = request.GetResponse())
            using (Stream stream = response.GetResponseStream())
            using (MemoryStream content = new MemoryStream())
            {
                byte[] buffer = new byte[81920];
                int read;
                while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
                {
                    content.Write(buffer, 0, read);
                    if (content.Length > UpdatePackage.MaxBytes) throw new InvalidDataException("받은 파일이 너무 큽니다");
                }
                return content.ToArray();
            }
        }
    }
}
