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
                var cfg = StudioStore.Load();
                var st = SettingsStore.Load();

                ChkKeepAlive.IsChecked = st.KeepRunning;

                TxtAppName.Text = st.AppName;
                TxtAppIcon.Text = string.IsNullOrEmpty(st.AppIconPath) ? "当前：内置图标" : "当前：自定义图片";
                TxtTrayIcon.Text = string.IsNullOrEmpty(st.TrayIconPath) ? "当前：内置图标" : "当前：自定义图片";

                TxtAbout.Text =
                    "TTTTile Studio 1.0\r\n" +
                    "容器包：" + StudioPack.PackageName + "\r\n" +
                    "磁贴数：" + cfg.Tiles.Count + " 块\r\n" +
                    "数据目录：" + StudioStore.DataDir + "\r\n" +
                    "WinUI 3 / .NET 8 · 推送换图，不重装包";

                RefreshEngineState();
                _loading = false;
            };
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
                TxtIdentityStatus.Text = "已改名为" + name + "；窗口、主页和托盘都显示这个名字。";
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
                TxtIdentityStatus.Text = "程序/任务栏图片已换；托盘图片不受影响。";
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
                TxtIdentityStatus.Text = "程序/任务栏图片已恢复默认。";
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
                TxtIdentityStatus.Text = "托盘图片已换，立即生效。";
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
                TxtIdentityStatus.Text = "托盘图片已恢复默认。";
            }
            catch (Exception ex)
            {
                TxtIdentityStatus.Text = "恢复失败：" + ex.Message;
            }
        }

        private void RefreshEngineState()
        {
            string detail;
            bool installed = BackgroundService.TaskInstalled(out detail);
            TxtEngineState.Text = installed ? "后台引擎已安装" : "后台引擎未安装";
        }

        private async void OnKeepAliveChanged(object sender, RoutedEventArgs e)
        {
            if (_loading) return;
            var st = SettingsStore.Load();
            bool on = ChkKeepAlive.IsChecked == true;
            st.KeepRunning = on;
            st.AutoStartSlides = on;
            st.EngineKeepAlive = on;
            SettingsStore.Save(st);
            if (on)
            {
                string d = "";
                await System.Threading.Tasks.Task.Run(() => BackgroundService.EnsureAutoStart(out d));
            }
            else
            {
                BackgroundService.RequestStop();
                string d = "";
                await System.Threading.Tasks.Task.Run(() => BackgroundService.RemoveTask(out d));
            }
            RefreshEngineState();
        }

        private void OnCleanCacheClick(object sender, RoutedEventArgs e)
        {
            try
            {
                var keep = new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var t in StudioStore.Load().Tiles)
                {
                    foreach (string k in new[] { "large", "wide", "medium", "small" })
                    {
                        string p = t.ImageOf(k);
                        if (!string.IsNullOrEmpty(p)) keep.Add(p);
                        string sp = t.StaticImageOf(k);
                        if (!string.IsNullOrEmpty(sp)) keep.Add(sp);
                    }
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

                string pack = Path.Combine(StudioPack.PackageDir, "pack");
                if (Directory.Exists(pack))
                {
                    foreach (string f in Directory.GetFiles(pack, "*", SearchOption.AllDirectories))
                    {
                        try { freed += new FileInfo(f).Length; } catch { }
                    }
                    try { Directory.Delete(pack, true); } catch { }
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

                var referenced = ImageGallery.ReferencedPaths(SlideEngine.Load());
                int galleryRemoved = ImageGallery.CleanUnused(referenced);
                files += galleryRemoved;

                string dataDir = StudioStore.DataDir;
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

                TxtCache.Text = files == 0 && freed == 0
                    ? "没有需要清理的缓存。"
                    : "清掉 " + files + " 个文件，释放 " + (freed / 1048576.0).ToString("0.0") + " MB。";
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
            ElementTheme t = tag == "light" ? ElementTheme.Light
                           : (tag == "dark" ? ElementTheme.Dark : ElementTheme.Default);
            try
            {
                var win = App.MainWindow as MainWindow;
                if (win != null) win.SetTheme(t);
                else
                {
                    var root = App.MainWindow.Content as FrameworkElement;
                    if (root != null) root.RequestedTheme = t;
                }
            }
            catch { }
            var cfg = SettingsStore.Load();
            cfg.Theme = tag == "light" ? "light" : tag == "dark" ? "dark" : "system";
            SettingsStore.Save(cfg);
            TxtStatus.Text = "样式已切换重启后仍保留。";
        }

        private async void OnUninstallClick(object sender, RoutedEventArgs e)
        {
            var keepData = new CheckBox { Content = "保留磁贴配置和图片data 目录", IsChecked = true, Margin = new Thickness(0, 6, 0, 0) };
            var removeDir = new CheckBox { Content = "连程序目录一起删掉便携版整个删干净", IsChecked = true, Margin = new Thickness(0, 6, 0, 0) };
            var panel = new StackPanel();
            panel.Children.Add(new TextBlock
            {
                Text = "会清掉：容器包、开始菜单里本程序生成的磁贴、后台轮播任务、包缓存、"
                     + "C:\\Users\\Public\\TTTTileStudio、data\\包、自签名证书。\n\n"
                     + "卸载期间程序会关闭。删证书时 Windows 会弹一次安全确认框，点是即可。",
                TextWrapping = TextWrapping.Wrap,
                FontSize = 13
            });
            panel.Children.Add(keepData);
            panel.Children.Add(removeDir);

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
            TxtUninstall.Text = "正在卸载…";
            try
            {
                bool purge = keepData.IsChecked != true;
                bool delDir = removeDir.IsChecked == true;

                await System.Threading.Tasks.Task.Run(() =>
                {
                    Uninstaller.Run(purge, delDir, false, s =>
                    {
                        DispatcherQueue.TryEnqueue(() => TxtUninstall.Text = s);
                    });
                });

                TxtUninstall.Text = "卸载完成，程序即将关闭。";
                await System.Threading.Tasks.Task.Delay(1200);
                Application.Current.Exit();
            }
            catch (Exception ex)
            {
                BtnUninstall.IsEnabled = true;
                TxtUninstall.Text = "卸载失败：" + ex.Message;
            }
        }

    }
}
