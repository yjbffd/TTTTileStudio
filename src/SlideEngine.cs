using Microsoft.UI.Xaml;
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading.Tasks;

namespace TTTTileStudio
{
    public class GroupRule
    {
        public List<int> TileIds { get; set; } = new List<int>();
    }

    public class PicParam
    {
        public bool Enabled { get; set; } = true;

        public int Step { get; set; } = 1;

        public int Overlay { get; set; } = 0;

        public string Fit { get; set; } = "cover";
    }

    public class TilePicSet
    {
        public List<string> Large { get; set; } = new List<string>();
        public List<string> Wide { get; set; } = new List<string>();
        public List<string> Medium { get; set; } = new List<string>();
        public List<string> Small { get; set; } = new List<string>();

        public Dictionary<string, PicParam> Params { get; set; }
            = new Dictionary<string, PicParam>();

        public List<string> Of(string size)
        {
            switch ((size ?? "").ToLowerInvariant())
            {
                case "large": return Large;
                case "wide": return Wide;
                case "small": return Small;
                default: return Medium;
            }
        }

        public PicParam ParamOf(string size)
        {
            string k = (size ?? "").ToLowerInvariant();
            if (k != "large" && k != "wide" && k != "medium" && k != "small") k = "medium";
            if (Params == null) Params = new Dictionary<string, PicParam>();
            if (!Params.TryGetValue(k, out var p) || p == null)
            {
                p = new PicParam();
                Params[k] = p;
            }
            return p;
        }

        private static List<string> Filled(List<string> list)
        {
            var r = new List<string>();
            if (list == null) return r;
            foreach (string s in list)
                if (!string.IsNullOrWhiteSpace(s)) r.Add(s);
            return r;
        }

        public bool Any
        {
            get
            {
                return Filled(Large).Count > 0 || Filled(Wide).Count > 0
                    || Filled(Medium).Count > 0 || Filled(Small).Count > 0;
            }
        }

        public string Pick(string size, int tick)
        {
            var own = Filled(Of(size));
            var param = ParamOf(size);
            if (param.Enabled && own.Count > 0)
                return own[Mod((tick / Math.Max(1, param.Step)), own.Count)];

            var med = Filled(Medium);
            if (med.Count > 0) return med[Mod(tick, med.Count)];
            var lg = Filled(Large);
            if (lg.Count > 0) return lg[Mod(tick, lg.Count)];
            var wd = Filled(Wide);
            if (wd.Count > 0) return wd[Mod(tick, wd.Count)];
            var sm = Filled(Small);
            if (sm.Count > 0) return sm[Mod(tick, sm.Count)];
            return null;
        }

        private static int Mod(int v, int n)
        {
            if (n <= 0) return 0;
            int r = v % n;
            return r < 0 ? r + n : r;
        }
    }

    public class SlideConfig
    {
        public bool Enabled { get; set; }
        public string Folder { get; set; } = "";
        public Dictionary<string, string> Folders { get; set; }
            = new Dictionary<string, string>();
        public string Mode { get; set; } = "loop";
        public int Interval { get; set; } = 3;
        public string Unit { get; set; } = "sec";
        public List<GroupRule> Groups { get; set; } = new List<GroupRule>();

        public List<string> GroupNames { get; set; } = new List<string>();

        public Dictionary<string, string> TileGroups { get; set; }
            = new Dictionary<string, string>();

        public Dictionary<string, bool> TilePlay { get; set; }
            = new Dictionary<string, bool>();

        public Dictionary<string, bool> TilePush { get; set; }
            = new Dictionary<string, bool>();

        public Dictionary<string, bool> TileDynamic { get; set; }
            = new Dictionary<string, bool>();

        public bool ShowStatus { get; set; } = true;
        public bool OnlyStartMenu { get; set; } = true;

        public Dictionary<string, int> TileInterval { get; set; }
            = new Dictionary<string, int>();

        public Dictionary<string, string> TileMode { get; set; }
            = new Dictionary<string, string>();

        public Dictionary<string, int> GroupInterval { get; set; }
            = new Dictionary<string, int>();

        public Dictionary<string, string> GroupMode { get; set; }
            = new Dictionary<string, string>();

        public Dictionary<string, List<string>> SlideSlots { get; set; }
            = new Dictionary<string, List<string>>();

        public Dictionary<string, bool> QueueMode { get; set; }
            = new Dictionary<string, bool>();

        public string AnimMode { get; set; } = "peek";

        public Dictionary<string, string> TileAnimMode { get; set; }
            = new Dictionary<string, string>();

        public bool PeekAnim { get; set; } = true;

        public int ClearPeekDelayMs { get; set; } = 0;

        public int StartMenuSettleMs { get; set; } = 900;

        public bool WaitPrevDone { get; set; } = true;

        public int PrevDoneGapMs { get; set; } = 300;

        public bool NormalizeImages { get; set; } = false;

        public int AlignCutWiggle { get; set; } = 2;
        public int FlipSettleMs { get; set; } = 2000;
        public bool WaitSlowestFlip { get; set; } = false;
        public int MaxPushParallel { get; set; } = 16;

        public bool ResetOnOpen { get; set; } = true;

        public bool FlipBatchSync { get; set; } = true;

        public int FlipGuardMs { get; set; } = 0;

        public int FlipHealRounds { get; set; } = 2;

        public int FlipHealGapMs { get; set; } = 300;

        public int PeekFrameGapMs { get; set; } = 70;

        public int PeekFrameRepeats { get; set; } = 4;

        public int PeekHealRounds { get; set; } = 4;

        public string PlayMode { get; set; } = "sync";

        public int BeatMs { get; set; } = 0;

        public int BeatSafety { get; set; } = 100;

        public const int BeatFloorMs = 6000;

        public int PeekSettleMs { get; set; } = 2000;

        public int CascadeGapMs { get; set; } = 180;

        public bool PeekKeepQueue { get; set; } = false;

        public bool PeekFixedTag { get; set; } = true;

        public int PeekStepGapMs { get; set; } = 800;

        public bool PeekHealNewTag { get; set; } = false;

        public Dictionary<string, TilePicSet> TilePictures { get; set; }
            = new Dictionary<string, TilePicSet>();

        public TilePicSet PicsOf(int tileId)
        {
            if (TilePictures == null) TilePictures = new Dictionary<string, TilePicSet>();
            string k = "T" + tileId;
            if (!TilePictures.TryGetValue(k, out var set) || set == null)
            {
                set = new TilePicSet();
                TilePictures[k] = set;
            }
            return set;
        }

        public bool HasPics(int tileId)
        {
            if (TilePictures == null) return false;
            return TilePictures.TryGetValue("T" + tileId, out var set) && set != null && set.Any;
        }
    }

    public static class SlideQueue
    {
        public const int MaxSlots = 5;

        private static string ConfigPath => Path.Combine(StudioStore.DataDir, "slides.json");

        public static SlideConfig Load() => SlideEngine.Load();

        public static void Save(SlideConfig c) => SlideEngine.Save(c);

        public static bool IsQueueMode(SlideConfig c, int tileId)
        {
            return c.QueueMode != null && c.QueueMode.TryGetValue("T" + tileId, out bool on) && on;
        }

        public static void SetQueueMode(SlideConfig c, int tileId, bool on)
        {
            if (c.QueueMode == null) c.QueueMode = new Dictionary<string, bool>();
            c.QueueMode["T" + tileId] = on;
        }

        public static List<string> Slots(SlideConfig c, int tileId)
        {
            var empty = new List<string>();
            if (c.SlideSlots == null || !c.SlideSlots.TryGetValue("T" + tileId, out var list)) return empty;
            return list ?? empty;
        }

        public static void SetSlots(SlideConfig c, int tileId, List<string> slots)
        {
            if (c.SlideSlots == null) c.SlideSlots = new Dictionary<string, List<string>>();
            c.SlideSlots["T" + tileId] = slots ?? new List<string>();
        }

        public static async Task<string> PushAsync(int tileId, List<string> slots)
        {
            string aumid = TilePusher.Aumid(StudioPack.PackageName, tileId);
            return await TilePusher.PushQueueAsync(aumid, slots);
        }
    }

    public static class SlideEngine
    {
        private static DispatcherTimer _timer;
        private static System.Threading.Timer _threadTimer;
        private static bool _daemon;
        private static SlideConfig _cfg;
        private static readonly object _engineStateLock = new object();

        private static readonly object _saveLock = new object();
        public static bool IsRunning => _timer != null || _threadTimer != null;
        private static readonly Dictionary<int, List<string>> _perTile = new Dictionary<int, List<string>>();
        private static readonly Dictionary<int, TilePicSet> _pics4 = new Dictionary<int, TilePicSet>();

        private static readonly object _listsLock = new object();

        public static int PlayableCount => _perTile.Count + _pics4.Count;

        private static List<PlayUnit> _units = new List<PlayUnit>();
        private static int _rounds;
        private static int _lastScheduleHour = -1;
        private static bool _lastStartOpen = false;
        private static int _closedTicks;
        private static bool _finishingRound;
        private static int _roundTotalSlots;
        private static int _roundSlotsDone;

        private static DateTime _settleAt = DateTime.MinValue;
        private static List<int> _settleIds;
        private static List<string> _settlePaths;

        private class HealJob
        {
            public List<int> Ids;
            public List<string> Paths;
            public List<TilePicSet> Pics;
            public List<int> Slots;
            public List<string> Olds;
            public string Mode;
            public string FlipTag;
            public string PeekTag;
            public int RoundsLeft;
            public int GapMs;
            public DateTime NextAt;
        }

        private static readonly List<HealJob> _healQueue = new List<HealJob>();
        private static readonly object _healLock = new object();

        private static int _tickBusy;

        private static int _primeBusy;
        private const bool EnableSettleRepush = false;

        private static DateTime _epoch = DateTime.MinValue;

        private static long _slotNo;

        private static string _lastReloadToken;

        private static string _lastPicsSig;

        private static DateTime _beatNextAt = DateTime.MinValue;

        private static int _beatRetry;

        private const int BeatMaxRetry = 3;

        private const int BeatRetryGapMs = 400;
        private static DateTime _lastPushAt = DateTime.MinValue;

        private static DateTime _openSeenAt = DateTime.MinValue;

        private static bool _primedThisOpen;
        private static List<int> _replayIds;
        private static List<string> _replayPaths;
        private static DateTime _replayAt = DateTime.MinValue;


        private static readonly System.Collections.Concurrent.ConcurrentDictionary<int, string> _lastPushed
            = new System.Collections.Concurrent.ConcurrentDictionary<int, string>();
        private static bool AnimatePeek => true;


        private const int SystemTransitionFloorMs = 2000;

        private const int FlipBeatFloorMs = 3500;

        private static bool AnySystemTransition(SlideConfig cfg)
        {
            try
            {
                foreach (var t in StudioStore.Load().Tiles)
                {
                    if (SlideQueue.IsQueueMode(cfg, t.Id)) continue;
                    if (!CanPlay(cfg, t.Id)) continue;
                    string m = ResolveAnimMode(cfg, t.Id);
                    if (m == "flip" || m == "fade") return true;
                }
            }
            catch { }
            return false;
        }

        public static int EffectiveIntervalMs(SlideConfig cfg)
        {
            int ms = GlobalIntervalSec(cfg) * 1000;
            if (ms < FlipBeatFloorMs && AnySystemTransition(cfg))
                ms = cfg.FlipGuardMs > 0 ? cfg.FlipGuardMs : FlipBeatFloorMs;
            return ms;
        }

        public static int EffectiveIntervalSec(SlideConfig cfg)
        {
            return Math.Max(1, EffectiveIntervalMs(cfg) / 1000);
        }

        public static bool IntervalRaisedByTransition(SlideConfig cfg)
        {
            return PlayIntervalMs(cfg) > GlobalIntervalSec(cfg) * 1000;
        }

        private static int AnimDurationMs(SlideConfig cfg)
        {
            if (!AnySystemTransition(cfg)) return 500;
            if (cfg.FlipGuardMs > 0) return cfg.FlipGuardMs;
            return FlipBeatFloorMs;
        }

        public static int PlayIntervalMs(SlideConfig cfg)
        {
            return PlayIntervalMs(cfg, 0);
        }

        public static int PlayIntervalMs(SlideConfig cfg, int tileCount)
        {

            if (cfg.BeatMs > 0) return Math.Max(SlideConfig.BeatFloorMs, Math.Min(60000, cfg.BeatMs));

            if (tileCount > 0)
            {
                int safety = Math.Max(0, Math.Min(100, cfg.BeatSafety));
                double perTile = 150.0 + safety * 2.2;
                long ms = 400 + (long)(tileCount * perTile);
                return (int)Math.Max(800, Math.Min(60000, ms));
            }

            if (cfg.WaitPrevDone)
                return AnimDurationMs(cfg) + Math.Max(0, cfg.PrevDoneGapMs);

            return Math.Max(500, GlobalIntervalSec(cfg) * 1000);
        }

        public static int RealBeatMs(SlideConfig c, int tileCount)
        {
            if (c == null) c = new SlideConfig();
            int userBeat = PlayIntervalMs(c, tileCount);
            int flipPad = Math.Max(0, c.FlipGuardMs);
            return (int)Math.Max(500, Math.Min(60000, (long)userBeat + flipPad));
        }

        public const string ToggleAnimMode = "peek";

        private static string ResolveAnimMode(SlideConfig c, int tileId = 0)
        {
            return "flip";
        }

        public static void SetTileAnimMode(int tileId, string mode)
        {
            string m = (mode ?? ToggleAnimMode).ToLowerInvariant();
            if (m != "flip") m = ToggleAnimMode;
            var c = Load();
            if (c.TileAnimMode == null) c.TileAnimMode = new Dictionary<string, string>();
            c.TileAnimMode["T" + tileId] = m;
            Save(c);
            if (_cfg != null) _cfg.TileAnimMode = c.TileAnimMode;
            RepushCurrentWithNewMode(tileId, m);
        }

        private static void RepushCurrentWithNewMode(int tileId, string mode)
        {
            try
            {
                if (_cfg == null || !_cfg.Enabled) return;
                string aumid = TilePusher.Aumid(StudioPack.PackageName, tileId);
                int slot = 0;
                foreach (var u in _units)
                    if (u.Ids.Contains(tileId)) { slot = (int)Math.Max(0, u.Pushed - 1); break; }
                if (string.IsNullOrWhiteSpace(mode)) mode = ToggleAnimMode;
                if (_pics4.TryGetValue(tileId, out var set4) && set4.Any)
                {
                    TilePusher.PushAnimatedEx(aumid,
                        set4.Pick("large", slot), set4.Pick("wide", slot),
                        set4.Pick("medium", slot), set4.Pick("small", slot),
                        mode, 0, "MODE");
                    return;
                }
                if (!_lastPushed.TryGetValue(tileId, out var pic) || string.IsNullOrWhiteSpace(pic)) return;
                TilePusher.PushAnimated(aumid, pic, mode, 0, "MODE");
            }
            catch { }
        }

        public static string GetTileAnimMode(int tileId)
        {
            try
            {
                var c = Load();
                string m = null;
                if (c.TileAnimMode != null && tileId > 0
                    && c.TileAnimMode.TryGetValue("T" + tileId, out var per)
                    && !string.IsNullOrWhiteSpace(per)) m = per;
                if (string.IsNullOrWhiteSpace(m)) m = ToggleAnimMode;
                m = m.ToLowerInvariant();
                return m == "flip" ? "flip" : ToggleAnimMode;
            }
            catch { return ToggleAnimMode; }
        }

        public static void SetGlobalAnimMode(string mode)
        {
            string m = (mode ?? ToggleAnimMode).ToLowerInvariant();
            if (m != "flip") m = ToggleAnimMode;
            var c = Load();
            if (c.TileAnimMode == null) c.TileAnimMode = new Dictionary<string, string>();
            foreach (var t in StudioStore.Load().Tiles)
                c.TileAnimMode["T" + t.Id] = m;
            Save(c);
            if (_cfg != null) _cfg.TileAnimMode = c.TileAnimMode;
            foreach (var t in StudioStore.Load().Tiles)
                RepushCurrentWithNewMode(t.Id, m);
        }

        private const string EngineOwnerName = "Global\\TTTTileStudio.SlideEngineOwner";
        private static System.Threading.Mutex _engineOwner;

        private static bool TakeEngineOwner()
        {
            try
            {
                if (_engineOwner != null) return true;
                var m = new System.Threading.Mutex(false, EngineOwnerName);
                bool got;
                try { got = m.WaitOne(0); }
                catch (System.Threading.AbandonedMutexException) { got = true; }
                if (!got) { m.Dispose(); return false; }
                _engineOwner = m;
                return true;
            }
            catch { return false; }
        }

        private static void ReleaseEngineOwner()
        {
            try
            {
                if (_engineOwner != null)
                {
                    try { _engineOwner.ReleaseMutex(); } catch { }
                    _engineOwner.Dispose();
                    _engineOwner = null;
                }
            }
            catch { }
        }

        public static bool OtherEngineAlive()
        {
            try
            {

                if (_engineOwner != null) return false;
                using (System.Threading.Mutex.OpenExisting(EngineOwnerName))
                {
                    using (var probe = new System.Threading.Mutex(false, EngineOwnerName))
                    {
                        bool got;
                        try { got = probe.WaitOne(0); }
                        catch (System.Threading.AbandonedMutexException) { got = true; }
                        if (got) { try { probe.ReleaseMutex(); } catch { } return false; }
                        return true;
                    }
                }
            }
            catch { return false; }
        }

        private static bool EnabledOnDisk()
        {
            try
            {
                if (TryLoad(out var c)) return c.Enabled;
            }
            catch { }
            return true;
        }
        private static readonly Random Rnd = new Random();

        private sealed class PlayUnit
        {
            public List<int> Ids = new List<int>();
            public int IntervalMs = 3000;
            public string Mode = "loop";
            public int Cursor;
            public List<int> Deck;
            public long Pushed;
            public bool Done;
        }

        private static void AnchorAll(DateTime now)
        {
            _epoch = now;

            _beatNextAt = now;
            _beatRetry = 0;
            foreach (var u in _units) u.Pushed = 0;
            if (App.DebugLog) App.Log(Tag + "零点对齐 " + now.ToString("HH:mm:ss.fff")
                + "：共 " + _units.Count + " 个单元从同一刻起算，当前第 " + _slotNo + " 拍");
        }

        private static string Tag { get { return _daemon ? "[常驻] " : ""; } }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr FindWindow(string lpClassName, string lpWindowName);

        [DllImport("user32.dll")]
        private static extern bool IsWindowVisible(IntPtr hWnd);

        [DllImport("dwmapi.dll")]
        private static extern int DwmGetWindowAttribute(IntPtr hwnd, int attr,
            out int value, int size);

        private const int DWMWA_CLOAKED = 14;

        private static bool CoreWindowShown(string title)
        {
            try
            {
                IntPtr h = FindWindow("Windows.UI.Core.CoreWindow", title);
                if (h == IntPtr.Zero) return false;
                if (!IsWindowVisible(h)) return false;
                int cloaked = -1;
                try { DwmGetWindowAttribute(h, DWMWA_CLOAKED, out cloaked, 4); } catch { }
                return cloaked == 0;
            }
            catch { return false; }
        }

        private static bool StartMenuOpen()
        {
            return CoreWindowShown("开始")
                || CoreWindowShown("Start")
                || CoreWindowShown("搜索");
        }

        public static string Status { get; private set; } = "未启动";
        public static event Action<string> StatusChanged;

        public static event Action DynamicChanged;

        private static void FireDynamicChanged()
        {
            var h = DynamicChanged;
            if (h != null) { try { h(); } catch { } }
        }

        public static string LastNote { get; private set; } = "";

        public static int ApplySystemState()
        {
            int off = 0;
            try
            {
                foreach (var t in StudioStore.Load().Tiles)
                    if (TileSysState.Of(t.Id) == TileSysState.Sys.Disabled) off++;
            }
            catch { }
            return off;
        }

        public static bool SystemClosed(int tileId)
        {
            return TileSysState.Of(tileId) == TileSysState.Sys.Disabled;
        }

        public static void PurgeTile(int tileId, string uid)
        {
            try
            {
                var c = Load();
                string key = "T" + tileId;
                if (c.Folders != null) c.Folders.Remove(key);
                if (c.TileGroups != null) c.TileGroups.Remove(key);
                if (c.TilePlay != null) c.TilePlay.Remove(key);
                if (c.TilePush != null) c.TilePush.Remove(key);
                if (c.TileDynamic != null) c.TileDynamic.Remove(key);
                if (c.TileMode != null) c.TileMode.Remove(key);
                if (c.QueueMode != null) c.QueueMode.Remove(key);
                if (c.GroupInterval != null) c.GroupInterval.Remove(key);
                if (c.GroupMode != null) c.GroupMode.Remove(key);
                if (c.TilePictures != null) c.TilePictures.Remove(key);
                if (c.SlideSlots != null) c.SlideSlots.Remove(key);
                if (c.TileInterval != null) c.TileInterval.Remove(key);
                if (c.TileAnimMode != null) c.TileAnimMode.Remove(key);
                if (c.Groups != null)
                    foreach (var g in c.Groups)
                        if (g != null && g.TileIds != null) g.TileIds.Remove(tileId);
                Save(c);
            }
            catch { }
            TileContentStore.RemoveForUid(uid);
        }

        private static string ConfigPath => Path.Combine(StudioStore.DataDir, "slides.json");

        public static SlideConfig Load()
        {
            for (int i = 0; i < 2; i++)
            {
                try
                {
                    if (File.Exists(ConfigPath))
                        return JsonSerializer.Deserialize<SlideConfig>(File.ReadAllText(ConfigPath))
                               ?? new SlideConfig();
                }
                catch { System.Threading.Thread.Sleep(30); }
            }
            return new SlideConfig();
        }

        public static void Save(SlideConfig c)
        {
            lock (_saveLock)
            {

                string tmp = ConfigPath + ".tmp";
                try
                {
                    File.WriteAllText(tmp, JsonSerializer.Serialize(c,
                        new JsonSerializerOptions { WriteIndented = true }));
                    File.Move(tmp, ConfigPath, true);
                }
                catch { }
                finally
                {
                    try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
                }
            }
        }

        public static string FolderFor(SlideConfig c, int tileId)
        {
            if (tileId > 0 && c.Folders != null && c.Folders.TryGetValue("T" + tileId, out string f))
                return string.IsNullOrWhiteSpace(f) ? "" : f;
            return c.Folder ?? "";
        }

        public static void SetFolder(SlideConfig c, int tileId, string path)
        {
            if (tileId == 0) { c.Folder = path ?? ""; return; }
            if (c.Folders == null) c.Folders = new Dictionary<string, string>();
            c.Folders["T" + tileId] = path ?? "";
        }

        private static readonly string[] ImgExts = { ".png", ".jpg", ".jpeg", ".bmp", ".gif" };
        private const int MaxImages = 3000;

        public static List<string> ListImages(string folder)
        {
            var list = new List<string>();
            if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) return list;
            WalkImages(folder, list, 0);
            list.Sort(StringComparer.OrdinalIgnoreCase);
            return list;
        }

        private static void WalkImages(string dir, List<string> list, int depth)
        {
            if (depth > 8 || list.Count >= MaxImages) return;
            try
            {
                foreach (string f in Directory.GetFiles(dir))
                {
                    if (list.Count >= MaxImages) return;
                    if (Array.IndexOf(ImgExts, Path.GetExtension(f).ToLowerInvariant()) >= 0) list.Add(f);
                }
                foreach (string d in Directory.GetDirectories(dir))
                {
                    if (list.Count >= MaxImages) return;
                    if (SkipDir(d)) continue;
                    WalkImages(d, list, depth + 1);
                }
            }
            catch { }
        }

        private static bool SkipDir(string dir)
        {
            string n = Path.GetFileName(dir);
            if (string.IsNullOrEmpty(n)) return true;
            if (n.StartsWith("$") || n.StartsWith(".")) return true;
            return n.Equals("System Volume Information", StringComparison.OrdinalIgnoreCase);
        }

        public static bool HasAnyImages(SlideConfig c)
        {
            try
            {
                foreach (int id in TargetIds(c))
                    if (HasImageQuick(FolderFor(c, id), 0)) return true;
            }
            catch { }
            return false;
        }

        public static bool HasPlayableContent()
        {
            try
            {
                var c = Load();
                if (HasAnyImages(c)) return true;
                if (c.TilePictures != null)
                    foreach (var kv in c.TilePictures)
                        if (kv.Value != null && kv.Value.Any) return true;
            }
            catch { }
            return false;
        }

        private static bool HasImageQuick(string dir, int depth)
        {
            if (depth > 8 || string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return false;
            try
            {
                foreach (string f in Directory.GetFiles(dir))
                    if (Array.IndexOf(ImgExts, Path.GetExtension(f).ToLowerInvariant()) >= 0) return true;
                foreach (string d in Directory.GetDirectories(dir))
                {
                    if (SkipDir(d)) continue;
                    if (HasImageQuick(d, depth + 1)) return true;
                }
            }
            catch { }
            return false;
        }

        public static void Start(SlideConfig cfg)
        {
            lock (_engineStateLock)
            {
                StopTimers();
                _cfg = cfg;

                cfg.Enabled = true;
                Save(cfg);


                if (!TakeEngineOwner())
                {
                    RequestReload();
                    Set("常驻进程正在运行，已通知它恢复轮播。");
                    return;
                }

                if (!TilePusher.IsPackageInstalled(StudioPack.PackageName))
                {
                    Set("新容器包还没装：先去主页点一次生成并安装。");
                    return;
                }

                BuildLists(cfg);
                _rounds = 0;
                _lastStartOpen = StartMenuOpen();
                _closedTicks = _lastStartOpen ? 0 : 2;
                _epoch = DateTime.MinValue;
                _lastPushAt = DateTime.MinValue;
                _primedThisOpen = false;
                _lastPushed.Clear();
                if (PlayableCount == 0)
                {
                    Set("没找到图片：所选文件夹含子文件夹里没有 png / jpg / bmp / gif，也没有手动选的图。去幻灯片页选图或换个有图的文件夹。");
                    return;
                }

                int ms = IntervalMs(cfg);
                _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(Math.Max(100, ms)) };
                _timer.Tick += Tick;
                _timer.Start();

                cfg.Enabled = true;
                Save(cfg);
                ApplyPushOptions(cfg);
                if (App.DebugLog) App.Log(Tag + "引擎已启动，Enabled 写回 true");
                if (AnimatePeek) PrimePeekAll(cfg);
                TickOnce(true);
                Set(StartMessage(cfg, PlayableCount));
            }
        }

        public static void StartDaemon(SlideConfig cfg)
        {
            lock (_engineStateLock)
            {
            StopTimers();
            _daemon = true;
            _cfg = cfg;

            if (!TakeEngineOwner())
            {
                BackgroundService.WriteState("idle", "已有另一个进程在跑引擎");
                return;
            }

            if (!TilePusher.IsPackageInstalled(StudioPack.PackageName))
            {
                BackgroundService.WriteState("error", "容器包没装");
                return;
            }

            BuildLists(cfg);
            _finishingRound = false;
            _roundTotalSlots = 0;
            _roundSlotsDone = 0;
            _rounds = 0;
            _lastStartOpen = StartMenuOpen();
            _closedTicks = _lastStartOpen ? 0 : 2;
            _epoch = DateTime.MinValue;
            _lastPushAt = DateTime.MinValue;
            _primedThisOpen = false;
            _lastPushed.Clear();
            if (PlayableCount == 0)
            {
                BackgroundService.WriteState("error", "没找到图片");
                return;
            }

            int ms = IntervalMs(cfg);
            _threadTimer = new System.Threading.Timer(
                _ => { try { TickOnce(false); } catch { } },
                null, ms, ms);

            cfg.Enabled = true;
            Save(cfg);
            ApplyPushOptions(cfg);
            if (AnimatePeek) PrimePeekAll(cfg);
            TickOnce(true);

            if (OtherEngineAlive())
                BackgroundService.WriteState("running", "界面正在轮播，常驻待命");
            else
                BackgroundService.WriteState("running", StartMessage(cfg, PlayableCount));
            }
        }

        private static void ApplyPushOptions(SlideConfig cfg)
        {
            TilePusher.NormalizeImages = cfg.NormalizeImages;
            TilePusher.DisableQueueOnPush = cfg.PeekKeepQueue ? false : true;
            TilePusher.PeekFixedTag = cfg.PeekFixedTag;
        }

        private const int PushParallelism = 16;

        public static void StopDaemon()
        {
            bool wasOwning = _threadTimer != null;
            if (_threadTimer != null)
            {
                _threadTimer.Dispose();
                _threadTimer = null;
            }
            _daemon = false;
            if (wasOwning) ResetToFirstFrame("常驻引擎已停止，磁贴已回到第一张。");
        }

        private static void PrimePeekAll(SlideConfig cfg, Dictionary<int, string> current = null)
        {
            int delay = cfg.ClearPeekDelayMs < 0 ? 0 : cfg.ClearPeekDelayMs;
            var picked = new Dictionary<int, string>();
            if (current != null)
            {
                foreach (var kv in current)
                    if (!string.IsNullOrEmpty(kv.Value)) picked[kv.Key] = kv.Value;
            }
            foreach (int id in TargetIds(cfg))
            {
                if (picked.ContainsKey(id)) continue;
                if (!_perTile.TryGetValue(id, out var files) || files.Count == 0) continue;
                picked[id] = files[0];
            }

            var picked4 = new Dictionary<int, TilePicSet>();
            foreach (var kv in _pics4)
            {
                if (!kv.Value.Any) continue;
                picked4[kv.Key] = kv.Value;
                if (!picked.ContainsKey(kv.Key))
                {
                    string f = kv.Value.Pick("large", 0) ?? kv.Value.Pick("medium", 0);
                    if (!string.IsNullOrEmpty(f)) picked[kv.Key] = f;
                }
            }

            if (picked.Count == 0) return;
            {
                var warm = new List<string>(picked.Values);
                foreach (var kv in picked4)
                    foreach (string size in new[] { "large", "wide", "medium", "small" })
                    {
                        string q = kv.Value.Pick(size, 0);
                        if (!string.IsNullOrWhiteSpace(q)) warm.Add(q);
                    }
                TilePusher.PreStage(warm);
            }
            var opt = new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = PushParallelism };

            System.Threading.Tasks.Parallel.ForEach(picked, opt, kv =>
            {
                string aumid = TilePusher.Aumid(StudioPack.PackageName, kv.Key);
                string err;
                TilePusher.PrimeClear(aumid, delay, out err);
            });

            System.Threading.Tasks.Parallel.ForEach(picked, opt, kv =>
            {
                string aumid = TilePusher.Aumid(StudioPack.PackageName, kv.Key);
                string err;

                string mode = ResolveAnimMode(cfg, kv.Key);
                if (picked4.TryGetValue(kv.Key, out var st))
                {
                    TilePusher.PrimePeekEx(aumid,
                        st.Pick("large", 0), st.Pick("wide", 0), st.Pick("medium", 0), st.Pick("small", 0),
                        out err, mode);
                }
                else
                {
                    TilePusher.PrimePeek(aumid, kv.Value, out err, mode);
                }
            });

            foreach (var kv in picked) _lastPushed[kv.Key] = kv.Value;
        }

        private static void BuildLists(SlideConfig cfg)
        {
          lock (_listsLock)
          {
            _perTile.Clear();
            _pics4.Clear();
            _units = new List<PlayUnit>();

            int playable = 0;
            var tilesSnap = StudioStore.Load().Tiles;
            foreach (var t in tilesSnap)
            {
                if (SlideQueue.IsQueueMode(cfg, t.Id)) continue;
                if (!CanPlay(cfg, t.Id)) continue;
                playable++;
            }
            int commonMs = PlayIntervalMs(cfg, playable);

            foreach (var t in tilesSnap)
            {
                if (SlideQueue.IsQueueMode(cfg, t.Id)) continue;
                if (!CanPlay(cfg, t.Id)) continue;

                if (cfg.HasPics(t.Id))
                {
                    var set = cfg.PicsOf(t.Id);
                    _pics4[t.Id] = set;
                    var u4 = new PlayUnit { Mode = "loop", IntervalMs = commonMs };
                    u4.Ids.Add(t.Id);
                    _units.Add(u4);
                    continue;
                }

                var files = ListImages(FolderFor(cfg, t.Id));
                if (files.Count == 0) continue;
                _perTile[t.Id] = files;

                var u = new PlayUnit { Mode = "loop", IntervalMs = commonMs };
                u.Ids.Add(t.Id);
                _units.Add(u);
            }
            int maxSlots = 0;
            foreach (var kv in _perTile) if (kv.Value.Count > maxSlots) maxSlots = kv.Value.Count;
            foreach (var kv in _pics4)
                foreach (var list in new[] { kv.Value.Large, kv.Value.Wide, kv.Value.Medium, kv.Value.Small })
                    if (list != null && list.Count > maxSlots) maxSlots = list.Count;
            _roundTotalSlots = maxSlots;
          }
        }

        public static int GlobalIntervalSec(SlideConfig c)
        {
            try
            {
                var tiles = StudioStore.Load().Tiles;
                foreach (var t in tiles)
                {
                    if (c.TileInterval != null
                        && c.TileInterval.TryGetValue("T" + t.Id, out int v) && v > 0)
                        return Math.Max(1, Math.Min(3600, v));
                }
            }
            catch { }
            return Math.Max(1, Math.Min(3600, c.Interval));
        }

        public static int TileIntervalSec(SlideConfig c, int id)
        {
            return GlobalIntervalSec(c);
        }

        public static void SetTileInterval(SlideConfig c, int id, int sec)
        {
            int v = Math.Max(1, Math.Min(3600, sec));
            if (c.TileInterval == null) c.TileInterval = new Dictionary<string, int>();
            c.TileInterval.Clear();
            try
            {
                foreach (var t in StudioStore.Load().Tiles) c.TileInterval["T" + t.Id] = v;
            }
            catch { }
            if (id > 0) c.TileInterval["T" + id] = v;
            c.Interval = v;
            c.Unit = "sec";
        }

        public static bool DynamicOn(SlideConfig c, int tileId)
        {
            string key = "T" + tileId;
            if (c.TileDynamic != null && c.TileDynamic.TryGetValue(key, out bool on)) return on;
            if (c.TilePlay != null && c.TilePlay.TryGetValue(key, out bool p)) return p;
            return true;
        }

        public static bool PushOn(SlideConfig c, int tileId)
        {
            string key = "T" + tileId;
            if (c.TilePush != null && c.TilePush.TryGetValue(key, out bool on)) return on;
            return DynamicOn(c, tileId);
        }

        public static bool PlayOn(SlideConfig c, int tileId)
        {
            return PushOn(c, tileId);
        }

        private static bool CanPlay(SlideConfig c, int tileId)
        {
            return PushOn(c, tileId) && DynamicOn(c, tileId);
        }

        private static void PutPushFlag(SlideConfig c, int tileId, bool on)
        {
            if (c.TilePush == null) c.TilePush = new Dictionary<string, bool>();
            if (c.TilePlay == null) c.TilePlay = new Dictionary<string, bool>();
            c.TilePush["T" + tileId] = on;
            c.TilePlay["T" + tileId] = on;
        }

        private static void PutDynamicFlag(SlideConfig c, int tileId, bool on)
        {
            if (c.TileDynamic == null) c.TileDynamic = new Dictionary<string, bool>();
            c.TileDynamic["T" + tileId] = on;
        }

        public static void SetPush(int tileId, bool on)
        {
            var c = Load();
            PutPushFlag(c, tileId, on);
            Save(c);
            RefreshRuntime();
            FireDynamicChanged();
        }

        public static void SetPushAll(bool on)
        {
            var c = Load();
            foreach (var t in StudioStore.Load().Tiles) PutPushFlag(c, t.Id, on);
            Save(c);
            RefreshRuntime();
            FireDynamicChanged();
        }

        public static void SetDynamic(int tileId, bool on)
        {
            var c = Load();
            PutDynamicFlag(c, tileId, on);

            if (on) PutPushFlag(c, tileId, true);
            Save(c);

            string err;
            LastNote = "";
            if (on)
            {

                if (TileSysState.Of(tileId) == TileSysState.Sys.Disabled)
                {
                    LastNote = TileSysState.TryEnable(tileId)
                        ? "系统里这块磁贴的动态磁贴之前被关掉了，已经自动帮你打开。"
                        : "系统里这块磁贴的动态磁贴被关掉了，自动恢复失败通知数据库被占用。"
                          + "请在磁贴管理点一次生成并安装重装容器包。";
                }

                RestoreTile(tileId, c, out err);
            }
            else MakeStatic(tileId, out err);

            RefreshRuntime();
            FireDynamicChanged();
        }

        private static void RestoreTile(int tileId, SlideConfig c, out string error)
        {
            error = null;
            if (SlideQueue.IsQueueMode(c, tileId))
            {
                var slots = new List<string>();
                foreach (var p in SlideQueue.Slots(c, tileId))
                    if (!string.IsNullOrWhiteSpace(p) && File.Exists(p)) slots.Add(p);
                if (slots.Count > 0)
                {
                    _ = SlideQueue.PushAsync(tileId, slots);
                    return;
                }
            }

            string aumid = TilePusher.Aumid(StudioPack.PackageName, tileId);
            int delay = c != null && c.ClearPeekDelayMs > 0 ? c.ClearPeekDelayMs : 0;

            string mode = GetTileAnimMode(tileId);

            var content = TileContentStore.Load(tileId);
            if (!string.IsNullOrWhiteSpace(content.Xml) && StagedImagesAlive(content.Xml))
            {
                string img = FirstImageInXml(content.Xml);
                if (!string.IsNullOrWhiteSpace(img))
                {
                    string err2 = TilePusher.PushAnimated(aumid, img, mode, delay, "TOGGLE");
                    if (err2 == null)
                    {
                        content.Pushed = true;
                        content.PushedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
                        TileContentStore.Save(tileId, content);
                        _lastPushed[tileId] = img;
                        return;
                    }
                    error = err2;
                }
            }

            var t = StudioStore.Load().Find(tileId);
            string pic = t == null ? "" : UserPic(t.Large);
            if (string.IsNullOrEmpty(pic) && t != null) pic = UserPic(t.Medium);
            if (string.IsNullOrEmpty(pic) && t != null) pic = UserPic(t.Wide);
            if (!string.IsNullOrEmpty(pic))
            {
                string err3 = TilePusher.PushAnimated(aumid, pic, mode, delay, "TOGGLE");
                if (err3 == null) { _lastPushed[tileId] = pic; return; }
                error = err3;
            }
            RestoreSaved(tileId, out error);
        }

        private static string FirstImageInXml(string xml)
        {
            try
            {
                var m = System.Text.RegularExpressions.Regex.Match(
                    xml, @"src=""([^""]+)""",
                    System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                if (m.Success) return m.Groups[1].Value;
            }
            catch { }
            return "";
        }

        public static void SetDynamicAll(bool on)
        {
            var c = Load();
            var tiles = StudioStore.Load().Tiles;
            foreach (var t in tiles)
            {
                PutDynamicFlag(c, t.Id, on);
                if (on) PutPushFlag(c, t.Id, true);
            }
            Save(c);

            LastNote = "";
            int blocked = 0, fixedOk = 0;

            foreach (var t in tiles)
            {
                if (!on) continue;
                if (TileSysState.Of(t.Id) != TileSysState.Sys.Disabled) continue;
                if (TileSysState.TryEnable(t.Id)) fixedOk++;
                else blocked++;
            }

            var opt = new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = 8 };
            System.Threading.Tasks.Parallel.ForEach(tiles, opt, t =>
            {
                string e;
                if (on) RestoreTile(t.Id, c, out e);
                else MakeStatic(t.Id, out e);
            });

            if (on)
            {
                if (blocked > 0)
                    LastNote = "有 " + blocked + " 块在系统里被关掉了、自动恢复也失败了通知数据库被占用。"
                             + "请点一次生成并安装重装容器包。";
                else if (fixedOk > 0)
                    LastNote = "其中 " + fixedOk + " 块之前被系统关掉了，已经自动帮你打开。";
            }
            RefreshRuntime();
            FireDynamicChanged();
        }

        private static void MakeStatic(int tileId, out string error)
        {
            error = null;
            TilePusher.Clear(TilePusher.Aumid(StudioPack.PackageName, tileId), out error);

            var t = StudioStore.Load().Find(tileId);
            if (t != null) StaticTiles.WriteForTile(tileId, t, out error);

            var content = TileContentStore.Load(tileId);
            if (content.Pushed || !string.IsNullOrEmpty(content.PushedAt))
            {
                content.Pushed = false;
                content.PushedAt = "";
                TileContentStore.Save(tileId, content);
            }
        }

        public static bool RestoreSaved(int tileId, out string error)
        {
            error = null;
            var content = TileContentStore.Load(tileId);
            if (!string.IsNullOrWhiteSpace(content.Xml) && StagedImagesAlive(content.Xml))
            {
                string aumid = TilePusher.Aumid(StudioPack.PackageName, tileId);
                if (TilePusher.PushRaw(aumid, content.Xml, out error))
                {
                    content.Pushed = true;
                    content.PushedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
                    TileContentStore.Save(tileId, content);
                    return true;
                }
            }
            return RestoreOriginal(tileId, out error);
        }

        private static bool StagedImagesAlive(string xml)
        {
            try
            {
                string localState = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "Packages", StudioPack.PackageName + "_" + TilePusher.CertHash, "LocalState");
                foreach (System.Text.RegularExpressions.Match m in
                    System.Text.RegularExpressions.Regex.Matches(
                        xml, @"ms-appdata:///local/([A-Za-z0-9_.-]+\.(?:png|jpg|jpeg|bmp|gif|webp))",
                        System.Text.RegularExpressions.RegexOptions.IgnoreCase))
                {
                    if (!File.Exists(Path.Combine(localState, m.Groups[1].Value))) return false;
                }
                return true;
            }
            catch { return true; }
        }

        public static void SetPlay(int tileId, bool on)
        {
            SetPush(tileId, on);
        }

        public static void SetPlayAll(bool on)
        {
            SetPushAll(on);
        }

        private static string UserPic(string p)
        {
            if (string.IsNullOrEmpty(p) || !File.Exists(p)) return "";
            if (Placeholder.IsFile(p)) return "";
            return p;
        }

        public static bool RestoreOriginal(int tileId, out string error)
        {
            error = null;
            var cfg = StudioStore.Load();
            var t = cfg.Find(tileId);
            if (t == null) { error = "没有这块磁贴"; return false; }

            string se;
            StaticTiles.WriteForTile(tileId, t, out se);

            string aumid = TilePusher.Aumid(StudioPack.PackageName, tileId);
            string l = UserPic(t.Large), w = UserPic(t.Wide),
                   m = UserPic(t.Medium), s = UserPic(t.Small);

            if (l == "" && w == "" && m == "" && s == "")
                return TilePusher.Clear(aumid, out error);

            return TilePusher.Push(aumid, l, w, m, s, "", out error);
        }

        public static void TurnOff(int tileId)
        {
            SetDynamic(tileId, false);
        }

        public static void TurnOn(int tileId)
        {
            SetDynamic(tileId, true);
        }

        public static void TurnOffAll()
        {
            SetDynamicAll(false);
        }

        public static void TurnOnAll()
        {
            SetDynamicAll(true);
        }

        public static void RefreshRuntime()
        {
            try
            {
                var c = Load();

                if (!IsRunning) { _cfg = c; return; }
                _cfg = c;
                BuildLists(_cfg);
                AnchorAll(DateTime.Now);
            }
            catch { }
        }

        public static void Reload()
        {
            var tiles = StudioStore.Load().Tiles;
            int cleared = 0;
            foreach (var t in tiles)
            {
                string err;
                if (TilePusher.Clear(TilePusher.Aumid(StudioPack.PackageName, t.Id), out err)) cleared++;
            }

            lock (_engineStateLock)
            {
                _lastPushed.Clear();
                ClearHealQueue();
                if (_units != null)
                    foreach (var u in _units) { u.Cursor = 0; u.Pushed = 0; }
                _slotNo = 0;
            }

            try
            {
                var cfg = Load();
                cfg.Enabled = true;
                Save(cfg);
            }
            catch { }
            try { RequestReload(); } catch { }
            if (!IsRunning) Start(Load());

            Set("已清干净 " + cleared + "/" + tiles.Count + " 块磁贴并重新开播。");
        }

        public static void RequestReload()
        {
            try
            {
                string path = Path.Combine(StudioStore.DataDir, "reload.cmd");
                File.WriteAllText(path, DateTime.UtcNow.Ticks.ToString(),
                    new System.Text.UTF8Encoding(false));
            }
            catch { }
        }

        private static void StopTimers()
        {
            if (_timer != null)
            {
                try { _timer.Stop(); _timer.Tick -= Tick; } catch { }
                _timer = null;
            }
            if (_threadTimer != null)
            {
                try { _threadTimer.Dispose(); } catch { }
                _threadTimer = null;
            }
            ReleaseEngineOwner();
            _settleIds = null; _settlePaths = null;
            ClearHealQueue();
        }

        public static void Stop()
        {
            lock (_engineStateLock)
            {
                StopTimers();

                if (!_daemon)
                {
                    if (TryLoad(out var cur))
                    {
                        if (cur.Enabled) { cur.Enabled = false; Save(cur); }
                    }
                    else if (_cfg != null && _cfg.Enabled)
                    {
                        _cfg.Enabled = false;
                        Save(_cfg);
                    }
                    if (_cfg != null) _cfg.Enabled = false;
                }
                Set("已停止。");
            }
            ResetToFirstFrame("已停止，磁贴已回到第一张。");
        }

        public static void ResetToFirstFrame(string note = null)
        {
            try
            {
                var cfg = Load();
                var ids = new List<int>();
                var paths = new List<string>();
                foreach (var t in StudioStore.Load().Tiles)
                {
                    if (!CanPlay(cfg, t.Id)) continue;
                    string p = FirstImageFor(cfg, t.Id);
                    if (string.IsNullOrWhiteSpace(p)) continue;
                    ids.Add(t.Id);
                    paths.Add(p);
                }
                if (ids.Count == 0) return;

                var opt = new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = PushParallelism };
                System.Threading.Tasks.Parallel.For(0, ids.Count, opt, i =>
                {
                    string aumid = TilePusher.Aumid(StudioPack.PackageName, ids[i]);
                    string p = paths[i];
                    TilePusher.PushReplace(aumid, p, p, p, p, "", out _);
                });
                App.Log(Tag + "死亡机制：已把 " + ids.Count + " 块推回第一张");
                if (!string.IsNullOrEmpty(note)) Set(note);
            }
            catch { }
        }

        private static string FirstImageFor(SlideConfig c, int tileId)
        {
            if (c.HasPics(tileId))
            {
                var set = c.PicsOf(tileId);
                return set.Pick("large", 0) ?? set.Pick("medium", 0);
            }
            var files = ListImages(FolderFor(c, tileId));
            return files.Count > 0 ? files[0] : null;
        }

        private static bool TryLoad(out SlideConfig c)
        {
            c = null;
            for (int i = 0; i < 2; i++)
            {
                try
                {
                    if (!File.Exists(ConfigPath)) return false;
                    c = JsonSerializer.Deserialize<SlideConfig>(File.ReadAllText(ConfigPath));
                    return c != null;
                }
                catch { System.Threading.Thread.Sleep(30); }
            }
            return false;
        }

        public static void Next()
        {
            if (_cfg == null || PlayableCount == 0)
            {
                var c = Load();
                if (string.IsNullOrEmpty(c.Folder) && (c.Folders == null || c.Folders.Count == 0)
                    && (c.TilePictures == null || c.TilePictures.Count == 0))
                { Set("先选图或选文件夹再点开始。"); return; }
                _cfg = c;
                BuildLists(c);
                _rounds = 0;
            }
            TickOnce(true);
        }

        private static void Tick(object sender, object e) { TickOnce(false); }

        private static void TickOnce(bool force)
        {

            if (System.Threading.Volatile.Read(ref _primeBusy) != 0)
            {
                if (!force) return;
                DateTime until = DateTime.UtcNow.AddMilliseconds(3000);
                while (DateTime.UtcNow < until && System.Threading.Volatile.Read(ref _primeBusy) != 0)
                    System.Threading.Thread.Sleep(25);
            }
            if (!EnterTick(force)) return;
            try
            {
                PumpHealQueue();
                TickOnceCore(force);
            }
            finally { System.Threading.Volatile.Write(ref _tickBusy, 0); }
        }

        private static bool EnterTick(bool force)
        {
            if (System.Threading.Interlocked.CompareExchange(ref _tickBusy, 1, 0) == 0) return true;
            if (!force) return false;
            DateTime until = DateTime.UtcNow.AddMilliseconds(1500);
            while (DateTime.UtcNow < until)
            {
                System.Threading.Thread.Sleep(20);
                if (System.Threading.Interlocked.CompareExchange(ref _tickBusy, 1, 0) == 0) return true;
            }
            return false;
        }

        private static void PumpHealQueue()
        {
            List<HealJob> due = null;
            DateTime now = DateTime.Now;
            lock (_healLock)
            {
                for (int i = _healQueue.Count - 1; i >= 0; i--)
                {
                    if (_healQueue[i].NextAt > now) continue;
                    if (due == null) due = new List<HealJob>();
                    due.Add(_healQueue[i]);
                    _healQueue[i].RoundsLeft--;

                    _healQueue.RemoveAt(i);
                }
            }
            if (due == null) return;

            foreach (var job in due)
            {


                var opt = new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = PushParallelism };
                int n = job.Ids.Count;
                string fixTag = job.Mode == "flip" ? job.FlipTag : null;
                System.Threading.Tasks.Parallel.For(0, n, opt, j =>
                {
                    string p = job.Paths[j];
                    string pl = p, pw = p, pm = p, ps = p;
                    if (job.Pics[j] != null)
                    {
                        var st = job.Pics[j]; int k = job.Slots[j];
                        pl = st.Pick("large", k); pw = st.Pick("wide", k);
                        pm = st.Pick("medium", k); ps = st.Pick("small", k);
                    }
                    TilePusher.PushSilentFix(
                        TilePusher.Aumid(StudioPack.PackageName, job.Ids[j]),
                        pl, pw, pm, ps, fixTag, out _);
                });
                PlaybackLog.Write("flip_heal", "tiles", job.Ids.Count, "left", job.RoundsLeft, "tag", fixTag ?? "(new)");

                job.NextAt = DateTime.Now.AddMilliseconds(Math.Max(200, job.GapMs));
                lock (_healLock) { if (job.RoundsLeft > 0) _healQueue.Add(job); }
            }
        }

        private static void EnqueueHeal(string mode, List<int> ids, List<string> paths,
                                        List<TilePicSet> pics, List<int> slots, int rounds, int gapMs,
                                        string flipTag = null, string peekTag = null,
                                        List<string> olds = null)
        {
            if (rounds <= 0 || ids == null || ids.Count == 0) return;
            var job = new HealJob
            {
                Ids = ids, Paths = paths, Pics = pics, Slots = slots, Olds = olds,
                Mode = mode, FlipTag = flipTag, PeekTag = peekTag,
                RoundsLeft = rounds, GapMs = gapMs,
                NextAt = DateTime.Now.AddMilliseconds(Math.Max(200, gapMs))
            };
            lock (_healLock) { _healQueue.Add(job); }
        }

        private static void ClearHealQueue()
        {
            lock (_healLock) { _healQueue.Clear(); }
        }

        private static void TickOnceCore(bool force)
        {
            if (_cfg == null || _units.Count == 0) return;

            if (_daemon)
            {
                if (OtherEngineAlive()) return;
                if (!EnabledOnDisk()) return;
            }

            try
            {
                var disk = Load();
                _cfg.AnimMode = disk.AnimMode;
                _cfg.PeekAnim = disk.PeekAnim;
                _cfg.ClearPeekDelayMs = disk.ClearPeekDelayMs;
                _cfg.StartMenuSettleMs = disk.StartMenuSettleMs;
                _cfg.TileAnimMode = disk.TileAnimMode;
                _cfg.ResetOnOpen = disk.ResetOnOpen;
                _cfg.WaitPrevDone = disk.WaitPrevDone;
                _cfg.PrevDoneGapMs = disk.PrevDoneGapMs;
                _cfg.FlipBatchSync = disk.FlipBatchSync;
                _cfg.FlipGuardMs = disk.FlipGuardMs;
                _cfg.FlipHealRounds = disk.FlipHealRounds;
                _cfg.FlipHealGapMs = disk.FlipHealGapMs;
                _cfg.PeekFrameGapMs = disk.PeekFrameGapMs;
                _cfg.PeekFrameRepeats = disk.PeekFrameRepeats;
                _cfg.PeekHealRounds = disk.PeekHealRounds;

                string picsSig = System.Text.Json.JsonSerializer.Serialize(
                    disk.TilePictures ?? new Dictionary<string, TilePicSet>());
                if (picsSig != _lastPicsSig)
                {
                    _lastPicsSig = picsSig;
                    _cfg.TilePictures = disk.TilePictures;
                    BuildLists(_cfg);
                }

                _cfg.PlayMode = disk.PlayMode;

                if (_cfg.BeatMs != disk.BeatMs || _cfg.BeatSafety != disk.BeatSafety)
                {
                    _cfg.BeatMs = disk.BeatMs;
                    _cfg.BeatSafety = disk.BeatSafety;
                    int newMs = PlayIntervalMs(_cfg, _units != null ? _units.Count : 0);
                    if (_units != null) foreach (var u in _units) u.IntervalMs = newMs;
                    App.Log(Tag + "节拍热更新：" + newMs + "msBeatMs=" + _cfg.BeatMs
                        + " BeatSafety=" + _cfg.BeatSafety + " 块数=" + (_units != null ? _units.Count : 0) + "");
                }

                _cfg.PeekSettleMs = disk.PeekSettleMs;
                _cfg.PeekHealNewTag = disk.PeekHealNewTag;
                if (_cfg.PeekKeepQueue != disk.PeekKeepQueue)
                {
                    _cfg.PeekKeepQueue = disk.PeekKeepQueue;
                    TilePusher.DisableQueueOnPush = !disk.PeekKeepQueue;
                    App.Log(Tag + "peek 队列策略切换：KeepQueue=" + disk.PeekKeepQueue);
                }
                if (_cfg.PeekFixedTag != disk.PeekFixedTag)
                {
                    _cfg.PeekFixedTag = disk.PeekFixedTag;
                }
                if (_cfg.PeekStepGapMs != disk.PeekStepGapMs)
                {
                    _cfg.PeekStepGapMs = disk.PeekStepGapMs;
                    TilePusher.PeekFixedTag = disk.PeekFixedTag;
                    App.Log(Tag + "Tag 策略切换：FixedTag=" + disk.PeekFixedTag);
                }
                if (_cfg.NormalizeImages != disk.NormalizeImages)
                {
                    _cfg.NormalizeImages = disk.NormalizeImages;
                    TilePusher.NormalizeImages = disk.NormalizeImages;
                }


                try
                {
                    string rp = Path.Combine(StudioStore.DataDir, "reload.cmd");
                    if (File.Exists(rp))
                    {
                        string token = File.ReadAllText(rp).Trim();
                        if (!string.IsNullOrEmpty(token) && token != _lastReloadToken)
                        {
                            _lastReloadToken = token;
                            BuildLists(_cfg);
                            AnchorAll(DateTime.Now);
                            _slotNo = 0;
                            foreach (var u in _units) { u.Cursor = 0; u.Pushed = 0; }
                            _lastPushed.Clear();
                            ClearHealQueue();
                            App.Log(Tag + "收到重建令牌 " + token + "：按新编排重建PlayMode="
                                + _cfg.PlayMode + " AnimMode=" + _cfg.AnimMode + "");
                            PlaybackLog.Write("reload", "token", token,
                                "playMode", _cfg.PlayMode ?? "sync", "anim", _cfg.AnimMode ?? "peek",
                                "slot", _slotNo, "tiles", _units != null ? _units.Count : 0);
                        }
                    }
                }
                catch { }
            }
            catch { }

            var now = DateTime.Now;
            bool anchoredNow = false;

            if (force) { AnchorAll(now); anchoredNow = true; }

            if (_settleIds != null && _settleIds.Count > 0 && now >= _settleAt)
            {
                var sids = _settleIds; var spaths = _settlePaths;
                _settleIds = null; _settlePaths = null; _settleAt = DateTime.MinValue;
                var opt0 = new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = PushParallelism };
                System.Threading.Tasks.Parallel.For(0, sids.Count, opt0, i =>
                {
                    string aumid = TilePusher.Aumid(StudioPack.PackageName, sids[i]);
                    string e2;
                    string p = spaths[i];
                    TilePusher.PushReplace(aumid, p, p, p, p, "", out e2);
                });
                if (App.DebugLog) App.Log(Tag + "补推同一张 " + sids.Count + " 块让首遍慢的那块跟上");
            }

            if (_replayAt != DateTime.MinValue && now >= _replayAt)
            {
                var rIds = _replayIds; var rPaths = _replayPaths;
                _replayIds = null; _replayPaths = null; _replayAt = DateTime.MinValue;
                if (rIds != null && rIds.Count > 0 && StartMenuOpen())
                {
                    var pairs = new List<TilePusher.PeekPair>(rIds.Count);
                    for (int i = 0; i < rIds.Count; i++)
                    {
                        string old;
                        if (!_lastPushed.TryGetValue(rIds[i], out old) || string.IsNullOrWhiteSpace(old)) old = rPaths[i];
                        pairs.Add(new TilePusher.PeekPair
                        {
                            Aumid = TilePusher.Aumid(StudioPack.PackageName, rIds[i]),
                            OldImage = old, NewImage = rPaths[i], TileId = rIds[i],
                            Mode = "flip"
                        });
                    }
                    int rgap = _cfg.PeekFrameGapMs < 60 ? 60 : _cfg.PeekFrameGapMs;
                    int rreps = _cfg.PeekFrameRepeats < 1 ? 1 : _cfg.PeekFrameRepeats;
                    TilePusher.PushPeekPairBatch(pairs, rgap, rreps);
                    PlaybackLog.Write("replay_anim", "tiles", rIds.Count, "reps", rreps, "gap", rgap);
                }
            }

            if (_cfg.Mode == "schedule" && !force)
            {
                int hour = DateTime.Now.Hour;
                if (_lastScheduleHour == hour) return;
                _lastScheduleHour = hour;
            }

            if (_cfg.Mode == "startmenu" && !force)
            {
                bool open = StartMenuOpen();
                bool wasOpen = _lastStartOpen;
                _lastStartOpen = open;
                if (!open || wasOpen) return;
                AnchorAll(now);
            }




            bool closePush = false;
            if (_cfg.OnlyStartMenu && _cfg.Mode != "startmenu" && !force)
            {
                bool open = StartMenuOpen();

                if (AnimatePeek)
                {
                    if (!open)
                    {
                        bool wasOpen = _lastStartOpen;
                        _lastStartOpen = false;
                        _closedTicks++;
                        if (_slotNo < _roundTotalSlots && !_finishingRound)
                        {
                            _finishingRound = true;
                            _roundSlotsDone = (int)_slotNo;
                            _beatNextAt = DateTime.Now.AddMilliseconds(Math.Max(500, RealBeatMs(_cfg, _units.Count)));
                        }
                        if (!_finishingRound)
                        {
                            _openSeenAt = DateTime.MinValue;
                            _epoch = DateTime.MinValue;
                            _replayIds = null; _replayPaths = null; _replayAt = DateTime.MinValue;
                            if (wasOpen && _cfg.ResetOnOpen && !_primedThisOpen)
                            {
                                _primedThisOpen = true;
                                System.Threading.Interlocked.Exchange(ref _primeBusy, 1);
                                System.Threading.Tasks.Task.Run(() =>
                                {
                                    try
                                    {
                                        var keep = new Dictionary<int, string>();
                                        foreach (var kv in _lastPushed)
                                            if (!string.IsNullOrWhiteSpace(kv.Value)) keep[kv.Key] = kv.Value;
                                        PrimePeekAll(_cfg, keep);
                                    }
                                    catch (Exception ex) { App.CrashLog("关菜单清队列失败：" + ex.Message); }
                                    finally { System.Threading.Volatile.Write(ref _primeBusy, 0); }
                                });
                            }
                            return;
                        }
                        _openSeenAt = DateTime.MinValue;
                    }
                    else
                    {
                        _closedTicks = 0;
                        bool rising = !_lastStartOpen;
                        _lastStartOpen = true;
                        if (_finishingRound) _finishingRound = false;
                        if (rising)
                        {
                            _openSeenAt = now;
                            _epoch = DateTime.MinValue;
                            _primedThisOpen = false;
                            foreach (var u in _units) u.Pushed = 0;
                        }
                    }

                    if (_openSeenAt == DateTime.MinValue) _openSeenAt = now.AddMilliseconds(-1000);
                    double since = (now - _openSeenAt).TotalMilliseconds;
                    int settle = _cfg.StartMenuSettleMs < 0 ? 0 : _cfg.StartMenuSettleMs;
                    if (!open && _finishingRound)
                    {
                        // 后台收尾：跳过菜单等待，直接按节拍把剩下的图推完
                    }
                    else if (!_lastStartOpen || since < settle) return;





                }
                else
                {
                    if (open)
                    {
                        _closedTicks = 0;
                        _lastStartOpen = true;
                        return;
                    }
                    _closedTicks++;
                    if (_closedTicks == 2)
                    {
                        _lastStartOpen = false;
                        closePush = true;
                    }
                    if (!closePush) return;
                }
            }
            if (closePush)
            {
                AnchorAll(now);
                anchoredNow = true;
                if (App.DebugLog) App.Log(Tag + "菜单已关，先推下一张下次打开整片重绘，必然同步");
            }

            if (_epoch == DateTime.MinValue)
            {

                AnchorAll(now);
                anchoredNow = true;
            }

            var pushIds = new List<int>();
            var pushPaths = new List<string>();
            var pushPics = new List<TilePicSet>();
            var pushSlots = new List<int>();
            var pushUnits = new List<PlayUnit>();



            string playMode = string.IsNullOrWhiteSpace(_cfg.PlayMode) ? "sync" : _cfg.PlayMode;

            var ordered = new List<PlayUnit>(_units);
            ordered.Sort((a, b) =>
            {
                int ia = a.Ids.Count > 0 ? a.Ids[0] : int.MaxValue;
                int ib = b.Ids.Count > 0 ? b.Ids[0] : int.MaxValue;
                return ia.CompareTo(ib);
            });

            if (now < _beatNextAt)
            {
                if (_finishingRound && _roundSlotsDone >= _roundTotalSlots)
                {
                    _finishingRound = false;
                    Stop();
                    Set("本轮剩余图片已在后台推完。");
                }
                return;
            }
            lock (_healLock)
            {
                if (_healQueue.Count > 0)
                {
                    if (_finishingRound && _roundSlotsDone >= _roundTotalSlots)
                    {
                        _finishingRound = false;
                        Stop();
                        Set("本轮剩余图片已在后台推完。");
                    }
                    return;
                }
            }

            foreach (var u in ordered)
            {
                if (u.Done) continue;

                int idx = (int)_slotNo;
                if (playMode == "rotate")
                {


                    foreach (int id in u.Ids)
                    {
                        if (_pics4.TryGetValue(id, out var set4r) && set4r.Any)
                        {
                            pushIds.Add(id); pushPics.Add(set4r); pushSlots.Add(idx);
                            pushPaths.Add(set4r.Pick("large", idx) ?? set4r.Pick("medium", idx));
                            continue;
                        }
                        if (!_perTile.TryGetValue(id, out var fr) || fr.Count == 0) continue;
                        pushIds.Add(id); pushPics.Add(null); pushSlots.Add(idx);
                        pushPaths.Add(fr[Mod(idx, fr.Count)]);
                    }
                }
                else
                {
                    foreach (int id in u.Ids)
                    {
                        if (_pics4.TryGetValue(id, out var set4) && set4.Any)
                        {
                            pushIds.Add(id); pushPics.Add(set4); pushSlots.Add(idx);
                            pushPaths.Add(set4.Pick("large", idx) ?? set4.Pick("medium", idx));
                            continue;
                        }
                        if (!_perTile.TryGetValue(id, out var files) || files.Count == 0) continue;
                        pushIds.Add(id); pushPics.Add(null); pushSlots.Add(idx);
                        pushPaths.Add(files[Mod(idx, files.Count)]);
                    }
                }
                AdvanceCursor(u);
                pushUnits.Add(u);
                if (u.Mode == "once") u.Done = true;
            }

            if (pushIds.Count == 0) return;

            {
                var idx = new List<int>();
                for (int i = 0; i < pushIds.Count; i++) idx.Add(i);
                idx.Sort((a, b) => pushIds[a].CompareTo(pushIds[b]));
                var nIds = new List<int>(); var nPaths = new List<string>();
                var nPics = new List<TilePicSet>(); var nSlots = new List<int>();
                foreach (int i in idx)
                {
                    nIds.Add(pushIds[i]); nPaths.Add(pushPaths[i]); nPics.Add(pushPics[i]); nSlots.Add(pushSlots[i]);
                }
                pushIds = nIds; pushPaths = nPaths; pushPics = nPics; pushSlots = nSlots;
            }

            {
                var warm = new List<string>(pushPaths.Count * 4);
                for (int i = 0; i < pushIds.Count; i++)
                {
                    if (pushPics[i] == null) { warm.Add(pushPaths[i]); continue; }
                    foreach (string size in new[] { "large", "wide", "medium", "small" })
                    {
                        string q = pushPics[i].Pick(size, pushSlots[i]);
                        if (!string.IsNullOrWhiteSpace(q)) warm.Add(q);
                    }
                }
                TilePusher.PreStage(warm);
            }

            int ok = 0;
            {
                int okAll = 0;

                var stamps = new long[pushIds.Count];
                var landed = new bool[pushIds.Count];
                var readyXml = new string[pushIds.Count];
                var sw = System.Diagnostics.Stopwatch.StartNew();


                var batchSync = new object();
                var batchIdx = new List<int>();
                Action<int> pushOne = i =>
                {
                    string aumid = TilePusher.Aumid(StudioPack.PackageName, pushIds[i]);
                    string e2 = null;
                    string p = pushPaths[i];
                    string mode = ResolveAnimMode(_cfg, pushIds[i]);

                    string aerr = null;
                    if (pushPics[i] != null && mode == "flip" && _cfg.FlipBatchSync)
                    {
                        var st = pushPics[i];
                        var pl = st.ParamOf("large");
                        var pw = st.ParamOf("wide");
                        var pm = st.ParamOf("medium");
                        var ps = st.ParamOf("small");
                        int k = pushSlots[i];
                        readyXml[i] = TilePusher.BuildXmlFrameEx(
                            st.Pick("large", k), st.Pick("wide", k), st.Pick("medium", k), st.Pick("small", k),
                            false,
                            pl.Enabled ? pl.Overlay : 0, pw.Enabled ? pw.Overlay : 0,
                            pm.Enabled ? pm.Overlay : 0, ps.Enabled ? ps.Overlay : 0,
                            pl.Fit, pw.Fit, pm.Fit, ps.Fit);
                        lock (batchSync) batchIdx.Add(i);
                        return;
                    }
                    else if (pushPics[i] != null)
                    {
                        var st = pushPics[i];
                        var pl = st.ParamOf("large");
                        var pw = st.ParamOf("wide");
                        var pm = st.ParamOf("medium");
                        var ps = st.ParamOf("small");
                        int k = pushSlots[i];
                        aerr = TilePusher.PushAnimatedEx(aumid,
                            st.Pick("large", k), st.Pick("wide", k), st.Pick("medium", k), st.Pick("small", k),
                            mode, 0, "SWITCH",
                            pl.Enabled ? pl.Overlay : 0, pw.Enabled ? pw.Overlay : 0,
                            pm.Enabled ? pm.Overlay : 0, ps.Enabled ? ps.Overlay : 0,
                            pl.Fit, pw.Fit, pm.Fit, ps.Fit);
                    }
                    else if (mode == "peek" || _cfg.FlipBatchSync)
                    {

                        lock (batchSync) batchIdx.Add(i);
                        return;
                    }
                    else
                    {
                        aerr = TilePusher.PushAnimated(aumid, p, mode, 0, "SWITCH");
                    }

                    bool okPush = aerr == null || TilePusher.PushReplace(aumid, p, p, p, p, "", out e2);
                    if (okPush)
                    {
                        stamps[i] = sw.ElapsedMilliseconds; landed[i] = true;
                        System.Threading.Interlocked.Increment(ref okAll);
                        string prev;
                        _lastPushed.TryGetValue(pushIds[i], out prev);
                        PlaybackLog.Write("tile_done", "tile", pushIds[i], "ms", sw.ElapsedMilliseconds,
                            "old", TilePusher.StagedUri(prev ?? ""), "new", TilePusher.StagedUri(p),
                            "mode", ResolveAnimMode(_cfg, pushIds[i]), "ok", true);
                        _lastPushed[pushIds[i]] = p;
                    }
                    else
                    {
                        PlaybackLog.Write("tile_done", "tile", pushIds[i], "ms", sw.ElapsedMilliseconds,
                            "mode", ResolveAnimMode(_cfg, pushIds[i]), "ok", false, "error", e2 ?? aerr ?? "");
                    }
                };

                var optAll = new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = PushParallelism };
                PlaybackLog.Write("beat", "round", _rounds + 1, "tiles", pushIds.Count,
                    "units", pushUnits.Count, "epoch", _epoch.ToString("yyyy-MM-dd HH:mm:ss.fff"),
                    "epochAgeMs", _epoch == DateTime.MinValue ? -1 : (long)(now - _epoch).TotalMilliseconds);
                System.Threading.Tasks.Parallel.For(0, pushIds.Count, optAll, pushOne);

                if (batchIdx.Count > 0)
                {
                    var pairs = new System.Collections.Generic.List<TilePusher.PeekPair>(batchIdx.Count);
                    foreach (int i in batchIdx)
                    {
                        string aumid = TilePusher.Aumid(StudioPack.PackageName, pushIds[i]);
                        string old;
                        if (!_lastPushed.TryGetValue(pushIds[i], out old) || string.IsNullOrWhiteSpace(old)) old = pushPaths[i];
                        pairs.Add(new TilePusher.PeekPair { Aumid = aumid, OldImage = old, NewImage = pushPaths[i], TileId = pushIds[i], Mode = "flip", ReadyXml = readyXml[i] });
                    }
                    int gap = _cfg.PeekFrameGapMs < 60 ? 60 : _cfg.PeekFrameGapMs;
                    int reps = _cfg.PeekFrameRepeats < 1 ? 1 : _cfg.PeekFrameRepeats;
                    string flipTag, peekTag;
                    string perr;


                    bool waterfall = string.Equals(playMode, "rotate", StringComparison.OrdinalIgnoreCase)
                                     && pairs.Count > 1;
                    if (waterfall)
                    {


                        var order = new List<TilePusher.PeekPair>(pairs);
                        order.Sort((a, b) => a.TileId.CompareTo(b.TileId));
                        string errAll = null;
                        int cg = _cfg.CascadeGapMs > 0
                            ? Math.Min(2000, _cfg.CascadeGapMs)
                            : 350;  // 轮播默认逐块错开 350ms，保证肉眼能看到「一块接一块」
                        for (int k = 0; k < order.Count; k++)
                        {
                            if (k > 0) System.Threading.Thread.Sleep(cg);
                            var one = order[k];
                            string e1 = TilePusher.PushPlain(one.Aumid, one.NewImage, "cascade", out _);
                            if (e1 != null) errAll = e1;
                        }
                        perr = errAll;
                        flipTag = null; peekTag = null;
                        PlaybackLog.Write("cascade_plain", "tiles", order.Count, "gapMs", cg);
                    }
                    else
                    {

                        perr = TilePusher.PushPeekPairBatch(pairs, gap, reps, out flipTag, out peekTag);
                    }
                    foreach (int i in batchIdx)
                    {
                        stamps[i] = sw.ElapsedMilliseconds;
                        if (perr == null) { landed[i] = true; System.Threading.Interlocked.Increment(ref okAll); }
                    }
                    if (perr == null)
                        foreach (int i in batchIdx) _lastPushed[pushIds[i]] = pushPaths[i];
                    if (App.DebugLog)
                        PlaybackLog.Write("batch_sync", "tiles", batchIdx.Count,
                            "gap", gap, "reps", reps, "waterfall", waterfall ? 1 : 0, "err", perr ?? "");

                    if (perr == null)
                    {
                        var flIds = new List<int>(); var flPaths = new List<string>();
                        var flPics = new List<TilePicSet>(); var flSlots = new List<int>();
                        foreach (int i in batchIdx)
                        {
                            flIds.Add(pushIds[i]); flPaths.Add(pushPaths[i]);
                            flPics.Add(pushPics[i]); flSlots.Add(pushSlots[i]);
                        }
                        if (flIds.Count > 0 && _cfg.FlipGuardMs > 0 && _cfg.FlipHealRounds > 0)
                            EnqueueHeal("flip", flIds, flPaths, flPics, flSlots,
                                        _cfg.FlipHealRounds, _cfg.FlipHealGapMs, flipTag, null, null);
                    }
                    batchIdx.Clear();
                }

                for (int i = 0; i < pushIds.Count; i++)
                {
                    if (landed[i]) continue;
                    if (pushPics[i] == null) continue;   // 单图块一律走整批，不在这里补推
                    if (!string.IsNullOrEmpty(readyXml[i])) continue; // 四档 flip 块也走整批；批推失败交给 beat_fail 整拍重试，保持四档一致
                    string aumid = TilePusher.Aumid(StudioPack.PackageName, pushIds[i]);
                    string e2;
                    string p = pushPaths[i];
                    if (TilePusher.PushReplace(aumid, p, p, p, p, "", out e2))
                    {
                        landed[i] = true;
                        stamps[i] = sw.ElapsedMilliseconds;
                        okAll++;
                    }
                    else if (App.DebugLog)
                        App.Log("补推仍失败 T" + pushIds[i] + "：" + e2);
                }
                ok = okAll;

                if (App.DebugLog)
                {
                    var sb = new System.Text.StringBuilder();
                    sb.Append(Tag).Append("本轮一起推 ").Append(pushIds.Count).Append(" 块")
                      .Append(pushUnits.Count).Append(" 个单元，完成时刻(ms)：");
                    for (int i = 0; i < pushIds.Count; i++)
                        sb.Append(" T").Append(pushIds[i]).Append("=").Append(stamps[i])
                          .Append("[").Append(System.IO.Path.GetFileName(pushPaths[i])).Append("]");
                    sb.Append("，总耗时 ").Append(sw.ElapsedMilliseconds).Append("ms");
                    if (ok < pushIds.Count) sb.Append("" ).Append(pushIds.Count - ok).Append(" 块没推上去");
                    App.Log(sb.ToString());
                }
            }

            if (EnableSettleRepush && anchoredNow && pushIds.Count > 0)
            {
                _settleIds = new List<int>(pushIds);
                _settlePaths = new List<string>(pushPaths);
                _settleAt = now.AddMilliseconds(220);
            }

            int total = pushIds.Count;
            _lastPushAt = DateTime.Now;

            bool beatOk = (ok == total) && total > 0;
            if (!beatOk)
            {
                _beatRetry++;
                PlaybackLog.Write("beat_fail", "slot", _slotNo, "ok", ok, "total", total,
                    "retry", _beatRetry);
                if (_beatRetry <= BeatMaxRetry)
                {

                    _beatNextAt = DateTime.Now.AddMilliseconds(BeatRetryGapMs);
                    _rounds++;
                    return;
                }
                if (App.DebugLog)
                    App.Log(Tag + "第 " + _slotNo + " 拍重试 " + BeatMaxRetry + " 次仍不全，放行");
            }

            _beatRetry = 0;
            _slotNo++;
            _rounds++;
            if (_finishingRound)
            {
                _roundSlotsDone = (int)_slotNo;
                if (_roundSlotsDone >= _roundTotalSlots)
                {
                    _finishingRound = false;
                    Stop();
                    Set("本轮剩余图片已在后台推完。");
                    return;
                }
            }


            int healRounds = Math.Max(0, _cfg.FlipHealRounds);
            int healSpan = healRounds > 0 ? healRounds * Math.Max(200, _cfg.FlipHealGapMs) : 0;
            int safety = Math.Max(0, Math.Min(100, _cfg.BeatSafety));
            int renderPad = 150 + safety * 25;

            int userBeat = PlayIntervalMs(_cfg, total);
            int nextIn = RealBeatMs(_cfg, total);
            _beatNextAt = DateTime.Now.AddMilliseconds(Math.Max(200, nextIn));
            PlaybackLog.Write("beat", "slot", _slotNo, "tiles", total,
                "userBeat", userBeat, "healSpan", healSpan, "pad", renderPad,
                "nextInMs", nextIn);

            _replayIds = null; _replayPaths = null; _replayAt = DateTime.MinValue;

            bool allDone = true;
            foreach (var u in _units) if (!u.Done) { allDone = false; break; }
            if ((_cfg.Mode == "once" || allDone) && _rounds >= 1)
            {
                Stop();
                Set("单次播放已推完，自动停止。");
                return;
            }

            if (!_cfg.ShowStatus)
            {
                if (_rounds == 1)
                    Set("已启动：" + ok + "/" + total + " 块磁贴在轮播状态显示已关闭。");
                else
                    Set("");
                if (_daemon)
                    BackgroundService.WriteState("running",
                        ok + "/" + total + " 块磁贴在轮播");
                return;
            }

            Set("已推 " + ok + "/" + total + " 块 · " + DateTime.Now.ToString("HH:mm:ss"));

            if (_daemon)
                BackgroundService.WriteState("running", "已推 " + ok + "/" + total + " 块");
        }

        private static int Mod(int v, int n)
        {
            if (n <= 0) return 0;
            int r = v % n;
            return r < 0 ? r + n : r;
        }

        private static int AdvanceCursor(PlayUnit u)
        {
            switch (u.Mode)
            {
                case "random":

                    u.Cursor = Rnd.Next(0, 1000000);
                    return u.Cursor;

                case "shuffle":
                    if (u.Deck == null || u.Deck.Count == 0)
                    {
                        u.Deck = new List<int>();
                        for (int i = 0; i < 1024; i++) u.Deck.Add(i);
                        for (int i = u.Deck.Count - 1; i > 0; i--)
                        {
                            int j = Rnd.Next(i + 1);
                            int t = u.Deck[i]; u.Deck[i] = u.Deck[j]; u.Deck[j] = t;
                        }
                        u.Cursor = 0;
                    }
                    int p = u.Cursor % u.Deck.Count;
                    u.Cursor = p + 1;
                    return u.Deck[p];

                case "reverse":
                    u.Cursor--;
                    return u.Cursor;

                default:
                    u.Cursor++;
                    return u.Cursor;
            }
        }

        private static List<int> TargetIds(SlideConfig c)
        {
            var raw = TargetIdsRaw(c);
            var list = new List<int>();
            foreach (int id in raw) if (CanPlay(c, id)) list.Add(id);
            return list;
        }

        private static List<int> TargetIdsRaw(SlideConfig c)
        {

            var list = new List<int>();
            foreach (var t in StudioStore.Load().Tiles) list.Add(t.Id);
            return list;
        }

        private static int IntervalMs(SlideConfig c)
        {

            if (c.Mode == "schedule") return 60000;

            if (c.OnlyStartMenu || c.Mode == "startmenu") return 200;

            int min = int.MaxValue;
            foreach (var u in _units)
                if (u.IntervalMs > 0 && u.IntervalMs < min) min = u.IntervalMs;

            if (min == int.MaxValue) min = UserMs(c);
            return Math.Max(100, Math.Min(min / 4, 500));
        }

        private static int UserMs(SlideConfig c)
        {
            int n = Math.Max(1, c.Interval);
            int mul = c.Unit == "hour" ? 3600000 : (c.Unit == "min" ? 60000 : 1000);
            long ms = (long)n * mul;
            return (int)Math.Min(int.MaxValue, ms);
        }

        private static string StartMessage(SlideConfig cfg, int tileCount)
        {
            if (cfg.Mode == "startmenu")
                return "已启动：" + tileCount + " 块磁贴，打开开始菜单就换一张" + ModeName(cfg.Mode) + "。";
            if (cfg.Mode == "schedule")
                return "已启动：" + tileCount + " 块磁贴，按钟点换图" + ModeName(cfg.Mode) + "。";
            if (cfg.OnlyStartMenu)
            {
                string rhythm = cfg.WaitPrevDone
                    ? "默认等前一张动画播完再播下一张" + PlayIntervalMs(cfg) + "ms 一拍"
                    : "按固定 " + GlobalIntervalSec(cfg) + " 秒一拍";
                return "已启动：" + tileCount + " 块磁贴，打开开始菜单看换图和动画 —— " + rhythm + "。";
            }

            var secs = new List<int>();
            foreach (var u in _units)
            {
                int s = Math.Max(1, u.IntervalMs / 1000);
                if (!secs.Contains(s)) secs.Add(s);
            }
            secs.Sort();
            string cadence;
            if (secs.Count == 0)
                cadence = "每 " + cfg.Interval + " " + UnitName(cfg.Unit) + " 换一次";
            else if (secs.Count == 1)
                cadence = "全场每 " + secs[0] + " 秒一起换一次同一毫秒";
            else
            {
                var sb = new System.Text.StringBuilder("各按各的间隔换");
                for (int i = 0; i < secs.Count; i++)
                {
                    if (i > 0) sb.Append(" / ");
                    sb.Append(secs[i]).Append(" 秒");
                }
                sb.Append("");
                cadence = sb.ToString();
            }

            return "已启动：" + tileCount + " 块磁贴，" + cadence
                + (cfg.OnlyStartMenu ? "；只在打开开始菜单时才播放" : "") + "。";
        }

        private static string ModeName(string m)
        {
            switch (m)
            {
                case "reverse": return "倒序循环";
                case "random": return "随机";
                case "once": return "只播一次";
                case "shuffle": return "随机不重复洗牌";
                case "schedule": return "定时定点";
                case "startmenu": return "打开开始菜单时换";
                default: return "顺序循环";
            }
        }

        private static string UnitName(string u)
        {
            return u == "hour" ? "小时" : (u == "min" ? "分钟" : "秒");
        }

        private static void Set(string s)
        {
            Status = s;
            var h = StatusChanged;
            if (h != null) h(s);
        }
    }
}

