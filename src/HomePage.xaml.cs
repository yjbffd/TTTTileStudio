using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
namespace TTTTileStudio
{
    public sealed partial class HomePage : Page
    {
        private readonly Dictionary<string, string> _dynImages = new Dictionary<string, string>
        {
            { "large", "" }, { "wide", "" }, { "medium", "" }, { "small", "" }
        };
        private Dictionary<string, string> _images;
        private string _selected = "large";
        private bool _loading;
        private string _lastName = "";
        private bool _editingStatic;
        private readonly Dictionary<string, string> _staticImages = new Dictionary<string, string>
        {
            { "large", "" }, { "wide", "" }, { "medium", "" }, { "small", "" }
        };
        private double _iconRatio;
        private string _iconBg = "";
        private string _iconSrc = "";
        private bool _iconLoading = true;
        private readonly Dictionary<string, double> _ratioOf = new Dictionary<string, double>
        {
            { "large", 0 }, { "wide", 0 }, { "medium", 0 }, { "small", 0 }
        };
        private readonly Dictionary<string, string> _bgOf = new Dictionary<string, string>
        {
            { "large", "" }, { "wide", "" }, { "medium", "" }, { "small", "" }
        };
        private bool _syncFour;
        private bool _selfSetSyncFour;
        private readonly Microsoft.UI.Dispatching.DispatcherQueueTimer _iconTimer;
        private string _targetArgs = "";
        private string _targetWorkDir = "";
        private string _appliedTarget = "";
        private sealed class IconCommit
        {
            public int Id;
            public string Uid = "";
            public bool EditingStatic;
            public bool SyncFour;
            public string Selected = "large";
            public string Src = "";
            public bool AutoIcon;
            public bool RealImage;
            public bool SolidBlock;
            public bool UserPickedStatic;
            public readonly double[] Ratio = new double[4];
            public readonly string[] Bg = new string[4];
            public int EditSeq;
            public bool Flushed;
        }
        private readonly List<IconCommit> _pendingCommits = new List<IconCommit>();
        private int _editSeq;
        private bool _alive = true;
        private int _cmdBusy;
        private static readonly string[] IconSizes = { "large", "wide", "medium", "small" };
        public void RefreshTitle()
        {
            if (TxtAppTitle != null) TxtAppTitle.Text = SettingsStore.DisplayAppName();
        }
        public HomePage()
        {
            _images = _dynImages;
            InitializeComponent();
            _iconTimer = DispatcherQueue.CreateTimer();
            _iconTimer.Interval = TimeSpan.FromMilliseconds(120);
            _iconTimer.Tick += delegate { _iconTimer.Stop(); CommitIconStyle(); };
            LoadCurrent();
            _iconLoading = false;
            TxtAppTitle.Text = SettingsStore.DisplayAppName();
            _syncFour = SettingsStore.Load().SyncIconRatio;
            StyleSyncFourButton();
            Loaded += delegate
            {
                _alive = true;
                PackQueue.Status -= OnPackStatus;
                PackQueue.Status += OnPackStatus;
                try
                {
                    if (!string.IsNullOrWhiteSpace(PackQueue.LastErrorText)) _lastPackError = PackQueue.LastErrorText;
                    if (!string.IsNullOrWhiteSpace(PackQueue.LastResultLine))
                    {
                        _packLogLines.Clear();
                        _packLogLines.Add(PackQueue.LastResultLine);
                        ShowLogTail(string.IsNullOrWhiteSpace(PackQueue.LastProgressLine) || PackQueue.LastOk ? "" : PackQueue.LastProgressLine);
                    }
                    else if (!string.IsNullOrWhiteSpace(PackQueue.LastProgressLine))
                    {
                        ShowLogTail(PackQueue.LastProgressLine);
                    }
                }
                catch { }
            };
            Unloaded += delegate
            {
                _alive = false;
                try { _iconTimer.Stop(); } catch { }
                try { FlushPendingCommits(); } catch { }
                PackQueue.Status -= OnPackStatus;
            };
            if (Environment.GetEnvironmentVariable("TTT_START_CROP") == "1")
            {
                Loaded += async delegate
                {
                    await Task.Delay(700);
                    string img = Environment.GetEnvironmentVariable("TTT_CROP_IMAGE") ?? "";
                    if (!File.Exists(img)) return;
                    double ar = 1.0;
                    double.TryParse(Environment.GetEnvironmentVariable("TTT_CROP_AR"),
                        System.Globalization.NumberStyles.Float,
                        System.Globalization.CultureInfo.InvariantCulture, out ar);
                    if (ar <= 0.01) ar = 1.0;
                    var d = new CropDialog(img, Path.Combine(TileDir(), "test-crop.png"), "调整取景", ar);
                    d.XamlRoot = this.XamlRoot;
                    await d.ShowAsync();
                };
            }
        }
        private void OnCellTapped(object sender, TappedRoutedEventArgs e)
        {
            var b = sender as Border;
            if (b == null) return;
            SetEditingGroup(IsStaticCell(b));
            SelectSize(b.Tag as string);
        }
        private void OnCellPointerPressed(object sender, PointerRoutedEventArgs e)
        {
            var b = sender as Border;
            if (b == null) return;
            bool middle = false;
            try { middle = e.GetCurrentPoint(b).Properties.IsMiddleButtonPressed; } catch { }
            if (!middle) return;
            e.Handled = true;
            string size = b.Tag as string;
            if (string.IsNullOrEmpty(size)) return;
            SetEditingGroup(IsStaticCell(b));
            SelectSize(size);
            string cur = _images.TryGetValue(size, out var cv) ? (cv ?? "") : "";
            if (string.IsNullOrEmpty(cur) || !File.Exists(cur) || Placeholder.IsFile(cur))
            {
                SetStatus(SizeName(size) + " 还没有图");
                return;
            }
            _editSeq++;
            SnapshotImagesForUndo();
            SetUndoEnabled(true);
            _images[size] = "";
            ClearOne(size);
            bool groupEmpty = true;
            foreach (var kv in _images)
                if (!string.IsNullOrEmpty(kv.Value) && !Placeholder.IsFile(kv.Value)) { groupEmpty = false; break; }
            if (groupEmpty)
            {
                bool solid = ApplySolidBackgrounds();
                if (!solid)
                {
                    string bsq, bwd;
                    if (AppIcon.WriteBlank(TileDir(), out bsq, out bwd))
                    {
                        foreach (string k in new[] { "large", "medium", "small" })
                        {
                            _images[k] = bsq;
                            SetImageControl(k, bsq);
                        }
                        _images["wide"] = bwd;
                        SetImageControl("wide", bwd);
                    }
                }
            }
            if (!SaveTile()) return;
            HighlightSelection();
            PushTileBg(false);
            TileCleaner.RequestTileFilesCleanup(App.SelectedTileId);
        }
        private static bool IsStaticCell(Border b)
        {
            if (b == null) return false;
            string n = b.Name ?? "";
            return n.StartsWith("SCell", StringComparison.Ordinal);
        }
        private static double AspectOf(string size)
        {
            return size == "wide" ? 310.0 / 150.0 : 1.0;
        }
        private static string PixelText(string size)
        {
            switch (size)
            {
                case "large": return "310×310";
                case "wide": return "310×150";
                case "medium": return "150×150";
                case "small": return "71×71";
                default: return "";
            }
        }
        private Border _dropCell;
        private static Windows.UI.Color HomeAccent()
        {
            try
            {
                var c = new Windows.UI.ViewManagement.UISettings()
                    .GetColorValue(Windows.UI.ViewManagement.UIColorType.Accent);
                return Windows.UI.Color.FromArgb(255, c.R, c.G, c.B);
            }
            catch { return Microsoft.UI.Colors.DodgerBlue; }
        }
        private void OnCellDragOver(object sender, DragEventArgs e)
        {
            var cell = sender as Border;
            bool ok = e.DataView.Contains(
                Windows.ApplicationModel.DataTransfer.StandardDataFormats.StorageItems);
            e.AcceptedOperation = ok
                ? Windows.ApplicationModel.DataTransfer.DataPackageOperation.Copy
                : Windows.ApplicationModel.DataTransfer.DataPackageOperation.None;
            if (ok && cell != null)
            {
                if (_dropCell != null && !ReferenceEquals(_dropCell, cell))
                {
                    _dropCell.Opacity = 1.0;
                }
                _dropCell = cell;
                cell.BorderBrush = new SolidColorBrush(HomeAccent());
                cell.BorderThickness = new Thickness(3);
                cell.Opacity = 0.7;
            }
            e.Handled = true;
        }
        private void OnCellDragLeave(object sender, DragEventArgs e)
        {
            var cell = sender as Border;
            if (cell != null && ReferenceEquals(cell, _dropCell))
            {
                cell.Opacity = 1.0;
                _dropCell = null;
            }
            else if (cell != null) cell.Opacity = 1.0;
            HighlightSelection();
            e.Handled = true;
        }
        private async void OnCellDrop(object sender, DragEventArgs e)
        {
            e.Handled = true;
            _dropCell = null;
            var cell = sender as Border;
            string size = cell != null ? (cell.Tag as string) : null;
            if (string.IsNullOrEmpty(size)) { HighlightSelection(); return; }
            SetEditingGroup(IsStaticCell(cell));
            try
            {
                if (!e.DataView.Contains(
                        Windows.ApplicationModel.DataTransfer.StandardDataFormats.StorageItems))
                {
                    HighlightSelection();
                    return;
                }
                var items = await e.DataView.GetStorageItemsAsync();
                var imgs = new System.Collections.Generic.List<string>();
                foreach (var it in items)
                {
                    var f = it as Windows.Storage.StorageFile;
                    if (f == null || !IsImageFile(f.Path)) continue;
                    imgs.Add(f.Path);
                }
                if (imgs.Count > 0)
                {
                    SelectSize(size);
                    await ImportManyToSlideshow(imgs, size);
                    return;
                }
                SetStatus("没有可用的图片文件");
                HighlightSelection();
            }
            catch (Exception ex)
            {
                SetStatus("拖放失败：" + ex.Message);
                HighlightSelection();
            }
        }
        private async void OnCellDoubleTapped(object sender, DoubleTappedRoutedEventArgs e)
        {
            e.Handled = true;
            var cell = sender as Border;
            string size = cell != null ? (cell.Tag as string) : null;
            if (string.IsNullOrEmpty(size)) return;
            SetEditingGroup(IsStaticCell(cell));
            SelectSize(size);
            string cur = _images[size];
            if (string.IsNullOrEmpty(cur) || !File.Exists(cur))
            {
                SetStatus(SizeName(size) + " 还没有图");
                return;
            }
            await ShowCrop(cur, "微调 " + SizeName(size) + "" + PixelText(size) + "",
                           TunePath(size), false, AspectOf(size));
        }
        private void SelectSize(string size)
        {
            if (string.IsNullOrEmpty(size)) return;
            _selected = size;
            _iconRatio = _ratioOf[size];
            _iconBg = _bgOf[size] ?? "";
            UpdateIconUi();
            HighlightSelection();
            SaveHomeMemory();
        }
        private bool MemoryStatic()
        {
            try
            {
                int id = App.SelectedTileId;
                if (id > 0)
                {
                    try { return !SlideEngine.LiveTileOn(id); } catch { }
                }
                var s = SettingsStore.Load();
                if (!s.HomeMemoryUsed) return true;
                return s.HomeLastStatic;
            }
            catch { return true; }
        }
        private void RestoreHomeMemory()
        {
            try
            {
                var s = SettingsStore.Load();
                if (!s.HomeMemoryUsed) return;
                if (s.HomeLastTileId > 0) App.SelectedTileId = s.HomeLastTileId;
                if (!string.IsNullOrEmpty(s.HomeLastSize)
                    && (s.HomeLastSize == "large" || s.HomeLastSize == "wide"
                        || s.HomeLastSize == "medium" || s.HomeLastSize == "small"))
                    _selected = s.HomeLastSize;
            }
            catch { }
        }
        private void SaveHomeMemory()
        {
            try
            {
                var s = SettingsStore.Load();
                if (App.SelectedTileId > 0) s.HomeLastTileId = App.SelectedTileId;
                if (!string.IsNullOrEmpty(_selected)) s.HomeLastSize = _selected;
                s.HomeLastStatic = _editingStatic;
                s.HomeMemoryUsed = true;
                SettingsStore.Save(s);
            }
            catch { }
        }
        private void HighlightSelection()
        {
            if (CellLarge == null) return;
            var sel = new SolidColorBrush(HomeAccent());
            var idle = new SolidColorBrush(Windows.UI.Color.FromArgb(0x33, 0, 0, 0));
            CellLarge.BorderBrush = !_editingStatic && _selected == "large" ? sel : idle;
            CellWide.BorderBrush = !_editingStatic && _selected == "wide" ? sel : idle;
            CellMedium.BorderBrush = !_editingStatic && _selected == "medium" ? sel : idle;
            CellSmall.BorderBrush = !_editingStatic && _selected == "small" ? sel : idle;
            SCellLarge.BorderBrush = _editingStatic && _selected == "large" ? sel : idle;
            SCellWide.BorderBrush = _editingStatic && _selected == "wide" ? sel : idle;
            SCellMedium.BorderBrush = _editingStatic && _selected == "medium" ? sel : idle;
            SCellSmall.BorderBrush = _editingStatic && _selected == "small" ? sel : idle;
            foreach (var b in new[] { CellLarge, CellWide, CellMedium, CellSmall,
                                      SCellLarge, SCellWide, SCellMedium, SCellSmall })
            {
                b.BorderThickness = new Thickness(2);
                b.Opacity = 1.0;
            }
        }
        private static string SizeName(string key)
        {
            switch (key)
            {
                case "large": return "大磁贴";
                case "wide": return "宽磁贴";
                case "medium": return "中磁贴";
                case "small": return "小磁贴";
                default: return key;
            }
        }
        private void FillTileCombo(StudioConfig cfg)
        {
            if (CmbTile == null) return;
            bool wasLoading0 = _loading;
            _loading = true;
            try
            {
            CmbTile.Items.Clear();
            foreach (var t in cfg.Tiles)
                CmbTile.Items.Add(new ComboBoxItem { Content = StudioStore.ShowName(t), Tag = t.Id });
            if (CmbTile.Items.Count == 0)
                CmbTile.Items.Add(new ComboBoxItem { Content = "还没有磁贴", Tag = 1 });
            bool hasTiles = cfg.Tiles.Count > 0;
            int idx = 0;
            for (int i = 0; i < CmbTile.Items.Count; i++)
            {
                var it = CmbTile.Items[i] as ComboBoxItem;
                if (it != null && (int)it.Tag == App.SelectedTileId) { idx = i; break; }
            }
            if (hasTiles && CmbTile.Items.Count > 0)
            {
                var first = CmbTile.Items[idx] as ComboBoxItem;
                if (first != null) App.SelectedTileId = (int)first.Tag;
            }
            CmbTile.SelectedIndex = idx;
            }
            finally { _loading = wasLoading0; }
        }
        private void OnTileSwitched(object sender, SelectionChangedEventArgs e)
        {
            if (_loading || CmbTile == null) return;
            var it = CmbTile.SelectedItem as ComboBoxItem;
            if (it == null) return;
            App.SelectedTileId = (int)it.Tag;
            LoadTileData(StudioStore.Load());
            SyncGroupTabs();
            foreach (string sz in new[] { "large", "wide", "medium", "small" })
            { PaintCell(sz, false); PaintCell(sz, true); }
            HighlightSelection();
        }
        private void OnRenameClick(object sender, RoutedEventArgs e) { RenameCurrent(); }
        private void OnTileNameLostFocus(object sender, RoutedEventArgs e)
        {
            string cur = TxtTileName.Text.Trim();
            if (cur == _lastName) return;
            RenameCurrent();
        }
        private void RenameCurrent()
        {
            string name = TxtTileName.Text.Trim();
            if (name.Length == 0) { SetStatus("名字不能为空"); return; }
            var cfg = StudioStore.Load();
            var t = cfg.Find(App.SelectedTileId);
            if (t == null) { SetStatus("还没有磁贴"); return; }
            name = StudioStore.CleanName(name, App.SelectedTileId);
            t.Name = name;
            _lastName = name;
            TxtTileName.Text = name;
            if (!StudioStore.Save(cfg)) { SetStatus("保存失败" + SaveErrSuffix()); return; }
            FillTileCombo(StudioStore.Load());
            QueueInstall();
        }
        private bool RenameFast()
        {
            string name = TxtTileName.Text.Trim();
            if (name.Length == 0) return false;
            var cfg = StudioStore.Load();
            var t = cfg.Find(App.SelectedTileId);
            if (t == null) return false;
            name = StudioStore.CleanName(name, App.SelectedTileId);
            t.Name = name;
            _lastName = name;
            TxtTileName.Text = name;
            if (!StudioStore.Save(cfg))
            {
                SetStatus("保存失败" + SaveErrSuffix());
                return false;
            }
            FillTileCombo(StudioStore.Load());
            return true;
        }
        private void OnAddTileClick(object sender, RoutedEventArgs e)
        {
            var cfg = StudioStore.Load();
            StudioStore.Normalize(cfg);
            if (cfg.Tiles.Count == 0 && cfg.ClearedByUser) cfg.NextId = 1;
            int id = StudioStore.PickFreeId(cfg);
            if (id >= cfg.NextId) cfg.NextId = id + 1;
            var entry = new TileEntry { Id = id, Name = StudioStore.DefaultName(id) };
            cfg.Tiles.Add(entry);
            cfg.ClearedByUser = false;
            StudioStore.Normalize(cfg);
            if (!StudioStore.Save(cfg)) { SetStatus("保存失败" + SaveErrSuffix() + "，已取消添加"); return; }
            StudioStore.UnrememberDeleted(id);
            SlideEngine.MarkNewTileStatic(id);
            App.SelectedTileId = id;
            try { var ms0 = SettingsStore.Load(); ms0.HomeLastTileId = id; ms0.HomeLastStatic = true; ms0.HomeMemoryUsed = true; SettingsStore.Save(ms0); } catch { }
            LoadCurrent();
            string nm = StudioStore.ShowName(entry);
            QueueInstall();
        }
        private static string SaveErrSuffix()
        {
            string e = StudioStore.LastSaveError ?? "";
            return string.IsNullOrEmpty(e) ? "" : "：" + e;
        }
        private void QueueInstall() { PackQueue.Queue(); }
        private readonly System.Collections.Generic.List<string> _packLogLines = new System.Collections.Generic.List<string>();
        private bool _packRoundActive;
        private string RenderPackLines()
        {
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < _packLogLines.Count; i++)
            {
                if (i > 0) sb.AppendLine();
                bool fail = _packLogLines[i].Contains("失败") || _packLogLines[i].Contains("✘");
                sb.Append(fail ? "✘ " : "✔ ");
                sb.Append(_packLogLines[i]);
            }
            return sb.ToString();
        }
        private void ShowLogTail(string tail)
        {
            if (TxtLog == null) return;
            try
            {
                string head = RenderPackLines();
                string t = (tail ?? "").Trim();
                string all = head.Length > 0 && t.Length > 0 ? head + "\n" + t
                           : (head.Length > 0 ? head : t);
                var lines = new List<string>();
                foreach (string raw in (all ?? "").Split('\n'))
                {
                    string ln = raw.TrimEnd('\r');
                    if (!string.IsNullOrWhiteSpace(ln)) lines.Add(ln);
                }
                int start = Math.Max(0, lines.Count - 2);
                TxtLog.Text = start >= lines.Count ? "" : string.Join("\n", lines.GetRange(start, lines.Count - start));
            }
            catch { }
        }
        private void AddPackLog(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return;
            string line = text.Trim();
            if (_packLogLines.Contains(line)) return;
            _packLogLines.Add(line);
            if (TxtLog == null) return;
            ShowLogTail("");
            try { TxtLog.Foreground = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 0x2E, 0xA0, 0x43)); } catch { }
        }
        private void BeginPackRound()
        {
            _packLogLines.Clear();
            _packRoundActive = true;
        }
        private void OnPackStatus(string msg)
        {
            if (string.IsNullOrEmpty(msg)) return;
            if (msg.Contains("失败") || msg.Contains("✘")) _lastPackError = msg;
            string clean = msg.Trim();
            int stampAt = clean.LastIndexOf("  ");
            if (stampAt > 0)
            {
                string tail2 = clean.Substring(stampAt + 2).Trim();
                if (tail2.Length == 8 && tail2[2] == ':' && tail2[5] == ':') clean = clean.Substring(0, stampAt).Trim();
            }
            bool isPackingTile = clean.StartsWith("打包中 T") || clean.StartsWith("正在打包") || (clean.Length >= 4 && clean[0] == 'T' && clean.Contains("装包中"));
            bool isPackingPlain = clean == "打包中";
            bool isDone = clean == "打包完成" || clean.Contains("容器包已更新好") || clean.Contains("容器包已卸载") || (clean.Length >= 4 && clean[0] == 'T' && clean.Contains("装包完成"));
            bool isFail = clean.Contains("失败") || clean.Contains("✘");
            if (!isPackingTile && !isPackingPlain && !isDone && !isFail) return;
            DispatcherQueue.TryEnqueue(() =>
            {
                try
                {
                    if (isPackingTile || isPackingPlain)
                    {
                        if (clean.StartsWith("正在打包") || !_packRoundActive) BeginPackRound();
                        ShowLogTail(clean);
                        return;
                    }
                    if (isFail) { _packRoundActive = false; AddPackLog(clean); return; }
                    bool _isFinal = clean == "打包完成" || clean.Contains("容器包已更新好") || clean.Contains("容器包已卸载");
                    AddPackLog(_isFinal ? "打包完成" : clean);
                    if (_isFinal) _packRoundActive = false;
                }
                catch { }
            });
        }
        private async void OnBuildClick(object sender, RoutedEventArgs e)
        {
            if (BtnBuild != null && !BtnBuild.IsEnabled) return;
            if (BtnBuild != null) BtnBuild.IsEnabled = false;
            try
            {
            var cfg = StudioStore.Load();
            if (cfg.Tiles.Count == 0) { SetStatus("还没有磁贴"); return; }
            bool ok;
            SetStatus("正在打包…");
            try { ok = await PackQueue.Request(true); }
            catch (Exception ex) { SetStatus("生成或安装失败：" + ex.Message); return; }
            try { App.FlushLogs(); } catch { }
            var cur = StudioStore.Load();
            if (!ok) SetStatus(cur.Tiles.Count == 0 ? "卸载容器包失败" : "生成或安装失败：" + _lastPackError);
            }
            finally { if (BtnBuild != null) BtnBuild.IsEnabled = true; }
        }
        private string _lastPackError = "未知原因，请看日志文件 app.log。";
        private void RefreshMigrateBanner()
        {
            try
            {
                if (SettingsStore.Load().HideMigrateBanner)
                {
                    MigrateBox.Visibility = Visibility.Collapsed;
                    return;
                }
                var cfg = StudioStore.Load();
                bool pkg = cfg.Tiles.Count == 0 ? TilePusher.IsPackageInstalled(cfg.PackageName) : TilePusher.IsTileInstalled(cfg.PackageName, cfg.Tiles[0].Id);
                int bad = 0;
                foreach (var t in cfg.Tiles)
                    foreach (string k in new[] { "large", "wide", "medium", "small" })
                    {
                        string p = t.ImageOf(k);
                        if (!string.IsNullOrEmpty(p) && !File.Exists(p)) bad++;
                    }
                if (!pkg)
                {
                    TxtMigrate.Text = "尚未安装容器包";
                    MigrateBox.Visibility = Visibility.Visible;
                    return;
                }
                if (bad > 0)
                {
                    TxtMigrate.Text = "有 " + bad + " 张图片缺失";
                    MigrateBox.Visibility = Visibility.Visible;
                    return;
                }
                MigrateBox.Visibility = Visibility.Collapsed;
            }
            catch { }
        }
        private void OnHideMigrateClick(object sender, RoutedEventArgs e)
        {
            try
            {
                var s = SettingsStore.Load();
                s.HideMigrateBanner = true;
                SettingsStore.Save(s);
            }
            catch { }
            MigrateBox.Visibility = Visibility.Collapsed;
        }
        private void LoadCurrent()
        {
            RestoreHomeMemory();
            var cfg = StudioStore.Load();
            if (StudioStore.LoadFailed)
                SetStatus(StudioStore.LoadedFromBackup
                    ? "配置文件损坏，已载入上一次有效副本；确认后会保存为新配置"
                    : "配置文件读取失败，当前修改不会被写回");
            FillTileCombo(cfg);
            LoadTileData(cfg);
        }
        private void LoadTileData(StudioConfig cfg)
        {
            try { FlushPendingCommits(); } catch { }
            _editSeq++;
            _previewGen++;
            ClearUndoImages();
            var t = cfg.Find(App.SelectedTileId);
            _editingStatic = MemoryStatic();
            _images = _editingStatic ? _staticImages : _dynImages;
            foreach (string k in new[] { "large", "wide", "medium", "small" })
            {
                _dynImages[k] = "";
                _staticImages[k] = "";
                var im = ImageOf(k);
                if (im != null) im.Source = null;
            }
            TxtTileName.Text = t != null ? (t.Name ?? "") : "";
            _lastName = t != null ? (t.Name ?? "") : "";
            if (t == null) { SyncGroupTabs(); foreach (string sz in new[] { "large", "wide", "medium", "small" }) { PaintCell(sz, false); PaintCell(sz, true); } HighlightSelection(); return; }
            foreach (string size in new[] { "large", "wide", "medium", "small" })
            {
                _dynImages[size] = t.ImageOf(size) ?? "";
                _staticImages[size] = t.StaticImageOf(size) ?? "";
            }
            SyncGroupTabs();
            foreach (string size in new[] { "large", "wide", "medium", "small" })
            {
                PaintCell(size, false);
                PaintCell(size, true);
            }
            _targetArgs = t.Args ?? "";
            _targetWorkDir = t.WorkDir ?? "";
            _appliedTarget = t.Command ?? "";
            TxtCommand.Text = JoinCommand(t);
            bool wasLoadingElev = _loading;
            _loading = true;
            try { ChkElevate.IsChecked = t.Elevate; }
            finally { _loading = wasLoadingElev; }
            _iconSrc = t.IconSrc ?? "";
            foreach (string k in new[] { "large", "wide", "medium", "small" })
            {
                _ratioOf[k] = t.RatioOf(k);
                _bgOf[k] = t.BgOf(k) ?? "";
            }
            _iconRatio = _ratioOf[_selected];
            _iconBg = _bgOf[_selected];
            UpdateIconUi();
            HighlightSelection();
            RefreshShowNamePreview();
        }
        private void OnElevateChanged(object sender, RoutedEventArgs e)
        {
            if (_loading) return;
            var cfg = StudioStore.Load();
            var t = cfg.Find(App.SelectedTileId);
            if (t != null)
            {
                bool want = ChkElevate.IsChecked == true;
                t.Elevate = want;
                if (!StudioStore.Save(cfg))
                {
                    bool wasLoadingEl = _loading;
                _loading = true;
                    try { ChkElevate.IsChecked = !want; }
                    finally { _loading = wasLoadingEl; }
                    SetStatus("保存失败：管理员运行选项没有写入配置");
                    return;
                }
                QueueInstall();
            }
        }
        private static string JoinCommand(TileEntry t)
        {
            if (t == null) return "";
            return ComposeCommand(t.Command ?? "", t.Args ?? "");
        }
        private static string ComposeCommand(string file, string args)
        {
            string f = (file ?? "").Trim();
            string a = (args ?? "").Trim();
            if (f.IndexOf(' ') >= 0 && !(f.StartsWith("\"") && f.EndsWith("\""))) f = "\"" + f + "\"";
            return a.Length == 0 ? f : f + " " + a;
        }
        private static string PickAlive(string p)
        {
            if (string.IsNullOrEmpty(p)) return "";
            try { return File.Exists(p) ? p : ""; } catch { return ""; }
        }
        private void SyncGroupTabs()
        {
            if (TabStatic != null) TabStatic.Visibility = Visibility.Visible;
            if (TabDynamic != null) TabDynamic.Visibility = Visibility.Visible;
            if (StaticGroup != null) StaticGroup.Visibility = _editingStatic ? Visibility.Visible : Visibility.Collapsed;
            if (DynGroup != null) DynGroup.Visibility = _editingStatic ? Visibility.Collapsed : Visibility.Visible;
            StyleGroupTab(TabStatic, _editingStatic);
            StyleGroupTab(TabDynamic, !_editingStatic);
        }
        private void StyleGroupTab(Microsoft.UI.Xaml.Controls.Button btn, bool on)
        {
            if (btn == null) return;
            try
            {
                btn.Background = new SolidColorBrush(on ? Windows.UI.Color.FromArgb(255, 232, 62, 140) : Windows.UI.Color.FromArgb(38, 128, 128, 128));
                btn.Foreground = new SolidColorBrush(on ? Windows.UI.Color.FromArgb(255, 255, 255, 255) : Windows.UI.Color.FromArgb(210, 255, 255, 255));
                btn.BorderBrush = new SolidColorBrush(on ? Windows.UI.Color.FromArgb(255, 232, 62, 140) : Windows.UI.Color.FromArgb(70, 128, 128, 128));
            }
            catch { }
        }
        private void OnGroupTabClick(object sender, RoutedEventArgs e)
        {
            bool wantStatic = ReferenceEquals(sender, TabStatic);
            if (wantStatic == _editingStatic) return;
            SetEditingGroup(wantStatic);
        }
        private void SetEditingGroup(bool wantStatic)
        {
            if (wantStatic == _editingStatic) return;
            try { _iconTimer.Stop(); } catch { }
            if (_pendingCommits.Count > 0)
            {
                foreach (var c in _pendingCommits) if (c != null) c.Flushed = true;
                try { var _dq = DispatcherQueue; if (_dq != null) _dq.TryEnqueue(delegate { try { CommitIconStyle(); } catch { } }); } catch { }
            }
            _editSeq++;
            _editingStatic = wantStatic;
            _images = wantStatic ? _staticImages : _dynImages;
            SyncGroupTabs();
            foreach (string sz in new[] { "large", "wide", "medium", "small" })
            { PaintCell(sz, false); PaintCell(sz, true); }
            HighlightSelection();
            RefreshShowNamePreview();
            SaveHomeMemory();
        }
        private void ClearOne(string size)
        {
            ClearOne(size, _editingStatic);
        }
        private void ClearOne(string size, bool isStatic)
        {
            var img = ImageOf(size, isStatic);
            if (img != null) img.Source = null;
        }
        private bool IsCurrentTile(int id, string uid)
        {
            try
            {
                if (App.SelectedTileId != id) return false;
                if (string.IsNullOrEmpty(uid)) return true;
                var t = StudioStore.Load().Find(id);
                return t != null && (t.Uid ?? "") == uid;
            }
            catch { return false; }
        }
        private bool SaveTile(int tileId = 0, string tileUid = null)
        {
            bool explicitTile = tileId > 0;
            int id = explicitTile ? tileId : App.SelectedTileId;
            var cfg = StudioStore.Load();
            var t = cfg.Find(id);
            if (t == null)
            {
                if (explicitTile) return false;
                if (cfg.ClearedByUser || cfg.Tiles.Count == 0) return false;
                t = new TileEntry { Id = id, Name = StudioStore.DefaultName(id) };
                cfg.Tiles.Add(t);
            }
            else if (explicitTile && !string.IsNullOrEmpty(tileUid) && (t.Uid ?? "") != tileUid)
                return false;
            if (explicitTile && !IsCurrentTile(id, tileUid))
            {
                if (!StudioStore.Save(cfg)) { SetStatus("保存失败" + SaveErrSuffix()); return false; }
                return true;
            }
            foreach (var kv in _dynImages) t.SetImage(kv.Key, kv.Value);
            foreach (var kv in _staticImages) t.SetStaticImage(kv.Key, kv.Value);
            string rawCmd = TxtCommand.Text.Trim();
            string cmdFile, cmdArgs;
            StudioPack.SplitCommand(rawCmd, out cmdFile, out cmdArgs);
            if (cmdFile.Length == 0) { cmdFile = rawCmd; cmdArgs = ""; }
            bool sameTarget = _appliedTarget.Length > 0 && string.Equals(cmdFile, _appliedTarget, StringComparison.OrdinalIgnoreCase);
            if (sameTarget)
            {
                t.Command = cmdFile;
                t.Args = cmdArgs;
                _targetArgs = cmdArgs;
                t.WorkDir = _targetWorkDir;
            }
            else
            {
                _appliedTarget = cmdFile;
                _targetArgs = cmdArgs;
                _targetWorkDir = "";
                t.Command = cmdFile;
                t.Args = cmdArgs;
                t.WorkDir = "";
            }
            bool isDir2 = false;
            try { isDir2 = cmdFile.Length > 0 && Directory.Exists(cmdFile); } catch { }
            t.IsUrl = !isDir2 && StudioPack.LooksLikeUrl(cmdFile);
            t.Elevate = ChkElevate.IsChecked == true;
            foreach (string k in new[] { "large", "wide", "medium", "small" }) t.SetRatio(k, _ratioOf[k]);
            t.IconRatio = 0;
            foreach (string k in new[] { "large", "wide", "medium", "small" }) t.SetBg(k, _bgOf[k]);
            t.IconBg = "";
            t.IconSrc = _iconSrc ?? "";
            if (!StudioStore.Save(cfg))
            {
                SetStatus("保存失败" + SaveErrSuffix());
                return false;
            }
            try { TileCleaner.RequestTileFilesCleanup(t.Id); } catch { }
            return true;
        }
        private string BgMode
        {
            get
            {
                string combo = BgModeFromCombo();
                if (combo == "custom" || combo == "auto") return combo;
                if (_iconBg.Equals("auto", StringComparison.OrdinalIgnoreCase)) return "auto";
                if (!string.IsNullOrEmpty(_iconBg)) return "custom";
                return "default";
            }
        }
        private double EffectiveDefaultRatio()
        {
            return _selected == "wide" ? AppIcon.DefaultWideRatio : AppIcon.DefaultSquareRatio;
        }
        private void UpdateIconUi()
        {
            if (TxtIconRatio == null || CmbIconBg == null) return;
            TxtIconRatio.Text = _iconRatio <= 0
                ? Math.Round(EffectiveDefaultRatio() * 100) + "%"
                : Math.Round(_iconRatio * 100) + "%";
            string mode = BgMode;
            _iconLoading = true;
            var cur = CmbIconBg.SelectedItem as ComboBoxItem;
            if (cur == null || (cur.Tag as string) != mode)
            {
                foreach (object o in CmbIconBg.Items)
                {
                    var it = o as ComboBoxItem;
                    if (it != null && (it.Tag as string) == mode) { CmbIconBg.SelectedItem = it; break; }
                }
            }
            _iconLoading = false;
            BtnIconBg.Visibility = Visibility.Visible;
            BtnIconBg.Opacity = 1.0;
            string label = (mode == "custom" && !string.IsNullOrEmpty(_iconBg))
                ? _iconBg.ToUpperInvariant()
                : "选择颜色";
            var txt = new TextBlock { Text = label, FontSize = 13, VerticalAlignment = VerticalAlignment.Center };
            BtnIconBg.Content = txt;
            BtnIconBg.IsEnabled = mode == "custom";
            try
            {
                bool grey = mode != "custom";
                txt.Foreground = new Microsoft.UI.Xaml.Media.SolidColorBrush(grey
                    ? Windows.UI.Color.FromArgb(200, 0x8A, 0x8A, 0x8A)
                    : Windows.UI.Color.FromArgb(255, 0xFF, 0xFF, 0xFF));
                BtnIconBg.Foreground = txt.Foreground;
            }
            catch { }
        }
        private void OnIconBgModeChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_iconLoading || _loading) return;
            string mode = BgModeFromCombo();
            string val;
            if (mode == "default") val = "";
            else if (mode == "auto") val = "auto";
            else val = (string.IsNullOrEmpty(_iconBg) || _iconBg.Equals("auto", StringComparison.OrdinalIgnoreCase))
                    ? "" : _iconBg;
            SetIconBg(val);
            UpdateIconUi();
            RegenAutoIcon(false);
            QueueCommit();
        }
        private void SetIconBg(string bg)
        {
            bg = bg ?? "";
            if (_syncFour)
            {
                foreach (string k in new[] { "large", "wide", "medium", "small" }) _bgOf[k] = bg;
            }
            else
            {
                _bgOf[_selected] = bg;
            }
            _iconBg = bg;
        }
        private string BgModeFromCombo()
        {
            var it = CmbIconBg != null ? CmbIconBg.SelectedItem as ComboBoxItem : null;
            return it != null ? (it.Tag as string ?? "default") : "default";
        }
        private void OnSyncFourToggled(object sender, RoutedEventArgs e)
        {
            if (_selfSetSyncFour) return;
            _syncFour = BtnSyncFour.IsChecked == true;
            StyleSyncFourButton();
            var st = SettingsStore.Load();
            if (st.SyncIconRatio != _syncFour)
            {
                st.SyncIconRatio = _syncFour;
                SettingsStore.Save(st);
            }
            SetStatus(_syncFour
                ? "已切换为「同步四档」：选图/比例/底色/清除/导入程序会同时改四档"
                : "已切换为「只改一档」：只改当前选中的那一档");
        }
        private void StyleSyncFourButton()
        {
            if (BtnSyncFour == null) return;
            bool on = _syncFour;
            _selfSetSyncFour = true;
            try { BtnSyncFour.IsChecked = on; }
            finally { _selfSetSyncFour = false; }
            BtnSyncFour.Content = on ? "同步四档" : "只改一档";
            BtnSyncFour.Background = new SolidColorBrush(on
                ? Windows.UI.Color.FromArgb(255, 232, 62, 140)
                : Windows.UI.Color.FromArgb(38, 128, 128, 128));
            BtnSyncFour.Foreground = new SolidColorBrush(on
                ? Windows.UI.Color.FromArgb(255, 255, 255, 255)
                : Windows.UI.Color.FromArgb(210, 255, 255, 255));
            BtnSyncFour.BorderBrush = new SolidColorBrush(on
                ? Windows.UI.Color.FromArgb(255, 232, 62, 140)
                : Windows.UI.Color.FromArgb(70, 128, 128, 128));
        }
        private void QueueCommit()
        {
            var cfg = StudioStore.Load();
            var t = cfg.Find(App.SelectedTileId);
            if (t == null) return;
            var ctx = new IconCommit
            {
                Id = t.Id,
                Uid = t.Uid ?? "",
                EditingStatic = _editingStatic,
                SyncFour = _syncFour,
                Selected = _selected,
                Src = IconSourceOf(),
                AutoIcon = HasAutoIcon(),
                RealImage = HasRealImage(),
                SolidBlock = HasSolidBlock(),
                UserPickedStatic = HasUserPickedStaticImage()
            };
            for (int i = 0; i < IconSizes.Length; i++)
            {
                ctx.Ratio[i] = _ratioOf[IconSizes[i]];
                ctx.Bg[i] = _bgOf[IconSizes[i]] ?? "";
            }
            ctx.EditSeq = _editSeq;
            int idx = _pendingCommits.FindIndex(delegate (IconCommit c)
            {
                return c != null && c.Id == ctx.Id && (c.Uid ?? "") == (ctx.Uid ?? "") && c.EditingStatic == ctx.EditingStatic;
            });
            if (idx >= 0) _pendingCommits[idx] = ctx;
            else _pendingCommits.Add(ctx);
            _iconTimer.Stop();
            _iconTimer.Start();
        }
        private void FlushPendingCommits()
        {
            try { _iconTimer.Stop(); } catch { }
            if (_pendingCommits.Count == 0) return;
            foreach (var c in _pendingCommits) if (c != null) c.Flushed = true;
            CommitIconStyle();
        }
        private string TileDirOf(int id)
        {
            string d = Path.Combine(StudioStore.DataDir, "tiles", "T" + id);
            Directory.CreateDirectory(d);
            return d;
        }
        private static bool HasUserPickedIn(TileEntry t, bool isStatic)
        {
            if (t == null) return true;
            foreach (string k in IconSizes)
            {
                string p = isStatic ? t.StaticImageOf(k) : t.ImageOf(k);
                if (IsUserPickedPath(p)) return true;
            }
            return false;
        }
        private static bool IsUserPickedPath(string path)
        {
            if (string.IsNullOrEmpty(path)) return false;
            if (Placeholder.IsFile(path)) return false;
            if (AppIcon.IsSolidPath(path)) return false;
            try
            {
                if (Path.GetFileName(path).StartsWith("appicon_", StringComparison.OrdinalIgnoreCase))
                    return false;
                return File.Exists(path);
            }
            catch { return false; }
        }
        private string CurrentUid()
        {
            try
            {
                var t = StudioStore.Load().Find(App.SelectedTileId);
                return t != null ? (t.Uid ?? "") : "";
            }
            catch { return ""; }
        }
        private bool _commitBusy;
        private bool _commitPending;
        private async void CommitIconStyle()
        {
            if (_commitBusy)
            {
                _commitPending = true;
                return;
            }
            _commitBusy = true;
            try { await CommitIconStyleCore(); }
            catch { }
            finally { _commitBusy = false; }
            if (_commitPending || _pendingCommits.Count > 0)
            {
                _commitPending = false;
                CommitIconStyle();
            }
        }
        private async Task CommitIconStyleCore()
        {
            var batch = new List<IconCommit>(_pendingCommits);
            _pendingCommits.Clear();
            foreach (var ctx in batch)
            {
                try { await CommitOneIconStyleAsync(ctx); }
                catch { }
            }
        }
        private async Task CommitOneIconStyleAsync(IconCommit ctx)
        {
            if (ctx == null) return;
            string[] got = new string[5];
            bool made = false;
            string dir = TileDirOf(ctx.Id);
            int sel = Array.IndexOf(IconSizes, ctx.Selected);
            if (sel < 0) sel = 0;
            if (ctx.AutoIcon && !string.IsNullOrEmpty(ctx.Src))
            {
                double rl = ctx.Ratio[0], rw = ctx.Ratio[1], rm = ctx.Ratio[2], rs = ctx.Ratio[3];
                string bl = ctx.Bg[0], bw = ctx.Bg[1], bm = ctx.Bg[2], bs = ctx.Bg[3];
                string only = ctx.SyncFour ? "" : ctx.Selected;
                got = await Task.Run(delegate
                {
                    string l, w, m, s;
                    bool ok2 = AppIcon.GeneratePerSize(ctx.Src, dir, rl, rw, rm, rs,
                        out l, out w, out m, out s, bl, bw, bm, bs, only);
                    return new[] { ok2 ? "1" : "", l, w, m, s };
                });
                made = got[0] == "1";
                if (!made) { got = new string[5]; ctx.AutoIcon = false; }
            }
            else if (!ctx.RealImage && !string.IsNullOrEmpty(ctx.Bg[sel]))
            {
                string bg = ctx.Bg[sel];
                string[] g = await Task.Run(delegate
                {
                    string sq, wd;
                    bool ok2 = AppIcon.WriteSolid(dir, bg, ctx.Src, out sq, out wd);
                    return new[] { ok2 ? "1" : "", sq, wd };
                });
                made = g[0] == "1";
                if (made) got = new[] { "1", g[1], g[2], g[1], g[1] };
            }
            else if (!ctx.RealImage && ctx.SolidBlock)
            {
                string[] g = await Task.Run(delegate
                {
                    string sq, wd;
                    bool ok2 = AppIcon.WriteBlank(dir, out sq, out wd);
                    return new[] { ok2 ? "1" : "", sq, wd };
                });
                made = g[0] == "1";
                if (made) got = new[] { "1", g[1], g[2], g[1], g[1] };
            }
            if (!ctx.Flushed && ctx.EditSeq != _editSeq) return;
            var cfg = StudioStore.Load();
            var tile = cfg.Find(ctx.Id);
            if (tile == null || (tile.Uid ?? "") != ctx.Uid)
            {
                if (!made && ctx.RealImage) SetStatus("自定义图片不支持底色和大小调整");
                return;
            }
            for (int i = 0; i < IconSizes.Length; i++)
            {
                if (!ctx.SyncFour && i != sel) continue;
                tile.SetRatio(IconSizes[i], ctx.Ratio[i]);
                tile.SetBg(IconSizes[i], ctx.Bg[i]);
            }
            tile.IconRatio = 0;
            tile.IconBg = "";
            if (made)
            {
                for (int i = 0; i < IconSizes.Length; i++)
                {
                    if (!ctx.SyncFour && i != sel) continue;
                    string np = got[i + 1];
                    if (string.IsNullOrEmpty(np)) continue;
                    if (ctx.EditingStatic) tile.SetStaticImage(IconSizes[i], np);
                    else tile.SetImage(IconSizes[i], np);
                }
            }
            if (!StudioStore.Save(cfg))
            {
                SetStatus("保存失败" + SaveErrSuffix());
                return;
            }
            bool sameTile = _alive && App.SelectedTileId == ctx.Id && CurrentUid() == ctx.Uid;
            if (sameTile && made)
            {
                for (int i = 0; i < IconSizes.Length; i++)
                {
                    if (!ctx.SyncFour && i != sel) continue;
                    string np = got[i + 1];
                    if (string.IsNullOrEmpty(np)) continue;
                    if (ctx.EditingStatic)
                    {
                        _staticImages[IconSizes[i]] = np;
                        SetImageControl(IconSizes[i], np, true);
                    }
                    else
                    {
                        _dynImages[IconSizes[i]] = np;
                        SetImageControl(IconSizes[i], np, false);
                    }
                }
                HighlightSelection();
            }
            if (sameTile) PushTileCapturedBg(ctx.Id, ctx.Uid, ctx.EditingStatic, false);
            else if (made) QueueInstall();
            if (!made && ctx.RealImage)
            {
                SetStatus("自定义图片不支持底色和大小调整");
                return;
            }
            string slot = ctx.SyncFour ? "四档同步" : SizeName(ctx.Selected);
        }
        private void ApplyAll(string sq, string wd)
        {
            if (string.IsNullOrEmpty(sq)) return;
            foreach (string k in new[] { "large", "medium", "small" })
            {
                _images[k] = sq;
                SetImageControl(k, sq);
            }
            if (!string.IsNullOrEmpty(wd))
            {
                _images["wide"] = wd;
                SetImageControl("wide", wd);
            }
            HighlightSelection();
        }
        private bool HasAutoIcon()
        {
            foreach (var kv in _images)
            {
                if (string.IsNullOrEmpty(kv.Value)) continue;
                try
                {
                    if (Path.GetFileName(kv.Value).StartsWith("appicon_", StringComparison.OrdinalIgnoreCase))
                        return true;
                }
                catch { }
            }
            return false;
        }
        private bool CanScaleIcon()
        {
            string p = _images[_selected];
            if (string.IsNullOrEmpty(p)) return false;
            try
            {
                if (!Path.GetFileName(p).StartsWith("appicon_", StringComparison.OrdinalIgnoreCase)) return false;
            }
            catch { return false; }
            return !string.IsNullOrEmpty(IconSourceOf());
        }
        private void SetIconRatio(double r)
        {
            if (!CanScaleIcon())
            {
                SetStatus("自定义图片或纯色块不支持缩放");
                return;
            }
            r = Math.Max(0.25, Math.Min(1.0, r));
            r = Math.Round(r, 3);
            if (_syncFour)
            {
                foreach (string k in new[] { "large", "wide", "medium", "small" }) _ratioOf[k] = r;
            }
            else
            {
                _ratioOf[_selected] = r;
            }
            _iconRatio = r;
            UpdateIconUi();
            RegenAutoIcon(false);
            QueueCommit();
        }
        private void OnIconSmaller(object sender, RoutedEventArgs e)
        {
            SetIconRatio((_iconRatio > 0 ? _iconRatio : EffectiveDefaultRatio()) - 0.04);
        }
        private void OnIconWheel(object sender, Microsoft.UI.Xaml.Input.PointerRoutedEventArgs e)
        {
            try { var p = e.GetCurrentPoint(this); double d = p.Properties.MouseWheelDelta; SetIconRatio((_iconRatio > 0 ? _iconRatio : EffectiveDefaultRatio()) + (d > 0 ? 0.01 : -0.01)); e.Handled = true; } catch { }
        }
        private void OnIconBigger(object sender, RoutedEventArgs e)
        {
            SetIconRatio((_iconRatio > 0 ? _iconRatio : EffectiveDefaultRatio()) + 0.04);
        }
        private void OnIconReset(object sender, RoutedEventArgs e)
        {
            if (_syncFour)
            {
                foreach (string k in new[] { "large", "wide", "medium", "small" })
                {
                    _ratioOf[k] = 0;
                    _bgOf[k] = "";
                }
            }
            else
            {
                _ratioOf[_selected] = 0;
                _bgOf[_selected] = "";
            }
            _iconRatio = 0;
            _iconBg = "";
            UpdateIconUi();
            RegenAutoIcon(false);
            QueueCommit();
        }
        private void OnCellWheel(object sender, PointerRoutedEventArgs e)
        {
            var pt = e.GetCurrentPoint(this);
            var ctrl = Microsoft.UI.Input.InputKeyboardSource
                .GetKeyStateForCurrentThread(Windows.System.VirtualKey.Control);
            if ((ctrl & Windows.UI.Core.CoreVirtualKeyStates.Down) == 0) return;
            int d = pt.Properties.MouseWheelDelta;
            if (d == 0) return;
            double r = _iconRatio > 0 ? _iconRatio : EffectiveDefaultRatio();
            SetIconRatio(r + (d > 0 ? 0.03 : -0.03));
            e.Handled = true;
        }
        private void OnIconBgClick(object sender, RoutedEventArgs e)
        {
            Windows.UI.Color start;
            bool hasStart = BgMode == "custom" && !string.IsNullOrEmpty(_iconBg)
                && !_iconBg.Equals("auto", StringComparison.OrdinalIgnoreCase);
            try { start = hasStart ? ParseHexColor(_iconBg) : Microsoft.UI.Colors.Transparent; }
            catch { start = Microsoft.UI.Colors.Transparent; hasStart = false; }
            var picker = new ColorPicker
            {
                Color = start,
                IsAlphaEnabled = false,
                IsAlphaSliderVisible = false,
                IsAlphaTextInputVisible = false,
                IsColorSliderVisible = true,
                IsColorChannelTextInputVisible = true,
                IsHexInputVisible = true,
                MinWidth = 320
            };
            var previewBrush = new SolidColorBrush(start);
            bool isWideSel = _selected == "wide";
            double previewW = isWideSel ? 220 : 160;
            double previewH = isWideSel ? 106 : 160;
            double iconFrac = _iconRatio > 0.05 ? Math.Min(1.0, _iconRatio) : EffectiveDefaultRatio();
            var previewIcon = new Image
            {
                Width = Math.Round(previewH * iconFrac),
                Height = Math.Round(previewH * iconFrac),
                Stretch = Stretch.Uniform,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            var preview = new Border
            {
                Width = previewW, Height = previewH,
                CornerRadius = new CornerRadius(8),
                BorderThickness = new Thickness(1),
                BorderBrush = new SolidColorBrush(Microsoft.UI.ColorHelper.FromArgb(60, 255, 255, 255)),
                Background = previewBrush,
                HorizontalAlignment = HorizontalAlignment.Center,
                Child = previewIcon
            };
            string iconSrcForPicker = IconSourceOf();
            if (!string.IsNullOrEmpty(iconSrcForPicker))
            {
                _ = Task.Run(() => AppIcon.IconPng(iconSrcForPicker, 160)).ContinueWith(t =>
                {
                    byte[] bytes = t.Status == TaskStatus.RanToCompletion ? t.Result : null;
                    if (bytes == null || bytes.Length == 0) return;
                    DispatcherQueue.TryEnqueue(() =>
                    {
                        try
                        {
                            var bi = new BitmapImage();
                            using (var ras = new Windows.Storage.Streams.InMemoryRandomAccessStream())
                            {
                                using (var writer = new Windows.Storage.Streams.DataWriter(ras.GetOutputStreamAt(0)))
                                {
                                    writer.WriteBytes(bytes);
                                    writer.StoreAsync().GetResults();
                                    writer.DetachStream();
                                }
                                ras.Seek(0);
                                bi.SetSource(ras);
                            }
                            previewIcon.Source = bi;
                        }
                        catch { }
                    });
                });
            }
            var hexText = new TextBlock
            {
                Text = hasStart ? ToHex(start) : "未选颜色", FontSize = 12, Opacity = 0.75,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            var swatches = new StackPanel { Spacing = 6 };
            swatches.Children.Add(new TextBlock { Text = "常用", FontSize = 12, Opacity = 0.65 });
            var swRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
            string[] presets = { "#F44336", "#FF9800", "#FFEB3B", "#4CAF50",
                                 "#00BCD4", "#2196F3", "#9C27B0" };
            foreach (string hex in presets)
            {
                var c = ParseHexColor(hex);
                var chip = new Button
                {
                    Width = 28, Height = 28, MinWidth = 0, Padding = new Thickness(0),
                    CornerRadius = new CornerRadius(4),
                    Background = new SolidColorBrush(c),
                    BorderThickness = new Thickness(1),
                    BorderBrush = new SolidColorBrush(Microsoft.UI.ColorHelper.FromArgb(50, 0, 0, 0)),
                    Tag = hex
                };
                chip.Click += (s, a) =>
                {
                    var cc = ParseHexColor((string)((Button)s).Tag);
                    picker.Color = cc;
                };
                swRow.Children.Add(chip);
            }
            swatches.Children.Add(swRow);
            var right = new StackPanel { Spacing = 10, Width = 240 };
            right.Children.Add(preview);
            right.Children.Add(hexText);
            right.Children.Add(swatches);
            var body = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 16 };
            body.Children.Add(picker);
            body.Children.Add(right);
            var root = new StackPanel { Spacing = 12 };
            root.Children.Add(body);
            var flyout = new Flyout { Content = root };
            var style = new Style(typeof(FlyoutPresenter));
            style.Setters.Add(new Setter(FrameworkElement.MaxWidthProperty, 780.0));
            flyout.FlyoutPresenterStyle = style;
            picker.ColorChanged += (p, a) =>
            {
                var c = a.NewColor;
                previewBrush.Color = c;
                hexText.Text = ToHex(c);
            };
            var btns = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8,
                                        HorizontalAlignment = HorizontalAlignment.Right };
            var btnOk = new Button { Content = "确定", Style = (Style)Application.Current.Resources["AccentButtonStyle"] };
            var btnCancel = new Button { Content = "取消" };
            btns.Children.Add(btnCancel);
            btns.Children.Add(btnOk);
            root.Children.Add(btns);
            btnCancel.Click += (s, a) => flyout.Hide();
            btnOk.Click += (s, a) =>
            {
                var c = picker.Color;
                flyout.Hide();
                SetIconBg(c.A == 0 ? "" : ToHex(c));
                UpdateIconUi();
                RegenAutoIcon(false);
                QueueCommit();
            };
            flyout.ShowAt(sender as FrameworkElement);
        }
        private static string ToHex(Windows.UI.Color c)
        {
            return "#" + c.R.ToString("X2") + c.G.ToString("X2") + c.B.ToString("X2");
        }
        private static Windows.UI.Color ParseHexColor(string hex)
        {
            string s = (hex ?? "").Trim().TrimStart('#');
            if (s.Length == 8) s = s.Substring(2);
            if (s.Length != 6) return Microsoft.UI.Colors.Gray;
            return Windows.UI.Color.FromArgb(255,
                Convert.ToByte(s.Substring(0, 2), 16),
                Convert.ToByte(s.Substring(2, 2), 16),
                Convert.ToByte(s.Substring(4, 2), 16));
        }
        private string IconSourceOf()
        {
            string cmd = (TxtCommand.Text ?? "").Trim();
            if (cmd.Length == 0) return "";
            if (File.Exists(cmd) || Directory.Exists(cmd)) return cmd;
            string steamIcon = SteamIconOf(cmd);
            if (!string.IsNullOrEmpty(steamIcon)) return steamIcon;
            int q1 = cmd.IndexOf('"');
            if (q1 >= 0)
            {
                int q2 = cmd.IndexOf('"', q1 + 1);
                if (q2 > q1)
                {
                    string s = cmd.Substring(q1 + 1, q2 - q1 - 1);
                    if (File.Exists(s) || Directory.Exists(s)) return s;
                }
            }
            int sp = cmd.IndexOf(' ');
            if (sp > 0)
            {
                string s = cmd.Substring(0, sp).Trim('"');
                if (File.Exists(s) || Directory.Exists(s)) return s;
            }
            return "";
        }
        private static string SteamIconOf(string cmd)
        {
            try
            {
                if (string.IsNullOrEmpty(cmd)) return "";
                const string prefix = "steam://rungameid/";
                if (!cmd.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return "";
                string id = cmd.Substring(prefix.Length).Trim();
                int cut = id.IndexOfAny(new[] { '/', '?' });
                if (cut > 0) id = id.Substring(0, cut);
                if (id.Length == 0) return "";
                return SteamPickerDialog.FindIconImage(id);
            }
            catch { return ""; }
        }
        private void RegenAutoIcon(bool commit = true)
        {
            if (!commit) { UpdatePreviewOnly(); return; }
            CommitIconStyle();
        }
        private bool HasRealImage()
        {
            foreach (var kv in _images)
                if (!string.IsNullOrEmpty(kv.Value) && !Placeholder.IsFile(kv.Value)
                    && !AppIcon.IsSolidPath(kv.Value) && File.Exists(kv.Value)) return true;
            return false;
        }
        private bool HasSolidBlock()
        {
            foreach (var kv in _images)
                if (AppIcon.IsSolidPath(kv.Value) && File.Exists(kv.Value)) return true;
            return false;
        }
        private int _previewGen;
        private async void UpdatePreviewOnly()
        {
            string src = IconSourceOf();
            string sel = _selected;
            int startTileId = App.SelectedTileId;
            string startTileUid = CurrentUid();
            double ratio = _iconRatio;
            string bg = _iconBg;
            bool isWide = sel == "wide";
            bool autoIcon = HasAutoIcon();
            bool realImg = HasRealImage();
            bool solidBlock = HasSolidBlock();
            int gen = ++_previewGen;
            if (autoIcon && !string.IsNullOrEmpty(src))
            {
                byte[] one = await Task.Run(() => AppIcon.ComposePreviewOne(src, ratio, bg, isWide));
                if (!_alive || gen != _previewGen || sel != _selected
                    || App.SelectedTileId != startTileId || CurrentUid() != startTileUid) return;
                if (one != null) SetPreviewBytes(sel, one);
                return;
            }
            if (!realImg)
            {
                var pair = await Task.Run(() =>
                {
                    byte[] sq2, wd2;
                    bool ok2 = AppIcon.ComposeSolidPreview(bg, src, out sq2, out wd2);
                    return ok2 ? new[] { sq2, wd2 } : null;
                });
                if (!_alive || gen != _previewGen || sel != _selected
                    || App.SelectedTileId != startTileId || CurrentUid() != startTileUid) return;
                if (pair != null)
                {
                    SetPreviewBytes("large", pair[0]);
                    SetPreviewBytes("medium", pair[0]);
                    SetPreviewBytes("small", pair[0]);
                    SetPreviewBytes("wide", pair[1]);
                    return;
                }
            }
            if (solidBlock) ClearPreviewImages();
        }
        private void ClearPreviewImages()
        {
            foreach (string k in new[] { "large", "wide", "medium", "small" })
            {
                var img = ImageOf(k);
                if (img != null) img.Source = null;
            }
        }
        private void SetPreviewBytes(string size, byte[] png)
        {
            var img = ImageOf(size);
            if (img == null) return;
            var bmp = new BitmapImage { CreateOptions = BitmapCreateOptions.IgnoreImageCache };
            using (var ms = new MemoryStream(png))
            using (var ras = ms.AsRandomAccessStream()) bmp.SetSource(ras);
            img.Source = bmp;
        }
        private async void OnPickImageClick(object sender, RoutedEventArgs e)
        {
            if (System.Threading.Interlocked.Exchange(ref _cmdBusy, 1) == 1) return;
            try { await OnPickImageCore(); }
            catch (Exception ex) { SetStatus("选图失败：" + ex.Message); }
            finally { System.Threading.Interlocked.Exchange(ref _cmdBusy, 0); }
        }
        private async Task OnPickImageCore()
        {
            int capTileId = App.SelectedTileId; string capUid = CurrentUid(); string capSel = _selected;
            bool capStatic = _editingStatic;
            string path = await NativePicker.PickImageAsync();
            if (string.IsNullOrEmpty(path)) return;
            if (!_alive || !IsCurrentTile(capTileId, capUid)) { SetStatus("已切到别的磁贴，这张图没有写入。"); return; }
            if (capStatic != _editingStatic) { SetStatus("已切到别的组，这张图没有写入。"); return; }
            bool all = _syncFour;
            double ar = all ? 1.0 : AspectOf(_selected);
            if (ShouldSkipCrop(path, ar))
            {
                await ImportDirect(path, ar, all);
                return;
            }
            await ShowCrop(path,
                           all ? "调整取景（大 / 中 / 小 / 宽 共用）" : "调整取景 " + SizeName(_selected) + " " + PixelText(_selected),
                           all ? BasePath() : TunePath(_selected), all, ar);
        }
        private static bool ShouldSkipCrop(string srcPath, double aspect)
        {
            if (SettingsStore.Load().SkipCropAlways) return true;
            return CropDialog.AspectMatches(srcPath, aspect);
        }
        private async Task ImportManyToSlideshow(List<string> paths, string size)
        {
            if (paths == null || paths.Count == 0) return;
            if (paths.Count == 1)
            {
                bool all = _syncFour;
                double ar = all ? 1.0 : AspectOf(size);
                if (ShouldSkipCrop(paths[0], ar)) await ImportDirect(paths[0], ar, all);
                else await ShowCrop(paths[0], all ? "调整取景（大 / 中 / 小 / 宽 共用）" : "调整 " + SizeName(size) + " " + PixelText(size), all ? BasePath() : TunePath(size), all, ar);
                return;
            }
            if (_editingStatic)
            {
                SetStatus("静态组一次只能放一张，已用第一张，其余 " + (paths.Count - 1) + " 张请到轮播页加入");
                bool all0 = _syncFour;
                double ar0 = all0 ? 1.0 : AspectOf(size);
                if (ShouldSkipCrop(paths[0], ar0)) await ImportDirect(paths[0], ar0, all0);
                else await ShowCrop(paths[0], all0 ? "调整取景（大 / 中 / 小 / 宽 共用）" : "调整 " + SizeName(size) + " " + PixelText(size), all0 ? BasePath() : TunePath(size), all0, ar0);
                return;
            }
            int id = App.SelectedTileId;
            var c = SlideEngine.Load();
            if (SlideEngine.LoadFailed && !SlideEngine.LoadedFromBackup)
            {
                SetStatus("幻灯片配置读取失败，不能批量导入");
                return;
            }
            string kind = TilePicSet.GroupOf(size);
            var set = c.PicsOf(id);
            set.Ensure();
            var list = set.Of(kind);
            int added = 0, existed = 0;
            foreach (string p in paths)
            {
                string g = ImageGallery.ImportFile(p);
                if (string.IsNullOrEmpty(g) || !File.Exists(g)) continue;
                if (list.Contains(g)) { existed++; continue; }
                list.Add(g);
                added++;
            }
            if (added == 0)
            {
                SetStatus("这 " + paths.Count + " 张都已在轮播集里（已有 " + existed + " 张）");
                return;
            }
            bool stillThere = false;
            try { foreach (var t0 in StudioStore.Load().Tiles) if (t0.Id == id) { stillThere = true; break; } } catch { }
            if (!stillThere) { SetStatus("这块磁贴已不存在，图片没有写入轮播集"); return; }
            bool savedOk = SlideEngine.UpdateConfig(cfg =>
            {
                var s2 = cfg.PicsOf(id); s2.Ensure();
                var list2 = s2.Of(kind);
                var cur = new System.Collections.Generic.HashSet<string>(list);
                foreach (var g in cur) if (!list2.Contains(g)) list2.Add(g);
                return true;
            });
            if (!savedOk)
            {
                SetStatus("保存幻灯片配置失败，未应用这次导入");
                return;
            }
            SlideEngine.RefreshRuntime();
        }
        private async Task ImportDirect(string srcPath, double aspect, bool applyAll)
        {
            int tileId = App.SelectedTileId;
            string tileUid = CurrentUid();
            bool editingStatic = _editingStatic;
            string sel = _selected;
            _editSeq++;
            string dir = TileDirOf(tileId);
            string outPath = applyAll
                ? Path.Combine(dir, "base_" + Stamp() + ".png")
                : Path.Combine(dir, "tune_" + (editingStatic ? "s_" : "") + sel + "_" + Stamp() + ".png");
            string err = null;
            await Task.Run(delegate
            {
                try { CropDialog.CropDirect(srcPath, outPath, aspect); }
                catch (Exception ex) { err = ex.Message; }
            });
            if (err != null)
            {
                SetStatus("这张图裁不了：" + err);
                return;
            }
            string[] keys = { "large", "wide", "medium", "small" };
            bool sameTile = _alive && IsCurrentTile(tileId, tileUid);
            if (sameTile)
            {
                var imgs = editingStatic ? _staticImages : _dynImages;
                for (int i = 0; i < 4; i++)
                {
                    if (!applyAll && keys[i] != sel) continue;
                    imgs[keys[i]] = outPath;
                    SetImageControl(keys[i], outPath, editingStatic);
                }
            }
            else
            {
                try
                {
                    var cfg = StudioStore.Load();
                    var t = cfg.Find(tileId);
                    if (t != null && (string.IsNullOrEmpty(tileUid) || (t.Uid ?? "") == tileUid))
                    {
                        for (int i = 0; i < 4; i++)
                        {
                            if (!applyAll && keys[i] != sel) continue;
                            if (editingStatic) t.SetStaticImage(keys[i], outPath);
                            else t.SetImage(keys[i], outPath);
                        }
                    }
                    StudioStore.Save(cfg);
                }
                catch { }
            }
            if (!SaveTile(tileId, tileUid)) return;
            if (sameTile) HighlightSelection();
            PushTileCapturedBg(tileId, tileUid, editingStatic, false);
        }
        private async void OnTuneClick(object sender, RoutedEventArgs e)
        {
            string cur = _images[_selected];
            if (string.IsNullOrEmpty(cur) || !File.Exists(cur))
            {
                SetStatus("这一档还没有图");
                return;
            }
            await ShowCrop(cur, "微调 " + SizeName(_selected) + "（" + PixelText(_selected) + "）",
                           TunePath(_selected), false, AspectOf(_selected));
        }
        private string TileDir()
        {
            string d = Path.Combine(StudioStore.DataDir, "tiles", "T" + App.SelectedTileId);
            Directory.CreateDirectory(d);
            return d;
        }
        private static string Stamp() { return DateTime.Now.ToString("yyyyMMdd_HHmmss_fff"); }
        private string BasePath() { return Path.Combine(TileDir(), "base_" + Stamp() + ".png"); }
        private string TunePath(string size)
        {
            string tag = _editingStatic ? "s_" : "";
            return Path.Combine(TileDir(), "tune_" + tag + size + "_" + Stamp() + ".png");
        }
        private async Task ShowCrop(string src, string title, string outPath, bool applyAll,
                                    double aspect = 1.0)
        {
            int capTileId = App.SelectedTileId; string capUid = CurrentUid(); string capSel = _selected;
            bool capStatic = _editingStatic;
            var d = new CropDialog(src, outPath, title, aspect);
            d.XamlRoot = this.XamlRoot;
            var r = await d.ShowAsync();
            if (r != ContentDialogResult.Primary || !File.Exists(outPath)) return;
            if (!_alive || !IsCurrentTile(capTileId, capUid)) { SetStatus("已切到别的磁贴，这张栽图没有写入。"); return; }
            _editSeq++;
            var capImgs = capStatic ? _staticImages : _dynImages;
            if (applyAll)
            {
                foreach (string k in new[] { "large", "wide", "medium", "small" })
                {
                    capImgs[k] = outPath;
                    SetImageControl(k, outPath, capStatic);
                }
            }
            else
            {
                capImgs[capSel] = outPath;
                SetImageControl(capSel, outPath, capStatic);
            }
            if (!SaveTile()) return;
            HighlightSelection();
            PushTileCapturedBg(capTileId, capUid, capStatic, false);
        }
        private void SetImageControl(string size, string path)
        {
            SetImageControl(size, path, _editingStatic);
        }
        private void SetImageControl(string size, string path, bool isStatic)
        {
            var img = ImageOf(size, isStatic);
            if (img == null) return;
            try
            {
                var bmp = new BitmapImage
                {
                    UriSource = new Uri(path),
                    CreateOptions = Microsoft.UI.Xaml.Media.Imaging.BitmapCreateOptions.IgnoreImageCache
                };
                img.Source = bmp;
            }
            catch { }
        }
        private void PaintCell(string size, bool isStatic)
        {
            string p = isStatic ? _staticImages[size] : _dynImages[size];
            var img = ImageOf(size, isStatic);
            if (img == null) return;
            if (string.IsNullOrEmpty(p) || !File.Exists(p))
            {
                img.Source = null;
                return;
            }
            try
            {
                img.Source = new BitmapImage
                {
                    UriSource = new Uri(p),
                    CreateOptions = Microsoft.UI.Xaml.Media.Imaging.BitmapCreateOptions.IgnoreImageCache
                };
            }
            catch
            {
                img.Source = null;
            }
        }
        private Image ImageOf(string size)
        {
            return ImageOf(size, _editingStatic);
        }
        private Image ImageOf(string size, bool isStatic)
        {
            if (isStatic)
            {
                switch (size)
                {
                    case "large": return SImgLarge;
                    case "wide": return SImgWide;
                    case "medium": return SImgMedium;
                    case "small": return SImgSmall;
                }
                return null;
            }
            switch (size)
            {
                case "large": return ImgLarge;
                case "wide": return ImgWide;
                case "medium": return ImgMedium;
                case "small": return ImgSmall;
            }
            return null;
        }
        private void OnClearClick(object sender, RoutedEventArgs e)
        {
            SnapshotImagesForUndo();
            SetUndoEnabled(true);
            _editSeq++;
            bool all = _syncFour;
            foreach (string k in new[] { "large", "wide", "medium", "small" })
            {
                if (!all && k != _selected) continue;
                _images[k] = "";
                var img = ImageOf(k);
                if (img != null) img.Source = null;
            }
            bool groupEmpty = true;
            foreach (var kv in _images)
                if (!string.IsNullOrEmpty(kv.Value) && !Placeholder.IsFile(kv.Value)) { groupEmpty = false; break; }
            bool solid = false;
            if (groupEmpty)
            {
                solid = ApplySolidBackgrounds();
                if (!solid)
                {
                    string bsq, bwd;
                    if (AppIcon.WriteBlank(TileDir(), out bsq, out bwd))
                    {
                        foreach (string k in new[] { "large", "medium", "small" })
                        {
                            _images[k] = bsq;
                            SetImageControl(k, bsq);
                        }
                        _images["wide"] = bwd;
                        SetImageControl("wide", bwd);
                        solid = true;
                    }
                }
            }
            if (!SaveTile()) return;
            HighlightSelection();
            PushTileBg(false);
        }
        private bool ApplySolidBackgrounds()
        {
            foreach (var kv in _images)
                if (!string.IsNullOrEmpty(kv.Value) && !Placeholder.IsFile(kv.Value)) return false;
            string sq, wd;
            if (!AppIcon.WriteSolid(TileDir(), _iconBg, IconSourceOf(), out sq, out wd)) return false;
            foreach (string k in new[] { "large", "medium", "small" })
            {
                _images[k] = sq;
                SetImageControl(k, sq);
            }
            _images["wide"] = wd;
            SetImageControl("wide", wd);
            HighlightSelection();
            return true;
        }
        private bool PushTile(bool verbose, bool skipStatic = false, int tileId = 0, string tileUid = null, bool? editingStaticArg = null)
        {
            if (!_alive) return false;
            if (tileId > 0)
            {
                bool es = editingStaticArg ?? _editingStatic;
                if (!IsCurrentTile(tileId, tileUid) || es != _editingStatic)
                    return PushTileFromConfig(tileId, tileUid, es, verbose);
            }
            if (_editingStatic)
            {
                if (!SaveTile()) return false;
                if (skipStatic) return true;
                try {
                    var dc = TileContentStore.Load(App.SelectedTileId);
                    dc.Xml = ""; dc.Pushed = false; dc.PushedAt = "";
                    TileContentStore.Save(App.SelectedTileId, dc);
                } catch { }
                var st = StudioStore.Load().Find(App.SelectedTileId);
                string se0;
                bool okStatic = StaticTiles.WriteForTile(App.SelectedTileId, st, out se0, null, false);
                TilePusher.InvalidatePackageCache();
                PackQueue.QueueForTile(App.SelectedTileId);
                if (!okStatic && !string.IsNullOrEmpty(se0) && se0.IndexOf("还没有图") < 0)
                {
                    SetStatus("静态组没写进去：" + se0);
                    return false;
                }
                return true;
            }
            int n = 0;
            foreach (var kv in _dynImages) if (!string.IsNullOrEmpty(AliveImage(kv.Value))) n++;
            if (n == 0 && ApplySolidBackgrounds()) n = 4;
            if (n == 0)
            {
                if (verbose) SetStatus("还没有选图");
                return false;
            }
            TilePusher.InvalidatePackageCache();
            if (!TilePusher.IsTileInstalled(StudioPack.PackageName, App.SelectedTileId))
            {
                if (verbose) SetStatus("容器包未安装");
                return false;
            }
            if (!SaveTile()) return false;
            string aumid = TilePusher.Aumid(StudioPack.PackageName, App.SelectedTileId);
            string err;
            var _curTile = StudioStore.Load().Find(App.SelectedTileId);
            bool showName = _curTile != null && _curTile.ShowTileName;
            string pL = AliveImage(_dynImages["large"]);
            string pW = AliveImage(_dynImages["wide"]);
            string pM = AliveImage(_dynImages["medium"]);
            string pS = AliveImage(_dynImages["small"]);
            bool showNameOld = showName;
            string animErr = null;
            {
                string hmode = SlideEngine.GetTileAnimMode(App.SelectedTileId);
                if (!string.IsNullOrWhiteSpace(hmode) && hmode.Equals("peek", System.StringComparison.OrdinalIgnoreCase))
                {
                    string pkImg = !string.IsNullOrEmpty(pM) ? pM : (!string.IsNullOrEmpty(pL) ? pL : (!string.IsNullOrEmpty(pW) ? pW : pS));
                    var pp = new TilePusher.PeekPair
                    {
                        Aumid = aumid, OldImage = pkImg, NewImage = pkImg, TileId = App.SelectedTileId, Mode = "peek",
                        ReadyXml = TilePusher.BuildXmlFrameEx(pkImg, pkImg, pkImg, pkImg, true, 0, 0, 0, 0, "cover", "cover", "cover", "cover", null, showName, App.SelectedTileId)
                    };
                    string perr;
                    if (!TilePusher.PushPeekOne(pp, "HOME", out perr)) animErr = perr;
                }
                else
                {
                    animErr = TilePusher.PushFlipPairEx(aumid,
                        _curTile != null ? AliveImage(_curTile.StaticLarge) : "",
                        _curTile != null ? AliveImage(_curTile.StaticWide) : "",
                        _curTile != null ? AliveImage(_curTile.StaticMedium) : "",
                        _curTile != null ? AliveImage(_curTile.StaticSmall) : "",
                        pL, pW, pM, pS, showNameOld, showName, App.SelectedTileId, "HOME");
                }
            }
            bool ok = animErr == null;
            err = animErr;
            string extra = "";
            if (ok && !skipStatic)
            {
                int pushId = App.SelectedTileId;
                try
                {
                    var content = TileContentStore.Load(App.SelectedTileId);
                    if (!content.XmlDirty)
                    {
                        content.Xml = TilePusher.BuildXml(pL, pW, pM, pS, "", showName, App.SelectedTileId);
                        content.Pushed = true;
                        content.PushedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
                        TileContentStore.Save(App.SelectedTileId, content);
                    }
                }
                catch { }
            }
            if (!ok)
                SetStatus("动态层推送失败：" + (err ?? "未知原因"));
            return ok;
        }
        private bool PushTileCaptured(int tileId, string tileUid, bool editingStatic, bool verbose = false)
        {
            if (!_alive || tileId <= 0) return false;
            if (!IsCurrentTile(tileId, tileUid) || editingStatic != _editingStatic)
                return PushTileFromConfig(tileId, tileUid, editingStatic, verbose);
            return PushTile(verbose);
        }
        private void PushTileCapturedBg(int tileId, string tileUid, bool editingStatic, bool verbose = false)
        {
            if (!_alive || tileId <= 0) return;
            Task.Run(delegate
            {
                bool ok = false;
                try { ok = PushTileFromConfig(tileId, tileUid, editingStatic, false); } catch { }
                if (!ok)
                {
                    string msg = null;
                    try
                    {
                        var t = StudioStore.Load().Find(tileId);
                        bool any = t != null && (!string.IsNullOrEmpty(t.Large) || !string.IsNullOrEmpty(t.Wide) || !string.IsNullOrEmpty(t.Medium) || !string.IsNullOrEmpty(t.Small) || !string.IsNullOrEmpty(t.StaticLarge) || !string.IsNullOrEmpty(t.StaticWide) || !string.IsNullOrEmpty(t.StaticMedium) || !string.IsNullOrEmpty(t.StaticSmall));
                        if (any) msg = TilePusher.IsTileInstalled(StudioPack.PackageName, tileId) ? "推送失败" : "容器包未安装";
                    }
                    catch { }
                    if (!string.IsNullOrEmpty(msg))
                    {
                        try { var dq = DispatcherQueue; if (dq != null) dq.TryEnqueue(delegate { try { if (_alive) SetStatus(msg); } catch { } }); } catch { }
                    }
                }
            });
        }
        private void PushTileBg(bool verbose = false)
        {
            if (!_alive) return;
            PushTileCapturedBg(App.SelectedTileId, CurrentUid(), _editingStatic, verbose);
        }
        private bool PushTileFromConfig(int tileId, string tileUid, bool editingStatic, bool verbose)
        {
            try
            {
                var cfg = StudioStore.Load();
                var t = cfg.Find(tileId);
                if (t == null || (!string.IsNullOrEmpty(tileUid) && (t.Uid ?? "") != tileUid)) return false;
                if (editingStatic)
                {
                    try
                    {
                        var dc = TileContentStore.Load(tileId);
                        dc.Xml = ""; dc.Pushed = false; dc.PushedAt = "";
                        TileContentStore.Save(tileId, dc);
                    }
                    catch { }
                    string se0;
                    bool okStatic = StaticTiles.WriteForTile(tileId, t, out se0, null, false);
                    TilePusher.InvalidatePackageCache();
                    PackQueue.QueueForTile(tileId);
                    if (!okStatic && !string.IsNullOrEmpty(se0) && se0.IndexOf("还没有图") < 0)
                    {
                        if (verbose) SetStatus("静态组没写进去：" + se0);
                        return false;
                    }
                    return true;
                }
                string pL = AliveImage(t.Large), pW = AliveImage(t.Wide), pM = AliveImage(t.Medium), pS = AliveImage(t.Small);
                if (pL.Length == 0 && pW.Length == 0 && pM.Length == 0 && pS.Length == 0)
                {
                    if (verbose) SetStatus("还没有选图");
                    return false;
                }
                TilePusher.InvalidatePackageCache();
                if (!TilePusher.IsTileInstalled(StudioPack.PackageName, tileId))
                {
                    if (verbose) SetStatus("容器包未安装");
                    return false;
                }
                string aumid = TilePusher.Aumid(StudioPack.PackageName, tileId);
                string animErr = null;
                {
                    string hmode2 = SlideEngine.GetTileAnimMode(tileId);
                    if (!string.IsNullOrWhiteSpace(hmode2) && hmode2.Equals("peek", System.StringComparison.OrdinalIgnoreCase))
                    {
                        string pkImg2 = !string.IsNullOrEmpty(pM) ? pM : (!string.IsNullOrEmpty(pL) ? pL : (!string.IsNullOrEmpty(pW) ? pW : pS));
                        var pp2 = new TilePusher.PeekPair
                        {
                            Aumid = aumid, OldImage = pkImg2, NewImage = pkImg2, TileId = tileId, Mode = "peek",
                            ReadyXml = TilePusher.BuildXmlFrameEx(pkImg2, pkImg2, pkImg2, pkImg2, true, 0, 0, 0, 0, "cover", "cover", "cover", "cover", null, t.ShowTileName, tileId)
                        };
                        string perr2;
                        if (!TilePusher.PushPeekOne(pp2, "HOME", out perr2)) animErr = perr2;
                    }
                    else
                    {
                        animErr = TilePusher.PushFlipPairEx(aumid,
                            AliveImage(t.StaticLarge), AliveImage(t.StaticWide), AliveImage(t.StaticMedium), AliveImage(t.StaticSmall),
                            pL, pW, pM, pS, t.ShowTileName, t.ShowTileName, tileId, "HOME");
                    }
                }
                bool ok = animErr == null;
                if (ok)
                {
                    try
                    {
                        var content = TileContentStore.Load(tileId);
                        if (!content.XmlDirty)
                        {
                            content.Xml = TilePusher.BuildXml(pL, pW, pM, pS, "", t.ShowTileName, tileId);
                            content.Pushed = true;
                            content.PushedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
                            TileContentStore.Save(tileId, content);
                        }
                    }
                    catch { }
                }
                else if (verbose) SetStatus("动态层推送失败：" + (animErr ?? "未知原因"));
                return ok;
            }
            catch { return false; }
        }
        private static string AliveImage(string p)
        {
            if (string.IsNullOrEmpty(p) || Placeholder.IsFile(p)) return "";
            try { return File.Exists(p) ? p : ""; } catch { return ""; }
        }
        private static readonly string[] _imgExts = { ".png", ".jpg", ".jpeg", ".bmp", ".gif", ".webp", ".tif", ".tiff" };
        private static bool IsImageFile(string path)
        {
            try { return Array.IndexOf(_imgExts, Path.GetExtension(path).ToLowerInvariant()) >= 0; }
            catch { return false; }
        }
        private void OnDropDragOver(object sender, Microsoft.UI.Xaml.DragEventArgs e)
        {
            bool ok = e.DataView.Contains(Windows.ApplicationModel.DataTransfer.StandardDataFormats.StorageItems);
            e.AcceptedOperation = ok ? Windows.ApplicationModel.DataTransfer.DataPackageOperation.Copy
                                     : Windows.ApplicationModel.DataTransfer.DataPackageOperation.None;
            if (ok)
            {
                e.DragUIOverride.Caption = "图片=换磁贴图 / 程序=设启动目标";
                if (DropCard != null)
                {
                    DropCard.BorderBrush = new SolidColorBrush(HomeAccent());
                    DropCard.BorderThickness = new Thickness(2);
                }
            }
            e.Handled = true;
        }
        private void OnDropDragLeave(object sender, Microsoft.UI.Xaml.DragEventArgs e)
        {
            ResetDropCard();
        }
        private async void OnDrop(object sender, Microsoft.UI.Xaml.DragEventArgs e)
        {
            ResetDropCard();
            try
            {
                if (!e.DataView.Contains(Windows.ApplicationModel.DataTransfer.StandardDataFormats.StorageItems))
                    return;
                var items = await e.DataView.GetStorageItemsAsync();
                var dropImgs = new System.Collections.Generic.List<string>();
                foreach (var it0 in items)
                {
                    var f0 = it0 as Windows.Storage.StorageFile;
                    if (f0 != null && IsImageFile(f0.Path)) dropImgs.Add(f0.Path);
                }
                if (dropImgs.Count > 1)
                {
                    await ImportManyToSlideshow(dropImgs, _selected);
                    return;
                }
                foreach (var it in items)
                {
                    var dir = it as Windows.Storage.StorageFolder;
                    if (dir != null)
                    {
                        await ApplyTargetAsync(dir.Path, true, "已把文件夹「" + dir.Name + "」设为启动目标");
                        return;
                    }
                    var f = it as Windows.Storage.StorageFile;
                    if (f == null) continue;
                    if (IsImageFile(f.Path))
                    {
                        bool all = _syncFour;
                        double ar = all ? 1.0 : AspectOf(_selected);
                        if (ShouldSkipCrop(f.Path, ar))
                        {
                            await ImportDirect(f.Path, ar, all);
                            return;
                        }
                        await ShowCrop(f.Path,
                                       all ? "调整取景（大 / 中 / 小 / 宽 共用）" : "调整取景 " + SizeName(_selected) + " " + PixelText(_selected),
                                       all ? BasePath() : TunePath(_selected), all, ar);
                        return;
                    }
                    string ext = Path.GetExtension(f.Path).ToLowerInvariant();
                    if (Array.IndexOf(CmdDropExts, ext) >= 0)
                    {
                        await ApplyTargetAsync(f.Path, false, "已把 " + f.Name + " 设为启动目标");
                        return;
                    }
                }
                SetStatus("不支持的文件类型");
            }
            catch (Exception ex)
            {
                SetStatus("拖放失败：" + ex.Message);
            }
        }
        private void ResetDropCard()
        {
            if (DropCard == null) return;
            DropCard.BorderBrush = new SolidColorBrush(Windows.UI.Color.FromArgb(0x28, 0, 0, 0));
            DropCard.BorderThickness = new Thickness(1);
        }
        private async void OnPickCommandClick(object sender, RoutedEventArgs e)
        {
            string picked = await NativePicker.PickExecutableAsync();
            if (string.IsNullOrEmpty(picked)) return;
            await ApplyTargetAsync(picked, false, "启动目标改了");
        }
        private async void OnPickFolderClick(object sender, RoutedEventArgs e)
        {
            string picked = await NativePicker.PickFolderAsync();
            if (string.IsNullOrEmpty(picked)) return;
            await ApplyTargetAsync(picked, true, "启动目标改成文件夹了");
        }
        private async Task ApplyTargetAsync(string rawPath, bool isFolder, string doneHint)
        {
            int tileId = App.SelectedTileId;
            string tileUid = CurrentUid();
            bool editingStatic = _editingStatic;
            bool sync = _syncFour;
            string sel = _selected;
            _editSeq++;
            string target;
            string name;
            string args = "", workDir = "";
            if (isFolder)
            {
                target = NormalizeFolderPath(rawPath);
                name = FolderNameOf(target);
            }
            else
            {
                string[] res = await ResolveShortcutIfNeededAsync(rawPath);
                target = res[0];
                args = res[1];
                workDir = res[2];
                name = PickNameFromPath(rawPath);
                if (string.IsNullOrEmpty(name)) name = PickNameFromPath(target);
            }
            if (!isFolder)
            {
                bool lnkStill = rawPath.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase)
                                && string.Equals(target, rawPath, StringComparison.OrdinalIgnoreCase);
                bool urlFile = rawPath.EndsWith(".url", StringComparison.OrdinalIgnoreCase);
                if (lnkStill || urlFile) { args = ""; workDir = ""; }
            }
            string iconFrom = args.Length > 0 ? target : rawPath;
            bool sameTile = _alive && IsCurrentTile(tileId, tileUid);
            if (sameTile)
            {
                _appliedTarget = target;
                _targetArgs = args;
                _targetWorkDir = workDir;
                TxtCommand.Text = ComposeCommand(target, args);
                if (!string.IsNullOrEmpty(name))
                {
                    TxtTileName.Text = name;
                    _lastName = name;
                    RenameFast();
                }
                if (!SaveTile(tileId, tileUid)) return;
            }
            else
            {
                try
                {
                    var cfg = StudioStore.Load();
                    var t = cfg.Find(tileId);
                    if (t == null || (!string.IsNullOrEmpty(tileUid) && (t.Uid ?? "") != tileUid)) return;
                    bool isUrlT = false;
                    try { isUrlT = !Directory.Exists(target) && StudioPack.LooksLikeUrl(target) && WebIcon.UrlOf(target).Length > 0; } catch { }
                    t.Command = target;
                    t.Args = args ?? "";
                    t.WorkDir = workDir ?? "";
                    t.IsUrl = isUrlT;
                    if (!string.IsNullOrEmpty(name)) t.Name = StudioStore.CleanName(name, tileId);
                    if (!StudioStore.Save(cfg)) { SetStatus("保存失败" + SaveErrSuffix()); }
                }
                catch { }
            }
            await ReplaceAllImagesWithProgramIconAsync(iconFrom, tileId, tileUid, editingStatic, sync, sel);
            QueueInstall();
            if (TilePusher.IsTileInstalled(StudioPack.PackageName, tileId))
                PushTileCapturedBg(tileId, tileUid, editingStatic, false);
        }
        private async Task<bool> ReplaceAllImagesWithProgramIconAsync(string iconFrom, int tileId, string tileUid,
            bool? editingStaticArg = null, bool? syncArg = null, string selArg = null)
        {
            if (tileId <= 0) return false;
            bool editingStatic = editingStaticArg ?? _editingStatic;
            bool sync = syncArg ?? _syncFour;
            string sel = selArg ?? _selected;
            _editSeq++;
            bool snapshotTile = _alive && IsCurrentTile(tileId, tileUid);
            if (snapshotTile)
            {
                SnapshotImagesForUndo();
                SetUndoEnabled(true);
            }
            string dir = TileDirOf(tileId);
            double rL = _ratioOf["large"], rW = _ratioOf["wide"], rM = _ratioOf["medium"], rS = _ratioOf["small"];
            string bL = _bgOf["large"], bW = _bgOf["wide"], bM = _bgOf["medium"], bS = _bgOf["small"];
            bool hasSrc = !string.IsNullOrWhiteSpace(iconFrom) && (File.Exists(iconFrom) || Directory.Exists(iconFrom));
            string[] got = await Task.Run(() =>
            {
                string l = "", w = "", m = "", s = "";
                bool ok = false;
                if (hasSrc)
                {
                    try
                    {
                        ok = AppIcon.GeneratePerSize(iconFrom, dir, rL, rW, rM, rS,
                            out l, out w, out m, out s, bL, bW, bM, bS, sync ? "" : sel);
                    }
                    catch { ok = false; }
                }
                string[] g = { l, w, m, s };
                bool all = ok;
                if (sync)
                {
                    all = all && !string.IsNullOrEmpty(l) && !string.IsNullOrEmpty(w)
                            && !string.IsNullOrEmpty(m) && !string.IsNullOrEmpty(s)
                            && File.Exists(l) && File.Exists(w) && File.Exists(m) && File.Exists(s);
                }
                else
                {
                    int si = Array.IndexOf(new[] { "large", "wide", "medium", "small" }, sel);
                    if (si < 0) si = 0;
                    all = all && !string.IsNullOrEmpty(g[si]) && File.Exists(g[si]);
                }
                if (!all)
                {
                    string bsq = "", bwd = "";
                    try { AppIcon.WriteBlank(dir, out bsq, out bwd); } catch { }
                    l = bsq; m = bsq; s = bsq;
                    w = !string.IsNullOrEmpty(bwd) ? bwd : bsq;
                    if (!sync)
                    {
                        if (sel == "large") return new[] { "", l, "", "", "" };
                        if (sel == "wide") return new[] { "", "", w, "", "" };
                        if (sel == "small") return new[] { "", "", "", "", s };
                        return new[] { "", "", "", m, "" };
                    }
                    return new[] { "", l, w, m, s };
                }
                return new[] { "1", l, w, m, s };
            });
            bool made = hasSrc && got[0] == "1";
            string gl = got[1], gw = got[2], gm = got[3], gs = got[4];
            bool sameTile = _alive && IsCurrentTile(tileId, tileUid);
            if (sameTile)
            {
                if (!snapshotTile) SnapshotImagesForUndo();
                SetUndoEnabled(true);
                var imgs = editingStatic ? _staticImages : _dynImages;
                string[] keys = { "large", "wide", "medium", "small" };
                for (int i = 0; i < 4; i++)
                {
                    if (!sync && keys[i] != sel) continue;
                    string p = got[i + 1];
                    imgs[keys[i]] = p;
                    if (string.IsNullOrEmpty(p))
                    {
                        var im = ImageOf(keys[i], editingStatic);
                        if (im != null) im.Source = null;
                    }
                    else SetImageControl(keys[i], p, editingStatic);
                }
                if (hasSrc) _iconSrc = iconFrom;
                HighlightSelection();
                if (!SaveTile(tileId, tileUid)) return made;
                try
                {
                    var cfg2 = StudioStore.Load();
                    var cur2 = cfg2.Find(tileId);
                    if (cur2 != null && (cur2.Uid ?? "") == tileUid && App.SelectedTileId == tileId && CurrentUid() == tileUid)
                    {
                        cur2.SidebarImage = "";
                        cur2.SidebarBlank = false;
                        cur2.OriginalIcon = true;
                        StudioStore.Save(cfg2);
                    }
                }
                catch { }
            }
            else
            {
                try
                {
                    var cfg = StudioStore.Load();
                    var other = cfg.Find(tileId);
                    if (other != null && (other.Uid ?? "") == tileUid)
                    {
                        if (sync)
                        {
                            if (editingStatic)
                            {
                                other.StaticLarge = gl; other.StaticWide = gw; other.StaticMedium = gm; other.StaticSmall = gs;
                            }
                            else
                            {
                                other.Large = gl; other.Wide = gw; other.Medium = gm; other.Small = gs;
                            }
                        }
                        else if (editingStatic)
                        {
                            if (sel == "large") other.StaticLarge = gl;
                            else if (sel == "wide") other.StaticWide = gw;
                            else if (sel == "small") other.StaticSmall = gs;
                            else other.StaticMedium = gm;
                        }
                        else
                        {
                            if (sel == "large") other.Large = gl;
                            else if (sel == "wide") other.Wide = gw;
                            else if (sel == "small") other.Small = gs;
                            else other.Medium = gm;
                        }
                        if (hasSrc) other.IconSrc = iconFrom;
                        other.SidebarImage = "";
                        other.SidebarBlank = false;
                        other.OriginalIcon = true;
                        StudioStore.Save(cfg);
                    }
                }
                catch { }
            }
            return made;
        }
        private static string NormalizeFolderPath(string p)
        {
            string s = (p ?? "").Trim().TrimEnd('\\', '/');
            if (s.Length == 2 && s[1] == ':') s += "\\";
            return s;
        }
        private static string FolderNameOf(string folderPath)
        {
            try
            {
                string s = (folderPath ?? "").TrimEnd('\\', '/');
                string n = Path.GetFileName(s);
                return string.IsNullOrWhiteSpace(n) ? s : n;
            }
            catch { return folderPath; }
        }
        private async Task<bool> AutoFillIconAsync(string iconSource, bool force = false,
            int tileId = 0, string tileUid = null, bool? editingStaticArg = null, bool? syncArg = null, string selArg = null)
        {
            if (string.IsNullOrWhiteSpace(iconSource)) return false;
            if (!File.Exists(iconSource) && !Directory.Exists(iconSource)) return false;
            if (tileId <= 0) { tileId = App.SelectedTileId; tileUid = CurrentUid(); }
            bool editingStatic = editingStaticArg ?? _editingStatic;
            bool sync = syncArg ?? _syncFour;
            string sel = selArg ?? _selected;
            if (!force)
            {
                if (_alive && IsCurrentTile(tileId, tileUid))
                {
                    if (SameIconSource(iconSource, _iconSrc)) return false;
                    if (HasUserPickedImage()) return false;
                }
                else
                {
                    var t0 = StudioStore.Load().Find(tileId);
                    if (t0 == null || (!string.IsNullOrEmpty(tileUid) && (t0.Uid ?? "") != tileUid)) return false;
                    if (SameIconSource(iconSource, t0.IconSrc)) return false;
                    if (HasUserPickedIn(t0, editingStatic)) return false;
                }
            }
            _editSeq++;
            string dir = TileDirOf(tileId);
            double rl = _ratioOf["large"], rw = _ratioOf["wide"], rm = _ratioOf["medium"], rs = _ratioOf["small"];
            string bl = _bgOf["large"], bw = _bgOf["wide"], bm = _bgOf["medium"], bs = _bgOf["small"];
            string[] got = await Task.Run(() =>
            {
                string l = "", w = "", m = "", s = "";
                bool ok = false;
                try
                {
                    ok = AppIcon.GeneratePerSize(iconSource, dir, rl, rw, rm, rs,
                        out l, out w, out m, out s, bl, bw, bm, bs, sync ? "" : sel);
                }
                catch { ok = false; }
                string[] g = { l, w, m, s };
                bool all = ok;
                if (sync)
                {
                    all = all && !string.IsNullOrEmpty(l) && !string.IsNullOrEmpty(w)
                            && !string.IsNullOrEmpty(m) && !string.IsNullOrEmpty(s)
                            && File.Exists(l) && File.Exists(w) && File.Exists(m) && File.Exists(s);
                }
                else
                {
                    int si = Array.IndexOf(new[] { "large", "wide", "medium", "small" }, sel);
                    if (si < 0) si = 0;
                    all = all && !string.IsNullOrEmpty(g[si]) && File.Exists(g[si]);
                }
                if (!all)
                {
                    string bsq = "", bwd = "";
                    try { AppIcon.WriteBlank(dir, out bsq, out bwd); } catch { }
                    l = bsq; m = bsq; s = bsq;
                    w = !string.IsNullOrEmpty(bwd) ? bwd : bsq;
                    if (!sync)
                    {
                        if (sel == "large") return new[] { "", l, "", "", "" };
                        if (sel == "wide") return new[] { "", "", w, "", "" };
                        if (sel == "small") return new[] { "", "", "", "", s };
                        return new[] { "", "", "", m, "" };
                    }
                    return new[] { "", l, w, m, s };
                }
                return new[] { "1", l, w, m, s };
            });
            bool made = got[0] == "1";
            string[] keys = { "large", "wide", "medium", "small" };
            bool sameTile = _alive && IsCurrentTile(tileId, tileUid);
            if (sameTile)
            {
                var imgs = editingStatic ? _staticImages : _dynImages;
                for (int i = 0; i < 4; i++)
                {
                    if (!sync && keys[i] != sel) continue;
                    string p = got[i + 1];
                    imgs[keys[i]] = p;
                    if (string.IsNullOrEmpty(p))
                    {
                        var im = ImageOf(keys[i], editingStatic);
                        if (im != null) im.Source = null;
                    }
                    else SetImageControl(keys[i], p, editingStatic);
                }
                _iconSrc = iconSource ?? "";
                if (editingStatic == _editingStatic) HighlightSelection();
            }
            else
            {
                try
                {
                    var cfg = StudioStore.Load();
                    var t = cfg.Find(tileId);
                    if (t != null && (string.IsNullOrEmpty(tileUid) || (t.Uid ?? "") == tileUid))
                    {
                        for (int i = 0; i < 4; i++)
                        {
                            if (!sync && keys[i] != sel) continue;
                            string p = got[i + 1];
                            if (editingStatic) t.SetStaticImage(keys[i], p);
                            else t.SetImage(keys[i], p);
                        }
                        t.IconSrc = iconSource ?? "";
                        StudioStore.Save(cfg);
                    }
                }
                catch { }
            }
            return made;
        }
        private static bool SameIconSource(string a, string b)
        {
            a = (a ?? "").Trim();
            b = (b ?? "").Trim();
            if (a.Length == 0 || b.Length == 0) return false;
            return string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
        }
        private readonly Dictionary<string, string> _undoImages = new Dictionary<string, string>();
        private readonly Dictionary<string, string> _undoStaticImages = new Dictionary<string, string>();
        private bool _undoAvailable;
        private string _undoUid = "";
        private bool _undoEditingStatic;
        private string _undoIconSrc = "";
        private int _undoTileId;
        private string _undoSidebarImage = "";
        private bool _undoOriginalIcon;
        private bool _undoSidebarBlank;
        private void SetUndoEnabled(bool on)
        {
            if (BtnUndoIcon == null) return;
            try
            {
                BtnUndoIcon.Visibility = Visibility.Visible;
                BtnUndoIcon.IsEnabled = on;
                BtnUndoIcon.Opacity = on ? 1.0 : 0.45;
            }
            catch { }
        }
        private bool IsUserPickedImage(string path)
        {
            if (string.IsNullOrEmpty(path)) return false;
            if (Placeholder.IsFile(path)) return false;
            if (AppIcon.IsSolidPath(path)) return false;
            try
            {
                if (Path.GetFileName(path).StartsWith("appicon_", StringComparison.OrdinalIgnoreCase))
                    return false;
            }
            catch { return false; }
            try { return File.Exists(path); } catch { return false; }
        }
        private bool HasUserPickedImage()
        {
            foreach (var kv in _images)
                if (IsUserPickedImage(kv.Value)) return true;
            return false;
        }
        private bool HasUserPickedStaticImage()
        {
            foreach (var kv in _staticImages)
                if (IsUserPickedImage(kv.Value)) return true;
            return false;
        }
        private void SnapshotImagesForUndo()
        {
            _undoImages.Clear();
            _undoStaticImages.Clear();
            foreach (var kv in _dynImages) _undoImages[kv.Key] = kv.Value ?? "";
            foreach (var kv in _staticImages) _undoStaticImages[kv.Key] = kv.Value ?? "";
            var t = StudioStore.Load().Find(App.SelectedTileId);
            _undoUid = t != null ? (t.Uid ?? "") : "";
            _undoEditingStatic = _editingStatic;
            _undoIconSrc = _iconSrc ?? "";
            _undoTileId = App.SelectedTileId;
            _undoSidebarImage = t != null ? (t.SidebarImage ?? "") : "";
            _undoOriginalIcon = t != null && t.OriginalIcon;
            _undoSidebarBlank = t != null && t.SidebarBlank;
            _undoAvailable = true;
            try
            {
                var keep = new List<string>();
                foreach (var kv in _undoImages) if (!string.IsNullOrEmpty(kv.Value)) keep.Add(kv.Value);
                foreach (var kv in _undoStaticImages) if (!string.IsNullOrEmpty(kv.Value)) keep.Add(kv.Value);
                if (!string.IsNullOrEmpty(_undoIconSrc)) keep.Add(_undoIconSrc);
                if (!string.IsNullOrEmpty(_undoSidebarImage)) keep.Add(_undoSidebarImage);
                TileCleaner.SetSessionProtected(keep);
            }
            catch { }
        }
        private void ClearUndoImages()
        {
            int oldId = _undoTileId;
            _undoTileId = 0;
            _undoImages.Clear();
            _undoStaticImages.Clear();
            _undoUid = "";
            _undoIconSrc = "";
            _undoSidebarImage = "";
            _undoOriginalIcon = false;
            _undoSidebarBlank = false;
            _undoAvailable = false;
            try { TileCleaner.ClearSessionProtected(); } catch { }
            try { if (oldId > 0) TileCleaner.RequestTileFilesCleanup(oldId); } catch { }
            SetUndoEnabled(false);
        }
        private bool CanUndoImages()
        {
            return _undoAvailable;
        }
        private void OnUndoAppIconClick(object sender, RoutedEventArgs e)
        {
            if (!CanUndoImages())
            {
                SetStatus("没有可撤销的图标。");
                return;
            }
            var cur = StudioStore.Load().Find(App.SelectedTileId);
            if (cur == null || (cur.Uid ?? "") != _undoUid)
            {
                ClearUndoImages();
                SetStatus("这块磁贴已变化，不能撤回上一次图标操作");
                return;
            }
            _editSeq++;
            _images = _editingStatic ? _staticImages : _dynImages;
            foreach (string k in new[] { "large", "wide", "medium", "small" })
            {
                string pd = _undoImages.TryGetValue(k, out var vd) ? vd : "";
                _dynImages[k] = pd;
                if (string.IsNullOrEmpty(pd) || !File.Exists(pd)) { var im = ImageOf(k, false); if (im != null) im.Source = null; }
                else SetImageControl(k, pd, false);
            }
            foreach (string k in new[] { "large", "wide", "medium", "small" })
            {
                string ps = _undoStaticImages.TryGetValue(k, out var vs) ? vs : "";
                _staticImages[k] = ps;
                if (string.IsNullOrEmpty(ps) || !File.Exists(ps)) { var im = ImageOf(k, true); if (im != null) im.Source = null; }
                else SetImageControl(k, ps, true);
            }
            _iconSrc = _undoIconSrc ?? "";
            _editingStatic = _undoEditingStatic;
            _images = _editingStatic ? _staticImages : _dynImages;
            if (!SaveTile()) return;
            try
            {
                var cfg2 = StudioStore.Load();
                var cur2 = cfg2.Find(App.SelectedTileId);
                if (cur2 != null)
                {
                    cur2.SidebarImage = _undoSidebarImage ?? "";
                    cur2.OriginalIcon = _undoOriginalIcon;
                    cur2.SidebarBlank = _undoSidebarBlank;
                    StudioStore.Save(cfg2);
                }
            }
            catch { }
            ClearUndoImages();
            HighlightSelection();
            PushTileBg(false);
            try { PackQueue.QueueForTile(App.SelectedTileId); } catch { }
        }
        private async void OnUseAppIconClick(object sender, RoutedEventArgs e)
        {
            if (System.Threading.Interlocked.CompareExchange(ref _cmdBusy, 1, 0) != 0) return;
            try
            {
                string src = IconSourceOf();
                if (string.IsNullOrEmpty(src))
                {
                    SetStatus("还没有启动目标");
                    return;
                }
                int tileId = App.SelectedTileId;
                string tileUid = CurrentUid();
                bool editingStatic = _editingStatic;
                bool sync = _syncFour;
                string sel = _selected;
                SnapshotImagesForUndo();
                SetUndoEnabled(true);
                bool made = await AutoFillIconAsync(src, true, tileId, tileUid, editingStatic, sync, sel);
                if (!SaveTile(tileId, tileUid)) return;
                if (made) SetStatus("已换成程序图标");
                else SetStatus("取不到「" + Path.GetFileName(src) + "」的图标，已换成空图");
                if (TilePusher.IsTileInstalled(StudioPack.PackageName, tileId))
                    PushTileCapturedBg(tileId, tileUid, editingStatic, false);
                QueueInstall();
            }
            finally { System.Threading.Interlocked.Exchange(ref _cmdBusy, 0); }
        }
        private void OnSteamClick(object sender, RoutedEventArgs e)
        {
            SteamClickAsync();
        }
        private async void SteamClickAsync()
        {
            if (System.Threading.Interlocked.Exchange(ref _cmdBusy, 1) == 1) return;
            try { await SteamClickCore(); }
            catch (Exception ex) { SetStatus("Steam 选择失败：" + ex.Message); }
            finally { System.Threading.Interlocked.Exchange(ref _cmdBusy, 0); }
        }
        private async Task SteamClickCore()
        {
            int tileId = App.SelectedTileId;
            string tileUid = CurrentUid();
            bool editingStatic = _editingStatic;
            bool sync = _syncFour;
            string sel = _selected;
            var dlg = new SteamPickerDialog();
            dlg.XamlRoot = this.XamlRoot;
            await dlg.ShowAsync();
            if (string.IsNullOrEmpty(dlg.ResultAppId)) return;
            _editSeq++;
            string steamCmd = "steam://rungameid/" + dlg.ResultAppId;
            bool sameTile = _alive && IsCurrentTile(tileId, tileUid);
            if (sameTile)
            {
                TxtCommand.Text = steamCmd;
                if (string.IsNullOrWhiteSpace(TxtTileName.Text))
                {
                    TxtTileName.Text = dlg.ResultName;
                    _lastName = dlg.ResultName;
                    RenameFast();
                }
                if (!SaveTile(tileId, tileUid)) return;
            }
            else
            {
                try
                {
                    var cfg = StudioStore.Load();
                    var t = cfg.Find(tileId);
                    if (t == null || (!string.IsNullOrEmpty(tileUid) && (t.Uid ?? "") != tileUid)) return;
                    t.Command = steamCmd;
                    t.Args = "";
                    t.WorkDir = "";
                    t.IsUrl = false;
                    if (string.IsNullOrWhiteSpace(t.Name) && !string.IsNullOrEmpty(dlg.ResultName))
                        t.Name = StudioStore.CleanName(dlg.ResultName, tileId);
                    if (!StudioStore.Save(cfg)) { SetStatus("保存失败" + SaveErrSuffix()); }
                }
                catch { }
            }
            string steamIcon = SteamIconOf(steamCmd);
            await ReplaceAllImagesWithProgramIconAsync(steamIcon, tileId, tileUid, editingStatic, sync, sel);
            QueueInstall();
            if (TilePusher.IsTileInstalled(StudioPack.PackageName, tileId))
                PushTileCapturedBg(tileId, tileUid, editingStatic, false);
        }
        private void OnCommandLostFocus(object sender, RoutedEventArgs e)
        {
            if (_loading) return;
            string typed = (TxtCommand.Text ?? "").Trim();
            if (typed.Length == 0) return;
            var t = StudioStore.Load().Find(App.SelectedTileId);
            if (t != null && string.Equals(JoinCommand(t), typed, StringComparison.OrdinalIgnoreCase))
                return;
            OnApplyCommandClick(sender, e);
        }
        private async void OnApplyCommandClick(object sender, RoutedEventArgs e)
        {
            if (System.Threading.Interlocked.CompareExchange(ref _cmdBusy, 1, 0) != 0) return;
            try { await ApplyCommandCoreAsync(); }
            catch { }
            finally { System.Threading.Interlocked.Exchange(ref _cmdBusy, 0); }
        }
        private async Task ApplyCommandCoreAsync()
        {
            int targetId = App.SelectedTileId;
            string targetUid = CurrentUid();
            bool editingStatic = _editingStatic;
            bool sync = _syncFour;
            string sel = _selected;
            _editSeq++;
            string raw = (TxtCommand.Text ?? "").Trim();
            if (raw.Length == 0) { SetStatus("还没有启动命令"); return; }
            string cmdFile, cmdArgs;
            StudioPack.SplitCommand(raw, out cmdFile, out cmdArgs);
            if (cmdFile.Length == 0) { cmdFile = raw; cmdArgs = ""; }
            string cmd = cmdFile;
            bool isDir = false, isFile = false;
            try { isDir = Directory.Exists(cmd); isFile = File.Exists(cmd); } catch { }
            if (isDir)
            {
                cmd = NormalizeFolderPath(cmd);
                cmdFile = cmd;
                cmdArgs = "";
                TxtCommand.Text = cmd;
            }
            bool isUrl = !isDir && !isFile && StudioPack.LooksLikeUrl(cmd) && WebIcon.UrlOf(cmd).Length > 0;
            bool targetChanged = !string.Equals(cmdFile, _appliedTarget, StringComparison.OrdinalIgnoreCase);
            if (!targetChanged)
            {
                _targetArgs = cmdArgs;
            }
            else
            {
                _appliedTarget = cmdFile;
                _targetArgs = cmdArgs;
                _targetWorkDir = "";
            }
            string guessed = isUrl ? WebName.Guess(cmd)
                           : (isDir ? FolderNameOf(cmd) : "");
            bool nameIsDefault = string.IsNullOrWhiteSpace(TxtTileName.Text)
                              || (TxtTileName.Text.Trim() == _lastName && StudioStore.IsDefaultName(_lastName, App.SelectedTileId));
            bool wantSiteName = isUrl && nameIsDefault;
            if (!wantSiteName && !string.IsNullOrEmpty(guessed) && nameIsDefault)
            {
                TxtTileName.Text = guessed;
                _lastName = guessed;
                RenameFast();
            }
            if (!SaveTile(targetId, targetUid)) return;
            bool iconed = false;
            if (isDir || isFile)
            {
                if (targetChanged)
                    iconed = await ReplaceAllImagesWithProgramIconAsync(cmd, targetId, targetUid, editingStatic, sync, sel);
                else
                    iconed = await AutoFillIconAsync(cmd, false, targetId, targetUid, editingStatic, sync, sel);
            }
            QueueInstall();
            string iconNote = iconed ? "，图标已更新" : "";
            if (iconed && TilePusher.IsTileInstalled(StudioPack.PackageName, targetId))
                PushTileCapturedBg(targetId, targetUid, editingStatic, false);
            if (!wantSiteName) return;
            string siteName = "";
            try { siteName = await WebIcon.FetchNameAsync(cmd, true); } catch { }
            if (string.IsNullOrWhiteSpace(siteName)) return;
            var cfg = StudioStore.Load();
            var t = cfg.Find(targetId);
            if (t == null || (t.Uid ?? "") != targetUid) return;
            if (!string.Equals(t.Command ?? "", cmd, StringComparison.OrdinalIgnoreCase)) return;
            if (!string.IsNullOrEmpty(t.Name) && !StudioStore.IsDefaultName(t.Name, targetId)) return;
            string clean = StudioStore.CleanName(siteName, targetId);
            if (string.IsNullOrEmpty(clean)) return;
            t.Name = clean;
            if (!StudioStore.Save(cfg)) return;
            if (_alive && App.SelectedTileId == targetId && CurrentUid() == targetUid)
            {
                TxtTileName.Text = clean;
                _lastName = clean;
                ClearUndoImages();
            }
            if (_alive) FillTileCombo(StudioStore.Load());
            QueueInstall();
        }
        private static readonly string[] CmdDropExts = { ".exe", ".bat", ".cmd", ".lnk", ".url" };
        private void OnCommandDragOver(object sender, Microsoft.UI.Xaml.DragEventArgs e)
        {
            var dv = e.DataView;
            bool ok = dv.Contains(Windows.ApplicationModel.DataTransfer.StandardDataFormats.StorageItems)
                   || dv.Contains(Windows.ApplicationModel.DataTransfer.StandardDataFormats.Text);
            e.AcceptedOperation = ok ? Windows.ApplicationModel.DataTransfer.DataPackageOperation.Copy
                                      : Windows.ApplicationModel.DataTransfer.DataPackageOperation.None;
            e.DragUIOverride.Caption = "松开填入启动目标";
            e.Handled = true;
        }
        private async void OnCommandDrop(object sender, Microsoft.UI.Xaml.DragEventArgs e)
        {
            try
            {
                var dv = e.DataView;
                if (dv.Contains(Windows.ApplicationModel.DataTransfer.StandardDataFormats.StorageItems))
                {
                    var items = await dv.GetStorageItemsAsync();
                    if (items.Count > 0)
                    {
                        var dir = items[0] as Windows.Storage.StorageFolder;
                        if (dir != null)
                        {
                            await ApplyTargetAsync(dir.Path, true,
                                "已把文件夹「" + dir.Name + "」设为启动目标");
                            return;
                        }
                        var f = items[0] as Windows.Storage.StorageFile;
                        if (f != null)
                        {
                            string ext = System.IO.Path.GetExtension(f.Path).ToLowerInvariant();
                            if (Array.IndexOf(CmdDropExts, ext) < 0)
                            {
                                SetStatus("不支持这种文件：" + f.Name);
                                return;
                            }
                            await ApplyTargetAsync(f.Path, false, "已把 " + f.Name + " 设为启动目标");
                            return;
                        }
                    }
                }
                if (dv.Contains(Windows.ApplicationModel.DataTransfer.StandardDataFormats.Text))
                {
                    string text = await dv.GetTextAsync();
                    string s = (text ?? "").Trim();
                    if (s.Length > 0)
                    {
                        if (s.Length >= 2 && s[0] == '"' && s[s.Length - 1] == '"') s = s.Substring(1, s.Length - 2).Trim();
                        bool lnk = s.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase);
                        bool exists = false;
                        try { exists = File.Exists(s); } catch { }
                        if (exists && (lnk || s.EndsWith(".url", StringComparison.OrdinalIgnoreCase) || Array.IndexOf(CmdDropExts, Path.GetExtension(s).ToLowerInvariant()) >= 0))
                        {
                            await ApplyTargetAsync(s, false, "已填入启动目标");
                            return;
                        }
                        _editSeq++;
                        TxtCommand.Text = s;
                        if (!SaveTile()) return;
                        QueueInstall();
                        if (StudioPack.LooksLikeUrl(s) && WebIcon.UrlOf(s).Length > 0)
                            await ApplyTargetAsync(s, false, "已填入启动目标");
                        else
                            SetStatus("已填入启动目标");
                    }
                }
            }
            catch (Exception ex) { SetStatus("拖入失败：" + ex.Message); }
        }
        private static async System.Threading.Tasks.Task<string[]> ResolveShortcutIfNeededAsync(string path)
        {
            if (string.IsNullOrEmpty(path)) return new[] { path ?? "", "", "" };
            bool lnk = path.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase);
            bool url = path.EndsWith(".url", StringComparison.OrdinalIgnoreCase);
            if (!lnk && !url) return new[] { path, "", "" };
            return await System.Threading.Tasks.Task.Run(delegate
            {
                string args, workDir;
                string target = ShortcutResolver.Process(path, out args, out workDir);
                if (string.IsNullOrEmpty(target)) target = path;
                return new[] { target, args ?? "", workDir ?? "" };
            });
        }
        private static string PickNameFromPath(string path)
        {
            try
            {
                string fn = System.IO.Path.GetFileNameWithoutExtension(path);
                if (string.IsNullOrWhiteSpace(fn)) return "";
                fn = fn.Replace(" - 快捷方式", "").Replace(" - Shortcut", "").Trim();
                return fn;
            }
            catch { return ""; }
        }
        private void SetStatus(string text)
        {
            if (!_alive) return;
            if (string.IsNullOrWhiteSpace(text)) return;
            if (TxtLog == null) return;
            string t = text.Trim();
            if (!(t.StartsWith("打包") || t.StartsWith("正在打包") || t.Contains("打包失败") || t.Contains("打包完成") || t.Contains("装包失败") || t.Contains("生成或安装失败") || t.Contains("推送失败") || t.Contains("动态层推送失败") || t.Contains("容器包未安装") || t.Contains("证书") && t.Contains("失败"))) return;
            ShowLogTail(t);
        }
        private bool _selfSetShowName;
        private void OnShowNameToggled(object sender, RoutedEventArgs e)
        {
            if (_selfSetShowName) return;
            var cfg = StudioStore.Load();
            int id = App.SelectedTileId;
            var t = cfg.Find(id);
            if (t == null) return;
            bool on = BtnShowName.IsChecked == true;
            bool editingStatic = _editingStatic;
            t.ShowTileName = on;
            t.ShowTileNameStatic = on;
            t.ShowTileNameMerged = true;
            if (!StudioStore.Save(cfg)) { SetStatus("保存失败" + SaveErrSuffix()); return; }
            StyleShowNameButton(on);
            RefreshShowNamePreview();
            try { SlideEngine.UpdateShowName(id, on, false); } catch { }
            try { PackQueue.QueueForTile(id); } catch { }
            PushTileCapturedBg(id, CurrentUid(), editingStatic, false);
        }
        private void RepushShowName(int id)
        {
            if (id <= 0 || !TilePusher.IsTileInstalled(StudioPack.PackageName, id)) return;
            try
            {
                string aumid = TilePusher.Aumid(StudioPack.PackageName, id);
                Task.Run(() =>
                {
                    string err = "";
                    try
                    {
                        bool ok = SlideEngine.PushDynamicLayer(id, out err);
                        if (!ok && string.IsNullOrEmpty(err)) err = "未知原因";
                        else if (ok) err = "";
                    }
                    catch (Exception ex) { err = ex.Message; }
                    try { App.WriteAlways("[showname-push] tile=" + id + " kind=DYNAMIC err=" + (err.Length == 0 ? "ok" : err)); } catch { }
                    if (err.Length > 0)
                    {
                        try
                        {
                            DispatcherQueue.TryEnqueue(() => SetStatus("程序名切换推送失败：" + err));
                        }
                        catch { }
                    }
                });
            }
            catch (Exception ex) { SetStatus("程序名切换失败：" + ex.Message); }
        }
        private void StyleShowNameButton(bool on)
        {
            if (BtnShowName == null) return;
            try
            {
                BtnShowName.Background = new SolidColorBrush(on ? Windows.UI.Color.FromArgb(255, 232, 62, 140) : Windows.UI.Color.FromArgb(38, 128, 128, 128));
                BtnShowName.Foreground = new SolidColorBrush(on ? Windows.UI.Color.FromArgb(255, 255, 255, 255) : Windows.UI.Color.FromArgb(210, 255, 255, 255));
                BtnShowName.BorderBrush = new SolidColorBrush(on ? Windows.UI.Color.FromArgb(255, 232, 62, 140) : Windows.UI.Color.FromArgb(70, 128, 128, 128));
            }
            catch { }
        }
        private void RefreshShowNamePreview()
        {
            try
            {
                var t = StudioStore.Load().Find(App.SelectedTileId);
                string nm = t != null ? StudioStore.ShowName(t) : "";
                bool dynOnName = t != null && t.ShowTileName;
                bool staticOnName = dynOnName;
                ApplyNamePreview(new Microsoft.UI.Xaml.Controls.TextBlock[] { PreviewNameLarge, PreviewNameWide, PreviewNameSmall, PreviewNameMedium }, false, "");
                ApplyNamePreview(new Microsoft.UI.Xaml.Controls.TextBlock[] { PreviewNameSLarge, PreviewNameSWide, PreviewNameSSmall, PreviewNameSMedium }, false, "");
                bool curOn = _editingStatic ? staticOnName : dynOnName;
                if (BtnShowName != null)
                {
                    _selfSetShowName = true;
                    BtnShowName.Content = "显示程序名";
                    BtnShowName.IsChecked = curOn;
                    _selfSetShowName = false;
                }
                StyleShowNameButton(curOn);
            }
            catch { }
        }
        private static void ApplyNamePreview(Microsoft.UI.Xaml.Controls.TextBlock[] blocks, bool on, string nm)
        {
            foreach (var b in blocks)
            {
                if (b == null) continue;
                b.Text = on ? nm : "";
                b.Visibility = on ? Microsoft.UI.Xaml.Visibility.Visible : Microsoft.UI.Xaml.Visibility.Collapsed;
            }
        }
    }
}
