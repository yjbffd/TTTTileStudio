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

        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern IntPtr SendMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter,
            int X, int Y, int cx, int cy, uint uFlags);

        private static readonly IntPtr HWND_NOTOPMOST = new IntPtr(-2);
        private const uint SWP_NOSIZE = 0x0001;
        private const uint SWP_NOMOVE = 0x0002;
        private const uint SWP_NOACTIVATE = 0x0010;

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
        private WINDOWPLACEMENT _preFullscreenPlacement;
        private bool _hasPreFullscreenPlacement;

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
            else if (startPage == "xml") { page = typeof(XmlPage); navIndex = 3; }
            else if (startPage == "cutter") { page = typeof(CutterPage); navIndex = 4; }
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
            if (th == "light") SetTheme(ElementTheme.Light);
            else if (th == "dark") SetTheme(ElementTheme.Dark);

            SetupTray();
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
                        SlideEngine.Stop();
                        TrayIcon.Stop();
                        Close();
                        Application.Current.Exit();
                    }
                    catch { }
                };

                TrayIcon.Start();
                UpdateTrayTip();
            }
            catch { }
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

                try
                {
                    var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
                    SetWindowPos(hwnd, HWND_NOTOPMOST, 0, 0, 0, 0,
                        SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
                }
                catch { }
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
                SlideEngine.SetDynamicAll(on);
                UpdateTrayTip();
                TrayIcon.Balloon(on ? "已切到全部动态" : "已切到全部静态",
                    on ? "所有磁贴恢复动态" : "所有磁贴固定静态图");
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
                    AskOnCloseAsync(sender);
                    return;
                }

                if (action == "tray")
                {
                    args.Cancel = true;
                    HideToTray(sender, st);
                    return;
                }

                args.Cancel = false;
                SlideEngine.Stop();
                TrayIcon.Stop();
            }
            catch { }
        }

        private async void AskOnCloseAsync(AppWindow sender)
        {
            if (_askCloseOpen || Content == null) return;
            _askCloseOpen = true;
            try
            {
                var dlg = new Microsoft.UI.Xaml.Controls.ContentDialog
                {
                    Title = "关闭窗口时",
                    PrimaryButtonText = "确定",
                    CloseButtonText = "取消",
                    DefaultButton = ContentDialogButton.Primary
                };
                var panel = new StackPanel { Spacing = 14 };
                var rbExit = new RadioButton { Content = "退出应用", IsChecked = true };
                var rbTray = new RadioButton { Content = "最小化到系统托盘" };
                var chkRemember = new CheckBox { Content = "记住选择，下次不再询问" };
                panel.Children.Add(rbExit);
                panel.Children.Add(rbTray);
                panel.Children.Add(chkRemember);
                dlg.Content = panel;
                dlg.XamlRoot = Content.XamlRoot;

                var r = await dlg.ShowAsync();
                if (r != ContentDialogResult.Primary) return;

                bool toTray = rbTray.IsChecked == true;
                if (chkRemember.IsChecked == true)
                {
                    var st = SettingsStore.Load();
                    st.CloseAction = toTray ? "tray" : "exit";
                    SettingsStore.Save(st);
                }

                if (toTray)
                {
                    HideToTray(sender, SettingsStore.Load());
                }
                else
                {
                    _reallyClose = true;
                    SlideEngine.Stop();
                    TrayIcon.Stop();
                    Close();
                    Application.Current.Exit();
                }
            }
            catch { }
            finally { _askCloseOpen = false; }
        }

        private void HideToTray(AppWindow sender, AppSettings st)
        {
            try
            {
                sender.Hide();

                if (st.KeepRunning)
                {

                    BackgroundService.ClearStop();
                    try
                    {
                        var psi = new System.Diagnostics.ProcessStartInfo
                        {
                            FileName = System.Diagnostics.Process.GetCurrentProcess().MainModule.FileName,
                            Arguments = "/tray",
                            UseShellExecute = false
                        };
                        System.Diagnostics.Process.Start(psi);
                    }
                    catch { }
                }
                else
                {
                    SlideEngine.Stop();
                }
                UpdateTrayTip();
            }
            catch { }
        }

        private void ApplyTitleBarTheme(ElementTheme theme)
        {
            try
            {
                if (_appWindow == null) return;
                bool dark = theme != ElementTheme.Light;
                var bg = dark
                    ? Windows.UI.Color.FromArgb(255, 0x20, 0x20, 0x20)
                    : Windows.UI.Color.FromArgb(255, 0xF3, 0xF3, 0xF3);
                var fg = dark
                    ? Windows.UI.Color.FromArgb(255, 0xFF, 0xFF, 0xFF)
                    : Windows.UI.Color.FromArgb(255, 0x00, 0x00, 0x00);
                var hover = dark
                    ? Windows.UI.Color.FromArgb(255, 0x2D, 0x2D, 0x2D)
                    : Windows.UI.Color.FromArgb(255, 0xE5, 0xE5, 0xE5);
                var dim = dark
                    ? Windows.UI.Color.FromArgb(255, 0x7F, 0x7F, 0x7F)
                    : Windows.UI.Color.FromArgb(255, 0x8A, 0x8A, 0x8A);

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
            }
            catch { }
        }

        public void SetTheme(ElementTheme t)
        {
            Nav.RequestedTheme = t;
            ContentFrame.RequestedTheme = t;
            ApplyTitleBarTheme(t);
        }

        private void Nav_ItemInvoked(NavigationView sender, NavigationViewItemInvokedEventArgs args)
        {            if (!(args.InvokedItemContainer is NavigationViewItem item)) return;
            string tag = item.Tag as string ?? "home";
            Type page = typeof(HomePage);
            if (tag == "tiles") page = typeof(TilesPage);
            else if (tag == "slides") page = typeof(SlidesPage);
            else if (tag == "xml") page = typeof(XmlPage);
            else if (tag == "cutter") page = typeof(CutterPage);
            else if (tag == "settings") page = typeof(SettingsPage);
            Nav.SelectedItem = item;
            ContentFrame.Navigate(page);
        }


    }
}
