using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
namespace TTTTileStudio
{
    public static class AppIcon
    {
        public const float DefaultSquareRatio = 0.72f;
        public const float DefaultWideRatio = 0.85f;
        public static bool GenerateForTile(string sourcePath, string outDir,
                                           out string squarePath, out string widePath,
                                           double iconRatio = 0, string bgHex = "")
        {
            squarePath = "";
            widePath = "";
            try
            {
                if (string.IsNullOrWhiteSpace(sourcePath)) return false;
                if (!File.Exists(sourcePath) && !Directory.Exists(sourcePath)) return false;
                Directory.CreateDirectory(outDir);
                var icon = GetIcon(sourcePath);
                if (icon == null) return false;
                {
                    Color? baseColor = BaseColorOf(icon, bgHex);
                    string sq = Path.Combine(outDir, "appicon_sq" + ".png");
                    string wd = Path.Combine(outDir, "appicon_wide" + ".png");
                    float sqRatio = iconRatio > 0.05 ? (float)Math.Min(1.0, iconRatio) : DefaultSquareRatio;
                    float wdRatio = iconRatio > 0.05 ? (float)Math.Min(1.0, iconRatio) : DefaultWideRatio;
                    Compose(icon, baseColor, 620, 620, sqRatio, sq);
                    Compose(icon, baseColor, 620, 300, wdRatio, wd);
                    if (!File.Exists(sq) || !File.Exists(wd)) return false;
                    squarePath = sq;
                    widePath = wd;
                    return true;
                }
            }
            catch
            {
                return false;
            }
        }
        public static bool WriteSolid(string outDir, string bg, string sourcePath,
                                      out string squarePath, out string widePath)
        {
            squarePath = "";
            widePath = "";
            try
            {
                if (string.IsNullOrWhiteSpace(bg)) return false;
                Color color;
                if (!TrySolidColor(bg, sourcePath, out color)) return false;
                return WritePlain(outDir, color, out squarePath, out widePath);
            }
            catch { return false; }
        }
        private static bool TrySolidColor(string bg, string sourcePath, out Color color)
        {
            color = Color.Transparent;
            if (string.IsNullOrWhiteSpace(bg)) return false;
            if (bg.Equals("auto", StringComparison.OrdinalIgnoreCase))
            {
                var icon = string.IsNullOrWhiteSpace(sourcePath) ? null : GetIcon(sourcePath);
                if (icon == null) return false;
                color = PickBaseColor(icon);
                return true;
            }
            color = ParseHex(bg, Color.Transparent);
            return color.A != 0;
        }
        public static bool WriteBlank(string outDir, out string squarePath, out string widePath)
        {
            return WritePlain(outDir, Color.Transparent, out squarePath, out widePath);
        }
        private static bool WritePlain(string outDir, Color color,
                                       out string squarePath, out string widePath)
        {
            squarePath = "";
            widePath = "";
            try
            {
                Directory.CreateDirectory(outDir);
                                string sq = Path.Combine(outDir, "solid_sq" + ".png");
                string wd = Path.Combine(outDir, "solid_wide" + ".png");
                FillSolid(sq, 620, 620, color);
                FillSolid(wd, 620, 300, color);
                if (!File.Exists(sq) || !File.Exists(wd)) return false;
                squarePath = sq;
                widePath = wd;
                return true;
            }
            catch { return false; }
        }
        public static bool IsSolidPath(string path)
        {
            if (string.IsNullOrEmpty(path)) return false;
            try
            {
                return Path.GetFileName(path).StartsWith("solid_", StringComparison.OrdinalIgnoreCase);
            }
            catch { return false; }
        }
        private static void FillSolid(string dest, int w, int h, Color color)
        {
            using (var canvas = new Bitmap(w, h, PixelFormat.Format32bppArgb))
            {
                using (var g = Graphics.FromImage(canvas)) g.Clear(color);
                string tmp = dest + "." + Environment.CurrentManagedThreadId + ".tmp";
                canvas.Save(tmp, ImageFormat.Png);
                File.Move(tmp, dest, true);
            }
        }
        private sealed class CachedIconEntry
        {
            public Bitmap Icon;
            public Bitmap Trimmed;
            public bool TrimmedComputed;
            public Color AutoColor;
            public bool AutoColorComputed;
            public long LastUsedTicks;
        }
        private static readonly object _iconCacheLock = new object();
        private static readonly Dictionary<string, CachedIconEntry> _iconCache =
            new Dictionary<string, CachedIconEntry>(StringComparer.OrdinalIgnoreCase);
        private const int MaxIconCacheEntries = 16;
        private static string IconFingerprint(string source)
        {
            try
            {
                if (string.IsNullOrEmpty(source) || !File.Exists(source)) return "";
                var fi = new FileInfo(source);
                return fi.Length + "|" + fi.LastWriteTimeUtc.Ticks;
            }
            catch { return ""; }
        }
        private static CachedIconEntry GetCachedEntry(string source)
        {
            string key = (source ?? "") + "|" + IconFingerprint(source);
            lock (_iconCacheLock)
            {
                CachedIconEntry hit;
                if (_iconCache.TryGetValue(key, out hit) && hit != null && hit.Icon != null)
                {
                    hit.LastUsedTicks = DateTime.UtcNow.Ticks;
                    return hit;
                }
            }
            Bitmap fresh = null;
            if (ImageDecode.IsImageExt(source))
            {
                try { fresh = ImageDecode.Load(source); } catch { fresh = null; }
            }
            if (fresh == null) fresh = LoadShellIcon(source);
            if (fresh == null) return null;
            Bitmap trimmed = TrimAlpha(fresh);
            var entry = new CachedIconEntry
            {
                Icon = fresh,
                Trimmed = trimmed,
                TrimmedComputed = true,
                LastUsedTicks = DateTime.UtcNow.Ticks
            };
            lock (_iconCacheLock)
            {
                CachedIconEntry existing;
                if (_iconCache.TryGetValue(key, out existing) && existing != null && existing.Icon != null)
                {
                    try { entry.Icon.Dispose(); } catch { }
                    try { if (entry.Trimmed != null) entry.Trimmed.Dispose(); } catch { }
                    existing.LastUsedTicks = DateTime.UtcNow.Ticks;
                    return existing;
                }
                if (_iconCache.Count >= MaxIconCacheEntries)
                {
                    string oldestKey = null;
                    long oldestTicks = long.MaxValue;
                    foreach (var kv in _iconCache)
                    {
                        if (kv.Value.LastUsedTicks < oldestTicks)
                        {
                            oldestTicks = kv.Value.LastUsedTicks;
                            oldestKey = kv.Key;
                        }
                    }
                    if (oldestKey != null)
                    {
                        _iconCache.Remove(oldestKey);
                    }
                }
                _iconCache[key] = entry;
                return entry;
            }
        }
        private static Bitmap GetIcon(string source)
        {
            var e = GetCachedEntry(source);
            return e != null ? e.Icon : null;
        }
        private static CachedIconEntry CloneEntry(CachedIconEntry e)
        {
            if (e == null || e.Icon == null) return null;
            var c = new CachedIconEntry
            {
                Icon = new Bitmap(e.Icon),
                TrimmedComputed = e.TrimmedComputed,
                AutoColorComputed = e.AutoColorComputed,
                AutoColor = e.AutoColor,
                LastUsedTicks = e.LastUsedTicks
            };
            if (e.Trimmed != null) c.Trimmed = new Bitmap(e.Trimmed);
            return c;
        }
        private static Color GetAutoColor(CachedIconEntry entry)
        {
            if (entry == null || entry.Icon == null) return Color.FromArgb(0x2B, 0x2B, 0x31);
            lock (_iconCacheLock)
            {
                if (entry.AutoColorComputed) return entry.AutoColor;
                entry.AutoColor = PickBaseColor(entry.Icon);
                entry.AutoColorComputed = true;
                return entry.AutoColor;
            }
        }
        private static Color? BaseColorOf(CachedIconEntry entry, string bg)
        {
            if (string.IsNullOrWhiteSpace(bg)) return null;
            if (bg.Equals("auto", StringComparison.OrdinalIgnoreCase)) return GetAutoColor(entry);
            return ParseHex(bg, Color.Transparent);
        }
        private static Color? BaseColorOf(Bitmap icon, string bg)
        {
            if (string.IsNullOrWhiteSpace(bg)) return null;
            if (bg.Equals("auto", StringComparison.OrdinalIgnoreCase)) return PickBaseColor(icon);
            return ParseHex(bg, Color.Transparent);
        }
        public static bool ComposePreview(string sourcePath, double ratio, string bg,
                                          out byte[] square, out byte[] wide)
        {
            square = null;
            wide = null;
            try
            {
                var icon = GetIcon(sourcePath);
                if (icon == null) return false;
                Color? color = BaseColorOf(icon, bg);
                float sr = ratio > 0.05 ? (float)Math.Min(1.0, ratio) : DefaultSquareRatio;
                float wr = ratio > 0.05 ? (float)Math.Min(1.0, ratio) : DefaultWideRatio;
                using (var sq = DrawTile(icon, color, 620, 620, sr))
                using (var wd = DrawTile(icon, color, 620, 300, wr))
                {
                    square = ToPng(sq);
                    wide = ToPng(wd);
                }
                return square != null && wide != null;
            }
            catch { return false; }
        }
        public static bool ComposeSolidPreview(string bg, string sourcePath,
                                               out byte[] square, out byte[] wide)
        {
            square = null;
            wide = null;
            try
            {
                Color color;
                if (!TrySolidColor(bg, sourcePath, out color)) return false;
                using (var sq = new Bitmap(620, 620, PixelFormat.Format32bppArgb))
                using (var wd = new Bitmap(620, 300, PixelFormat.Format32bppArgb))
                {
                    using (var g = Graphics.FromImage(sq)) g.Clear(color);
                    using (var g = Graphics.FromImage(wd)) g.Clear(color);
                    square = ToPng(sq);
                    wide = ToPng(wd);
                }
                return square != null && wide != null;
            }
            catch { return false; }
        }
        private static float Ratio(double r, float dflt)
        {
            return r > 0.05 ? (float)Math.Min(1.0, r) : dflt;
        }
        public static bool GeneratePerSize(string sourcePath, string outDir,
                                           double rLarge, double rWide, double rMedium, double rSmall,
                                           out string pLarge, out string pWide, out string pMedium, out string pSmall,
                                           string bgHex = "")
        {
            return GeneratePerSize(sourcePath, outDir, rLarge, rWide, rMedium, rSmall,
                                   out pLarge, out pWide, out pMedium, out pSmall,
                                   bgHex, bgHex, bgHex, bgHex);
        }
        public static bool GeneratePerSize(string sourcePath, string outDir,
                                           double rLarge, double rWide, double rMedium, double rSmall,
                                           out string pLarge, out string pWide, out string pMedium, out string pSmall,
                                           string bgLarge, string bgWide, string bgMedium, string bgSmall)
        {
            return GeneratePerSize(sourcePath, outDir, rLarge, rWide, rMedium, rSmall,
                                   out pLarge, out pWide, out pMedium, out pSmall,
                                   bgLarge, bgWide, bgMedium, bgSmall, "");
        }
        public static bool GeneratePerSize(string sourcePath, string outDir,
                                           double rLarge, double rWide, double rMedium, double rSmall,
                                           out string pLarge, out string pWide, out string pMedium, out string pSmall,
                                           string bgLarge, string bgWide, string bgMedium, string bgSmall,
                                           string onlySize)
        {
            pLarge = ""; pWide = ""; pMedium = ""; pSmall = "";
            try
            {
                if (string.IsNullOrWhiteSpace(sourcePath)) return false;
                if (!File.Exists(sourcePath) && !Directory.Exists(sourcePath)) return false;
                Directory.CreateDirectory(outDir);
                var entry = GetCachedEntry(sourcePath);
                if (entry == null || entry.Icon == null) return false;
                var drawIcon = entry.Trimmed ?? entry.Icon;
                                string only = (onlySize ?? "").Trim().ToLowerInvariant();
                bool all = only.Length == 0;
                string l = "", w = "", m = "", s = "";
                if (all || only == "large")
                {
                    l = Path.Combine(outDir, "appicon_large" + ".png");
                    ComposePreTrimmed(drawIcon, BaseColorOf(entry, bgLarge), 620, 620, Ratio(rLarge, DefaultSquareRatio), l);
                    if (!File.Exists(l)) return false;
                }
                if (all || only == "wide")
                {
                    w = Path.Combine(outDir, "appicon_wide" + ".png");
                    ComposePreTrimmed(drawIcon, BaseColorOf(entry, bgWide), 620, 300, Ratio(rWide, DefaultWideRatio), w);
                    if (!File.Exists(w)) return false;
                }
                if (all || only == "medium")
                {
                    m = Path.Combine(outDir, "appicon_medium" + ".png");
                    ComposePreTrimmed(drawIcon, BaseColorOf(entry, bgMedium), 620, 620, Ratio(rMedium, DefaultSquareRatio), m);
                    if (!File.Exists(m)) return false;
                }
                if (all || only == "small")
                {
                    s = Path.Combine(outDir, "appicon_small" + ".png");
                    ComposePreTrimmed(drawIcon, BaseColorOf(entry, bgSmall), 620, 620, Ratio(rSmall, DefaultSquareRatio), s);
                    if (!File.Exists(s)) return false;
                }
                if (all && (l.Length == 0 || w.Length == 0 || m.Length == 0 || s.Length == 0)) return false;
                pLarge = l; pWide = w; pMedium = m; pSmall = s;
                return true;
            }
            catch { return false; }
        }
        public static byte[] ComposePreviewOne(string sourcePath, double ratio, string bg, bool wide)
        {
            try
            {
                var entry = GetCachedEntry(sourcePath);
                if (entry == null || entry.Icon == null) return null;
                Color? color = BaseColorOf(entry, bg);
                float r = Ratio(ratio, wide ? DefaultWideRatio : DefaultSquareRatio);
                lock (_iconCacheLock)
                {
                    using (var b = DrawTilePreTrimmed(entry.Trimmed ?? entry.Icon, color, 310, wide ? 150 : 310, r))
                        return ToPng(b);
                }
            }
            catch { return null; }
        }
        private static byte[] ToPng(Bitmap bmp)
        {
            using (var ms = new MemoryStream())
            {
                bmp.Save(ms, ImageFormat.Png);
                return ms.ToArray();
            }
        }
        public static void WriteIcon(string imagePath, string icoPath)
        {
            using (var src = ImageDecode.Load(imagePath))
            {
                int[] sizes = { 16, 32, 48, 64, 128, 256 };
                var frames = new List<byte[]>();
                foreach (int s in sizes)
                {
                    using (var bmp = new Bitmap(s, s, PixelFormat.Format32bppArgb))
                    using (var g = Graphics.FromImage(bmp))
                    {
                        g.Clear(Color.Transparent);
                        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        g.SmoothingMode = SmoothingMode.HighQuality;
                        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                        double k = Math.Min((double)s / src.Width, (double)s / src.Height);
                        int dw = Math.Max(1, (int)Math.Round(src.Width * k));
                        int dh = Math.Max(1, (int)Math.Round(src.Height * k));
                        g.DrawImage(src, new Rectangle((s - dw) / 2, (s - dh) / 2, dw, dh));
                        frames.Add(ToPng(bmp));
                    }
                }
                Directory.CreateDirectory(Path.GetDirectoryName(icoPath));
                using (var fs = new FileStream(icoPath, FileMode.Create, FileAccess.Write))
                using (var w = new BinaryWriter(fs))
                {
                    w.Write((ushort)0);
                    w.Write((ushort)1);
                    w.Write((ushort)sizes.Length);
                    int offset = 6 + 16 * sizes.Length;
                    for (int i = 0; i < sizes.Length; i++)
                    {
                        byte[] frame = frames[i];
                        w.Write((byte)(sizes[i] >= 256 ? 0 : sizes[i]));
                        w.Write((byte)(sizes[i] >= 256 ? 0 : sizes[i]));
                        w.Write((byte)0);
                        w.Write((byte)0);
                        w.Write((ushort)1);
                        w.Write((ushort)32);
                        w.Write((uint)frame.Length);
                        w.Write((uint)offset);
                        offset += frame.Length;
                    }
                    foreach (byte[] frame in frames) w.Write(frame);
                }
            }
        }
        private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, byte[]> _iconPngCache
            = new System.Collections.Concurrent.ConcurrentDictionary<string, byte[]>();
        public static byte[] IconPng(string path, int size)
        {
            if (size <= 0) size = 32;
            string key = null;
            try
            {
                if (!string.IsNullOrEmpty(path))
                {
                    var fi = new FileInfo(path);
                    if (fi.Exists) key = path + "|" + size + "|" + fi.Length + "|" + fi.LastWriteTimeUtc.Ticks;
                }
            }
            catch { }
            byte[] cached;
            if (key != null && _iconPngCache.TryGetValue(key, out cached)) return cached;
            byte[] result = IconPngCore(path, size);
            if (key != null && result != null)
            {
                if (_iconPngCache.Count > 512) _iconPngCache.Clear();
                _iconPngCache[key] = result;
            }
            return result;
        }
        private static byte[] IconPngCore(string path, int size)
        {
            try
            {
                Bitmap icon = null;
                bool ownIcon = false;
                if (!string.IsNullOrEmpty(path) &&
                    path.EndsWith(".ico", StringComparison.OrdinalIgnoreCase) && File.Exists(path))
                {
                    try
                    {
                        using (var ic = new Icon(path))
                        using (var b = ic.ToBitmap())
                            icon = new Bitmap(b);
                        ownIcon = true;
                    }
                    catch { icon = null; ownIcon = false; }
                }
                Bitmap trimmed = null;
                bool ownTrimmed = false;
                if (icon == null)
                {
                    var entry = CloneEntry(GetCachedEntry(path));
                    if (entry != null)
                    {
                        icon = entry.Icon;
                        trimmed = entry.Trimmed;
                    }
                    ownIcon = entry != null;
                    ownTrimmed = entry != null && entry.Trimmed != null;
                }
                else if (size <= 96)
                {
                    trimmed = TrimAlpha(icon);
                    ownTrimmed = trimmed != null;
                }
                if (icon == null) return null;
                if (size <= 0) size = 32;
                byte[] png;
                Bitmap use = (size <= 96 && trimmed != null) ? trimmed : icon;
                lock (_iconCacheLock)
                {
                    png = ScaleToPng(use, size);
                }
                if (ownTrimmed && trimmed != null) trimmed.Dispose();
                if (ownIcon) icon.Dispose();
                return png;
            }
            catch { return null; }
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
        public static readonly int[] UnplatedSizes = { 16, 20, 24, 30, 32, 36, 40, 48, 60, 64, 72, 80, 96, 256 };
        public static bool WriteUnplatedSet(string sourcePath, string outDir, string baseName, out string error)
        {
            error = null;
            if (string.IsNullOrWhiteSpace(sourcePath) || string.IsNullOrEmpty(baseName)) return false;
            if (!File.Exists(sourcePath) && !Directory.Exists(sourcePath)) return false;
            try
            {
                Directory.CreateDirectory(outDir);
                Bitmap icon = null;
                bool ownIcon = false;
                if (sourcePath.EndsWith(".ico", StringComparison.OrdinalIgnoreCase) && File.Exists(sourcePath))
                {
                    try
                    {
                        using (var ic = new Icon(sourcePath))
                        using (var b = ic.ToBitmap())
                            icon = new Bitmap(b);
                        ownIcon = true;
                    }
                    catch { icon = null; ownIcon = false; }
                }
                Bitmap trimmed = null;
                bool ownTrimmed = false;
                if (icon == null)
                {
                    var entry = CloneEntry(GetCachedEntry(sourcePath));
                    if (entry != null)
                    {
                        icon = entry.Icon;
                        trimmed = entry.Trimmed;
                    }
                    ownIcon = entry != null;
                    ownTrimmed = entry != null && entry.Trimmed != null;
                }
                else
                {
                    trimmed = TrimAlpha(icon);
                    ownTrimmed = trimmed != null;
                }
                if (icon == null) { error = "取不到图标"; return false; }
                try
                {
                    bool any = false;
                    foreach (int s in UnplatedSizes)
                    {
                        Bitmap use = (s <= 96 && trimmed != null) ? trimmed : icon;
                        byte[] png;
                        lock (_iconCacheLock)
                        {
                            png = ScaleToPng(use, s);
                        }
                        if (png == null || png.Length == 0) continue;
                        foreach (string form in new[] { "_altform-unplated", "_altform-lightunplated" })
                        {
                            string dest = Path.Combine(outDir,
                                baseName + ".targetsize-" + s + form + ".png");
                            try
                            {
                                WriteBytesAtomic(dest, png);
                                any = true;
                            }
                            catch { }
                        }
                    }
                    if (!any) error = "取不到图标";
                    return any;
                }
                finally
                {
                    if (ownTrimmed && trimmed != null) trimmed.Dispose();
                    if (ownIcon) icon.Dispose();
                }
            }
            catch (Exception ex)
            {
                error = ex.GetType().Name + "：" + ex.Message;
                return false;
            }
        }
        private static byte[] ScaleToPng(Bitmap use, int size)
        {
            if (use == null) return null;
            if (size <= 0) size = 32;
            try
            {
                using (var small = new Bitmap(size, size, PixelFormat.Format32bppArgb))
                {
                    small.SetResolution(96, 96);
                    using (var g = Graphics.FromImage(small))
                    {
                        g.Clear(Color.Transparent);
                        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                        double k = Math.Min((double)size / use.Width, (double)size / use.Height);
                        int dw = Math.Max(1, (int)Math.Round(use.Width * k));
                        int dh = Math.Max(1, (int)Math.Round(use.Height * k));
                        g.DrawImage(use, new Rectangle((size - dw) / 2, (size - dh) / 2, dw, dh));
                    }
                    return ToPng(small);
                }
            }
            catch { return null; }
        }
        private static Bitmap LoadShellIcon(string path)
        {
            IntPtr hIcon = ExtractFromImageList(path, SHIL_JUMBO);
            if (hIcon == IntPtr.Zero) hIcon = ExtractFromImageList(path, SHIL_EXTRALARGE);
            if (hIcon == IntPtr.Zero) hIcon = ExtractFromFileInfo(path);
            if (hIcon == IntPtr.Zero) return null;
            Bitmap bmp = null;
            try
            {
                int size = IconSize(hIcon);
                bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
                using (var g = Graphics.FromImage(bmp))
                {
                    IntPtr hdc = g.GetHdc();
                    try { DrawIconEx(hdc, 0, 0, hIcon, size, size, 0, IntPtr.Zero, 0x0003 ); }
                    finally { g.ReleaseHdc(hdc); }
                }
                return bmp;
            }
            catch
            {
                if (bmp != null) bmp.Dispose();
                return null;
            }
            finally { DestroyIcon(hIcon); }
        }
        private static int IconSize(IntPtr hIcon)
        {
            var ii = new ICONINFO();
            if (!GetIconInfo(hIcon, out ii) || ii.hbmColor == IntPtr.Zero) return 32;
            try
            {
                var bm = new BITMAP();
                if (GetObject(ii.hbmColor, Marshal.SizeOf(typeof(BITMAP)), ref bm) == 0) return 32;
                return bm.bmWidth > 0 ? bm.bmWidth : 32;
            }
            finally
            {
                if (ii.hbmMask != IntPtr.Zero) DeleteObject(ii.hbmMask);
                if (ii.hbmColor != IntPtr.Zero) DeleteObject(ii.hbmColor);
            }
        }
        private static IntPtr ExtractFromImageList(string path, int imageListType)
        {
            try
            {
                var info = new SHFILEINFO();
                uint flags = SHGFI_SYSICONINDEX;
                SHGetFileInfo(path, 0, ref info, (uint)Marshal.SizeOf(typeof(SHFILEINFO)), flags);
                if (info.iIcon <= 0) return IntPtr.Zero;
                Guid iid = typeof(IImageList).GUID;
                IImageList list;
                if (SHGetImageList(imageListType, ref iid, out list) != 0 || list == null) return IntPtr.Zero;
                IntPtr hIcon = IntPtr.Zero;
                int hr = list.GetIcon(info.iIcon, ILD_TRANSPARENT, ref hIcon);
                Marshal.ReleaseComObject(list);
                return hr == 0 ? hIcon : IntPtr.Zero;
            }
            catch { return IntPtr.Zero; }
        }
        private static IntPtr ExtractFromFileInfo(string path)
        {
            try
            {
                var info = new SHFILEINFO();
                uint flags = SHGFI_ICON | SHGFI_LARGEICON;
                IntPtr r = SHGetFileInfo(path, 0, ref info, (uint)Marshal.SizeOf(typeof(SHFILEINFO)), flags);
                return r == IntPtr.Zero ? IntPtr.Zero : info.hIcon;
            }
            catch { return IntPtr.Zero; }
        }
        private static Color PickBaseColor(Bitmap icon)
        {
            var fallback = Color.FromArgb(0x2B, 0x2B, 0x31);
            try
            {
                var rect = new Rectangle(0, 0, icon.Width, icon.Height);
                BitmapData bd = icon.LockBits(rect, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                if (bd == null) return fallback;
                try
                {
                    byte[] buf = new byte[bd.Stride * icon.Height];
                    Marshal.Copy(bd.Scan0, buf, 0, buf.Length);
                    var count = new Dictionary<int, int>();
                    var sumR = new Dictionary<int, long>();
                    var sumG = new Dictionary<int, long>();
                    var sumB = new Dictionary<int, long>();
                    int step = Math.Max(1, Math.Min(icon.Width, icon.Height) / 128);
                    for (int y = 0; y < icon.Height; y += step)
                    {
                        int row = y * bd.Stride;
                        for (int x = 0; x < icon.Width; x += step)
                        {
                            int p = row + x * 4;
                            byte b = buf[p], g = buf[p + 1], r = buf[p + 2], a = buf[p + 3];
                            if (a < 200) continue;
                            int key = ((r >> 3) << 10) | ((g >> 3) << 5) | (b >> 3);
                            int c;
                            count.TryGetValue(key, out c);
                            count[key] = c + 1;
                            long s;
                            sumR.TryGetValue(key, out s); sumR[key] = s + r;
                            sumG.TryGetValue(key, out s); sumG[key] = s + g;
                            sumB.TryGetValue(key, out s); sumB[key] = s + b;
                        }
                    }
                    int best = -1, bestCount = 0;
                    foreach (var kv in count)
                        if (kv.Value > bestCount) { bestCount = kv.Value; best = kv.Key; }
                    if (best < 0 || bestCount < 4) return fallback;
                    int n = count[best];
                    var col = Color.FromArgb(
                        (int)(sumR[best] / n), (int)(sumG[best] / n), (int)(sumB[best] / n));
                    return Adjust(col);
                }
                finally { icon.UnlockBits(bd); }
            }
            catch { return fallback; }
        }
        private static Color Adjust(Color c)
        {
            double lum = (0.299 * c.R + 0.587 * c.G + 0.114 * c.B) / 255.0;
            if (lum > 0.72)
                return Scale(c, 0.42);
            if (lum < 0.14)
                return Scale(c, 2.6);
            if (lum > 0.55) return Scale(c, 0.72);
            return c;
        }
        private static Color Scale(Color c, double k)
        {
            int r = Clamp((int)Math.Round(c.R * k));
            int g = Clamp((int)Math.Round(c.G * k));
            int b = Clamp((int)Math.Round(c.B * k));
            return Color.FromArgb(r, g, b);
        }
        private static int Clamp(int v) { return v < 0 ? 0 : (v > 255 ? 255 : v); }
        private static Bitmap DrawTile(Bitmap icon, Color? baseColor, int w, int h, float iconRatio)
        {
            var canvas = new Bitmap(w, h, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(canvas))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.CompositingQuality = CompositingQuality.HighQuality;
                if (baseColor.HasValue)
                {
                    Color top = Scale(baseColor.Value, 1.18);
                    Color bottom = Scale(baseColor.Value, 0.82);
                    using (var brush = new LinearGradientBrush(
                        new Rectangle(0, 0, w, h), top, bottom, LinearGradientMode.Vertical))
                        g.FillRectangle(brush, 0, 0, w, h);
                }
                Bitmap use = icon;
                Bitmap trimmed = null;
                try
                {
                    trimmed = TrimAlpha(icon);
                    if (trimmed != null) use = trimmed;
                    int box = (int)(Math.Min(w, h) * iconRatio);
                    if (box < 8) box = 8;
                    double k = Math.Min((double)box / use.Width, (double)box / use.Height);
                    int dw = Math.Max(1, (int)Math.Round(use.Width * k));
                    int dh = Math.Max(1, (int)Math.Round(use.Height * k));
                    g.DrawImage(use, new Rectangle((w - dw) / 2, (h - dh) / 2, dw, dh));
                }
                finally { if (trimmed != null) trimmed.Dispose(); }
            }
            return canvas;
        }
        private static Bitmap TrimAlpha(Bitmap b)
        {
            try
            {
                int w = b.Width, h = b.Height;
                Bitmap full = new Bitmap(w, h, PixelFormat.Format32bppArgb);
                try
                {
                    using (var g = Graphics.FromImage(full))
                    {
                        g.Clear(Color.Transparent);
                        g.DrawImage(b, new Rectangle(0, 0, w, h));
                    }
                    int minX = w, minY = h, maxX = -1, maxY = -1;
                    BitmapData bd = full.LockBits(new Rectangle(0, 0, w, h),
                                                  ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                    try
                    {
                        byte[] buf = new byte[bd.Stride * h];
                        Marshal.Copy(bd.Scan0, buf, 0, buf.Length);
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
                    if (maxX < minX || maxY < minY) { full.Dispose(); return null; }
                    if (minX == 0 && minY == 0 && maxX == w - 1 && maxY == h - 1) { full.Dispose(); return null; }
                    var r = new Rectangle(minX, minY, maxX - minX + 1, maxY - minY + 1);
                    Bitmap result = full.Clone(r, PixelFormat.Format32bppArgb);
                    full.Dispose();
                    return result;
                }
                catch { full.Dispose(); return null; }
            }
            catch { return null; }
        }
        private static Bitmap DrawTilePreTrimmed(Bitmap use, Color? baseColor, int w, int h, float iconRatio)
        {
            var canvas = new Bitmap(w, h, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(canvas))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.CompositingQuality = CompositingQuality.HighQuality;
                if (baseColor.HasValue)
                {
                    Color top = Scale(baseColor.Value, 1.18);
                    Color bottom = Scale(baseColor.Value, 0.82);
                    using (var brush = new LinearGradientBrush(
                        new Rectangle(0, 0, w, h), top, bottom, LinearGradientMode.Vertical))
                        g.FillRectangle(brush, 0, 0, w, h);
                }
                int box = (int)(Math.Min(w, h) * iconRatio);
                if (box < 8) box = 8;
                double k = Math.Min((double)box / use.Width, (double)box / use.Height);
                int dw = Math.Max(1, (int)Math.Round(use.Width * k));
                int dh = Math.Max(1, (int)Math.Round(use.Height * k));
                g.DrawImage(use, new Rectangle((w - dw) / 2, (h - dh) / 2, dw, dh));
            }
            return canvas;
        }
        private static void ComposePreTrimmed(Bitmap use, Color? baseColor, int w, int h, float iconRatio, string dest)
        {
            Bitmap canvas;
            lock (_iconCacheLock)
            {
                canvas = DrawTilePreTrimmed(use, baseColor, w, h, iconRatio);
            }
            using (canvas)
            {
                string tmp = dest + "." + Environment.CurrentManagedThreadId + ".tmp";
                using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
                    canvas.Save(fs, ImageFormat.Png);
                File.Move(tmp, dest, true);
            }
        }
        private static void Compose(Bitmap icon, Color? baseColor, int w, int h, float iconRatio, string dest)
        {
            using (var canvas = DrawTile(icon, baseColor, w, h, iconRatio))
            {
                string tmp = dest + "." + Environment.CurrentManagedThreadId + ".tmp";
                using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
                    canvas.Save(fs, ImageFormat.Png);
                File.Move(tmp, dest, true);
            }
        }
        private static Color ParseHex(string hex, Color fallback)
        {
            try
            {
                string s = (hex ?? "").Trim().TrimStart('#');
                if (s.Length == 6) s = "FF" + s;
                if (s.Length != 8) return fallback;
                int a = Convert.ToInt32(s.Substring(0, 2), 16);
                int r = Convert.ToInt32(s.Substring(2, 2), 16);
                int g = Convert.ToInt32(s.Substring(4, 2), 16);
                int b = Convert.ToInt32(s.Substring(6, 2), 16);
                return Color.FromArgb(a, r, g, b);
            }
            catch { return fallback; }
        }
        private const uint SHGFI_ICON = 0x000000100;
        private const uint SHGFI_LARGEICON = 0x000000000;
        private const uint SHGFI_SYSICONINDEX = 0x000004000;
        private const int SHIL_LARGE = 0x0;
        private const int SHIL_EXTRALARGE = 0x2;
        private const int SHIL_JUMBO = 0x4;
        private const int ILD_TRANSPARENT = 0x1;
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct SHFILEINFO
        {
            public IntPtr hIcon;
            public int iIcon;
            public uint dwAttributes;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string szDisplayName;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)] public string szTypeName;
        }
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr SHGetFileInfo(string pszPath, uint dwFileAttributes,
            ref SHFILEINFO psfi, uint cbFileInfo, uint uFlags);
        [DllImport("shell32.dll")]
        private static extern int SHGetImageList(int iImageList, ref Guid riid, out IImageList ppv);
        [StructLayout(LayoutKind.Sequential)]
        private struct ICONINFO
        {
            public bool fIcon;
            public int xHotspot;
            public int yHotspot;
            public IntPtr hbmMask;
            public IntPtr hbmColor;
        }
        [StructLayout(LayoutKind.Sequential)]
        private struct BITMAP
        {
            public int bmType;
            public int bmWidth;
            public int bmHeight;
            public int bmWidthBytes;
            public ushort bmPlanes;
            public ushort bmBitsPixel;
            public IntPtr bmBits;
        }
        [DllImport("user32.dll")]
        private static extern bool GetIconInfo(IntPtr hIcon, out ICONINFO piconinfo);
        [DllImport("gdi32.dll")]
        private static extern int GetObject(IntPtr h, int c, ref BITMAP pv);
        [DllImport("gdi32.dll")]
        private static extern bool DeleteObject(IntPtr ho);
        [DllImport("user32.dll")]
        private static extern bool DrawIconEx(IntPtr hdc, int x, int y, IntPtr hIcon,
            int cx, int cy, int istepIfAniCur, IntPtr hbrFlickerFreeDraw, int diFlags);
        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool DestroyIcon(IntPtr hIcon);
        [ComImport, Guid("46EB5926-582E-4017-9FDF-E8998DAA0950"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IImageList
        {
            [PreserveSig] int Add(IntPtr hbmImage, IntPtr hbmMask, ref int pi);
            [PreserveSig] int ReplaceIcon(int i, IntPtr hicon, ref int pi);
            [PreserveSig] int SetOverlayImage(int iImage, int iOverlay);
            [PreserveSig] int Replace(int i, IntPtr hbmImage, IntPtr hbmMask);
            [PreserveSig] int AddMasked(IntPtr hbmImage, int crMask, ref int pi);
            [PreserveSig] int Draw(IntPtr pimldp);
            [PreserveSig] int Remove(int i);
            [PreserveSig] int GetIcon(int i, int flags, ref IntPtr picon);
        }
    }
}
