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
        private readonly Microsoft.UI.Dispatching.DispatcherQueueTimer _iconTimer;

        public void RefreshTitle()
        {
            if (TxtAppTitle != null) TxtAppTitle.Text = SettingsStore.DisplayAppName();
        }

        public HomePage()
        {
            _images = _dynImages;
            InitializeComponent();

            _iconTimer = DispatcherQueue.CreateTimer();
            _iconTimer.Interval = TimeSpan.FromMilliseconds(220);
            _iconTimer.Tick += delegate { _iconTimer.Stop(); CommitIconStyle(); };

            LoadCurrent();
            _iconLoading = false;
            TxtAppTitle.Text = SettingsStore.DisplayAppName();
            _syncFour = SettingsStore.Load().SyncIconRatio;
            StyleSyncFourButton();
            Loaded += delegate { RefreshMigrateBanner(); };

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
                foreach (var it in items)
                {
                    var f = it as Windows.Storage.StorageFile;
                    if (f == null || !IsImageFile(f.Path)) continue;
                    SelectSize(size);

                    double ar = AspectOf(size);
                    if (ShouldSkipCrop(f.Path, ar))
                    {
                        SetStatus("比例已经对了，直接用这张图 → " + SizeName(size) + "。");
                        await ImportDirect(f.Path, ar, false);
                        return;
                    }
                    SetStatus("已拾取 " + Path.GetFileName(f.Path) + " → " + SizeName(size) + "，调好取景后自动推送。");
                    await ShowCrop(f.Path, "调整 " + SizeName(size) + "" + PixelText(size) + "",
                                   TunePath(size), false, ar);
                    return;
                }
                SetStatus("拖进来的文件里没有图片支持 png/jpg/bmp/gif/webp。");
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

            SelectSize(size);
            string cur = _images[size];
            if (string.IsNullOrEmpty(cur) || !File.Exists(cur))
            {
                SetStatus(SizeName(size) + " 还没有图：把图片直接拖进这一格，或点选择图片。");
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
            _loading = true;
            CmbTile.Items.Clear();
            foreach (var t in cfg.Tiles)
                CmbTile.Items.Add(new ComboBoxItem { Content = StudioStore.ShowName(t), Tag = t.Id });
            if (CmbTile.Items.Count == 0)
                CmbTile.Items.Add(new ComboBoxItem { Content = "还没有磁贴", Tag = 1 });

            int idx = 0;
            for (int i = 0; i < CmbTile.Items.Count; i++)
            {
                var it = CmbTile.Items[i] as ComboBoxItem;
                if (it != null && (int)it.Tag == App.SelectedTileId) { idx = i; break; }
            }
            var first = CmbTile.Items[idx] as ComboBoxItem;
            if (first != null) App.SelectedTileId = (int)first.Tag;
            CmbTile.SelectedIndex = idx;
            _loading = false;
        }

        private void OnTileSwitched(object sender, SelectionChangedEventArgs e)
        {
            if (_loading || CmbTile == null) return;
            var it = CmbTile.SelectedItem as ComboBoxItem;
            if (it == null) return;
            App.SelectedTileId = (int)it.Tag;
            LoadTileData(StudioStore.Load());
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
            if (name.Length == 0) { SetStatus("名字不能是空的。"); return; }

            var cfg = StudioStore.Load();
            var t = cfg.Find(App.SelectedTileId);
            if (t == null) { SetStatus("先点添加建一块磁贴。"); return; }
            name = StudioStore.CleanName(name, App.SelectedTileId);
            t.Name = name;
            _lastName = name;
            TxtTileName.Text = name;
            StudioStore.Save(cfg);

            FillTileCombo(StudioStore.Load());

            SetStatus("名字已记下，后台正在更新容器包…");
            QueueInstall();
        }

        private void RenameFast()
        {
            string name = TxtTileName.Text.Trim();
            if (name.Length == 0) return;
            var cfg = StudioStore.Load();
            var t = cfg.Find(App.SelectedTileId);
            if (t == null) return;
            name = StudioStore.CleanName(name, App.SelectedTileId);
            t.Name = name;
            _lastName = name;
            TxtTileName.Text = name;
            StudioStore.Save(cfg);
            FillTileCombo(StudioStore.Load());
        }

        private void OnAddTileClick(object sender, RoutedEventArgs e)
        {
            var cfg = StudioStore.Load();
            int id = cfg.NextId;

            string ph = Placeholder.Make(id);
            var entry = new TileEntry { Id = id, Name = StudioStore.DefaultName(id) };
            foreach (string k in new[] { "large", "wide", "medium", "small" })
                entry.SetImage(k, ph);

            cfg.Tiles.Add(entry);
            cfg.ClearedByUser = false;
            StudioStore.Normalize(cfg);
            StudioStore.Save(cfg);
            App.SelectedTileId = id;
            LoadCurrent();

            string nm = StudioStore.ShowName(entry);
            SetStatus("" + nm + "已加进列表，容器包正在后台更新…");
            QueueInstall();

        }

        private static readonly object _packLock = new object();
        private static Task _packChain = Task.CompletedTask;
        private static bool _packRunning = false;
        private static bool _packPending = false;

        private void QueueInstall()
        {
            lock (_packLock)
            {
                if (_packRunning) { _packPending = true; return; }
                _packRunning = true;
                _packChain = _packChain.ContinueWith(_ => RunInstallOnce(), TaskScheduler.Default);
            }
        }

        private static string ManifestSignature(StudioConfig cfg)
        {
            var sb = new System.Text.StringBuilder();
            foreach (var t in cfg.Tiles)
            {
                if (t == null) continue;
                sb.Append(t.Id).Append('|')
                  .Append(StudioStore.ShowName(t)).Append('|')
                  .Append(t.Command ?? "").Append('|')
                  .Append(t.Elevate ? '1' : '0').Append('\n');
            }
            return sb.ToString();
        }

        private static string _lastPackSig = "";

        private void RunInstallOnce()
        {
            int count = 0;
            string msg;
            bool ok;
            bool skipped = false;
            try
            {
                var cfg = StudioStore.Load();
                count = cfg.Tiles.Count;

                string sig = ManifestSignature(cfg);
                if (sig == _lastPackSig && TilePusher.IsPackageInstalled(StudioPack.PackageName))
                {
                    ok = true;
                    skipped = true;
                    msg = "清单没有变化，跳过重打包" + count + " 块磁贴。";
                }
                else
                {
                    string err;
                    ok = StudioPack.BuildAndInstall(cfg, out err);
                    if (ok) _lastPackSig = sig;
                    msg = ok ? "容器包已更新好" + count + " 块磁贴，去开始菜单固定它们。"
                             : "装包失败：" + err;
                }
            }
            catch (Exception ex) { ok = false; msg = "装包失败：" + ex.Message; }

            if (ok && !skipped) RepushAllTiles();

            string stamp = DateTime.Now.ToString("HH:mm:ss");
            string msgLine = (ok ? "✔ " : "✘ ") + msg + "　" + stamp + "";
            string statusText = (ok
                ? (skipped ? msg : "容器包已更新完成" + count + " 块，开始菜单里的名字/启动目标已生效。")
                : msg) + "　[" + stamp + "]";

            DispatcherQueue.TryEnqueue(() =>
            {
                try
                {
                    SetStatus(msgLine);
                    if (!ok) SetStatus(statusText);
                }
                catch { }
            });

            lock (_packLock)
            {
                _packRunning = false;
                if (_packPending)
                {
                    _packPending = false;
                    _packRunning = true;
                    _packChain = _packChain.ContinueWith(__ => RunInstallOnce(), TaskScheduler.Default);
                }
            }
        }

        private static void RepushAllTiles()
        {
            try
            {
                var cfg = StudioStore.Load();
                var sc = SlideEngine.Load();
                foreach (var t in cfg.Tiles)
                {
                    if (t == null) continue;
                    if (!SlideEngine.DynamicOn(sc, t.Id)) continue;
                    string err;
                    try { SlideEngine.RestoreSaved(t.Id, out err); } catch { }
                }
            }
            catch { }
        }

        private void OnBuildClick(object sender, RoutedEventArgs e)
        {
            var cfg = StudioStore.Load();
            if (cfg.Tiles.Count == 0) { SetStatus("先点添加建一块磁贴。"); return; }
            SetStatus("正在后台生成并安装…");
            QueueInstall();
        }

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
                bool pkg = TilePusher.IsPackageInstalled(cfg.PackageName);

                int bad = 0;
                foreach (var t in cfg.Tiles)
                    foreach (string k in new[] { "large", "wide", "medium", "small" })
                    {
                        string p = t.ImageOf(k);
                        if (!string.IsNullOrEmpty(p) && !File.Exists(p)) bad++;
                    }

                if (!pkg)
                {
                    TxtMigrate.Text = "这台电脑上还没装容器包：点右边的生成并安装装一次会弹 UAC，"
                                    + "然后把磁贴重新固定到开始菜单。";
                    MigrateBox.Visibility = Visibility.Visible;
                    return;
                }

                if (bad > 0)
                {
                    TxtMigrate.Text = "有 " + bad + " 张图在旧电脑上、没跟文件夹一起带过来，"
                                    + "现在显示不出来。点对应的磁贴重新选择图片再确认即可。";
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
            SetStatus("这条提示已关掉，设置页里可以重新打开。");
        }

        private void LoadCurrent()
        {
            var cfg = StudioStore.Load();

            if (StudioStore.RenumberIfGapped(cfg)) StudioStore.Save(cfg);
            FillTileCombo(cfg);
            LoadTileData(cfg);
        }

        private void LoadTileData(StudioConfig cfg)
        {

            _editingStatic = true;
            _images = _staticImages;

            foreach (string k in new[] { "large", "wide", "medium", "small" })
            {
                _dynImages[k] = "";
                _staticImages[k] = "";
                var im = ImageOf(k);
                if (im != null) im.Source = null;
            }

            var t = cfg.Find(App.SelectedTileId);
            TxtTileName.Text = t != null ? (t.Name ?? "") : "";
            _lastName = t != null ? (t.Name ?? "") : "";
            if (t == null) { SyncGroupTabs(); HighlightSelection(); return; }

            string baseImg = t.Large;
            bool patched = false;
            if (!string.IsNullOrEmpty(baseImg))
            {
                foreach (string k in new[] { "wide", "medium", "small" })
                {
                    if (string.IsNullOrEmpty(t.ImageOf(k))) { t.SetImage(k, baseImg); patched = true; }
                }
                if (patched) StudioStore.Save(cfg);
            }

            foreach (string size in new[] { "large", "wide", "medium", "small" })
            {
                _dynImages[size] = PickAlive(t.ImageOf(size));
                _staticImages[size] = PickAlive(t.StaticImageOf(size));
            }

            SyncGroupTabs();

            foreach (string size in new[] { "large", "wide", "medium", "small" })
            {
                PaintCell(size, false);
                PaintCell(size, true);
            }

            TxtCommand.Text = t.Command ?? "";
            ChkElevate.IsChecked = t.Elevate;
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
        }

        private void OnElevateChanged(object sender, RoutedEventArgs e)
        {
            if (_loading) return;
            var cfg = StudioStore.Load();
            var t = cfg.Find(App.SelectedTileId);
            if (t != null)
            {
                t.Elevate = ChkElevate.IsChecked == true;
                StudioStore.Save(cfg);
            }
        }

        private static string PickAlive(string p)
        {
            if (string.IsNullOrEmpty(p)) return "";
            try { return File.Exists(p) ? p : ""; } catch { return ""; }
        }

        private void SyncGroupTabs()
        {
            if (TabStatic == null || TabDynamic == null) return;
            if (StaticGroup != null) StaticGroup.Visibility = _editingStatic ? Visibility.Visible : Visibility.Collapsed;
            if (DynGroup != null) DynGroup.Visibility = _editingStatic ? Visibility.Collapsed : Visibility.Visible;

            bool wasLoading = _loading;
            _loading = true;
            TabStatic.IsChecked = _editingStatic;
            TabDynamic.IsChecked = !_editingStatic;
            _loading = wasLoading;
        }

        private void OnGroupTabClick(object sender, RoutedEventArgs e)
        {
            if (_loading) return;
            bool wantStatic = ReferenceEquals(sender, TabStatic);

            bool wasLoading = _loading;
            _loading = true;
            TabStatic.IsChecked = wantStatic;
            TabDynamic.IsChecked = !wantStatic;
            _loading = wasLoading;

            SetEditingGroup(wantStatic);
        }

        private void SetEditingGroup(bool wantStatic)
        {
            if (wantStatic == _editingStatic) return;
            _editingStatic = wantStatic;
            _images = wantStatic ? _staticImages : _dynImages;
            SyncGroupTabs();
            HighlightSelection();
            int id = App.SelectedTileId;
            if (id > 0) SlideEngine.SetDynamic(id, !wantStatic);
            SetStatus(wantStatic
                ? "" + StudioStore.NameOf(id) + "已设为静态，开始菜单显示静态图这组。"
                : "" + StudioStore.NameOf(id) + "已设为动态，开始菜单显示动态图这组。");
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

        private void SaveTile()
        {
            var cfg = StudioStore.Load();
            var t = cfg.Find(App.SelectedTileId);
            if (t == null)
            {
                if (cfg.ClearedByUser || cfg.Tiles.Count == 0) return;
                t = new TileEntry { Id = App.SelectedTileId, Name = StudioStore.DefaultName(App.SelectedTileId) };
                cfg.Tiles.Add(t);
            }
            foreach (var kv in _dynImages) t.SetImage(kv.Key, kv.Value);
            foreach (var kv in _staticImages) t.SetStaticImage(kv.Key, kv.Value);
            string cmd = TxtCommand.Text.Trim();
            t.Command = cmd;

            t.IsUrl = StudioPack.LooksLikeUrl(cmd);
            t.Elevate = ChkElevate.IsChecked == true;

            foreach (string k in new[] { "large", "wide", "medium", "small" }) t.SetRatio(k, _ratioOf[k]);
            t.IconRatio = 0;
            foreach (string k in new[] { "large", "wide", "medium", "small" }) t.SetBg(k, _bgOf[k]);
            t.IconBg = "";
            t.IconSrc = _iconSrc ?? "";
            StudioStore.Save(cfg);
        }

        private string BgMode
        {
            get
            {
                if (_iconBg.Equals("auto", StringComparison.OrdinalIgnoreCase)) return "auto";
                if (string.IsNullOrEmpty(_iconBg)) return "default";
                return "custom";
            }
        }

        private void UpdateIconUi()
        {
            if (TxtIconRatio == null || CmbIconBg == null) return;
            TxtIconRatio.Text = _iconRatio <= 0 ? "默认" : Math.Round(_iconRatio * 100) + "%";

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

            BtnIconBg.Width = 96;
            string label = mode == "custom" ? _iconBg.ToUpperInvariant() : "#2B2B31";
            if (!Equals(BtnIconBg.Content as string, label)) BtnIconBg.Content = label;
            BtnIconBg.IsEnabled = mode == "custom";
        }

        private void OnIconBgModeChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_iconLoading || _loading) return;
            string mode = BgModeFromCombo();
            string val;
            if (mode == "default") val = "";
            else if (mode == "auto") val = "auto";
            else val = (string.IsNullOrEmpty(_iconBg) || _iconBg.Equals("auto", StringComparison.OrdinalIgnoreCase))
                    ? "#2B2B31" : _iconBg;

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
            _syncFour = BtnSyncFour.IsChecked == true;
            StyleSyncFourButton();

            var st = SettingsStore.Load();
            if (st.SyncIconRatio != _syncFour)
            {
                st.SyncIconRatio = _syncFour;
                SettingsStore.Save(st);
            }

            SetStatus(_syncFour
                ? "已开同步四档：之后调大小和底色，四档一起变。"
                : "已关同步四档：之后只改当前选中的那一档。");
        }

        private void StyleSyncFourButton()
        {
            if (BtnSyncFour == null) return;
            bool on = _syncFour;
            BtnSyncFour.IsChecked = on;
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
            _iconTimer.Stop();
            _iconTimer.Start();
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

            if (_commitPending)
            {
                _commitPending = false;
                CommitIconStyle();
            }
        }

        private async Task CommitIconStyleCore()
        {
            string src = IconSourceOf();
            bool made = false;

            if (HasAutoIcon() && !string.IsNullOrEmpty(src))
            {

                string dir = TileDir();
                double rl = _ratioOf["large"], rw = _ratioOf["wide"];
                double rm = _ratioOf["medium"], rs = _ratioOf["small"];
                string bl = _bgOf["large"], bw = _bgOf["wide"];
                string bm = _bgOf["medium"], bs = _bgOf["small"];
                string[] got = await Task.Run(delegate
                {
                    string l, w, m, s;
                    bool ok2 = AppIcon.GeneratePerSize(src, dir, rl, rw, rm, rs,
                        out l, out w, out m, out s, bl, bw, bm, bs);
                    return new[] { ok2 ? "1" : "", l, w, m, s };
                });

                made = got[0] == "1";
                if (made)
                {
                    string[] keys = { "large", "wide", "medium", "small" };
                    for (int i = 0; i < keys.Length; i++)
                    {
                        if (string.IsNullOrEmpty(got[i + 1])) continue;
                        _images[keys[i]] = got[i + 1];
                        SetImageControl(keys[i], got[i + 1]);
                    }
                    HighlightSelection();
                }
            }
            else if (!HasRealImage() && !string.IsNullOrEmpty(_iconBg))
            {

                string dir = TileDir(), bg = _iconBg;
                string[] got = await Task.Run(delegate
                {
                    string sq, wd;
                    bool ok2 = AppIcon.WriteSolid(dir, bg, src, out sq, out wd);
                    return new[] { ok2 ? "1" : "", sq, wd };
                });
                made = got[0] == "1";
                if (made) ApplyAll(got[1], got[2]);
            }
            else if (!HasRealImage() && HasSolidBlock())
            {

                string dir = TileDir();
                string[] got = await Task.Run(delegate
                {
                    string sq, wd;
                    bool ok2 = AppIcon.WriteBlank(dir, out sq, out wd);
                    return new[] { ok2 ? "1" : "", sq, wd };
                });
                made = got[0] == "1";
                if (made) ApplyAll(got[1], got[2]);
            }

            SaveTile();
            PushTile(false);

            if (!made && HasRealImage())
            {
                SetStatus("这一档是自己选的图片，底色和大小只对程序图标生效。想调请先用程序图标。");
                return;
            }

            string slot = _syncFour ? "四档同步" : SizeName(_selected);
            SetStatus("自动图标已更新" + slot + "：大小"
                      + (_iconRatio <= 0 ? "默认" : Math.Round(_iconRatio * 100) + "%")
                      + "，底色" + (BgMode == "auto" ? "跟随图标" : BgMode == "custom" ? _iconBg.ToUpperInvariant() : "默认") + "。");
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
                SetStatus("这一档是自己选的图片或纯色块，不支持缩放。要调大小请先用程序图标生成自动图标。");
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
            SetIconRatio((_iconRatio > 0 ? _iconRatio : 0.58) - 0.04);
        }

        private void OnIconBigger(object sender, RoutedEventArgs e)
        {
            SetIconRatio((_iconRatio > 0 ? _iconRatio : 0.58) + 0.04);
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

            double r = _iconRatio > 0 ? _iconRatio : 0.58;
            SetIconRatio(r + (d > 0 ? 0.03 : -0.03));
            e.Handled = true;
        }

        private void OnIconBgClick(object sender, RoutedEventArgs e)
        {


            Windows.UI.Color start;
            try { start = ParseHexColor(BgMode == "custom" ? _iconBg : "#2B2B31"); }
            catch { start = Microsoft.UI.Colors.Gray; }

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

            var preview = new Border
            {
                Width = 160, Height = 160,
                CornerRadius = new CornerRadius(8),
                BorderThickness = new Thickness(1),
                BorderBrush = new SolidColorBrush(Microsoft.UI.ColorHelper.FromArgb(60, 255, 255, 255)),
                Background = new SolidColorBrush(start)
            };
            var hexText = new TextBlock
            {
                Text = ToHex(start), FontSize = 12, Opacity = 0.75,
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
                preview.Background = new SolidColorBrush(c);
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
                SetIconBg(ToHex(c));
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

        private void UpdatePreviewOnly()
        {
            string src = IconSourceOf();
            byte[] sq, wd;

            if (HasAutoIcon() && !string.IsNullOrEmpty(src))
            {

                byte[] one = AppIcon.ComposePreviewOne(src, _iconRatio, _iconBg, _selected == "wide");
                if (one != null) SetPreviewBytes(_selected, one);
                return;
            }

            if (!HasRealImage() && AppIcon.ComposeSolidPreview(_iconBg, src, out sq, out wd))
            {
                SetPreviewBytes("large", sq);
                SetPreviewBytes("medium", sq);
                SetPreviewBytes("small", sq);
                SetPreviewBytes("wide", wd);
                return;
            }

            if (HasSolidBlock()) ClearPreviewImages();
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
            string path = await NativePicker.PickImageAsync();
            if (string.IsNullOrEmpty(path)) return;

            if (ShouldSkipCrop(path, 1.0))
            {
                await ImportDirect(path, 1.0, true);
                return;
            }
            await ShowCrop(path, "调整取景（大 / 中 / 小 / 宽 共用）", BasePath(), true);
        }

        private static bool ShouldSkipCrop(string srcPath, double aspect)
        {
            if (SettingsStore.Load().SkipCropAlways) return true;
            return CropDialog.AspectMatches(srcPath, aspect);
        }

        private async Task ImportDirect(string srcPath, double aspect, bool applyAll)
        {
            string outPath = applyAll ? BasePath() : TunePath(_selected);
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

            if (applyAll)
            {
                foreach (string k in new[] { "large", "wide", "medium", "small" })
                {
                    _images[k] = outPath;
                    SetImageControl(k, outPath);
                }
            }
            else
            {
                _images[_selected] = outPath;
                SetImageControl(_selected, outPath);
            }
            SaveTile();
            HighlightSelection();

            bool pushed = PushTile(false);
            SetStatus(pushed
                ? (applyAll ? "已换图并推到磁贴（四档共用这张）。"
                            : "已换图并推到磁贴（只改了" + SizeName(_selected) + "）。")
                : "图已经存下了，但还没推到开始菜单：先去「磁贴管理」→ 生成并安装。");
        }

        private async void OnTuneClick(object sender, RoutedEventArgs e)
        {
            string cur = _images[_selected];
            if (string.IsNullOrEmpty(cur) || !File.Exists(cur))
            {
                SetStatus("这一档还没有图，先点「选择图片」。");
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
            var d = new CropDialog(src, outPath, title, aspect);
            d.XamlRoot = this.XamlRoot;
            var r = await d.ShowAsync();
            if (r != ContentDialogResult.Primary || !File.Exists(outPath)) return;

            if (applyAll)
            {
                foreach (string k in new[] { "large", "wide", "medium", "small" })
                {
                    _images[k] = outPath;
                    SetImageControl(k, outPath);
                }
                SetStatus("总取景已定，四档共用这张方形图。");
            }
            else
            {
                _images[_selected] = outPath;
                SetImageControl(_selected, outPath);
                SetStatus(SizeName(_selected) + " 已单独微调，其他三档不变。");
            }
            SaveTile();
            HighlightSelection();

            PushTile(false);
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

            foreach (string k in new[] { "large", "wide", "medium", "small" })
            {
                _images[k] = "";
                var img = ImageOf(k);
                if (img != null) img.Source = null;
            }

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
                    solid = true;
                }
            }
            SaveTile();
            HighlightSelection();

            PushTile(false);
            if (solid)
                SetStatus("图清掉了，磁贴换成纯色块：" + (_iconBg.Equals("auto", StringComparison.OrdinalIgnoreCase) ? "跟随图标主色" : string.IsNullOrEmpty(_iconBg) ? "透明（系统底色）" : _iconBg.ToUpperInvariant()));
            else SetStatus("四档图都清掉了。");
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

        private bool PushTile(bool verbose, bool skipStatic = false)
        {

            if (_editingStatic)
            {
                SaveTile();
                if (skipStatic) return true;
                var st = StudioStore.Load().Find(App.SelectedTileId);
                string se0;
                bool okStatic = StaticTiles.WriteForTile(App.SelectedTileId, st, out se0);
                if (verbose)
                    SetStatus(okStatic
                        ? "静态组已存进容器包：切到静态就显示这组图。"
                        : "静态组没写进去：" + se0);
                return okStatic;
            }

            int n = 0;
            foreach (var kv in _dynImages) if (!string.IsNullOrEmpty(kv.Value)) n++;

            if (n == 0 && ApplySolidBackgrounds()) n = 4;
            if (n == 0)
            {
                if (verbose) SetStatus("四档都还没选图，先选一张。");
                return false;
            }

            if (!TilePusher.IsPackageInstalled(StudioPack.PackageName))
            {
                if (verbose) SetStatus("新容器包还没装：先去「磁贴管理」→ 新建磁贴 → 生成并安装。装好之后换图就不用再装了。");
                return false;
            }

            SaveTile();
            string aumid = TilePusher.Aumid(StudioPack.PackageName, App.SelectedTileId);
            string err;

            const bool showName = false;

            string pL = Placeholder.IsFile(_dynImages["large"]) ? "" : _dynImages["large"];
            string pW = Placeholder.IsFile(_dynImages["wide"]) ? "" : _dynImages["wide"];
            string pM = Placeholder.IsFile(_dynImages["medium"]) ? "" : _dynImages["medium"];
            string pS = Placeholder.IsFile(_dynImages["small"]) ? "" : _dynImages["small"];

            bool ok = TilePusher.Push(aumid, pL, pW, pM, pS, "", out err, showName);

            string extra = "";
            if (ok && !skipStatic)
            {

                var cfg = StudioStore.Load();
                var t = cfg.Find(App.SelectedTileId);
                string se;
                extra = StaticTiles.WriteForTile(App.SelectedTileId, t, out se)
                    ? "；静态图也同步了（关掉动态磁贴也有图）"
                    : "；静态图未更新：" + se;


                try
                {
                    var content = TileContentStore.Load(App.SelectedTileId);
                    if (!content.XmlDirty)
                    {
                        content.Xml = TilePusher.BuildXml(pL, pW, pM, pS, "", showName);
                        content.Pushed = true;
                        content.PushedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
                        TileContentStore.Save(App.SelectedTileId, content);
                    }
                }
                catch { }
            }

            if (verbose)
            {
                SetStatus(ok
                    ? "已推送到「" + StudioStore.NameOf(App.SelectedTileId) + "」，四档都有图，去看开始菜单（几秒内变）" + extra
                    : "推送失败：" + err);
            }
            return ok;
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
                        SetStatus("拖进来的图：" + Path.GetFileName(f.Path) + "，打开取景调整…");

                        await ShowCrop(f.Path, "调整取景（大 / 中 / 小 / 宽 共用）", BasePath(), true);
                        return;
                    }

                    string ext = Path.GetExtension(f.Path).ToLowerInvariant();
                    if (Array.IndexOf(CmdDropExts, ext) >= 0)
                    {
                        await ApplyTargetAsync(f.Path, false, "已把 " + f.Name + " 设为启动目标");
                        return;
                    }
                }
                SetStatus("拖进来的文件类型不支持（图片 png/jpg/bmp/gif/webp，程序 exe/lnk/url）。");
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
            string target;
            string name;

            if (isFolder)
            {
                target = NormalizeFolderPath(rawPath);
                name = FolderNameOf(target);
            }
            else
            {
                target = await ResolveShortcutIfNeededAsync(rawPath);

                name = PickNameFromPath(rawPath);
                if (string.IsNullOrEmpty(name)) name = PickNameFromPath(target);
            }

            TxtCommand.Text = target;
            if (!string.IsNullOrEmpty(name))
            {
                TxtTileName.Text = name;
                _lastName = name;
                RenameFast();
            }

            bool iconed = AutoFillIcon(target, false);

            SaveTile();
            QueueInstall();

            string iconNote = iconed ? "，磁贴图已自动换成它的图标" : "";
            SetStatus(doneHint + "：" + target + iconNote + "，后台正在更新容器包。");

            if (TilePusher.IsPackageInstalled(StudioPack.PackageName))
                PushTile(false);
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

        private bool AutoFillIcon(string iconSource, bool force = false)
        {
            if (string.IsNullOrWhiteSpace(iconSource)) return false;
            if (!File.Exists(iconSource) && !Directory.Exists(iconSource)) return false;

            if (!force && SameIconSource(iconSource, _iconSrc)) return false;

            string l, w, m, s;

            if (!AppIcon.GeneratePerSize(iconSource, TileDir(),
                    _ratioOf["large"], _ratioOf["wide"], _ratioOf["medium"], _ratioOf["small"],
                    out l, out w, out m, out s,
                    _bgOf["large"], _bgOf["wide"], _bgOf["medium"], _bgOf["small"])) return false;

            _images["large"] = l;
            _images["medium"] = m;
            _images["small"] = s;
            _images["wide"] = w;
            _iconSrc = iconSource ?? "";
            SetImageControl("large", l);
            SetImageControl("medium", m);
            SetImageControl("small", s);
            SetImageControl("wide", w);
            HighlightSelection();
            return true;
        }

        private static bool SameIconSource(string a, string b)
        {
            a = (a ?? "").Trim();
            b = (b ?? "").Trim();
            if (a.Length == 0 || b.Length == 0) return false;
            return string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
        }

        private readonly Dictionary<string, string> _undoImages = new Dictionary<string, string>();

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

        private void SnapshotImagesForUndo()
        {
            _undoImages.Clear();
            foreach (var kv in _images) _undoImages[kv.Key] = kv.Value ?? "";
        }

        private bool CanUndoImages()
        {
            foreach (var kv in _undoImages) if (!string.IsNullOrEmpty(kv.Value)) return true;
            return false;
        }

        private void OnUndoAppIconClick(object sender, RoutedEventArgs e)
        {
            if (!CanUndoImages())
            {
                SetStatus("没有可撤销的图标。");
                return;
            }
            foreach (string k in new[] { "large", "wide", "medium", "small" })
            {
                string p = _undoImages.TryGetValue(k, out var v) ? v : "";
                _images[k] = p;
                if (string.IsNullOrEmpty(p) || !File.Exists(p)) { var im = ImageOf(k); if (im != null) im.Source = null; }
                else SetImageControl(k, p);
            }
            _iconSrc = "";
            _undoImages.Clear();
            BtnUndoIcon.Visibility = Visibility.Collapsed;
            SaveTile();
            HighlightSelection();
            PushTile(false);
            SetStatus("已撤回，恢复成用程序图标之前那张图。");
        }

        private void OnUseAppIconClick(object sender, RoutedEventArgs e)
        {
            string src = IconSourceOf();
            if (string.IsNullOrEmpty(src))
            {
                SetStatus("先填启动目标、或者把程序 / 快捷方式拖进来。");
                return;
            }

            bool hadUserImage = HasUserPickedImage();
            if (hadUserImage) SnapshotImagesForUndo();

            if (!AutoFillIcon(src, true))
            {
                _undoImages.Clear();
                SetStatus("取不到「" + Path.GetFileName(src) + "」的图标（目标可能已经不存在）。");
                return;
            }

            SaveTile();
            QueueInstall();
            if (hadUserImage)
            {
                BtnUndoIcon.Visibility = Visibility.Visible;
                SetStatus("已用「" + Path.GetFileName(src) + "」的图标重画了磁贴图。原来那张自己选的图还能点「撤销」拿回来。");
            }
            else
            {
                SetStatus("已用「" + Path.GetFileName(src) + "」的图标重画了磁贴图。");
            }
            if (TilePusher.IsPackageInstalled(StudioPack.PackageName)) PushTile(false);
        }

        private void OnSteamClick(object sender, RoutedEventArgs e)
        {
            SteamClickAsync();
        }

        private async void SteamClickAsync()
        {
            var dlg = new SteamPickerDialog();
            dlg.XamlRoot = this.XamlRoot;
            await dlg.ShowAsync();
            if (string.IsNullOrEmpty(dlg.ResultAppId)) return;

            TxtCommand.Text = "steam://rungameid/" + dlg.ResultAppId;
            if (string.IsNullOrWhiteSpace(TxtTileName.Text))
            {
                TxtTileName.Text = dlg.ResultName;
                _lastName = dlg.ResultName;
                RenameFast();
            }

            string steamIcon = SteamIconOf(TxtCommand.Text);
            bool iconed = false;
            if (!string.IsNullOrEmpty(steamIcon))
                iconed = AutoFillIcon(steamIcon, true);

            SaveTile();
            QueueInstall();
            SetStatus("已填 Steam 启动链接 steam://rungameid/" + dlg.ResultAppId
                + (iconed ? "，磁贴图已用 Steam 库徽标" : "（Steam 库里没找到这张游戏的图，可手动选图）")
                + "，后台正在更新容器包。");
            if (iconed && TilePusher.IsPackageInstalled(StudioPack.PackageName)) PushTile(false);
        }

        private void OnCommandLostFocus(object sender, RoutedEventArgs e)
        {
            if (_loading) return;
            string typed = (TxtCommand.Text ?? "").Trim();

            if (typed.Length == 0) return;
            var t = StudioStore.Load().Find(App.SelectedTileId);
            if (t != null && string.Equals((t.Command ?? "").Trim(), typed, StringComparison.OrdinalIgnoreCase))
                return;
            OnApplyCommandClick(sender, e);
        }

        private async void OnApplyCommandClick(object sender, RoutedEventArgs e)
        {
            string cmd = TxtCommand.Text.Trim();
            if (cmd.Length == 0) { SetStatus("先填一条命令或者选一个程序。"); return; }

            bool isDir = false, isFile = false;
            try { isDir = Directory.Exists(cmd); isFile = File.Exists(cmd); } catch { }
            if (isDir) cmd = NormalizeFolderPath(cmd);

            bool isUrl = StudioPack.LooksLikeUrl(cmd) && WebIcon.UrlOf(cmd).Length > 0;

            string guessed = isUrl ? WebName.Guess(cmd)
                           : (isDir ? FolderNameOf(cmd) : "");
            bool nameIsDefault = string.IsNullOrWhiteSpace(TxtTileName.Text)
                              || (TxtTileName.Text.Trim() == _lastName && StudioStore.IsDefaultName(_lastName, App.SelectedTileId));

            bool iconed = (isDir || isFile) ? AutoFillIcon(cmd, false) : false;

            if (isUrl && nameIsDefault)
            {
                SetStatus("正在读 " + WebIcon.HostOf(cmd) + " 的站点名…");
                string siteName = "";
                try { siteName = await WebIcon.FetchNameAsync(cmd, true); } catch { }
                if (!string.IsNullOrEmpty(siteName))
                {
                    guessed = siteName;
                    TxtTileName.Text = guessed;
                    _lastName = guessed;
                    RenameFast();
                }
            }
            else if (!string.IsNullOrEmpty(guessed) && nameIsDefault)
            {
                TxtTileName.Text = guessed;
                _lastName = guessed;
                RenameFast();
            }

            SaveTile();
            QueueInstall();

            string iconNote = iconed ? "，磁贴图已自动换成它的图标" : "";
            SetStatus("已记下" + (isUrl ? "链接 " : (isDir ? "文件夹 " : "程序 "))
                      + cmd + (string.IsNullOrEmpty(guessed) ? "" : "，名字填成「" + guessed + "」")
                      + iconNote + "，后台正在更新容器包。");

            if (iconed && TilePusher.IsPackageInstalled(StudioPack.PackageName))
                PushTile(false);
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
                                SetStatus("不支持这种文件：" + f.Name
                                          + "（只认 exe / lnk / url，或直接拖文件夹）。");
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
                    if (!string.IsNullOrEmpty(text) && text.Trim().Length > 0)
                    {
                        TxtCommand.Text = text.Trim();
                        SaveTile();
                        QueueInstall();
                        SetStatus("已把拖入文本填进启动命令，后台正在更新容器包。");
                    }
                }
            }
            catch (Exception ex) { SetStatus("拖入失败：" + ex.Message); }
        }

        private static async System.Threading.Tasks.Task<string> ResolveShortcutIfNeededAsync(string path)
        {
            if (string.IsNullOrEmpty(path)) return path;
            bool lnk = path.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase);
            bool url = path.EndsWith(".url", StringComparison.OrdinalIgnoreCase);
            if (!lnk && !url) return path;
            return await System.Threading.Tasks.Task.Run(() => ShortcutResolver.Process(path));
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
            if (string.IsNullOrWhiteSpace(text)) return;
            if (TxtLog == null) return;
            TxtLog.Text = text;
        }
    }
}
