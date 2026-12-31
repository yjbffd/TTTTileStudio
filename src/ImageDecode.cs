using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
namespace TTTTileStudio
{
    public static class ImageDecode
    {
        public static readonly string[] Exts = { ".png", ".jpg", ".jpeg", ".bmp", ".gif", ".webp", ".tif", ".tiff" };
        public static bool IsImageExt(string path)
        {
            try { return Array.IndexOf(Exts, Path.GetExtension(path ?? "").ToLowerInvariant()) >= 0; }
            catch { return false; }
        }
        public static byte[] ToPng(string path)
        {
            using (var codec = SkiaSharp.SKCodec.Create(path))
            {
                if (codec == null) throw new InvalidOperationException("不支持的图片格式");
                using (var bmp = SkiaSharp.SKBitmap.Decode(codec))
                using (var image = SkiaSharp.SKImage.FromBitmap(bmp))
                using (var data = image.Encode(SkiaSharp.SKEncodedImageFormat.Png, 100))
                    return data.ToArray();
            }
        }
        public static bool CanDecode(string path)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return false;
                try { using (var c = SkiaSharp.SKCodec.Create(path)) { if (c == null) return false; } } catch { return false; }
                var s = SizeOf(path);
                return s.Width > 0 && s.Height > 0;
            }
            catch { return false; }
        }
        public static Bitmap Load(string path)
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) throw new FileNotFoundException("找不到图片", path);
            try
            {
                using (var tmp = new Bitmap(path))
                    return tmp.Clone(new Rectangle(0, 0, tmp.Width, tmp.Height), PixelFormat.Format32bppArgb);
            }
            catch
            {
                byte[] png = ToPng(path);
                using (var ms = new MemoryStream(png))
                using (var tmp = new Bitmap(ms))
                    return tmp.Clone(new Rectangle(0, 0, tmp.Width, tmp.Height), PixelFormat.Format32bppArgb);
            }
        }
        public static Size SizeOf(string path)
        {
            try
            {
                using (var im = Image.FromFile(path)) return new Size(im.Width, im.Height);
            }
            catch
            {
                using (var codec = SkiaSharp.SKCodec.Create(path))
                {
                    if (codec == null) throw new InvalidOperationException("不支持的图片格式");
                    return new Size(codec.Info.Width, codec.Info.Height);
                }
            }
        }
    }
}
