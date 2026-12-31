using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using System;
using System.Collections.Generic;
using System.IO;
using Windows.ApplicationModel.DataTransfer;
using Windows.Storage;
namespace TTTTileStudio
{
    public sealed class PicPickerDialog : ContentDialog
    {
        private static readonly string[] Sizes = { "large", "wide", "medium", "small" };
        private static readonly string[] SizeNames = { "大磁贴", "宽磁贴", "中磁贴", "小磁贴" };
        private readonly TilePicSet _set;
        private readonly int _tileId;
        private string _cur = "medium";
        private bool _loadingTabs = true;
        private bool _dirty;
        private StackPanel _actionRow;
        private ToggleButton[] _sizeBtns;
        private void RefreshSizeButtons()
        {
            if (_sizeBtns == null) return;
            int cur = Array.IndexOf(Sizes, _cur);
            _loadingTabs = true;
            try
            {
                for (int i = 0; i < _sizeBtns.Length; i++)
                    _sizeBtns[i].IsChecked = i == cur;
            }
            finally { _loadingTabs = false; }
        }
        private StackPanel _paramHost;
        private StackPanel _slotHost;
        private TextBlock _slotTitle;
        private ScrollViewer _scroll;
        private int _perRow = 6;
        private readonly Dictionary<int, Image> _slotImgs = new Dictionary<int, Image>();
        private Slider _overlay;
        private TextBlock _overlayValue;
        private ComboBox _fit;
        private readonly List<Border> _slotBorders = new List<Border>();
        private int _slotRenderVersion;
        private int _dragFrom = -1;
        private int _dragTarget = -1;
        private uint _dragPointerId = 0;
        private bool _dragging;
        private Popup _dragPopup;
        private Border _ghost;
        public bool Dirty => _dirty;
        public bool Saved { get; private set; }
        private static Windows.UI.Color Accent(byte a = 255)
        {
            try
            {
                var us = new Windows.UI.ViewManagement.UISettings();
                var c = us.GetColorValue(Windows.UI.ViewManagement.UIColorType.Accent);
                return Windows.UI.Color.FromArgb(a, c.R, c.G, c.B);
            }
            catch { return Windows.UI.Color.FromArgb(a, 0, 120, 215); }
        }
        public static ElementTheme DialogTheme = ElementTheme.Dark;
        public void ApplyDialogTheme(ElementTheme t)
        {
            DialogTheme = t;
            try { RequestedTheme = t; } catch { }
        }
        public PicPickerDialog(int tileId, TilePicSet set, string tileName, string initial = "medium")
        {
            RequestedTheme = DialogTheme;
            _tileId = tileId;
            _set = set ?? new TilePicSet();
            _set.Ensure();
            _cur = TilePicSet.GroupOf(initial);
            Title = "T" + tileId + (string.IsNullOrEmpty(tileName) ? "" : " · " + tileName) + " — 选图";
            PrimaryButtonText = "";
            CloseButtonText = "";
            DefaultButton = ContentDialogButton.Primary;
            double avail = 860;
            Resources["ContentDialogMaxWidth"] = avail + 48;
            double leftW = avail < 760 ? 208 : 260;
            double rightW = Math.Max(144, avail - leftW - 16 - 44);
            _perRow = Math.Max(1, (int)(rightW / 144.0));
            var root = new Grid { Width = avail, ColumnSpacing = 16, RowSpacing = 12 };
            root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(leftW) });
            root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var left = new StackPanel { Spacing = 10 };
            var sizeRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
            var sizeBtns = new ToggleButton[Sizes.Length];
            for (int si = 0; si < Sizes.Length; si++)
            {
                int idx = si;
                var tb = new ToggleButton
                {
                    Content = SizeNames[idx],
                    FontSize = 12,
                    Padding = new Thickness(8, 5, 8, 5),
                    MinWidth = 52
                };
                tb.IsChecked = idx == Array.IndexOf(Sizes, _cur);
                tb.Checked += delegate
                {
                    if (_loadingTabs) return;
                    CommitParams(_cur);
                    _cur = Sizes[idx];
                    RefreshSizeButtons();
                    RefreshParams();
                    RefreshSlots();
                };
                tb.Unchecked += delegate
                {
                    if (_loadingTabs) return;
                    RefreshSizeButtons();
                };
                sizeBtns[idx] = tb;
                sizeRow.Children.Add(tb);
            }
            _sizeBtns = sizeBtns;
            left.Children.Add(sizeRow);
            var paramCard = new Border
            {
                Background = new SolidColorBrush(Windows.UI.Color.FromArgb(16, 0, 0, 0)),
                BorderBrush = new SolidColorBrush(Windows.UI.Color.FromArgb(36, 128, 128, 128)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(12)
            };
            _paramHost = new StackPanel { Spacing = 8 };
            paramCard.Child = _paramHost;
            left.Children.Add(paramCard);
            var right = new StackPanel { Spacing = 10 };
            _slotTitle = new TextBlock { FontSize = 14, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold };
            right.Children.Add(_slotTitle);
            var addBtn = new Button
            {
                Content = "＋ 加框",
                FontSize = 15,
                Height = 42,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Center,
                VerticalContentAlignment = VerticalAlignment.Center
            };
            addBtn.Click += OnAddClick;
            right.Children.Add(addBtn);
            _scroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                MaxHeight = 500
            };
            _slotHost = new StackPanel { Spacing = 8 };
            _scroll.Content = _slotHost;
            _scroll.ViewChanged += delegate { LoadVisibleThumbs(); };
            right.Children.Add(_scroll);
            var actionRow = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Spacing = 10
            };
            var cancelBtn = new Button
            {
                Content = "取消",
                FontSize = 14,
                MinWidth = 120,
                Height = 40
            };
            cancelBtn.Click += delegate { Hide(); };
            var saveBtn = new Button
            {
                Content = "保存",
                FontSize = 14,
                MinWidth = 120,
                Height = 40
            };
            saveBtn.Click += delegate
            {
                CommitParams(_cur);
                foreach (var s in Sizes) _set.ParamOf(s).Enabled = true;
                TrimEmpty();
                Saved = true;
                Hide();
            };
            actionRow.Children.Add(cancelBtn);
            actionRow.Children.Add(saveBtn);
            _actionRow = actionRow;
            Grid.SetColumn(left, 0);
            Grid.SetRow(left, 0);
            Grid.SetColumn(right, 1);
            Grid.SetRow(right, 0);
            root.Children.Add(left);
            root.Children.Add(right);
            var ghostStack = new StackPanel { Spacing = 4, IsHitTestVisible = false };
            _ghost = new Border
            {
                Width = 132,
                Height = 132,
                CornerRadius = new CornerRadius(6),
                BorderBrush = new SolidColorBrush(Accent()),
                BorderThickness = new Thickness(3),
                Background = new SolidColorBrush(Windows.UI.Color.FromArgb(90, 0, 0, 0)),
                Child = new Image { Stretch = Stretch.UniformToFill }
            };
            ghostStack.Children.Add(_ghost);
            _dragPopup = new Popup { Child = ghostStack, PlacementTarget = this, IsOpen = false };
            root.Children.Add(_dragPopup);
            if (_actionRow != null)
            {
                Grid.SetColumn(_actionRow, 0);
                Grid.SetColumnSpan(_actionRow, 2);
                Grid.SetRow(_actionRow, 1);
                root.Children.Add(_actionRow);
            }
            root.AllowDrop = true;
            root.DragOver += Area_DragOver;
            root.Drop += Area_Drop;
            Content = root;
            _loadingTabs = false;
            RefreshParams();
            RefreshSlots();
        }
        public void ApplyDialogWidth()
        {
            try
            {
                var xr = XamlRoot;
                if (xr == null || xr.Size.Width <= 0) return;
                double maxW = Math.Max(520, xr.Size.Width - 96);
                var content = Content as FrameworkElement;
                if (content != null && content.Width > maxW) content.Width = maxW;
                double maxH = Math.Max(480, xr.Size.Height - 140);
                var sc = _scroll;
                if (sc != null) sc.Height = Math.Min(500, Math.Max(240, maxH - 190));
            }
            catch { }
        }
        private static bool IsImageFile(string path)
        {
            return ImageDecode.IsImageExt(path);
        }
        private static void EnsureTrailingFrame(List<string> list)
        {
            if (list.Count == 0 || !string.IsNullOrWhiteSpace(list[list.Count - 1])) list.Add("");
        }
        private void TrimEmpty()
        {
            foreach (var s in Sizes)
            {
                var list = _set.Of(s);
                for (int i = list.Count - 1; i >= 0; i--)
                    if (string.IsNullOrWhiteSpace(list[i])) list.RemoveAt(i);
            }
        }
        private void FillFrom(int index, List<string> paths, string size = null)
        {
            if (paths == null || paths.Count == 0) return;
            string targetSize = string.IsNullOrEmpty(size) ? _cur : size;
            var list = _set.Of(targetSize);
            int at = index;
            foreach (var path in paths)
            {
                while (at < list.Count && !string.IsNullOrWhiteSpace(list[at])) at++;
                if (at < list.Count) list[at] = path;
                else list.Add(path);
                at++;
            }
            EnsureTrailingFrame(list);
            _dirty = true;
            RefreshSlots();
        }
        private void Area_DragOver(object sender, DragEventArgs e)
        {
            e.AcceptedOperation = e.DataView.Contains(StandardDataFormats.StorageItems)
                ? DataPackageOperation.Copy : DataPackageOperation.None;
            e.Handled = true;
        }
        private async void Area_Drop(object sender, DragEventArgs e)
        {
            e.Handled = true;
            if (!e.DataView.Contains(StandardDataFormats.StorageItems)) return;
            string size0 = _cur;
            var items = await e.DataView.GetStorageItemsAsync();
            var paths = new List<string>();
            foreach (var it in items)
                if (it is StorageFile f && IsImageFile(f.Path)) paths.Add(f.Path);
            FillFrom(0, paths, size0);
        }
        private void RefreshParams()
        {
            _paramHost.Children.Clear();
            var p = _set.ParamOf(_cur);
            _paramHost.Children.Add(new TextBlock
            {
                Text = SizeNames[Array.IndexOf(Sizes, _cur)] + " 的参数",
                FontSize = 13, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold
            });
            var ovRow = new StackPanel { Spacing = 2 };
            _overlayValue = new TextBlock { Text = "压暗：" + p.Overlay + "%", FontSize = 12, Opacity = 0.8 };
            ovRow.Children.Add(_overlayValue);
            _overlay = new Slider
            {
                Minimum = 0, Maximum = 100, Value = p.Overlay,
                StepFrequency = 1, TickFrequency = 10,
                IsThumbToolTipEnabled = false,
                MinWidth = 0, HorizontalAlignment = HorizontalAlignment.Stretch
            };
            _overlay.ValueChanged += delegate
            {
                _overlayValue.Text = "压暗：" + ((int)_overlay.Value) + "%";
            };
            ovRow.Children.Add(_overlay);
            _paramHost.Children.Add(ovRow);
            _fit = new ComboBox { FontSize = 12, MinWidth = 0, HorizontalAlignment = HorizontalAlignment.Stretch };
            _fit.Items.Add(new ComboBoxItem { Content = "裁切填满", Tag = "cover" });
            _fit.Items.Add(new ComboBoxItem { Content = "完整显示留边", Tag = "contain" });
            _fit.SelectedIndex = p.Fit == "contain" ? 1 : 0;
            _paramHost.Children.Add(_fit);
        }
        private void CommitParams(string size)
        {
            if (_overlay == null) return;
            var p = _set.ParamOf(size);
            p.Overlay = (int)_overlay.Value;
            p.Fit = (_fit.SelectedItem as ComboBoxItem)?.Tag as string ?? "cover";
            if (p.Fit != "contain") p.Fit = "cover";
        }
        private void RefreshSlots()
        {
            int version = ++_slotRenderVersion;
            _slotBorders.Clear();
            _slotImgs.Clear();
            _dragFrom = -1;
            _dragTarget = -1;
            _dragging = false;
            int idx = Array.IndexOf(Sizes, _cur);
            var imgs = _set.Of(_cur);
            EnsureTrailingFrame(imgs);
            int filled = 0, missing = 0;
            for (int i = 0; i < imgs.Count; i++)
            {
                if (string.IsNullOrWhiteSpace(imgs[i])) continue;
                filled++;
                try { if (!File.Exists(imgs[i])) missing++; } catch { missing++; }
            }
            _slotTitle.Text = SizeNames[idx] + " · " + filled + " 张"
                + (missing > 0 ? "（文件缺失 " + missing + " 张）" : "");
            _slotHost.Children.Clear();
            try { _scroll.ChangeView(null, 0, null, true); } catch { }
            int perRow = Math.Max(1, _perRow);
            int next = 0;
            void AddBatch()
            {
                if (version != _slotRenderVersion) return;
                int rows = 0;
                while (next < imgs.Count && rows < 3)
                {
                    var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
                    int end = Math.Min(imgs.Count, next + perRow);
                    for (int i = next; i < end; i++)
                        row.Children.Add(BuildSlot(_cur, imgs[i], i));
                    _slotHost.Children.Add(row);
                    next = end;
                    rows++;
                }
                if (next < imgs.Count)
                {
                    try { DispatcherQueue.TryEnqueue(AddBatch); } catch { }
                }
                else
                {
                    try { DispatcherQueue.TryEnqueue(LoadVisibleThumbs); } catch { }
                }
            }
            AddBatch();
        }
        private void LoadVisibleThumbs()
        {
            try
            {
                if (_slotImgs.Count == 0) return;
                var imgs = _set.Of(_cur);
                double rowH = 144.0;
                double top = _scroll.VerticalOffset - rowH;
                double vh = _scroll.ViewportHeight;
                double bottom = vh > 0 ? _scroll.VerticalOffset + vh + rowH : 4 * rowH;
                int perRow = Math.Max(1, _perRow);
                foreach (var kv in _slotImgs)
                {
                    int idx = kv.Key;
                    var im = kv.Value;
                    if (im == null || im.Source != null) continue;
                    if (idx < 0 || idx >= imgs.Count) continue;
                    double y = (idx / perRow) * rowH;
                    if (y + rowH < top || y > bottom) continue;
                    string path = imgs[idx];
                    if (string.IsNullOrWhiteSpace(path)) continue;
                    try { if (!File.Exists(path)) continue; } catch { continue; }
                    try
                    {
                        im.Source = new BitmapImage
                        {
                            UriSource = new Uri(path),
                            DecodePixelWidth = 264,
                            CreateOptions = BitmapCreateOptions.IgnoreImageCache
                        };
                    }
                    catch { }
                }
            }
            catch { }
        }
        private Border BuildSlot(string size, string path, int index)
        {
            double tw = 136, th = 136;
            if (_cur == "wide") { tw = 136; th = 78; }
            bool empty = string.IsNullOrWhiteSpace(path);
            var thumbHost = new Border
            {
                Width = tw, Height = th,
                CornerRadius = new CornerRadius(4),
                Background = new SolidColorBrush(Windows.UI.Color.FromArgb(28, 128, 128, 128))
            };
            if (empty)
            {
                thumbHost.Child = new TextBlock
                {
                    Text = "＋",
                    FontSize = 24, Opacity = 0.4,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };
            }
            else
            {
                bool exists = false;
                try { exists = File.Exists(path); } catch { }
                if (!exists)
                {
                    thumbHost.Child = new TextBlock
                    {
                        Text = "文件缺失\n" + Path.GetFileName(path),
                        FontSize = 11,
                        TextWrapping = TextWrapping.Wrap,
                        TextAlignment = TextAlignment.Center,
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center,
                        Margin = new Thickness(6)
                    };
                }
                else
                {
                    var im = new Image { Stretch = Stretch.UniformToFill };
                    _slotImgs[index] = im;
                    thumbHost.Child = im;
                }
                ToolTipService.SetToolTip(thumbHost, path);
            }
            var slot = new Border
            {
                Background = new SolidColorBrush(Windows.UI.Color.FromArgb(14, 0, 0, 0)),
                BorderBrush = new SolidColorBrush(Windows.UI.Color.FromArgb(30, 128, 128, 128)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(4),
                Child = thumbHost,
                Tag = index,
                AllowDrop = true
            };
            slot.DragOver += Slot_DragOver;
            slot.Drop += Slot_Drop;
            slot.Tapped += Slot_Tapped;
            slot.PointerPressed += Slot_PointerPressed;
            slot.PointerMoved += Slot_PointerMoved;
            slot.PointerReleased += Slot_PointerReleased;
            slot.DoubleTapped += Slot_DoubleTapped;
            _slotBorders.Add(slot);
            return slot;
        }
        private void OnAddClick(object sender, RoutedEventArgs e)
        {
            _set.Of(_cur).Add("");
            _dirty = true;
            RefreshSlots();
        }
        private async void Slot_Tapped(object sender, TappedRoutedEventArgs e)
        {
            int index = (int)((Border)sender).Tag;
            string size0 = _cur;
            var list = _set.Of(size0);
            if (index < 0 || index >= list.Count || !string.IsNullOrWhiteSpace(list[index])) return;
            var files = await NativePicker.PickImagesAsync();
            if (files == null || files.Count == 0) return;
            var paths = new List<string>();
            foreach (var f in files)
                if (IsImageFile(f)) paths.Add(f);
            FillFrom(index, paths, size0);
        }
        private void RemoveSlot(int index)
        {
            var list = _set.Of(_cur);
            if (index < 0 || index >= list.Count) return;
            list.RemoveAt(index);
            _dirty = true;
            RefreshSlots();
        }
        private void Slot_DragOver(object sender, DragEventArgs e)
        {
            e.AcceptedOperation = DataPackageOperation.Copy;
            e.Handled = true;
        }
        private async void Slot_Drop(object sender, DragEventArgs e)
        {
            e.Handled = true;
            if (!e.DataView.Contains(StandardDataFormats.StorageItems)) return;
            string size0 = _cur;
            int index = (int)((Border)sender).Tag;
            var items = await e.DataView.GetStorageItemsAsync();
            var paths = new List<string>();
            foreach (var it in items)
                if (it is StorageFile f && IsImageFile(f.Path)) paths.Add(f.Path);
            FillFrom(index, paths, size0);
        }
        private bool Hit(Border b, Windows.Foundation.Point p)
        {
            if (b.ActualWidth <= 0 || b.ActualHeight <= 0) return false;
            var r = b.TransformToVisual(this).TransformBounds(
                new Windows.Foundation.Rect(0, 0, b.ActualWidth, b.ActualHeight));
            return p.X >= r.X && p.X <= r.X + r.Width && p.Y >= r.Y && p.Y <= r.Y + r.Height;
        }
        private void Slot_PointerPressed(object sender, PointerRoutedEventArgs e)
        {
            var slot = (Border)sender;
            int index = (int)slot.Tag;
            var props = e.GetCurrentPoint(slot).Properties;
            if (props.IsMiddleButtonPressed)
            {
                RemoveSlot(index);
                e.Handled = true;
                return;
            }
            if (props.IsRightButtonPressed)
            {
                e.Handled = true;
                return;
            }
            if (props.IsLeftButtonPressed)
            {
                _dragFrom = index;
                _dragPointerId = e.Pointer.PointerId;
                _dragTarget = -1;
                _dragging = true;
                if (slot.Child is Border tb && tb.Child is Image im)
                    ((Image)_ghost.Child).Source = im.Source;
                else
                    ((Image)_ghost.Child).Source = null;
                MoveGhost(e.GetCurrentPoint(this).Position);
                slot.CapturePointer(e.Pointer);
            }
        }
        private void MoveGhost(Windows.Foundation.Point p)
        {
            _dragPopup.HorizontalOffset = p.X - 66;
            _dragPopup.VerticalOffset = p.Y - 66;
        }
        private void Slot_PointerMoved(object sender, PointerRoutedEventArgs e)
        {
            if (!_dragging || e.Pointer.PointerId != _dragPointerId) return;
            var pt = e.GetCurrentPoint(this).Position;
            MoveGhost(pt);
            int target = -1;
            for (int i = 0; i < _slotBorders.Count; i++)
            {
                if (Hit(_slotBorders[i], pt)) { target = i; break; }
            }
            if (target == _dragTarget) return;
            _dragTarget = target;
            for (int i = 0; i < _slotBorders.Count; i++)
            {
                bool hi = i == _dragTarget;
                _slotBorders[i].BorderBrush = new SolidColorBrush(hi
                    ? Accent()
                    : Windows.UI.Color.FromArgb(30, 128, 128, 128));
                _slotBorders[i].BorderThickness = new Thickness(hi ? 3 : 1);
            }
        }
        private void Slot_PointerReleased(object sender, PointerRoutedEventArgs e)
        {
            if (!_dragging || e.Pointer.PointerId != _dragPointerId) return;
            var slot = (Border)sender;
            slot.ReleasePointerCapture(e.Pointer);
            _dragging = false;
            _dragPopup.IsOpen = false;
            int from = _dragFrom;
            int to = _dragTarget;
            _dragFrom = -1;
            _dragTarget = -1;
            if (to < 0 || to == from) { RefreshSlots(); return; }
            var list = _set.Of(_cur);
            if (from < 0 || from >= list.Count || to < 0 || to >= list.Count) { RefreshSlots(); return; }
            string moving = list[from];
            list.RemoveAt(from);
            list.Insert(to, moving);
            _dirty = true;
            RefreshSlots();
        }
        private void Slot_DoubleTapped(object sender, DoubleTappedRoutedEventArgs e)
        {
            int index = (int)((Border)sender).Tag;
            var list = _set.Of(_cur);
            if (index >= list.Count || string.IsNullOrWhiteSpace(list[index])) return;
            ShowAdjustInline();
        }
        private void ShowAdjustInline()
        {
            var p = _set.ParamOf(_cur);
            _slotHost.Children.Clear();
            _slotBorders.Clear();
            _slotTitle.Text = "调节 · " + SizeNames[Array.IndexOf(Sizes, _cur)];
            var card = new StackPanel { Spacing = 12 };
            var ovLabel = new TextBlock { Text = "压暗：" + p.Overlay + "%", FontSize = 12, Opacity = 0.8 };
            var ov = new Slider
            {
                Minimum = 0, Maximum = 100, Value = p.Overlay,
                StepFrequency = 1, TickFrequency = 10, IsThumbToolTipEnabled = false, MinWidth = 0
            };
            ov.ValueChanged += delegate { ovLabel.Text = "压暗：" + ((int)ov.Value) + "%"; };
            card.Children.Add(ovLabel);
            card.Children.Add(ov);
            var fit = new ComboBox { MinWidth = 0, HorizontalAlignment = HorizontalAlignment.Stretch };
            fit.Items.Add(new ComboBoxItem { Content = "裁切填满", Tag = "cover" });
            fit.Items.Add(new ComboBoxItem { Content = "完整显示留边", Tag = "contain" });
            fit.SelectedIndex = p.Fit == "contain" ? 1 : 0;
            card.Children.Add(fit);
            var done = new Button { Content = "完成", FontSize = 12 };
            done.Click += delegate
            {
                p.Overlay = (int)ov.Value;
                p.Fit = (fit.SelectedItem as ComboBoxItem)?.Tag as string ?? "cover";
                if (p.Fit != "contain") p.Fit = "cover";
                _dirty = true;
                RefreshParams();
                RefreshSlots();
            };
            card.Children.Add(done);
            _slotHost.Children.Add(card);
        }
        public string Summary()
        {
            return "大 " + TilePicSet.Filled(_set.Large).Count + " / 宽 " + TilePicSet.Filled(_set.Wide).Count
                 + " / 中 " + TilePicSet.Filled(_set.Medium).Count + " / 小 " + TilePicSet.Filled(_set.Small).Count;
        }
    }
}
