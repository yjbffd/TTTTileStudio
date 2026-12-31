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
using SkiaSharp;
using Windows.ApplicationModel.DataTransfer;
using Windows.Storage;
namespace TTTTileStudio
{
    public sealed partial class CutterPage : Page
    {
        private bool _cutterHooked;
        private const double DisplayScale = 0.8;
        private const double Handle = 16;
        private const double MinScale = 0.05, MaxScale = 4.0;
        private const double DefaultImportScale = 0.15;
        private const double UnitPixel = 71 * DisplayScale;
        private const double MinGap = 6.0;
        private const double MinView = 0.1, MaxView = 4.0;
        private sealed class Photo
        {
            public Bitmap Bmp;
            public string Path;
            public Microsoft.UI.Xaml.Controls.Image Visual;
            public double X, Y, Scale;
            public int Z;
            public double W { get { return Bmp.Width * Scale; } }
            public double H { get { return Bmp.Height * Scale; } }
        }
        private sealed class CutBox
        {
            public string Kind;
            public double X, Y, W, H;
            public Border Visual;
            public TextBlock Label;
        }
        private readonly List<Photo> _photos = new List<Photo>();
        private int _zTop = 0;
        private readonly List<CutBox> _boxes = new List<CutBox>();
        private int _selBox = -1, _selPhoto = -1;
        private double _gridX = 40, _gridY = 40;
        private double _viewScale = 1.0, _viewX = 0, _viewY = 0;
        private string _mode = "";
        private bool _dialDragging = false;
        private double _snapValue = 24;
        private double _dialStartY = 0, _dialStartValue = 0;
        private readonly List<TextBlock> _dialRows = new List<TextBlock>();
        private bool _zoomDragging = false;
        private int _zoomIdx = 0;
        private bool _isFullscreen = false;
        private double _zoomValue = 1.00;
        private double _zoomStartY = 0, _zoomStartValue = 0;
        private readonly List<TextBlock> _zoomDialRows = new List<TextBlock>();
        private string _pendingKind = "";
        private bool _pulling = false, _suppressClick = false;
        private Windows.Foundation.Point _pressPt;
        private Windows.Foundation.Point _last;
        private double _grabX = 0, _grabY = 0;
        private double _resizeW0 = 0, _resizeH0 = 0;
        private Windows.Foundation.Point _resizeStart;
        private readonly List<string> _cropErrors = new List<string>();
        private static readonly System.Drawing.Color Accent = System.Drawing.Color.FromArgb(255, 91, 124, 246);
        private static readonly System.Drawing.Color Idle = System.Drawing.Color.FromArgb(255, 150, 158, 174);
        public CutterPage()
        {
            InitializeComponent();
            Loaded += delegate
            {
                if (_cutterHooked) return;
                _cutterHooked = true;
                this.AddHandler(UIElement.KeyDownEvent, new KeyEventHandler(OnKeyDown), true);
                this.AddHandler(UIElement.PointerPressedEvent, new PointerEventHandler(OnPullPressed), true);
                this.AddHandler(UIElement.PointerMovedEvent, new PointerEventHandler(OnPullMoved), true);
                this.AddHandler(UIElement.PointerReleasedEvent, new PointerEventHandler(OnPullReleased), true);
                BuildDialWheel();
                BuildZoomWheel();
                Board.SizeChanged += delegate { ApplyBoardClip(); };
                ApplyBoardClip();
            };
            Unloaded += delegate
            {
                _cutterHooked = false;
                if (_isFullscreen) SetCutterFullscreen(false);
                ClearPhotos();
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
        private static (double W, double H) BoxSizeOf(string kind)
        {
            int uw = 1, uh = 1;
            switch (kind)
            {
                case "large": uw = 4; uh = 4; break;
                case "wide": uw = 4; uh = 2; break;
                case "medium": uw = 2; uh = 2; break;
            }
            return (uw * UnitPixel + (uw - 1) * MinGap, uh * UnitPixel + (uh - 1) * MinGap);
        }
        private static string KindForSize(double w, double h)
        {
            double step = UnitPixel + MinGap;
            int cw = Math.Max(1, (int)Math.Round((w + MinGap) / step));
            int ch = Math.Max(1, (int)Math.Round((h + MinGap) / step));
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
        private int ZoomIdx()
        {
            if (_photos.Count == 0) return 0;
            if (_selPhoto >= 0 && _selPhoto < _photos.Count) return _selPhoto;
            return Math.Max(0, Math.Min(_photos.Count - 1, _zoomIdx));
        }
        private double CurrentZoom()
        {
            if (_photos.Count == 0) return _zoomValue;
            return _photos[ZoomIdx()].Scale;
        }
        private void UpdateZoomUi(double v)
        {
            _zoomValue = Math.Max(MinScale, Math.Min(MaxScale, v));
            int pct = (int)Math.Round(_zoomValue * 100);
            if (BtnZoom != null) BtnZoom.Content = pct + "%";
            if (ZoomDialValue != null) ZoomDialValue.Text = "缩放 " + pct + "%";
            for (int i = 0; i < _zoomDialRows.Count; i++)
            {
                int n = Math.Max((int)Math.Round(MinScale * 100), Math.Min((int)Math.Round(MaxScale * 100), pct + (i - 2)));
                var t = _zoomDialRows[i];
                t.Text = n + "%";
                int d = Math.Abs(i - 2);
                t.FontSize = d == 0 ? 34 : (d == 1 ? 24 : 18);
                t.Opacity = d == 0 ? 1.0 : (d == 1 ? 0.55 : 0.28);
            }
        }
        private void ApplyZoom(double v)
        {
            double s = Math.Max(MinScale, Math.Min(MaxScale, v));
            UpdateZoomUi(s);
            if (_photos.Count == 0) return;
            int idx = ZoomIdx();
            var p = _photos[idx];
            if (Math.Abs(s - p.Scale) < 0.000001) return;
            p.Scale = s;
            Render();
        }
        private void OnZoomUpClick(object sender, RoutedEventArgs e) { ApplyZoom(CurrentZoom() + 0.01); }
        private void OnZoomDownClick(object sender, RoutedEventArgs e) { ApplyZoom(CurrentZoom() - 0.01); }
        private void OnFullscreenClick(object sender, RoutedEventArgs e)
        {
            SetCutterFullscreen(!_isFullscreen);
        }
        private void SetCutterFullscreen(bool on)
        {
            _isFullscreen = on;
            if (IconFullscreen != null) IconFullscreen.Glyph = on ? "\uE73F" : "\uE740";
            try
            {
                var win = App.MainWindow as MainWindow;
                if (win != null) win.SetCutterFullscreen(on);
            }
            catch { }
        }
        private void OnBoardZoomOutClick(object sender, RoutedEventArgs e) { ZoomBoard(-0.1); }
        private void OnBoardZoomInClick(object sender, RoutedEventArgs e) { ZoomBoard(0.1); }
        private void ApplyBoardClip()
        {
            Board.Clip = new RectangleGeometry
            {
                Rect = new Windows.Foundation.Rect(0, 0, Board.ActualWidth, Board.ActualHeight)
            };
        }
        private void ApplyBoardView()
        {
            if (BoardTf == null) return;
            BoardTf.ScaleX = _viewScale; BoardTf.ScaleY = _viewScale;
            BoardTf.TranslateX = _viewX; BoardTf.TranslateY = _viewY;
        }
        private void ResetBoardView()
        {
            _viewScale = 1.0; _viewX = 0; _viewY = 0;
            ApplyBoardView();
        }
        private void ZoomBoard(double delta)
        {
            double old = _viewScale;
            double ns = Math.Max(MinView, Math.Min(MaxView, Math.Round(old + delta, 2)));
            if (Math.Abs(ns - old) < 0.0001) return;
            double ax = Board.ActualWidth / 2, ay = Board.ActualHeight / 2;
            double cx = (ax - _viewX) / old, cy = (ay - _viewY) / old;
            _viewScale = ns;
            _viewX = ax - cx * ns;
            _viewY = ay - cy * ns;
            ApplyBoardView();
        }
        private Windows.Foundation.Point ContentPoint(PointerRoutedEventArgs e)
        {
            var v = e.GetCurrentPoint(Board).Position;
            return new Windows.Foundation.Point((v.X - _viewX) / _viewScale, (v.Y - _viewY) / _viewScale);
        }
        private void OnZoomWheel(object sender, PointerRoutedEventArgs e)
        {
            int d = e.GetCurrentPoint(BtnZoom).Properties.MouseWheelDelta;
            ApplyZoom(CurrentZoom() + (d > 0 ? 0.02 : -0.02));
            e.Handled = true;
        }
        private void OnZoomDialWheel(object sender, PointerRoutedEventArgs e)
        {
            int d = e.GetCurrentPoint(ZoomDial).Properties.MouseWheelDelta;
            ApplyZoom(CurrentZoom() + (d > 0 ? 0.02 : -0.02));
            e.Handled = true;
        }
        private void OnZoomDialPressed(object sender, PointerRoutedEventArgs e)
        {
            _zoomDragging = true;
            _zoomStartY = e.GetCurrentPoint(ZoomDial).Position.Y;
            _zoomStartValue = CurrentZoom();
            try { ZoomDial.CapturePointer(e.Pointer); } catch { }
            e.Handled = true;
        }
        private void OnZoomDialMoved(object sender, PointerRoutedEventArgs e)
        {
            if (!_zoomDragging) return;
            double dy = e.GetCurrentPoint(ZoomDial).Position.Y - _zoomStartY;
            ApplyZoom(_zoomStartValue - dy / 600.0);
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
        private static string OutputRoot()
        {
            string root = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "TileStudio");
            Directory.CreateDirectory(root);
            return root;
        }
        private static string NewRunDir(string parent)
        {
            Directory.CreateDirectory(parent);
            string stamp = DateTime.Now.ToString("MMdd-HHmmss");
            string d = Path.Combine(parent, stamp);
            int n = 2;
            while (Directory.Exists(d)) d = Path.Combine(parent, stamp + "_" + n++);
            Directory.CreateDirectory(d);
            return d;
        }
        private double FitScale(Bitmap b)
        {
            double cw = Math.Max(1, Board.ActualWidth), ch = Math.Max(1, Board.ActualHeight);
            return Math.Max(MinScale, Math.Min(MaxScale, Math.Min(cw / b.Width, ch / b.Height) * 0.9));
        }
        private void ClearPhotos()
        {
            foreach (var b in _boxes) BoardContent.Children.Remove(b.Visual);
            _boxes.Clear();
            _selBox = -1;
            foreach (var p in _photos)
            {
                BoardContent.Children.Remove(p.Visual);
                p.Bmp.Dispose();
            }
            _photos.Clear();
            _selPhoto = -1;
            _zoomIdx = 0;
            ResetBoardView();
        }
        private static Bitmap BitmapFromPng(byte[] png)
        {
            using (var ms = new MemoryStream(png))
            using (var tmp = new Bitmap(ms))
                return tmp.Clone(new Rectangle(0, 0, tmp.Width, tmp.Height), PixelFormat.Format32bppArgb);
        }
        private void LoadImage(string path, bool append)
        {
            try
            {
                if (!append) ClearPhotos();
                byte[] png = ImageDecode.ToPng(path);
                Bitmap bmp = BitmapFromPng(png);
                double cw = Math.Max(1, Board.ActualWidth), ch = Math.Max(1, Board.ActualHeight);
                double s; double x, y;
                if (_photos.Count == 0)
                {
                    s = DefaultImportScale;
                    x = Math.Max(0, (cw - bmp.Width * s) / 2);
                    y = Math.Max(0, (ch - bmp.Height * s) / 2);
                    _gridX = x; _gridY = y;
                }
                else
                {
                    s = _photos[0].Scale;
                    x = _photos[0].X + _photos.Count * 12;
                    y = _photos[0].Y + _photos.Count * 12;
                }
                var visual = new Microsoft.UI.Xaml.Controls.Image { Stretch = Stretch.Fill };
                try
                {
                    var bi = new BitmapImage();
                    using (var ms = new MemoryStream(png))
                    using (var ras = ms.AsRandomAccessStream())
                        bi.SetSource(ras);
                    visual.Source = bi;
                }
                catch { visual.Source = new BitmapImage(new Uri(path, UriKind.Absolute)); }
                visual.RightTapped += OnPhotoRightTapped;
                var photo = new Photo { Bmp = bmp, Path = path, Visual = visual, X = x, Y = y, Scale = s, Z = ++_zTop };
                _photos.Add(photo);
                BoardContent.Children.Add(visual);
                _selPhoto = _photos.Count - 1;
                _zoomIdx = _selPhoto;
                if (_photos.Count == 1) { ResetBoardView(); RepackAll(); }
                _zoomValue = _photos[_selPhoto].Scale;
                UpdateZoomUi(_zoomValue);
                Render();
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
                int added = 0;
                foreach (var it in items)
                {
                    var f = it as StorageFile;
                    if (f == null) continue;
                    string ext = Path.GetExtension(f.Path).ToLowerInvariant();
                    if (Array.IndexOf(new[] { ".png", ".jpg", ".jpeg", ".bmp", ".gif", ".webp" }, ext) < 0) continue;
                    try { LoadImage(f.Path, true); added++; } catch (Exception ex) { try { SetStatus("跳过一张坏图：" + ex.Message); } catch { } }
                }
                if (added == 0) SetStatus("没有可用的图片");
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
            _pressPt = ContentPoint(e);
            _pulling = false;
            try { btn.CapturePointer(e.Pointer); } catch { }
        }
        private void OnPullMoved(object sender, PointerRoutedEventArgs e)
        {
            if (_pendingKind.Length == 0) return;
            var pt = ContentPoint(e);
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
                var sg = SnapPos(b, OthersOf(_selBox), pt.X - b.W / 2, pt.Y - b.H / 2);
                b.X = sg.X; b.Y = sg.Y;
                Render();
            }
            e.Handled = true;
        }
        private void OnPullReleased(object sender, PointerRoutedEventArgs e)
        {
            if (_pendingKind.Length == 0) return;
            if (_pulling && _selBox >= 0 && _selBox < _boxes.Count)
            {
                SnapBox(_boxes[_selBox], _selBox);
                Render();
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
            ResetBoardView();
            RepackAll();
            _zoomValue = _photos[ZoomIdx()].Scale;
            UpdateZoomUi(_zoomValue);
            Render();
        }
        private void OnFitClick(object sender, RoutedEventArgs e) { Fit(); }
        private static bool OverlapsAt(IList<CutBox> others, double x, double y, double w, double h)
        {
            for (int i = 0; i < others.Count; i++)
            {
                var o = others[i];
                if (x < o.X + o.W + MinGap && x + w + MinGap > o.X &&
                    y < o.Y + o.H + MinGap && y + h + MinGap > o.Y)
                    return true;
            }
            return false;
        }
        private (double X, double Y) FindSlot(string kind, IList<CutBox> others)
        {
            var (bw, bh) = BoxSizeOf(kind);
            double ox = _gridX, oy = _gridY;
            var cands = new List<(double X, double Y)> { (ox, oy) };
            foreach (var o in others)
            {
                cands.Add((o.X + o.W + MinGap, o.Y));
                cands.Add((o.X, o.Y + o.H + MinGap));
                cands.Add((o.X + o.W - bw, o.Y + o.H + MinGap));
                cands.Add((o.X + o.W + MinGap, o.Y + o.H - bh));
                cands.Add((o.X - bw - MinGap, o.Y));
                cands.Add((o.X, o.Y - bh - MinGap));
            }
            bool hasPhoto = _photos.Count > 0;
            double px = hasPhoto ? _photos[0].X : ox, py = hasPhoto ? _photos[0].Y : oy;
            double pr = px + (hasPhoto ? _photos[0].W : 0), pb = py + (hasPhoto ? _photos[0].H : 0);
            bool found = false;
            double bestX = 0, bestY = 0;
            foreach (var c in cands)
            {
                bool inside = !hasPhoto || (c.X >= px - 0.5 && c.Y >= py - 0.5 && c.X + bw <= pr + 0.5 && c.Y + bh <= pb + 0.5);
                if (!inside || OverlapsAt(others, c.X, c.Y, bw, bh)) continue;
                if (!found || c.Y < bestY - 0.5 || (Math.Abs(c.Y - bestY) <= 0.5 && c.X < bestX - 0.5))
                { found = true; bestX = c.X; bestY = c.Y; }
            }
            if (!found)
            {
                double bestOver = double.MaxValue;
                foreach (var c in cands)
                {
                    if (c.X < ox - 0.5 || c.Y < oy - 0.5) continue;
                    if (OverlapsAt(others, c.X, c.Y, bw, bh)) continue;
                    double over = hasPhoto ? Math.Max(0, c.X + bw - pr) + Math.Max(0, c.Y + bh - pb) : 0;
                    if (!found || over < bestOver - 0.5 ||
                        (Math.Abs(over - bestOver) <= 0.5 &&
                         (c.Y < bestY - 0.5 || (Math.Abs(c.Y - bestY) <= 0.5 && c.X < bestX - 0.5))))
                    { found = true; bestOver = over; bestX = c.X; bestY = c.Y; }
                }
            }
            if (found) return (bestX, bestY);
            double fx = ox, fy = oy;
            if (others.Count > 0)
            {
                double bottom = double.MinValue, left = double.MaxValue;
                foreach (var o in others)
                {
                    if (o.Y + o.H > bottom) bottom = o.Y + o.H;
                    if (o.X < left) left = o.X;
                }
                fx = Math.Max(ox, left);
                fy = bottom + MinGap;
            }
            int guard = 0;
            while (OverlapsAt(others, fx, fy, bw, bh) && guard++ < 200) fy += MinGap + 1;
            return (fx, fy);
        }
        private void RepackAll()
        {
            var placed = new List<CutBox>();
            foreach (var b in _boxes)
            {
                var (w, h) = BoxSizeOf(b.Kind);
                b.W = w; b.H = h;
                var (x, y) = FindSlot(b.Kind, placed);
                b.X = x; b.Y = y;
                placed.Add(b);
            }
        }
        private List<CutBox> OthersOf(int selfIndex)
        {
            var others = new List<CutBox>();
            for (int i = 0; i < _boxes.Count; i++)
                if (i != selfIndex) others.Add(_boxes[i]);
            return others;
        }
        private (double X, double Y) SnapPos(CutBox b, IList<CutBox> others, double x0, double y0)
        {
            double strength = SnapStrength();
            if (ChkSnap.IsChecked != true || strength <= 0) return (x0, y0);
            var xs = new List<double>();
            var ys = new List<double>();
            void Consider(double ox, double oy, double ow, double oh)
            {
                bool hOverlap = x0 < ox + ow && x0 + b.W > ox;
                bool vOverlap = y0 < oy + oh && y0 + b.H > oy;
                if (vOverlap)
                {
                    xs.Add(ox - b.W - MinGap); xs.Add(ox + ow + MinGap);
                    xs.Add(ox); xs.Add(ox + ow - b.W);
                }
                if (hOverlap)
                {
                    ys.Add(oy - b.H - MinGap); ys.Add(oy + oh + MinGap);
                    ys.Add(oy); ys.Add(oy + oh - b.H);
                }
            }
            foreach (var o in others) Consider(o.X, o.Y, o.W, o.H);
            bool hasX = false, hasY = false;
            double bx = x0, by = y0, dX = strength, dY = strength;
            foreach (double c in xs)
            {
                double d = Math.Abs(c - x0);
                if (d <= dX) { dX = d; bx = c; hasX = true; }
            }
            foreach (double c in ys)
            {
                double d = Math.Abs(c - y0);
                if (d <= dY) { dY = d; by = c; hasY = true; }
            }
            if (hasX && hasY && !OverlapsAt(others, bx, by, b.W, b.H)) return (bx, by);
            if (hasX && !OverlapsAt(others, bx, y0, b.W, b.H)) return (bx, y0);
            if (hasY && !OverlapsAt(others, x0, by, b.W, b.H)) return (x0, by);
            return (x0, y0);
        }
        private void SnapBox(CutBox b, int selfIndex)
        {
            var others = OthersOf(selfIndex);
            var (x, y) = SnapPos(b, others, b.X, b.Y);
            if (Math.Abs(x - b.X) > 0.01 || Math.Abs(y - b.Y) > 0.01) { b.X = x; b.Y = y; return; }
            if (OverlapsAt(others, b.X, b.Y, b.W, b.H))
            {
                var slot = FindSlot(b.Kind, others);
                b.X = slot.X; b.Y = slot.Y;
                return;
            }
            if (_photos.Count == 0) return;
            var p = _photos[0];
            if (p.W < b.W || p.H < b.H) return;
            bool outside = b.X < p.X - 0.5 || b.Y < p.Y - 0.5 ||
                           b.X + b.W > p.X + p.W + 0.5 || b.Y + b.H > p.Y + p.H + 0.5;
            if (!outside) return;
            double cx = Math.Max(p.X, Math.Min(p.X + p.W - b.W, b.X));
            double cy = Math.Max(p.Y, Math.Min(p.Y + p.H - b.H, b.Y));
            if (OverlapsAt(others, cx, cy, b.W, b.H))
            {
                var slot = FindSlot(b.Kind, others);
                b.X = slot.X; b.Y = slot.Y;
                return;
            }
            b.X = cx; b.Y = cy;
        }
        private void AddBox(string kind, Windows.Foundation.Point? at)
        {
            if (_photos.Count == 0) return;
            var (w, h) = BoxSizeOf(kind);
            double x, y;
            if (at.HasValue)
            {
                x = at.Value.X - w / 2; y = at.Value.Y - h / 2;
            }
            else
            {
                var s = FindSlot(kind, _boxes);
                x = s.X; y = s.Y;
            }
            var label = new TextBlock
            {
                Text = "", Foreground = new SolidColorBrush(Microsoft.UI.Colors.White),
                FontSize = 22, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                TextAlignment = TextAlignment.Center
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
                Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
                BorderBrush = new SolidColorBrush(Idle.ToWinUi()),
                BorderThickness = new Thickness(2),
                CornerRadius = new CornerRadius(4), Child = grid
            };
            var box = new CutBox
            {
                Kind = kind, X = x, Y = y, W = w, H = h,
                Visual = visual, Label = label
            };
            _boxes.Add(box);
            _selBox = _boxes.Count - 1;
            BoardContent.Children.Add(visual);
            Render();
        }
        private void DeleteSelected()
        {
            if (_selBox >= 0 && _selBox < _boxes.Count)
            {
                string nm = NameOf(_boxes[_selBox].Kind);
                BoardContent.Children.Remove(_boxes[_selBox].Visual);
                _boxes.RemoveAt(_selBox);
                _selBox = Math.Min(_selBox, _boxes.Count - 1);
                Render();
                return;
            }
            if (_selPhoto >= 0 && _selPhoto < _photos.Count)
                DeletePhoto(_selPhoto);
        }
        private void DeletePhoto(int idx)
        {
            if (idx < 0 || idx >= _photos.Count) return;
            var p = _photos[idx];
            BoardContent.Children.Remove(p.Visual);
            p.Visual.RightTapped -= OnPhotoRightTapped;
            p.Bmp.Dispose();
            _photos.RemoveAt(idx);
            _selPhoto = Math.Min(idx, _photos.Count - 1);
            if (_photos.Count > 0)
            {
                _zoomIdx = Math.Max(0, _selPhoto);
                _zoomValue = _photos[_zoomIdx].Scale;
                UpdateZoomUi(_zoomValue);
            }
            Render();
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
            _zoomIdx = idx; _zoomValue = _photos[idx].Scale; UpdateZoomUi(_zoomValue);
            _photos[idx].Z = ++_zTop;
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
            foreach (var b in _boxes) BoardContent.Children.Remove(b.Visual);
            _boxes.Clear(); _selBox = -1;
            Render();
        }
        private void OnKeyDown(object sender, KeyRoutedEventArgs e)
        {
            if (e.Key == Windows.System.VirtualKey.Delete) { DeleteSelected(); e.Handled = true; }
            else if (e.Key == Windows.System.VirtualKey.Escape && _isFullscreen)
            {
                SetCutterFullscreen(false);
                e.Handled = true;
            }
        }
        private void Render()
        {
            TxtEmpty.Visibility = _photos.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            for (int i = 0; i < _photos.Count; i++)
            {
                var p = _photos[i];
                p.Visual.Width = p.W; p.Visual.Height = p.H;
                Canvas.SetLeft(p.Visual, p.X); Canvas.SetTop(p.Visual, p.Y);
                Canvas.SetZIndex(p.Visual, p.Z);
                p.Visual.Opacity = (i == _selPhoto ? 1.0 : 0.96);
            }
            for (int i = 0; i < _boxes.Count; i++)
            {
                var b = _boxes[i];
                b.Visual.Width = b.W; b.Visual.Height = b.H;
                Canvas.SetLeft(b.Visual, b.X); Canvas.SetTop(b.Visual, b.Y);
                Canvas.SetZIndex(b.Visual, 10000 + i);
                b.Visual.BorderBrush = new SolidColorBrush((i == _selBox ? Accent : Idle).ToWinUi());
                b.Visual.BorderThickness = new Thickness(i == _selBox ? 3 : 2);
                b.Label.Text = (i + 1).ToString();
            }
        }
        private void OnBoardPressed(object sender, PointerRoutedEventArgs e)
        {
            if (_pulling) return;
            if (FindTileButton(e.OriginalSource as DependencyObject) != null) return;
            this.Focus(FocusState.Programmatic);
            var pp = e.GetCurrentPoint(Board);
            var pt = ContentPoint(e);
            _last = pt;
            if (pp.Properties.IsMiddleButtonPressed)
            { DeleteSelected(); e.Handled = true; return; }
            _mode = "pan_all";
            for (int i = _boxes.Count - 1; i >= 0; i--)
            {
                var b = _boxes[i];
                if (Math.Abs(pt.X - (b.X + b.W)) <= Handle && Math.Abs(pt.Y - (b.Y + b.H)) <= Handle)
                {
                    _selBox = i; _selPhoto = -1; _mode = "resize";
                    _resizeW0 = b.W; _resizeH0 = b.H; _resizeStart = pt;
                    break;
                }
                if (pt.X >= b.X && pt.X <= b.X + b.W && pt.Y >= b.Y && pt.Y <= b.Y + b.H)
                {
                    _selBox = i; _selPhoto = -1; _mode = "move_box";
                    _grabX = pt.X - b.X; _grabY = pt.Y - b.Y;
                    break;
                }
            }
            if (_mode == "pan_all")
            {
                int hit = -1;
                for (int i = 0; i < _photos.Count; i++)
                {
                    var q = _photos[i];
                    if (pt.X >= q.X && pt.X <= q.X + q.W && pt.Y >= q.Y && pt.Y <= q.Y + q.H)
                        if (hit < 0 || q.Z > _photos[hit].Z) hit = i;
                }
                if (hit >= 0)
                {
                    var p = _photos[hit];
                    _selPhoto = hit; _selBox = -1; _mode = "move_photo";
                    _zoomIdx = hit; _zoomValue = p.Scale; UpdateZoomUi(_zoomValue);
                    p.Z = ++_zTop;
                }
            }
            try { Board.CapturePointer(e.Pointer); } catch { }
            Render();
            e.Handled = true;
        }
        private void OnBoardMoved(object sender, PointerRoutedEventArgs e)
        {
            if (_pulling || string.IsNullOrEmpty(_mode) || _photos.Count == 0) return;
            var pt = ContentPoint(e);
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
                if (_selPhoto == 0) { _gridX = p.X; _gridY = p.Y; }
            }
            else if (_selBox >= 0 && _selBox < _boxes.Count)
            {
                var b = _boxes[_selBox];
                if (_mode == "move_box")
                {
                    var sg = SnapPos(b, OthersOf(_selBox), pt.X - _grabX, pt.Y - _grabY);
                    b.X = sg.X; b.Y = sg.Y;
                }
                else if (_mode == "resize")
                {
                    double w = Math.Max(UnitPixel, _resizeW0 + (pt.X - _resizeStart.X));
                    double h = Math.Max(UnitPixel, _resizeH0 + (pt.Y - _resizeStart.Y));
                    b.Kind = KindForSize(w, h);
                    var (nw, nh) = BoxSizeOf(b.Kind);
                    b.W = nw; b.H = nh;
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
                    SnapBox(_boxes[_selBox], _selBox);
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
            foreach (var b in _boxes)
            {
                double d = Math.Sqrt((p.X - b.X) * (p.X - b.X) + (p.Y - b.Y) * (p.Y - b.Y));
                if (d < best) { best = d; bx = b.X; by = b.Y; hit = true; }
            }
            if (hit) { p.X = bx; p.Y = by; }
        }
        private void OnBoardWheel(object sender, PointerRoutedEventArgs e)
        {
            if (_photos.Count == 0) return;
            var pp = e.GetCurrentPoint(Board);
            int delta = pp.Properties.MouseWheelDelta;
            int idx = ZoomIdx();
            var p = _photos[idx];
            double s = Math.Max(MinScale, Math.Min(MaxScale, p.Scale + (delta > 0 ? 0.02 : -0.02)));
            if (Math.Abs(s - p.Scale) < 0.000001) return;
            p.Scale = s;
            _zoomIdx = idx;
            _zoomValue = s;
            UpdateZoomUi(s);
            Render();
            e.Handled = true;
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
        private Bitmap TryCrop(Bitmap comp, double x0, double y0, double w, double h, int tw, int th, out string reason)
        {
            reason = null;
            if (comp == null || tw <= 0 || th <= 0) { reason = "目标尺寸无效"; return null; }
            if (!(w > 0) || !(h > 0) || double.IsNaN(x0) || double.IsNaN(y0) || double.IsNaN(w) || double.IsNaN(h))
            {
                reason = "切框尺寸无效";
                return null;
            }
            double l = Math.Max(0, x0), t = Math.Max(0, y0);
            double r = Math.Min(comp.Width, x0 + w), b = Math.Min(comp.Height, y0 + h);
            if (r - l < 1.0 || b - t < 1.0)
            {
                reason = "切框完全在图片外";
                return null;
            }
            int sl = Math.Max(0, Math.Min(comp.Width, (int)Math.Floor(l)));
            int st = Math.Max(0, Math.Min(comp.Height, (int)Math.Floor(t)));
            int sr = Math.Max(0, Math.Min(comp.Width, (int)Math.Ceiling(r)));
            int sb = Math.Max(0, Math.Min(comp.Height, (int)Math.Ceiling(b)));
            if (sr <= sl || sb <= st)
            {
                reason = "切框完全在图片外";
                return null;
            }
            var outBmp = new Bitmap(tw, th, PixelFormat.Format32bppArgb);
            try
            {
                using (var g = Graphics.FromImage(outBmp))
                {
                    g.Clear(System.Drawing.Color.Transparent);
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.CompositingQuality = CompositingQuality.HighQuality;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    float fx = (float)(tw / w), fy = (float)(th / h);
                    var dest = new RectangleF(
                        (float)((sl - x0) * fx), (float)((st - y0) * fy),
                        (float)((sr - sl) * fx), (float)((sb - st) * fy));
                    var src = new RectangleF(sl, st, sr - sl, sb - st);
                    g.DrawImage(comp, dest, src, GraphicsUnit.Pixel);
                }
                return outBmp;
            }
            catch
            {
                outBmp.Dispose();
                reason = "裁切失败";
                return null;
            }
        }
        private string ExtOf() { return ".png"; }
        private void SavePic(Bitmap pic, string path) { pic.Save(path, ImageFormat.Png); }
        private sealed class ExportGroup
        {
            public int PhotoIndex;
            public string Folder;
            public string Source;
            public List<string> Files = new List<string>();
            public List<string> FullPaths = new List<string>();
            public List<int> BoxIndices = new List<int>();
        }
        private static string SafeFileName(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            foreach (char c in Path.GetInvalidFileNameChars()) s = s.Replace(c, '_');
            s = s.Trim().TrimEnd('.');
            if (s.Length == 0) return "";
            string baseName = s.Split('.')[0];
            if (ReservedNames.Contains(baseName)) s = "_" + s;
            return s;
        }
        private static readonly HashSet<string> ReservedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "CON", "PRN", "AUX", "NUL",
            "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
            "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9"
        };
        private string NewPhotoFolder(string dir, int photoIndex, HashSet<string> used)
        {
            string stem = "";
            try { stem = Path.GetFileNameWithoutExtension(_photos[photoIndex].Path ?? ""); } catch { }
            stem = SafeFileName(stem);
            if (stem.Length == 0) stem = "图片" + (photoIndex + 1);
            string name = stem;
            int n = 2;
            while (used.Contains(name)
                   || Directory.Exists(Path.Combine(dir, name))
                   || File.Exists(Path.Combine(dir, name)))
            {
                name = stem + "_" + n;
                n++;
            }
            return name;
        }
        private List<string> NamesOfBoxes()
        {
            var counters = new Dictionary<string, int>();
            var names = new List<string>();
            string ext = ExtOf();
            foreach (var b in _boxes)
            {
                string k = CJK(b.Kind);
                int n = counters.TryGetValue(k, out int v) ? v + 1 : 1;
                counters[k] = n;
                names.Add(k + n.ToString("000") + ext);
            }
            return names;
        }
        private List<int> ExportOrder()
        {
            var order = new List<int>();
            for (int i = 0; i < _photos.Count; i++) order.Add(i);
            order.Sort((a, b) => _photos[b].Z.CompareTo(_photos[a].Z));
            return order;
        }
        private static string PhotoLabel(Photo p, int index)
        {
            string n = "";
            try { n = Path.GetFileName(p?.Path ?? ""); } catch { }
            if (string.IsNullOrWhiteSpace(n)) n = "图片" + (index + 1);
            return n;
        }
        private List<ExportGroup> SaveCrops(string dir)
        {
            Directory.CreateDirectory(dir);
            var groups = new List<ExportGroup>();
            var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var order = ExportOrder();
            _cropErrors.Clear();
            for (int k = 0; k < order.Count; k++)
            {
                int pi = order[k];
                var p = _photos[pi];
                string folder = NewPhotoFolder(dir, pi, used);
                used.Add(folder);
                string sub = Path.Combine(dir, folder);
                Directory.CreateDirectory(sub);
                var names = NamesOfBoxes();
                var grp = new ExportGroup { PhotoIndex = k, Folder = folder, Source = p.Path ?? "" };
                using (var comp = BuildSingleComposite(p, out double minX, out double minY, out double es))
                {
                    if (comp == null) continue;
                    for (int i = 0; i < _boxes.Count; i++)
                    {
                        var b = _boxes[i];
                        var (tw, th, _, _) = SpecOf(b.Kind);
                        string reason;
                        using (var pic = TryCrop(comp, (b.X - minX) * es, (b.Y - minY) * es, b.W * es, b.H * es, tw, th, out reason))
                        {
                            if (pic == null)
                            {
                                _cropErrors.Add(PhotoLabel(p, pi) + " 的框 " + (i + 1) + "：" + (reason ?? "未导出"));
                                continue;
                            }
                            string path = Path.Combine(sub, names[i]);
                            SavePic(pic, path);
                            grp.Files.Add(names[i]);
                            grp.FullPaths.Add(path);
                            grp.BoxIndices.Add(i);
                        }
                    }
                }
                groups.Add(grp);
            }
            return groups;
        }
        private static string CropErrorTail(List<string> errors, int max)
        {
            if (errors == null || errors.Count == 0) return "";
            int n = Math.Min(errors.Count, Math.Max(1, max));
            string s = "；未导出 " + errors.Count + " 项：" + string.Join("；", errors.GetRange(0, n));
            if (errors.Count > n) s += " 等";
            return s;
        }
        private static int CountExported(List<ExportGroup> groups)
        {
            int n = 0;
            foreach (var g in groups) n += g.Files.Count;
            return n;
        }
        private void OnFullClick(object sender, RoutedEventArgs e)
        {
            if (_photos.Count == 0) return;
            try
            {
                string dir = NewRunDir(OutputRoot());
                string ext = ExtOf();
                var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                int saved = 0;
                var order = ExportOrder();
                for (int i = 0; i < order.Count; i++)
                {
                    var p = _photos[order[i]];
                    string stem = "";
                    try { stem = Path.GetFileNameWithoutExtension(p.Path ?? ""); } catch { }
                    stem = SafeFileName(stem);
                    if (stem.Length == 0) stem = "图片" + (i + 1);
                    string name = stem;
                    int n = 2;
                    while (used.Contains(name) || File.Exists(Path.Combine(dir, name + ext)))
                    {
                        name = stem + "_" + n;
                        n++;
                    }
                    used.Add(name);
                    string path = Path.Combine(dir, name + ext);
                    using (var copy = new Bitmap(p.Bmp))
                        SavePic(copy, path);
                    saved++;
                }
            }
            catch (Exception ex) { SetStatus("整图取出失败：" + ex.Message); }
        }
        private void OnBlocksClick(object sender, RoutedEventArgs e)
        {
            if (_photos.Count == 0 || _boxes.Count == 0) return;
            try
            {
                string dir = NewRunDir(OutputRoot());
                string ext = ExtOf();
                _cropErrors.Clear();
                for (int i = 0; i < _boxes.Count; i++)
                    Directory.CreateDirectory(Path.Combine(dir, (i + 1).ToString()));
                var order = ExportOrder();
                for (int k = 0; k < order.Count; k++)
                {
                    int pi = order[k];
                    var p = _photos[pi];
                    using (var comp = BuildSingleComposite(p, out double minX, out double minY, out double es))
                    {
                        if (comp == null) continue;
                        for (int i = 0; i < _boxes.Count; i++)
                        {
                            var b = _boxes[i];
                            var (tw, th, _, _) = SpecOf(b.Kind);
                            string reason;
                            using (var pic = TryCrop(comp, (b.X - minX) * es, (b.Y - minY) * es, b.W * es, b.H * es, tw, th, out reason))
                            {
                                if (pic == null)
                                {
                                    _cropErrors.Add(PhotoLabel(p, pi) + " 的框 " + (i + 1) + "：" + (reason ?? "未导出"));
                                    continue;
                                }
                                SavePic(pic, Path.Combine(dir, (i + 1).ToString(), (k + 1) + ext));
                            }
                        }
                    }
                }
                { var _t = CropErrorTail(_cropErrors, 4); if (!string.IsNullOrEmpty(_t)) SetStatus("导出不完整：" + _t); }
            }
            catch (Exception ex) { SetStatus("分块取出失败：" + ex.Message); }
        }
        private void WriteManifest(string dir, List<ExportGroup> groups)
        {
            var list = new List<object>();
            foreach (var g in groups)
            {
                var items = new List<object>();
                for (int i = 0; i < _boxes.Count && i < g.Files.Count; i++)
                {
                    int bi = i < g.BoxIndices.Count ? g.BoxIndices[i] : i;
                    if (bi < 0 || bi >= _boxes.Count) continue;
                    var b = _boxes[bi];
                    var (w, h, _, _) = SpecOf(b.Kind);
                    items.Add(new
                    {
                        file = g.Folder + "/" + g.Files[i],
                        folder = g.Folder,
                        name = g.Files[i],
                        size = b.Kind, pixels = new[] { w, h },
                        pos = new[] { (int)Math.Round(b.X - _gridX), (int)Math.Round(b.Y - _gridY) }
                    });
                }
                list.Add(new { photo = g.PhotoIndex + 1, folder = g.Folder, source = g.Source, items });
            }
            var manifest = new
            {
                photos = list.Count,
                format = ExtOf(),
                note = "file 为相对输出目录的路径",
                groups = list
            };
            File.WriteAllText(Path.Combine(dir, "切图清单.json"),
                JsonSerializer.Serialize(manifest, new JsonSerializerOptions { WriteIndented = true }),
                new System.Text.UTF8Encoding(false));
        }
        private void OnExportHereClick(object sender, RoutedEventArgs e)
        {
            if (_photos.Count == 0 || _boxes.Count == 0) return;
            try
            {
                string dir = NewRunDir(OutputRoot());
                var groups = SaveCrops(dir);
                int total = CountExported(groups);
                string tail = CropErrorTail(_cropErrors, 4);
                if (total == 0)
                {
                    SetStatus(tail.Length > 0 ? "没有导出任何切图" + tail : "没有导出任何切图");
                    return;
                }
                WriteManifest(dir, groups);
                if (!string.IsNullOrEmpty(tail)) SetStatus("导出不完整：" + tail);
            }
            catch (Exception ex) { SetStatus("导出失败：" + ex.Message); }
        }
        private async void OnExportClick(object sender, RoutedEventArgs e)
        {
            if (_photos.Count == 0 || _boxes.Count == 0) return;
            string picked = await NativePicker.PickFolderAsync();
            if (string.IsNullOrEmpty(picked)) return;
            try
            {
                string dir = NewRunDir(picked);
                var groups = SaveCrops(dir);
                int total = CountExported(groups);
                string tail = CropErrorTail(_cropErrors, 4);
                if (total == 0)
                {
                    SetStatus(tail.Length > 0 ? "没有导出任何切图" + tail : "没有导出任何切图");
                    return;
                }
                WriteManifest(dir, groups);
                if (!string.IsNullOrEmpty(tail)) SetStatus("导出不完整：" + tail);
            }
            catch (Exception ex) { SetStatus("导出失败：" + ex.Message); }
        }
        private void OnOpenDirClick(object sender, RoutedEventArgs e)
        {
            try { Process.Start(new ProcessStartInfo { FileName = OutputRoot(), UseShellExecute = true }); }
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
