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
        private static readonly string[] SizeDims = { "310×310", "310×150", "150×150", "71×71" };

        private readonly TilePicSet _set;
        private readonly int _tileId;
        private string _cur = "medium";
        private bool _loadingTabs = true;
        private bool _dirty;

        private StackPanel _paramHost;
        private StackPanel _slotHost;
        private TextBlock _slotTitle;

        private Slider _overlay;
        private TextBlock _overlayValue;
        private ComboBox _fit;

        private readonly List<Border> _slotBorders = new List<Border>();
        private int _dragFrom = -1;
        private int _dragTarget = -1;
        private uint _dragPointerId = 0;
        private bool _dragging;

        private Popup _dragPopup;
        private Border _ghost;
        private TextBlock _dragHint;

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

        public PicPickerDialog(int tileId, TilePicSet set, string tileName)
        {
            _tileId = tileId;
            _set = set ?? new TilePicSet();

            Title = "T" + tileId + (string.IsNullOrEmpty(tileName) ? "" : " · " + tileName) + " — 选图";
            PrimaryButtonText = "";
            CloseButtonText = "";
            DefaultButton = ContentDialogButton.Primary;

            Resources["ContentDialogMaxWidth"] = 1240.0;
            Resources["ContentDialogMinWidth"] = 1240.0;

            var root = new Grid { Width = 1200, ColumnSpacing = 16 };
            root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(260) });
            root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var left = new StackPanel { Spacing = 10 };
            var sizeTabs = new ComboBox
            {
                HorizontalAlignment = HorizontalAlignment.Stretch,
                SelectedIndex = 2
            };
            foreach (var n in SizeNames) sizeTabs.Items.Add(new ComboBoxItem { Content = n });
            sizeTabs.SelectionChanged += delegate
            {
                int i = sizeTabs.SelectedIndex;
                if (i < 0 || i >= Sizes.Length || _loadingTabs) return;
                CommitParams(_cur);
                _cur = Sizes[i];
                RefreshParams();
                RefreshSlots();
            };
            left.Children.Add(sizeTabs);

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

            var scroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Height = 500
            };
            _slotHost = new StackPanel { Spacing = 8 };
            scroll.Content = _slotHost;
            right.Children.Add(scroll);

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
                OnSave(this, null);
                Saved = true;
                Hide();
            };
            actionRow.Children.Add(cancelBtn);
            actionRow.Children.Add(saveBtn);
            right.Children.Add(actionRow);

            Grid.SetColumn(left, 0);
            Grid.SetColumn(right, 1);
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
            _dragHint = new TextBlock
            {
                Text = "拖动排序 · 放到空白处弹回原位",
                FontSize = 12,
                Foreground = new SolidColorBrush(Accent()),
                HorizontalAlignment = HorizontalAlignment.Center
            };
            ghostStack.Children.Add(_ghost);
            ghostStack.Children.Add(_dragHint);

            _dragPopup = new Popup { Child = ghostStack, PlacementTarget = this, IsOpen = false };
            root.Children.Add(_dragPopup);

            Content = root;
            PrimaryButtonClick += OnSave;

            _loadingTabs = false;
            RefreshParams();
            RefreshSlots();
        }

//        private Canvas BuildShapeCanvas()
//        {
//            var cv = new Canvas { Width = 300, Height = 122 };

//            AddShape(cv, "large", 0, 0, 104, 104, "大");
//            AddShape(cv, "wide", 112, 0, 104, 52, "宽");
//            AddShape(cv, "medium", 112, 58, 52, 52, "中");
//            AddShape(cv, "small", 172, 84, 26, 26, "小");

//            return cv;
//        }

//        private void AddShape(Canvas cv, string size, double x, double y, double w, double h, string label)
//        {
//            var content = new Grid();
//            content.Children.Add(new TextBlock
//            {
//                Text = label,
//                FontSize = size == "small" ? 9 : 12,
//                Opacity = 0.55,
//                HorizontalAlignment = HorizontalAlignment.Center,
//                VerticalAlignment = VerticalAlignment.Center
//            });

//            var box = new Border
//            {
//                Width = w, Height = h,
//                CornerRadius = new CornerRadius(4),
//                BorderThickness = new Thickness(1),
//                Child = content,
//                Tag = size
//            };
//            box.Tapped += delegate
//            {
//                if (_cur == size) return;
//                CommitParams(_cur);
//                _cur = size;
//                RefreshShapes();
//                RefreshParams();
//                RefreshSlots();
//            };
//            Canvas.SetLeft(box, x);
//            Canvas.SetTop(box, y);
//            cv.Children.Add(box);
//            _shapeBoxes[size] = box;
//        }

//        private void RefreshShapes()
//        {
//            foreach (var kv in _shapeBoxes)
//            {
//                bool on = kv.Key == _cur;
//                kv.Value.BorderBrush = new SolidColorBrush(on
//                    ? Accent()
//                    : Windows.UI.Color.FromArgb(60, 128, 128, 128));
//                kv.Value.BorderThickness = new Thickness(on ? 2 : 1);
//                kv.Value.Background = new SolidColorBrush(on
//                    ? Accent(40)
//                    : Windows.UI.Color.FromArgb(18, 128, 128, 128));
//                if (kv.Value.Child is Grid g && g.Children.Count > 0 && g.Children[0] is TextBlock tb)
//                    tb.Opacity = on ? 1.0 : 0.55;
//            }
//        }

        private void RefreshParams()
        {
            _paramHost.Children.Clear();
            var p = _set.ParamOf(_cur);

            _paramHost.Children.Add(new TextBlock
            {
                Text = SizeNames[Array.IndexOf(Sizes, _cur)] + " 的参数　" + SizeDims[Array.IndexOf(Sizes, _cur)],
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
            _slotBorders.Clear();
            _dragFrom = -1;
            _dragTarget = -1;
            _dragging = false;

            int idx = Array.IndexOf(Sizes, _cur);
            var imgs = _set.Of(_cur);
            _slotTitle.Text = SizeNames[idx] + " · " + imgs.Count + " 张";

            _slotHost.Children.Clear();

            int perRow = 6;
            StackPanel row = null;
            for (int i = 0; i < imgs.Count; i++)
            {
                if (i % perRow == 0)
                {
                    row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
                    _slotHost.Children.Add(row);
                }
                row.Children.Add(BuildSlot(_cur, imgs[i], i));
            }
        }

        private Border BuildSlot(string size, string path, int index)
        {
            double tw = 136, th = 136;
            if (_cur == "wide") { tw = 136; th = 78; }
            else if (_cur == "small") { tw = 112; th = 112; }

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
                var im = new Image { Stretch = Stretch.UniformToFill };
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
                thumbHost.Child = im;
                ToolTipService.SetToolTip(thumbHost, Path.GetFileName(path));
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
            var list = _set.Of(_cur);
            if (index < 0 || index >= list.Count || !string.IsNullOrWhiteSpace(list[index])) return;
            var files = await NativePicker.PickImagesAsync();
            if (files == null || files.Count == 0) return;
            var exts = NativePicker.ImageExts;
            int at = index;
            foreach (var f in files)
            {
                string ext = (Path.GetExtension(f) ?? "").ToLowerInvariant();
                bool img = false;
                foreach (var x in exts) if (ext == x) { img = true; break; }
                if (!img) continue;
                while (list.Count <= at) list.Add("");
                list[at] = f;
                at++;
            }
            _dirty = true;
            RefreshSlots();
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
            e.DragUIOverride.Caption = "放入这一格";
            e.DragUIOverride.IsCaptionVisible = true;
        }

        private async void Slot_Drop(object sender, DragEventArgs e)
        {
            if (!e.DataView.Contains(StandardDataFormats.StorageItems)) return;
            var items = await e.DataView.GetStorageItemsAsync();
            int index = (int)((Border)sender).Tag;
            var list = _set.Of(_cur);
            var exts = NativePicker.ImageExts;
            int at = index;
            bool added = false;
            foreach (var it in items)
            {
                if (it is not StorageFile f) continue;
                string ext = (Path.GetExtension(f.Path) ?? "").ToLowerInvariant();
                bool img = false;
                foreach (var x in exts) if (ext == x) { img = true; break; }
                if (!img) continue;
                while (list.Count <= at) list.Add("");
                list[at] = f.Path;
                at++;
                added = true;
            }
            if (!added) return;
            _dirty = true;
            RefreshSlots();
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
            _dragHint.Text = target >= 0
                ? "松手 → 放到第 " + (target + 1) + " 格"
                : "放到空白处会弹回原位";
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

        private void OnSave(ContentDialog sender, ContentDialogButtonClickEventArgs args)
        {
            CommitParams(_cur);
            foreach (var s in Sizes) _set.ParamOf(s).Enabled = true;
        }

        public string Summary()
        {
            return "大 " + _set.Large.Count + " / 宽 " + _set.Wide.Count
                 + " / 中 " + _set.Medium.Count + " / 小 " + _set.Small.Count;
        }
    }
}
