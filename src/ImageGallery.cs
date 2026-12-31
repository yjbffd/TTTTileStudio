using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
namespace TTTTileStudio
{
    public static class ImageGallery
    {
        private static readonly string[] Candidates = BuildCandidates();
        private static string[] BuildCandidates()
        {
            var list = new List<string>();
            try
            {
                string pub = Environment.GetEnvironmentVariable("PUBLIC");
                if (!string.IsNullOrWhiteSpace(pub))
                    list.Add(Path.Combine(pub, "TTTTileStudio", "gallery"));
            }
            catch { }
            try
            {
                string common = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
                if (!string.IsNullOrWhiteSpace(common))
                    list.Add(Path.Combine(common, "TTTTileStudio", "gallery"));
            }
            catch { }
            try
            {
                string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                if (!string.IsNullOrWhiteSpace(local))
                    list.Add(Path.Combine(local, "TTTTileStudio", "gallery"));
            }
            catch { }
            return list.ToArray();
        }
        private static string _dir;
        public static string Dir
        {
            get
            {
                if (_dir != null) return _dir;
                foreach (string c in Candidates)
                {
                    try { Directory.CreateDirectory(c); _dir = c; return c; }
                    catch { }
                }
                _dir = "";
                return _dir;
            }
        }
        public static bool Available => !string.IsNullOrEmpty(Dir);
        public static bool IsAscii(string path)
        {
            if (string.IsNullOrEmpty(path)) return true;
            foreach (char c in path) if (c >= 128) return false;
            return true;
        }
        public static bool IsInGallery(string path)
        {
            string d = Dir;
            return !string.IsNullOrEmpty(d) && !string.IsNullOrEmpty(path)
                && path.StartsWith(d, StringComparison.OrdinalIgnoreCase);
        }
        private static string Hash(string s)
        {
            using (var md5 = MD5.Create())
            {
                byte[] b = md5.ComputeHash(Encoding.UTF8.GetBytes((s ?? "").ToLowerInvariant()));
                var sb = new StringBuilder();
                for (int i = 0; i < 6; i++) sb.Append(b[i].ToString("X2"));
                return sb.ToString();
            }
        }
        private static string Ext(string path)
        {
            string e = (Path.GetExtension(path) ?? "").ToLowerInvariant();
            return string.IsNullOrEmpty(e) ? ".png" : e;
        }
        private static string ContentHash(string path)
        {
            using (var sha = SHA256.Create())
            using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                byte[] h = sha.ComputeHash(fs);
                var sb = new StringBuilder();
                for (int i = 0; i < 6; i++) sb.Append(h[i].ToString("X2"));
                return sb.ToString();
            }
        }
        public static string ImportFile(string src, bool force = true)
        {
            if (string.IsNullOrWhiteSpace(src) || !File.Exists(src)) return src;
            if (IsInGallery(src)) return src;
            if (!force && IsAscii(src)) return src;
            string dir = Dir;
            if (string.IsNullOrEmpty(dir)) return src;
            string tmp = "";
            try
            {
                string content;
                try { content = ContentHash(src); }
                catch { return src; }
                string dest = Path.Combine(dir, "g" + Hash(src) + "_" + content + Ext(src));
                if (File.Exists(dest)) return dest;
                tmp = Path.Combine(dir, "tmp_" + Guid.NewGuid().ToString("N") + Ext(src));
                File.Copy(src, tmp, true);
                File.Move(tmp, dest, true);
                tmp = "";
                return dest;
            }
            catch { return src; }
            finally { try { if (tmp.Length > 0 && File.Exists(tmp)) File.Delete(tmp); } catch { } }
        }
        public static string ImportFolder(string folder, bool force = true)
        {
            if (string.IsNullOrWhiteSpace(folder)) return folder;
            if (IsInGallery(folder)) return folder;
            if (!force && IsAscii(folder)) return folder;
            string dir = Dir;
            if (string.IsNullOrEmpty(dir)) return folder;
            string sub = "";
            try
            {
                var files = SlideEngine.ListImages(folder);
                string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss_fff") + "_" + Guid.NewGuid().ToString("N").Substring(0, 4);
                sub = Path.Combine(dir, "f" + Hash(folder) + "_" + stamp);
                Directory.CreateDirectory(sub);
                for (int i = 0; i < files.Count; i++)
                {
                    string dest = Path.Combine(sub, i.ToString("D5") + Ext(files[i]));
                    try { File.Copy(files[i], dest, true); }
                    catch { try { if (File.Exists(dest)) File.Delete(dest); } catch { } }
                }
                return sub;
            }
            catch
            {
                try { if (sub.Length > 0 && Directory.Exists(sub)) Directory.Delete(sub, true); } catch { }
                return folder;
            }
        }
        public static bool ImportConfig(SlideConfig c)
        {
            if (c == null) return false;
            bool changed = false;
            try
            {
                if (!string.IsNullOrWhiteSpace(c.Folder))
                {
                    string n = ImportFolder(c.Folder, true);
                    if (n != c.Folder) { c.Folder = n; changed = true; }
                }
                if (c.Folders != null)
                {
                    var keys = new List<string>(c.Folders.Keys);
                    foreach (string k in keys)
                    {
                        string v = c.Folders[k];
                        if (string.IsNullOrWhiteSpace(v)) continue;
                        string n = ImportFolder(v, true);
                        if (n != v) { c.Folders[k] = n; changed = true; }
                    }
                }
                if (c.TilePictures != null)
                {
                    foreach (var kv in c.TilePictures)
                    {
                        var set = kv.Value;
                        if (set == null) continue;
                        string before = Joined(set);
                        ImportPicSet(set, true);
                        if (Joined(set) != before) changed = true;
                    }
                }
            }
            catch { }
            return changed;
        }
        private static string Joined(TilePicSet s)
        {
            if (s == null) return "";
            var all = new List<string>();
            if (s.Large != null) all.AddRange(s.Large);
            if (s.Wide != null) all.AddRange(s.Wide);
            if (s.Medium != null) all.AddRange(s.Medium);
            if (s.Small != null) all.AddRange(s.Small);
            return string.Join("|", all);
        }
        public static void ImportPicSet(TilePicSet set, bool force = true)
        {
            if (set == null) return;
            ImportList(set.Large, force);
            ImportList(set.Wide, force);
            ImportList(set.Medium, force);
            ImportList(set.Small, force);
        }
        private static void ImportList(List<string> list, bool force)
        {
            if (list == null) return;
            for (int i = 0; i < list.Count; i++)
            {
                if (string.IsNullOrEmpty(list[i])) continue;
                try { list[i] = ImportFile(list[i], force); } catch { }
            }
        }
        public static HashSet<string> ReferencedPaths(SlideConfig c)
        {
            var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (c == null) return set;
            if (!string.IsNullOrEmpty(c.Folder)) set.Add(c.Folder);
            if (c.Folders != null)
                foreach (var kv in c.Folders)
                    if (!string.IsNullOrEmpty(kv.Value)) set.Add(kv.Value);
            if (c.TilePictures != null)
                foreach (var kv in c.TilePictures)
                {
                    if (kv.Value == null) continue;
                    foreach (var list in new[] { kv.Value.Large, kv.Value.Wide, kv.Value.Medium, kv.Value.Small })
                    {
                        if (list == null) continue;
                        foreach (string p in list) if (!string.IsNullOrEmpty(p)) set.Add(p);
                    }
                }
                if (c.SlideSlots != null)
                    foreach (var kv in c.SlideSlots)
                        if (kv.Value != null)
                            foreach (string p in kv.Value)
                                if (!string.IsNullOrEmpty(p)) set.Add(p);
                var extraDirs = new System.Collections.Generic.List<string>();
                foreach (string p in set)
                {
                    try
                    {
                        string d = Path.GetDirectoryName(p);
                        if (!string.IsNullOrEmpty(d) && d.StartsWith(Dir, StringComparison.OrdinalIgnoreCase))
                            extraDirs.Add(d);
                    }
                    catch { }
                }
                foreach (string d in extraDirs) set.Add(d);
            return set;
        }
        public static void AddXmlReferences(string xml, HashSet<string> set)
        {
            if (string.IsNullOrEmpty(xml) || set == null) return;
            foreach (Match m in Regex.Matches(xml, "src\\s*=\\s*[\"']([^\"']+)[\"']", RegexOptions.IgnoreCase))
            {
                string v = System.Net.WebUtility.HtmlDecode(m.Groups[1].Value).Trim();
                if (v.Length == 0) continue;
                if (v.StartsWith("file:///", StringComparison.OrdinalIgnoreCase))
                {
                    try { v = new Uri(v).LocalPath; } catch { }
                }
                set.Add(v);
                try
                {
                    string d = Path.GetDirectoryName(v);
                    string gd = Dir;
                    if (!string.IsNullOrEmpty(d) && !string.IsNullOrEmpty(gd) && d.StartsWith(gd, StringComparison.OrdinalIgnoreCase))
                        set.Add(d);
                }
                catch { }
            }
        }
        public static int CleanUnused(HashSet<string> referenced)
        {
            int n = 0;
            string dir = Dir;
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return 0;
            if (referenced == null) return 0;
            try
            {
                foreach (string sub in Directory.GetDirectories(dir))
                {
                    if (referenced.Contains(sub)) continue;
                    if (Path.GetFileName(sub).StartsWith("tmp_", StringComparison.OrdinalIgnoreCase)) continue;
                    try { Directory.Delete(sub, true); n++; } catch { }
                }
                foreach (string f in Directory.GetFiles(dir))
                {
                    if (referenced.Contains(f)) continue;
                    if (Path.GetFileName(f).StartsWith("tmp_", StringComparison.OrdinalIgnoreCase)) continue;
                    try { File.Delete(f); n++; } catch { }
                }
            }
            catch { }
            return n;
        }
        public static void Clear()
        {
            string dir = Dir;
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return;
            try { Directory.Delete(dir, true); } catch { }
            _dir = null;
        }
    }
}
