using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
namespace TTTTileStudio
{
    public static class StaticTiles
    {
        public static bool WriteForTile(int id, TileEntry t, out string error, string assetsDir = null, bool? dynamicGroup = null)
        {
            error = null;
            if (t == null) { error = "没有这块磁贴"; return false; }
            bool dyn = false;
            string sL = FirstRealOrEmpty(dyn ? t.Large : t.StaticLarge);
            string sW = FirstRealOrEmpty(dyn ? t.Wide : t.StaticWide);
            string sM = FirstRealOrEmpty(dyn ? t.Medium : t.StaticMedium);
            string sS = FirstRealOrEmpty(dyn ? t.Small : t.StaticSmall);
            try
            {
                string dir = string.IsNullOrEmpty(assetsDir) ? Path.Combine(StudioPack.PackageDir, "Assets") : assetsDir;
                Directory.CreateDirectory(dir);
                string sbErr;
                if (!WriteSidebar(id, t, dir, out sbErr))
                {
                    error = sbErr;
                    return false;
                }
                string any = FirstNonEmpty(sL, sM, sW, sS);
                if (string.IsNullOrEmpty(any))
                {
                    error = "这块还没有图，" + (dyn ? "动态" : "静态") + "图使用空图";
                    return false;
                }
                WriteTilePng(Path.Combine(dir, "B" + id + "_71.png"), sS, 71, 71);
                WriteTilePng(Path.Combine(dir, "B" + id + "_150.png"), sM, 150, 150);
                WriteTilePng(Path.Combine(dir, "B" + id + "_310.png"), sL, 310, 310);
                WriteTilePng(Path.Combine(dir, "B" + id + "_wide.png"), sW, 310, 150);
                return true;
            }
            catch (Exception ex)
            {
                error = "T" + id + "：" + (ex is FileNotFoundException ? "源图缺失 " : "") + ex.Message;
                return false;
            }
        }
        private static bool WriteSidebar(int id, TileEntry t, string dir, out string error)
        {
            error = null;
            string userSidebar = "";
            try { userSidebar = (t.SidebarImage ?? "").Trim(); if (userSidebar.Length > 0 && (!File.Exists(userSidebar) || IsPlaceholder(userSidebar))) userSidebar = ""; } catch { userSidebar = ""; }
            if (t.SidebarBlank)
            {
                WriteBytesAtomic(Path.Combine(dir, "B" + id + "_44.png"), MakeTransparentPng(44, 44));
                WriteEmptyUnplatedSet(dir, "B" + id + "_44");
                return true;
            }
            if (userSidebar.Length > 0)
            {
                byte[] p44u = null;
                try { using (var bmpU = new Bitmap(userSidebar)) using (var resized = new Bitmap(44, 44)) { resized.SetResolution(96, 96); using (var g = Graphics.FromImage(resized)) { g.Clear(Color.Transparent); g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.DrawImage(bmpU, 0, 0, 44, 44); } using (var msU = new MemoryStream()) { resized.Save(msU, ImageFormat.Png); p44u = msU.ToArray(); } } } catch { p44u = null; }
                if ((p44u == null || p44u.Length == 0)) { try { p44u = AppIcon.IconPng(userSidebar, 44); } catch { } }
                if (p44u != null && p44u.Length > 0)
                {
                    WriteBytesAtomic(Path.Combine(dir, "B" + id + "_44.png"), p44u);
                    bool _ueOk = false;
                    try { string _e2; _ueOk = AppIcon.WriteUnplatedSet(userSidebar, dir, "B" + id + "_44", out _e2); } catch { }
                    if (!_ueOk) WriteEmptyUnplatedSet(dir, "B" + id + "_44");
                    return true;
                }
                error = "侧边栏图片没能写入";
                return false;
            }
            bool sidebarDone = false;
            string sidebarSrc = "";
            try
            {
                string appSrc = IconSourceOf(t);
                if (!string.IsNullOrEmpty(appSrc) && (File.Exists(appSrc) || Directory.Exists(appSrc)))
                    sidebarSrc = appSrc;
            }
            catch { }
            if (sidebarSrc.Length > 0)
            {
                try
                {
                    byte[] p44 = AppIcon.IconPng(sidebarSrc, 44);
                    if (p44 != null && p44.Length > 0)
                    {
                        WriteBytesAtomic(Path.Combine(dir, "B" + id + "_44.png"), p44);
                        string ueApp;
                        if (AppIcon.WriteUnplatedSet(sidebarSrc, dir, "B" + id + "_44", out ueApp))
                            sidebarDone = true;
                    }
                }
                catch { sidebarDone = false; }
            }
            if (!sidebarDone)
            {
                WriteBytesAtomic(Path.Combine(dir, "B" + id + "_44.png"), MakeTransparentPng(44, 44));
                WriteEmptyUnplatedSet(dir, "B" + id + "_44");
            }
            return true;
        }
        private static string FirstRealOrEmpty(params string[] paths)
        {
            foreach (string p in paths)
            {
                if (!string.IsNullOrEmpty(p) && !IsPlaceholder(p) && File.Exists(p)) return p;
            }
            return "";
        }
        private static void WriteTilePng(string dest, string src, int w, int h)
        {
            bool hasSrc = !string.IsNullOrEmpty(src) && File.Exists(src);
            if (!hasSrc)
            {
                WriteBytesAtomic(dest, MakeTransparentPng(w, h));
                return;
            }
            using (var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb))
            {
                using (var g = Graphics.FromImage(bmp))
                {
                    g.Clear(Color.Transparent);
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    if (hasSrc)
                    {
                        using (var img = ImageDecode.Load(src))
                        {
                            int sw = img.Width, sh = img.Height;
                            bool hasAlpha = HasTransparentPixel(img);
                            double k = hasAlpha ? Math.Min((double)w / sw, (double)h / sh)
                                                : Math.Max((double)w / sw, (double)h / sh);
                            int dw = (int)Math.Ceiling(sw * k);
                            int dh = (int)Math.Ceiling(sh * k);
                            g.DrawImage(img, new Rectangle((w - dw) / 2, (h - dh) / 2, dw, dh));
                        }
                    }
                }
                string tmp = dest + "." + Environment.ProcessId + "." + Environment.CurrentManagedThreadId + ".tmp";
                try
                {
                    using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.Read))
                        bmp.Save(fs, ImageFormat.Png);
                    File.Move(tmp, dest, true);
                }
                finally
                {
                    try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
                }
            }
            var fi = new FileInfo(dest);
            if (!fi.Exists || fi.Length == 0) throw new IOException("没有写出 " + Path.GetFileName(dest));
            using (var chk = ImageDecode.Load(dest))
            {
                if (chk.Width != w || chk.Height != h)
                    throw new IOException(Path.GetFileName(dest) + " 尺寸不对");
            }
        }
        private static void WriteEmptyUnplatedSet(string dir, string baseName)
        {
            foreach (int sz in AppIcon.UnplatedSizes)
            {
                byte[] png = MakeTransparentPng(sz, sz);
                foreach (string form in new[] { "_altform-unplated", "_altform-lightunplated" })
                    WriteBytesAtomic(Path.Combine(dir, baseName + ".targetsize-" + sz + form + ".png"), png);
            }
        }
        private static byte[] MakeTransparentPng(int w, int h)
        {
            using (var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb))
            using (var ms = new MemoryStream())
            {
                bmp.Save(ms, ImageFormat.Png);
                return ms.ToArray();
            }
        }
        public static string IconSourceOf(TileEntry t)
        {
            if (t == null) return "";
            string src = (t.IconSrc ?? "").Trim();
            if (src.Length > 0 && (File.Exists(src) || Directory.Exists(src)))
            {
                if (src.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase))
                {
                    try
                    {
                        string _tgt = ShortcutResolver.Process(src);
                        if (!string.IsNullOrEmpty(_tgt) && (File.Exists(_tgt) || Directory.Exists(_tgt))) return _tgt;
                    }
                    catch { }
                }
                return src;
            }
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
        private static void WriteBytesAtomic(string dest, byte[] bytes)
        {
            string tmp = dest + "." + Environment.ProcessId + "." + Environment.CurrentManagedThreadId + ".tmp";
            try
            {
                File.WriteAllBytes(tmp, bytes);
                File.Move(tmp, dest, true);
            }
            finally
            {
                try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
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
    }
}
