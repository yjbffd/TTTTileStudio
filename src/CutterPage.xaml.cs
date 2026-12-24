using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Text.Json;
using Windows.ApplicationModel.DataTransfer;
using Windows.Storage;

namespace TTTTileStudio
{
    public sealed partial class CutterPage : Page
    {
        private const double DisplayScale = 0.8;
        private const double Handle = 16;
        private const double MinScale = 0.05, MaxScale = 4.0;
        private const double UnitPixel = 71 * DisplayScale;
        private const double MinGap = 6.0;
        private const double Cell = UnitPixel + MinGap;

        private sealed class Photo
        {
            public Bitmap Bmp;
            public string Path;
            public Microsoft.UI.Xaml.Controls.Image Visual;
            public double X, Y, Scale;
            public double W { get { return Bmp.Width * Scale; } }
            public double H { get { return Bmp.Height * Scale; } }
        }

        private sealed class CutBox
        {
            public string Kind;
            public int Col, Row, CellsW, CellsH;
            public double X, Y, W, H;
            public Border Visual;
            public TextBlock Label;
        }

        private readonly List<Photo> _photos = new List<Photo>();
        private readonly List<CutBox> _boxes = new List<CutBox>();
        private readonly HashSet<(int, int)> _occupied = new HashSet<(int, int)>();
        private int _selBox = -1, _selPhoto = -1;
        private double _gridX = 40, _gridY = 40;
        private string _mode = "";
        private bool _dialDragging = false;
        private double _snapValue = 24;
        private double _dialStartY = 0, _dialStartValue = 0;
        private readonly List<TextBlock> _dialRows = new List<TextBlock>();

        private bool _zoomDragging = false;
        private double _zoomValue = 1.00;
        private double _zoomStartY = 0, _zoomStartValue = 0;
        private readonly List<TextBlock> _zoomDialRows = new List<TextBlock>();

        private string _pendingKind = "";
        private bool _pulling = false, _suppressClick = false;
        private Windows.Foundation.Point _pressPt;
        private Windows.Foundation.Point _last;

        private static readonly System.Drawing.Color Accent = System.Drawing.Color.FromArgb(255, 91, 124, 246);
        private static readonly System.Drawing.Color Idle = System.Drawing.Color.FromArgb(255, 150, 158, 174);

        public CutterPage()
        {
            InitializeComponent();
            Loaded += delegate
            {
                this.AddHandler(UIElement.KeyDownEvent, new KeyEventHandler(OnKeyDown), true);
                this.AddHandler(UIElement.PointerPressedEvent, new PointerEventHandler(OnPullPressed), true);
                this.AddHandler(UIElement.PointerMovedEvent, new PointerEventHandler(OnPullMoved), true);
                this.AddHandler(UIElement.PointerReleasedEvent, new PointerEventHandler(OnPullReleased), true);
                BuildDialWheel();
                BuildZoomWheel();
                UpdateOut();
            };
        }

        private static (int W, int H, int CW, int CH) SpecOf(string kind)
        {
            switch (kind)
            {
                case "large": return (310, 310, 4, 4);
                case "medium": return (150, 150, 2, 2);
                case "wide": return (310, 150, 4, 2);
                default: return (71, 71, 1, 1);
            }
        }

        private static string KindForCells(int cw, int ch)
        {
            bool wide = cw >= ch * 2;
            if (cw >= 4 && ch >= 4) return "large";
            if (wide && cw >= 4 && ch >= 2) return "wide";
            if (cw >= 2 && ch >= 2) return "medium";
            return "small";
        }

        private static string NameOf(string kind)
        {
            switch (kind)
            {
                case "large": return "大";
                case "medium": return "中";
                case "wide": return "宽";
                default: return "小";
            }
        }

        private double SnapStrength() { return _snapValue; }

        private void BuildDialWheel()
        {
            DialRows.Children.Clear();
            _dialRows.Clear();
            Microsoft.UI.Xaml.Media.Brush fg;
            try { fg = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["TextFillColorPrimaryBrush"]; }
            catch { fg = new SolidColorBrush(Microsoft.UI.Colors.White); }
            for (int i = 0; i < 5; i++)
            {
                var t = new TextBlock
                {
                    Text = "", FontSize = 20, Foreground = fg,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Margin = new Thickness(0, 5, 0, 5)
                };
                _dialRows.Add(t);
                DialRows.Children.Add(t);
            }
            UpdateDial();
        }

        private void UpdateDial()
        {
            int v = (int)Math.Round(_snapValue);
            BtnSnap.Content = v.ToString();
            DialValue.Text = "强度 " + v;
            for (int i = 0; i < _dialRows.Count; i++)
            {
                int n = Math.Max(0, Math.Min(200, v + i - 2));
                var t = _dialRows[i];
                t.Text = n.ToString();
                int d = Math.Abs(i - 2);
                t.FontSize = d == 0 ? 34 : (d == 1 ? 24 : 18);
                t.Opacity = d == 0 ? 1.0 : (d == 1 ? 0.55 : 0.28);
            }
        }

        private void OnSnapWheel(object sender, PointerRoutedEventArgs e)
        {
            int d = e.GetCurrentPoint(BtnSnap).Properties.MouseWheelDelta;
            _snapValue = Math.Max(0, Math.Min(200, _snapValue + (d > 0 ? 2 : -2)));
            UpdateDial();
            e.Handled = true;
        }

        private void OnDialWheel(object sender, PointerRoutedEventArgs e)
        {
            int d = e.GetCurrentPoint(DialWheel).Properties.MouseWheelDelta;
            _snapValue = Math.Max(0, Math.Min(200, _snapValue + (d > 0 ? 2 : -2)));
            UpdateDial();
            e.Handled = true;
        }

        private void OnDialPressed(object sender, PointerRoutedEventArgs e)
        {
            _dialDragging = true;
            _dialStartY = e.GetCurrentPoint(DialWheel).Position.Y;
            _dialStartValue = _snapValue;
            try { DialWheel.CapturePointer(e.Pointer); } catch { }
            e.Handled = true;
        }

        private void OnDialMoved(object sender, PointerRoutedEventArgs e)
        {
            if (!_dialDragging) return;
            double dy = e.GetCurrentPoint(DialWheel).Position.Y - _dialStartY;
            _snapValue = Math.Max(0, Math.Min(200, Math.Round(_dialStartValue - dy / 12.0)));
            UpdateDial();
        }

        private void OnDialReleased(object sender, PointerRoutedEventArgs e)
        {
            _dialDragging = false;
            try { DialWheel.ReleasePointerCapture(e.Pointer); } catch { }
        }

        private void OnDialDone(object sender, RoutedEventArgs e) { SnapFlyout.Hide(); }

        private void OnSnapUpClick(object sender, RoutedEventArgs e) { NudgeSnap(+1); }
        private void OnSnapDownClick(object sender, RoutedEventArgs e) { NudgeSnap(-1); }
        private void NudgeSnap(int d)
        {
            _snapValue = Math.Max(0, Math.Min(200, _snapValue + d));
            UpdateDial();
        }

        private void BuildZoomWheel()
        {
            ZoomDialRows.Children.Clear();
            _zoomDialRows.Clear();
            Microsoft.UI.Xaml.Media.Brush fg;
            try { fg = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["TextFillColorPrimaryBrush"]; }
            catch { fg = new SolidColorBrush(Microsoft.UI.Colors.White); }
            for (int i = 0; i < 5; i++)
            {
                var t = new TextBlock
                {
                    Text = "", FontSize = 20, Foreground = fg,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Margin = new Thickness(0, 5, 0, 5)
                };
                _zoomDialRows.Add(t);
                ZoomDialRows.Children.Add(t);
            }
            UpdateZoomUi(_zoomValue);
        }

        private void UpdateZoomUi(double v)
        {
            _zoomValue = Math.Max(0.10, Math.Min(4.00, v));
            int pct = (int)Math.Round(_zoomValue * 100);
            if (BtnZoom != null) BtnZoom.Content = pct + "%";
            if (ZoomDialValue != null) ZoomDialValue.Text = "缩放 " + pct + "%";
            for (int i = 0; i < _zoomDialRows.Count; i++)
            {
                int n = Math.Max(10, Math.Min(400, pct + (i - 2)));
                var t = _zoomDialRows[i];
                t.Text = n + "%";
                int d = Math.Abs(i - 2);
                t.FontSize = d == 0 ? 34 : (d == 1 ? 24 : 18);
                t.Opacity = d == 0 ? 1.0 : (d == 1 ? 0.55 : 0.28);
            }
        }

        private void ApplyZoom(double v)
        {
            UpdateZoomUi(v);
            if (_photos.Count == 0) return;
            int idx = _selPhoto >= 0 ? _selPhoto : 0;
            var p = _photos[idx];
            double s = _zoomValue;
            if (Math.Abs(s - p.Scale) < 0.000001) return;
            p.Scale = s;
            Render();
            SetStatus("第 " + (idx + 1) + " 张图片缩放 " + Math.Round(s * 100) + "%");
        }

        private void OnZoomUpClick(object sender, RoutedEventArgs e) { ApplyZoom(_zoomValue + 0.01); }
        private void OnZoomDownClick(object sender, RoutedEventArgs e) { ApplyZoom(_zoomValue - 0.01); }

        private void OnZoomWheel(object sender, PointerRoutedEventArgs e)
        {
            int d = e.GetCurrentPoint(BtnZoom).Properties.MouseWheelDelta;
            ApplyZoom(_zoomValue + (d > 0 ? 0.02 : -0.02));
            e.Handled = true;
        }

        private void OnZoomDialWheel(object sender, PointerRoutedEventArgs e)
        {
            int d = e.GetCurrentPoint(ZoomDial).Properties.MouseWheelDelta;
            ApplyZoom(_zoomValue + (d > 0 ? 0.02 : -0.02));
            e.Handled = true;
        }

        private void OnZoomDialPressed(object sender, PointerRoutedEventArgs e)
        {
            _zoomDragging = true;
            _zoomStartY = e.GetCurrentPoint(ZoomDial).Position.Y;
            _zoomStartValue = _zoomValue;
            try { ZoomDial.CapturePointer(e.Pointer); } catch { }
            e.Handled = true;
        }

        private void OnZoomDialMoved(object sender, PointerRoutedEventArgs e)
        {
            if (!_zoomDragging) return;
            double dy = e.GetCurrentPoint(ZoomDial).Position.Y - _zoomStartY;
            ApplyZoom(Math.Max(0.10, Math.Min(4.00, _zoomStartValue - dy / 600.0)));
        }

        private void OnZoomDialReleased(object sender, PointerRoutedEventArgs e)
        {
            _zoomDragging = false;
            try { ZoomDial.ReleasePointerCapture(e.Pointer); } catch { }
        }

        private void OnZoomDialDone(object sender, RoutedEventArgs e) { ZoomFlyout.Hide(); }

        private static string CJK(string kind)
        {
            switch (kind)
            {
                case "large": return "大";
                case "wide": return "宽";
                case "medium": return "中";
                default: return "小";
            }
        }

        private string OutputDir()
        {
            string baseDir = (_photos.Count > 0 && !string.IsNullOrEmpty(_photos[0].Path)
                              && Path.GetDirectoryName(_photos[0].Path) != null)
                ? Path.GetDirectoryName(_photos[0].Path)
                : StudioStore.DataDir;
            string d = Path.Combine(baseDir, "Picture");
            Directory.CreateDirectory(d);
            return d;
        }

        private void UpdateOut()
        {
            try { TxtOut.Text = "输出目录：" + OutputDir(); } catch { }
        }

        private double FitScale(Bitmap b)
        {
            double cw = Math.Max(1, Board.ActualWidth), ch = Math.Max(1, Board.ActualHeight);
            return Math.Max(MinScale, Math.Min(MaxScale, Math.Min(cw / b.Width, ch / b.Height) * 0.9));
        }

        private void ClearPhotos()
        {
            foreach (var p in _photos)
            {
                Board.Children.Remove(p.Visual);
                p.Bmp.Dispose();
            }
            _photos.Clear();
            _selPhoto = -1;
        }

        private void LoadImage(string path, bool append)
        {
            try
            {
                if (!append) ClearPhotos();
                var bmp = new Bitmap(path);
                double cw = Math.Max(1, Board.ActualWidth), ch = Math.Max(1, Board.ActualHeight);
                double s; double x, y;
                if (_photos.Count == 0)
                {
                    s = FitScale(bmp);
                    x = (cw - bmp.Width * s) / 2;
                    y = (ch - bmp.Height * s) / 2;
                    _gridX = x; _gridY = y;
                }
                else
                {
                    s = _photos[0].Scale;
                    x = _photos[0].X + _photos.Count * 12;
                    y = _photos[0].Y + _photos.Count * 12;
                }

                var visual = new Microsoft.UI.Xaml.Controls.Image
                {
                    Source = new BitmapImage(new Uri(path, UriKind.Absolute)),
                    Stretch = Stretch.Fill
                };
                visual.RightTapped += OnPhotoRightTapped;
                var photo = new Photo { Bmp = bmp, Path = path, Visual = visual, X = x, Y = y, Scale = s };
                _photos.Add(photo);
                Board.Children.Add(visual);
                _selPhoto = _photos.Count - 1;

                TxtFile.Text = Path.GetFileName(path) + "  ·  " + bmp.Width + "×" + bmp.Height
                               + (_photos.Count > 1 ? "  ·  共 " + _photos.Count + " 张" : "");
                if (_photos.Count == 1) RegridAll();
                _zoomValue = _photos[_selPhoto].Scale;
                UpdateZoomUi(_zoomValue);
                UpdateOut();
                Render();
                SetStatus(append && _photos.Count > 1 ? "已追加第 " + _photos.Count + " 张照片可重叠" : "图片已载入，添加磁贴即可切图");
            }
            catch (Exception ex) { SetStatus("打不开图片：" + ex.Message); }
        }

        private async void OnOpenImageClick(object sender, RoutedEventArgs e)
        {
            string path = await NativePicker.PickImageAsync();
            if (string.IsNullOrEmpty(path)) return;
            LoadImage(path, true);
        }

        private void OnBoardDragOver(object sender, Microsoft.UI.Xaml.DragEventArgs e)
        {
            bool ok = e.DataView.Contains(StandardDataFormats.StorageItems);
            e.AcceptedOperation = ok ? DataPackageOperation.Copy : DataPackageOperation.None;
            e.Handled = true;
        }

        private void OnTileButtonClick(object sender, RoutedEventArgs e)
        {
            if (_suppressClick) { _suppressClick = false; return; }
            var b = sender as Button;
            string kind = b != null ? b.Tag as string : null;
            if (!string.IsNullOrEmpty(kind)) AddBox(kind, null);
        }

        private async void OnBoardDrop(object sender, Microsoft.UI.Xaml.DragEventArgs e)
        {
            try
            {
                if (!e.DataView.Contains(StandardDataFormats.StorageItems)) return;
                var items = await e.DataView.GetStorageItemsAsync();
                if (items.Count == 0) return;
                var f = items[0] as StorageFile;
                if (f == null) return;
                string ext = Path.GetExtension(f.Path).ToLowerInvariant();
                if (Array.IndexOf(new[] { ".png", ".jpg", ".jpeg", ".bmp", ".gif", ".webp" }, ext) < 0)
                { SetStatus("拖进来的不是图片"); return; }
                LoadImage(f.Path, true);
                SetStatus("已拖入 " + f.Name);
            }
            catch (Exception ex) { SetStatus("拖入失败：" + ex.Message); }
        }

        private static Button FindTileButton(DependencyObject o)
        {
            while (o != null)
            {
                var b = o as Button;
                if (b != null)
                {
                    string k = b.Tag as string;
                    if (k == "large" || k == "wide" || k == "medium" || k == "small") return b;
                }
                o = VisualTreeHelper.GetParent(o);
            }
            return null;
        }

        private void OnPullPressed(object sender, PointerRoutedEventArgs e)
        {
            var btn = FindTileButton(e.OriginalSource as DependencyObject);
            if (btn == null) return;
            _suppressClick = false;
            _pendingKind = btn.Tag as string;
            _pressPt = e.GetCurrentPoint(Board).Position;
            _pulling = false;
            try { btn.CapturePointer(e.Pointer); } catch { }
        }

        private void OnPullMoved(object sender, PointerRoutedEventArgs e)
        {
            if (_pendingKind.Length == 0) return;
            var pt = e.GetCurrentPoint(Board).Position;
            if (!_pulling)
            {
                if (Math.Abs(pt.X - _pressPt.X) + Math.Abs(pt.Y - _pressPt.Y) < 8) return;
                _pulling = true;
                _suppressClick = true;
                AddBox(_pendingKind, pt);
            }
            if (_selBox >= 0 && _selBox < _boxes.Count)
            {
                var b = _boxes[_selBox];
                b.X = pt.X - b.W / 2; b.Y = pt.Y - b.H / 2;
                Render();
            }
            e.Handled = true;
        }

        private void OnPullReleased(object sender, PointerRoutedEventArgs e)
        {
            if (_pendingKind.Length == 0) return;
            if (_pulling && _selBox >= 0 && _selBox < _boxes.Count)
            {
                SnapBoxToGrid(_boxes[_selBox], _selBox);
                Render();
                SetStatus("已拉出" + NameOf(_pendingKind) + "磁贴并吸附网格");
            }
            _pendingKind = ""; _pulling = false;
        }

        private void Fit()
        {
            if (_photos.Count == 0) return;
            var p = _photos[0];
            p.Scale = FitScale(p.Bmp);
            p.X = (Board.ActualWidth - p.W) / 2;
            p.Y = (Board.ActualHeight - p.H) / 2;
            _gridX = p.X; _gridY = p.Y;
            RegridAll();
            UpdateZoomUi(p.Scale);
            Render();
        }

        private void OnFitClick(object sender, RoutedEventArgs e) { Fit(); }

        private void OnBoardSizeChanged(object sender, SizeChangedEventArgs e)
        {
            if (_photos.Count > 0 && e.PreviousSize.Width < 10) Fit();
        }

        private int GridCols()
        {
            double w = _photos.Count > 0 ? _photos[0].W : Board.ActualWidth;
            return Math.Max(4, (int)(w / Cell));
        }

        private bool FreeAt(int col, int row, int cw, int ch)
        {
            for (int r = row; r < row + ch; r++)
                for (int c = col; c < col + cw; c++)
                    if (_occupied.Contains((c, r))) return false;
            return true;
        }

        private (int Col, int Row) FindSlot(int cw, int ch)
        {
            int cols = GridCols();
            for (int row = 0; row < 64; row++)
                for (int col = 0; col <= cols - cw; col++)
                    if (FreeAt(col, row, cw, ch)) return (col, row);
            return (0, 0);
        }

        private void Mark(CutBox b)
        {
            for (int r = b.Row; r < b.Row + b.CellsH; r++)
                for (int c = b.Col; c < b.Col + b.CellsW; c++)
                    _occupied.Add((c, r));
        }

        private void RebuildOccupancy(int skip = -1)
        {
            _occupied.Clear();
            for (int i = 0; i < _boxes.Count; i++)
                if (i != skip) Mark(_boxes[i]);
        }

        private void PlaceAtGrid(CutBox b, int col, int row)
        {
            b.Col = col; b.Row = row;
            b.X = _gridX + col * Cell;
            b.Y = _gridY + row * Cell;
            b.W = b.CellsW * UnitPixel + (b.CellsW - 1) * MinGap;
            b.H = b.CellsH * UnitPixel + (b.CellsH - 1) * MinGap;
        }

        private void RegridAll()
        {
            _occupied.Clear();
            foreach (var b in _boxes)
            {
                var s = FindSlot(b.CellsW, b.CellsH);
                PlaceAtGrid(b, s.Col, s.Row);
                Mark(b);
            }
        }

        private void SnapBoxToGrid(CutBox b, int selfIndex)
        {
            int cols = GridCols();
            int col = (int)Math.Round((b.X - _gridX) / Cell);
            int row = (int)Math.Round((b.Y - _gridY) / Cell);
            col = Math.Max(0, Math.Min(Math.Max(0, cols - b.CellsW), col));
            row = Math.Max(0, row);
            RebuildOccupancy(selfIndex);
            if (!FreeAt(col, row, b.CellsW, b.CellsH))
            {
                var s = FindSlot(b.CellsW, b.CellsH);
                col = s.Col; row = s.Row;
            }
            PlaceAtGrid(b, col, row);
            RebuildOccupancy();
        }

        private void AddBox(string kind, Windows.Foundation.Point? at)
        {
            if (_photos.Count == 0) { SetStatus("先打开一张图片"); return; }
            var (_, _, cw, ch) = SpecOf(kind);
            RebuildOccupancy();
            int col, row;
            if (at.HasValue)
            {
                col = (int)Math.Round((at.Value.X - _gridX) / Cell);
                row = (int)Math.Round((at.Value.Y - _gridY) / Cell);
                col = Math.Max(0, Math.Min(Math.Max(0, GridCols() - cw), col));
                row = Math.Max(0, row);
                if (!FreeAt(col, row, cw, ch))
                {
                    var s = FindSlot(cw, ch); col = s.Col; row = s.Row;
                }
            }
            else { var s = FindSlot(cw, ch); col = s.Col; row = s.Row; }

            var label = new TextBlock
            {
                Text = "", Foreground = new SolidColorBrush(Microsoft.UI.Colors.White),
                FontSize = 12, VerticalAlignment = VerticalAlignment.Top,
                HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(4, 2, 0, 0)
            };
            var handle = new Border
            {
                Width = 12, Height = 12,
                Background = new SolidColorBrush(Microsoft.UI.Colors.White),
                BorderBrush = new SolidColorBrush(Accent.ToWinUi()),
                BorderThickness = new Thickness(1),
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(0, 0, 2, 2)
            };
            var grid = new Grid();
            grid.Children.Add(label); grid.Children.Add(handle);
            var visual = new Border
            {
                Background = new SolidColorBrush(System.Drawing.Color.FromArgb(24, 91, 124, 246).ToWinUi()),
                BorderBrush = new SolidColorBrush(Idle.ToWinUi()),
                BorderThickness = new Thickness(2),
                CornerRadius = new CornerRadius(4), Child = grid
            };

            var box = new CutBox
            {
                Kind = kind, CellsW = cw, CellsH = ch,
                Visual = visual, Label = label
            };
            PlaceAtGrid(box, col, row);
            _boxes.Add(box);
            Mark(box);
            _selBox = _boxes.Count - 1;
            Board.Children.Add(visual);
            Render();
            SetStatus("已添加" + NameOf(kind) + "磁贴，共 " + _boxes.Count + " 块自动紧贴、不重叠");
        }

        private void DeleteSelected()
        {
            if (_selBox >= 0 && _selBox < _boxes.Count)
            {
                string nm = NameOf(_boxes[_selBox].Kind);
                Board.Children.Remove(_boxes[_selBox].Visual);
                _boxes.RemoveAt(_selBox);
                _selBox = Math.Min(_selBox, _boxes.Count - 1);
                RebuildOccupancy();
                Render();
                SetStatus("已删除" + nm + "磁贴，剩 " + _boxes.Count + " 块");
                return;
            }
            if (_selPhoto >= 0 && _selPhoto < _photos.Count)
                DeletePhoto(_selPhoto);
        }

        private void DeletePhoto(int idx)
        {
            if (idx < 0 || idx >= _photos.Count) return;
            var p = _photos[idx];
            Board.Children.Remove(p.Visual);
            p.Visual.RightTapped -= OnPhotoRightTapped;
            p.Bmp.Dispose();
            _photos.RemoveAt(idx);
            _selPhoto = Math.Min(idx, _photos.Count - 1);
            Render();
            SetStatus("已删除一张照片，剩 " + _photos.Count + " 张");
        }

        private void OnPhotoRightTapped(object sender, RightTappedRoutedEventArgs e)
        {
            var img = sender as Microsoft.UI.Xaml.Controls.Image;
            if (img == null) return;
            int idx = -1;
            for (int i = 0; i < _photos.Count; i++)
                if (_photos[i].Visual == img) { idx = i; break; }
            if (idx < 0) return;

            _selPhoto = idx; _selBox = -1;
            Render();

            var menu = new MenuFlyout();
            var del = new MenuFlyoutItem { Text = "删除这张图片" };
            int captured = idx;
            del.Click += delegate { DeletePhoto(captured); };
            menu.Items.Add(del);
            menu.ShowAt(img, new Windows.Foundation.Point(0, 0));
            e.Handled = true;
        }

        private void OnDeleteClick(object sender, RoutedEventArgs e) { DeleteSelected(); }

        private void OnClearClick(object sender, RoutedEventArgs e)
        {
            foreach (var b in _boxes) Board.Children.Remove(b.Visual);
            _boxes.Clear(); _occupied.Clear(); _selBox = -1;
            Render();
            SetStatus("磁贴已清空照片保留");
        }

        private void OnKeyDown(object sender, KeyRoutedEventArgs e)
        {
            if (e.Key == Windows.System.VirtualKey.Delete) { DeleteSelected(); e.Handled = true; }
        }

        private void Render()
        {
            TxtEmpty.Visibility = _photos.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            for (int i = 0; i < _photos.Count; i++)
            {
                var p = _photos[i];
                p.Visual.Width = p.W; p.Visual.Height = p.H;
                Canvas.SetLeft(p.Visual, p.X); Canvas.SetTop(p.Visual, p.Y);
                Canvas.SetZIndex(p.Visual, i);
                p.Visual.Opacity = (i == _selPhoto ? 1.0 : 0.96);
            }
            for (int i = 0; i < _boxes.Count; i++)
            {
                var b = _boxes[i];
                b.Visual.Width = b.W; b.Visual.Height = b.H;
                Canvas.SetLeft(b.Visual, b.X); Canvas.SetTop(b.Visual, b.Y);
                Canvas.SetZIndex(b.Visual, 100 + i);
                b.Visual.BorderBrush = new SolidColorBrush((i == _selBox ? Accent : Idle).ToWinUi());
                b.Visual.BorderThickness = new Thickness(i == _selBox ? 3 : 2);
                var (w, h, _, _) = SpecOf(b.Kind);
                b.Label.Text = (i + 1) + " · " + NameOf(b.Kind) + " " + w + "×" + h;
            }
        }

        private void OnBoardPressed(object sender, PointerRoutedEventArgs e)
        {
            if (_pulling) return;
            if (FindTileButton(e.OriginalSource as DependencyObject) != null) return;
            this.Focus(FocusState.Programmatic);
            var pp = e.GetCurrentPoint(Board);
            var pt = pp.Position;
            _last = pt;

            if (pp.Properties.IsMiddleButtonPressed)
            { DeleteSelected(); e.Handled = true; return; }

            _mode = "pan_all";
            for (int i = _boxes.Count - 1; i >= 0; i--)
            {
                var b = _boxes[i];
                if (Math.Abs(pt.X - (b.X + b.W)) <= Handle && Math.Abs(pt.Y - (b.Y + b.H)) <= Handle)
                { _selBox = i; _selPhoto = -1; _mode = "resize"; break; }
                if (pt.X >= b.X && pt.X <= b.X + b.W && pt.Y >= b.Y && pt.Y <= b.Y + b.H)
                { _selBox = i; _selPhoto = -1; _mode = "move_box"; break; }
            }
            if (_mode == "pan_all")
            {
                for (int i = _photos.Count - 1; i >= 0; i--)
                {
                    var p = _photos[i];
                    if (pt.X >= p.X && pt.X <= p.X + p.W && pt.Y >= p.Y && pt.Y <= p.Y + p.H)
                    { _selPhoto = i; _selBox = -1; _mode = "move_photo"; break; }
                }
            }
            try { Board.CapturePointer(e.Pointer); } catch { }
            Render();
            e.Handled = true;
        }

        private void OnBoardMoved(object sender, PointerRoutedEventArgs e)
        {
            if (_pulling || string.IsNullOrEmpty(_mode) || _photos.Count == 0) return;
            var pt = e.GetCurrentPoint(Board).Position;
            double dx = pt.X - _last.X, dy = pt.Y - _last.Y;
            _last = pt;

            if (_mode == "pan_all")
            {
                foreach (var p in _photos) { p.X += dx; p.Y += dy; }
                foreach (var b in _boxes) { b.X += dx; b.Y += dy; }
                _gridX += dx; _gridY += dy;
            }
            else if (_mode == "move_photo" && _selPhoto >= 0 && _selPhoto < _photos.Count)
            {
                var p = _photos[_selPhoto]; p.X += dx; p.Y += dy;
            }
            else if (_selBox >= 0 && _selBox < _boxes.Count)
            {
                var b = _boxes[_selBox];
                if (_mode == "move_box") { b.X += dx; b.Y += dy; }
                else if (_mode == "resize")
                {

                    double w = Math.Max(UnitPixel, b.W + dx);
                    double h = Math.Max(UnitPixel, b.H + dy);
                    int cw = Math.Max(1, (int)Math.Round((w + MinGap) / Cell));
                    int ch = Math.Max(1, (int)Math.Round((h + MinGap) / Cell));
                    string kind = KindForCells(cw, ch);
                    var (_, _, ncw, nch) = SpecOf(kind);
                    b.Kind = kind;
                    b.CellsW = ncw; b.CellsH = nch;
                    b.W = ncw * UnitPixel + (ncw - 1) * MinGap;
                    b.H = nch * UnitPixel + (nch - 1) * MinGap;
                }
            }
            Render();
        }

        private void OnBoardReleased(object sender, PointerRoutedEventArgs e)
        {
            if (_pulling) { _mode = ""; return; }
            string mode = _mode;
            _mode = "";
            try { Board.ReleasePointerCapture(e.Pointer); } catch { }

            if (mode == "move_box" || mode == "resize")
            {
                if (_selBox >= 0 && _selBox < _boxes.Count)
                {
                    var b = _boxes[_selBox];
                    SnapBoxToGrid(b, _selBox);
                    SetStatus("磁贴已吸附到网格间距固定最小，不会重叠");
                }
            }
            else if (mode == "move_photo") SnapSelectedPhoto();
            Render();
        }

        private void SnapSelectedPhoto()
        {
            if (ChkSnap.IsChecked != true || _selPhoto < 0 || _selPhoto >= _photos.Count) return;
            double strength = SnapStrength();
            if (strength <= 0) return;
            var p = _photos[_selPhoto];
            double best = strength, bx = p.X, by = p.Y;
            bool hit = false;

            for (int i = 0; i < _photos.Count; i++)
            {
                if (i == _selPhoto) continue;
                var q = _photos[i];
                double d = Math.Sqrt((p.X - q.X) * (p.X - q.X) + (p.Y - q.Y) * (p.Y - q.Y));
                if (d < best) { best = d; bx = q.X; by = q.Y; hit = true; }
            }
            foreach (var b in _boxes)
            {
                double d = Math.Sqrt((p.X - b.X) * (p.X - b.X) + (p.Y - b.Y) * (p.Y - b.Y));
                if (d < best) { best = d; bx = b.X; by = b.Y; hit = true; }
            }
            if (hit)
            {
                p.X = bx; p.Y = by;
                SetStatus("已左上角吸附强度 " + (int)strength + "");
            }
        }

        private void OnBoardWheel(object sender, PointerRoutedEventArgs e)
        {
            if (_photos.Count == 0) return;
            var pp = e.GetCurrentPoint(Board);
            int delta = pp.Properties.MouseWheelDelta;
            int idx = _selPhoto >= 0 ? _selPhoto : 0;
            var p = _photos[idx];
            double s = Math.Max(MinScale, Math.Min(MaxScale, p.Scale + (delta > 0 ? 0.02 : -0.02)));
            if (Math.Abs(s - p.Scale) < 0.000001) return;
            p.Scale = s;
            _zoomValue = s;
            UpdateZoomUi(s);
            Render();
            SetStatus("第 " + (idx + 1) + " 张图片缩放 " + Math.Round(s * 100) + "%");
            e.Handled = true;
        }

        private double ExportScale()
        {
            if (_photos.Count == 0) return 1;
            var p = _photos[0];
            return Math.Max(0.1, Math.Min(8, p.Bmp.Width / Math.Max(1, p.W)));
        }

        private Bitmap BuildComposite(out double minX, out double minY, out double es)
        {
            minX = double.MaxValue; minY = double.MaxValue;
            double maxX = double.MinValue, maxY = double.MinValue;
            foreach (var p in _photos)
            {
                minX = Math.Min(minX, p.X); minY = Math.Min(minY, p.Y);
                maxX = Math.Max(maxX, p.X + p.W); maxY = Math.Max(maxY, p.Y + p.H);
            }
            if (_photos.Count == 0) { minX = 0; minY = 0; es = 1; return null; }

            es = ExportScale();
            double cw = (maxX - minX) * es, ch = (maxY - minY) * es;
            const double cap = 8000;
            if (cw > cap || ch > cap)
            {
                es *= Math.Min(cap / cw, cap / ch);
                cw = (maxX - minX) * es; ch = (maxY - minY) * es;
            }
            var bmp = new Bitmap(Math.Max(1, (int)Math.Ceiling(cw)), Math.Max(1, (int)Math.Ceiling(ch)),
                PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(bmp))
            {
                g.Clear(System.Drawing.Color.Transparent);
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.CompositingQuality = CompositingQuality.HighQuality;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                foreach (var p in _photos)
                {
                    g.DrawImage(p.Bmp, new RectangleF(
                        (float)((p.X - minX) * es), (float)((p.Y - minY) * es),
                        (float)(p.W * es), (float)(p.H * es)));
                }
            }
            return bmp;
        }

        private Bitmap BuildSingleComposite(Photo p, out double minX, out double minY, out double es)
        {
            minX = p.X; minY = p.Y;
            es = Math.Max(0.1, Math.Min(8, p.Bmp.Width / Math.Max(1, p.W)));
            double cw = p.W * es, ch = p.H * es;
            const double cap = 8000;
            if (cw > cap || ch > cap)
            {
                es *= Math.Min(cap / cw, cap / ch);
                cw = p.W * es; ch = p.H * es;
            }
            var bmp = new Bitmap(Math.Max(1, (int)Math.Ceiling(cw)), Math.Max(1, (int)Math.Ceiling(ch)),
                PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(bmp))
            {
                g.Clear(System.Drawing.Color.Transparent);
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.CompositingQuality = CompositingQuality.HighQuality;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.DrawImage(p.Bmp, new RectangleF(0, 0, (float)(p.W * es), (float)(p.H * es)));
            }
            return bmp;
        }

        private System.Drawing.Rectangle RectOf(double x0, double y0, double w, double h, Bitmap comp)
        {
            int l = (int)Math.Round(Math.Max(0, Math.Min(comp.Width, x0)));
            int t = (int)Math.Round(Math.Max(0, Math.Min(comp.Height, y0)));
            int r = (int)Math.Round(Math.Max(0, Math.Min(comp.Width, x0 + w)));
            int b = (int)Math.Round(Math.Max(0, Math.Min(comp.Height, y0 + h)));
            return System.Drawing.Rectangle.FromLTRB(l, t, Math.Max(l + 1, r), Math.Max(t + 1, b));
        }

        private Bitmap ResizeCrop(Bitmap comp, System.Drawing.Rectangle rect, int tw, int th)
        {
            using (var crop = comp.Clone(rect, PixelFormat.Format32bppArgb))
            {
                var outBmp = new Bitmap(tw, th, PixelFormat.Format32bppArgb);
                using (var g = Graphics.FromImage(outBmp))
                {
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.CompositingQuality = CompositingQuality.HighQuality;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    g.DrawImage(crop, new System.Drawing.Rectangle(0, 0, tw, th));
                }
                return outBmp;
            }
        }

        private string ExtOf() { return ".png"; }
        private void SavePic(Bitmap pic, string path) { pic.Save(path, ImageFormat.Png); }

        private List<string> NamesOfBoxes(string dir, int photoIndex)
        {
            var counters = new Dictionary<string, int>();
            var names = new List<string>();
            string ext = ExtOf();
            string prefix = "照片" + (photoIndex + 1) + "_";

            var existing = new Dictionary<string, int>();
            try
            {
                if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir))
                {
                    foreach (var f in Directory.GetFiles(dir, prefix + "*" + ext))
                    {
                        string fn = Path.GetFileNameWithoutExtension(f);
                        string rest = fn.Substring(prefix.Length);
                        if (rest.Length < 2) continue;
                        char kind = rest[0];
                        if (kind != '大' && kind != '宽' && kind != '中' && kind != '小') continue;
                        string num = rest.Substring(1);
                        if (int.TryParse(num, out int v) && v > 0)
                        {
                            string k = kind.ToString();
                            if (!existing.TryGetValue(k, out int cur) || v > cur) existing[k] = v;
                        }
                    }
                }
            }
            catch { }

            foreach (var b in _boxes)
            {
                string k = CJK(b.Kind);
                int n = counters.TryGetValue(k, out int v) ? v + 1 : 1;
                if (existing.TryGetValue(k, out int start) && n == 1) n = start + 1;
                counters[k] = n;
                names.Add(prefix + k + n.ToString("000") + ext);
            }
            return names;
        }

        private List<string> SaveCrops(string dir)
        {
            Directory.CreateDirectory(dir);
            var files = new List<string>();

            for (int pi = 0; pi < _photos.Count; pi++)
            {
                var p = _photos[pi];
                var names = NamesOfBoxes(dir, pi);
                using (var comp = BuildSingleComposite(p, out double minX, out double minY, out double es))
                {
                    if (comp == null) continue;
                    for (int i = 0; i < _boxes.Count; i++)
                    {
                        var b = _boxes[i];
                        var (tw, th, _, _) = SpecOf(b.Kind);
                        var rect = RectOf((b.X - minX) * es, (b.Y - minY) * es, b.W * es, b.H * es, comp);
                        using (var pic = ResizeCrop(comp, rect, tw, th))
                        {
                            string path = Path.Combine(dir, names[i]);
                            SavePic(pic, path);
                            files.Add(path);
                        }
                    }
                }
            }
            return files;
        }

        private void OnFullClick(object sender, RoutedEventArgs e)
        {
            if (_photos.Count == 0) { SetStatus("先打开图片"); return; }
            try
            {
                string dir = OutputDir();
                Directory.CreateDirectory(dir);
                string ext = ExtOf();
                int baseN = 1;
                while (File.Exists(Path.Combine(dir, baseN + ".png")) ||
                       File.Exists(Path.Combine(dir, baseN + ".jpg")) ||
                       File.Exists(Path.Combine(dir, baseN + ".gif"))) baseN++;

                int saved = 0;
                for (int i = 0; i < _photos.Count; i++)
                {
                    var p = _photos[i];
                    string path = Path.Combine(dir, (baseN + i) + ext);
                    using (var copy = new Bitmap(p.Bmp))
                        SavePic(copy, path);
                    saved++;
                }
                SetStatus("整图已取出 " + saved + " 张照片每张单独导出→ " + dir);
            }
            catch (Exception ex) { SetStatus("整图取出失败：" + ex.Message); }
        }

        private void WriteManifest(string dir)
        {
            var groups = new List<object>();
            for (int pi = 0; pi < _photos.Count; pi++)
            {
                var names = NamesOfBoxes(dir, pi);
                var items = new List<object>();
                for (int i = 0; i < _boxes.Count; i++)
                {
                    var b = _boxes[i];
                    var (w, h, _, _) = SpecOf(b.Kind);
                    items.Add(new
                    {
                        file = names[i],
                        size = b.Kind, pixels = new[] { w, h },
                        grid = new[] { b.Col, b.Row }
                    });
                }
                groups.Add(new { photo = pi + 1, source = _photos[pi].Path, items });
            }
            var manifest = new { photos = groups.Count, format = ExtOf(), groups };
            File.WriteAllText(Path.Combine(dir, "切图清单.json"),
                JsonSerializer.Serialize(manifest, new JsonSerializerOptions { WriteIndented = true }),
                new System.Text.UTF8Encoding(false));
        }

        private void OnExportHereClick(object sender, RoutedEventArgs e)
        {
            if (_photos.Count == 0 || _boxes.Count == 0) { SetStatus("先打开图片并添加磁贴"); return; }
            try
            {
                string dir = OutputDir();
                var files = SaveCrops(dir);
                if (files.Count == 0) { SetStatus("没有可导出的磁贴"); return; }
                WriteManifest(dir);
                SetStatus("已导出 " + _photos.Count + " 张照片 × " + _boxes.Count + " 块磁贴 = "
                          + files.Count + " 张 " + ExtOf().TrimStart('.').ToUpperInvariant()
                          + " + 切图清单.json 到 " + dir);
            }
            catch (Exception ex) { SetStatus("导出失败：" + ex.Message); }
        }

        private async void OnExportClick(object sender, RoutedEventArgs e)
        {
            if (_photos.Count == 0 || _boxes.Count == 0) { SetStatus("先打开图片并添加磁贴"); return; }
            string dir = await NativePicker.PickFolderAsync();
            if (string.IsNullOrEmpty(dir)) return;
            try
            {
                var files = SaveCrops(dir);
                WriteManifest(dir);
                SetStatus("已导出 " + _photos.Count + " 张照片 × " + _boxes.Count + " 块磁贴 = "
                          + files.Count + " 张 " + ExtOf().TrimStart('.').ToUpperInvariant()
                          + " + 切图清单.json 到 " + dir);
            }
            catch (Exception ex) { SetStatus("导出失败：" + ex.Message); }
        }

        private void OnOpenDirClick(object sender, RoutedEventArgs e)
        {
            try { Process.Start(new ProcessStartInfo { FileName = OutputDir(), UseShellExecute = true }); }
            catch (Exception ex) { SetStatus("打不开目录：" + ex.Message); }
        }

        private void SetStatus(string s) { TxtStatus.Text = s; }
    }

    internal static class ColorBridge
    {
        internal static Windows.UI.Color ToWinUi(this System.Drawing.Color c)
        {
            return Windows.UI.Color.FromArgb(c.A, c.R, c.G, c.B);
        }
    }
}
