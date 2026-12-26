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
        private static bool _pending;
        private static string _lastSig = "";


        public static event Action<string> Status;

        private static string SigPath => Path.Combine(StudioStore.DataDir, "pack.sig");

        private static string ReadLastSig()
        {
            try { if (File.Exists(SigPath)) return File.ReadAllText(SigPath); } catch { }
            return "";
        }

        private static void SaveLastSig(string sig)
        {
            try
            {
                Directory.CreateDirectory(StudioStore.DataDir);
                File.WriteAllText(SigPath, sig ?? "");
            }
            catch { }
        }

        public static void Queue()
        {
            lock (_lock)
            {
                if (_running) { _pending = true; return; }
                _running = true;
                _chain = _chain.ContinueWith(_ => RunOnce(), TaskScheduler.Default);
            }
        }

        private static void AppendFileSig(StringBuilder sb, string path)
        {
            sb.Append(path ?? "");
            if (!string.IsNullOrEmpty(path))
            {
                try { sb.Append('@').Append(File.GetLastWriteTimeUtc(path).Ticks); } catch { }
            }
            sb.Append('|');
        }



        private const string FormatTag = "pack:static-default-v2";

        public static string Signature(StudioConfig cfg)
        {
            var sb = new StringBuilder();
            sb.Append(FormatTag).Append('\n');
            var slide = SlideEngine.Load();
            foreach (var t in cfg.Tiles)
            {
                if (t == null) continue;
                sb.Append(t.Id).Append('|')
                  .Append(StudioStore.ShowName(t)).Append('|')
                  .Append(t.Command ?? "").Append('|')
                  .Append(t.Elevate ? '1' : '0').Append('|')
                  .Append(SlideEngine.DynamicOn(slide, t.Id) ? '1' : '0').Append('|');
                foreach (string k in new[] { "large", "wide", "medium", "small" })
                {
                    AppendFileSig(sb, t.ImageOf(k));
                    AppendFileSig(sb, t.StaticImageOf(k));
                }
                sb.Append('\n');
            }
            return sb.ToString();
        }

        private static void Emit(string msg)
        {
            try { Status?.Invoke(msg); } catch { }
        }

        private static void RunOnce()
        {
            int count = 0;
            string msg;
            bool ok;
            bool skipped = false;
            try
            {
                var cfg = StudioStore.Load();
                count = cfg.Tiles.Count;

                if (count == 0)
                {
                    ok = true;
                    skipped = true;
                    msg = "列表是空的，不用打包。";
                }
                else
                {
                    string sig = Signature(cfg);
                    string last = _lastSig.Length > 0 ? _lastSig : ReadLastSig();
                    if (sig == last && TilePusher.IsPackageInstalled(StudioPack.PackageName))
                    {
                        ok = true;
                        skipped = true;
                        msg = "没有变化，跳过重打包" + count + " 块磁贴。";
                    }
                    else
                    {
                        string err;
                        ok = StudioPack.BuildAndInstall(cfg, out err);
                        if (ok) { _lastSig = sig; SaveLastSig(sig); }
                        msg = ok ? "容器包已更新好" + count + " 块磁贴，开始菜单图标会跟着更新。"
                                 : "装包失败：" + err;
                    }
                }
            }
            catch (Exception ex) { ok = false; msg = "装包失败：" + ex.Message; }

            if (ok && !skipped) RepushAllTiles();


            if (!skipped)
            {
                string stamp = DateTime.Now.ToString("HH:mm:ss");
                string msgLine = (ok ? "✔ " : "✘ ") + msg
                               + (ok ? "" : "（磁贴已保存到列表，但未同步到开始菜单）")
                               + "　" + stamp;
                Emit(msgLine);
            }

            lock (_lock)
            {
                _running = false;
                if (_pending)
                {
                    _pending = false;
                    _running = true;
                    _chain = _chain.ContinueWith(__ => RunOnce(), TaskScheduler.Default);
                }
            }
        }

        private static void RepushAllTiles()
        {
            try
            {
                var cfg = StudioStore.Load();
                var sc = SlideEngine.Load();
                foreach (var t in cfg.Tiles)
                {
                    if (t == null) continue;
                    if (!SlideEngine.DynamicOn(sc, t.Id)) continue;
                    string err;
                    try { SlideEngine.RestoreSaved(t.Id, out err); } catch { }
                }
            }
            catch { }
        }
    }
}
