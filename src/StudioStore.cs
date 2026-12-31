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
        public bool ShowTileName { get; set; }
        public bool ShowTileNameStatic { get; set; }
        public bool ShowTileNameMerged { get; set; }
        public string SidebarImage { get; set; } = "";
        public bool SidebarBlank { get; set; }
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
        public string Args { get; set; } = "";
        public string WorkDir { get; set; } = "";
        public bool IsUrl { get; set; }
        public bool Elevate { get; set; }
        public bool ShowWindow { get; set; }
        public bool PlayOn { get; set; } = false;
        public bool DynamicOn { get; set; } = false;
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
    public static class FileIo
    {
        public static bool IsValidJson(string path)
        {
            try
            {
                if (!File.Exists(path)) return false;
                using (var doc = JsonDocument.Parse(File.ReadAllText(path))) { return true; }
            }
            catch { return false; }
        }
        public static bool WriteAtomic(string path, string content, string backup, out string error)
        {
            error = "";
            string dir = Path.GetDirectoryName(path);
            string name = Path.GetFileName(path);
            string tmp = path + "." + Environment.ProcessId + "." + Environment.CurrentManagedThreadId + ".tmp";
            System.Threading.Mutex mutex = null;
            bool locked = false;
            try
            {
                try
                {
                    mutex = new System.Threading.Mutex(false, "Local\\TTTTileStudio.Io." + name);
                    try { locked = mutex.WaitOne(5000); }
                    catch (System.Threading.AbandonedMutexException) { locked = true; }
                }
                catch { locked = false; }
                if (!locked) { error = "文件正被占用"; return false; }
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                string text = content ?? "";
                bool wrote = false;
                for (int i = 0; i < 5 && !wrote; i++)
                {
                    try
                    {
                        File.WriteAllText(tmp, text, new System.Text.UTF8Encoding(false));
                        wrote = true;
                    }
                    catch (IOException) { if (i == 4) throw; System.Threading.Thread.Sleep(40); }
                    catch (UnauthorizedAccessException) { if (i == 4) throw; System.Threading.Thread.Sleep(40); }
                }
                if (!string.IsNullOrEmpty(backup) && File.Exists(path) && IsValidJson(path))
                {
                    try { File.Copy(path, backup, true); } catch { }
                }
                for (int i = 0; i < 5; i++)
                {
                    try
                    {
                        File.Move(tmp, path, true);
                        return true;
                    }
                    catch (IOException) { if (i == 4) { error = "文件正被占用"; return false; } System.Threading.Thread.Sleep(40); }
                    catch (UnauthorizedAccessException) { if (i == 4) { error = "没有写入权限"; return false; } System.Threading.Thread.Sleep(40); }
                }
                error = "写入失败";
                return false;
            }
            catch (Exception ex) { error = ex.Message; return false; }
            finally
            {
                try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
                if (mutex != null)
                {
                    if (locked) { try { mutex.ReleaseMutex(); } catch { } }
                    try { mutex.Dispose(); } catch { }
                }
            }
        }
    }
    public static class StudioStore
    {
        public static string LastSaveError { get; private set; } = "";
        public static bool LoadFailed { get; private set; }
        public static bool LoadedFromBackup { get; private set; }
        public static string LastLoadError { get; private set; } = "";
        public static string ConfigPath => Path.Combine(DataDir, "studio.json");
        public static string BackupPath => ConfigPath + ".bak";
        public static bool IsUrlCommand(string c)
        {
            if (string.IsNullOrWhiteSpace(c)) return false;
            string s = c.Trim();
            int idx = s.IndexOf("://", StringComparison.Ordinal);
            if (idx <= 0) return false;
            string scheme = s.Substring(0, idx);
            if (!char.IsLetter(scheme[0])) return false;
            foreach (char ch in scheme)
                if (!(char.IsLetterOrDigit(ch) || ch == '+' || ch == '-' || ch == '.')) return false;
            return true;
        }
        private static string _dataDirCache;
        public static string DataDir
        {
            get
            {
                if (!string.IsNullOrEmpty(_dataDirCache)) return _dataDirCache;
                string docs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
                string primary = string.IsNullOrEmpty(docs)
                    ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TTTTileStudio", "data")
                    : Path.Combine(docs, "TTTTileStudio", "data");
                foreach (string cand in new[]
                {
                    primary,
                    Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TTTTileStudio", "data"),
                    Path.Combine(Path.GetTempPath(), "TTTTileStudio", "data")
                })
                {
                    try
                    {
                        if (string.IsNullOrEmpty(cand)) continue;
                        Directory.CreateDirectory(cand);
                        string probe = Path.Combine(cand, ".probe");
                        File.WriteAllText(probe, "ok");
                        File.Delete(probe);
                        _dataDirCache = cand;
                        return cand;
                    }
                    catch { }
                }
                _dataDirCache = primary;
                return primary;
            }
        }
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
        public static void PurgeTileFiles(int id)
        {
            try { TileCleaner.RequestDeletedTileCleanup(id, ""); } catch { }
        }
        private static void DeleteDirRobust(string dir)
        {
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return;
            for (int i = 0; i < 4; i++)
            {
                try { Directory.Delete(dir, true); return; }
                catch
                {
                    try
                    {
                        foreach (string f in Directory.GetFiles(dir, "*", SearchOption.AllDirectories))
                        { try { File.SetAttributes(f, FileAttributes.Normal); } catch { } }
                        foreach (string dd in Directory.GetDirectories(dir, "*", SearchOption.AllDirectories))
                        { try { File.SetAttributes(dd, FileAttributes.Normal); } catch { } }
                    }
                    catch { }
                    try { System.Threading.Thread.Sleep(120); } catch { }
                }
            }
            try
            {
                string junk = dir + "_junk" + DateTime.Now.Ticks;
                Directory.Move(dir, junk);
                System.Threading.ThreadPool.QueueUserWorkItem(_ =>
                {
                    try { Directory.Delete(junk, true); } catch { }
                });
            }
            catch { }
        }
        public static System.Collections.Generic.List<int> DeletedIds()
        {
            var r = new System.Collections.Generic.List<int>();
            try
            {
                string p = Path.Combine(DataDir, "deleted-ids.txt");
                if (!File.Exists(p)) return r;
                foreach (string line in File.ReadAllLines(p))
                {
                    int v;
                    if (int.TryParse(line.Trim(), out v) && v > 0 && !r.Contains(v)) r.Add(v);
                }
            }
            catch { }
            return r;
        }
        public static bool WasDeleted(int id) { return DeletedIds().Contains(id); }
        public static int PickFreeId(StudioConfig c)
        {
            if (c == null || c.Tiles == null) return 1;
            var used = new System.Collections.Generic.HashSet<int>();
            foreach (var t in c.Tiles) if (t != null && t.Id > 0) used.Add(t.Id);
            int best = int.MaxValue;
            foreach (int d in DeletedIds())
                if (d > 0 && !used.Contains(d) && d < best) best = d;
            if (best != int.MaxValue) return best;
            int nid = c.NextId > 0 ? c.NextId : 1;
            while (used.Contains(nid)) nid++;
            return nid;
        }
        public static void UnrememberDeleted(int id)
        {
            try
            {
                var all = DeletedIds();
                if (!all.Remove(id)) return;
                string p = Path.Combine(DataDir, "deleted-ids.txt");
                if (all.Count == 0) { if (File.Exists(p)) File.Delete(p); }
                else File.WriteAllText(p, string.Join("\n", all) + "\n", new System.Text.UTF8Encoding(false));
            }
            catch { }
        }
        public static void ClearDeletedIds()
        {
            try
            {
                string p = Path.Combine(DataDir, "deleted-ids.txt");
                if (File.Exists(p)) File.Delete(p);
            }
            catch { }
        }
        public static void RememberDeletedIds(System.Collections.Generic.IEnumerable<int> ids)
        {
            try
            {
                var all = DeletedIds();
                foreach (int id in ids) if (id > 0 && !all.Contains(id)) all.Add(id);
                string p = Path.Combine(DataDir, "deleted-ids.txt");
                File.WriteAllText(p, string.Join("\n", all) + (all.Count > 0 ? "\n" : ""), new System.Text.UTF8Encoding(false));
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
                RememberDeletedIds(new[] { id });
                if (cfg.Tiles.Count == 0)
                {
                    cfg.ClearedByUser = true;
                    ClearDeletedIds();
                }
                if (!Save(cfg)) return false;
                try { SlideEngine.PurgeTile(id, t.Uid); } catch { }
                try { TileCleaner.RequestDeletedTileCleanup(id, t.Uid); } catch { }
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
                if (!File.Exists(ConfigPath))
                {
                    LoadFailed = false;
                    LoadedFromBackup = false;
                    LastLoadError = "";
                    return new StudioConfig();
                }
                Exception last = null;
                for (int i = 0; i < 3; i++)
                {
                    try
                    {
                        string json = File.ReadAllText(ConfigPath);
                        if (string.IsNullOrWhiteSpace(json)) throw new InvalidDataException("配置文件为空");
                        var c = JsonSerializer.Deserialize<StudioConfig>(json, Opt);
                        if (c == null) throw new InvalidDataException("配置文件无法解析");
                        if (c.Tiles == null) c.Tiles = new List<TileEntry>();
                        LoadFailed = false;
                        LoadedFromBackup = false;
                        LastLoadError = "";
                        bool changed = Normalize(c);
                        if (EnsureUid(c)) changed = true;
                        if (Relocate(c)) changed = true;
                        if (changed) Save(c);
                        return c;
                    }
                    catch (Exception ex)
                    {
                        last = ex;
                        System.Threading.Thread.Sleep(25);
                    }
                }
                LastLoadError = last != null ? last.Message : "读取失败";
                LoadFailed = true;
                LoadedFromBackup = false;
                try
                {
                    if (File.Exists(BackupPath))
                    {
                        var c = JsonSerializer.Deserialize<StudioConfig>(File.ReadAllText(BackupPath), Opt);
                        if (c != null)
                        {
                            if (c.Tiles == null) c.Tiles = new List<TileEntry>();
                            Normalize(c);
                            EnsureUid(c);
                            LoadedFromBackup = true;
                            return c;
                        }
                    }
                }
                catch { }
                try
                {
                    string stamp = DateTime.Now.ToString("yyyyMMddHHmmss");
                    try { if (File.Exists(ConfigPath)) File.Move(ConfigPath, ConfigPath + ".bad-" + stamp); } catch { }
                    try { if (File.Exists(BackupPath)) File.Move(BackupPath, BackupPath + ".bad-" + stamp); } catch { }
                    LoadFailed = false;
                    LoadedFromBackup = false;
                    LastLoadError = "主配置和备份都已损坏，已隔离坏文件并生成新配置";
                    try { App.WriteAlways("[config] studio.json 与 .bak 都损坏，已改名隔离并生成新空配置"); } catch { }
                }
                catch { }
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
                    if (IsUrlCommand(p)) continue;
                    string fixedp = FindByName(t.Id, p);
                    if (!string.IsNullOrEmpty(fixedp))
                    {
                        t.SetImage(k, fixedp);
                        changed = true;
                    }
                }
                if (!string.IsNullOrEmpty(t.Command)
                    && !t.IsUrl && !IsUrlCommand(t.Command)
                    && !t.Command.EndsWith("\\", StringComparison.Ordinal)
                    && !t.Command.EndsWith("/", StringComparison.Ordinal)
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
                        if (v.Length == 0 || IsUrlCommand(v)) continue;
                        if (File.Exists(v)) return v;
                        string baseCand = Path.Combine(AppContext.BaseDirectory, name);
                        if (File.Exists(baseCand)) return baseCand;
                    }
                }
                string local = Path.Combine(DataDir, "tiles", "T" + t.Id, name);
                if (File.Exists(local)) return local;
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
            foreach (var tt in c.Tiles)
            {
                if (tt != null && !tt.ShowTileNameMerged)
                {
                    tt.ShowTileName = tt.ShowTileName || tt.ShowTileNameStatic;
                    tt.ShowTileNameMerged = true;
                    changed = true;
                }
            }
            c.Tiles = list;
            int max = 0;
            foreach (var t in c.Tiles) if (t.Id > max) max = t.Id;
            if (c.Tiles.Count == 0 && c.ClearedByUser)
            {
                if (c.NextId != 1) { c.NextId = 1; changed = true; }
            }
            else if (c.NextId <= max) { c.NextId = max + 1; changed = true; }
            if (c.NextId < 1) { c.NextId = max + 1; changed = true; }
            return changed;
        }
        public static bool LooksGarbled(string s)
        {
            if (string.IsNullOrEmpty(s)) return false;
            int bad = 0, total = 0;
            foreach (char ch in s)
            {
                total++;
                if (ch == '\uFFFD' || char.IsControl(ch)) bad++;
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
            return name == "T" + id || name == "- " + id || name == "Tile" + id || name == "磁贴 " + id;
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
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < name.Length; i++)
            {
                char ch = name[i];
                if (char.IsHighSurrogate(ch) && i + 1 < name.Length && char.IsLowSurrogate(name[i + 1]))
                {
                    sb.Append(ch);
                    sb.Append(name[i + 1]);
                    i++;
                    continue;
                }
                if (char.IsSurrogate(ch) || char.IsControl(ch) || ch == '\uFFFD') continue;
                sb.Append(ch);
            }
            string s = sb.ToString().Trim();
            if (s.Length == 0) return fallback;
            var outSb = new System.Text.StringBuilder();
            var e = System.Globalization.StringInfo.GetTextElementEnumerator(s);
            int n = 0;
            while (e.MoveNext() && n < 40)
            {
                outSb.Append(e.GetTextElement());
                n++;
            }
            return outSb.ToString();
        }
        private static int Score(TileEntry t)
        {
            int n = 0;
            if (!string.IsNullOrEmpty(t.Large)) n += 4;
            if (!string.IsNullOrEmpty(t.Command)) n += 2;
            if (!string.IsNullOrEmpty(t.Name) && !IsDefaultName(t.Name, t.Id)) n += 2;
            return n;
        }
        public static bool Save(StudioConfig cfg)
        {
            if (cfg == null) { LastSaveError = ""; return false; }
            lock (_ioLock)
            {
                if (LoadFailed && !LoadedFromBackup) { LastSaveError = "配置文件读取失败：" + LastLoadError; return false; }
                try
                {
                    Normalize(cfg);
                    string json = JsonSerializer.Serialize(cfg, Opt);
                    string err;
                    bool ok = FileIo.WriteAtomic(ConfigPath, json, BackupPath, out err);
                    LastSaveError = ok ? "" : ("写入失败：" + err);
                    return ok;
                }
                catch (Exception ex) { LastSaveError = "写入失败：" + ex.Message; return false; }
            }
        }
    }
}
