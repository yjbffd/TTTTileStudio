using System;
using System.IO;
using System.Text;
using System.Threading.Tasks;
namespace TTTTileStudio
{
    public static class PackQueue
    {
        private static readonly object _lock = new object();
        private static Task _chain = Task.CompletedTask;
        private static bool _running;
        private static bool _requested;
        private static bool _force;
        public static bool IsBusy { get { lock (_lock) return _running || _requested; } }
        private static long _lastRequestTick;
        private static string _lastSig = "";
        private static readonly System.Collections.Generic.List<TaskCompletionSource<bool>> _waiters = new System.Collections.Generic.List<TaskCompletionSource<bool>>();
        public static event Action<string> Status;
        public static string LastProgressLine = "";
        public static string LastResultLine = "";
        public static string LastErrorText = "";
        public static bool LastOk;
        private static string SigPath => Path.Combine(StudioStore.DataDir, "pack.sig");
        public static string ReadLastSigPublic() { return ReadLastSig(); }
        private static string ReadLastSig()
        {
            if (_lastSig.Length > 0) return _lastSig;
            try { if (File.Exists(SigPath)) return File.ReadAllText(SigPath); } catch { }
            return "";
        }
        private static void SaveLastSig(string sig)
        {
            _lastSig = sig ?? "";
            try
            {
                Directory.CreateDirectory(StudioStore.DataDir);
                File.WriteAllText(SigPath, _lastSig);
            }
            catch { }
        }
        public static void Queue() { Request(false); }
        public static bool IsRunningNow { get { lock (_lock) return _running || _requested; } }
        public static void QueueDelete(System.Collections.Generic.List<int> keepIds)
        {
            lock (_lock)
            {
                _pendingDelete = keepIds ?? new System.Collections.Generic.List<int>();
                _deleteRequested = true;
                _requested = true;
                _lastRequestTick = Environment.TickCount64;
                if (!_running)
                {
                    _running = true;
                    _chain = _chain.ContinueWith(_ => RunLoop(), TaskScheduler.Default);
                }
            }
        }
        private static System.Collections.Generic.List<int> _pendingDelete;
        private static bool _deleteRequested;
        public static void QueueForTile(int tileId)
        {
            try { Request(false); } catch { }
        }
        public static void QueueIfStale()
        {
            try
            {
                var cfg = StudioStore.Load();
                if (cfg == null || cfg.Tiles == null || cfg.Tiles.Count == 0) return;
                if (StudioStore.LoadFailed && !StudioStore.LoadedFromBackup) return;
                if (!StudioPack.HasCompletePackage()) return;
                string sig = Signature(cfg);
                if (sig == ReadLastSig()) return;
                Request(false);
            }
            catch { }
        }
        private static void NoteBaselineAfterPack(int id)
        {
            try { SlideEngine.ReseedSysWatch(); } catch { }
        }
        private static void RepushAfterPack(System.Collections.Generic.List<int> changed)
        {
            if (changed == null || changed.Count == 0) return;
            long now = Environment.TickCount64;
            SlideConfig scfg = null;
            try { scfg = SlideEngine.Load(); } catch { }
            foreach (int id in changed)
            {
                try
                {
                    bool dyn = false;
                    try { dyn = scfg != null && SlideEngine.DynamicOn(scfg, id); } catch { }
                    if (!dyn)
                    {
                        try
                        {
                            var sys = TileSysState.Of(id);
                            if (sys == TileSysState.Sys.Enabled)
                            {
                                string w2;
                                SlideEngine.SyncCfgFromSys(id, out w2);
                            }
                            else if (TileSysState.IsOff(sys))
                            {
                                try { NoteBaselineAfterPack(id); } catch { }
                            }
                        }
                        catch { }
                        continue;
                    }
                    if (!SlideEngine.IsRunning)
                    {
                        continue;
                    }
                    long last = TilePusher.LastSwitchTick(id);
                    if (last > 0 && now - last < 2000) continue;
                    string err;
                    if (!SlideEngine.RestoreSaved(id, out err) && !string.IsNullOrEmpty(err))
                    {
                        try { App.WriteAlways("[pack] 补推动态层 T" + id + " 失败：" + err); } catch { }
                    }
                }
                catch (Exception ex)
                {
                    try { App.WriteAlways("[pack] 补推动态层 T" + id + " 失败：" + ex.Message); } catch { }
                }
            }
        }
        public static void ForceSyncForDelete()
        {
            try
            {
                var cfg = StudioStore.Load();
                if (cfg == null) return;
                var keep = new System.Collections.Generic.List<int>();
                foreach (var t in cfg.Tiles) keep.Add(t.Id);
                bool delOk = Uninstaller.RemoveSmallPacks(keep, delegate (string s) { try { App.WriteAlways("[pack] " + s); } catch { } });
                if (delOk) SaveLastSig("");
                try { TileCleaner.RequestOrphanPackagesCleanup(keep, 1000); } catch { }
            }
            catch { }
        }
        public static Task<bool> Request(bool force)
        {
            TaskCompletionSource<bool> tcs;
            lock (_lock)
            {
                tcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                _waiters.Add(tcs);
                _requested = true;
                _lastRequestTick = Environment.TickCount64;
                if (force) _force = true;
                if (!_running)
                {
                    _running = true;
                    _chain = _chain.ContinueWith(_ => RunLoop(), TaskScheduler.Default);
                }
            }
            return tcs.Task;
        }
        private static void RunLoop()
        {
            try { RunLoopCore(); }
            catch (Exception ex)
            {
                try { Emit("✘ 装包失败：" + ex.Message); } catch { }
                lock (_lock)
                {
                    _running = false;
                    foreach (var w in _waiters) w.TrySetResult(false);
                    _waiters.Clear();
                    _requested = false;
                    _force = false;
                }
            }
        }
        private static void RunLoopCore()
        {
            while (true)
            {
                TaskCompletionSource<bool>[] batch;
                bool force;
                lock (_lock)
                {
                    if (!_requested)
                    {
                        _running = false;
                        return;
                    }
                    _requested = false;
                    force = _force;
                    _force = false;
                    batch = _waiters.ToArray();
                    _waiters.Clear();
                }
                if (!force)
                {
                    long deadline = Environment.TickCount64 + 2000;
                    while (Environment.TickCount64 < deadline)
                    {
                        long wait = 350 - (Environment.TickCount64 - _lastRequestTick);
                        if (wait <= 0) break;
                        System.Threading.Thread.Sleep((int)Math.Min(wait, 100));
                        lock (_lock)
                        {
                            if (_requested)
                            {
                                _requested = false;
                                if (_force) { force = true; _force = false; }
                                var extra = _waiters.ToArray();
                                _waiters.Clear();
                                var merged = new TaskCompletionSource<bool>[batch.Length + extra.Length];
                                Array.Copy(batch, merged, batch.Length);
                                Array.Copy(extra, 0, merged, batch.Length, extra.Length);
                                batch = merged;
                                if (force) break;
                            }
                        }
                    }
                }
                bool ok = false;
                try { ok = RunPass(force); }
                catch (Exception ex)
                {
                    ok = false;
                    Emit("✘ 装包失败：" + ex.Message + "（磁贴已保存到列表，但未同步到开始菜单）");
                }
                foreach (var w in batch) w.TrySetResult(ok);
            }
        }
        private static void AppendFileSig(StringBuilder sb, string path)
        {
            if (!string.IsNullOrEmpty(path))
            {
                try { var _fi = new FileInfo(path); sb.Append('#').Append(_fi.Length).Append(':').Append(_fi.LastWriteTimeUtc.Ticks); } catch { }
            }
            sb.Append('|');
        }
        private const string FormatTag = "pack:staticbase-v12";
        public static string Signature(StudioConfig cfg)
        {
            var sb = new StringBuilder();
            sb.Append(FormatTag).Append('\n');
            bool sidebarIcon = true;
            try { sidebarIcon = SettingsStore.Load().SidebarOriginalIcon; } catch { }
            sb.Append("sidebar:").Append(sidebarIcon ? '1' : '0').Append('\n');
            foreach (var t in cfg.Tiles)
            {
                if (t == null) continue;
                sb.Append(t.Id).Append('|')
                  .Append(t.Name ?? "").Append('|')
                  .Append(t.Command ?? "").Append('|')
                  .Append(t.Args ?? "").Append('|')
                  .Append(t.WorkDir ?? "").Append('|')
                  .Append(t.IsUrl ? '1' : '0').Append('|')
                  .Append(t.Elevate ? '1' : '0').Append('|')
                  .Append(t.ShowWindow ? '1' : '0').Append('|')
                  .Append(t.OriginalIcon ? '1' : '0').Append('|')
                  .Append(t.ShowTileName ? '1' : '0').Append('|')
                  .Append(t.SidebarBlank ? '1' : '0').Append('|');
                foreach (string k in new[] { "large", "wide", "medium", "small" })
                    sb.Append(t.RatioOf(k).ToString("R")).Append('|').Append(t.BgOf(k) ?? "").Append('|');
                sb.Append("IconSrc=").Append(t.IconSrc ?? "").Append('|');
                AppendFileSig(sb, StaticTiles.IconSourceOf(t));
                AppendFileSig(sb, t.SidebarImage);
                foreach (string k in new[] { "large", "wide", "medium", "small" })
                {
                    AppendFileSig(sb, t.StaticImageOf(k));
                }
                sb.Append('\n');
            }
            return sb.ToString();
        }
        private static void Emit(string msg)
        {
            try
            {
                if (msg.Contains("失败") || msg.Contains("✘")) { LastErrorText = msg; LastResultLine = msg; LastOk = false; }
                else if (msg.Contains("打包完成") || msg.Contains("容器包已更新好") || msg.Contains("容器包已卸载")) { LastResultLine = msg; LastOk = true; LastProgressLine = ""; }
                else if (msg.Contains("打包中") || msg.Contains("正在打包")) { LastProgressLine = msg; }
            }
            catch { }
            string stamp = DateTime.Now.ToString("HH:mm:ss");
            string line = msg + "  " + stamp;
            try { App.WriteAlways("[pack] " + msg); } catch { }
            try { Status?.Invoke(line); } catch { }
        }
        private static bool RunPass(bool force)
        {
            System.Collections.Generic.List<int> delKeep;
            lock (_lock)
            {
                delKeep = _deleteRequested ? _pendingDelete : null;
                _deleteRequested = false;
                _pendingDelete = null;
            }
            if (delKeep != null)
            {
                try
                {
                    var curCfg = StudioStore.Load();
                    var curIds = new System.Collections.Generic.List<int>();
                    if (curCfg != null && curCfg.Tiles != null) foreach (var ct in curCfg.Tiles) if (ct != null) curIds.Add(ct.Id);
                    bool removedOk = Uninstaller.RemoveSmallPacks(curIds, delegate (string s) { try { App.WriteAlways("[pack] 卸载：" + s); } catch { } });
                    if (removedOk) SaveLastSig("");
                    else { try { App.WriteAlways("[pack] 孤儿小包未全部卸载成功，保留签名下轮重试"); } catch { } }
                    try { TileCleaner.RequestOrphanPackagesCleanup(curIds, 1000); } catch { }
                }
                catch (Exception ex) { try { App.WriteAlways("[pack] 卸载孤儿小包失败：" + ex.Message); } catch { } }
            }
            var cfg = StudioStore.Load();
            if (StudioStore.LoadFailed && !StudioStore.LoadedFromBackup)
            {
                Emit("✘ 配置文件读取失败，已停止同步以免覆盖原数据。");
                return false;
            }
            int count = cfg.Tiles.Count;
            if (count == 0)
            {
                bool bigInstalled = TilePusher.IsPackageInstalled(StudioPack.PackageName);
                bool smallInstalled = false;
                try
                {
                    if (StudioPack.UseSmallPacks)
                    {
                        var pmx = new Windows.Management.Deployment.PackageManager();
                        foreach (var p in pmx.FindPackagesForUser(string.Empty))
                        {
                            string nm = null;
                            try { nm = p.Id.Name; } catch { }
                            if (!string.IsNullOrEmpty(nm) && nm.StartsWith("TTTTileStudio.T", StringComparison.OrdinalIgnoreCase)) { smallInstalled = true; break; }
                        }
                    }
                }
                catch { }
                if (bigInstalled || smallInstalled)
                {
                    bool removed = Uninstaller.RemoveContainerPackage(delegate (string s) { try { App.WriteAlways("[pack] 卸载：" + s); } catch { } });
                    if (removed) SaveLastSig("");
                    try { TileCleaner.RequestOrphanPackagesCleanup(new System.Collections.Generic.List<int>(), 1000); } catch { }
                    Emit(removed ? "打包完成" : "✘ 卸载失败，磁贴配置已是空列表。");
                    return removed;
                }
                SaveLastSig("");
                try { App.WriteAlways(""); } catch { }
                return true;
            }
            string sig = Signature(cfg);
            bool allInstalled = true;
            foreach (var t0 in cfg.Tiles)
                if (t0 != null && !TilePusher.IsTileInstalled(StudioPack.PackageName, t0.Id)) { allInstalled = false; break; }
            if (!force && sig == ReadLastSig() && allInstalled && StudioPack.HasCompletePackage())
            {
                try { App.WriteAlways("" + count + " 块"); } catch { }
                return true;
            }
            try { StudioPack.EnsureCertFilesExist(); } catch { }
            Emit("正在打包" + count + " 块…");
            try
            {
                StudioPack.PackingTile = delegate (int tid) { Emit("T" + tid + "装包中"); };
                StudioPack.VerifyingTile = delegate (int tid) { Emit("T" + tid + "装包完成"); };
            }
            catch { }
            string err;
            bool ok = StudioPack.BuildAndInstall(cfg, out err);
            try { StudioPack.PackingTile = null; StudioPack.VerifyingTile = null; } catch { }
            if (ok)
            {
                var oldSig = ReadLastSig();
                SaveLastSig(sig);
                var oldMap = SigLines(oldSig);
                var newMap = SigLines(sig);
                var changed = new System.Collections.Generic.List<int>();
                foreach (var t in cfg.Tiles)
                {
                    if (t == null) continue;
                    string nl, ol;
                    if (!newMap.TryGetValue(t.Id, out nl) || !oldMap.TryGetValue(t.Id, out ol)
                        || !string.Equals(ol, nl, StringComparison.Ordinal))
                        changed.Add(t.Id);
                }
                if (SlideEngine.IsRunning) RepushAfterPack(changed);
                Emit("打包完成");
            }
            else
            {
                Emit("✘ " + (string.IsNullOrWhiteSpace(err) ? "打包失败" : err));
            }
            return ok;
        }
        private static System.Collections.Generic.Dictionary<int, string> SigLines(string sig)
        {
            var d = new System.Collections.Generic.Dictionary<int, string>();
            if (string.IsNullOrEmpty(sig)) return d;
            foreach (string line in sig.Split(new[] { "\n" }, StringSplitOptions.RemoveEmptyEntries))
            {
                int bar = line.IndexOf('|');
                if (bar < 0) continue;
                int id;
                if (int.TryParse(line.Substring(0, bar), out id)) d[id] = line;
            }
            return d;
        }
        private static void RepushChangedTiles(string oldSig, string newSig)
        {
            try
            {
                var oldMap = SigLines(oldSig);
                var newMap = SigLines(newSig);
                var cfg = StudioStore.Load();
                foreach (var t in cfg.Tiles)
                {
                    if (t == null) continue;
                    string nl, ol;
                    bool hasNew = newMap.TryGetValue(t.Id, out nl);
                    bool hasOld = oldMap.TryGetValue(t.Id, out ol);
                    if (!hasOld || !hasNew || !string.Equals(ol, nl, StringComparison.Ordinal))
                    {
                        string err;
                        try { SlideEngine.RestoreSaved(t.Id, out err); } catch { }
                    }
                }
            }
            catch { }
        }
        private static void RepushAllTiles()
        {
            try
            {
                var cfg = StudioStore.Load();
                foreach (var t in cfg.Tiles)
                {
                    if (t == null) continue;
                    string err;
                    try { SlideEngine.RestoreSaved(t.Id, out err); } catch { }
                }
            }
            catch { }
        }
    }
}
