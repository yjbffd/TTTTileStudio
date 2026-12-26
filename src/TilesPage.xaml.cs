using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Xml.Linq;

namespace TTTTileStudio
{
    public sealed partial class TilesPage : Page
    {
        private readonly List<TileEntry> _tiles = new List<TileEntry>();
        private bool _loading = true;
        private readonly HashSet<ToggleButton> _selfSetSwitch = new HashSet<ToggleButton>();
        private bool _selfToggle;
        private bool _selGuard;
        private int _detailId;
        private string _summaryTail = "";
        private bool _syncing;

        public TilesPage()
        {
            InitializeComponent();


            Loaded += delegate
            {
                SlideEngine.DynamicChanged += OnDynamicChanged;
                PackQueue.Status += OnPackStatus;
                Reload();
            };
            Unloaded += delegate
            {
                SlideEngine.DynamicChanged -= OnDynamicChanged;
                PackQueue.Status -= OnPackStatus;
            };
        }

        private void OnPackStatus(string msg)
        {
            DispatcherQueue.TryEnqueue(() => { try { TxtStatus.Text = msg; } catch { } });
        }

        private void OnDynamicChanged()
        {
            if (_selfToggle) return;
            DispatcherQueue.TryEnqueue(delegate
            {
                try { Reload(); } catch { }
            });
        }

        private void OnRefreshClick(object sender, RoutedEventArgs e) { Reload(); }

        private void OnSwitchLoaded(object sender, RoutedEventArgs e)
        {
            var sw = sender as ToggleButton;
            if (sw == null || !(sw.Tag is int)) return;
            int id = (int)sw.Tag;
            bool on = SlideEngine.DynamicOn(SlideEngine.Load(), id);
            StylePlayButton(sw, on);

            if (sw.IsChecked == on) return;
            _selfSetSwitch.Add(sw);
            sw.IsChecked = on;
        }

        private static void StylePlayButton(ToggleButton btn, bool on)
        {
            if (btn == null) return;
            btn.Content = on ? "动态" : "静态";
            btn.Background = new SolidColorBrush(on
                ? Windows.UI.Color.FromArgb(255, 232, 62, 140)
                : Windows.UI.Color.FromArgb(38, 128, 128, 128));
            btn.Foreground = new SolidColorBrush(on
                ? Windows.UI.Color.FromArgb(255, 255, 255, 255)
                : Windows.UI.Color.FromArgb(210, 255, 255, 255));
            btn.BorderBrush = new SolidColorBrush(on
                ? Windows.UI.Color.FromArgb(255, 232, 62, 140)
                : Windows.UI.Color.FromArgb(70, 128, 128, 128));
        }

        private void OnPlayToggled(object sender, RoutedEventArgs e)
        {
            var sw = sender as ToggleButton;
            if (sw == null || !(sw.Tag is int)) return;
            bool wanted = sw.IsChecked == true;
            StylePlayButton(sw, wanted);

            if (_selfSetSwitch.Remove(sw)) return;
            if (_loading) return;

            int id = (int)sw.Tag;

            try
            {
                _selfToggle = true;
                SlideEngine.SetDynamic(id, wanted);

                TxtStatus.Text = StudioStore.NameOf(id) + (wanted ? " 已切到动态" : " 已切到静态");
                SyncAllSwitch();
            }
            catch (Exception ex) { TxtStatus.Text = "切换失败：" + ex.Message; }
            finally { _selfToggle = false; }
        }

        private void OnAllPlayToggled(object sender, RoutedEventArgs e)
        {
            bool wanted = BtnAllPlay.IsChecked == true;
            StyleAllPlayButton(wanted);
            if (_loading) return;
            try
            {
                _selfToggle = true;
                SlideEngine.SetDynamicAll(wanted);

                TxtStatus.Text = wanted ? "已全部切到动态" : "已全部切到静态";
                if (wanted && !string.IsNullOrEmpty(SlideEngine.LastNote))
                    TxtStatus.Text += "\r\n" + SlideEngine.LastNote;
                _loading = true;
                Reload();
                _loading = false;
            }
            catch (Exception ex) { TxtStatus.Text = "切换失败：" + ex.Message; }
            finally { _selfToggle = false; }
        }

        private void StyleAllPlayButton(bool allOn)
        {
            if (BtnAllPlay == null) return;
            var c = SlideEngine.Load();
            var tiles = StudioStore.Load().Tiles;
            int on = 0;
            foreach (var t in tiles) if (SlideEngine.DynamicOn(c, t.Id)) on++;

            bool mixed = on > 0 && on < tiles.Count;
            BtnAllPlay.Content = tiles.Count == 0 ? "还没有磁贴"
                : mixed ? "部分动态 " + on + "/" + tiles.Count
                : allOn ? "全部动态" : "全部静态";

            Windows.UI.Color bg = allOn
                ? Windows.UI.Color.FromArgb(255, 232, 62, 140)
                : mixed
                    ? Windows.UI.Color.FromArgb(255, 138, 92, 214)
                    : Windows.UI.Color.FromArgb(38, 128, 128, 128);
            BtnAllPlay.Background = new SolidColorBrush(bg);
            BtnAllPlay.BorderBrush = new SolidColorBrush(bg);
            BtnAllPlay.Foreground = new SolidColorBrush(allOn || mixed
                ? Windows.UI.Color.FromArgb(255, 255, 255, 255)
                : Windows.UI.Color.FromArgb(210, 255, 255, 255));
        }

        private void SyncAllSwitch()
        {
            var c = SlideEngine.Load();
            var tiles = StudioStore.Load().Tiles;
            int on = 0;
            foreach (var t in tiles) if (SlideEngine.DynamicOn(c, t.Id)) on++;
            SetAllSwitch(tiles.Count > 0 && on == tiles.Count, on);
        }

        private void SetAllSwitch(bool allOn, int onCount)
        {
            _loading = true;
            BtnAllPlay.IsChecked = allOn;
            _loading = false;
            StyleAllPlayButton(allOn);
        }

        private void OnNewTileClick(object sender, RoutedEventArgs e)
        {
            var cfg = StudioStore.Load();
            int id = cfg.NextId;
            cfg.NextId++;
            cfg.ClearedByUser = false;
            cfg.Tiles.Add(new TileEntry
            {
                Id = id,
                Name = "磁贴 " + id,
                Uid = "u" + Guid.NewGuid().ToString("N").Substring(0, 12),
                Command = "",
                Large = "", Wide = "", Medium = "", Small = ""
            });
            StudioStore.Save(cfg);
            SlideEngine.MarkNewTileStatic(id);
            App.SelectedTileId = id;
            TxtStatus.Text = "已添加 " + StudioStore.NameOf(id);
            Reload();
        }

        private async void OnDeleteClick(object sender, RoutedEventArgs e)
        {
            var sel = TileList.SelectedItems;
            if (sel == null || sel.Count == 0)
            {
                TxtStatus.Text = "还没有选中磁贴";
                return;
            }

            var cfg = StudioStore.Load();
            var ids = new System.Collections.Generic.HashSet<int>();
            foreach (var o in sel)
            {
                var t = o as TileEntry;
                if (t != null) ids.Add(t.Id);
            }

            int n = 0;
            foreach (var t in cfg.Tiles.ToArray())
            {
                if (!ids.Contains(t.Id)) continue;
                cfg.Tiles.Remove(t);
                n++;

                try
                {
                    string d = Path.Combine(StudioStore.DataDir, "tiles", "T" + t.Id);
                    if (Directory.Exists(d)) Directory.Delete(d, true);
                }
                catch { }
                SlideEngine.PurgeTile(t.Id, t.Uid);
            }
            StudioStore.Renumber(cfg);

            cfg.ClearedByUser = cfg.Tiles.Count == 0;
            StudioStore.Save(cfg);
            if (cfg.Tiles.Count > 0) App.SelectedTileId = cfg.Tiles[0].Id;

            TxtStatus.Text = "已删除 " + n + " 块";
            Reload();

            if (_syncing) return;
            _syncing = true;
            try
            {
                bool ok = await PackSync.ApplyAsync(StudioStore.Load(), delegate (string s) { TxtStatus.Text = s; });
                Reload();
                TxtStatus.Text = ok
                    ? (cfg.Tiles.Count == 0 ? "容器包已卸载" : "容器包已重建")
                    : "配置已保存，容器包未更新";
            }
            catch (Exception ex) { TxtStatus.Text = "同步容器包出错：" + ex.Message; }
            finally { _syncing = false; }
        }

        private void OnBuildClick(object sender, RoutedEventArgs e)
        {
            var cfg = StudioStore.Load();
            if (cfg.Tiles.Count == 0)
            {
                if (!TilePusher.IsPackageInstalled(StudioPack.PackageName))
                {
                    TxtStatus.Text = "列表是空的";
                    return;
                }
                TxtStatus.Text = "正在卸载容器包…";
                bool ok2 = Uninstaller.RemoveContainerPackage(delegate (string s)
                {
                    TxtStatus.Text = "正在卸载：" + s;
                });
                TxtStatus.Text = ok2 ? "已卸载容器包" : "卸载失败";
                return;
            }

            string err;
            TxtStatus.Text = "正在生成容器包…";
            if (!StudioPack.Build(cfg, out err))
            {
                TxtStatus.Text = "打包失败：" + err + "\r\n" + string.Join("\r\n", StudioPack.Log);
                return;
            }

            TxtStatus.Text = "包已签名，正在安装…";
            if (!StudioPack.QuickUpdate(out err) && !StudioPack.Install(true, out err))
            {
                TxtStatus.Text = "安装失败：" + err;
                return;
            }

            TxtStatus.Text = "已安装，共 " + cfg.Tiles.Count + " 块磁贴\r\n"
                           + string.Join("\r\n", StudioPack.Log);
            Reload();
        }

        private void OnRenameClick(object sender, RoutedEventArgs e)
        {
            string name = TxtName.Text.Trim();
            if (name.Length == 0) { TxtStatus.Text = "名字不能为空"; return; }

            var cfg = StudioStore.Load();
            var t = cfg.Find(_detailId > 0 ? _detailId : App.SelectedTileId);
            if (t == null) { TxtStatus.Text = "还没有选中磁贴"; return; }

            if (StudioStore.LooksGarbled(name))
            {
                string app = StudioStore.AppNameOf(t);
                if (!string.IsNullOrEmpty(app)) name = app;
            }
            name = StudioStore.CleanName(name, t.Id);
            t.Name = name;
            StudioStore.Save(cfg);
            Reload();
            TxtStatus.Text = "已改名为 " + name;
        }

        private void OnTileClick(object sender, ItemClickEventArgs e)
        {
            var t = e.ClickedItem as TileEntry;
            if (t == null) return;
            SelectTile(t, true);
        }

        private void OnTileSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_selGuard) return;
            var t = TileList.SelectedItem as TileEntry;
            if (t == null) return;
            SelectTile(t, false);
        }

        private void SelectTile(TileEntry t, bool fromClick)
        {
            if (t == null) return;
            App.SelectedTileId = t.Id;
            _detailId = t.Id;

            TxtName.Text = t.Name ?? "";
            string cmd = (t.Command ?? "").Trim();
            TxtCmd.Text = "启动目标：" + (cmd.Length == 0 ? "—还没设，设了才能取程序图标" : cmd);

            ShowPreview(t);

            BtnRename.IsEnabled = true;
            BtnPickImage.IsEnabled = true;
            BtnPush.IsEnabled = true;
            BtnAppIcon.IsEnabled = ResolveIconSource(t).Length > 0;

            if (fromClick)
                TxtStatus.Text = "已选中 " + StudioStore.ShowName(t);

            TxtSummary.Text = "共 " + _tiles.Count + " 块 · 当前" + StudioStore.ShowName(t) + "" + _summaryTail;
        }

        private void ShowPreview(TileEntry t)
        {
            string p = ImageForThumb(t);
            if (!string.IsNullOrEmpty(p))
            {
                try
                {
                    ImgPreview.Source = new BitmapImage
                    {
                        UriSource = new Uri(p),
                        CreateOptions = BitmapCreateOptions.IgnoreImageCache
                    };
                    TxtPreviewHint.Opacity = 0;
                    return;
                }
                catch { }
            }
            ImgPreview.Source = null;
            TxtPreviewHint.Opacity = 0.45;
            TxtPreviewHint.Text = t == null ? "未选中磁贴" : "还没有图";
        }


        private static bool IsStaticMode(TileEntry t)
        {
            if (t == null) return false;
            try { return !SlideEngine.DynamicOn(SlideEngine.Load(), t.Id); } catch { return false; }
        }

        private static string FirstReal(params string[] paths)
        {
            foreach (string p in paths)
                if (!string.IsNullOrEmpty(p) && !Placeholder.IsFile(p) && File.Exists(p)) return p;
            return "";
        }

        private static string FirstImageOf(TileEntry t)
        {
            if (t == null) return "";
            bool isStatic = IsStaticMode(t);
            foreach (string size in new[] { "large", "medium", "small", "wide" })
            {
                string p = isStatic ? t.StaticImageOf(size) : t.ImageOf(size);
                if (!string.IsNullOrEmpty(p) && File.Exists(p) && !Placeholder.IsFile(p)) return p;
            }
            foreach (string size in new[] { "large", "medium", "small", "wide" })
            {
                string p = isStatic ? t.ImageOf(size) : t.StaticImageOf(size);
                if (!string.IsNullOrEmpty(p) && File.Exists(p) && !Placeholder.IsFile(p)) return p;
            }
            return "";
        }

        private static string ImageForThumb(TileEntry t)
        {

            return FirstImageOf(t);
        }

        private static string ResolveIconSource(TileEntry t)
        {
            return StaticTiles.IconSourceOf(t);
        }

        private string TileDir(int id)
        {
            string d = Path.Combine(StudioStore.DataDir, "tiles", "T" + id);
            Directory.CreateDirectory(d);
            return d;
        }

        private static string Stamp() { return DateTime.Now.ToString("yyyyMMdd_HHmmss_fff"); }

        private async void OnPickImageClick(object sender, RoutedEventArgs e)
        {
            var cfg = StudioStore.Load();
            var t = cfg.Find(_detailId > 0 ? _detailId : App.SelectedTileId);
            if (t == null) { TxtStatus.Text = "还没有选中磁贴"; return; }

            string path = await NativePicker.PickImageAsync();
            if (string.IsNullOrEmpty(path)) return;

            string outPath = Path.Combine(TileDir(t.Id), "pick_" + Stamp() + ".png");
            var d = new CropDialog(path, outPath, "调整取景大 / 中 / 小 / 宽 共用", 1.0);
            d.XamlRoot = this.XamlRoot;
            var r = await d.ShowAsync();
            if (r != ContentDialogResult.Primary || !File.Exists(outPath)) return;

            t.IconSrc = "";
            ApplySquare(t, outPath, "");
            SaveTileImages(t);
            Reload();
            TxtStatus.Text = "已换成" + Path.GetFileName(path) + "的取景图。";
            PushTile(t.Id, true);
        }

        private void OnUseAppIconClick(object sender, RoutedEventArgs e)
        {
            var cfg = StudioStore.Load();
            var t = cfg.Find(_detailId > 0 ? _detailId : App.SelectedTileId);
            if (t == null) { TxtStatus.Text = "还没有选中磁贴"; return; }

            string src = ResolveIconSource(t);
            if (src.Length == 0)
            {
                TxtStatus.Text = "这块还没有启动目标";
                return;
            }

            string l, w, m, s;

            if (!AppIcon.GeneratePerSize(src, TileDir(t.Id),
                    t.RatioOf("large"), t.RatioOf("wide"), t.RatioOf("medium"), t.RatioOf("small"),
                    out l, out w, out m, out s, t.IconBg))
            {
                TxtStatus.Text = "取不到 " + Path.GetFileName(src) + " 的图标";
                return;
            }

            t.IconSrc = src;

            t.StaticLarge = l;
            t.StaticWide = w;
            t.StaticMedium = m;
            t.StaticSmall = s;
            t.Large = l;
            t.Wide = w;
            t.Medium = m;
            t.Small = s;
            SaveTileImages(t);
            Reload();
            TxtStatus.Text = "已用" + Path.GetFileName(src) + "的图标重画了磁贴图。";
            PushTile(t.Id, true);
        }

        private void OnPushClick(object sender, RoutedEventArgs e)
        {
            var t = StudioStore.Load().Find(_detailId > 0 ? _detailId : App.SelectedTileId);
            if (t == null) { TxtStatus.Text = "还没有选中磁贴"; return; }
            PushTile(t.Id, true);
        }

        private static void ApplySquare(TileEntry t, string square, string wide)
        {
            if (string.IsNullOrEmpty(square)) return;
            string w = string.IsNullOrEmpty(wide) ? square : wide;

            t.StaticLarge = square;
            t.StaticMedium = square;
            t.StaticSmall = square;
            t.StaticWide = w;
            t.Large = square;
            t.Medium = square;
            t.Small = square;
            t.Wide = w;
        }

        private void SaveTileImages(TileEntry t)
        {
            var cfg = StudioStore.Load();
            var cur = cfg.Find(t.Id);
            if (cur == null) return;
            cur.Large = t.Large;
            cur.Wide = t.Wide;
            cur.Medium = t.Medium;
            cur.Small = t.Small;
            cur.StaticLarge = t.StaticLarge;
            cur.StaticWide = t.StaticWide;
            cur.StaticMedium = t.StaticMedium;
            cur.StaticSmall = t.StaticSmall;
            cur.IconSrc = t.IconSrc ?? "";
            StudioStore.Save(cfg);
        }

        private bool PushTile(int id, bool verbose)
        {
            var t = StudioStore.Load().Find(id);
            if (t == null) return false;

            if (!TilePusher.IsPackageInstalled(StudioPack.PackageName))
            {
                if (verbose) TxtStatus.Text = "容器包未安装";
                return false;
            }

            bool isStatic = IsStaticMode(t);
            string pL, pW, pM, pS;
            if (isStatic)
            {
                pL = FirstReal(t.StaticLarge, t.Large);
                pW = FirstReal(t.StaticWide, t.Wide, pL);
                pM = FirstReal(t.StaticMedium, t.Medium, pL);
                pS = FirstReal(t.StaticSmall, t.Small, pL);
            }
            else
            {
                pL = FirstReal(t.Large, t.StaticLarge);
                pW = FirstReal(t.Wide, t.StaticWide, pL);
                pM = FirstReal(t.Medium, t.StaticMedium, pL);
                pS = FirstReal(t.Small, t.StaticSmall, pL);
            }

            if (string.IsNullOrEmpty(pL) && string.IsNullOrEmpty(pW)
                && string.IsNullOrEmpty(pM) && string.IsNullOrEmpty(pS))
            {
                if (verbose) TxtStatus.Text = "这块还没有图";
                return false;
            }

            string aumid = TilePusher.Aumid(StudioPack.PackageName, id);
            string err = null;
            bool ok;
            if (isStatic)
            {

                TilePusher.Clear(aumid, out err);
                ok = true;
            }
            else
            {
                ok = TilePusher.Push(aumid, pL, pW, pM, pS, "", out err);
            }

            string extra = "";
            if (ok)
            {
                string se;
                bool wroteStatic = StaticTiles.WriteForTile(id, t, out se);

                if (wroteStatic) PackQueue.Queue();

                if (isStatic)
                {
                    extra = wroteStatic ? "" : "（静态图未更新：" + se + "）";
                }
                else
                {
                    extra = wroteStatic ? "" : "（静态图未更新：" + se + "）";

                    try
                    {
                        var content = TileContentStore.Load(id);
                        if (!content.XmlDirty)
                        {
                            content.Xml = TilePusher.BuildXml(pL, pW, pM, pS, "");
                            content.Pushed = true;
                            content.PushedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
                            TileContentStore.Save(id, content);
                        }
                    }
                    catch { }
                }
            }

            if (verbose)
                TxtStatus.Text = ok
                    ? StudioStore.NameOf(id) + (isStatic ? " 静态图已更新" : " 动态图已推送") + extra
                    : "推送失败：" + err;
            return ok;
        }

        private void Reload()
        {

            _selfSetSwitch.Clear();
            var cfg = StudioStore.Load();

            if (cfg.Tiles.Count == 0 && !cfg.ClearedByUser)
            {
                var installed = ReadInstalledTiles(StudioPack.PackageName);
                if (installed.Count > 0)
                {
                    cfg.Tiles = installed;
                    cfg.NextId = installed.Count + 1;
                    StudioStore.Save(cfg);
                }
            }

            if (StudioStore.RenumberIfGapped(cfg)) StudioStore.Save(cfg);

            TileContentStore.ReconcileDynamic();

            int sysOff = SlideEngine.ApplySystemState();

            var slide = SlideEngine.Load();
            int onCount = 0;
            foreach (var t in cfg.Tiles) { t.DynamicOn = SlideEngine.DynamicOn(slide, t.Id); if (t.DynamicOn) onCount++; }
            bool allOn = cfg.Tiles.Count > 0 && onCount == cfg.Tiles.Count;

            _loading = true;
            BtnAllPlay.IsChecked = allOn;
            _loading = false;
            StyleAllPlayButton(allOn);

            _tiles.Clear();
            _tiles.AddRange(cfg.Tiles);

            foreach (var t in _tiles) t.Thumb = MakeThumb(t);

            TileList.ItemsSource = null;
            TileList.ItemsSource = _tiles;
            _loading = false;

            _summaryTail = sysOff > 0 ? " · " + sysOff + " 块被系统关掉了" : "";

            if (_tiles.Count == 0)
            {
                TxtSummary.Text = "还没有磁贴";
                SetDetailEnabled(false);
                ShowPreview(null);
                TxtCmd.Text = "启动目标：—";
                return;
            }

            var cur = cfg.Find(App.SelectedTileId);
            if (cur == null) { cur = _tiles[0]; App.SelectedTileId = cur.Id; }

            int idx = _tiles.FindIndex(x => x.Id == cur.Id);
            if (idx >= 0)
            {
                _selGuard = true;
                TileList.SelectedIndex = idx;
                _selGuard = false;
            }

            TxtSummary.Text = "共 " + _tiles.Count + " 块 · 当前" + StudioStore.NameOf(App.SelectedTileId) + ""
                            + _summaryTail;
            SelectTile(cur, false);
        }

        internal static BitmapImage ThumbFor(TileEntry t) { return MakeThumb(t); }

        private static BitmapImage MakeThumb(TileEntry t)
        {
            string src = ResolveIconSource(t);
            if (!string.IsNullOrEmpty(src))
            {
                byte[] png = AppIcon.IconPng(src, 96);
                if (png != null && png.Length > 0)
                {
                    try
                    {
                        var bmp = new BitmapImage { CreateOptions = BitmapCreateOptions.IgnoreImageCache };
                        using (var ms = new MemoryStream(png))
                        using (var ras = ms.AsRandomAccessStream()) bmp.SetSource(ras);
                        return bmp;
                    }
                    catch { }
                }
            }

            string p = ImageForThumb(t);
            if (string.IsNullOrEmpty(p)) return null;
            try
            {
                return new BitmapImage
                {
                    UriSource = new Uri(p),
                    DecodePixelWidth = 96,
                    CreateOptions = BitmapCreateOptions.IgnoreImageCache
                };
            }
            catch { return null; }
        }

        private void SetDetailEnabled(bool on)
        {
            BtnRename.IsEnabled = on;
            BtnPickImage.IsEnabled = on;
            BtnAppIcon.IsEnabled = on;
            BtnPush.IsEnabled = on;
        }

        private static List<TileEntry> ReadInstalledTiles(string packageName)
        {
            var list = new List<TileEntry>();
            string manifest = FindInstalledManifest(packageName);
            if (manifest == null) return list;

            try
            {
                var doc = XDocument.Load(manifest);
                XNamespace ns = "http://schemas.microsoft.com/appx/manifest/foundation/windows10";
                XNamespace uap = "http://schemas.microsoft.com/appx/manifest/uap/windows10";

                foreach (var app in doc.Descendants(ns + "Application"))
                {
                    string id = (string)app.Attribute("Id");
                    int n = 0;
                    if (!string.IsNullOrEmpty(id) && id.StartsWith("Tile"))
                        int.TryParse(id.Substring(4), out n);

                    var ve = app.Element(uap + "VisualElements");
                    string name = ve != null ? (string)ve.Attribute("DisplayName") : id;

                    list.Add(new TileEntry
                    {
                        Id = n,
                        Name = string.IsNullOrEmpty(name) ? ("磁贴 " + n) : name,
                        Command = ""
                    });
                }
            }
            catch { }

            return list;
        }

        private static string FindInstalledManifest(string packageName)
        {
            try
            {
                var pm = new Windows.Management.Deployment.PackageManager();
                foreach (var p in pm.FindPackagesForUser(string.Empty))
                {
                    if (p.Id.Name != packageName) continue;
                    string path = Path.Combine(p.InstalledLocation.Path, "AppxManifest.xml");
                    if (File.Exists(path)) return path;
                }
            }
            catch { }
            return null;
        }
    }
}
