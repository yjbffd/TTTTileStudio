using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Text;
namespace TTTTileStudio
{
    public sealed class StartTileSize
    {
        public string Id { get; set; }
        public int WidthCells { get; set; }
        public int HeightCells { get; set; }
        public string Kind { get; set; }
    }
    public static class StartTileSizeReader
    {
        private const string Root = @"Software\Microsoft\Windows\CurrentVersion\CloudStore\Store\Cache\DefaultAccount";
        private const int CacheMs = 700;
        private static readonly object _lock = new object();
        private static Dictionary<int, string> _cache;
        private static DateTime _cacheAt = DateTime.MinValue;
        public static string KindOf(int w, int h)
        {
            if (w <= 0 && h <= 0) return "";
            if (w <= 0) w = h;
            if (h <= 0) h = w;
            if (w > h) return "wide";
            if (w >= 3 && h >= 3) return "large";
            if (w == 1 && h == 1) return "small";
            if (w <= 2 && h <= 2) return "medium";
            return "large";
        }
        public static List<StartTileSize> Read()
        {
            var list = new List<StartTileSize>();
            try
            {
                using (var root = Registry.CurrentUser.OpenSubKey(Root))
                {
                    if (root == null) return list;
                    foreach (string name in root.GetSubKeyNames())
                    {
                        if (name.IndexOf("start.tilegrid", StringComparison.OrdinalIgnoreCase) < 0) continue;
                        if (name.IndexOf("windows.data.curatedtilecollection.tilecollection", StringComparison.OrdinalIgnoreCase) < 0) continue;
                        try
                        {
                            using (var cur = root.OpenSubKey(name + "\\Current"))
                            {
                                if (cur == null) continue;
                                byte[] data = cur.GetValue("Data") as byte[];
                                if (data == null || data.Length < 12) continue;
                                Parse(data, list);
                            }
                        }
                        catch { }
                    }
                }
            }
            catch { }
            return list;
        }
        private static void Parse(byte[] data, List<StartTileSize> list)
        {
            int n = data.Length;
            for (int i = 0; i + 3 < n; i++)
            {
                bool p = data[i] == 0x50 && data[i + 1] == 0 && data[i + 2] == 0x7E && data[i + 3] == 0;
                bool w = data[i] == 0x57 && data[i + 1] == 0 && data[i + 2] == 0x7E && data[i + 3] == 0;
                if (!p && !w) continue;
                int j = i + 4;
                while (j + 1 < n)
                {
                int ch = data[j] | (data[j + 1] << 8);
                if (ch < 0x20 || ch >= 0x7F || ch == 0x14CA || ch == 0x1ECA) break;
                    j += 2;
                }
                if (j <= i + 4) continue;
                string id = Encoding.Unicode.GetString(data, i, j - i);
                int limit = Math.Min(n, j + 24);
                int p14 = -1, p1e = -1;
                for (int k = j; k < limit - 1; k++)
                {
                    if (p14 < 0 && data[k] == 0xCA && data[k + 1] == 0x14) p14 = k - j;
                    if (p1e < 0 && data[k] == 0xCA && data[k + 1] == 0x1E) p1e = k - j;
                }
                int a1, b1, a2, b2;
                Pair(data, j, p14, out a1, out b1);
                Pair(data, j, p1e, out a2, out b2);
                int ca = a1, cb = b1;
                if (a2 != 0 || b2 != 0) { ca = a2; cb = b2; }
                int wc = ca > 0 ? ca / 2 : cb / 2;
                int hc = cb > 0 ? cb / 2 : ca / 2;
                if (wc > 0 || hc > 0)
                {
                    list.Add(new StartTileSize
                    {
                        Id = id.Substring(2),
                        WidthCells = wc,
                        HeightCells = hc,
                        Kind = KindOf(wc, hc)
                    });
                }
                i = j - 2;
            }
        }
        private static void Pair(byte[] d, int basePos, int rel, out int a, out int b)
        {
            a = 0; b = 0;
            if (rel < 0) return;
            int p = basePos + rel + 2;
            if (p + 2 >= d.Length) return;
            if (d[p] == 0x10)
            {
                a = d[p + 1];
                if (d[p + 2] == 0x30 && p + 3 < d.Length) b = d[p + 3];
                return;
            }
            if (d[p] == 0x30)
            {
                b = d[p + 1];
            }
        }
        public static Dictionary<int, string> ReadOurs()
        {
            var map = new Dictionary<int, string>();
            try
            {
                var all = Read();
                if (all.Count == 0) return map;
                foreach (var t in StudioStore.Load().Tiles)
                {
                    string aumid = TilePusher.Aumid(StudioPack.PackageName, t.Id);
                    foreach (var s in all)
                    {
                        if (string.Equals(s.Id, aumid, StringComparison.OrdinalIgnoreCase))
                        {
                            if (!string.IsNullOrEmpty(s.Kind)) map[t.Id] = s.Kind;
                            break;
                        }
                    }
                }
            }
            catch { }
            return map;
        }
        public static bool TryKindFor(int tileId, out string kind)
        {
            kind = "";
            try
            {
                lock (_lock)
                {
                    DateTime now = DateTime.UtcNow;
                    if (_cache == null || (now - _cacheAt).TotalMilliseconds > CacheMs)
                    {
                        _cache = ReadOurs();
                        _cacheAt = now;
                    }
                    string k;
                    if (_cache.TryGetValue(tileId, out k) && !string.IsNullOrEmpty(k))
                    {
                        kind = k;
                        return true;
                    }
                }
            }
            catch { }
            return false;
        }
        public static string KindFor(int tileId)
        {
            string k;
            return TryKindFor(tileId, out k) ? k : "medium";
        }
    }
}
