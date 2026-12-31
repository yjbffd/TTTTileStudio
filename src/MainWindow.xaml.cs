using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Animation;
using Microsoft.UI.Windowing;
using System;
using System.Runtime.InteropServices;
namespace TTTTileStudio
{
    public sealed partial class MainWindow : Window
    {
        [DllImport("user32.dll")]
        private static extern uint GetDpiForWindow(IntPtr hwnd);
        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int dwAttribute, ref int pvAttribute, int cbAttribute);
        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter,
            int X, int Y, int cx, int cy, uint uFlags);
        private static readonly IntPtr HWND_NOTOPMOST = new IntPtr(-2);
        private static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
        private const uint SWP_NOSIZE = 0x0001;
        private const uint SWP_NOMOVE = 0x0002;
        private const uint SWP_NOACTIVATE = 0x0010;
        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern IntPtr SendMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);
        private const int SW_MAXIMIZE = 3;
        private const uint WM_SETICON = 0x0080;
        [StructLayout(LayoutKind.Sequential)]
        private struct POINT { public int X, Y; }
        [StructLayout(LayoutKind.Sequential)]
        private struct RECT { public int Left, Top, Right, Bottom; }
        [StructLayout(LayoutKind.Sequential)]
        private struct WINDOWPLACEMENT
        {
            public int length;
            public int flags;
            public int showCmd;
            public POINT ptMinPosition;
            public POINT ptMaxPosition;
            public RECT rcNormalPosition;
        }
        [DllImport("user32.dll")]
        private static extern bool GetWindowPlacement(IntPtr hWnd, ref WINDOWPLACEMENT lpwndpl);
        [DllImport("user32.dll")]
        private static extern bool SetWindowPlacement(IntPtr hWnd, ref WINDOWPLACEMENT lpwndpl);
        private string _startPage = "";
        private AppWindow _appWindow;
        private bool _reallyClose;
        private bool _askCloseOpen;
        private bool _bgAskDone;
        private bool _certPromptRunning;
        private bool _certPromptShown;
        private bool _trayOk;
        private WINDOWPLACEMENT _preFullscreenPlacement;
        private bool _hasPreFullscreenPlacement;
        private bool _softLight;
        private bool _pinned;
        private Microsoft.UI.Xaml.Controls.Button _pinBtn;
        public MainWindow()
        {
            InitializeComponent();
            Title = SettingsStore.DisplayAppName();
            try
            {
                var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
                var id = Microsoft.UI.Win32Interop.GetWindowIdFromWindow(hwnd);
                var aw = AppWindow.GetFromWindowId(id);
                double scale = 1.0;
                try { scale = GetDpiForWindow(hwnd) / 96.0; } catch { }
                if (scale < 0.5) scale = 1.0;
                int w = (int)(1220 * scale), h = (int)(940 * scale);
                try
                {
                    var da = Microsoft.UI.Windowing.DisplayArea.GetFromWindowId(id, Microsoft.UI.Windowing.DisplayAreaFallback.Primary);
                    if (w > da.WorkArea.Width) w = da.WorkArea.Width;
                    if (h > da.WorkArea.Height) h = da.WorkArea.Height;
                }
                catch { }
                aw.Resize(new Windows.Graphics.SizeInt32(w, h));
                _appWindow = aw;
                ApplyWindowIcon();
                try
                {
                    aw.TitleBar.IconShowOptions = IconShowOptions.HideIconAndSystemMenu;
                }
                catch { }
                try
                {
                    aw.SetPresenter(AppWindowPresenterKind.Overlapped);
                    ShowWindow(hwnd, SW_MAXIMIZE);
                    SetWindowPos(hwnd, HWND_NOTOPMOST, 0, 0, 0, 0,
                        SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
                }
                catch { }
                aw.Closing += OnClosing;
            }
            catch { }
            try
            {
                var root = Content as Microsoft.UI.Xaml.FrameworkElement;
                if (root != null)
                {
                    ApplyTitleBarTheme(root.ActualTheme);
                    root.ActualThemeChanged += delegate
                    {
                        ApplyTitleBarTheme(root.ActualTheme);
                    };
                }
            }
            catch { }
            string startPage = Environment.GetEnvironmentVariable("TTT_START_PAGE") ?? "";
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "/tiles") >= 0) startPage = "tiles";
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "/slides") >= 0) startPage = "slides";
            _startPage = startPage;
            Type page = typeof(HomePage);
            int navIndex = 0;
            if (startPage == "tiles") { page = typeof(TilesPage); navIndex = 1; }
            else if (startPage == "slides") { page = typeof(SlidesPage); navIndex = 2; }
            else if (startPage == "cutter") { page = typeof(CutterPage); navIndex = 3; }
            else if (startPage == "settings") page = typeof(SettingsPage);
            if (ContentFrame.CurrentSourcePageType != page)
                ContentFrame.Navigate(page, null, new EntranceNavigationTransitionInfo());
            try
            {
                Nav.SelectedItem = startPage == "settings"
                    ? Nav.FooterMenuItems[0]
                    : Nav.MenuItems[navIndex];
            }
            catch { }
            string th = Environment.GetEnvironmentVariable("TTT_THEME");
            if (string.IsNullOrEmpty(th)) th = SettingsStore.Load().Theme;
            if (th == "light" || th == "light2") SetTheme(th);
            else if (th == "dark") SetTheme("dark");
            SetupTray();
            SetupPinButton();
            try { ContentFrame.Loaded += delegate { _ = CheckCertPromptAsync(); }; } catch { }
        }
        private void SetupTray()
        {
            try
            {
                TrayIcon.ShowWindow += delegate
                {
                    try
                    {
                        ShowFromWake();
                    }
                    catch { }
                };
                TrayIcon.SetAllDynamic += delegate (bool on)
                {
                    try { SetAllDynamicFromTray(on); }
                    catch { }
                };
                TrayIcon.ExitRequested += delegate
                {
                    try
                    {
                        _reallyClose = true;
                        try { BackgroundService.RequestStop(); } catch { }
                        SlideEngine.Stop();
                        TrayIcon.Stop();
                        Close();
                        try { App.FlushLogs(); } catch { }
                        Application.Current.Exit();
                    }
                    catch { }
                };
                _trayOk = TrayIcon.Start();
                if (!_trayOk) App.WriteLog("托盘图标创建失败，窗口保持可见");
                UpdateTrayTip();
            }
            catch { }
        }
        private static bool TrayAvailable()
        {
            if (TrayIcon.Added) return true;
            try { return TrayIcon.Start(); } catch { return false; }
        }
        private static bool StartBackgroundDaemon()
        {
            try
            {
                var psi = new System.Diagnostics.ProcessStartInfo
                {
                    FileName = System.Diagnostics.Process.GetCurrentProcess().MainModule.FileName,
                    Arguments = "/tray",
                    UseShellExecute = false
                };
                return System.Diagnostics.Process.Start(psi) != null;
            }
            catch (Exception ex)
            {
                App.WriteLog("启动后台进程失败：" + ex.Message);
                return false;
            }
        }
        private async System.Threading.Tasks.Task CheckCertPromptAsync()
        {
            if (_certPromptRunning || _certPromptShown) return;
            _certPromptRunning = true;
            try
            {
                var st0 = SettingsStore.Load();
                if (st0.CertPromptDismissed) return;
                bool ready;
                StudioPack.CertStatusInfo cst = null;
                try
                {
                    await System.Threading.Tasks.Task.Run(() =>
                    {
                        try { StudioPack.EnsureCertFilesExist(); } catch (Exception ex) { try { App.WriteAlways("[cert] 首次引导确保证书文件失败：" + ex.Message); } catch { } }
                        cst = StudioPack.GetCertStatus();
                    });
                }
                catch { }
                if (cst == null || !cst.FileExists || string.IsNullOrWhiteSpace(cst.Thumbprint)) return;
                ready = cst.InCurrentUser && cst.InLocalMachine;
                if (ready) return;
                _certPromptShown = true;
                if (Content == null) return;
                string miss = (!cst.InCurrentUser ? "当前用户受信任根、" : "") + (!cst.InLocalMachine ? "本机受信任根" : "");
                var dlg = new Microsoft.UI.Xaml.Controls.ContentDialog
                {
                    Title = "安装证书",
                    PrimaryButtonText = "安装证书",
                    CloseButtonText = "稍后",
                    DefaultButton = ContentDialogButton.Primary
                };
                dlg.Content = new TextBlock
                {
                    Text = "磁贴包需要把自签名证书装进受信任根才能安装。现在还没装齐（缺：" + miss.Trim('、') + "）。\n\n点“安装证书”立即安装：当前用户库直接装，本机库会弹一次管理员授权（UAC），请点“是”。这步只做一次，以后打包不用再逐块等授权。\n\n点“稍后”这次不安装，以后不再自动提示；随时可在 设置 → 证书 里补装。",
                    TextWrapping = Microsoft.UI.Xaml.TextWrapping.Wrap
                };
                if (Content != null) dlg.XamlRoot = Content.XamlRoot;
                var r = await dlg.ShowAsync();
                if (r == ContentDialogResult.Primary)
                {
                    string reason = null;
                    bool ok = false;
                    await System.Threading.Tasks.Task.Run(() => { ok = StudioPack.InstallCertNow(out reason); });
                    if (!ok)
                    {
                        try { App.WriteAlways("[cert] 首次引导安装证书未完成：" + (reason ?? "")); } catch { }
                        var dlg2 = new Microsoft.UI.Xaml.Controls.ContentDialog
                        {
                            Title = "安装证书",
                            CloseButtonText = "知道",
                            DefaultButton = ContentDialogButton.Close
                        };
                        dlg2.Content = new TextBlock { Text = string.IsNullOrWhiteSpace(reason) ? "安装证书失败，请看日志 app.log，或去设置-证书重试。" : reason, TextWrapping = Microsoft.UI.Xaml.TextWrapping.Wrap };
                        if (Content != null) dlg2.XamlRoot = Content.XamlRoot;
                        try { await dlg2.ShowAsync(); } catch { }
                    }
                    if (ok) { try { var cur = SettingsStore.Load(); cur.CertPromptDismissed = true; if (!SettingsStore.Save(cur)) { try { App.WriteAlways("[cert] 证书提示标记保存失败，下次仍会提示"); } catch { } } } catch (Exception sex) { try { App.WriteAlways("[cert] 证书提示标记保存异常：" + sex.Message); } catch { } } }
                }
                else
                {
                    try { var cur = SettingsStore.Load(); cur.CertPromptDismissed = true; SettingsStore.Save(cur); } catch (Exception sex) { try { App.WriteAlways("[cert] 证书提示标记保存异常：" + sex.Message); } catch { } }
                }
            }
            catch { }
            finally { _certPromptRunning = false; }
        }
        private bool TryAskInstallBackgroundBeforeExit()
        {
            try
            {
                if (_bgAskDone) return true;
                if (!SlideEngine.Load().Enabled) return true;
                string d;
                if (BackgroundService.TaskInstalled(out d)) return true;
                _bgAskDone = true;
                AskInstallBackgroundAsync();
                return false;
            }
            catch { return true; }
        }
        private async void AskInstallBackgroundAsync()
        {
            if (Content == null) return;
            try
            {
                var dlg = new Microsoft.UI.Xaml.Controls.ContentDialog
                {
                    Title = "是否安装后台保活推图",
                    PrimaryButtonText = "安装",
                    CloseButtonText = "不需要",
                    DefaultButton = ContentDialogButton.Primary
                };
                dlg.XamlRoot = Content.XamlRoot;
                var r = await dlg.ShowAsync();
                if (r == ContentDialogResult.Primary)
                {
                    try
                    {
                        string detail;
                        if (!BackgroundService.EnsureAutoStart(out detail))
                        {
                            BackgroundService.ClearStop();
                            StartBackgroundDaemon();
                        }
                    }
                    catch { }
                }
                _reallyClose = true;
                TrayIcon.Stop();
                Close();
                Application.Current.Exit();
            }
            catch
            {
                try { _reallyClose = true; Close(); Application.Current.Exit(); } catch { }
            }
        }
        private void ExitApplication(bool stopSlides)
        {
            _reallyClose = true;
            try { BackgroundService.RequestStop(); } catch { }
            try { SlideEngine.Stop(); } catch { }
            try { App.WriteAlways("[exit] 用户选择退出程序：停轮播并停后台，不再接管"); } catch { }
            TrayIcon.Stop();
            Close();
            try { App.FlushLogs(); } catch { }
            Application.Current.Exit();
        }
        private static void EnsureBackgroundForExit()
        {
            try
            {
                var st = SettingsStore.Load();
                if (!SlideEngine.Load().Enabled)
                {
                    string d;
                    if (!BackgroundService.TaskInstalled(out d))
                        BackgroundService.EnsureAutoStart(out d);
                    return;
                }
                string detail;
                if (!BackgroundService.TaskInstalled(out detail))
                {
                    if (!BackgroundService.EnsureAutoStart(out detail))
                    {
                        BackgroundService.ClearStop();
                        if (!StartBackgroundDaemon()) SlideEngine.Stop();
                    }
                }
                else if (!BackgroundService.DaemonRunningLight())
                {
                    BackgroundService.ClearStop();
                    BackgroundService.RunTask();
                    if (!StartBackgroundDaemon()) SlideEngine.Stop();
                }
            }
            catch
            {
                try { if (!StartBackgroundDaemon()) SlideEngine.Stop(); } catch { }
            }
        }
        public void ShowFromWake()
        {
            try
            {
                this.Activate();
                if (_appWindow != null)
                {
                    _appWindow.Show();
                    _appWindow.SetPresenter(AppWindowPresenterKind.Overlapped);
                }
                if (!_pinned)
                {
                    try
                    {
                        var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
                        SetWindowPos(hwnd, HWND_NOTOPMOST, 0, 0, 0, 0,
                            SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
                    }
                    catch { }
                }
            }
            catch { }
        }
        private void SetupPinButton()
        {
            try
            {
                var root = Content as Microsoft.UI.Xaml.FrameworkElement;
                if (root == null) return;
                var btn = new Microsoft.UI.Xaml.Controls.Button
                {
                    Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(Windows.UI.Color.FromArgb(0, 0, 0, 0)),
                    BorderThickness = new Microsoft.UI.Xaml.Thickness(0),
                    Content = new Microsoft.UI.Xaml.Controls.TextBlock { Text = "\uE840", FontFamily = new Microsoft.UI.Xaml.Media.FontFamily("Segoe MDL2 Assets"), FontSize = 14, HorizontalAlignment = Microsoft.UI.Xaml.HorizontalAlignment.Center, VerticalAlignment = Microsoft.UI.Xaml.VerticalAlignment.Center },
                    Padding = new Microsoft.UI.Xaml.Thickness(7, 4, 7, 4),
                    MinWidth = 45,
                    Width = 45,
                    Height = 29,
                    HorizontalAlignment = Microsoft.UI.Xaml.HorizontalAlignment.Right,
                    VerticalAlignment = Microsoft.UI.Xaml.VerticalAlignment.Top,
                };
                btn.Click += delegate
                {
                    try
                    {
                        _pinned = !_pinned;
                        var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
                        SetWindowPos(hwnd, _pinned ? HWND_TOPMOST : HWND_NOTOPMOST, 0, 0, 0, 0,
                            SWP_NOMOVE | SWP_NOSIZE);
                        RefreshPinButton();
                    }
                    catch { }
                };
                try { Microsoft.UI.Xaml.Controls.ToolTipService.SetToolTip(btn, "点击置顶窗口，再点取消置顶"); } catch { }
                _pinBtn = btn;
                btn.Margin = new Microsoft.UI.Xaml.Thickness(0, 0, 137, 0);
                try { if (_appWindow != null) _appWindow.TitleBar.ExtendsContentIntoTitleBar = true; } catch { }
                var grid = root as Microsoft.UI.Xaml.Controls.Grid;
                if (grid != null) grid.Children.Add(btn);
                try { SetTitleBar(btn); } catch { }
                RefreshPinButton();
            }
            catch { }
        }
        private void RefreshPinButton()
        {
            try
            {
                if (_pinBtn == null) return;
                _pinBtn.Opacity = _pinned ? 1.0 : 0.55;
                _pinBtn.Foreground = _pinned
                    ? new Microsoft.UI.Xaml.Media.SolidColorBrush(Windows.UI.Color.FromArgb(255, 0xFF, 0x6B, 0x9D))
                    : new Microsoft.UI.Xaml.Media.SolidColorBrush(Windows.UI.Color.FromArgb(255, 0xE6, 0xE6, 0xE6));
            }
            catch { }
        }
        private static void ApplyPlacement(IntPtr hwnd, WINDOWPLACEMENT pl)
        {
            try
            {
                pl.length = Marshal.SizeOf<WINDOWPLACEMENT>();
                SetWindowPlacement(hwnd, ref pl);
            }
            catch { }
        }
        public void SetCutterFullscreen(bool on)
        {
            try { Nav.IsPaneVisible = !on; } catch { }
            try
            {
                var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
                var aw = _appWindow;
                if (aw == null)
                {
                    var id = Microsoft.UI.Win32Interop.GetWindowIdFromWindow(hwnd);
                    aw = AppWindow.GetFromWindowId(id);
                    _appWindow = aw;
                }
                if (aw == null) return;
                if (on)
                {
                    if (!_hasPreFullscreenPlacement)
                    {
                        var pl = new WINDOWPLACEMENT { length = Marshal.SizeOf<WINDOWPLACEMENT>() };
                        if (GetWindowPlacement(hwnd, ref pl))
                        {
                            _preFullscreenPlacement = pl;
                            _hasPreFullscreenPlacement = true;
                        }
                    }
                    aw.SetPresenter(AppWindowPresenterKind.FullScreen);
                }
                else
                {
                    aw.SetPresenter(AppWindowPresenterKind.Overlapped);
                    if (_hasPreFullscreenPlacement)
                    {
                        var pl = _preFullscreenPlacement;
                        _hasPreFullscreenPlacement = false;
                        ApplyPlacement(hwnd, pl);
                        DispatcherQueue.TryEnqueue(delegate { ApplyPlacement(hwnd, pl); });
                    }
                }
            }
            catch { }
        }
        private void SetAllDynamicFromTray(bool on)
        {
            try
            {
                System.Threading.Tasks.Task.Run(() =>
                {
                    try { SlideEngine.SetAllDynamicFromSystem(on); } catch { }
                    try { DispatcherQueue.TryEnqueue(UpdateTrayTip); } catch { }
                });
            }
            catch { }
        }
        internal void ApplyWindowIcon()
        {
            if (_appWindow == null) return;
            try
            {
                string custom = SettingsStore.Load().AppIconPath;
                string icoPath;
                if (!string.IsNullOrEmpty(custom) && System.IO.File.Exists(custom))
                {
                    icoPath = custom;
                }
                else
                {
                    icoPath = System.IO.Path.Combine(StudioStore.DataDir, "app_window.ico");
                    using (var rs = typeof(MainWindow).Assembly.GetManifestResourceStream("Studio.Res.app.ico"))
                    {
                        if (rs != null)
                        {
                            byte[] ico = new byte[rs.Length];
                            rs.Read(ico, 0, ico.Length);
                            bool needWrite = true;
                            try
                            {
                                var old = System.IO.File.ReadAllBytes(icoPath);
                                if (old.Length == ico.Length) needWrite = false;
                            }
                            catch { }
                            if (needWrite) System.IO.File.WriteAllBytes(icoPath, ico);
                        }
                    }
                }
                if (System.IO.File.Exists(icoPath)) _appWindow.SetIcon(icoPath);
            }
            catch { }
        }
        public void RefreshHomeTitle()
        {
            var home = ContentFrame.Content as HomePage;
            if (home != null) home.RefreshTitle();
        }
        public void UpdateTrayTip()
        {
            try
            {
                var c = SlideEngine.Load();
                string name = SettingsStore.DisplayAppName();
                string s = c.Enabled ? name + " · 幻灯片运行中" : name;
                TrayIcon.UpdateTip(s);
            }
            catch { }
        }
        private void OnClosing(AppWindow sender, AppWindowClosingEventArgs args)
        {
            try
            {
                if (_reallyClose) return;
                var st = SettingsStore.Load();
                string action = st.CloseAction;
                if (action != "exit" && action != "tray")
                {
                    args.Cancel = true;
                    AskOnCloseAsync(sender, st);
                    return;
                }
                if (action == "tray")
                {
                    args.Cancel = true;
                    if (!TrayAvailable())
                    {
                        App.WriteLog("托盘图标不可用，关闭改为询问");
                        AskOnCloseAsync(sender, st);
                        return;
                    }
                    HideToTray(sender, st);
                    return;
                }
                args.Cancel = false;
                try { BackgroundService.RequestStop(); } catch { }
                try { SlideEngine.Stop(); } catch { }
                try { App.WriteAlways("[exit] 关闭方式=退出程序：停轮播并停后台"); } catch { }
                TrayIcon.Stop();
            }
            catch { }
        }
        private async void AskOnCloseAsync(AppWindow sender, AppSettings st)
        {
            if (_askCloseOpen || Content == null) return;
            _askCloseOpen = true;
            try
            {
                bool canTray = TrayAvailable();
                var dlg = new Microsoft.UI.Xaml.Controls.ContentDialog
                {
                    Title = "关闭窗口时",
                    PrimaryButtonText = "确定",
                    CloseButtonText = "取消",
                    DefaultButton = ContentDialogButton.Primary
                };
                var panel = new StackPanel { Spacing = 14 };
                var rbTray = new RadioButton { Content = "最小化到系统托盘并继续播放" };
                var rbExit = new RadioButton
                {
                    Content = "退出程序",
                    IsChecked = true
                };
                var chkRemember = new CheckBox { Content = "记住选择，下次不再询问" };
                if (canTray) panel.Children.Add(rbTray);
                panel.Children.Add(rbExit);
                panel.Children.Add(chkRemember);
                dlg.Content = panel;
                dlg.XamlRoot = Content.XamlRoot;
                var r = await dlg.ShowAsync();
                if (r != ContentDialogResult.Primary) return;
                string pick = rbTray.IsChecked == true ? "tray" : "exit";
                if (chkRemember.IsChecked == true)
                {
                    var cur = SettingsStore.Load();
                    cur.CloseAction = pick;
                    SettingsStore.Save(cur);
                }
                if (pick == "tray")
                {
                    if (!TrayAvailable())
                    {
                        App.WriteLog("托盘图标不可用，窗口保持显示");
                        return;
                    }
                    HideToTray(sender, SettingsStore.Load());
                }
                else
                {
                    ExitApplication(false);
                }
            }
            catch { }
            finally { _askCloseOpen = false; }
        }
        private void HideToTray(AppWindow sender, AppSettings st)
        {
            try
            {
                if (!TrayAvailable())
                {
                    App.WriteLog("托盘图标不可用，窗口保持显示");
                    return;
                }
                sender.Hide();
                UpdateTrayTip();
            }
            catch { }
        }
        private void ApplyTitleBarTheme(ElementTheme theme)
        {
            try
            {
                if (_appWindow == null) return;
                ElementTheme resolved = theme;
                if (resolved == ElementTheme.Default && Content is FrameworkElement fe)
                    resolved = fe.ActualTheme;
                bool dark = resolved != ElementTheme.Light;
                bool soft = _softLight && !dark;
                var bg = dark
                    ? Windows.UI.Color.FromArgb(255, 0x20, 0x20, 0x20)
                    : (soft ? Windows.UI.Color.FromArgb(255, 0xF3, 0xEB, 0xDD)
                            : Windows.UI.Color.FromArgb(255, 0xF3, 0xF3, 0xF3));
                var fg = dark
                    ? Windows.UI.Color.FromArgb(255, 0xFF, 0xFF, 0xFF)
                    : (soft ? Windows.UI.Color.FromArgb(255, 0x24, 0x21, 0x1C)
                            : Windows.UI.Color.FromArgb(255, 0x00, 0x00, 0x00));
                var hover = dark
                    ? Windows.UI.Color.FromArgb(255, 0x2D, 0x2D, 0x2D)
                    : (soft ? Windows.UI.Color.FromArgb(255, 0xE7, 0xDC, 0xC8)
                            : Windows.UI.Color.FromArgb(255, 0xE5, 0xE5, 0xE5));
                var dim = dark
                    ? Windows.UI.Color.FromArgb(255, 0x7F, 0x7F, 0x7F)
                    : (soft ? Windows.UI.Color.FromArgb(255, 0x78, 0x73, 0x6A)
                            : Windows.UI.Color.FromArgb(255, 0x8A, 0x8A, 0x8A));
                var tb = _appWindow.TitleBar;
                tb.BackgroundColor = bg;
                tb.InactiveBackgroundColor = bg;
                tb.ForegroundColor = fg;
                tb.InactiveForegroundColor = dim;
                tb.ButtonBackgroundColor = bg;
                tb.ButtonInactiveBackgroundColor = bg;
                tb.ButtonForegroundColor = fg;
                tb.ButtonInactiveForegroundColor = dim;
                tb.ButtonHoverBackgroundColor = hover;
                tb.ButtonPressedBackgroundColor = hover;
                var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
                int useDark = dark ? 1 : 0;
                int hr = DwmSetWindowAttribute(hwnd, 20 , ref useDark, sizeof(int));
                if (hr != 0) DwmSetWindowAttribute(hwnd, 19, ref useDark, sizeof(int));
                int colorRef = bg.R | (bg.G << 8) | (bg.B << 16);
                DwmSetWindowAttribute(hwnd, 35 , ref colorRef, sizeof(int));
                DwmSetWindowAttribute(hwnd, 34 , ref colorRef, sizeof(int));
            }
            catch { }
        }
        public void SetTheme(ElementTheme t)
        {
            _softLight = false;
            ApplySoftLightPalette(false);
            ApplyThemeCore(t);
        }
        public void SetTheme(string tag)
        {
            string t = (tag ?? "").Trim().ToLowerInvariant();
            _softLight = t == "light2";
            ApplySoftLightPalette(_softLight);
            ElementTheme et = (t == "light" || t == "light2") ? ElementTheme.Light
                : (t == "dark" ? ElementTheme.Dark : ElementTheme.Default);
            ApplyThemeCore(et);
        }
        private void ApplyThemeCore(ElementTheme t)
        {
            Nav.RequestedTheme = t;
            ContentFrame.RequestedTheme = t;
            ApplyTitleBarTheme(t);
        }
        private void ApplySoftLightPalette(bool enabled)
        {
            try
            {
                var root = Content as FrameworkElement;
                if (root == null) return;
                string[] keys =
                {
                    "ApplicationPageBackgroundThemeBrush",
                    "CardBackgroundFillColorDefaultBrush",
                    "CardStrokeColorDefaultBrush",
                    "ComboBoxDropDownBackground",
                    "ComboBoxDropDownBorderBrush",
                    "ComboBoxDropDownForeground",
                    "NavigationViewExpandedPaneBackground",
                    "NavigationViewDefaultPaneBackground"
                };
                if (!enabled)
                {
                    foreach (string key in keys) root.Resources.Remove(key);
                    return;
                }
                root.Resources["ApplicationPageBackgroundThemeBrush"] =
                    new Microsoft.UI.Xaml.Media.SolidColorBrush(Windows.UI.Color.FromArgb(255, 0xF3, 0xEB, 0xDD));
                root.Resources["CardBackgroundFillColorDefaultBrush"] =
                    new Microsoft.UI.Xaml.Media.SolidColorBrush(Windows.UI.Color.FromArgb(255, 0xFB, 0xF6, 0xEC));
                root.Resources["CardStrokeColorDefaultBrush"] =
                    new Microsoft.UI.Xaml.Media.SolidColorBrush(Windows.UI.Color.FromArgb(255, 0xDC, 0xD0, 0xBB));
                root.Resources["ComboBoxDropDownBackground"] =
                    new Microsoft.UI.Xaml.Media.SolidColorBrush(Windows.UI.Color.FromArgb(255, 0xFB, 0xF6, 0xEC));
                root.Resources["ComboBoxDropDownBorderBrush"] =
                    new Microsoft.UI.Xaml.Media.SolidColorBrush(Windows.UI.Color.FromArgb(255, 0xDC, 0xD0, 0xBB));
                root.Resources["ComboBoxDropDownForeground"] =
                    new Microsoft.UI.Xaml.Media.SolidColorBrush(Windows.UI.Color.FromArgb(255, 0x24, 0x21, 0x1C));
                root.Resources["NavigationViewExpandedPaneBackground"] =
                    new Microsoft.UI.Xaml.Media.SolidColorBrush(Windows.UI.Color.FromArgb(255, 0xED, 0xE2, 0xCF));
                root.Resources["NavigationViewDefaultPaneBackground"] =
                    new Microsoft.UI.Xaml.Media.SolidColorBrush(Windows.UI.Color.FromArgb(255, 0xED, 0xE2, 0xCF));
            }
            catch { }
        }
        private void Nav_ItemInvoked(NavigationView sender, NavigationViewItemInvokedEventArgs args)
        {            if (!(args.InvokedItemContainer is NavigationViewItem item)) return;
            string tag = item.Tag as string ?? "home";
            Type page = typeof(HomePage);
            if (tag == "tiles") page = typeof(TilesPage);
            else if (tag == "slides") page = typeof(SlidesPage);
            else if (tag == "cutter") page = typeof(CutterPage);
            else if (tag == "settings") page = typeof(SettingsPage);
            Nav.SelectedItem = item;
            ContentFrame.Navigate(page);
        }
    }
}
