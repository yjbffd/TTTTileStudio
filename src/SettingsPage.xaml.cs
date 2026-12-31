using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
namespace TTTTileStudio
{
    public sealed partial class SettingsPage : Page
    {
        private bool _loading = true;
        public SettingsPage()
        {
            InitializeComponent();
            Loaded += delegate
            {
                _loading = true;
                var cfg = StudioStore.Load();
                var st = SettingsStore.Load();
                ChkKeepAlive.IsChecked = st.KeepRunning;
                TxtAppName.Text = st.AppName;
                TxtAppIcon.Text = string.IsNullOrEmpty(st.AppIconPath) ? "当前：内置图标" : "当前：自定义图片";
                TxtTrayIcon.Text = string.IsNullOrEmpty(st.TrayIconPath) ? "当前：内置图标" : "当前：自定义图片";
                string tileSort = (st.TileSort ?? "time").Trim().ToLowerInvariant();
                if (tileSort != "number") tileSort = "time";
                foreach (object o in CmbTileSort.Items)
                {
                    var it = o as ComboBoxItem;
                    if (it != null && (it.Tag as string) == tileSort) { CmbTileSort.SelectedItem = it; break; }
                }
                string theme = (st.Theme ?? "system").Trim().ToLowerInvariant();
                if (theme != "light" && theme != "light2" && theme != "dark") theme = "system";
                foreach (object o in CmbTheme.Items)
                {
                    var it = o as ComboBoxItem;
                    if (it != null && (it.Tag as string) == theme) { CmbTheme.SelectedItem = it; break; }
                }
                string closeAction = (st.CloseAction ?? "ask").Trim().ToLowerInvariant();
                if (closeAction != "tray" && closeAction != "exit") closeAction = "ask";
                foreach (object o in CmbCloseAction.Items)
                {
                    var it = o as ComboBoxItem;
                    if (it != null && (it.Tag as string) == closeAction) { CmbCloseAction.SelectedItem = it; break; }
                }
                string logLevel = SettingsStore.EffectiveLogLevel(st);
                foreach (object o in CmbLogLevel.Items)
                {
                    var it = o as ComboBoxItem;
                    if (it != null && (it.Tag as string) == logLevel) { CmbLogLevel.SelectedItem = it; break; }
                }
                var ver = typeof(SettingsPage).Assembly.GetName().Version;
                string verText = ver != null ? $"{ver.Major}.{ver.Minor}.{ver.Build}" : "1.1.0";
                TxtAbout.Text = "版本：" + verText;
                RefreshEngineState();
                RefreshCertState();
                _loading = false;
            };
        }
            private void RefreshCertState()
            {
                try
                {
                    try { StudioPack.InvalidateCertCache(); } catch { }
                    var st = StudioPack.GetCertStatus();
                    if (!st.FileExists || string.IsNullOrWhiteSpace(st.Thumbprint))
                    {
                        TxtCertState.Text = "证书文件不存在（还没生成）。点“安装证书”将生成并装入受信任根。";
                        return;
                    }
                    string line = "当前用户库：" + (st.InCurrentUser ? "已装" : "未装")
                        + "　本机库：" + (st.InLocalMachine ? "已装" : "未装");
                    string fp = st.Thumbprint;
                    string fpShort = fp.Length > 16 ? fp.Substring(0, 8) + "…" + fp.Substring(fp.Length - 8) : fp;
                    TxtCertState.Text = line + "\n指纹：" + fpShort + "（" + fp + "）"
                        + "\n有效期：" + st.NotBeforeText + " 至 " + st.NotAfterText;
                }
                catch (Exception ex)
                {
                    try { TxtCertState.Text = "证书状态读取失败：" + ex.Message; } catch { }
                }
            }
            private void OnRefreshCertClick(object sender, RoutedEventArgs e)
            {
                if (_loading) return;
                try { TxtCertStatus.Text = ""; } catch { }
                RefreshCertState();
            }
            private async void OnInstallCertClick(object sender, RoutedEventArgs e)
            {
                if (_loading) return;
                BtnInstallCert.IsEnabled = false;
                try
                {
                    TxtCertStatus.Text = "正在安装证书（本机库可能弹 UAC，请点“是”）…";
                    string reason = null;
                    bool ok = false;
                    await System.Threading.Tasks.Task.Run(() => { ok = StudioPack.InstallCertNow(out reason); });
                    if (ok)
                    {
                        TxtCertStatus.Text = "证书已安装。";
                        RefreshCertState();
                    }
                    else
                    {
                        TxtCertStatus.Text = string.IsNullOrWhiteSpace(reason) ? "安装证书失败，请看日志 app.log。" : reason;
                        try { App.WriteAlways("[cert] 安装证书未完成：" + TxtCertStatus.Text); } catch { }
                    }
                }
                catch (Exception ex)
                {
                    TxtCertStatus.Text = "安装证书失败：" + ex.Message;
                }
                finally { BtnInstallCert.IsEnabled = true; }
            }
            private async void OnResetCertClick(object sender, RoutedEventArgs e)
            {
                if (_loading) return;
                try
                {
                    var dlg = new Microsoft.UI.Xaml.Controls.ContentDialog
                    {
                        Title = "重置证书？",
                        Content = "会先卸载已安装的旧磁贴包，再删除旧证书并换发新证书。换发后所有磁贴都需要重新打包安装；未卸载干净时可能装不上。确定继续吗？",
                        PrimaryButtonText = "确定重置",
                        CloseButtonText = "取消",
                        DefaultButton = Microsoft.UI.Xaml.Controls.ContentDialogButton.Close
                    };
                    dlg.XamlRoot = XamlRoot;
                    var r = await dlg.ShowAsync();
                    if (r != Microsoft.UI.Xaml.Controls.ContentDialogResult.Primary) return;
                    BtnResetCert.IsEnabled = false;
                    try
                    {
                        TxtCertStatus.Text = "正在重置证书（可能弹 UAC，请点“是”）…";
                        string reason = null; bool ok = false;
                        await System.Threading.Tasks.Task.Run(() => { ok = StudioPack.ResetCert(out reason); });
                        TxtCertStatus.Text = ok ? "证书已重置。请重新打包安装所有磁贴。" : (string.IsNullOrWhiteSpace(reason) ? "重置证书失败，请看日志 app.log。" : reason);
                        RefreshCertState();
                    }
                    finally { BtnResetCert.IsEnabled = true; }
                }
                catch (Exception ex) { TxtCertStatus.Text = "重置证书失败：" + ex.Message; }
            }
            private async void OnViewCertClick(object sender, RoutedEventArgs e)
            {
                if (_loading) return;
                try
                {
                    var st = StudioPack.GetCertStatus();
                    if (!st.FileExists) { TxtCertStatus.Text = "证书文件不存在，先点“安装证书”。"; RefreshCertState(); return; }
                    string detail = "证书指纹：" + st.Thumbprint + "\n"
                        + "有效期：" + st.NotBeforeText + " 至 " + st.NotAfterText + "\n"
                        + "当前用户库：" + (st.InCurrentUser ? "已装" : "未装") + "\n"
                        + "本机库：" + (st.InLocalMachine ? "已装" : "未装") + "\n"
                        + "证书文件：" + st.CerPath;
                    var dlg = new Microsoft.UI.Xaml.Controls.ContentDialog
                    {
                        Title = "证书详情",
                        PrimaryButtonText = "打开系统证书查看器",
                        SecondaryButtonText = "打开证书管理器",
                        CloseButtonText = "关闭",
                        DefaultButton = ContentDialogButton.Primary
                    };
                    dlg.Content = new TextBlock { Text = detail, TextWrapping = TextWrapping.Wrap };
                    if (Content != null) dlg.XamlRoot = Content.XamlRoot;
                    var r = await dlg.ShowAsync();
                    try
                    {
                        if (r == ContentDialogResult.Primary)
                        {
                            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(st.CerPath) { UseShellExecute = true });
                        }
                        else if (r == ContentDialogResult.Secondary)
                        {
                            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("certlm.msc") { UseShellExecute = true });
                        }
                    }
                    catch (Exception ex) { TxtCertStatus.Text = "打开证书查看器失败：" + ex.Message; }
                }
                catch (Exception ex)
                {
                    TxtCertStatus.Text = "查看证书失败：" + ex.Message;
                }
            }
        private void OnTileSortChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_loading) return;
            try
            {
                var it = CmbTileSort.SelectedItem as ComboBoxItem;
                if (it == null) return;
                var st = SettingsStore.Load();
                st.TileSort = (it.Tag as string) ?? "time";
                SettingsStore.Save(st);
            }
            catch { }
        }
        private void OnAppNameChanged(object sender, RoutedEventArgs e)
        {
            if (_loading) return;
            try
            {
                var st = SettingsStore.Load();
                st.AppName = (TxtAppName.Text ?? "").Trim();
                SettingsStore.Save(st);
                string name = SettingsStore.DisplayAppName();
                var win = App.MainWindow as MainWindow;
                if (win != null)
                {
                    win.Title = name;
                    win.UpdateTrayTip();
                    win.RefreshHomeTitle();
                }
            }
            catch (Exception ex)
            {
                TxtIdentityStatus.Text = "改名失败：" + ex.Message;
            }
        }
        private async void OnPickAppIcon(object sender, RoutedEventArgs e)
        {
            if (_loading) return;
            string path = await NativePicker.PickImageAsync();
            if (string.IsNullOrEmpty(path)) return;
            try
            {
                string ico = Path.Combine(StudioStore.DataDir, "custom_app_icon.ico");
                await System.Threading.Tasks.Task.Run(() => AppIcon.WriteIcon(path, ico));
                var st = SettingsStore.Load();
                st.AppIconPath = ico;
                SettingsStore.Save(st);
                var win = App.MainWindow as MainWindow;
                if (win != null) win.ApplyWindowIcon();
                TxtAppIcon.Text = "当前：自定义图片";
            }
            catch (Exception ex)
            {
                TxtIdentityStatus.Text = "换图标失败：" + ex.Message;
            }
        }
        private void OnResetAppIcon(object sender, RoutedEventArgs e)
        {
            if (_loading) return;
            try
            {
                var st = SettingsStore.Load();
                st.AppIconPath = "";
                SettingsStore.Save(st);
                var win = App.MainWindow as MainWindow;
                if (win != null) win.ApplyWindowIcon();
                TxtAppIcon.Text = "当前：内置图标";
            }
            catch (Exception ex)
            {
                TxtIdentityStatus.Text = "恢复失败：" + ex.Message;
            }
        }
        private async void OnPickTrayIcon(object sender, RoutedEventArgs e)
        {
            if (_loading) return;
            string path = await NativePicker.PickImageAsync();
            if (string.IsNullOrEmpty(path)) return;
            try
            {
                string ico = Path.Combine(StudioStore.DataDir, "custom_tray_icon.ico");
                await System.Threading.Tasks.Task.Run(() => AppIcon.WriteIcon(path, ico));
                var st = SettingsStore.Load();
                st.TrayIconPath = ico;
                SettingsStore.Save(st);
                TrayIcon.RefreshIcon();
                TxtTrayIcon.Text = "当前：自定义图片";
            }
            catch (Exception ex)
            {
                TxtIdentityStatus.Text = "换托盘图片失败：" + ex.Message;
            }
        }
        private void OnResetTrayIcon(object sender, RoutedEventArgs e)
        {
            if (_loading) return;
            try
            {
                var st = SettingsStore.Load();
                st.TrayIconPath = "";
                SettingsStore.Save(st);
                TrayIcon.RefreshIcon();
                TxtTrayIcon.Text = "当前：内置图标";
            }
            catch (Exception ex)
            {
                TxtIdentityStatus.Text = "恢复失败：" + ex.Message;
            }
        }
        private int _engineRefreshGen;
        private string _engineDetail = "";
        private async void RefreshEngineState()
        {
            int gen = ++_engineRefreshGen;
            bool installed = false, running = false;
            string detail = "";
            try
            {
                await System.Threading.Tasks.Task.Run(() =>
                {
                    installed = BackgroundService.TaskInstalled(out detail);
                    running = installed && BackgroundService.DaemonRunning();
                });
            }
            catch (Exception ex) { detail = ex.Message; }
            if (gen != _engineRefreshGen) return;
            BtnBgToggle.Content = installed ? "卸载保活" : "安装后台";
            string tail = string.IsNullOrWhiteSpace(detail) ? "" : "\n" + detail;
            if (!installed) TxtEngineState.Text = "后台引擎未安装" + tail;
            else TxtEngineState.Text = "";
        }
        private void OnOpenDataDirClick(object sender, RoutedEventArgs e)
        {
            try
            {
                Directory.CreateDirectory(StudioStore.DataDir);
                Process.Start(new ProcessStartInfo("explorer.exe", StudioStore.DataDir)
                {
                    UseShellExecute = true
                });
            }
            catch { }
        }
        private async void OnToggleBackgroundClick(object sender, RoutedEventArgs e)
        {
            if (_loading) return;
            bool installed = false;
            await System.Threading.Tasks.Task.Run(() =>
            {
                string detail;
                installed = BackgroundService.TaskInstalled(out detail);
            });
            await ApplyBackgroundStateAsync(!installed);
        }
        private void OnOpenLogDirClick(object sender, RoutedEventArgs e)
        {
            string dir = App.OpenLogDir();
            if (dir.Length > 0)
                TxtLogDir.Text = "日志文件夹：" + dir;
            else
            {
                string f = App.LogFileFullPath();
                TxtLogDir.Text = string.IsNullOrEmpty(f) ? "打开失败。" : "日志文件：" + f;
            }
        }
        private void OnLogLevelChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_loading) return;
            var it = CmbLogLevel.SelectedItem as ComboBoxItem;
            string tag = it != null ? (it.Tag as string ?? "error") : "error";
            if (tag != "off" && tag != "error" && tag != "basic" && tag != "debug") tag = "error";
            var st = SettingsStore.Load();
            st.LogLevel = tag;
            st.DebugLog = tag == "debug";
            if (!SettingsStore.Save(st))
            {
                TxtLogStatus.Text = "保存失败：settings.json 无法写入";
                return;
            }
            App.ApplyLogLevel(tag);
        }
        private void OnCloseActionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_loading) return;
            var it = CmbCloseAction.SelectedItem as ComboBoxItem;
            string tag = it != null ? (it.Tag as string ?? "ask") : "ask";
            if (tag != "tray" && tag != "exit") tag = "ask";
            var st = SettingsStore.Load();
            st.CloseAction = tag;
            SettingsStore.Save(st);
        }
        private async void OnKeepAliveChanged(object sender, RoutedEventArgs e)
        {
            if (_loading) return;
            bool on = ChkKeepAlive.IsChecked == true;
            var st = SettingsStore.Load();
            st.KeepRunning = on;
            st.AutoStartSlides = on;
            st.EngineKeepAlive = on;
            SettingsStore.Save(st);
            bool installed = false;
            try
            {
                await System.Threading.Tasks.Task.Run(() =>
                {
                    if (on)
                    {
                        BackgroundService.ClearStop();
                        string d;
                        installed = BackgroundService.TaskInstalled(out d);
                        if (installed) BackgroundService.RunTask();
                    }
                    else
                    {
                        BackgroundService.RequestStop();
                        string d;
                        installed = BackgroundService.TaskInstalled(out d);
                    }
                });
            }
            catch { }
            RefreshEngineState();
        }
        private async System.Threading.Tasks.Task ApplyBackgroundStateAsync(bool on)
        {
            BtnBgToggle.IsEnabled = false;
            string d = "";
            bool ok = false;
            try
            {
                if (on)
                {
                    await System.Threading.Tasks.Task.Run(() => { ok = BackgroundService.EnsureAutoStart(out d); });
                }
                else
                {
                    BackgroundService.RequestStop();
                    await System.Threading.Tasks.Task.Run(() => { ok = BackgroundService.RemoveTask(out d); });
                }
            }
            catch (Exception ex) { ok = false; d = ex.Message; }
            finally
            {
                BtnBgToggle.IsEnabled = true;
                RefreshEngineState();
            }
            if (!ok)
            {
                _engineDetail = (on ? "安装后台失败：" : "卸载后台失败：") + (string.IsNullOrWhiteSpace(d) ? "原因未知" : d);
                TxtEngineState.Text = _engineDetail;
            }
            else if (!on)
            {
                var st = SettingsStore.Load();
                st.KeepRunning = false;
                st.EngineKeepAlive = false;
                st.AutoStartSlides = false;
                SettingsStore.Save(st);
                ChkKeepAlive.IsChecked = false;
            }
        }
        private bool _cleaning;
        private async void OnCleanCacheClick(object sender, RoutedEventArgs e)
        {
            if (_cleaning) return;
            _cleaning = true;
            try
            {
                await System.Threading.Tasks.Task.Run(() => CleanCacheCore());
            }
            catch (Exception ex)
            {
                TxtCache.Text = "清理失败：" + ex.Message;
            }
            finally { _cleaning = false; }
        }
        private void CleanCacheCore()
        {
            try
            {
                var cfg = StudioStore.Load();
                if (StudioStore.LoadFailed && !StudioStore.LoadedFromBackup)
                {
                    TxtCache.Text = "磁贴配置读取失败，已停止清理，没有删除任何文件。请先修复 studio.json 或它的 .bak 副本。";
                    return;
                }
                var slideCfg = SlideEngine.Load();
                if (SlideEngine.LoadFailed && !SlideEngine.LoadedFromBackup)
                {
                    TxtCache.Text = "幻灯片配置读取失败，已停止清理，没有删除任何文件。请先修复 slides.json 或它的 .bak 副本。";
                    return;
                }
                var keep = new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var t in cfg.Tiles)
                {
                    foreach (string k in new[] { "large", "wide", "medium", "small" })
                    {
                        string p = t.ImageOf(k);
                        if (!string.IsNullOrEmpty(p)) keep.Add(p);
                        string sp = t.StaticImageOf(k);
                        if (!string.IsNullOrEmpty(sp)) keep.Add(sp);
                    }
                    var content = TileContentStore.Load(t.Id);
                    if (TileContentStore.LastLoadFailed)
                    {
                        TxtCache.Text = "磁贴 T" + t.Id + " 的自定义内容读取失败，已停止清理，没有删除任何文件。";
                        return;
                    }
                    if (!string.IsNullOrEmpty(content.Xml)) ImageGallery.AddXmlReferences(content.Xml, keep);
                }
                foreach (string extra in new[] { "包", "包_stage", "包_old" })
                {
                    string pd = Path.Combine(StudioStore.DataDir, extra);
                    if (Directory.Exists(pd)) { keep.Add(pd); }
                }
                int files = 0;
                long freed = 0;
                string tilesRoot = Path.Combine(StudioStore.DataDir, "tiles");
                if (Directory.Exists(tilesRoot))
                {
                    foreach (string dir in Directory.GetDirectories(tilesRoot))
                    {
                        foreach (string f in Directory.GetFiles(dir))
                        {
                            if (Placeholder.IsFile(f)) continue;
                            if (keep.Contains(f)) continue;
                            try
                            {
                                long sz = new FileInfo(f).Length;
                                File.Delete(f);
                                freed += sz;
                                files++;
                            }
                            catch { }
                        }
                    }
                }
                if (Directory.Exists(tilesRoot))
                {
                    foreach (string f in Directory.GetFiles(tilesRoot, "*.tmp", SearchOption.AllDirectories))
                    {
                        try
                        {
                            long sz = new FileInfo(f).Length;
                            File.Delete(f);
                            freed += sz;
                            files++;
                        }
                        catch { }
                    }
                }
                var referenced = ImageGallery.ReferencedPaths(slideCfg);
                ImageGallery.AddXmlReferences(string.Join("\n", System.Linq.Enumerable.Select(
                    cfg.Tiles, t => { var c = TileContentStore.Load(t.Id); return c != null ? c.Xml : ""; })), referenced);
                foreach (string k in keep)
                {
                    if (!string.IsNullOrEmpty(k)) referenced.Add(k);
                }
                int galleryRemoved = ImageGallery.CleanUnused(referenced);
                files += galleryRemoved;
                string dataDir = StudioStore.DataDir;
                string animDir = Path.Combine(dataDir, "anim");
                if (Directory.Exists(animDir))
                {
                    foreach (string d in Directory.GetDirectories(animDir))
                    {
                        try
                        {
                            foreach (string f in Directory.GetFiles(d, "*", SearchOption.AllDirectories))
                            {
                                try { freed += new FileInfo(f).Length; files++; } catch { }
                            }
                            Directory.Delete(d, true);
                        }
                        catch { }
                    }
                }
                long lsFreed;
                files += TilePusher.PruneLocalStateCache(4000, out lsFreed);
                freed += lsFreed;
                foreach (string f in Directory.GetFiles(dataDir, "playback.jsonl*"))
                {
                    try
                    {
                        long sz = new FileInfo(f).Length;
                        File.Delete(f);
                        freed += sz;
                        files++;
                    }
                    catch { }
                }
            }
            catch (Exception ex)
            {
                TxtCache.Text = "清理失败：" + ex.Message;
            }
        }
        private void OnThemeChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_loading) return;
            var it = CmbTheme.SelectedItem as ComboBoxItem;
            string tag = it != null ? (it.Tag as string) : "default";
            if (tag != "light" && tag != "light2" && tag != "dark") tag = "default";
            ElementTheme t = (tag == "light" || tag == "light2") ? ElementTheme.Light
                           : (tag == "dark" ? ElementTheme.Dark : ElementTheme.Default);
            try
            {
                var win = App.MainWindow as MainWindow;
                if (win != null) win.SetTheme(tag);
                else
                {
                    var root = App.MainWindow.Content as FrameworkElement;
                    if (root != null) root.RequestedTheme = t;
                }
            }
            catch { }
            var cfg = SettingsStore.Load();
            cfg.Theme = tag;
            SettingsStore.Save(cfg);
        }
        private async void OnUninstallClick(object sender, RoutedEventArgs e)
        {
            var fullDelete = new CheckBox { Content = "完整删掉（程序、磁贴配置和图片一起删）", IsChecked = false, Margin = new Thickness(0, 6, 0, 0) };
            var panel = new StackPanel();
            panel.Children.Add(new TextBlock
            {
                Text = "不勾选完整删掉：删程序、开始菜单里的磁贴、后台任务。磁贴配置和图片留在数据目录里，重装以后还能用。证书可能还会留几张（需要管理员权限才能删），留着不影响重装。\n勾选完整删掉：上面这些照删，另外把磁贴配置、图片和数据目录也删掉，不留东西。",
                TextWrapping = TextWrapping.Wrap,
                FontSize = 13
            });
            panel.Children.Add(fullDelete);
            var dlg = new ContentDialog
            {
                XamlRoot = XamlRoot,
                Title = "卸载 TTTile Studio",
                Content = panel,
                PrimaryButtonText = "卸载",
                CloseButtonText = "取消",
                DefaultButton = ContentDialogButton.Close
            };
            var r = await dlg.ShowAsync();
            if (r != ContentDialogResult.Primary) return;
            BtnUninstall.IsEnabled = false;
            try
            {
                bool full = fullDelete.IsChecked == true;
                bool purge = full;
                bool delDir = true;
                bool ok = false;
                await System.Threading.Tasks.Task.Run(() =>
                {
                    ok = Uninstaller.Run(purge, delDir, false, s =>
                    {
                        DispatcherQueue.TryEnqueue(() => { if (!string.IsNullOrEmpty(s) && (s.Contains("失败") || s.Contains("✘") || s.Contains("未完成"))) TxtUninstall.Text = s; });
                    });
                });
                if (!ok)
                {
                    BtnUninstall.IsEnabled = true;
                    TxtUninstall.Text = "卸载未完成，见上方列出的未完成项；修正后可以再次点击“卸载…”重试。";
                    return;
                }
                await System.Threading.Tasks.Task.Delay(1200);
                Application.Current.Exit();
            }
            catch (Exception ex)
            {
                BtnUninstall.IsEnabled = true;
                TxtUninstall.Text = "卸载未完成：" + ex.Message + "。可以再次点击“卸载…”重试。";
            }
        }
    }
}
