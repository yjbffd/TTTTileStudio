using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
namespace TTTTileStudio
{
    internal static class TileCleaner
    {
        private static readonly System.Collections.Concurrent.ConcurrentQueue<Action> _queue
            = new System.Collections.Concurrent.ConcurrentQueue<Action>();
        private static readonly SemaphoreSlim _wake = new SemaphoreSlim(0);
        private static int _workerStarted;
        private static readonly object _protLock = new object();
        private static readonly HashSet<string> _sessionProtected = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static readonly object _tokenLock = new object();
        private static readonly Dictionary<int, int> _tileFileToken = new Dictionary<int, int>();
        private static readonly Dictionary<int, int> _localToken = new Dictionary<int, int>();
        private static void Log(string s)
        {
            try { App.WriteAlways("[clean] " + s); } catch { }
        }
        private static string FormatBytes(long n)
        {
            if (n >= 1024 * 1024) return (n / 1048576.0).ToString("0.##") + "MB";
            if (n >= 1024) return (n / 1024.0).ToString("0.#") + "KB";
            return n + "B";
        }
        private static void EnsureWorker()
        {
            if (Interlocked.CompareExchange(ref _workerStarted, 1, 0) == 0)
            {
                Task.Run(WorkerLoop);
            }
        }
        private static void EnqueueCore(Action job)
        {
            if (job == null) return;
            _queue.Enqueue(job);
            EnsureWorker();
            try { _wake.Release(); } catch { }
        }
        private static void WorkerLoop()
        {
            while (true)
            {
                try { _wake.Wait(); } catch { }
                Action job;
                while (_queue.TryDequeue(out job))
                {
                    try { job(); }
                    catch (Exception ex) { Log("清理异常：" + ex.Message); }
                }
            }
        }
        private static int NextToken(Dictionary<int, int> map, int id)
        {
            lock (_tokenLock)
            {
                int v;
                map.TryGetValue(id, out v);
                v++;
                map[id] = v;
                return v;
            }
        }
        private static bool IsOldEnough(string path)
        {
            try
            {
                DateTime t;
                if (Directory.Exists(path)) t = Directory.GetLastWriteTimeUtc(path);
                else if (File.Exists(path)) t = File.GetLastWriteTimeUtc(path);
                else return false;
                return (DateTime.UtcNow - t).TotalDays >= 7;
            }
            catch { return false; }
        }
        private static bool IsLatest(Dictionary<int, int> map, int id, int token)
        {
            lock (_tokenLock)
            {
                int v;
                return map.TryGetValue(id, out v) && v == token;
            }
        }
        public static void SetSessionProtected(IEnumerable<string> paths)
        {
            lock (_protLock)
            {
                _sessionProtected.Clear();
                if (paths == null) return;
                foreach (string p in paths)
                {
                    try
                    {
                        if (string.IsNullOrWhiteSpace(p)) continue;
                        if (p.StartsWith("ms-appdata:", StringComparison.OrdinalIgnoreCase)
                            || p.StartsWith("http", StringComparison.OrdinalIgnoreCase)) continue;
                        string f = p.StartsWith("file:///", StringComparison.OrdinalIgnoreCase)
                            ? new Uri(p).LocalPath : p;
                        if (File.Exists(f)) _sessionProtected.Add(Path.GetFullPath(f));
                    }
                    catch { }
                }
            }
        }
        public static void ClearSessionProtected()
        {
            lock (_protLock) { _sessionProtected.Clear(); }
        }
        public static void RequestTileFilesCleanup(int tileId)
        {
            if (tileId <= 0) return;
            int token = NextToken(_tileFileToken, tileId);
            Task.Run(async () =>
            {
                try { await Task.Delay(1500); } catch { }
                if (!IsLatest(_tileFileToken, tileId, token)) return;
                EnqueueCore(() => CleanupTileFilesCore(tileId));
            });
        }
        public static void RequestLocalStateCleanup(int tileId)
        {
            if (tileId <= 0) return;
            int token = NextToken(_localToken, tileId);
            Task.Run(async () =>
            {
                try { await Task.Delay(4000); } catch { }
                if (!IsLatest(_localToken, tileId, token)) return;
                EnqueueCore(() => CleanupLocalStateCore(tileId, 24));
            });
        }
        private static void CleanupLocalStateCore(int tileId, int keepNewest)
        {
            try
            {
                long freed;
                int removed = TilePusher.PruneTileLocalState(tileId, keepNewest, out freed);
                if (removed > 0) Log("T" + tileId + " 清理暂存图 " + removed + " 张 " + FormatBytes(freed));
            }
            catch (Exception ex) { Log("T" + tileId + " 清理暂存图异常：" + ex.Message); }
        }
        public static void RequestDeletedTileCleanup(int tileId, string uid)
        {
            if (tileId <= 0) return;
            string u = uid ?? "";
            EnqueueCore(() => CleanupDeletedTileCore(tileId, u));
        }
        private static bool WaitPackIdle()
        {
            try
            {
                long deadline = Environment.TickCount64 + 90000;
                while (Environment.TickCount64 < deadline)
                {
                    bool busy = false;
                    try { busy = PackQueue.IsBusy; } catch { }
                    if (!busy) return true;
                    try { Thread.Sleep(300); } catch { }
                }
                return false;
            }
            catch { return false; }
        }
        private static HashSet<int> CurrentTileIds()
        {
            try
            {
                var cfg = StudioStore.Load();
                if (StudioStore.LoadFailed && !StudioStore.LoadedFromBackup) return null;
                var ids = new HashSet<int>();
                if (cfg != null && cfg.Tiles != null)
                    foreach (var t in cfg.Tiles) if (t != null && t.Id > 0) ids.Add(t.Id);
                return ids;
            }
            catch { return null; }
        }
        private static bool TileStillExists(int tileId)
        {
            var ids = CurrentTileIds();
            if (ids == null) return true;
            return ids.Contains(tileId);
        }
        private static void CleanupDeletedTileCore(int tileId, string uid)
        {
            try
            {
                if (!WaitPackIdle()) { Log("T" + tileId + " 打包未结束（90秒超时），放弃本轮删除清理，避免删到正在生成的包"); return; }
                if (TileStillExists(tileId))
                {
                    Log("T" + tileId + " 仍在新列表里，跳过删除清理");
                    return;
                }
                string data = StudioStore.DataDir;
                string pkg = Path.Combine(data, "包");
                int removed = 0;
                if (TryDeleteDir(Path.Combine(data, "tiles", "T" + tileId))) removed++;
                if (TryDeleteDir(Path.Combine(pkg, "T" + tileId))) removed++;
                string ver = Path.Combine(data, "包版本_T" + tileId + ".txt");
                if (TryDeleteFile(ver, out _)) removed++;
                if (TryDeleteDir(Path.Combine(pkg, "Tiles", "T" + tileId))) removed++;
                string assets = Path.Combine(pkg, "Assets");
                if (Directory.Exists(assets))
                {
                    try
                    {
                        foreach (string f in Directory.GetFiles(assets, "B" + tileId + "_*.png"))
                            if (TryDeleteFile(f, out _)) removed++;
                    }
                    catch { }
                }
                string cacheDir = Path.Combine(data, ".tilecache");
                if (Directory.Exists(cacheDir))
                {
                    try
                    {
                        foreach (string f in Directory.GetFiles(cacheDir))
                            if (ParseTileCacheEntryId(Path.GetFileName(f)) == tileId && TryDeleteFile(f, out _)) removed++;
                        foreach (string d in Directory.GetDirectories(cacheDir))
                            if (ParseTileCacheEntryId(Path.GetFileName(d)) == tileId && TryDeleteDir(d)) removed++;
                    }
                    catch { }
                }
                string tc = Path.Combine(data, "tile-content");
                if (Directory.Exists(tc))
                {
                    var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    if (!string.IsNullOrEmpty(uid)) names.Add(uid);
                    names.Add("T" + tileId);
                    foreach (string stem in names)
                    {
                        foreach (string ext in new[] { ".json", ".json.bak" })
                        {
                            string f = Path.Combine(tc, stem + ext);
                            if (TryDeleteFile(f, out _)) removed++;
                        }
                    }
                }
                Log("删除块 T" + tileId + " 残留 " + removed + " 项");
            }
            catch (Exception ex) { Log("T" + tileId + " 删除清理异常：" + ex.Message); }
        }
        public static void RequestOrphanPackagesCleanup(IEnumerable<int> keepIds, int delayMs = 1000)
        {
            var fallback = new HashSet<int>();
            if (keepIds != null) foreach (int id in keepIds) if (id > 0) fallback.Add(id);
            Task.Run(async () =>
            {
                try { if (delayMs > 0) await Task.Delay(delayMs); } catch { }
                for (int attempt = 0; attempt < 6; attempt++)
                {
                    var ids = CurrentTileIds();
                    var keep = ids ?? fallback;
                    bool any;
                    try { any = HasOrphanPackageDirs(keep); } catch { return; }
                    if (!any) return;
                    CleanupOrphanPackageDirsCore(keep);
                    try { await Task.Delay(1200); } catch { return; }
                }
            });
        }
        private static string PackagesRoot()
        {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Packages");
        }
        private static List<string> FindOrphanPackageDirs(HashSet<int> keep)
        {
            var list = new List<string>();
            try
            {
                string root = PackagesRoot();
                if (!Directory.Exists(root)) return list;
                foreach (string d in Directory.GetDirectories(root, "TTTTileStudio.T*"))
                {
                    string n = Path.GetFileName(d);
                    int id = ParseTilePackageFolderId(n);
                    if (id > 0 && !keep.Contains(id)) list.Add(d);
                }
            }
            catch { }
            return list;
        }
        private static bool HasOrphanPackageDirs(HashSet<int> keep)
        {
            return FindOrphanPackageDirs(keep).Count > 0;
        }
        private static void CleanupOrphanPackageDirsCore(HashSet<int> keep)
        {
            foreach (string d in FindOrphanPackageDirs(keep))
            {
                string n = Path.GetFileName(d);
                if (IsOldEnough(d) && TryDeleteDir(d)) Log("清理包缓存目录 " + n);
            }
        }
        public static void RunStartupCleanup()
        {
            try
            {
                if (!WaitPackIdle()) { Log("启动清理：打包 90 秒内未结束，跳过本轮清理，避免与打包互相删目录"); return; }
                long freedTotal = 0;
                int orphanTileDirs = 0, orphanPkgDirs = 0, orphanVersions = 0, orphanAssets = 0;
                int oldBig = 0, oldBackups = 0, tcOrphans = 0, cacheOrphans = 0, junkRemoved = 0;
                var ids = CurrentTileIds();
                if (ids == null)
                {
                    Log("启动清理：配置读取失败，跳过删除类清理");
                    return;
                }
                try { long fb; TilePusher.PruneLocalStateCache(4000, out fb); freedTotal += fb; } catch { }
                foreach (int id in ids)
                {
                    try
                    {
                        long fb;
                        int n = TilePusher.PruneTileLocalState(id, 24, out fb);
                        freedTotal += fb;
                        if (n > 0) Log("启动清理 T" + id + " 暂存图 " + n + " 张 " + FormatBytes(fb));
                    }
                    catch { }
                }
                RequestOrphanPackagesCleanup(ids, 600);
                ids = CurrentTileIds();
                if (ids == null)
                {
                    Log("启动清理：删除前重新读取配置失败，跳过删除类清理");
                    return;
                }
                Func<int, bool> StillOrphan = delegate (int id)
                {
                    var cur = CurrentTileIds();
                    return cur != null && !cur.Contains(id);
                };
                string data = StudioStore.DataDir;
                string pkg = Path.Combine(data, "包");
                string tilesDir = Path.Combine(data, "tiles");
                string tcDir = Path.Combine(data, "tile-content");
                string cacheDir = Path.Combine(data, ".tilecache");
                if (Directory.Exists(tilesDir))
                {
                    try
                    {
                        foreach (string d in Directory.GetDirectories(tilesDir))
                        {
                            int id = ParseTileDirName(Path.GetFileName(d));
                            if (id > 0 && StillOrphan(id) && IsOldEnough(d) && TryDeleteDir(d)) orphanTileDirs++;
                        }
                    }
                    catch { }
                }
                if (Directory.Exists(pkg))
                {
                    try
                    {
                        foreach (string d in Directory.GetDirectories(pkg))
                        {
                            int id = ParseTileDirName(Path.GetFileName(d));
                            if (id > 0 && StillOrphan(id) && IsOldEnough(d) && TryDeleteDir(d)) orphanPkgDirs++;
                        }
                    }
                    catch { }
                    string pkgTiles = Path.Combine(pkg, "Tiles");
                    if (Directory.Exists(pkgTiles))
                    {
                        try
                        {
                            foreach (string d in Directory.GetDirectories(pkgTiles))
                            {
                                int id = ParseTileDirName(Path.GetFileName(d));
                                if (id > 0 && StillOrphan(id) && IsOldEnough(d) && TryDeleteDir(d)) orphanPkgDirs++;
                            }
                        }
                        catch { }
                    }
                    foreach (string n in new[] { "TTTTileStudio.msix", "AppxManifest.xml", "install.ps1", "resources.pri", "priconfig.xml", "install_result.txt" })
                    {
                        string f = Path.Combine(pkg, n);
                        if (TryDeleteFile(f, out _)) { oldBig++; }
                    }
                    string assets = Path.Combine(pkg, "Assets");
                    if (Directory.Exists(assets))
                    {
                        try
                        {
                            foreach (string f in Directory.GetFiles(assets))
                            {
                                int id = ParseAssetId(Path.GetFileName(f));
                                if (id > 0 && StillOrphan(id) && IsOldEnough(f) && TryDeleteFile(f, out _)) orphanAssets++;
                            }
                        }
                        catch { }
                    }
                }
                try
                {
                    foreach (string f in Directory.GetFiles(data))
                    {
                        int id = ParseVersionFileName(Path.GetFileName(f));
                        if (id > 0 && StillOrphan(id) && TryDeleteFile(f, out _)) orphanVersions++;
                    }
                }
                catch { }
                if (Directory.Exists(tcDir) && !(StudioStore.LoadFailed && !StudioStore.LoadedFromBackup))
                {
                    var keepNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    bool tcCfgOk = false;
                    try
                    {
                        var cfg = StudioStore.Load();
                        tcCfgOk = cfg != null && cfg.Tiles != null;
                        foreach (var t in cfg.Tiles)
                        {
                            if (t == null) continue;
                            string stem = !string.IsNullOrEmpty(t.Uid) ? t.Uid : ("T" + t.Id);
                            keepNames.Add(stem + ".json");
                            keepNames.Add(stem + ".json.bak");
                        }
                    }
                    catch { }
                    if (!tcCfgOk) { Log("启动清理：tile-content 白名单读不到，跳过这段清理"); }
                    else try
                    {
                        foreach (string f in Directory.GetFiles(tcDir))
                        {
                            string n = Path.GetFileName(f);
                            if (keepNames.Contains(n)) continue;
                            if (IsOldEnough(f) && TryDeleteFile(f, out _)) tcOrphans++;
                        }
                        foreach (string d in Directory.GetDirectories(tcDir))
                        {
                            string n = Path.GetFileName(d);
                            if (n.IndexOf("_junk", StringComparison.OrdinalIgnoreCase) >= 0 && TryDeleteDir(d)) junkRemoved++;
                            else if (!keepNames.Contains(n) && IsOldEnough(d) && TryDeleteDir(d)) tcOrphans++;
                        }
                    }
                    catch { }
                }
                if (Directory.Exists(cacheDir))
                {
                    try
                    {
                        foreach (string f in Directory.GetFiles(cacheDir))
                        {
                            string n = Path.GetFileName(f);
                            if (n.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase)
                                || n.IndexOf("_junk", StringComparison.OrdinalIgnoreCase) >= 0)
                            { if (TryDeleteFile(f, out _)) { cacheOrphans++; junkRemoved++; } continue; }
                            int id = ParseTileCacheEntryId(n);
                            if (id > 0 && StillOrphan(id) && IsOldEnough(f) && TryDeleteFile(f, out _)) cacheOrphans++;
                        }
                        foreach (string d in Directory.GetDirectories(cacheDir))
                        {
                            string n = Path.GetFileName(d);
                            if (n.IndexOf("_junk", StringComparison.OrdinalIgnoreCase) >= 0)
                            { if (TryDeleteDir(d)) junkRemoved++; continue; }
                            int id = ParseTileCacheEntryId(n);
                            if (id > 0 && StillOrphan(id) && IsOldEnough(d) && TryDeleteDir(d)) cacheOrphans++;
                        }
                    }
                    catch { }
                }
                try
                {
                    string[] bases = { "studio.json", "slides.json", "settings.json" };
                    foreach (string f in Directory.GetFiles(data))
                    {
                        string n = Path.GetFileName(f);
                        bool keep = false, del = false;
                        foreach (string b in bases)
                        {
                            if (n.Equals(b, StringComparison.OrdinalIgnoreCase)
                                || n.Equals(b + ".bak", StringComparison.OrdinalIgnoreCase)) { keep = true; break; }
                            if (n.StartsWith(b + ".", StringComparison.OrdinalIgnoreCase)) { del = true; break; }
                        }
                        if (keep || !del) continue;
                        if (TryDeleteFile(f, out _)) oldBackups++;
                    }
                    foreach (string d in Directory.GetDirectories(data))
                    {
                        string n = Path.GetFileName(d);
                        bool hit = n.StartsWith("bak_r", StringComparison.OrdinalIgnoreCase)
                            || n.Equals("bak_round23", StringComparison.OrdinalIgnoreCase)
                            || n.Equals("abprobe", StringComparison.OrdinalIgnoreCase);
                        if (hit && TryDeleteDir(d)) oldBackups++;
                    }
                }
                catch { }
                foreach (string d in new[] { Path.Combine(data, ".smallpack_stage"), pkg + "_stage", pkg + "_old" })
                {
                    if (TryDeleteDir(d)) junkRemoved++;
                }
                foreach (string d in new[] { data, pkg, Path.Combine(pkg, "Tiles"), Path.Combine(pkg, "Assets"), tilesDir, tcDir, cacheDir })
                {
                    if (!Directory.Exists(d)) continue;
                    try
                    {
                        foreach (string sub in Directory.GetDirectories(d))
                        {
                            string n = Path.GetFileName(sub);
                            if (n.IndexOf("_junk", StringComparison.OrdinalIgnoreCase) >= 0 && TryDeleteDir(sub)) junkRemoved++;
                        }
                        foreach (string f in Directory.GetFiles(d))
                        {
                            string n = Path.GetFileName(f);
                            if (n.IndexOf("_junk", StringComparison.OrdinalIgnoreCase) >= 0 && TryDeleteFile(f, out _)) junkRemoved++;
                        }
                    }
                    catch { }
                }
                try
                {
                    string logDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TTTTileStudio");
                    foreach (string old in new[] { Path.Combine(logDir, "app.log.old"), Path.Combine(data, "app.log.old") })
                    {
                        try
                        {
                            var fi = new FileInfo(old);
                            if (fi.Exists && fi.Length > 2 * 1024 * 1024)
                            {
                                long len = fi.Length;
                                if (TryDeleteFile(old, out _)) { freedTotal += len; Log("删除超大 app.log.old " + FormatBytes(len)); }
                            }
                        }
                        catch { }
                    }
                }
                catch { }
                foreach (int id in ids)
                {
                    try { CleanupTileFilesCore(id); } catch { }
                }
                Log("启动清理完成：孤儿磁贴目录 " + orphanTileDirs + "，孤儿包目录 " + orphanPkgDirs
                    + "，孤儿版本文件 " + orphanVersions + "，孤儿资产 " + orphanAssets
                    + "，旧大包根文件 " + oldBig + "，历史备份 " + oldBackups
                    + "，tile-content 孤儿 " + tcOrphans + "，缓存孤儿 " + cacheOrphans
                    + "，stage/junk " + junkRemoved + "，累计释放 " + FormatBytes(freedTotal));
            }
            catch (Exception ex) { Log("启动清理异常：" + ex.Message); }
        }
        private static bool CollectRefs(HashSet<string> refs, string targetDir)
        {
            bool protectAll = false;
            try
            {
                var cfg = StudioStore.Load();
                foreach (var t in cfg.Tiles)
                {
                    if (t == null) continue;
                    foreach (string p in new[] { t.Large, t.Wide, t.Medium, t.Small,
                                                 t.StaticLarge, t.StaticWide, t.StaticMedium, t.StaticSmall,
                                                 t.SidebarImage, t.IconSrc })
                        AddRef(refs, p);
                }
                var sc = SlideEngine.Load();
                if (sc.TilePictures != null)
                {
                    foreach (var kv in sc.TilePictures)
                    {
                        var set = kv.Value;
                        if (set == null) continue;
                        set.Ensure();
                        foreach (var list in new[] { set.Large, set.Wide, set.Medium, set.Small })
                            if (list != null) foreach (string p in list) AddRef(refs, p);
                    }
                }
                if (sc.Folders != null)
                {
                    string tdir = targetDir.TrimEnd('\\', '/') + Path.DirectorySeparatorChar;
                    foreach (var kv in sc.Folders)
                    {
                        string folder = kv.Value ?? "";
                        if (folder.Length == 0) continue;
                        try
                        {
                            string full = Path.GetFullPath(folder).TrimEnd('\\', '/');
                            if (string.Equals(full, targetDir.TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase)
                                || targetDir.StartsWith(full + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                            {
                                protectAll = true;
                                continue;
                            }
                            if (full.StartsWith(tdir, StringComparison.OrdinalIgnoreCase) && Directory.Exists(full))
                            {
                                foreach (string f in Directory.GetFiles(full)) AddRef(refs, f);
                            }
                        }
                        catch { }
                    }
                }
            }
            catch { }
            lock (_protLock)
            {
                foreach (string p in _sessionProtected) refs.Add(p);
            }
            return protectAll;
        }
        private static void AddRef(HashSet<string> refs, string path)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(path)) return;
                string p = path.Trim();
                if (p.StartsWith("ms-appdata:", StringComparison.OrdinalIgnoreCase)
                    || p.StartsWith("http", StringComparison.OrdinalIgnoreCase)) return;
                if (p.StartsWith("file:///", StringComparison.OrdinalIgnoreCase))
                {
                    try { p = new Uri(p).LocalPath; } catch { }
                }
                refs.Add(Path.GetFullPath(p));
            }
            catch { }
        }
        private static bool IsGeneratedImageName(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            string n = name.ToLowerInvariant();
            return n.StartsWith("base_") || n.StartsWith("tune_")
                || n.StartsWith("sidebar_") || n.StartsWith("appicon_")
                || n.StartsWith("solid_");
        }
        private static void CleanupTileFilesCore(int tileId)
        {
            try
            {
                var ids = CurrentTileIds();
                if (ids == null || !ids.Contains(tileId)) return;
                string tileDir = Path.Combine(StudioStore.DataDir, "tiles", "T" + tileId);
                if (!Directory.Exists(tileDir)) return;
                string fullDir = Path.GetFullPath(tileDir);
                var refs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                if (CollectRefs(refs, fullDir)) return;
                int removed = 0;
                long freed = 0;
                foreach (string f in Directory.GetFiles(fullDir))
                {
                    string name = Path.GetFileName(f);
                    if (!IsGeneratedImageName(name)) continue;
                    if (name.Equals("solid_sq.png", StringComparison.OrdinalIgnoreCase)
                        || name.Equals("solid_wide.png", StringComparison.OrdinalIgnoreCase)) continue;
                    string full;
                    try { full = Path.GetFullPath(f); } catch { full = f; }
                    if (refs.Contains(full)) continue;
                    long len = 0;
                    try { len = new FileInfo(f).Length; } catch { }
                    if (TryDeleteFile(f, out _)) { removed++; freed += len; }
                }
                if (removed > 0) Log("T" + tileId + " 清理旧图 " + removed + " 个 " + FormatBytes(freed));
            }
            catch (Exception ex) { Log("T" + tileId + " 清理旧图异常：" + ex.Message); }
        }
        private static bool TryDeleteFile(string path, out bool renamed)
        {
            renamed = false;
            try
            {
                if (string.IsNullOrEmpty(path) || !File.Exists(path)) return false;
                for (int i = 0; i < 3; i++)
                {
                    try { File.SetAttributes(path, FileAttributes.Normal); } catch { }
                    try { File.Delete(path); return true; } catch { try { Thread.Sleep(80); } catch { } }
                }
                try
                {
                    string junk = path + "_junk" + DateTime.Now.Ticks;
                    File.Move(path, junk);
                    renamed = true;
                    ThreadPool.QueueUserWorkItem(_ => { try { File.Delete(junk); } catch { } });
                    return true;
                }
                catch { return false; }
            }
            catch { return false; }
        }
        private static bool TryDeleteDir(string dir)
        {
            try
            {
                if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return false;
                for (int i = 0; i < 3; i++)
                {
                    try { Directory.Delete(dir, true); return true; }
                    catch
                    {
                        try
                        {
                            foreach (string f in Directory.GetFiles(dir, "*", SearchOption.AllDirectories))
                            { try { File.SetAttributes(f, FileAttributes.Normal); } catch { } }
                            foreach (string d in Directory.GetDirectories(dir, "*", SearchOption.AllDirectories))
                            { try { File.SetAttributes(d, FileAttributes.Normal); } catch { } }
                        }
                        catch { }
                        try { Thread.Sleep(100); } catch { }
                    }
                }
                try
                {
                    string junk = dir + "_junk" + DateTime.Now.Ticks;
                    Directory.Move(dir, junk);
                    ThreadPool.QueueUserWorkItem(_ => { try { Directory.Delete(junk, true); } catch { } });
                    return true;
                }
                catch { return false; }
            }
            catch { return false; }
        }
        private static int ParseTileDirName(string name)
        {
            if (string.IsNullOrEmpty(name) || (name[0] != 'T' && name[0] != 't')) return 0;
            int id = 0; bool any = false;
            for (int i = 1; i < name.Length; i++)
            {
                if (!char.IsDigit(name[i])) return 0;
                id = id * 10 + (name[i] - '0');
                any = true;
                if (id > 100000000) return 0;
            }
            return any && id > 0 ? id : 0;
        }
        private static int ParseVersionFileName(string name)
        {
            const string p = "包版本_T";
            const string e = ".txt";
            if (string.IsNullOrEmpty(name) || !name.StartsWith(p, StringComparison.OrdinalIgnoreCase)
                || !name.EndsWith(e, StringComparison.OrdinalIgnoreCase)) return 0;
            if (name.Length <= p.Length + e.Length) return 0;
            string mid = name.Substring(p.Length, name.Length - p.Length - e.Length);
            int id;
            if (int.TryParse(mid, out id) && id > 0) return id;
            return 0;
        }
        private static int ParseAssetId(string name)
        {
            if (string.IsNullOrEmpty(name) || (name[0] != 'B' && name[0] != 'b')) return 0;
            int i = 1, id = 0; bool any = false;
            while (i < name.Length && char.IsDigit(name[i]))
            {
                id = id * 10 + (name[i] - '0');
                any = true;
                i++;
            }
            if (!any || i >= name.Length || name[i] != '_') return 0;
            return id > 0 ? id : 0;
        }
        private static int ParseTilePackageFolderId(string name)
        {
            const string p = "TTTTileStudio.T";
            if (string.IsNullOrEmpty(name) || !name.StartsWith(p, StringComparison.OrdinalIgnoreCase)) return 0;
            int i = p.Length, id = 0; bool any = false;
            while (i < name.Length && char.IsDigit(name[i]))
            {
                id = id * 10 + (name[i] - '0');
                any = true;
                i++;
            }
            return any && id > 0 ? id : 0;
        }
        private static int ParseTileCacheEntryId(string name)
        {
            if (string.IsNullOrEmpty(name) || (name[0] != 'T' && name[0] != 't')) return 0;
            int i = 1, id = 0; bool any = false;
            while (i < name.Length && char.IsDigit(name[i]))
            {
                id = id * 10 + (name[i] - '0');
                any = true;
                i++;
            }
            if (!any) return 0;
            if (i < name.Length && char.IsLetterOrDigit(name[i])) return 0;
            return id > 0 ? id : 0;
        }
    }
}
