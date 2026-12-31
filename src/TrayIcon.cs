using Microsoft.UI.Xaml;
using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
namespace TTTTileStudio
{
    public static class TrayIcon
    {
        private const int NIM_ADD = 0x00000000;
        private const int NIM_MODIFY = 0x00000001;
        private const int NIM_DELETE = 0x00000002;
        private const int NIM_SETVERSION = 0x00000004;
        private const int WM_DESTROY = 0x0002;
        private const int WM_COMMAND = 0x0111;
        private const int WM_LBUTTONDOWN = 0x0201;
        private const int WM_LBUTTONUP = 0x0202;
        private const int WM_RBUTTONUP = 0x0205;
        private const int WM_LBUTTONDBLCLK = 0x0203;
        private const int WM_CONTEXTMENU = 0x007B;
        private const int NIF_MESSAGE = 0x00000001;
        private const int NIF_ICON = 0x00000002;
        private const int NIF_TIP = 0x00000004;
        private const int NIF_INFO = 0x00000010;
        private const int NIIF_INFO = 0x00000001;
        private const int TPM_RIGHTBUTTON = 0x0002;
        private const uint MF_STRING = 0x0000;
        private const uint MF_SEPARATOR = 0x0800;
        private const uint MF_CHECKED = 0x0008;
        private const int IDM_OPEN = 1001;
        private const int IDM_EXIT = 1003;
        private const int IDM_DYNAMIC_ON = 1004;
        private const int IDM_DYNAMIC_OFF = 1005;
        private const int WM_APP = 0x8000;
        private const int WM_TRAY = WM_APP + 77;
        private const int WM_USER_REFRESH_ICON = WM_APP + 78;
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct NOTIFYICONDATA
        {
            public int cbSize;
            public IntPtr hWnd;
            public int uID;
            public int uFlags;
            public int uCallbackMessage;
            public IntPtr hIcon;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
            public string szTip;
            public int dwState;
            public int dwStateMask;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
            public string szInfo;
            public int uTimeoutOrVersion;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)]
            public string szInfoTitle;
            public int dwInfoFlags;
            public Guid guidItem;
            public IntPtr hBalloonIcon;
        }
        [StructLayout(LayoutKind.Sequential)]
        private struct POINT { public int X; public int Y; }
        [StructLayout(LayoutKind.Sequential)]
        private struct WNDCLASS
        {
            public int style;
            public IntPtr lpfnWndProc;
            public int cbClsExtra;
            public int cbWndExtra;
            public IntPtr hInstance;
            public IntPtr hIcon;
            public IntPtr hCursor;
            public IntPtr hbrBackground;
            [MarshalAs(UnmanagedType.LPWStr)] public string lpszMenuName;
            [MarshalAs(UnmanagedType.LPWStr)] public string lpszClassName;
        }
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern bool Shell_NotifyIcon(int dwMessage, ref NOTIFYICONDATA lpData);
        [DllImport("user32.dll")]
        private static extern int GetSystemMetrics(int nIndex);
        [DllImport("user32.dll")]
        private static extern IntPtr LoadIcon(IntPtr hInstance, int lpIconName);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern uint ExtractIconEx(string lpszFile, int nIconIndex,
            out IntPtr phiconLarge, out IntPtr phiconSmall, uint nIcons);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern ushort RegisterClass(ref WNDCLASS lpClass);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr CreateWindowEx(int dwExStyle, string lpClassName, string lpWindowName,
            int dwStyle, int x, int y, int w, int h, IntPtr hWndParent, IntPtr hMenu, IntPtr hInstance, IntPtr lpParam);
        [DllImport("user32.dll")]
        private static extern bool DestroyWindow(IntPtr hWnd);
        private static extern bool UnregisterClass(string lpClassName, IntPtr hInstance);
        [DllImport("user32.dll")]
        private static extern IntPtr DefWindowProc(IntPtr hWnd, int Msg, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")]
        private static extern bool GetMessage(out MSG lpMsg, IntPtr hWnd, uint wMsgFilterMin, uint wMsgFilterMax);
        [DllImport("user32.dll")]
        private static extern bool TranslateMessage(ref MSG lpMsg);
        [DllImport("user32.dll")]
        private static extern IntPtr DispatchMessage(ref MSG lpMsg);
        [DllImport("user32.dll")]
        private static extern bool PostMessage(IntPtr hWnd, int Msg, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")]
        private static extern bool PostQuitMessage(int nExitCode);
        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool PostMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);
        [DllImport("user32.dll")]
        private static extern int TrackPopupMenu(IntPtr hMenu, uint uFlags, int x, int y, int nItem, IntPtr hWnd, IntPtr lpRect);
        [DllImport("user32.dll")]
        private static extern bool GetCursorPos(out POINT lpPoint);
        [DllImport("user32.dll")]
        private static extern IntPtr CreatePopupMenu();
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern bool AppendMenuW(IntPtr hMenu, uint uFlags, int uIDNewItem, string lpNewItem);
        [DllImport("user32.dll")]
        private static extern bool DestroyMenu(IntPtr hMenu);
        [DllImport("kernel32.dll")]
        private static extern IntPtr GetModuleHandle(string lpModuleName);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int RegisterWindowMessage(string lpString);
        [DllImport("user32.dll", SetLastError = true)]
        private static extern IntPtr CreateIconFromResourceEx(byte[] presbits, uint dwResSize,
            bool fIcon, uint dwVer, int cxDesired, int cyDesired, uint uFlags);
        [DllImport("user32.dll")]
        private static extern bool DestroyIcon(IntPtr hIcon);
        [StructLayout(LayoutKind.Sequential)]
        private struct MSG
        {
            public IntPtr hwnd;
            public int message;
            public IntPtr wParam;
            public IntPtr lParam;
            public int time;
            public POINT pt;
        }
        private delegate IntPtr WndProcDelegate(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);
        private static WndProcDelegate _keepAlive;
        private static NOTIFYICONDATA _nid;
        private static volatile bool _added;
        private static Thread _thread;
        private static IntPtr _trayWnd;
        private static int _taskbarCreatedMsg;
        private static string _tip = "TTTTile Studio";
        private static readonly object _nidLock = new object();
        private static Microsoft.UI.Dispatching.DispatcherQueue _uiDq;
        private static int _lastMenuTick;
        private static int _lastShowTick;
        public static event Action ShowWindow;
        public static event Action<bool> SetAllDynamic;
        public static event Action ExitRequested;
        public static bool Running => _thread != null && _thread.IsAlive;
        public static bool Added => _added;
        public static IntPtr TrayWindow => _trayWnd;
        public static bool Start()
        {
            if (Running) return true;
            try
            {
                try { _uiDq = Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread(); } catch { }
                _thread = new Thread(TrayLoop);
                _thread.IsBackground = true;
                _thread.SetApartmentState(ApartmentState.STA);
                _thread.Start();
                for (int i = 0; i < 60 && _trayWnd == IntPtr.Zero && _thread.IsAlive; i++) Thread.Sleep(50);
                for (int i = 0; i < 60 && !_added && _thread.IsAlive; i++) Thread.Sleep(50);
                return _added;
            }
            catch { return false; }
        }
        private static void AddIcon()
        {
            try
            {
                if (_trayWnd == IntPtr.Zero) return;
                lock (_nidLock)
                {
                IntPtr old = _nid.hIcon;
                _nid.uFlags = NIF_MESSAGE | NIF_ICON | NIF_TIP;
                _nid.hIcon = LoadAppIcon(GetModuleHandle(null));
                _nid.szTip = Clamp(_tip);
                if (Shell_NotifyIcon(NIM_ADD, ref _nid))
                {
                    _nid.uTimeoutOrVersion = 4;
                    Shell_NotifyIcon(NIM_SETVERSION, ref _nid);
                    _added = true;
                    WriteStateFile("added");
                    if (old != IntPtr.Zero) DestroyIcon(old);
                }
                else
                {
                    if (_nid.hIcon != IntPtr.Zero && _nid.hIcon != old) DestroyIcon(_nid.hIcon);
                    _nid.hIcon = old;
                    _added = false;
                }
                }
            }
            catch { _added = false; }
        }
        private static void TrayLoop()
        {
            try
            {
                var hInst = GetModuleHandle(null);
                try { _taskbarCreatedMsg = RegisterWindowMessage("TaskbarCreated"); } catch { _taskbarCreatedMsg = 0; }
                var wc = new WNDCLASS();
                wc.style = 0x0000;
                _keepAlive = WndProc;
                wc.lpfnWndProc = Marshal.GetFunctionPointerForDelegate(_keepAlive);
                wc.hInstance = hInst;
                wc.lpszClassName = "TTTTileStudioTray";
                RegisterClass(ref wc);
                _trayWnd = CreateWindowEx(0, "TTTTileStudioTray", "TTTTileStudioTray",
                    0, 0, 0, 0, 0, IntPtr.Zero, IntPtr.Zero, hInst, IntPtr.Zero);
                if (_trayWnd == IntPtr.Zero) return;
                _nid = new NOTIFYICONDATA();
                _nid.cbSize = Marshal.SizeOf(typeof(NOTIFYICONDATA));
                _nid.hWnd = _trayWnd;
                _nid.uID = 1;
                _nid.uCallbackMessage = WM_TRAY;
                AddIcon();
                if (!_added) return;
                MSG msg;
                while (GetMessage(out msg, IntPtr.Zero, 0, 0))
                {
                    TranslateMessage(ref msg);
                    DispatchMessage(ref msg);
                }
            }
            catch { }
            finally { _added = false; }
        }
        private static IntPtr LoadAppIcon(IntPtr hInst)
        {
            try
            {
                string custom = SettingsStore.Load().TrayIconPath;
                if (!string.IsNullOrEmpty(custom) && File.Exists(custom))
                {
                    IntPtr h = LoadIcoForTray(custom);
                    if (h != IntPtr.Zero) return h;
                }
            }
            catch { }
            try
            {
                IntPtr trayIcon = LoadEmbeddedTrayIcon();
                if (trayIcon != IntPtr.Zero) return trayIcon;
            }
            catch { }
            try
            {
                string exe = null;
                try { exe = System.Diagnostics.Process.GetCurrentProcess().MainModule.FileName; } catch { }
                if (!string.IsNullOrEmpty(exe))
                {
                    IntPtr big, small;
                    if (ExtractIconEx(exe, 0, out big, out small, 1) > 0)
                    {
                        if (big != IntPtr.Zero)
                        {
                            if (small != IntPtr.Zero) DestroyIcon(small);
                            return big;
                        }
                        if (small != IntPtr.Zero) return small;
                    }
                }
            }
            catch { }
            return LoadIcon(hInst, 32512 );
        }
        private static IntPtr LoadEmbeddedTrayIcon()
        {
            var asm = typeof(TrayIcon).Assembly;
            byte[] ico;
            using (var s = asm.GetManifestResourceStream("Studio.Res.tray.ico"))
            {
                if (s == null) return IntPtr.Zero;
                ico = new byte[s.Length];
                s.Read(ico, 0, ico.Length);
            }
            return IcoBytesToTrayHandle(ico);
        }
        private static IntPtr LoadIcoForTray(string path)
        {
            byte[] ico = File.ReadAllBytes(path);
            return IcoBytesToTrayHandle(ico);
        }
        private static IntPtr IcoBytesToTrayHandle(byte[] ico)
        {
            if (ico == null || ico.Length < 22) return IntPtr.Zero;
            int targetW = GetSystemMetrics(49);
            int targetH = GetSystemMetrics(50);
            if (targetW <= 0) targetW = 16;
            if (targetH <= 0) targetH = 16;
            int count = BitConverter.ToUInt16(ico, 4);
            int best = -1, bestSize = int.MaxValue;
            for (int i = 0; i < count; i++)
            {
                int off = 6 + i * 16;
                if (off + 16 > ico.Length) break;
                int w = ico[off] == 0 ? 256 : ico[off];
                int h = ico[off + 1] == 0 ? 256 : ico[off + 1];
                int d = Math.Abs(w - targetW) + Math.Abs(h - targetH);
                if (d < bestSize) { bestSize = d; best = i; }
            }
            if (best < 0) return IntPtr.Zero;
            int ent = 6 + best * 16;
            uint bytes = BitConverter.ToUInt32(ico, ent + 8);
            uint dataOff = BitConverter.ToUInt32(ico, ent + 12);
            if (dataOff + bytes > ico.Length) return IntPtr.Zero;
            var img = new byte[bytes];
            Buffer.BlockCopy(ico, (int)dataOff, img, 0, (int)bytes);
            IntPtr hIconFromRes = CreateIconFromResourceEx(img, bytes, true, 0x00030000, targetW, targetH, 0);
            return hIconFromRes;
        }
        private static void WriteStateFile(string state) { }
        private static IntPtr WndProc(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam)
        {
            if (_taskbarCreatedMsg != 0 && msg == _taskbarCreatedMsg)
            {
                _added = false;
                AddIcon();
                return IntPtr.Zero;
            }
            if (msg == WM_TRAY)
            {
                long lp = lParam.ToInt64();
                int lo = (int)(lp & 0xFFFF);
                int hi = (int)((lp >> 16) & 0xFFFF);
                if (lo == WM_CONTEXTMENU || hi == WM_CONTEXTMENU || lo == WM_RBUTTONUP || hi == WM_RBUTTONUP)
                {
                    ShowMenu();
                    return IntPtr.Zero;
                }
                if (lo == WM_LBUTTONDBLCLK || hi == WM_LBUTTONDBLCLK)
                {
                    FireShow();
                    return IntPtr.Zero;
                }
                if (lo == WM_LBUTTONUP || lo == 0x0400 || hi == 0x0400)
                {
                    FireShow();
                    return IntPtr.Zero;
                }
            }
            else if (msg == WM_USER_REFRESH_ICON)
            {
                try
                {
                    lock (_nidLock)
                    {
                        IntPtr hInst = GetModuleHandle(null);
                        IntPtr old = _nid.hIcon;
                        IntPtr neo = LoadAppIcon(hInst);
                        if (neo != IntPtr.Zero) _nid.hIcon = neo;
                        _nid.uFlags = NIF_ICON;
                        if (_added) Shell_NotifyIcon(NIM_MODIFY, ref _nid);
                        if (old != IntPtr.Zero && old != _nid.hIcon) DestroyIcon(old);
                    }
                }
                catch { }
                return IntPtr.Zero;
            }
            else if (msg == WM_COMMAND)
            {
                int id = (int)(wParam.ToInt64() & 0xFFFF);
                if (id == IDM_OPEN) { Fire(ShowWindow); return IntPtr.Zero; }
                if (id == IDM_DYNAMIC_ON) { Fire(delegate { var h = SetAllDynamic; if (h != null) h(true); }); return IntPtr.Zero; }
                if (id == IDM_DYNAMIC_OFF) { Fire(delegate { var h = SetAllDynamic; if (h != null) h(false); }); return IntPtr.Zero; }
                if (id == IDM_EXIT) { Fire(ExitRequested); return IntPtr.Zero; }
            }
            else if (msg == WM_DESTROY)
            {
                PostQuitMessage(0);
                return IntPtr.Zero;
            }
            return DefWindowProc(hWnd, msg, wParam, lParam);
        }
        private static void FireShow()
        {
            int tick = Environment.TickCount;
            if (unchecked(tick - _lastShowTick) < 350) return;
            _lastShowTick = tick;
            Fire(ShowWindow);
        }
        private static void Fire(Action h)
        {
            if (h == null) return;
            var dq = _uiDq;
            if (dq == null)
            {
                try { dq = Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread(); } catch { }
            }
            if (dq != null)
            {
                if (dq.TryEnqueue(() => { try { h(); } catch { } })) return;
            }
            try { h(); } catch { }
        }
        private static void ShowMenu()
        {
            try
            {
                int tick = Environment.TickCount;
                if (unchecked(tick - _lastMenuTick) < 300) return;
                _lastMenuTick = tick;
                var menu = CreatePopupMenu();
                AppendMenuW(menu, MF_STRING, IDM_OPEN, "打开 " + SettingsStore.DisplayAppName());
                AppendMenuW(menu, MF_SEPARATOR, 0, null);
                int on = 0, total = 0;
                try
                {
                    var tiles = StudioStore.Load().Tiles;
                    total = tiles.Count;
                    foreach (var t in tiles) if (SlideEngine.LiveTileOn(t.Id)) on++;
                }
                catch { }
                uint flagOn = on > 0 && on == total ? MF_STRING | MF_CHECKED : MF_STRING;
                uint flagOff = on == 0 && total > 0 ? MF_STRING | MF_CHECKED : MF_STRING;
                AppendMenuW(menu, flagOn, IDM_DYNAMIC_ON, "全部动态");
                AppendMenuW(menu, flagOff, IDM_DYNAMIC_OFF, "全部静态");
                AppendMenuW(menu, MF_SEPARATOR, 0, null);
                AppendMenuW(menu, MF_STRING, IDM_EXIT, "退出程序");
                SetForegroundWindow(_trayWnd);
                POINT pt;
                GetCursorPos(out pt);
                TrackPopupMenu(menu, TPM_RIGHTBUTTON, pt.X, pt.Y, 0, _trayWnd, IntPtr.Zero);
                PostMessage(_trayWnd, 0, IntPtr.Zero, IntPtr.Zero);
                DestroyMenu(menu);
            }
            catch { }
        }
        public static void RefreshIcon()
        {
            if (!_added || _trayWnd == IntPtr.Zero) return;
            try { PostMessage(_trayWnd, WM_USER_REFRESH_ICON, IntPtr.Zero, IntPtr.Zero); }
            catch { }
        }
        public static void UpdateTip(string tip)
        {
            lock (_nidLock) UpdateTipCore(tip);
        }
        private static void UpdateTipCore(string tip)
        {
            _tip = Clamp(tip);
            if (!_added) return;
            try
            {
                _nid.szTip = _tip;
                _nid.uFlags = NIF_TIP;
                Shell_NotifyIcon(NIM_MODIFY, ref _nid);
                WriteStateFile("modified");
            }
            catch { }
        }
        public static void Balloon(string title, string text)
        {
            lock (_nidLock) BalloonCore(title, text);
        }
        private static void BalloonCore(string title, string text)
        {
            if (!_added) return;
            try
            {
                var d = _nid;
                d.uFlags = NIF_INFO;
                d.szInfoTitle = ClampStr(title, 63);
                d.szInfo = ClampStr(text, 255);
                d.dwInfoFlags = NIIF_INFO;
                Shell_NotifyIcon(NIM_MODIFY, ref d);
            }
            catch { }
        }
        private static string ClampStr(string s, int max)
        {
            if (string.IsNullOrEmpty(s)) return "";
            if (s.Length <= max) return s;
            int cut = max;
            if (char.IsHighSurrogate(s[cut - 1])) cut--;
            return s.Substring(0, cut);
        }
        private static string Clamp(string tip)
        {
            if (string.IsNullOrEmpty(tip)) return "TTTTile Studio";
            const int max = 127;
            if (tip.Length <= max) return tip;
            int cut = max;
            if (char.IsHighSurrogate(tip[cut - 1])) cut--;
            return tip.Substring(0, cut);
        }
        public static void Stop()
        {
            try
            {
                lock (_nidLock)
                {
                    try
                    {
                        if (_added) Shell_NotifyIcon(NIM_DELETE, ref _nid);
                        _added = false;
                        if (_nid.hIcon != IntPtr.Zero)
                        {
                            DestroyIcon(_nid.hIcon);
                            _nid.hIcon = IntPtr.Zero;
                        }
                        if (_trayWnd != IntPtr.Zero)
                        {
                            bool _d = DestroyWindow(_trayWnd);
                            if (!_d) PostMessage(_trayWnd, WM_DESTROY, IntPtr.Zero, IntPtr.Zero);
                            try { UnregisterClass("TTTTileStudioTray", GetModuleHandle(null)); } catch { }
                        }
                    }
                    catch { }
                }
            }
            catch { }
            var t = _thread;
            if (t != null && t.IsAlive && !object.ReferenceEquals(t, Thread.CurrentThread))
            {
                try { t.Join(1500); } catch { }
            }
            lock (_nidLock) { _thread = null; _trayWnd = IntPtr.Zero; }
        }
    }
}
