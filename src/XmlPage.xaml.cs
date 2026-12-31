using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
namespace TTTTileStudio
{
    public sealed partial class XmlPage : Page
    {
        private static string SaveErrSuffix()
        {
            string e = StudioStore.LastSaveError ?? "";
            return string.IsNullOrEmpty(e) ? "" : "：" + e;
        }
        private string _previewPath;
        private static readonly string[] Keys = { "large", "wide", "medium", "small" };
        private sealed class TextLine
        {
            public string Style;
            public string Text;
        }
        private readonly Dictionary<string, string> _images = new Dictionary<string, string>
        {
            { "large", "" }, { "wide", "" }, { "medium", "" }, { "small", "" }
        };
        private readonly Dictionary<string, List<TextLine>> _lines = new Dictionary<string, List<TextLine>>
        {
            { "large", new List<TextLine>() }, { "wide", new List<TextLine>() },
            { "medium", new List<TextLine>() }, { "small", new List<TextLine>() }
        };
        private string _sel = "large";
        private static string DefaultSizeKey()
        {
            try
            {
                var s = SettingsStore.Load();
                string k = s.HomeLastSize ?? "";
                if (k == "large" || k == "wide" || k == "medium" || k == "small") return k;
            }
            catch { }
            return "large";
        }
        private readonly Dictionary<string, string> _aligns = new Dictionary<string, string>
        {
            { "large", "center" }, { "wide", "center" }, { "medium", "center" }, { "small", "center" }
        };
        private bool _loading = true;
        private bool _syncingRows;
        private TextBox _lastBox;
        private TileContent _content = new TileContent();
        private bool _xmlUserEdited;
        private bool _formStale;
        private bool _settingXml;
        private int _tileId;
        private bool _editDynGroup;
        private int _pendingSaveId;
        private Microsoft.UI.Dispatching.DispatcherQueueTimer _saveTimer;
        public XmlPage()
        {
            InitializeComponent();
            Loaded += delegate { Init(); };
            Unloaded += delegate { CancelSaveSoon(); };
        }
        private void Init()
        {
            _loading = true;
            var cfg = StudioStore.Load();
            CmbTarget.Items.Clear();
            foreach (var t in cfg.Tiles)
                CmbTarget.Items.Add(new ComboBoxItem { Content = StudioStore.ShowName(t), Tag = t.Id });
            if (CmbTarget.Items.Count == 0)
                CmbTarget.Items.Add(new ComboBoxItem { Content = "还没有磁贴", Tag = 1 });
            for (int i = 0; i < CmbTarget.Items.Count; i++)
            {
                var it = CmbTarget.Items[i] as ComboBoxItem;
                if (it != null && (int)it.Tag == App.SelectedTileId) { CmbTarget.SelectedIndex = i; break; }
            }
            if (CmbTarget.SelectedIndex < 0) CmbTarget.SelectedIndex = 0;
            _loading = false;
            LoadFromTile();
            try { PivotRoot.SelectedIndex = 0; } catch { }
            RunSelfTest();
        }
        private void RunSelfTest()
        {
            string mode = Environment.GetEnvironmentVariable("TTT_XML_TEST") ?? "";
            if (mode != "1" && mode != "2" && mode != "3") return;
            if (mode == "3")
            {
                try { PivotRoot.SelectedIndex = 1; } catch { }
                return;
            }
            Select("large");
            _lines["large"].Add(new TextLine { Style = "subtitle", Text = "标题演示" });
            _lines["large"].Add(new TextLine { Style = "base", Text = "副标题演示" });
            _lines["large"].Add(new TextLine { Style = "default", Text = "正文演示文字" });
            _lines["large"].Add(new TextLine { Style = "captionSubtle", Text = "不明显一行" });
            RebuildRows();
            UpdatePreview();
            RebuildXml();
            try
            {
                App.NoWrite(Path.Combine(StudioStore.DataDir, "xmltest.txt"), TxtXml.Text);
            }
            catch { }
            if (Environment.GetEnvironmentVariable("TTT_XML_TEST") == "2")
            {
                try { PivotRoot.SelectedIndex = 1; } catch { }
            }
        }
        private void OnLoadClick(object sender, RoutedEventArgs e)
        {
            if (!SaveNow()) return;
            CancelSaveSoon();
            LoadFromTile();
        }
        private void OnTargetChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_loading) return;
            var it = CmbTarget.SelectedItem as ComboBoxItem;
            if (it == null) return;
            SaveNow();
            CancelSaveSoon();
            App.SelectedTileId = (int)it.Tag;
            try { var ms = SettingsStore.Load(); ms.HomeLastTileId = App.SelectedTileId; ms.HomeMemoryUsed = true; SettingsStore.Save(ms); } catch { }
            LoadFromTile();
        }
        private void LoadFromTile()
        {
            _tileId = App.SelectedTileId;
            _loading = true;
            var cfg = StudioStore.Load();
            var t = cfg.Find(App.SelectedTileId);
            foreach (string k in Keys)
            {
                string baseImg = "";
                try
                {
                    bool dyn = SlideEngine.DynamicOn(SlideEngine.Load(), App.SelectedTileId);
                    _editDynGroup = dyn;
                    string own = dyn ? t?.ImageOf(k) : t?.StaticImageOf(k);
                    string other = dyn ? t?.StaticImageOf(k) : t?.ImageOf(k);
                    baseImg = !string.IsNullOrEmpty(own) && File.Exists(own) && !Placeholder.IsFile(own) ? own
                        : (!string.IsNullOrEmpty(other) && File.Exists(other) && !Placeholder.IsFile(other) ? other : "");
                }
                catch { baseImg = ""; }
                SetImage(k, baseImg);
                _lines[k].Clear();
            }
            _content = TileContentStore.Load(App.SelectedTileId);
            foreach (string k in Keys)
            {
                foreach (var dto in _content.LinesOf(k))
                    _lines[k].Add(new TextLine { Style = dto.Style ?? "default", Text = dto.Text ?? "" });
            }
            _xmlUserEdited = _content.XmlDirty && !string.IsNullOrWhiteSpace(_content.Xml);
            _formStale = false;
            bool guard = _loading;
            _loading = true;
            foreach (string k in Keys) _aligns[k] = _content.AlignOf(k);
            SelectAlignCombo();
            _loading = guard;
            bool pushedNow = _content.Pushed;
            try { pushedNow = pushedNow && SlideEngine.DynamicOn(SlideEngine.Load(), App.SelectedTileId); } catch { }
            TxtTargetTip.Text = t != null
                ? ("当前：" + StudioStore.ShowName(t) + (pushedNow ? " · 已推送" : ""))
                : "这块还没建立";
            _loading = false;
            _sel = DefaultSizeKey();
            Select(_sel);
            if (_xmlUserEdited) SetXmlText(_content.Xml);
            else RebuildXml();
            UpdateXmlState();
        }
        private TileContent Collect()
        {
            var c = _content ?? new TileContent();
            c.Lines = new Dictionary<string, List<TextLineDto>>();
            foreach (string k in Keys)
            {
                var list = new List<TextLineDto>();
                foreach (var l in _lines[k])
                    list.Add(new TextLineDto { Style = l.Style ?? "default", Text = l.Text ?? "" });
                c.Lines[k] = list;
            }
            c.Xml = TxtXml != null ? (TxtXml.Text ?? "") : "";
            c.XmlDirty = _xmlUserEdited;
            foreach (string k in Keys) c.SetAlign(k, _aligns[k]);
            return c;
        }
        private bool SaveNow()
        {
            return SaveNow(_tileId);
        }
        private bool SaveNow(int tileId)
        {
            if (_loading || tileId <= 0 || tileId != _tileId) return true;
            bool ok = true;
            try
            {
                _content = Collect();
                if (!TileContentStore.Save(tileId, _content)) ok = false;
            }
            catch { ok = false; }
            try
            {
                var cfg = StudioStore.Load();
                var t = cfg.Find(tileId);
                if (t != null)
                {
                    bool dynNow = _editDynGroup;
                    try { dynNow = SlideEngine.DynamicOn(SlideEngine.Load(), tileId); } catch { }
                    bool changed = false;
                    foreach (string k in Keys)
                    {
                        string p = _images[k] ?? "";
                        string cur = dynNow ? (t.ImageOf(k) ?? "") : (t.StaticImageOf(k) ?? "");
                        if (cur != p)
                        {
                            if (dynNow) t.SetImage(k, p); else t.SetStaticImage(k, p);
                            changed = true;
                        }
                    }
                    if (changed && !StudioStore.Save(cfg)) ok = false;
                }
            }
            catch { ok = false; }
            if (!ok) TxtStatus.Text = "保存失败" + SaveErrSuffix();
            return ok;
        }
        private void SaveSoon()
        {
            try
            {
                if (_saveTimer == null)
                {
                    _saveTimer = DispatcherQueue.CreateTimer();
                    _saveTimer.Interval = TimeSpan.FromMilliseconds(600);
                    _saveTimer.IsRepeating = false;
                    _saveTimer.Tick += delegate
                    {
                        _saveTimer.Stop();
                        int id = _pendingSaveId;
                        _pendingSaveId = 0;
                        if (id > 0) SaveNow(id);
                    };
                }
                _pendingSaveId = _tileId;
                _saveTimer.Stop();
                _saveTimer.Start();
            }
            catch { }
        }
        private void CancelSaveSoon()
        {
            _pendingSaveId = 0;
            try { if (_saveTimer != null) _saveTimer.Stop(); } catch { }
        }
        protected override void OnNavigatedFrom(Microsoft.UI.Xaml.Navigation.NavigationEventArgs e)
        {
            SaveNow();
            CancelSaveSoon();
            base.OnNavigatedFrom(e);
        }
        private void OnSizeChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_loading) return;
            var it = CmbSize.SelectedItem as ComboBoxItem;
            if (it == null) return;
            Select(it.Tag as string);
        }
        private void Select(string key)
        {
            if (string.IsNullOrEmpty(key)) return;
            _sel = key;
            bool guard = _loading;
            _loading = true;
            for (int i = 0; i < CmbSize.Items.Count; i++)
            {
                var ci = CmbSize.Items[i] as ComboBoxItem;
                if (ci != null && (ci.Tag as string) == key)
                {
                    if (CmbSize.SelectedIndex != i) CmbSize.SelectedIndex = i;
                    break;
                }
            }
            SelectAlignCombo();
            _loading = guard;
            RebuildRows();
            UpdatePreview();
        }
        private void OnPivotChanged(object sender, SelectionChangedEventArgs e)
        {
            if (PivotRoot != null && PivotRoot.SelectedIndex == 1
                && TxtXml != null && string.IsNullOrWhiteSpace(TxtXml.Text))
            {
                RebuildXml();
            }
            UpdateXmlState();
        }
        private void UpdatePreview()
        {
            if (PreviewBox == null) return;
            double w, h;
            switch (_sel)
            {
                case "wide": w = 390; h = 190; break;
                case "medium": w = 280; h = 280; break;
                case "small": w = 180; h = 180; break;
                default: w = 390; h = 390; break;
            }
            PreviewBox.Width = w;
            PreviewBox.Height = h;
            string p;
            bool has = _images.TryGetValue(_sel, out p) && !string.IsNullOrEmpty(p) && File.Exists(p);
            if (has)
            {
                try
                {
                    if (_previewPath != p)
                    {
                        PreviewImage.Source = new BitmapImage
                        {
                            UriSource = new Uri(p),
                            CreateOptions = BitmapCreateOptions.IgnoreImageCache
                        };
                        _previewPath = p;
                    }
                }
                catch { PreviewImage.Source = null; has = false; _previewPath = null; }
            }
            else
            {
                PreviewImage.Source = null;
                _previewPath = null;
            }
            PreviewTextPanel.Children.Clear();
            double scale = w / 310.0;
            var ta = _aligns[_sel] == "left" ? TextAlignment.Left : TextAlignment.Center;
            foreach (var l in _lines[_sel])
            {
                if (string.IsNullOrWhiteSpace(l.Text)) continue;
                PreviewTextPanel.Children.Add(BuildPreviewLine(l.Style, l.Text.Trim(), w, scale, ta));
            }
        }
        private static TextBlock BuildPreviewLine(string style, string text, double boxWidth,
                                                  double scale, TextAlignment ta)
        {
            double size;
            double opacity = 1.0;
            var weight = Microsoft.UI.Text.FontWeights.Normal;
            switch (style)
            {
                case "subtitle":
                    size = 30; weight = Microsoft.UI.Text.FontWeights.SemiLight; break;
                case "base":
                    size = 21; weight = Microsoft.UI.Text.FontWeights.SemiBold; break;
                case "captionSubtle":
                    size = 15; opacity = 0.62; break;
                default:
                    size = 16; break;
            }
            return new TextBlock
            {
                Text = text,
                FontSize = Math.Max(8, size * scale),
                FontWeight = weight,
                Foreground = new SolidColorBrush(Microsoft.UI.Colors.White),
                Opacity = opacity,
                TextAlignment = ta,
                TextWrapping = TextWrapping.Wrap,
                MaxWidth = Math.Max(40, boxWidth - 16)
            };
        }
        private void SelectAlignCombo()
        {
            if (CmbTextAlign == null) return;
            string cur = _aligns[_sel];
            for (int i = 0; i < CmbTextAlign.Items.Count; i++)
            {
                var it = CmbTextAlign.Items[i] as ComboBoxItem;
                if (it != null && (it.Tag as string) == cur)
                {
                    if (CmbTextAlign.SelectedIndex != i) CmbTextAlign.SelectedIndex = i;
                    return;
                }
            }
            if (CmbTextAlign.SelectedIndex != 0) CmbTextAlign.SelectedIndex = 0;
        }
        private void OnTextAlignChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_loading) return;
            var it = CmbTextAlign.SelectedItem as ComboBoxItem;
            string a = (it != null ? it.Tag as string : "") ?? "center";
            _aligns[_sel] = a == "left" ? "left" : "center";
            RebuildXml();
            UpdatePreview();
            if (!SaveNow()) return;
        }
        private static string StyleLabel(string style)
        {
            switch (style)
            {
                case "subtitle": return "标题";
                case "base": return "副标题";
                case "captionSubtle": return "不明显";
            }
            return "正文";
        }
        private void RebuildRows()
        {
            if (TextPanel == null) return;
            _syncingRows = true;
            TextPanel.Children.Clear();
            _lastBox = null;
            var list = _lines[_sel];
            foreach (var line in list)
                TextPanel.Children.Add(BuildRow(line));
            _syncingRows = false;
        }
        private Grid BuildRow(TextLine line)
        {
            var row = new Grid { ColumnSpacing = 6 };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(58) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var tag = new TextBlock
            {
                Text = StyleLabel(line.Style),
                FontSize = 12,
                Opacity = 0.62,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(2, 0, 0, 0)
            };
            Grid.SetColumn(tag, 0);
            row.Children.Add(tag);
            var arrows = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 2,
                VerticalAlignment = VerticalAlignment.Center
            };
            var up = new Button
            {
                Content = "\u25B2", FontSize = 9, MinWidth = 0, Padding = new Thickness(7, 3, 7, 3),
                VerticalAlignment = VerticalAlignment.Center,
                Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
                BorderThickness = new Thickness(0)
            };
            up.Click += delegate { MoveLine(line, -1); };
            arrows.Children.Add(up);
            var down = new Button
            {
                Content = "\u25BC", FontSize = 9, MinWidth = 0, Padding = new Thickness(7, 3, 7, 3),
                VerticalAlignment = VerticalAlignment.Center,
                Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
                BorderThickness = new Thickness(0)
            };
            down.Click += delegate { MoveLine(line, 1); };
            arrows.Children.Add(down);
            Grid.SetColumn(arrows, 1);
            row.Children.Add(arrows);
            var box = new TextBox
            {
                Text = line.Text ?? "",
                VerticalAlignment = VerticalAlignment.Center
            };
            box.TextChanged += delegate
            {
                if (_syncingRows) return;
                line.Text = box.Text ?? "";
                UpdatePreview();
                RebuildXml();
            };
            Grid.SetColumn(box, 2);
            row.Children.Add(box);
            _lastBox = box;
            var del = new Button
            {
                Content = new FontIcon { Glyph = "\uE74D", FontSize = 13 },
                MinWidth = 0, Padding = new Thickness(9, 6, 9, 6),
                VerticalAlignment = VerticalAlignment.Center,
                Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
                BorderThickness = new Thickness(0)
            };
            del.Click += delegate { RemoveLine(line); };
            Grid.SetColumn(del, 3);
            row.Children.Add(del);
            return row;
        }
        private void OnAddText(object sender, RoutedEventArgs e)
        {
            string style = (sender as FrameworkElement)?.Tag as string;
            if (string.IsNullOrEmpty(style)) return;
            _lines[_sel].Add(new TextLine { Style = style, Text = "" });
            RebuildRows();
            UpdatePreview();
            RebuildXml();
            if (_lastBox != null)
            {
                try { _lastBox.Focus(FocusState.Programmatic); } catch { }
            }
        }
        private void RemoveLine(TextLine line)
        {
            _lines[_sel].Remove(line);
            RebuildRows();
            UpdatePreview();
            RebuildXml();
        }
        private void MoveLine(TextLine line, int delta)
        {
            var list = _lines[_sel];
            int from = list.IndexOf(line);
            int to = from + delta;
            if (from < 0 || to < 0 || to >= list.Count) return;
            list.RemoveAt(from);
            list.Insert(to, line);
            RebuildRows();
            UpdatePreview();
            RebuildXml();
        }
        private void OnClearTextClick(object sender, RoutedEventArgs e)
        {
            if (_lines[_sel].Count == 0)
            {
                TxtStatus.Text = "这一档没有叠加文字";
                return;
            }
            _lines[_sel].Clear();
            RebuildRows();
            UpdatePreview();
            RebuildXml();
        }
        private void OnSyncTextsClick(object sender, RoutedEventArgs e)
        {
            var src = _lines[_sel];
            string align = _aligns[_sel];
            foreach (string k in Keys)
            {
                if (k == _sel) continue;
                _lines[k].Clear();
                foreach (var l in src)
                    _lines[k].Add(new TextLine { Style = l.Style, Text = l.Text });
                _aligns[k] = align;
            }
            RebuildRows();
            UpdatePreview();
            RebuildXml();
            if (!SaveNow()) return;
        }
        private async void OnPickClick(object sender, RoutedEventArgs e)
        {
            string path = await NativePicker.PickImageAsync();
            if (string.IsNullOrEmpty(path)) return;
            SetImage(_sel, path);
            UpdatePreview();
            RebuildXml();
            SaveNow();
        }
        private void OnTuneClick(object sender, RoutedEventArgs e) { _ = TuneAsync(_sel); }
        private void OnRemoveImageClick(object sender, RoutedEventArgs e)
        {
            string p;
            if (!_images.TryGetValue(_sel, out p) || string.IsNullOrEmpty(p))
            {
                TxtStatus.Text = NameOf(_sel) + " 这一档没有图";
                return;
            }
            SetImage(_sel, "");
            UpdatePreview();
            RebuildXml();
            if (!SaveNow()) return;
        }
        private static readonly string[] _imgExts = { ".png", ".jpg", ".jpeg", ".bmp", ".gif", ".webp", ".tif", ".tiff" };
        private static bool IsImageFile(string path)
        {
            try { return Array.IndexOf(_imgExts, Path.GetExtension(path).ToLowerInvariant()) >= 0; }
            catch { return false; }
        }
        private void OnSlotDragOver(object sender, Microsoft.UI.Xaml.DragEventArgs e)
        {
            bool ok = e.DataView.Contains(Windows.ApplicationModel.DataTransfer.StandardDataFormats.StorageItems);
            e.AcceptedOperation = ok ? Windows.ApplicationModel.DataTransfer.DataPackageOperation.Copy
                                     : Windows.ApplicationModel.DataTransfer.DataPackageOperation.None;
            if (ok)
            {
                PreviewBox.Opacity = 0.75;
                PreviewRing.BorderBrush = new SolidColorBrush(Microsoft.UI.Colors.DodgerBlue);
                PreviewRing.BorderThickness = new Thickness(3);
            }
            e.Handled = true;
        }
        private void OnSlotDragLeave(object sender, Microsoft.UI.Xaml.DragEventArgs e)
        {
            PreviewBox.Opacity = 1.0;
            PreviewRing.BorderBrush = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
            PreviewRing.BorderThickness = new Thickness(3);
        }
        private async void OnSlotDrop(object sender, Microsoft.UI.Xaml.DragEventArgs e)
        {
            string key = _sel;
            PreviewBox.Opacity = 1.0;
            PreviewRing.BorderBrush = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
            PreviewRing.BorderThickness = new Thickness(3);
            try
            {
                if (!e.DataView.Contains(Windows.ApplicationModel.DataTransfer.StandardDataFormats.StorageItems))
                    return;
                var items = await e.DataView.GetStorageItemsAsync();
                foreach (var it in items)
                {
                    var f = it as Windows.Storage.StorageFile;
                    if (f == null || !IsImageFile(f.Path)) continue;
                    Select(key);
                    SetImage(key, f.Path);
                    UpdatePreview();
                    RebuildXml();
                    if (!SaveNow()) return;
                    await TuneAsync(key);
                    return;
                }
                TxtStatus.Text = "没有可用的图片文件";
            }
            catch (Exception ex)
            {
                TxtStatus.Text = "拖放失败：" + ex.Message;
            }
        }
        private static string NameOf(string key)
        {
            switch (key)
            {
                case "large": return "大磁贴";
                case "wide": return "宽磁贴";
                case "medium": return "中磁贴";
                case "small": return "小磁贴";
            }
            return key ?? "?";
        }
        private static string SizeText(string key)
        {
            switch (key)
            {
                case "large": return "310×310";
                case "wide": return "310×150";
                case "medium": return "150×150";
                case "small": return "71×71";
            }
            return "";
        }
        private static Brush AccentBrush()
        {
            try { return (Brush)Application.Current.Resources["AccentFillColorDefaultBrush"]; }
            catch { }
            return new SolidColorBrush(Windows.UI.Color.FromArgb(0xFF, 0x4C, 0xC2, 0xFF));
        }
        private static double AspectOf(string key)
        {
            return key == "wide" ? 310.0 / 150.0 : 1.0;
        }
        private string TilesDir()
        {
            string d = Path.Combine(StudioStore.DataDir, "tiles", "T" + App.SelectedTileId);
            Directory.CreateDirectory(d);
            return d;
        }
        private string CropPath(string key)
        {
            return Path.Combine(TilesDir(),
                "crop_" + key + "_" + DateTime.Now.ToString("yyyyMMdd_HHmmss_fff") + ".png");
        }
        private async Task TuneAsync(string key)
        {
            if (string.IsNullOrEmpty(key)) return;
            string cur;
            if (!_images.TryGetValue(key, out cur) || string.IsNullOrEmpty(cur) || !File.Exists(cur))
            {
                TxtStatus.Text = NameOf(key) + " 这一档还没有图";
                return;
            }
            var d = new CropDialog(cur, CropPath(key),
                "调整 " + NameOf(key) + "只改这一档", AspectOf(key));
            d.XamlRoot = this.XamlRoot;
            var r = await d.ShowAsync();
            if (r != ContentDialogResult.Primary || !File.Exists(d.ResultPath)) return;
            SetImage(key, d.ResultPath);
            UpdatePreview();
            RebuildXml();
            if (!SaveNow()) return;
        }
        private void SetImage(string key, string path)
        {
            _images[key] = path ?? "";
        }
        private void OnRebuildXmlClick(object sender, RoutedEventArgs e)
        {
            RebuildXml(true);
        }
        private void OnCopyXmlClick(object sender, RoutedEventArgs e)
        {
            try
            {
                var dp = new Windows.ApplicationModel.DataTransfer.DataPackage();
                dp.SetText(TxtXml.Text ?? "");
                Windows.ApplicationModel.DataTransfer.Clipboard.SetContent(dp);
            }
            catch (Exception ex) { TxtStatus.Text = "复制失败：" + ex.Message; }
        }
        private async void OnPasteXmlClick(object sender, RoutedEventArgs e)
        {
            try
            {
                var view = Windows.ApplicationModel.DataTransfer.Clipboard.GetContent();
                if (!view.Contains(Windows.ApplicationModel.DataTransfer.StandardDataFormats.Text))
                {
                    TxtStatus.Text = "剪贴板里没有文字。";
                    return;
                }
                string text = await view.GetTextAsync();
                if (string.IsNullOrEmpty(text)) { TxtStatus.Text = "剪贴板里没有文字。"; return; }
                SetXmlText(text);
                _xmlUserEdited = true;
                UpdateXmlState();
                SaveSoon();
            }
            catch (Exception ex) { TxtStatus.Text = "粘贴失败：" + ex.Message; }
        }
        private void RebuildXml(bool force = false)
        {
            if (TxtXml == null) return;
            if (_xmlUserEdited && !force)
            {
                _formStale = true;
                UpdateXmlState();
                return;
            }
            bool showName = false;
            try { var tt = StudioStore.Load().Find(App.SelectedTileId); if (tt != null) showName = tt.ShowTileName; } catch { }
            SetXmlText(TilePusher.BuildXmlEx(
                _images["large"], _images["wide"], _images["medium"], _images["small"],
                LinesOf("large"), LinesOf("wide"), LinesOf("medium"), LinesOf("small"),
                _aligns["large"], _aligns["wide"], _aligns["medium"], _aligns["small"], showName));
            _xmlUserEdited = false;
            _formStale = false;
            UpdateXmlState();
            SaveSoon();
        }
        private void SetXmlText(string xml)
        {
            _settingXml = true;
            try { TxtXml.Text = xml ?? ""; } catch { }
            _settingXml = false;
        }
        private void OnXmlTextChanged(object sender, TextChangedEventArgs e)
        {
            if (_settingXml || _loading) return;
            _xmlUserEdited = true;
            UpdateXmlState();
            SaveSoon();
        }
        private void UpdateXmlState()
        {
            if (TxtXmlState == null) return;
            TxtXmlState.Text = _xmlUserEdited
                ? (_formStale ? "手动编辑（表单有未重建的改动）" : "手动编辑")
                : "由表单生成";
        }
        private IList<TileTextLine> LinesOf(string key)
        {
            var list = new List<TileTextLine>();
            foreach (var l in _lines[key])
                list.Add(new TileTextLine(l.Style, l.Text));
            return list;
        }
        private async void OnPushClick(object sender, RoutedEventArgs e)
        {
            if (!TilePusher.IsTileInstalled(StudioPack.PackageName, App.SelectedTileId))
            {
                TxtStatus.Text = "容器包未安装";
                return;
            }
            int pushTileId = _tileId > 0 ? _tileId : App.SelectedTileId;
            bool dynAtPush = _editDynGroup;
            try { dynAtPush = SlideEngine.DynamicOn(SlideEngine.Load(), pushTileId); } catch { }
            string aumid = TilePusher.Aumid(StudioPack.PackageName, pushTileId);
            bool userEdited = _xmlUserEdited;
            string xmlText = TxtXml.Text;
            TxtStatus.Text = "";
            var res = await Task.Run(delegate
            {
                string err2 = "";
                bool ok2;
                string extra2 = "";
                try
                {
                    if (userEdited)
                    {
                        ok2 = TilePusher.PushRaw(aumid, xmlText, out err2);
                    }
                    else
                    {
                        var cfg0 = StudioStore.Load();
                        var t0 = cfg0.Find(pushTileId);
                        if (t0 != null)
                        {
                            bool ch = false;
                            foreach (string k in Keys)
                            {
                                string p = _images[k] ?? "";
                                string cur = dynAtPush ? (t0.ImageOf(k) ?? "") : (t0.StaticImageOf(k) ?? "");
                                if (cur != p) { if (dynAtPush) t0.SetImage(k, p); else t0.SetStaticImage(k, p); ch = true; }
                            }
                            if (ch) StudioStore.Save(cfg0);
                        }
                        if (dynAtPush)
                        {
                            ok2 = SlideEngine.PushDynamicLayer(pushTileId, out err2);
                        }
                        else
                        {
                            var cfgA = StudioStore.Load();
                            var tileA = cfgA.Find(pushTileId);
                            string seA = "";
                            bool wrote = tileA != null && StaticTiles.WriteForTile(pushTileId, tileA, out seA, null, false);
                            if (wrote) PackQueue.Queue();
                            else err2 = "静态图未更新：" + seA;
                            ok2 = wrote;
                        }
                    }
                    if (ok2 && userEdited)
                    {
                        var cfgB = StudioStore.Load();
                        var tB = cfgB.Find(pushTileId);
                        if (tB != null)
                        {
                            bool ch2 = false;
                            foreach (string k in Keys)
                            {
                                string p = _images[k] ?? "";
                                string cur2 = dynAtPush ? (tB.ImageOf(k) ?? "") : (tB.StaticImageOf(k) ?? "");
                                if (cur2 != p) { if (dynAtPush) tB.SetImage(k, p); else tB.SetStaticImage(k, p); ch2 = true; }
                            }
                            if (ch2) StudioStore.Save(cfgB);
                        }
                        if (!dynAtPush)
                        {
                            var cfgC = StudioStore.Load();
                            var tileC = cfgC.Find(pushTileId);
                            string seC;
                            if (tileC != null && StaticTiles.WriteForTile(pushTileId, tileC, out seC, null, false)) PackQueue.Queue();
                        }
                    }
                }
                catch (Exception ex2) { ok2 = false; err2 = ex2.Message; }
                return new { ok = ok2, err = err2, extra = extra2, tid = pushTileId, xml = xmlText };
            });
            if (_tileId > 0 && pushTileId != _tileId) return;
            if (res.ok)
            {
                try
                {
                    _content = Collect();
                    TileContentStore.MarkPushed(pushTileId, _content);
                    TxtTargetTip.Text = "当前：" + StudioStore.NameOf(pushTileId);
                }
                catch { }
                try { File.WriteAllText(Path.Combine(StudioStore.DataDir, "last-tile.xml"), res.xml); } catch { }
            }
            TxtStatus.Text = res.ok
                ? (string.IsNullOrEmpty(res.extra) ? "" : "推送不完整" + res.extra)
                : "推送失败：" + res.err;
        }
        private string NewestTileImage()
        {
            try
            {
                string best = "";
                DateTime bestT = DateTime.MinValue;
                foreach (string f in Directory.GetFiles(TilesDir(), "*.png"))
                {
                    if (Placeholder.IsFile(f)) continue;
                    var fi = new FileInfo(f);
                    if (fi.LastWriteTime > bestT) { bestT = fi.LastWriteTime; best = f; }
                }
                return best;
            }
            catch { return ""; }
        }
        private void OnResetClick(object sender, RoutedEventArgs e)
        {
            var cfg = StudioStore.Load();
            var t = cfg.Find(App.SelectedTileId);
            if (t == null) { TxtStatus.Text = "这块磁贴还没建立。"; return; }
            foreach (string k in Keys) { _lines[k].Clear(); _aligns[k] = "center"; }
            _xmlUserEdited = false;
            _formStale = false;
            SelectAlignCombo();
            RebuildRows();
            bool made = false;
            string src = StaticTiles.IconSourceOf(t);
            if (!string.IsNullOrEmpty(src))
            {
                string l, w, m, s;
                made = AppIcon.GeneratePerSize(src, TilesDir(),
                    t.RatioOf("large"), t.RatioOf("wide"), t.RatioOf("medium"), t.RatioOf("small"),
                    out l, out w, out m, out s, t.IconBg);
                if (made)
                {
                    SetImage("large", l);
                    SetImage("wide", w);
                    SetImage("medium", m);
                    SetImage("small", s);
                }
            }
            string note;
            if (made)
            {
                note = "，图片已重新生成";
            }
            else
            {
                string fallback = NewestTileImage();
                if (!string.IsNullOrEmpty(fallback))
                {
                    foreach (string k in Keys) SetImage(k, fallback);
                    note = "，图片已恢复为 " + Path.GetFileName(fallback);
                }
                else
                {
                    foreach (string k in Keys) SetImage(k, "");
                    note = "，没有可用的图";
                }
            }
            UpdatePreview();
            RebuildXml();
            bool saved = SaveNow();
            if (!saved)
            {
                TxtStatus.Text = "重置保存失败：配置或自定义内容无法写入" + note;
            }
            else if (TilePusher.IsTileInstalled(StudioPack.PackageName, App.SelectedTileId))
            {
                OnPushClick(this, null);
                if (!string.IsNullOrEmpty(TxtStatus.Text) && (TxtStatus.Text.Contains("失败") || TxtStatus.Text.Contains("不完整")))
                    TxtStatus.Text = TxtStatus.Text;
                else TxtStatus.Text = "";
            }
            else if (note.Contains("没有"))
            {
                TxtStatus.Text = "重置了，但" + note;
            }
        }
        private void OnClearTileClick(object sender, RoutedEventArgs e)
        {
            string err;
            string aumid = TilePusher.Aumid(StudioPack.PackageName, App.SelectedTileId);
            bool ok = TilePusher.Clear(aumid, out err);
            if (ok)
            {
                TileContentStore.MarkCleared(App.SelectedTileId);
                try { SlideEngine.RequestReload(); } catch { }
                TxtTargetTip.Text = "当前：" + StudioStore.NameOf(App.SelectedTileId);
            }
            TxtStatus.Text = ok ? "" : "清除失败：" + err;
        }
    }
}
