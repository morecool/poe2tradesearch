using System;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Threading;

namespace Poe2TradeSearch
{
    /// <summary>
    /// App.xaml에 대한 상호 작용 논리
    /// </summary>
    public partial class App : Application, IDisposable
    {
        private System.Windows.Forms.NotifyIcon TrayIcon;

        // 시작 처리가 끝난 뒤의 UI 오류는 기록만 하고 계속 실행한다.
        private bool mStartupCompleted = false;

        // 같은 오류가 끝없이 반복되는 경우(예: 화면 그리기 오류)를 막는 한도
        private const int MaxErrorsInWindow = 5;
        private static readonly TimeSpan ErrorWindow = TimeSpan.FromSeconds(10);
        private readonly System.Collections.Generic.Queue<DateTime> mRecentErrors = new System.Collections.Generic.Queue<DateTime>();

        private void AppDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
        {
            WriteException("UI", e.Exception);
            e.Handled = true;

            DateTime now = DateTime.UtcNow;
            mRecentErrors.Enqueue(now);
            while (now - mRecentErrors.Peek() > ErrorWindow) mRecentErrors.Dequeue();

            if (!mStartupCompleted || e.Exception is OutOfMemoryException || mRecentErrors.Count >= MaxErrorsInWindow)
            {
                AppLog.Write("[UI] 오류로 프로그램을 종료합니다.\r\n\r\n");
                Shutdown(e.Exception.HResult);
            }
        }

        private static void WriteException(string source, Exception ex)
        {
            for (Exception cur = ex; cur != null; cur = cur.InnerException)
                AppLog.Write(String.Format("[{0}] {1}: {2}\r\n{3}\r\n\r\n", source, cur.GetType().Name, cur.Message, cur.StackTrace));
        }

        private Mutex m_Mutex = null;

        /// <summary>업데이트한 뒤 다시 시작할 때 붙인다. 이전 프로그램이 끝나기를 기다린다.</summary>
        internal const string UpdatedArgument = "--updated";

        protected virtual void Dispose(bool disposing)
        {
            if (disposing && (m_Mutex != null))
            {
                m_Mutex.ReleaseMutex();
                m_Mutex.Close();
                m_Mutex = null;
            }
        }

        public void Dispose()
        {
            TrayIcon.Visible = false;
            TrayIcon.Dispose();

            Dispose(true);
            GC.SuppressFinalize(this);
        }

        [STAThread]
        protected override void OnStartup(StartupEventArgs e)
        {
            bool createdNew;
            Assembly assembly = Assembly.GetExecutingAssembly();
            String MutexName = String.Format(CultureInfo.InvariantCulture, "Local\\{{{0}}}{{{1}}}", assembly.GetType().GUID, assembly.GetName().Name);
            m_Mutex = new Mutex(true, MutexName, out createdNew);

            bool isUpdated = Array.IndexOf(e.Args, UpdatedArgument) >= 0;
            if (!createdNew && isUpdated)
            {
                try { createdNew = m_Mutex.WaitOne(30000); }
                catch (AbandonedMutexException) { createdNew = true; } // 이전 프로그램이 정리하지 않고 끝났다
            }

            if (!createdNew)
            {
                MessageBox.Show("애플리케이션이 이미 시작되었습니다.", "중복 실행", MessageBoxButton.OK, MessageBoxImage.Information);
                Environment.Exit(-1);
                return;
            }

            // 게임이 그래픽카드를 쓰는 동안 창의 첫 화면이 빠지는 일을 피한다. 작은 창이라 CPU로 그려도 부담이 적다.
            System.Windows.Media.RenderOptions.ProcessRenderMode = System.Windows.Interop.RenderMode.SoftwareOnly;

            AppLog.RotateOnStartup();
            CleanUpUpdate();

            Application.Current.DispatcherUnhandledException += AppDispatcherUnhandledException;
            // 작업 스레드 오류는 종료를 막을 수 없으므로 원인만 남긴다.
            AppDomain.CurrentDomain.UnhandledException += (s, a) => WriteException("FATAL", a.ExceptionObject as Exception);

            Uri uri = new Uri("pack://application:,,,/Poe2TradeSearch;component/Icon1.ico");
            using (Stream iconStream = Application.GetResourceStream(uri).Stream)
            {
                TrayIcon = new System.Windows.Forms.NotifyIcon
                {
                    Icon = new Icon(iconStream),
                    Visible = true
                };

                var trayMenu = new System.Windows.Forms.ContextMenuStrip();
                var menuOpen = new System.Windows.Forms.ToolStripMenuItem("창 열기");
                var menuSite = new System.Windows.Forms.ToolStripMenuItem("POE2TOOLS 열기");
                var menuSep  = new System.Windows.Forms.ToolStripSeparator();
                var menuExit = new System.Windows.Forms.ToolStripMenuItem("종료");

                menuOpen.Click += (s, a) =>
                {
                    var win = Application.Current.MainWindow;
                    if (win != null) { win.Show(); win.Activate(); }
                };
                menuSite.Click += (s, a) =>
                {
                    try { Browser.Open("https://poe2tools.net/"); }
                    catch (Exception ex) { AppLog.Write("[BROWSER] 열기 실패: " + ex.Message + "\r\n"); }
                };
                menuExit.Click += (s, a) =>
                {
                    Application.Current.Shutdown();
                };

                trayMenu.Items.Add(menuOpen);
                trayMenu.Items.Add(menuSite);
                trayMenu.Items.Add(menuSep);
                trayMenu.Items.Add(menuExit);
                TrayIcon.ContextMenuStrip = trayMenu;

                TrayIcon.MouseClick += (sender, args) =>
                {
                    if (args.Button == System.Windows.Forms.MouseButtons.Left)
                    {
                        var win = Application.Current.MainWindow;
                        if (win != null)
                        {
                            win.Show();
                            win.Activate();
                            if (win.WindowState == System.Windows.WindowState.Minimized)
                                win.WindowState = System.Windows.WindowState.Normal;
                        }
                    }
                };
            }

            if (isUpdated)
                TrayIcon.ShowBalloonTip(5000, "Poe2TradeSearch", "v" + AppVersion.Display(assembly.GetName().Version) + "로 업데이트했습니다", System.Windows.Forms.ToolTipIcon.Info);

            base.OnStartup(e);

            // 창 Loaded 처리(우선순위가 더 높음)가 끝난 뒤에 실행된다.
            Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => mStartupCompleted = true));
        }

        // 이전 프로그램이 완전히 끝나기 전에는 그 파일을 지울 수 없어 몇 번 더 해 본다.
        private static void CleanUpUpdate()
        {
            string folder = AppDomain.CurrentDomain.BaseDirectory;
            System.Threading.Tasks.Task.Run(() =>
            {
                try { for (int i = 0; i < 10 && !UpdatePackage.CleanUp(folder); i++) Thread.Sleep(1000); }
                catch (Exception ex) { AppLog.Write("[UPDATE] 정리 실패: " + ex.Message + "\r\n"); }
            });
        }

        protected override void OnExit(ExitEventArgs e)
        {
            Dispose();
            base.OnExit(e);
        }
    }
}