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

                var ver = typeof(SettingsPage).Assembly.GetName().Version;
                string verText = ver != null ? $"{ver.Major}.{ver.Minor}.{ver.Build}" : "1.0.1";
                TxtAbout.Text = "版本：" + verText;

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

        private int _engineRefreshGen;


        private async void RefreshEngineState()
        {
            int gen = ++_engineRefreshGen;
            bool installed = false, running = false;
            try
            {
                await System.Threading.Tasks.Task.Run(() =>
                {
                    string detail;
                    installed = BackgroundService.TaskInstalled(out detail);
                    running = installed && BackgroundService.DaemonRunning();
                });
            }
            catch { }


            if (gen != _engineRefreshGen) return;

            BtnBgToggle.Content = installed ? "卸载" : "安装后台";
            if (!installed) TxtEngineState.Text = "后台引擎未安装";
            else if (running) TxtEngineState.Text = "后台引擎已启动";
            else TxtEngineState.Text = "后台引擎已停止";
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
            try
            {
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
            }
            finally
            {
                BtnBgToggle.IsEnabled = true;
                RefreshEngineState();
            }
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
            TxtStatus.Text = "已切换样式";
        }

        private async void OnUninstallClick(object sender, RoutedEventArgs e)
        {
            var keepData = new CheckBox { Content = "保留磁贴配置和图片data 目录", IsChecked = true, Margin = new Thickness(0, 6, 0, 0) };
            var removeDir = new CheckBox { Content = "连程序目录一起删掉便携版整个删干净", IsChecked = true, Margin = new Thickness(0, 6, 0, 0) };
            var panel = new StackPanel();
            panel.Children.Add(new TextBlock
            {
                Text = "会清掉：容器包、开始菜单里本程序生成的磁贴、后台轮播任务、包缓存、"
                     + "公共临时图床目录、data\\包、自签名证书。\n\n"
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
