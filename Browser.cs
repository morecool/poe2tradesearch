using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace Poe2TradeSearch
{
    /// <summary>
    /// 설정에서 고른 브라우저(없으면 Windows 기본 브라우저)로 웹 주소 열기. 앱이 관리자 권한이면 브라우저까지 관리자 권한이 되므로,
    /// 일반 권한으로 도는 바탕 화면(탐색기)에 열어 달라고 부탁한다.
    /// </summary>
    internal static class Browser
    {
        internal sealed class Installed
        {
            internal string Id;   // 등록 정보의 키 이름. 설정에는 이 값만 저장한다.
            internal string Name;
            internal string Path;
        }

        /// <summary>설정에서 고른 브라우저의 Id. 비어 있으면 Windows 기본 브라우저.</summary>
        internal static string SelectedId = "";

        /// <summary>Windows에 등록된 브라우저 목록</summary>
        internal static List<Installed> FindInstalled()
        {
            var found = new List<Installed>();
            foreach (RegistryHive hive in new[] { RegistryHive.CurrentUser, RegistryHive.LocalMachine })
                foreach (RegistryView view in new[] { RegistryView.Registry64, RegistryView.Registry32 })
                {
                    try
                    {
                        using (RegistryKey root = RegistryKey.OpenBaseKey(hive, view))
                        using (RegistryKey list = root.OpenSubKey(@"SOFTWARE\Clients\StartMenuInternet"))
                        {
                            if (list == null) continue;
                            foreach (string id in list.GetSubKeyNames())
                            {
                                if (id.Equals("IEXPLORE.EXE", StringComparison.OrdinalIgnoreCase)) continue; // 지금은 엣지를 여는 껍데기다
                                if (found.Exists(x => x.Id == id)) continue;
                                Installed browser = Read(list, id);
                                if (browser != null) found.Add(browser);
                            }
                        }
                    }
                    catch (Exception ex) { AppLog.Write("[BROWSER] 목록 읽기 실패: " + ex.Message + "\r\n"); }
                }
            found.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase));
            return found;
        }

        // 실행 파일이 없으면(삭제된 브라우저) null
        private static Installed Read(RegistryKey list, string id)
        {
            using (RegistryKey key = list.OpenSubKey(id))
            using (RegistryKey command = key?.OpenSubKey(@"shell\open\command"))
            {
                string path = (command?.GetValue(null) as string ?? "").Trim();
                if (path.StartsWith("\"")) path = path.Substring(1).Split('"')[0];
                if (!System.IO.File.Exists(path)) return null;

                string name = key.GetValue(null) as string;
                return new Installed { Id = id, Name = string.IsNullOrEmpty(name) ? id : name, Path = path };
            }
        }

        /// <summary>실패하면 예외. UI 스레드에서 부른다.</summary>
        internal static void Open(string url)
        {
            Uri uri;
            if (!Uri.TryCreate(url, UriKind.Absolute, out uri) || uri.Scheme != Uri.UriSchemeHttps)
                throw new ArgumentException("웹 주소가 아닙니다: " + url);
            string address = uri.AbsoluteUri; // 따옴표와 공백이 인코딩되어 있어 명령줄에 그대로 넣을 수 있다
            string browser = SelectedId == "" ? null : FindInstalled().Find(x => x.Id == SelectedId)?.Path;

            if (WinMain.IsAdministrator())
            {
                try
                {
                    if (browser != null) OpenFromDesktop(browser, "\"" + address + "\"");
                    else OpenFromDesktop(address);
                    return;
                }
                catch (Exception ex) { AppLog.Write("[BROWSER] 일반 권한으로 열기 실패: " + ex.Message + "\r\n"); }
                // 고른 브라우저의 경로는 일반 권한으로 바꿀 수 있는 곳에 있으므로 관리자 권한으로 실행하지 않는다.
                browser = null;
            }

            if (browser != null) Process.Start(browser, "\"" + address + "\"");
            else Process.Start(address);
        }

        private static void OpenFromDesktop(string file, string arguments = "")
        {
            var windows = (IShellWindows)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("9BA05972-F6A8-11CF-A442-00A0C90A8F39")));
            object location = 0, root = null; // CSIDL_DESKTOP
            int hwnd;
            var desktop = windows.FindWindowSW(ref location, ref root, SWC_DESKTOP, out hwnd, SWFO_NEEDDISPATCH) as IServiceProvider;
            if (desktop == null) throw new InvalidOperationException("바탕 화면을 찾지 못했습니다");

            Guid service = new Guid("4C96BE40-915C-11CF-99D3-00AA004AE837"); // SID_STopLevelBrowser
            Guid browserId = typeof(IShellBrowser).GUID;
            var browser = (IShellBrowser)desktop.QueryService(ref service, ref browserId);

            Guid dispatchId = new Guid("00020400-0000-0000-C000-000000000046"); // IDispatch
            object background = browser.QueryActiveShellView().GetItemObject(SVGIO_BACKGROUND, ref dispatchId);

            Native.AllowSetForegroundWindow(-1); // 새 창이 게임 뒤에 숨지 않게
            const System.Reflection.BindingFlags get = System.Reflection.BindingFlags.GetProperty, call = System.Reflection.BindingFlags.InvokeMethod;
            object shell = background.GetType().InvokeMember("Application", get, null, background, null);
            shell.GetType().InvokeMember("ShellExecute", call, null, shell, new object[] { file, arguments });
        }

        private const int SWC_DESKTOP = 8;
        private const int SWFO_NEEDDISPATCH = 1;
        private const uint SVGIO_BACKGROUND = 0;

        // 쓰지 않는 함수(_1, _2 …)는 순서를 맞추기 위한 자리다.
        [ComImport, Guid("85CB6900-4D95-11CF-960C-0080C7F4EE85"), InterfaceType(ComInterfaceType.InterfaceIsDual)]
        private interface IShellWindows
        {
            void _1(); void _2(); void _3(); void _4(); void _5(); void _6(); void _7(); void _8();
            [return: MarshalAs(UnmanagedType.IDispatch)]
            object FindWindowSW(ref object location, ref object root, int windowClass, out int hwnd, int options);
        }

        [ComImport, Guid("6D5140C1-7436-11CE-8034-00AA006009FA"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IServiceProvider
        {
            [return: MarshalAs(UnmanagedType.IUnknown)]
            object QueryService(ref Guid service, ref Guid interfaceId);
        }

        [ComImport, Guid("000214E2-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IShellBrowser
        {
            void _1(); void _2(); void _3(); void _4(); void _5(); void _6(); void _7(); void _8(); void _9(); void _10(); void _11(); void _12();
            IShellView QueryActiveShellView();
        }

        [ComImport, Guid("000214E3-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IShellView
        {
            void _1(); void _2(); void _3(); void _4(); void _5(); void _6(); void _7(); void _8(); void _9(); void _10(); void _11(); void _12();
            [return: MarshalAs(UnmanagedType.IDispatch)]
            object GetItemObject(uint item, ref Guid interfaceId);
        }
    }
}
