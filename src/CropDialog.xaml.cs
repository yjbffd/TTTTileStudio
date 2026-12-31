using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media.Imaging;
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
namespace TTTTileStudio
{
    public sealed partial class CropDialog : ContentDialog
    {
        private const int View = 320;
        private const int Out = 512;
        private const double MinSide = 40;
        private readonly string _srcPath;
        private readonly string _outPath;
        private readonly double _ar;
        private int _sw, _sh;
        private double _x = 0, _y = 0, _w = View, _h = View;
        private string _mode;
        private Windows.Foundation.Point _last;
        public string ResultPath { get { return _outPath; } }
        public CropDialog(string imagePath, string outputPath, string title, double aspect = 1.0)
        {
            InitializeComponent();
            _srcPath = imagePath;
            _outPath = outputPath;
            Title = title;
            _ar = (aspect <= 0.01 ? 1.0 : aspect);
            if (_ar >= 1) { _w = View; _h = View / _ar; }
            else { _h = View; _w = View * _ar; }
            _x = (View - _w) / 2;
            _y = (View - _h) / 2;
            try
            {
                var sz = ImageDecode.SizeOf(imagePath);
                _sw = sz.Width;
                _sh = sz.Height;
                LoadPreview(imagePath);
                LayoutSelection();
            }
            catch (Exception ex)
            {
                TxtInfo.Text = "这张图读不了：" + ex.Message;
            }
        }
        private void LoadPreview(string imagePath)
        {
            string ext = "";
            try { ext = Path.GetExtension(imagePath).ToLowerInvariant(); } catch { }
            bool needDecode = ext == ".webp" || ext == ".tif" || ext == ".tiff";
            if (!needDecode)
            {
                try
                {
                    Img.Source = new BitmapImage { UriSource = new Uri(imagePath) };
                    return;
                }
                catch { }
            }
            try
            {
                byte[] png = ImageDecode.ToPng(imagePath);
                var bi = new BitmapImage();
                using (var ms = new MemoryStream(png))
                using (var ras = ms.AsRandomAccessStream())
                    bi.SetSource(ras);
                Img.Source = bi;
            }
            catch
            {
                if (needDecode)
                {
                    try { Img.Source = new BitmapImage { UriSource = new Uri(imagePath) }; }
                    catch { }
                }
            }
        }
        private static double Clamp(double v, double lo, double hi)
        {
            return v < lo ? lo : (v > hi ? hi : v);
        }
        private void LayoutSelection()
        {
            double x = _x, y = _y, w = _w, h = _h;
            SetRect(MaskTop, 0, 0, View, y);
            SetRect(MaskBottom, 0, y + h, View, View - y - h);
            SetRect(MaskLeft, 0, y, x, h);
            SetRect(MaskRight, x + w, y, View - x - w, h);
            SetRect(SelMove, x, y, w, h);
            SetRect(SelBorder, x, y, w, h);
            GridV1.X1 = GridV1.X2 = x + w / 3; GridV1.Y1 = y; GridV1.Y2 = y + h;
            GridV2.X1 = GridV2.X2 = x + w * 2 / 3; GridV2.Y1 = y; GridV2.Y2 = y + h;
            GridH1.Y1 = GridH1.Y2 = y + h / 3; GridH1.X1 = x; GridH1.X2 = x + w;
            GridH2.Y1 = GridH2.Y2 = y + h * 2 / 3; GridH2.X1 = x; GridH2.X2 = x + w;
            SetRect(Htl, x - 8, y - 8, 16, 16);
            SetRect(Htr, x + w - 8, y - 8, 16, 16);
            SetRect(Hbl, x - 8, y + h - 8, 16, 16);
            SetRect(Hbr, x + w - 8, y + h - 8, 16, 16);
            TxtInfo.Text = "原图 " + _sw + "×" + _sh + " · 选取 " + (int)w + "×" + (int)h
                         + " · 位置 " + (int)x + "," + (int)y
                         + (_ar == 1 ? "" : " · 比例 " + _ar.ToString("0.##") + ":1");
        }
        private static void SetRect(FrameworkElement e, double x, double y, double w, double h)
        {
            Canvas.SetLeft(e, x);
            Canvas.SetTop(e, y);
            e.Width = Math.Max(0, w);
            e.Height = Math.Max(0, h);
        }
        private void OnSelPressed(object sender, PointerRoutedEventArgs e)
        {
            _mode = "move";
            _last = e.GetCurrentPoint(Stage).Position;
            Stage.CapturePointer(e.Pointer);
            e.Handled = true;
        }
        private void OnHandlePressed(object sender, PointerRoutedEventArgs e)
        {
            var b = sender as FrameworkElement;
            if (b == null) return;
            _mode = b.Tag as string;
            _last = e.GetCurrentPoint(Stage).Position;
            Stage.CapturePointer(e.Pointer);
            e.Handled = true;
        }
        private void OnStageMoved(object sender, PointerRoutedEventArgs e)
        {
            if (string.IsNullOrEmpty(_mode)) return;
            var p = e.GetCurrentPoint(Stage).Position;
            if (_mode == "move")
            {
                _x = Clamp(_x + (p.X - _last.X), 0, View - _w);
                _y = Clamp(_y + (p.Y - _last.Y), 0, View - _h);
            }
            else
            {
                Resize(_mode, p);
            }
            _last = p;
            LayoutSelection();
        }
        private void OnStageReleased(object sender, PointerRoutedEventArgs e)
        {
            _mode = null;
            try { Stage.ReleasePointerCapture(e.Pointer); } catch { }
        }
        private void OnStageWheel(object sender, PointerRoutedEventArgs e)
        {
            int d = e.GetCurrentPoint(Stage).Properties.MouseWheelDelta;
            if (d == 0) return;
            double cx = _x + _w / 2, cy = _y + _h / 2;
            double maxW = Math.Min(View, View * _ar);
            double w = Clamp(_w * (d > 0 ? 1.08 : 1.0 / 1.08),
                             MinSide * Math.Min(1.0, _ar), maxW);
            double h = w / _ar;
            _x = Clamp(cx - w / 2, 0, View - w);
            _y = Clamp(cy - h / 2, 0, View - h);
            _w = w;
            _h = h;
            LayoutSelection();
            e.Handled = true;
        }
        private void OnSelDoubleTapped(object sender, DoubleTappedRoutedEventArgs e)
        {
            if (_ar >= 1) { _w = View; _h = View / _ar; }
            else { _h = View; _w = View * _ar; }
            _x = (View - _w) / 2;
            _y = (View - _h) / 2;
            LayoutSelection();
            e.Handled = true;
        }
        private void Resize(string corner, Windows.Foundation.Point p)
        {
            double ax, ay;
            int sx, sy;
            switch (corner)
            {
                case "tl": ax = _x + _w; ay = _y + _h; sx = -1; sy = -1; break;
                case "tr": ax = _x; ay = _y + _h; sx = 1; sy = -1; break;
                case "bl": ax = _x + _w; ay = _y; sx = -1; sy = 1; break;
                default: ax = _x; ay = _y; sx = 1; sy = 1; break;
            }
            double wantW = Math.Max((p.X - ax) * sx, (p.Y - ay) * sy * _ar);
            double maxW = Math.Min(sx > 0 ? (View - ax) : ax,
                                   ((sy > 0 ? (View - ay) : ay)) * _ar);
            double minW = MinSide * Math.Min(1.0, _ar);
            if (maxW < minW) maxW = minW;
            double w = Clamp(wantW, minW, maxW);
            double h = w / _ar;
            _x = sx > 0 ? ax : ax - w;
            _y = sy > 0 ? ay : ay - h;
            _w = w;
            _h = h;
        }
        private void OnPrimary(ContentDialog sender, ContentDialogButtonClickEventArgs args)
        {
            try { Save(); }
            catch (Exception ex)
            {
                args.Cancel = true;
                TxtInfo.Text = "保存失败：" + ex.Message;
            }
        }
        private void Save()
        {
            if (_sw <= 0 || _sh <= 0) throw new Exception("没有可用的图片");
            CropUtil.Crop(_srcPath, _outPath, _ar, _x, _y, _w, View, Out);
        }
        public static void CropDirect(string srcPath, string outPath, double aspect)
        {
            double ar = aspect <= 0.01 ? 1.0 : aspect;
            double w = ar >= 1 ? View : View * ar;
            double h = ar >= 1 ? View / ar : View;
            double x = (View - w) / 2;
            double y = (View - h) / 2;
            CropUtil.Crop(srcPath, outPath, ar, x, y, w, View, Out);
        }
        public static bool AspectMatches(string srcPath, double aspect)
        {
            try
            {
                double ar = aspect <= 0.01 ? 1.0 : aspect;
                var sz = ImageDecode.SizeOf(srcPath);
                if (sz.Width <= 0 || sz.Height <= 0) return false;
                double real = (double)sz.Width / sz.Height;
                return Math.Abs(real - ar) / ar <= 0.01;
            }
            catch { return false; }
        }
    }
    internal static class CropUtil
    {
        public static void Crop(string srcPath, string outPath, double ar,
                                double x, double y, double w, int view, int outSize)
        {
            var sz = ImageDecode.SizeOf(srcPath);
            int sw = sz.Width, sh = sz.Height;
            if (sw <= 0 || sh <= 0) throw new Exception("没有可用的图片");
            double k = Math.Min((double)view / sw, (double)view / sh);
            double dw = sw * k, dh = sh * k;
            double dx = (view - dw) / 2, dy = (view - dh) / 2;
            double o = outSize / w;
            float px = (float)((dx - x) * o);
            float py = (float)((dy - y) * o);
            float pw = (float)(dw * o);
            float ph = (float)(dh * o);
            int outW = outSize;
            int outH = Math.Max(1, (int)Math.Round(outSize / ar));
            string outDir = Path.GetDirectoryName(outPath);
            if (!string.IsNullOrEmpty(outDir)) Directory.CreateDirectory(outDir);
            try { File.Delete(outPath); } catch { }
            using (var src = ImageDecode.Load(srcPath))
            using (var bmp = new Bitmap(outW, outH, PixelFormat.Format32bppArgb))
            {
                using (var g = Graphics.FromImage(bmp))
                {
                    g.Clear(Color.Transparent);
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    g.DrawImage(src, px, py, pw, ph);
                }
                bmp.Save(outPath, ImageFormat.Png);
            }
        }
    }
}
