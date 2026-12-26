using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace TTTTileStudio
{
    public class TileEntry
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";

        public string Uid { get; set; } = "";
        public string Large { get; set; } = "";
        public string Wide { get; set; } = "";
        public string Medium { get; set; } = "";
        public string Small { get; set; } = "";

        public string StaticLarge { get; set; } = "";
        public string StaticWide { get; set; } = "";
        public string StaticMedium { get; set; } = "";
        public string StaticSmall { get; set; } = "";

        public string StaticImageOf(string size)
        {
            switch (size)
            {
                case "large": return StaticLarge;
                case "wide": return StaticWide;
                case "medium": return StaticMedium;
                case "small": return StaticSmall;
                default: return "";
            }
        }

        public void SetStaticImage(string size, string path)
        {
            switch (size)
            {
                case "large": StaticLarge = path; break;
                case "wide": StaticWide = path; break;
                case "medium": StaticMedium = path; break;
                case "small": StaticSmall = path; break;
            }
        }

        public double IconRatio { get; set; }

        public double RatioLarge { get; set; }
        public double RatioWide { get; set; }
        public double RatioMedium { get; set; }
        public double RatioSmall { get; set; }

        public bool OriginalIcon { get; set; }

        public double RatioOf(string size)
        {
            double v;
            switch (size)
            {
                case "large": v = RatioLarge; break;
                case "wide": v = RatioWide; break;
                case "medium": v = RatioMedium; break;
                case "small": v = RatioSmall; break;
                default: return 0;
            }
            return v > 0 ? v : IconRatio;
        }

        public void SetRatio(string size, double r)
        {
            switch (size)
            {
                case "large": RatioLarge = r; break;
                case "wide": RatioWide = r; break;
                case "medium": RatioMedium = r; break;
                case "small": RatioSmall = r; break;
            }
        }

        public string IconBg { get; set; } = "";

        public string BgLarge { get; set; } = "";
        public string BgWide { get; set; } = "";
        public string BgMedium { get; set; } = "";
        public string BgSmall { get; set; } = "";

        public string BgOf(string size)
        {
            string v;
            switch (size)
            {
                case "large": v = BgLarge; break;
                case "wide": v = BgWide; break;
                case "medium": v = BgMedium; break;
                case "small": v = BgSmall; break;
                default: return IconBg ?? "";
            }
            if (!string.IsNullOrEmpty(v)) return v;
            return IconBg ?? "";
        }

        public void SetBg(string size, string bg)
        {
            bg = bg ?? "";
            switch (size)
            {
                case "large": BgLarge = bg; break;
                case "wide": BgWide = bg; break;
                case "medium": BgMedium = bg; break;
                case "small": BgSmall = bg; break;
            }
        }

        public string IconSrc { get; set; } = "";

        public string Command { get; set; } = "";
        public bool IsUrl { get; set; }
        public bool Elevate { get; set; }
        public bool ShowWindow { get; set; }

        public bool PlayOn { get; set; } = true;

        public bool DynamicOn { get; set; } = true;

        public string Tag { get { return "T" + Id; } }

        [System.Text.Json.Serialization.JsonIgnore]
        public Microsoft.UI.Xaml.Media.Imaging.BitmapImage Thumb { get; set; }

        [System.Text.Json.Serialization.JsonIgnore]
        public Microsoft.UI.Xaml.Visibility ThumbVisibility
        {
            get { return Thumb == null ? Microsoft.UI.Xaml.Visibility.Visible : Microsoft.UI.Xaml.Visibility.Collapsed; }
        }

        public string CommandLabel
        {
            get { return string.IsNullOrEmpty(Command) ? "未设置启动目标" : Command; }
        }

        public string ImageOf(string size)
        {
            switch (size)
            {
                case "large": return Large;
                case "wide": return Wide;
                case "medium": return Medium;
                case "small": return Small;
                default: return "";
            }
        }

        public void SetImage(string size, string path)
        {
            switch (size)
            {
                case "large": Large = path; break;
                case "wide": Wide = path; break;
                case "medium": Medium = path; break;
                case "small": Small = path; break;
            }
        }
    }

    public class StudioConfig
    {
        public string PackageName { get; set; } = "TTTTileStudio.Wall";
        public string DisplayPrefix { get; set; } = "磁贴";
        public int NextId { get; set; } = 1;
        public List<TileEntry> Tiles { get; set; } = new List<TileEntry>();

        public bool ClearedByUser { get; set; }

        public TileEntry Find(int id)
        {
            foreach (var t in Tiles) if (t.Id == id) return t;
            return null;
        }
    }

    public static class StudioStore
    {
        public static string DataDir
        {
            get
            {
                string d = Path.Combine(AppContext.BaseDirectory, "data");
                Directory.CreateDirectory(d);
                return d;
            }
        }

        private static string ConfigPath => Path.Combine(DataDir, "studio.json");

        public static void SetOriginalIconAll(bool on)
        {
            try
            {
                var cfg = Load();
                bool changed = false;
                foreach (var t in cfg.Tiles)
                {
                    if (t.OriginalIcon == on) continue;
                    t.OriginalIcon = on;
                    changed = true;
                }
                if (changed) Save(cfg);
            }
            catch { }
        }

        public static bool DeleteTile(int id)
        {
            try
            {
                var cfg = Load();
                var t = cfg.Find(id);
                if (t == null) return false;
                cfg.Tiles.Remove(t);

                try
                {
                    string d = Path.Combine(DataDir, "tiles", "T" + id);
                    if (Directory.Exists(d)) Directory.Delete(d, true);
                }
                catch { }

                SlideEngine.PurgeTile(id, t.Uid);
                Renumber(cfg);
                Save(cfg);
                return true;
            }
            catch { return false; }
        }

        private static readonly JsonSerializerOptions Opt = new JsonSerializerOptions
        {
            WriteIndented = true,
            Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        };

        public static bool EnsureUid(StudioConfig c)
        {
            bool changed = false;
            if (c == null || c.Tiles == null) return false;
            foreach (var t in c.Tiles)
            {
                if (t == null) continue;
                if (string.IsNullOrEmpty(t.Uid))
                {
                    t.Uid = "u" + Guid.NewGuid().ToString("N").Substring(0, 12);
                    changed = true;
                }
            }
            return changed;
        }

        private static readonly object _ioLock = new object();


        public static StudioConfig Load()
        {
            lock (_ioLock)
            {
                for (int i = 0; i < 3; i++)
                {
                    try
                    {
                        if (!File.Exists(ConfigPath)) return new StudioConfig();
                        string json = File.ReadAllText(ConfigPath);
                        var c = JsonSerializer.Deserialize<StudioConfig>(json, Opt);
                        if (c == null) c = new StudioConfig();
                        if (Normalize(c)) Save(c);
                        if (EnsureUid(c)) Save(c);
                        if (Relocate(c)) Save(c);
                        if (FixGarbledNames(c)) Save(c);
                        return c;
                    }
                    catch
                    {
                        System.Threading.Thread.Sleep(25);
                    }
                }
                return new StudioConfig();
            }
        }

        private static bool Relocate(StudioConfig c)
        {
            bool changed = false;
            foreach (var t in c.Tiles)
            {
                if (t == null) continue;
                foreach (string k in new[] { "large", "wide", "medium", "small" })
                {
                    string p = t.ImageOf(k);
                    if (string.IsNullOrEmpty(p)) continue;
                    if (File.Exists(p)) continue;

                    string fixedp = FindByName(t.Id, p);
                    if (!string.IsNullOrEmpty(fixedp))
                    {
                        t.SetImage(k, fixedp);
                        changed = true;
                    }
                }

                if (!string.IsNullOrEmpty(t.Command)
                    && !File.Exists(t.Command) && !Directory.Exists(t.Command))
                {
                    string alt = FindCommand(t);
                    if (!string.IsNullOrEmpty(alt))
                    {
                        t.Command = alt;
                        changed = true;
                    }
                }
            }
            return changed;
        }

        private static string FindCommand(TileEntry t)
        {
            try
            {
                string name = Path.GetFileName(t.Command);
                if (string.IsNullOrEmpty(name)) return "";

                string cfg = Path.Combine(DataDir, "包", "Tiles", "T" + t.Id, "launch.cfg");
                if (File.Exists(cfg))
                {
                    foreach (var line in File.ReadAllLines(cfg))
                    {
                        if (!line.StartsWith("value=")) continue;
                        string v = line.Substring(6).Trim();
                        if (v.Length == 0) continue;
                        if (File.Exists(v)) return v;

                        foreach (string root in new[] { "D:" + Path.DirectorySeparatorChar,
                                                         "C:" + Path.DirectorySeparatorChar })
                        {
                            try
                            {
                                foreach (string dir in Directory.GetDirectories(root))
                                {
                                    string cand = Path.Combine(dir, name);
                                    if (File.Exists(cand)) return cand;
                                }
                            }
                            catch { }
                        }
                    }
                }
                return "";
            }
            catch { return ""; }
        }

        private static string FindByName(int id, string oldPath)
        {
            try
            {
                string name = Path.GetFileName(oldPath);
                if (string.IsNullOrEmpty(name)) return "";

                string dir = Path.Combine(DataDir, "tiles", "T" + id);
                if (!Directory.Exists(dir)) return "";

                string hit = Path.Combine(dir, name);
                if (File.Exists(hit)) return hit;

                var pngs = Directory.GetFiles(dir, "*.png");
                foreach (var p in pngs)
                {
                    if (Placeholder.IsFile(p)) continue;
                    return p;
                }
                return "";
            }
            catch { return ""; }
        }

        public static bool Normalize(StudioConfig c)
        {
            bool changed = false;
            var list = new List<TileEntry>();
            foreach (var t in c.Tiles)
            {
                if (t == null || t.Id <= 0) { changed = true; continue; }
                int idx = list.FindIndex(x => x.Id == t.Id);
                if (idx >= 0)
                {
                    changed = true;
                    if (Score(t) > Score(list[idx])) list[idx] = t;
                    continue;
                }
                list.Add(t);
            }
            c.Tiles = list;

            int max = 0;
            foreach (var t in c.Tiles) if (t.Id > max) max = t.Id;
            if (c.NextId <= max) { c.NextId = max + 1; changed = true; }
            return changed;
        }

        public static bool LooksGarbled(string s)
        {
            if (string.IsNullOrEmpty(s)) return false;
            int bad = 0, total = 0;
            foreach (char ch in s)
            {
                total++;
                if ((ch >= 0xAC00 && ch <= 0xD7A3)
                    || (ch >= 0x1100 && ch <= 0x11FF)
                    || (ch >= 0xE000 && ch <= 0xF8FF)
                    || ch == '\uFFFD'
                    || char.IsControl(ch)) bad++;
            }
            return total > 0 && bad * 10 >= total * 4;
        }

        public static string AppNameOf(TileEntry t)
        {
            if (t == null) return "";
            string c = (t.Command ?? "").Trim();
            if (c.Length == 0) return "";

            if (t.IsUrl || c.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
                        || c.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {

                string web = WebName.Guess(c);
                if (!string.IsNullOrEmpty(web)) return web;
                try
                {
                    string host = new Uri(c).Host;
                    if (host.StartsWith("www.", StringComparison.OrdinalIgnoreCase)) host = host.Substring(4);
                    return host;
                }
                catch { return ""; }
            }

            try
            {

                string clean = c.TrimEnd('\\', '/');
                string n = Path.GetFileNameWithoutExtension(clean);
                if (string.IsNullOrWhiteSpace(n)) n = Path.GetFileNameWithoutExtension(c);
                return string.IsNullOrWhiteSpace(n) ? "" : n;
            }
            catch { return ""; }
        }

        public static string ShowName(TileEntry t)
        {
            if (t == null) return "磁贴";
            if (LooksGarbled(t.Name))
            {
                string app = AppNameOf(t);
                if (!string.IsNullOrEmpty(app)) return app;
            }
            return StripExt(CleanName(t.Name, t.Id));
        }

        public static string NameOf(int id)
        {
            var t = Load().Find(id);
            return t != null ? ShowName(t) : DefaultName(id);
        }

        public static string DefaultName(int id) { return "T" + id; }

        public static bool IsDefaultName(string name, int id)
        {
            if (string.IsNullOrEmpty(name)) return true;
            return name == "磁贴 " + id || name == "T" + id;
        }

        public static string StripExt(string s)
        {
            if (string.IsNullOrEmpty(s)) return s;
            foreach (string ext in new[] { ".exe", ".lnk", ".url", ".bat", ".cmd", ".com" })
                if (s.EndsWith(ext, StringComparison.OrdinalIgnoreCase))
                    return s.Substring(0, s.Length - ext.Length).Trim();
            return s;
        }

        public static string CleanName(string name, int id)
        {
            string fallback = DefaultName(id);
            if (string.IsNullOrWhiteSpace(name)) return fallback;

            bool hasCjk = false, hasHangul = false;
            foreach (char ch in name)
            {
                if (ch >= 0x4E00 && ch <= 0x9FFF) hasCjk = true;
                else if (ch >= 0xAC00 && ch <= 0xD7A3) hasHangul = true;
            }

            var sb = new System.Text.StringBuilder();
            foreach (char ch in name)
            {
                if (char.IsControl(ch) || char.IsSurrogate(ch) || ch == '\uFFFD') continue;
                if (hasCjk && hasHangul && ch >= 0xAC00 && ch <= 0xD7A3) continue;
                sb.Append(ch);
            }

            string s = sb.ToString().Trim();
            if (s.Length == 0) return fallback;
            return s.Length > 40 ? s.Substring(0, 40) : s;
        }

        public static bool FixGarbledNames(StudioConfig c)
        {
            bool changed = false;
            foreach (var t in c.Tiles)
            {
                if (t == null) continue;
                if (LooksGarbled(t.Name))
                {
                    string app = AppNameOf(t);
                    t.Name = string.IsNullOrEmpty(app) ? DefaultName(t.Id) : app;
                    changed = true;
                    continue;
                }

                string s = StripExt(t.Name);
                if (!string.IsNullOrEmpty(s) && s != t.Name) { t.Name = s; changed = true; }
            }
            return changed;
        }

        public static void Renumber(StudioConfig c)
        {
            if (c.Tiles.Count == 0)
            {
                if (c.NextId != 1) c.NextId = 1;
                return;
            }
            var ordered = new List<TileEntry>(c.Tiles);
            ordered.Sort((a, b) => a.Id.CompareTo(b.Id));
            for (int i = 0; i < ordered.Count; i++)
            {
                var t = ordered[i];
                int newId = i + 1;
                if (t.Id == newId) continue;
                if (IsDefaultName(t.Name, t.Id))
                    t.Name = DefaultName(newId);
                t.Id = newId;
            }
            c.Tiles = ordered;
            c.NextId = ordered.Count + 1;
        }

        public static bool RenumberIfGapped(StudioConfig c)
        {
            int max = 0;
            foreach (var t in c.Tiles) if (t.Id > max) max = t.Id;
            if (max != c.Tiles.Count || c.NextId != c.Tiles.Count + 1)
            {
                Renumber(c);
                return true;
            }
            return false;
        }

        private static int Score(TileEntry t)
        {
            int n = 0;
            if (!string.IsNullOrEmpty(t.Large)) n += 4;
            if (!string.IsNullOrEmpty(t.Command)) n += 2;
            if (!string.IsNullOrEmpty(t.Name) && !IsDefaultName(t.Name, t.Id)) n += 2;
            return n;
        }


        public static void Save(StudioConfig cfg)
        {
            lock (_ioLock)
            {
                string tmp = ConfigPath + ".tmp";
                try
                {
                    Normalize(cfg);
                    File.WriteAllText(tmp, JsonSerializer.Serialize(cfg, Opt), new System.Text.UTF8Encoding(false));
                    File.Move(tmp, ConfigPath, true);
                }
                catch { }
                finally
                {
                    try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
                }
            }
        }
    }
}
