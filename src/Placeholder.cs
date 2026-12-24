using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;

namespace TTTTileStudio
{
    public static class Placeholder
    {
        public static bool IsFile(string path)
        {
            if (string.IsNullOrEmpty(path)) return false;
            try
            {
                return Path.GetFileName(path).Equals("placeholder.png", StringComparison.OrdinalIgnoreCase);
            }
            catch { return false; }
        }

        public static string Make(int id)
        {
            string dir = Path.Combine(StudioStore.DataDir, "tiles", "T" + id);
            Directory.CreateDirectory(dir);
            string p = Path.Combine(dir, "placeholder.png");

            using (var bmp = new Bitmap(512, 512, PixelFormat.Format24bppRgb))
            {
                using (var g = Graphics.FromImage(bmp))
                {
                    g.Clear(Color.FromArgb(43, 43, 49));
                }
                bmp.Save(p, ImageFormat.Png);
            }
            return p;
        }
    }
}
