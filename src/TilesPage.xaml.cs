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
        private volatile bool _selfToggle;
        private volatile bool _refreshAgain;
        private bool _hooked;
        private int _switchBusy;
        private bool _selGuard;
        private int _detailId;
        private bool _pageLoadedOnce;
        private string _summaryTail = "";
        private bool _syncing;
        private bool _syncAgain;
        private bool _syncFour = true;
        private bool _sizeGuard;
        public TilesPage()
        {
            InitializeComponent();
            InitScopeUi();
            Loaded += delegate
            {
                _pageLoadedOnce = true;
                if (!_hooked)
                {
                    _hooked = true;
                    SlideEngine.DynamicChanged += OnDynamicChanged;
                    PackQueue.Status += OnPackStatus;
                }
                if (StudioStore.Load().Tiles.Count == 0) { ReloadEmpty(); }
                else Reload();
            };
            Unloaded += delegate
            {
                _hooked = false;
                SlideEngine.DynamicChanged -= OnDynamicChanged;
                PackQueue.Status -= OnPackStatus;
            };
        }
        private void OnPackStatus(string msg)
        {
            if (string.IsNullOrEmpty(msg) || (!msg.Contains("✘") && !msg.Contains("失败"))) return;
            DispatcherQueue.TryEnqueue(() => { try { TxtStatus.Text = msg; } catch { } });
        }
        private void OnDynamicChanged()
        {
            if (_selfToggle)
            {
                _refreshAgain = true;
                return;
            }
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
            bool on = SlideEngine.LiveTileOn(id);
            StylePlayButton(sw, on);
            if (sw.IsChecked == on) { StylePlayButton(sw, on); return; }
            _selfSetSwitch.Add(sw);
            bool _g = _loading; _loading = true;
            try { sw.IsChecked = on; } finally { _loading = _g; }
            StylePlayButton(sw, on);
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
            int id = (int)sw.Tag;
            bool _was = _selfSetSwitch.Remove(sw);
            try { App.WriteAlways("[switch] tile=" + id + " wanted=" + wanted + " selfSet=" + _was + " loading=" + _loading); } catch { }
            if (_was) return;
            if (_loading)
            {
                _loading = false;
            }
            StartPlaySwitch(sw, id, wanted);
        }
        private async void StartPlaySwitch(ToggleButton sw, int id, bool wanted)
        {
            if (System.Threading.Interlocked.CompareExchange(ref _switchBusy, 1, 0) != 0)
            {
                bool actual0 = wanted;
                try { actual0 = SlideEngine.LiveTileOn(id); } catch { }
                try
                {
                    _selfSetSwitch.Add(sw);
                    sw.IsChecked = actual0;
                }
                finally { _selfSetSwitch.Remove(sw); }
                StylePlayButton(sw, actual0);
                return;
            }
            try
            {
            StylePlayButton(sw, wanted);
                _selfToggle = true;
                string runErr = "";
                try { await Task.Run(() => SlideEngine.SetDynamicFromSystem(id, wanted)); }
                catch (Exception ex) { runErr = ex.Message; }
                bool actual = wanted;
                try
                {
                    bool flag = SlideEngine.DynamicOn(SlideEngine.Load(), id);
                    bool live = SlideEngine.LiveTileOn(id);
                    actual = flag == wanted ? wanted : live;
                    try { App.WriteAlways("[switch-done] tile=" + id + " wanted=" + wanted + " flag=" + flag + " live=" + live + " show=" + actual); } catch { }
                }
                catch { }
                if (actual != wanted)
                {
                    try
                    {
                        _selfSetSwitch.Add(sw);
                        sw.IsChecked = actual;
                    }
                    finally { _selfSetSwitch.Remove(sw); }
                }
                StylePlayButton(sw, actual);
                SyncAllSwitch();
                string note = SlideEngine.LastNote ?? "";
                if (runErr.Length > 0) TxtStatus.Text = "切换失败：" + runErr;
                else if (note.Contains("失败") || note.Contains("没同步")) TxtStatus.Text = note;
                else if ((TxtStatus.Text ?? "").StartsWith("切换失败")) TxtStatus.Text = "";
            }
            finally
            {
                _selfToggle = false;
                System.Threading.Interlocked.Exchange(ref _switchBusy, 0);
                if (_refreshAgain)
                {
                    _refreshAgain = false;
                    try { Reload(); } catch { }
                }
            }
        }
        private void OnPlayClicked(object sender, RoutedEventArgs e)
        {
            var sw = sender as ToggleButton;
            if (sw == null || !(sw.Tag is int)) return;
            int id = (int)sw.Tag;
            try { App.WriteAlways("[switch-click] tile=" + id + " checked=" + sw.IsChecked); } catch { }
            if (_selfSetSwitch.Remove(sw)) return;
            if (System.Threading.Volatile.Read(ref _switchBusy) != 0) return;
            bool wanted = sw.IsChecked == true;
            bool cur;
            try { cur = SlideEngine.LiveTileOn(id); } catch { cur = wanted; }
            if (cur == wanted)
            {
                StylePlayButton(sw, wanted);
                string note0 = SlideEngine.LastNote ?? "";
                if (!string.IsNullOrEmpty(note0) && (note0.Contains("失败") || note0.Contains("没同步")))
                    TxtStatus.Text = note0;
                return;
            }
            try { App.WriteAlways("[switch-click] tile=" + id + " fallback-toggle wanted=" + wanted + " cur=" + cur); } catch { }
            _loading = false;
            StartPlaySwitch(sw, id, wanted);
        }
        private async void OnAllPlayToggled(object sender, RoutedEventArgs e)
        {
            if (_selfSetSwitch.Remove(BtnAllPlay)) return;
            bool wanted = BtnAllPlay.IsChecked == true;
            try { App.WriteAlways("[switch-all] wanted=" + wanted); } catch { }
            StyleAllPlayButton(wanted);
            if (System.Threading.Interlocked.CompareExchange(ref _switchBusy, 1, 0) != 0)
            {
                SyncAllSwitch();
                return;
            }
            try
            {
                _selfToggle = true;
                string runErr = "";
                try { await Task.Run(() => SlideEngine.SetAllDynamicFromSystem(wanted)); }
                catch (Exception ex) { runErr = ex.Message; }
                if (runErr.Length > 0) TxtStatus.Text = "切换失败：" + runErr;
                else if (!string.IsNullOrEmpty(SlideEngine.LastNote) && (SlideEngine.LastNote.Contains("失败") || SlideEngine.LastNote.Contains("没同步")))
                    TxtStatus.Text = SlideEngine.LastNote;
                _loading = true;
                _refreshAgain = false;
                Reload();
                _loading = false;
            }
            catch (Exception ex) { TxtStatus.Text = "切换失败：" + ex.Message; }
            finally
            {
                _selfToggle = false;
                System.Threading.Interlocked.Exchange(ref _switchBusy, 0);
                if (_refreshAgain)
                {
                    _refreshAgain = false;
                    try { Reload(); } catch { }
                }
            }
        }
        private void StyleAllPlayButton(bool allOn)
        {
            if (BtnAllPlay == null) return;
            var tiles = StudioStore.Load().Tiles;
            int on = 0;
            foreach (var t in tiles) if (SlideEngine.LiveTileOn(t.Id)) on++;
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
            var tiles = StudioStore.Load().Tiles;
            int on = 0;
            foreach (var t in tiles) if (SlideEngine.LiveTileOn(t.Id)) on++;
            SetAllSwitch(tiles.Count > 0 && on == tiles.Count, on);
        }
        private void SetAllSwitch(bool allOn, int onCount)
        {
            SetAllSwitchChecked(allOn);
            StyleAllPlayButton(allOn);
        }
        private void SetAllSwitchChecked(bool allOn)
        {
            if (BtnAllPlay == null) return;
            _selfSetSwitch.Add(BtnAllPlay);
            try { BtnAllPlay.IsChecked = allOn; } finally { _selfSetSwitch.Remove(BtnAllPlay); }
        }
        private void OnNewTileClick(object sender, RoutedEventArgs e)
        {
            var cfg = StudioStore.Load();
            StudioStore.Normalize(cfg);
            if (cfg.Tiles.Count == 0 && cfg.ClearedByUser) cfg.NextId = 1;
            int id = StudioStore.PickFreeId(cfg);
            if (id >= cfg.NextId) cfg.NextId = id + 1;
            cfg.ClearedByUser = false;
            cfg.Tiles.Add(new TileEntry
            {
                Id = id,
                Name = "T" + id,
                Uid = "u" + Guid.NewGuid().ToString("N").Substring(0, 12),
                Command = "",
                Large = "", Wide = "", Medium = "", Small = ""
            });
            if (!StudioStore.Save(cfg))
            {
                TxtStatus.Text = "保存失败" + SaveErrSuffix() + "，已取消添加";
                return;
            }
            StudioStore.UnrememberDeleted(id);
            SlideEngine.MarkNewTileStatic(id);
            App.SelectedTileId = id;
            try { var ms = SettingsStore.Load(); ms.HomeLastTileId = id; ms.HomeLastStatic = true; ms.HomeMemoryUsed = true; SettingsStore.Save(ms); } catch { }
            Reload();
            PackQueue.Queue();
        }
        private void OnDeleteClick(object sender, RoutedEventArgs e)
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
            var removed = new List<TileEntry>();
            foreach (var t in cfg.Tiles.ToArray())
            {
                if (!ids.Contains(t.Id)) continue;
                cfg.Tiles.Remove(t);
                removed.Add(t);
            }
            if (removed.Count == 0) { TxtStatus.Text = "还没有选中磁贴"; return; }
            cfg.ClearedByUser = cfg.Tiles.Count == 0;
            StudioStore.RememberDeletedIds(ids);
            if (cfg.Tiles.Count == 0)
            {
                cfg.NextId = 1;
                StudioStore.ClearDeletedIds();
            }
            if (!StudioStore.Save(cfg))
            {
                TxtStatus.Text = "删除失败" + SaveErrSuffix();
                return;
            }
            foreach (var t in removed)
            {
                try { SlideEngine.PurgeTile(t.Id, t.Uid); } catch { }
                try { TileCleaner.RequestDeletedTileCleanup(t.Id, t.Uid); } catch { }
            }
            if (cfg.Tiles.Count > 0)
            {
                int pick = cfg.Tiles[0].Id;
                foreach (var t in cfg.Tiles) { if (t.Id > pick) pick = t.Id; }
                App.SelectedTileId = pick;
            }
            try { var ms = SettingsStore.Load(); if (cfg.Tiles.Count > 0) ms.HomeLastTileId = App.SelectedTileId; SettingsStore.Save(ms); } catch { }
            Reload();
            var keepIds = new System.Collections.Generic.List<int>();
            foreach (var t in cfg.Tiles) keepIds.Add(t.Id);
            var removedIds = new System.Collections.Generic.List<int>();
            foreach (var t in removed) removedIds.Add(t.Id);
            PackQueue.QueueDelete(keepIds);
            _ = SyncPackageAsync();
        }
        private async Task SyncPackageAsync()
        {
            if (_syncing) { _syncAgain = true; return; }
            _syncing = true;
            try
            {
                bool ok;
                do
                {
                    _syncAgain = false;
                    TxtStatus.Text = "正在生成并安装…";
                    ok = await PackSync.ApplyAsync(StudioStore.Load(), delegate (string s) { if (!string.IsNullOrEmpty(s) && (s.Contains("✘") || s.Contains("失败"))) TxtStatus.Text = s; });
                    if (!ok) TxtStatus.Text = "配置已保存，容器包未更新";
                } while (_syncAgain);
                Reload();
            }
            catch (Exception ex) { TxtStatus.Text = "同步容器包出错：" + ex.Message; }
            finally { _syncing = false; }
        }
        private static string SaveErrSuffix()
        {
            string e = StudioStore.LastSaveError ?? "";
            return string.IsNullOrEmpty(e) ? "" : "：" + e;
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
            if (!StudioStore.Save(cfg)) { TxtStatus.Text = "保存失败" + SaveErrSuffix(); return; }
            Reload();
            PackQueue.Queue();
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
            try { var ms = SettingsStore.Load(); ms.HomeLastTileId = t.Id; ms.HomeMemoryUsed = true; SettingsStore.Save(ms); } catch { }
            TxtName.Text = t.Name ?? "";
            string cmd = (t.Command ?? "").Trim();
            TxtCmd.Text = cmd.Length == 0 ? "无目标" : cmd;
            ShowPreview(t);
            BtnRename.IsEnabled = true;
            BtnPickImage.IsEnabled = true;
            BtnAppIcon.IsEnabled = ResolveIconSource(t).Length > 0;
            if (fromClick)
                TxtStatus.Text = "";
        }
        private void ShowPreview(TileEntry t)
        {
            if (t != null && t.SidebarBlank)
            {
                ImgPreview.Source = null;
                TxtPreviewHint.Opacity = 0.45;
                TxtPreviewHint.Text = "";
                return;
            }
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
            string src = ResolveIconSource(t);
            if (!string.IsNullOrEmpty(src))
            {
                byte[] png = AppIcon.IconPng(src, 116);
                if (png != null && png.Length > 0)
                {
                    try
                    {
                        var bmp = new BitmapImage { CreateOptions = BitmapCreateOptions.IgnoreImageCache };
                        using (var ms = new MemoryStream(png))
                        using (var ras = ms.AsRandomAccessStream()) bmp.SetSource(ras);
                        ImgPreview.Source = bmp;
                        TxtPreviewHint.Opacity = 0;
                        return;
                    }
                    catch { }
                }
            }
            ImgPreview.Source = null;
            TxtPreviewHint.Opacity = 0.45;
            TxtPreviewHint.Text = "";
        }
        private static bool IsStaticMode(TileEntry t)
        {
            if (t == null) return false;
            TilePusher.InvalidatePackageCache();
            try { return !SlideEngine.LiveTileOn(t.Id); } catch { return false; }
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
            return "";
        }
        private static string ImageForThumb(TileEntry t)
        {
            if (t == null || t.SidebarBlank) return "";
            string p = t.SidebarImage ?? "";
            if (string.IsNullOrEmpty(p) || Placeholder.IsFile(p)) return "";
            try { return File.Exists(p) ? p : ""; } catch { return ""; }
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
        private static readonly string[] SizeKeys = { "large", "wide", "medium", "small" };
        private string SelectedSize
        {
            get { return "large"; }
        }
        private static string SizeName(string k)
        {
            switch (k)
            {
                case "large": return "大磁贴";
                case "wide": return "宽磁贴";
                case "small": return "小磁贴";
                default: return "中磁贴";
            }
        }
        private static string ScopeName(TileEntry t)
        {
            return IsStaticMode(t) ? "静态组" : "动态组";
        }
        private void InitScopeUi()
        {
            try { _syncFour = SettingsStore.Load().TilesSyncIconRatio; } catch { _syncFour = true; }
        }
        private string ImageForSelectedSize(TileEntry t)
        {
            if (t == null) return "";
            string size = SelectedSize;
            bool isStatic = IsStaticMode(t);
            string p = isStatic ? t.StaticImageOf(size) : t.ImageOf(size);
            if (!string.IsNullOrEmpty(p) && !Placeholder.IsFile(p) && File.Exists(p)) return p;
            return "";
        }
        private void OnSizeChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_sizeGuard) return;
            try
            {
                var t = _tiles.Find(x => x.Id == _detailId);
                if (t == null) t = StudioStore.Load().Find(_detailId > 0 ? _detailId : App.SelectedTileId);
                if (t == null) return;
                ShowPreview(t);
                TxtStatus.Text = "";
            }
            catch { }
        }
        private static void ApplySize(TileEntry t, string size, string path)
        {
            switch (size)
            {
                case "large": t.Large = path; break;
                case "wide": t.Wide = path; break;
                case "small": t.Small = path; break;
                default: t.Medium = path; break;
            }
        }
        private static void ApplySizeStatic(TileEntry t, string size, string path)
        {
            switch (size)
            {
                case "large": t.StaticLarge = path; break;
                case "wide": t.StaticWide = path; break;
                case "small": t.StaticSmall = path; break;
                default: t.StaticMedium = path; break;
            }
        }
        private async void OnPickImageClick(object sender, RoutedEventArgs e)
        {
            var t0 = StudioStore.Load().Find(_detailId > 0 ? _detailId : App.SelectedTileId);
            if (t0 == null) { TxtStatus.Text = "还没有选中磁贴"; return; }
            int tileId0 = t0.Id;
            string tileUid0 = t0.Uid ?? "";
            string path = await NativePicker.PickImageAsync();
            if (string.IsNullOrEmpty(path)) return;
            string mine = path;
            try
            {
                string dir = TileDir(tileId0);
                mine = Path.Combine(dir, "sidebar_" + Stamp() + ".png");
                await Task.Run(delegate
                {
                    using (var bmp = System.Drawing.Image.FromFile(path))
                    using (var thumb = new System.Drawing.Bitmap(256, 256))
                    {
                        thumb.SetResolution(96, 96);
                        using (var g = System.Drawing.Graphics.FromImage(thumb))
                        {
                            g.Clear(System.Drawing.Color.Transparent);
                            g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                            double sc = Math.Min(256.0 / bmp.Width, 256.0 / bmp.Height);
                            int dw = Math.Max(1, (int)(bmp.Width * sc)), dh = Math.Max(1, (int)(bmp.Height * sc));
                            g.DrawImage(bmp, (256 - dw) / 2, (256 - dh) / 2, dw, dh);
                        }
                        thumb.Save(mine, System.Drawing.Imaging.ImageFormat.Png);
                    }
                });
            }
            catch { mine = path; }
            bool saved = false;
            try
            {
                var cfg2 = StudioStore.Load();
                var t = cfg2.Find(tileId0);
                if (t != null && (t.Uid ?? "") == tileUid0)
                {
                    t.SidebarImage = mine;
                    t.SidebarBlank = false;
                    saved = StudioStore.Save(cfg2);
                }
            }
            catch { saved = false; }
            if (!saved) { TxtStatus.Text = "侧栏图片保存失败（这块磁贴可能已变化）"; return; }
            try { TileCleaner.RequestTileFilesCleanup(tileId0); } catch { }
            PackQueue.QueueForTile(tileId0);
            try { App.WriteAlways("[sidebar] tile=" + tileId0 + " sidebarImage=" + mine); } catch { }
            TxtStatus.Text = "已设为侧栏图片，正在只重打这一块";
            Reload();
        }
        private void OnPreviewDragOver(object sender, DragEventArgs e)
        {
            try
            {
                if (e.DataView.Contains(Windows.ApplicationModel.DataTransfer.StandardDataFormats.StorageItems))
                {
                    e.AcceptedOperation = Windows.ApplicationModel.DataTransfer.DataPackageOperation.Copy;
                    e.DragUIOverride.Caption = "设为侧栏图";
                    e.DragUIOverride.IsCaptionVisible = true;
                    e.DragUIOverride.IsContentVisible = true;
                }
                else e.AcceptedOperation = Windows.ApplicationModel.DataTransfer.DataPackageOperation.None;
            }
            catch { }
            e.Handled = true;
        }
        private void OnPreviewDragLeave(object sender, DragEventArgs e) { e.Handled = true; }
        private async void OnPreviewDrop(object sender, DragEventArgs e)
        {
            e.Handled = true;
            var t0 = StudioStore.Load().Find(_detailId > 0 ? _detailId : App.SelectedTileId);
            if (t0 == null) { TxtStatus.Text = "还没有选中磁贴"; return; }
            int tileId0 = t0.Id;
            string tileUid0 = t0.Uid ?? "";
            string path = null;
            try
            {
                if (!e.DataView.Contains(Windows.ApplicationModel.DataTransfer.StandardDataFormats.StorageItems)) return;
                var items = await e.DataView.GetStorageItemsAsync();
                foreach (var it in items)
                {
                    var f = it as Windows.Storage.StorageFile;
                    if (f == null) continue;
                    if (ImageDecode.IsImageExt(f.Path) && ImageDecode.CanDecode(f.Path)) { path = f.Path; break; }
                }
            }
            catch { }
            if (string.IsNullOrEmpty(path)) { TxtStatus.Text = "没有可用的图片文件"; return; }
            string mine = path;
            try
            {
                string dir = TileDir(tileId0);
                mine = Path.Combine(dir, "sidebar_" + Stamp() + ".png");
                await Task.Run(delegate
                {
                    using (var bmp = System.Drawing.Image.FromFile(path))
                    using (var thumb = new System.Drawing.Bitmap(256, 256))
                    {
                        thumb.SetResolution(96, 96);
                        using (var g = System.Drawing.Graphics.FromImage(thumb))
                        {
                            g.Clear(System.Drawing.Color.Transparent);
                            g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                            double sc = Math.Min(256.0 / bmp.Width, 256.0 / bmp.Height);
                            int dw = Math.Max(1, (int)(bmp.Width * sc)), dh = Math.Max(1, (int)(bmp.Height * sc));
                            g.DrawImage(bmp, (256 - dw) / 2, (256 - dh) / 2, dw, dh);
                        }
                        thumb.Save(mine, System.Drawing.Imaging.ImageFormat.Png);
                    }
                });
            }
            catch { mine = path; }
            bool saved = false;
            try
            {
                var cfg2 = StudioStore.Load();
                var t = cfg2.Find(tileId0);
                if (t != null && (t.Uid ?? "") == tileUid0)
                {
                    t.SidebarImage = mine;
                    t.SidebarBlank = false;
                    saved = StudioStore.Save(cfg2);
                }
            }
            catch { saved = false; }
            if (!saved) { TxtStatus.Text = "侧栏图片保存失败（这块磁贴可能已变化）"; return; }
            try { TileCleaner.RequestTileFilesCleanup(tileId0); } catch { }
            PackQueue.QueueForTile(tileId0);
            try { App.WriteAlways("[sidebar] tile=" + tileId0 + " sidebarImage=" + mine); } catch { }
            TxtStatus.Text = "已设为侧栏图片，正在只重打这一块";
            Reload();
        }
        private void OnUseAppIconClick(object sender, RoutedEventArgs e)
        {
            var cfg = StudioStore.Load();
            var t = cfg.Find(_detailId > 0 ? _detailId : App.SelectedTileId);
            if (t == null) { TxtStatus.Text = "还没有选中磁贴"; return; }
            if (StudioStore.LoadFailed && !StudioStore.LoadedFromBackup)
            {
                TxtStatus.Text = "保存失败" + SaveErrSuffix() + "，已取消";
                return;
            }
            string src = ResolveIconSource(t);
            if (src.Length == 0)
            {
                TxtStatus.Text = "这块还没有启动目标";
                return;
            }
            t.SidebarBlank = false;
            t.SidebarImage = "";
            t.OriginalIcon = true;
            if (!StudioStore.Save(cfg))
            {
                TxtStatus.Text = "保存失败" + SaveErrSuffix() + "，已取消";
                return;
            }
            try { App.WriteAlways("[sidebar-progicon] tile=" + t.Id + " src=" + src); } catch { }
            try { TileCleaner.RequestTileFilesCleanup(t.Id); } catch { }
            TxtStatus.Text = "侧栏已改用程序图标，正在只重打这一块";
            Reload();
            TxtStatus.Text = "侧栏已改用程序图标，正在只重打这一块";
            PackQueue.QueueForTile(t.Id);
        }
        private void OnPushEmptyClick(object sender, RoutedEventArgs e)
        {
            var cfg = StudioStore.Load();
            var t = cfg.Find(_detailId > 0 ? _detailId : App.SelectedTileId);
            if (t == null) { TxtStatus.Text = "还没有选中磁贴"; return; }
            t.SidebarBlank = true;
            t.SidebarImage = "";
            t.OriginalIcon = false;
            if (!StudioStore.Save(cfg))
            {
                TxtStatus.Text = "保存失败" + SaveErrSuffix() + "，侧栏没有清空";
                return;
            }
            try { App.WriteAlways("[sidebar-empty] tile=" + t.Id); } catch { }
            try { TileCleaner.RequestTileFilesCleanup(t.Id); } catch { }
            TxtStatus.Text = "侧栏已设为空图（显示空白），磁贴图未动";
            Reload();
            TxtStatus.Text = "侧栏已设为空图（显示空白），磁贴图未动";
            PackQueue.QueueForTile(t.Id);
        }
        private static void ApplySquare(TileEntry t, string square, string wide)
        {
            if (string.IsNullOrEmpty(square)) return;
            string w = string.IsNullOrEmpty(wide) ? square : wide;
            t.Large = square;
            t.Medium = square;
            t.Small = square;
            t.Wide = w;
        }
        private static void ApplySquareStatic(TileEntry t, string square, string wide)
        {
            if (string.IsNullOrEmpty(square)) return;
            string w = string.IsNullOrEmpty(wide) ? square : wide;
            t.StaticLarge = square;
            t.StaticMedium = square;
            t.StaticSmall = square;
            t.StaticWide = w;
        }
        private bool SaveTileImages(TileEntry t)
        {
            var cfg = StudioStore.Load();
            var cur = cfg.Find(t.Id);
            if (cur == null) return false;
            cur.Large = t.Large;
            cur.Wide = t.Wide;
            cur.Medium = t.Medium;
            cur.Small = t.Small;
            cur.StaticLarge = t.StaticLarge;
            cur.StaticWide = t.StaticWide;
            cur.StaticMedium = t.StaticMedium;
            cur.StaticSmall = t.StaticSmall;
            cur.IconSrc = t.IconSrc ?? "";
            cur.OriginalIcon = t.OriginalIcon;
            cur.SidebarImage = t.SidebarImage ?? "";
            cur.SidebarBlank = t.SidebarBlank;
            if (!StudioStore.Save(cfg)) return false;
            try { TileCleaner.RequestTileFilesCleanup(t.Id); } catch { }
            return true;
        }
        private bool PushTile(int id, bool verbose)
        {
            var t = StudioStore.Load().Find(id);
            if (t == null) return false;
            if (!TilePusher.IsTileInstalled(StudioPack.PackageName, id))
            {
                if (verbose) TxtStatus.Text = "容器包未安装";
                return false;
            }
            bool isStatic = IsStaticMode(t);
            string pL, pW, pM, pS;
            if (isStatic)
            {
                pL = FirstReal(t.StaticLarge);
                pW = FirstReal(t.StaticWide);
                pM = FirstReal(t.StaticMedium);
                pS = FirstReal(t.StaticSmall);
            }
            else
            {
                pL = FirstReal(t.Large);
                pW = FirstReal(t.Wide);
                pM = FirstReal(t.Medium);
                pS = FirstReal(t.Small);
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
            string oL = FirstReal(isStatic ? t.Large : t.StaticLarge);
            string oW = FirstReal(isStatic ? t.Wide : t.StaticWide);
            string oM = FirstReal(isStatic ? t.Medium : t.StaticMedium);
            string oS = FirstReal(isStatic ? t.Small : t.StaticSmall);
            string flipErr = null;
            {
                string pmode = SlideEngine.GetTileAnimMode(id);
                if (!string.IsNullOrWhiteSpace(pmode) && pmode.Equals("peek", System.StringComparison.OrdinalIgnoreCase))
                {
                    string pkImg = !string.IsNullOrEmpty(pM) ? pM : (!string.IsNullOrEmpty(pL) ? pL : (!string.IsNullOrEmpty(pW) ? pW : pS));
                    string perr;
                    var pp = new TilePusher.PeekPair
                    {
                        Aumid = aumid, OldImage = pkImg, NewImage = pkImg, TileId = id, Mode = "peek",
                        ReadyXml = TilePusher.BuildXmlFrameEx(pkImg, pkImg, pkImg, pkImg, true, 0, 0, 0, 0, "cover", "cover", "cover", "cover", null, t.ShowTileName, id)
                    };
                    if (!TilePusher.PushPeekOne(pp, isStatic ? "STATIC" : "TOGGLE", out perr)) flipErr = perr;
                }
                else
                {
                    flipErr = TilePusher.PushFlipPairEx(aumid, oL, oW, oM, oS, pL, pW, pM, pS,
                        t.ShowTileName, t.ShowTileName,
                        id, isStatic ? "STATIC" : "TOGGLE");
                }
            }
            ok = flipErr == null;
            if (!ok) err = flipErr;
            if (ok && isStatic) ClearPushedFlag(id);
            if (ok && !isStatic)
            {
                try
                {
                     var content = TileContentStore.Load(id);
                     if (!content.XmlDirty)
                     {
                         content.Xml = TilePusher.BuildXml(pL, pW, pM, pS, "", t.ShowTileName, id);
                         content.Pushed = true;
                        content.PushedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
                        TileContentStore.Save(id, content);
                    }
                }
                catch { }
            }
            if (verbose && !ok)
                TxtStatus.Text = "推送失败：" + err;
            return ok;
        }
        private static void ClearPushedFlag(int id)
        {
            try
            {
                var content = TileContentStore.Load(id);
                if (TileContentStore.LastLoadFailed) return;
                if (!content.Pushed && string.IsNullOrEmpty(content.PushedAt)) return;
                content.Pushed = false;
                content.PushedAt = "";
                TileContentStore.Save(id, content);
            }
            catch { }
        }
        private void ReloadEmpty()
        {
            try
            {
                _tiles.Clear();
                TileList.ItemsSource = null;
                TileList.ItemsSource = _tiles;
                SetDetailEnabled(false);
                ShowPreview(null);
                TxtCmd.Text = "无目标";
            }
            catch { }
        }
        private void Reload()
        {
            InitScopeUi();
            _selfSetSwitch.Clear();
            var cfg = StudioStore.Load();
            int onCount = 0;
            foreach (var t in cfg.Tiles) { t.DynamicOn = SlideEngine.LiveTileOn(t.Id); if (t.DynamicOn) onCount++; }
            bool allOn = cfg.Tiles.Count > 0 && onCount == cfg.Tiles.Count;
            SetAllSwitchChecked(allOn);
            StyleAllPlayButton(allOn);
            _tiles.Clear();
            _tiles.AddRange(cfg.Tiles);
            try
            {
                string sortMode = (SettingsStore.Load().TileSort ?? "time").Trim().ToLowerInvariant();
                if (sortMode == "number")
                    _tiles.Sort((a, b) => a.Id.CompareTo(b.Id));
            }
            catch { }
            foreach (var t in _tiles) t.Thumb = MakeThumb(t);
            TileList.ItemsSource = null;
            TileList.ItemsSource = _tiles;
            _loading = false;
            _summaryTail = "";
            if (_tiles.Count == 0)
            {
                SetDetailEnabled(false);
                ShowPreview(null);
                TxtCmd.Text = "无目标";
                return;
            }
            var cur = _detailId > 0 ? cfg.Find(_detailId) : null;
            if (cur == null) cur = cfg.Find(App.SelectedTileId);
            if (cur == null) { cur = _tiles[_tiles.Count - 1]; App.SelectedTileId = cur.Id; try { var ms = SettingsStore.Load(); ms.HomeLastTileId = cur.Id; SettingsStore.Save(ms); } catch { } }
            int idx = _tiles.FindIndex(x => x.Id == cur.Id);
            if (idx >= 0)
            {
                _selGuard = true;
                TileList.SelectedIndex = idx;
                _selGuard = false;
            }
            _loading = false;
            SelectTile(cur, false);
        }
        internal static BitmapImage ThumbFor(TileEntry t) { return MakeThumb(t); }
        private static BitmapImage MakeThumb(TileEntry t)
        {
            if (t != null && t.SidebarBlank) return null;
            string p0 = ImageForThumb(t);
            if (!string.IsNullOrEmpty(p0))
            {
                try
                {
                    return new BitmapImage
                    {
                        UriSource = new Uri(p0),
                        DecodePixelWidth = 96,
                        CreateOptions = BitmapCreateOptions.IgnoreImageCache
                    };
                }
                catch { }
            }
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
            return null;
        }
        private void SetDetailEnabled(bool on)
        {
            BtnRename.IsEnabled = on;
            BtnPickImage.IsEnabled = on;
            BtnAppIcon.IsEnabled = on;
        }
    }
}
