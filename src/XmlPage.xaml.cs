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

        private readonly Dictionary<string, string> _aligns = new Dictionary<string, string>
        {
            { "large", "center" }, { "wide", "center" }, { "medium", "center" }, { "small", "center" }
        };
        private bool _loading = true;
        private bool _syncingRows;
        private TextBox _lastBox;

        private TileContent _content = new TileContent();
        private bool _xmlUserEdited;
        private bool _settingXml;
        private Microsoft.UI.Dispatching.DispatcherQueueTimer _saveTimer;

        public XmlPage()
        {
            InitializeComponent();
            Loaded += delegate { Init(); };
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
            SaveNow();
            LoadFromTile();
            TxtStatus.Text = "已重新读取" + StudioStore.NameOf(App.SelectedTileId) + "的图和编辑状态。";
        }

        private void OnTargetChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_loading) return;
            var it = CmbTarget.SelectedItem as ComboBoxItem;
            if (it == null) return;
            SaveNow();
            App.SelectedTileId = (int)it.Tag;
            LoadFromTile();
        }

        private void LoadFromTile()
        {
            _loading = true;
            var cfg = StudioStore.Load();
            var t = cfg.Find(App.SelectedTileId);

            foreach (string k in Keys)
            {
                SetImage(k, t != null ? t.ImageOf(k) : "");
                _lines[k].Clear();
            }

            _content = TileContentStore.Load(App.SelectedTileId);
            foreach (string k in Keys)
            {
                foreach (var dto in _content.LinesOf(k))
                    _lines[k].Add(new TextLine { Style = dto.Style ?? "default", Text = dto.Text ?? "" });
            }
            _xmlUserEdited = _content.XmlDirty && !string.IsNullOrWhiteSpace(_content.Xml);

            bool guard = _loading;
            _loading = true;
            foreach (string k in Keys) _aligns[k] = _content.AlignOf(k);
            SelectAlignCombo();
            _loading = guard;

            TxtTargetTip.Text = t != null
                ? ("当前：" + StudioStore.ShowName(t) + (_content.Pushed ? " · 已推送" : ""))
                : "这块还没建立";
            _loading = false;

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

        private void SaveNow()
        {
            if (_loading) return;
            try
            {
                _content = Collect();
                TileContentStore.Save(App.SelectedTileId, _content);

                var cfg = StudioStore.Load();
                var t = cfg.Find(App.SelectedTileId);
                if (t != null)
                {
                    bool changed = false;
                    foreach (string k in Keys)
                    {
                        string p = _images[k] ?? "";
                        if ((t.ImageOf(k) ?? "") != p) { t.SetImage(k, p); changed = true; }
                    }
                    if (changed) StudioStore.Save(cfg);
                }
            }
            catch { }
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
                        SaveNow();
                    };
                }
                _saveTimer.Stop();
                _saveTimer.Start();
            }
            catch { }
        }

        protected override void OnNavigatedFrom(Microsoft.UI.Xaml.Navigation.NavigationEventArgs e)
        {
            base.OnNavigatedFrom(e);
            SaveNow();
        }

        private void OnSlotTapped(object sender, TappedRoutedEventArgs e)
        {
            var b = sender as FrameworkElement;
            if (b == null) return;
            Select(b.Tag as string);
        }

        private void Select(string key)
        {
            if (string.IsNullOrEmpty(key)) return;
            _sel = key;

            foreach (string k in Keys)
            {
                var ring = RingOf(k);
                if (ring == null) continue;
                bool on = k == key;
                ring.BorderBrush = on ? AccentBrush() : new SolidColorBrush(Microsoft.UI.Colors.Transparent);
                ring.BorderThickness = new Thickness(on ? 3 : 2);

                var lbl = LabelOf(k);
                if (lbl != null)
                {
                    lbl.Opacity = on ? 1.0 : 0.6;
                    lbl.FontWeight = on ? Microsoft.UI.Text.FontWeights.SemiBold
                                        : Microsoft.UI.Text.FontWeights.Normal;
                }
            }

            TxtEditorTitle.Text = "正在改：" + NameOf(key) + " " + SizeText(key) + "只改这一档";

            bool guard = _loading;
            _loading = true;
            SelectAlignCombo();
            _loading = guard;

            RebuildRows();
            UpdateCellInfo();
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
            TxtPreviewSize.Text = NameOf(_sel) + " " + SizeText(_sel);

            string p;
            bool has = _images.TryGetValue(_sel, out p) && !string.IsNullOrEmpty(p) && File.Exists(p);
            if (has)
            {
                try
                {
                    PreviewImage.Source = new BitmapImage
                    {
                        UriSource = new Uri(p),
                        CreateOptions = BitmapCreateOptions.IgnoreImageCache
                    };
                }
                catch { PreviewImage.Source = null; has = false; }
            }
            else
            {
                PreviewImage.Source = null;
            }
            PreviewEmpty.Visibility = has ? Visibility.Collapsed : Visibility.Visible;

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
            SaveNow();
            TxtStatus.Text = _aligns[_sel] == "left"
                ? NameOf(_sel) + " 的叠字改成靠左只改了这一档，点推送到磁贴生效。"
                : NameOf(_sel) + " 的叠字改成居中只改了这一档，点推送到磁贴生效。";
        }

        private void UpdateCellInfo()
        {
            string p;
            if (_images.TryGetValue(_sel, out p) && !string.IsNullOrEmpty(p) && File.Exists(p))
                TxtCellInfo.Text = Path.GetFileName(p);
            else
                TxtCellInfo.Text = "这一档还没图：点选图，或把图片直接拖到上面那块磁贴上";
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
            TxtNoText.Visibility = list.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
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
            ToolTipService.SetToolTip(up, "上移");
            up.Click += delegate { MoveLine(line, -1); };
            arrows.Children.Add(up);
            var down = new Button
            {
                Content = "\u25BC", FontSize = 9, MinWidth = 0, Padding = new Thickness(7, 3, 7, 3),
                VerticalAlignment = VerticalAlignment.Center,
                Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
                BorderThickness = new Thickness(0)
            };
            ToolTipService.SetToolTip(down, "下移");
            down.Click += delegate { MoveLine(line, 1); };
            arrows.Children.Add(down);
            Grid.SetColumn(arrows, 1);
            row.Children.Add(arrows);

            var box = new TextBox
            {
                Text = line.Text ?? "",
                PlaceholderText = "这一行的文字",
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
            ToolTipService.SetToolTip(del, "删掉这一行");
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
                TxtStatus.Text = "这一档本来就没有叠加文字。";
                return;
            }
            _lines[_sel].Clear();
            RebuildRows();
            UpdatePreview();
            RebuildXml();
            TxtStatus.Text = "已清空 " + NameOf(_sel) + " 的叠加文字，图还在。";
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
            SaveNow();
            TxtStatus.Text = "已把 " + NameOf(_sel) + " 的 " + src.Count + " 行文字和位置"
                           + (align == "left" ? "靠左" : "居中") + "同步到另外三档。";
        }

        private async void OnPickClick(object sender, RoutedEventArgs e)
        {
            string path = await NativePicker.PickImageAsync();
            if (string.IsNullOrEmpty(path)) return;
            SetImage(_sel, path);
            UpdateCellInfo();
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
                TxtStatus.Text = NameOf(_sel) + " 这一档本来就没有图。";
                return;
            }
            SetImage(_sel, "");
            UpdateCellInfo();
            UpdatePreview();
            RebuildXml();
            SaveNow();
            TxtStatus.Text = "已移除 " + NameOf(_sel) + " 的图文字没动；原图文件还在磁盘上，想恢复就重新选回来。";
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

            var slot = sender as Border;
            if (slot != null && ok)
            {

                slot.Opacity = 0.75;
                var ring = RingOf(slot.Tag as string);
                if (ring != null)
                {
                    ring.BorderBrush = new SolidColorBrush(Microsoft.UI.Colors.DodgerBlue);
                    ring.BorderThickness = new Thickness(3);
                }
            }
            e.Handled = true;
        }

        private void OnSlotDragLeave(object sender, Microsoft.UI.Xaml.DragEventArgs e)
        {
            var slot = sender as Border;
            if (slot == null) return;
            slot.Opacity = 1.0;
            var ring = RingOf(slot.Tag as string);
            if (ring != null)
            {
                bool on = (slot.Tag as string) == _sel;
                ring.BorderBrush = on ? AccentBrush() : new SolidColorBrush(Microsoft.UI.Colors.Transparent);
                ring.BorderThickness = new Thickness(on ? 3 : 2);
            }
        }

        private async void OnSlotDrop(object sender, Microsoft.UI.Xaml.DragEventArgs e)
        {
            var slot = sender as Border;
            if (slot == null) return;
            slot.Opacity = 1.0;
            string key = slot.Tag as string;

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
                    UpdateCellInfo();
                    UpdatePreview();
                    RebuildXml();
                    SaveNow();
                    TxtStatus.Text = "已拾取 " + NameOf(key) + "：" + Path.GetFileName(f.Path) + "，正在调取景…";
                    await TuneAsync(key);
                    return;
                }
                TxtStatus.Text = "拖进来的文件里没有图片支持 png/jpg/bmp/gif/webp。";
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

        private Border RingOf(string key)
        {
            switch (key)
            {
                case "large": return RingLarge;
                case "wide": return RingWide;
                case "medium": return RingMedium;
                case "small": return RingSmall;
            }
            return null;
        }

        private TextBlock LabelOf(string key)
        {
            switch (key)
            {
                case "large": return LblLarge;
                case "wide": return LblWide;
                case "medium": return LblMedium;
                case "small": return LblSmall;
            }
            return null;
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
                TxtStatus.Text = NameOf(key) + " 这一档还没有图：点选图，或把图片拖到上面那块磁贴上。";
                return;
            }

            var d = new CropDialog(cur, CropPath(key),
                "调整 " + NameOf(key) + "只改这一档", AspectOf(key));
            d.XamlRoot = this.XamlRoot;
            var r = await d.ShowAsync();
            if (r != ContentDialogResult.Primary || !File.Exists(d.ResultPath)) return;

            SetImage(key, d.ResultPath);
            UpdateCellInfo();
            UpdatePreview();
            RebuildXml();
            SaveNow();
            TxtStatus.Text = NameOf(key) + " 已重新取景，点推送到磁贴就生效。";
        }

        private void SetImage(string key, string path)
        {
            _images[key] = path ?? "";
            var img = ImageOf(key);
            if (img == null) return;
            if (string.IsNullOrEmpty(_images[key]) || !File.Exists(_images[key]))
            {
                img.Source = null;
                return;
            }
            try
            {
                img.Source = new BitmapImage
                {
                    UriSource = new Uri(_images[key]),
                    CreateOptions = BitmapCreateOptions.IgnoreImageCache
                };
            }
            catch { img.Source = null; }
        }

        private Microsoft.UI.Xaml.Controls.Image ImageOf(string key)
        {
            switch (key)
            {
                case "large": return PrevLarge;
                case "wide": return PrevWide;
                case "medium": return PrevMedium;
                case "small": return PrevSmall;
            }
            return null;
        }

        private void OnRebuildXmlClick(object sender, RoutedEventArgs e)
        {
            RebuildXml();
            TxtStatus.Text = "XML 已按当前表单重建。";
        }

        private void OnCopyXmlClick(object sender, RoutedEventArgs e)
        {
            try
            {
                var dp = new Windows.ApplicationModel.DataTransfer.DataPackage();
                dp.SetText(TxtXml.Text ?? "");
                Windows.ApplicationModel.DataTransfer.Clipboard.SetContent(dp);
                TxtStatus.Text = "XML 已复制到剪贴板。";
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
                TxtStatus.Text = "已粘贴进 XML 框，点推送到磁贴才会生效。";
            }
            catch (Exception ex) { TxtStatus.Text = "粘贴失败：" + ex.Message; }
        }

        private void RebuildXml()
        {
            if (TxtXml == null) return;
            SetXmlText(TilePusher.BuildXmlEx(
                _images["large"], _images["wide"], _images["medium"], _images["small"],
                LinesOf("large"), LinesOf("wide"), LinesOf("medium"), LinesOf("small"),
                _aligns["large"], _aligns["wide"], _aligns["medium"], _aligns["small"]));
            _xmlUserEdited = false;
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
                ? "手改状态：会跟着这块磁贴记住，只有动表单才会覆盖"
                : "由表单生成：动表单/图会自动重建";
        }

        private IList<TileTextLine> LinesOf(string key)
        {
            var list = new List<TileTextLine>();
            foreach (var l in _lines[key])
                list.Add(new TileTextLine(l.Style, l.Text));
            return list;
        }

        private void OnPushClick(object sender, RoutedEventArgs e)
        {
            if (!TilePusher.IsPackageInstalled(StudioPack.PackageName))
            {
                TxtStatus.Text = "容器包还没装：回主页点一次生成并安装。";
                return;
            }
            string err;
            string aumid = TilePusher.Aumid(StudioPack.PackageName, App.SelectedTileId);
            bool ok = TilePusher.PushRaw(aumid, TxtXml.Text, out err);

            string extra = "";
            if (ok)
            {
                var tile = StudioStore.Load().Find(App.SelectedTileId)
                           ?? new TileEntry { Id = App.SelectedTileId };
                tile.Large = _images["large"];
                tile.Wide = _images["wide"];
                tile.Medium = _images["medium"];
                tile.Small = _images["small"];
                string se;
                extra = StaticTiles.WriteForTile(App.SelectedTileId, tile, out se)
                    ? "；静态图也同步了关掉动态磁贴也有图"
                    : "；静态图未更新：" + se;

                _content = Collect();
                TileContentStore.MarkPushed(App.SelectedTileId, _content);
                TxtTargetTip.Text = "当前：" + StudioStore.NameOf(App.SelectedTileId) + " · 已推送";
            }

            TxtStatus.Text = ok
                ? "已推给" + StudioStore.NameOf(App.SelectedTileId) + "。四档各显示各的图和文字" + extra
                  + "；磁贴管理的动态开关也已同步为动态推送内容只有动态磁贴才显示"
                : "推送失败：" + err;
            try
            {
                File.WriteAllText(Path.Combine(StudioStore.DataDir, "last-tile.xml"), TxtXml.Text);
            }
            catch { }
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
                note = "四档图已按" + Path.GetFileName(src) + "重画";
            }
            else
            {
                string fallback = NewestTileImage();
                if (!string.IsNullOrEmpty(fallback))
                {
                    foreach (string k in Keys) SetImage(k, fallback);
                    note = "按目录里剩下的" + Path.GetFileName(fallback) + "恢复";
                }
                else
                {
                    foreach (string k in Keys) SetImage(k, "");
                    note = "找不到能用的图，图已清空，重新选图即可";
                }
            }

            UpdateCellInfo();
            UpdatePreview();
            RebuildXml();
            SaveNow();

            string msg = "已重置这块磁贴：文字和手改的 XML 都清掉了" + note + "。";
            if (TilePusher.IsPackageInstalled(StudioPack.PackageName))
            {
                OnPushClick(this, null);
                msg += "\r\n" + (TxtStatus.Text ?? "");
            }
            TxtStatus.Text = msg;
        }

        private void OnClearTileClick(object sender, RoutedEventArgs e)
        {
            string err;
            string aumid = TilePusher.Aumid(StudioPack.PackageName, App.SelectedTileId);
            bool ok = TilePusher.Clear(aumid, out err);
            if (ok)
            {
                TileContentStore.MarkCleared(App.SelectedTileId);
                TxtTargetTip.Text = "当前：" + StudioStore.NameOf(App.SelectedTileId);
            }
            TxtStatus.Text = ok
                ? "已清掉" + StudioStore.NameOf(App.SelectedTileId) + "的推送内容，磁贴回到包里的静态图磁贴管理里的开关也已变成静态。"
                : "清除失败：" + err;
        }
    }
}
