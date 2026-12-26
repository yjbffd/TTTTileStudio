using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

namespace TTTTileStudio
{
    public static class StaticTiles
    {
        public static bool WriteForTile(int id, TileEntry t, out string error)
        {
            error = null;
            if (t == null) { error = "没有这块磁贴"; return false; }


            string sL = FirstNonEmpty(t.StaticLarge, t.Large);
            string sW = FirstNonEmpty(t.StaticWide, t.Wide, sL);
            string sM = FirstNonEmpty(t.StaticMedium, t.Medium, sL);
            string sS = FirstNonEmpty(t.StaticSmall, t.Small, sL);

            string any = FirstNonEmpty(sL, sM, sW, sS, t.StaticLarge, t.StaticMedium, t.StaticWide, t.StaticSmall, t.Large, t.Medium, t.Wide, t.Small);
            if (string.IsNullOrEmpty(any) || !File.Exists(any))
            {
                error = "这块还没有图，静态图保持占位";
                return false;
            }

            try
            {
                string dir = Path.Combine(StudioPack.PackageDir, "Assets");
                Directory.CreateDirectory(dir);


                string smallSrc = FirstNonEmpty(sS, sL, any);
                WriteOne(Path.Combine(dir, "B" + id + "_44.png"), smallSrc, 44, 44);
                WriteOne(Path.Combine(dir, "B" + id + "_71.png"), smallSrc, 71, 71);

                string ue;
                if (!string.IsNullOrEmpty(smallSrc))
                    AppIcon.WriteUnplatedSet(smallSrc, dir, "B" + id + "_44", out ue);

                WriteOne(Path.Combine(dir, "B" + id + "_150.png"), FirstNonEmpty(sM, sL, any), 150, 150);
                WriteOne(Path.Combine(dir, "B" + id + "_310.png"), FirstNonEmpty(sL, any), 310, 310);
                WriteOne(Path.Combine(dir, "B" + id + "_wide.png"), FirstNonEmpty(sW, sL, any), 310, 150);

                return true;
            }
            catch (Exception ex)
            {
                error = ex.GetType().Name + "：" + ex.Message;
                return false;
            }
        }

        public static string IconSourceOf(TileEntry t)
        {
            if (t == null) return "";

            string src = (t.IconSrc ?? "").Trim();
            if (src.Length > 0 && (File.Exists(src) || Directory.Exists(src))) return src;

            string cmd = (t.Command ?? "").Trim();
            if (cmd.Length == 0) return "";
            if (File.Exists(cmd) || Directory.Exists(cmd)) return cmd;

            const string prefix = "steam://rungameid/";
            if (cmd.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                string id = cmd.Substring(prefix.Length).Trim();
                int cut = id.IndexOfAny(new[] { '/', '?' });
                if (cut > 0) id = id.Substring(0, cut);
                if (id.Length > 0)
                {
                    string steam = SteamPickerDialog.FindIconImage(id);
                    if (!string.IsNullOrEmpty(steam)) return steam;
                }
            }

            int q1 = cmd.IndexOf('"');
            if (q1 >= 0)
            {
                int q2 = cmd.IndexOf('"', q1 + 1);
                if (q2 > q1)
                {
                    string s = cmd.Substring(q1 + 1, q2 - q1 - 1);
                    if (File.Exists(s) || Directory.Exists(s)) return s;
                }
            }
            int sp = cmd.IndexOf(' ');
            if (sp > 0)
            {
                string s = cmd.Substring(0, sp).Trim('"');
                if (File.Exists(s) || Directory.Exists(s)) return s;
            }
            return "";
        }

        private static string FirstNonEmpty(params string[] paths)
        {
            foreach (string p in paths)
                if (!string.IsNullOrEmpty(p) && File.Exists(p)
                    && !IsPlaceholder(p))
                    return p;
            return "";
        }

        private static bool IsPlaceholder(string p)
        {
            return Placeholder.IsFile(p);
        }

        private static void WriteOne(string dest, string src, int w, int h)
        {
            if (string.IsNullOrEmpty(src) || !File.Exists(src)) return;

            using (var img = System.Drawing.Image.FromFile(src))
            using (var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb))
            {
                using (var g = Graphics.FromImage(bmp))
                {
                    g.Clear(Color.Transparent);
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;

                    int sw = img.Width, sh = img.Height;
                    bool hasAlpha = HasTransparentPixel(img);
                    double k = hasAlpha ? Math.Min((double)w / sw, (double)h / sh)
                                        : Math.Max((double)w / sw, (double)h / sh);
                    int dw = (int)Math.Ceiling(sw * k);
                    int dh = (int)Math.Ceiling(sh * k);
                    g.DrawImage(img, new Rectangle((w - dw) / 2, (h - dh) / 2, dw, dh));
                }

                string tmp = dest + "." + Environment.CurrentManagedThreadId + ".tmp";
                bool copied = false;
                try
                {
                    using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.Read))
                        bmp.Save(fs, ImageFormat.Png);
                    File.Copy(tmp, dest, true);
                    copied = true;
                }
                catch
                {
                    copied = false;
                }
                finally
                {
                    try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
                }

                if (!copied)
                {
                    try { bmp.Save(dest, ImageFormat.Png); } catch { }
                }
            }
        }

        private static bool HasTransparentPixel(System.Drawing.Image image)
        {
            try
            {
                Bitmap full = new Bitmap(image.Width, image.Height, PixelFormat.Format32bppArgb);
                try
                {
                    using (var g = Graphics.FromImage(full))
                    {
                        g.Clear(Color.Transparent);
                        g.DrawImage(image, new Rectangle(0, 0, image.Width, image.Height));
                    }
                    int w = full.Width, h = full.Height;
                    int step = Math.Max(1, Math.Min(w, h) / 64);
                    BitmapData bd = full.LockBits(new Rectangle(0, 0, w, h),
                                                  ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                    try
                    {
                        byte[] buf = new byte[bd.Stride * h];
                        System.Runtime.InteropServices.Marshal.Copy(bd.Scan0, buf, 0, buf.Length);
                        for (int y = 0; y < h; y += step)
                        {
                            int row = y * bd.Stride;
                            for (int x = 0; x < w; x += step)
                                if (buf[row + x * 4 + 3] <= 8) return true;
                        }
                    }
                    finally { full.UnlockBits(bd); }
                    return false;
                }
                finally { full.Dispose(); }
            }
            catch { return false; }
        }

        private static Bitmap TrimTransparent(System.Drawing.Image image)
        {
            Bitmap full = null;
            try
            {
                full = new Bitmap(image.Width, image.Height, PixelFormat.Format32bppArgb);
                using (var g = Graphics.FromImage(full))
                {
                    g.Clear(Color.Transparent);
                    g.DrawImage(image, new Rectangle(0, 0, image.Width, image.Height));
                }

                int w = full.Width, h = full.Height;
                int minX = w, minY = h, maxX = -1, maxY = -1;

                BitmapData bd = full.LockBits(new Rectangle(0, 0, w, h),
                                              ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                try
                {
                    byte[] buf = new byte[bd.Stride * h];
                    System.Runtime.InteropServices.Marshal.Copy(bd.Scan0, buf, 0, buf.Length);
                    for (int y = 0; y < h; y++)
                    {
                        int row = y * bd.Stride;
                        for (int x = 0; x < w; x++)
                        {
                            if (buf[row + x * 4 + 3] <= 8) continue;
                            if (x < minX) minX = x;
                            if (x > maxX) maxX = x;
                            if (y < minY) minY = y;
                            if (y > maxY) maxY = y;
                        }
                    }
                }
                finally { full.UnlockBits(bd); }

                if (maxX < minX || maxY < minY) return null;
                if (minX == 0 && minY == 0 && maxX == w - 1 && maxY == h - 1) return null;

                var r = new Rectangle(minX, minY, maxX - minX + 1, maxY - minY + 1);
                return full.Clone(r, PixelFormat.Format32bppArgb);
            }
            catch { return null; }
            finally { if (full != null) full.Dispose(); }
        }
    }
}
