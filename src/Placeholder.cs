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
                if (!Path.GetFileName(path).Equals("placeholder.png", StringComparison.OrdinalIgnoreCase)) return false;
                string dir = Path.GetDirectoryName(Path.GetFullPath(path)) ?? "";
                string tiles = Path.Combine(StudioStore.DataDir, "tiles");
                return dir.StartsWith(tiles, StringComparison.OrdinalIgnoreCase);
            }
            catch { return false; }
        }
        public static string Make(int id)
        {
            string dir = Path.Combine(StudioStore.DataDir, "tiles", "T" + id);
            Directory.CreateDirectory(dir);
            string p = Path.Combine(dir, "placeholder.png");
            using (var bmp = new Bitmap(512, 512, PixelFormat.Format32bppArgb))
            {
                string tmp = p + "." + Guid.NewGuid().ToString("N") + ".tmp";
                bmp.Save(tmp, ImageFormat.Png);
                File.Move(tmp, p, true);
            }
            return p;
        }
    }
}
