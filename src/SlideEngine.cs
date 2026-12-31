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
        public static string GroupOf(string size)
        {
            string s = (size ?? "").Trim().ToLowerInvariant();
            return (s == "large" || s == "wide" || s == "medium" || s == "small") ? s : "medium";
        }
        public void Ensure()
        {
            if (Large == null) Large = new List<string>();
            if (Wide == null) Wide = new List<string>();
            if (Medium == null) Medium = new List<string>();
            if (Small == null) Small = new List<string>();
            if (Params == null) Params = new Dictionary<string, PicParam>();
        }
        public bool Migrate()
        {
            Ensure();
            return false;
        }
        public List<string> Of(string size)
        {
            Ensure();
            switch (GroupOf(size))
            {
                case "large": return Large;
                case "wide": return Wide;
                case "small": return Small;
                default: return Medium;
            }
        }
        public PicParam ParamOf(string size)
        {
            Ensure();
            string k = GroupOf(size);
            if (!Params.TryGetValue(k, out var p) || p == null)
            {
                p = new PicParam();
                Params[k] = p;
            }
            return p;
        }
        public static List<string> Filled(List<string> list)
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
        public List<string> Existing(string size)
        {
            Ensure();
            var src = Of(size);
            var r = new List<string>();
            foreach (string s in Filled(src))
            {
                try { if (File.Exists(s)) r.Add(s); } catch { }
            }
            return r;
        }
        public List<string> ExistingWithFallback(string size, out bool fellBack)
        {
            fellBack = false;
            var own = Existing(size);
            if (own.Count > 0) return own;
            foreach (string k in new[] { "medium", "large", "wide", "small" })
            {
                if (string.Equals(k, size, StringComparison.OrdinalIgnoreCase)) continue;
                var alt = Existing(k);
                if (alt.Count > 0) { fellBack = true; return alt; }
            }
            return own;
        }
        public int MissingCount(string size)
        {
            Ensure();
            return Filled(Of(size)).Count - Existing(size).Count;
        }
        public int ValidCount()
        {
            return Existing("large").Count + Existing("wide").Count + Existing("medium").Count + Existing("small").Count;
        }
        public int PickLength(string size)
        {
            return Existing(size).Count;
        }
        public string Pick(string size, int tick)
        {
            bool fellBack;
            var own = ExistingWithFallback(size, out fellBack);
            if (own.Count == 0) return null;
            var param = ParamOf(size);
            int step = param.Enabled ? Math.Max(1, param.Step) : 1;
            return own[Mod(tick / step, own.Count)];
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
        public Dictionary<string, string> PickedFolders { get; set; }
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
        public string AnimMode { get; set; } = "flip";
        public Dictionary<string, string> TileAnimMode { get; set; }
            = new Dictionary<string, string>();
        public bool PeekAnim { get; set; } = false;
        public int ClearPeekDelayMs { get; set; } = 0;
        public int StartMenuSettleMs { get; set; } = 900;
        public bool WaitPrevDone { get; set; } = true;
        public int PrevDoneGapMs { get; set; } = 300;
        public bool NormalizeImages { get; set; } = false;
        public int AlignCutWiggle { get; set; } = 2;
        public int FlipSettleMs { get; set; } = 2000;
        public bool WaitSlowestFlip { get; set; } = false;
        public int MaxPushParallel { get; set; } = 64;
        public bool ResetOnOpen { get; set; } = false;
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
        public bool HasValidPics(int tileId)
        {
            if (TilePictures == null) return false;
            return TilePictures.TryGetValue("T" + tileId, out var set) && set != null && set.ValidCount() > 0;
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
        private static volatile SlideConfig _cfg;
        private static readonly object _engineStateLock = new object();
        private static readonly object _saveLock = new object();
        public static bool IsRunning => _timer != null || _threadTimer != null;
        private static readonly Dictionary<int, List<string>> _perTile = new Dictionary<int, List<string>>();
        private static readonly Dictionary<int, TilePicSet> _pics4 = new Dictionary<int, TilePicSet>();
        private static readonly object _listsLock = new object();
        public static int PlayableCount
        {
            get { lock (_listsLock) { return _perTile.Count + _pics4.Count; } }
        }
        private static List<PlayUnit> _units = new List<PlayUnit>();
        private static long _cfgStampTicks;
        private static long _cfgStampLen;
        private static int _cancelGen;
        private static int _rounds;
        private static int _lastScheduleHour = -1;
        private static bool _lastStartOpen = false;
        private static int _closedTicks;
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
            public List<string> ReadyXmls;
        }
        private static readonly List<HealJob> _healQueue = new List<HealJob>();
        private static readonly object _healLock = new object();
        private static int _tickBusy;
        private static void WaitForTickIdle(int timeoutMs)
        {
            DateTime until = DateTime.UtcNow.AddMilliseconds(Math.Max(0, timeoutMs));
            while (DateTime.UtcNow < until)
            {
                if (System.Threading.Volatile.Read(ref _tickBusy) == 0) break;
                System.Threading.Thread.Sleep(20);
            }
        }
        private const bool EnableSettleRepush = false;
        private static DateTime _epoch = DateTime.MinValue;
        private static long _slotNo;
        private static string _lastReloadToken;
        private static DateTime _beatNextAt = DateTime.MinValue;
        private static readonly System.Collections.Generic.Dictionary<int, DateTime> _unitDueAt = new System.Collections.Generic.Dictionary<int, DateTime>();
        private static readonly object _unitDueLock = new object();
        private const int BeatMaxRetry = 3;
        private const int BeatRetryGapMs = 400;
        private static DateTime _lastPushAt = DateTime.MinValue;
        private static DateTime _openSeenAt = DateTime.MinValue;
        private static bool _needsResync;
        private static DateTime _resyncNextAt = DateTime.MinValue;
        private static bool _beatRetryPending;
        private static List<int> _replayIds;
        private static List<string> _replayPaths;
        private static DateTime _replayAt = DateTime.MinValue;
        private static readonly System.Collections.Concurrent.ConcurrentDictionary<int, string> _lastPushed
            = new System.Collections.Concurrent.ConcurrentDictionary<int, string>();
        private static readonly System.Collections.Concurrent.ConcurrentDictionary<int, string> _lastSig
            = new System.Collections.Concurrent.ConcurrentDictionary<int, string>();
        private static readonly System.Collections.Concurrent.ConcurrentDictionary<int, bool> _showNames
            = new System.Collections.Concurrent.ConcurrentDictionary<int, bool>();
        private static bool AnimatePeek => true;
        private const int SystemTransitionFloorMs = 2000;
        private const int MinStartMenuSettleMs = 1500;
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
            return EffectiveBeatMs(cfg, 0);
        }
        public static int EffectiveIntervalSec(SlideConfig cfg)
        {
            return Math.Max(1, EffectiveIntervalMs(cfg) / 1000);
        }
        public static bool IntervalRaisedByTransition(SlideConfig cfg)
        {
            return EffectiveIntervalMs(cfg) > PlayIntervalMs(cfg);
        }
        private static int AnimDurationMs(SlideConfig cfg)
        {
            if (!AnySystemTransition(cfg)) return 500;
            if (cfg.FlipGuardMs > 0) return cfg.FlipGuardMs;
            return FlipBeatFloorMs;
        }
        private static int EffectiveBeatMs(SlideConfig cfg, int tileCount)
        {
            if (cfg == null) cfg = new SlideConfig();
            int userBeat = PlayIntervalMs(cfg, tileCount);
            if (!cfg.WaitPrevDone) return userBeat;
            int gap = Math.Max(0, Math.Min(5000, cfg.PrevDoneGapMs));
            int flipPad = Math.Max(0, cfg.FlipGuardMs);
            int ms = (int)Math.Min(86400000L, (long)userBeat + flipPad + gap);
            if (AnySystemTransition(cfg))
            {
                int floor = cfg.FlipGuardMs > 0 ? cfg.FlipGuardMs : FlipBeatFloorMs;
                if (ms < floor) ms = floor;
            }
            return Math.Max(500, ms);
        }
        public static int PlayIntervalMs(SlideConfig cfg)
        {
            return PlayIntervalMs(cfg, 0);
        }
        public static string NormalizePlayMode(string mode)
        {
            return string.Equals(mode, "rotate", StringComparison.OrdinalIgnoreCase) ? "rotate" : "sync";
        }
        public static int PlayIntervalMs(SlideConfig cfg, int tileCount)
        {
            if (cfg == null) return 3000;
            if (cfg.BeatMs > 0)
                return (int)Math.Max(SlideConfig.BeatFloorMs, Math.Min(3600000L, (long)cfg.BeatMs));
            long ms = UserMs(cfg);
            if (ms < 800) ms = 800;
            if (ms > 86400000L) ms = 86400000L;
            return (int)ms;
        }
        public static int RealBeatMs(SlideConfig c, int tileCount)
        {
            if (c == null) c = new SlideConfig();
            return EffectiveBeatMs(c, tileCount);
        }
        public const string ToggleAnimMode = "flip";
        private static string NormalizeAnimMode(string mode)
        {
            string m = (mode ?? "").Trim().ToLowerInvariant();
            if (m == "peek" || m == "fade") return m;
            return "flip";
        }
        private static string ResolveAnimMode(SlideConfig c, int tileId = 0)
        {
            string m = null;
            if (c != null && tileId > 0 && c.TileAnimMode != null
                && c.TileAnimMode.TryGetValue("T" + tileId, out var per)
                && !string.IsNullOrWhiteSpace(per))
                m = per;
            if (string.IsNullOrWhiteSpace(m) && c != null && !string.IsNullOrWhiteSpace(c.AnimMode))
                m = c.AnimMode;
            return NormalizeAnimMode(m);
        }
        public static string GetTileAnimMode(int tileId)
        {
            try { return ResolveAnimMode(Load(), tileId); }
            catch { return ToggleAnimMode; }
        }
        public static void SetGlobalAnimMode(string mode)
        {
            string m = NormalizeAnimMode(mode);
            SlideConfig c = null;
            UpdateConfig(cfg =>
            {
                c = cfg;
                cfg.AnimMode = m;
                if (cfg.TileAnimMode == null) cfg.TileAnimMode = new Dictionary<string, string>();
                foreach (var t in StudioStore.Load().Tiles)
                    cfg.TileAnimMode["T" + t.Id] = m;
                return true;
            });
            if (c == null) c = Load();
            foreach (var t in StudioStore.Load().Tiles)
            {
                if (DynamicOn(c, t.Id)) RepushForAnimMode(t.Id, c, "ANIM");
            }
            if (IsRunning) RequestReload();
        }
        public static void SetTileAnimMode(int tileId, string mode)
        {
            string m = NormalizeAnimMode(mode);
            SlideConfig c = null;
            UpdateConfig(cfg =>
            {
                c = cfg;
                if (cfg.TileAnimMode == null) cfg.TileAnimMode = new Dictionary<string, string>();
                cfg.TileAnimMode["T" + tileId] = m;
                return true;
            });
            if (c == null) c = Load();
            if (DynamicOn(c, tileId)) RepushForAnimMode(tileId, c, "ANIM");
            if (IsRunning) RequestReload();
        }
        private static void RepushForAnimMode(int tileId, SlideConfig c, string logKind)
        {
            try
            {
                var content = TileContentStore.Load(tileId);
                if (string.IsNullOrWhiteSpace(content.Xml)) return;
                string mode = ResolveAnimMode(c, tileId);
                bool wantPeek = string.Equals(mode, "peek", StringComparison.OrdinalIgnoreCase);
                bool hasPeek = content.Xml.IndexOf("placement=\"peek\"", StringComparison.OrdinalIgnoreCase) >= 0;
                if (wantPeek == hasPeek) return;
                string aumid = TilePusher.Aumid(StudioPack.PackageName, tileId);
                if (wantPeek)
                {
                    string xml = TilePusher.BuildXmlFrameExForTile(tileId, content.Xml, true);
                    string pe = TilePusher.PushRawAnimated(aumid, xml, mode, logKind, tileId);
                    if (pe == null) { content.Xml = xml; TileContentStore.Save(tileId, content); }
                    return;
                }
                string flipXml = TilePusher.BuildXmlFrameExForTile(tileId, content.Xml, false);
                if (TilePusher.PushRawAnimated(aumid, flipXml, mode, logKind, tileId) == null)
                {
                    content.Xml = flipXml;
                    TileContentStore.Save(tileId, content);
                }
            }
            catch { }
        }
        private static string AnimSignature(SlideConfig c)
        {
            if (c == null) return "";
            var parts = new List<string>();
            parts.Add("g=" + NormalizeAnimMode(c.AnimMode));
            if (c.TileAnimMode != null)
            {
                var keys = new List<string>(c.TileAnimMode.Keys);
                keys.Sort(StringComparer.Ordinal);
                foreach (var k in keys)
                    parts.Add(k + "=" + NormalizeAnimMode(c.TileAnimMode[k]));
            }
            return string.Join(";", parts);
        }
        private const string EngineOwnerName = "Global\\TTTTileStudio.SlideEngineOwner";
        private static readonly object _ownerLock = new object();
        private static System.Threading.Semaphore _engineOwner;
        private static bool TakeEngineOwner()
        {
            lock (_ownerLock)
            {
                try
                {
                    if (_engineOwner != null) return true;
                    var m = new System.Threading.Semaphore(1, 1, EngineOwnerName, out _);
                    if (!m.WaitOne(0)) { m.Dispose(); return false; }
                    _engineOwner = m;
                    return true;
                }
                catch { return false; }
            }
        }
        private static void ReleaseEngineOwner()
        {
            lock (_ownerLock)
            {
                try
                {
                    if (_engineOwner != null)
                    {
                        try { _engineOwner.Release(); } catch { }
                        _engineOwner.Dispose();
                        _engineOwner = null;
                    }
                }
                catch { }
            }
        }
        public static bool OtherEngineAlive()
        {
            lock (_ownerLock)
            {
                try
                {
                    if (_engineOwner != null) return false;
                    using (var probe = System.Threading.Semaphore.OpenExisting(EngineOwnerName))
                    {
                        bool got;
                        try { got = probe.WaitOne(0); }
                        catch { got = false; }
                        if (got) { try { probe.Release(); } catch { } return false; }
                        return true;
                    }
                }
                catch { return false; }
            }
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
        private sealed class PlayUnit
        {
            public List<int> Ids = new List<int>();
            public int IntervalMs = 3000;
            public string Mode = "loop";
            public int Cursor;
            public long Pushed;
            public bool Done;
            public int Total = 1;
            public int Rounds;
        }
        private static void AnchorAll(DateTime now)
        {
            _epoch = now;
            _beatNextAt = now;
            int count;
            lock (_listsLock)
            {
                foreach (var u in _units) u.Pushed = 0;
                count = _units.Count;
            }
            if (App.DebugLog) App.Log(Tag + "零点对齐 " + now.ToString("HH:mm:ss.fff")
                + "：共 " + count + " 个单元从同一刻起算，当前第 " + _slotNo + " 拍");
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
        private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);
        [DllImport("user32.dll")]
        private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);
        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);
        [StructLayout(LayoutKind.Sequential)]
        private struct RECT { public int Left; public int Top; public int Right; public int Bottom; }
        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);
        private static bool CoreWindowShown(string title)
        {
            try
            {
                IntPtr h = FindWindow("Windows.UI.Core.CoreWindow", title);
                if (h == IntPtr.Zero) return false;
                if (!IsWindowVisible(h)) return false;
                int cloaked = -1;
                try { DwmGetWindowAttribute(h, DWMWA_CLOAKED, out cloaked, 4); } catch { }
                return cloaked == 0 || cloaked == 2 || cloaked == 1;
            }
            catch { return false; }
        }
        private static bool StartMenuOpen()
        {
            if (CoreWindowShown("开始")
                || CoreWindowShown("Start")
                || CoreWindowShown("搜索")
                || CoreWindowShown("Search"))
                return true;
            try
            {
                var host = System.Diagnostics.Process.GetProcessesByName("StartMenuExperienceHost");
                var pids = new System.Collections.Generic.HashSet<uint>();
                foreach (var pr in host)
                {
                    try { pids.Add((uint)pr.Id); } catch { }
                }
                if (pids.Count > 0)
                {
                    bool found = false;
                    EnumWindows(delegate (IntPtr h, IntPtr p)
                    {
                        try
                        {
                            uint pid;
                            GetWindowThreadProcessId(h, out pid);
                            if (!pids.Contains(pid)) return true;
                            if (!IsWindowVisible(h)) return true;
                            RECT rc;
                            if (!GetWindowRect(h, out rc)) return true;
                            int w = rc.Right - rc.Left;
                            int hh = rc.Bottom - rc.Top;
                            if (w >= 180 && hh >= 180) found = true;
                        }
                        catch { }
                        return !found;
                    }, IntPtr.Zero);
                    if (found) return true;
                }
                foreach (var pr in host)
                {
                    try
                    {
                        if (pr.MainWindowHandle != IntPtr.Zero && IsWindowVisible(pr.MainWindowHandle)) return true;
                    }
                    catch { }
                }
            }
            catch { }
            return false;
        }
        public static string Status { get; private set; } = "未启动";
        public static event Action<string> StatusChanged;
        public static event Action DynamicChanged;
        public static bool ShowNameOf(int tileId)
        {
            return ShowNameOf(tileId, false);
        }
        public static bool ShowNameOf(int tileId, bool isStatic)
        {
            bool on;
            var dict = _showNames;
            if (dict.TryGetValue(tileId, out on)) return on;
            try
            {
                var t = StudioStore.Load().Find(tileId);
                if (t != null) return t.ShowTileName;
            }
            catch { }
            return false;
        }
        public static void UpdateShowName(int tileId, bool on, bool isStatic = false)
        {
            if (tileId <= 0) return;
            _showNames[tileId] = on;
            string _;
            _lastSig.TryRemove(tileId, out _);
        }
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
                    if (TileSysState.IsOff(TileSysState.Of(t.Id))) off++;
            }
            catch { }
            return off;
        }
        public static bool SystemClosed(int tileId)
        {
            return TileSysState.IsOff(TileSysState.Of(tileId));
        }
        private static System.Threading.Thread _sysWatchThread;
        private static readonly object _sysWatchLock = new object();
        private static readonly System.Collections.Generic.Dictionary<int, TileSysState.Sys> _sysBaseline
            = new System.Collections.Generic.Dictionary<int, TileSysState.Sys>();
        private static readonly System.Collections.Concurrent.ConcurrentDictionary<int, long> _sysSuppressUntil
            = new System.Collections.Concurrent.ConcurrentDictionary<int, long>();
        private static volatile bool _sysWatchStop;
        private const string SysWatchOwnerName = "Local\\TTTTileStudio.SysWatcher";
        private static System.Threading.Semaphore _sysWatchOwner;
        public static void StartSysWatch()
        {
            StartSysWatchCore();
        }
        private static void StartSysWatchCore()
        {
            lock (_sysWatchLock)
            {
                if (_sysWatchThread != null && _sysWatchThread.IsAlive) return;
                try
                {
                    if (_sysWatchOwner == null)
                    {
                        var m = new System.Threading.Semaphore(1, 1, SysWatchOwnerName, out bool created);
                        if (!m.WaitOne(0)) { try { m.Dispose(); } catch { } _sysWatchOwner = null; return; }
                        _sysWatchOwner = m;
                    }
                }
                catch { }
                _sysWatchStop = false;
                SysWatchSeedCache();
                lock (_sysCfgLock)
                {
                    _sysCfgOn.Clear();
                    var _c0 = Load();
                    if (!(_c0 != null && LoadFailed && !LoadedFromBackup))
                    {
                        foreach (var _id in _sysTileIds) _sysCfgOn[_id] = DynamicOn(_c0, _id);
                    }
                }
                lock (_sysBaseline)
                {
                    _sysBaseline.Clear();
                    try
                    {
                        foreach (var t in StudioStore.Load().Tiles)
                            _sysBaseline[t.Id] = TileSysState.Of(t.Id);
                    }
                    catch { }
                }
                _sysWatchThread = new System.Threading.Thread(SysWatchLoop)
                { IsBackground = true, Name = "SysWatch" };
                _sysWatchThread.Start();
                try { App.WriteLog("syswatch: 开始监听系统动态磁贴开关"); } catch { }
            }
        }
        public static void StopSysWatch()
        {
            _sysWatchStop = true;
        }
        private static void SuppressSysWatch(int tileId)
        {
            _sysSuppressUntil[tileId] = DateTime.UtcNow.AddSeconds(6).Ticks;
        }
        public static void SuppressSysWatchAll(int seconds)
        {
            try
            {
                long until = DateTime.UtcNow.AddSeconds(seconds > 0 ? seconds : 10).Ticks;
                foreach (var t in StudioStore.Load().Tiles)
                    if (t != null) _sysSuppressUntil[t.Id] = until;
            }
            catch { }
        }
        public static void ReseedSysWatch()
        {
            try
            {
                lock (_sysBaseline)
                {
                    foreach (var t in StudioStore.Load().Tiles)
                        if (t != null) _sysBaseline[t.Id] = TileSysState.Of(t.Id);
                }
            }
            catch { }
        }
        private static void NoteSysBaseline(int tileId)
        {
            try
            {
                var s = TileSysState.Of(tileId);
                lock (_sysBaseline) { _sysBaseline[tileId] = s; }
            }
            catch { }
        }
        private static void SysWatchLoop()
        {
            while (!_sysWatchStop)
            {
                try { System.Threading.Thread.Sleep(400); } catch { break; }
                if (_sysWatchStop) break;
                try { SysWatchPollOnce(); } catch { }
            }
        }
        private static readonly System.Collections.Generic.List<int> _sysTileIds
            = new System.Collections.Generic.List<int>();
        private static readonly object _sysCfgLock = new object();
        private static SlideConfig _sysCfgCache;
        private static readonly System.Collections.Generic.Dictionary<int, bool> _sysCfgOn
            = new System.Collections.Generic.Dictionary<int, bool>();
        private static void SysWatchSeedCache()
        {
            try
            {
                lock (_sysCfgLock)
                {
                    _sysTileIds.Clear();
                    foreach (var t in StudioStore.Load().Tiles)
                        if (t != null) _sysTileIds.Add(t.Id);
                }
            }
            catch { }
        }
        private static bool SysCfgIsOn(int tileId)
        {
            lock (_sysCfgLock)
            {
                bool v;
                return _sysCfgOn.TryGetValue(tileId, out v) && v;
            }
        }
        private static void SysCfgSetOn(int tileId, bool on)
        {
            lock (_sysCfgLock)
            {
                if (_sysCfgOn == null) return;
                _sysCfgOn[tileId] = on;
            }
        }
        private static void SysWatchPollOnce()
        {
            try { SysWatchSeedCache(); } catch { }
            List<int> ids;
            lock (_sysCfgLock) { ids = new List<int>(_sysTileIds); }
            if (ids == null || ids.Count == 0) return;
            foreach (int tileId in ids)
            {
                TileSysState.Sys cur;
                try { cur = TileSysState.Of(tileId); } catch { continue; }
                long until;
                if (_sysSuppressUntil.TryGetValue(tileId, out until))
                {
                    if (DateTime.UtcNow.Ticks < until)
                    {
                        lock (_sysBaseline) { _sysBaseline[tileId] = cur; }
                        continue;
                    }
                    ((System.Collections.IDictionary)_sysSuppressUntil).Remove(tileId);
                }
                TileSysState.Sys prev;
                bool hasPrev;
                lock (_sysBaseline) { hasPrev = _sysBaseline.TryGetValue(tileId, out prev); }
                if (!hasPrev)
                {
                    lock (_sysBaseline) { _sysBaseline[tileId] = cur; }
                    continue;
                }
                if (cur == prev) continue;
                try { System.Threading.Thread.Sleep(150); } catch { }
                try { cur = TileSysState.Of(tileId); } catch { continue; }
                if (cur == prev)
                {
                    lock (_sysBaseline) { _sysBaseline[tileId] = cur; }
                    continue;
                }
                lock (_sysBaseline) { _sysBaseline[tileId] = cur; }
                bool curOn = cur == TileSysState.Sys.Enabled;
                bool prevOff = TileSysState.IsOff(prev);
                bool prevOn = prev == TileSysState.Sys.Enabled;
                if ((curOn && prevOff) || (!curOn && TileSysState.IsOff(cur) && prevOn))
                {
                    bool cfgOn = false;
                    try { cfgOn = SysCfgIsOn(tileId); } catch { }
                    if (curOn == cfgOn)
                    {
                        try { App.WriteAlways("syswatch tile=" + tileId + (curOn ? " 开始菜单打开" : " 开始菜单关闭") + " 与配置一致，只补推"); } catch { }
                        if (curOn && IsRunning && PushOn(Load(), tileId)) { string _e; try { RestoreTile(tileId, Load(), out _e); } catch { } }
                        try { RefreshRuntime(); } catch { }
                        try { FireDynamicChanged(); } catch { }
                    }
                    else
                    {
                        try { App.WriteAlways("syswatch tile=" + tileId + (curOn ? " 开始菜单开，同步应用动态（以开始菜单为准）" : " 开始菜单关，同步回静态（以开始菜单为准）")); } catch { }
                        try { ApplySysToggle(tileId, curOn, cfgOn); } catch { }
                    }
                }
            }
        }
        private static void ApplySysToggle(int tileId, bool on, bool cfgOn)
        {
            string mode = "";
            string err = null;
            try
            {
                var cfg = Load();
                mode = ResolveAnimMode(cfg, tileId);
                if (!IsRunning)
                {
                    if (on)
                    {
                        PutDynamicFlag(cfg, tileId, true);
                        PutPushFlag(cfg, tileId, true);
                        Save(cfg);
                        SysCfgSetOn(tileId, true);
                    }
                    else
                    {
                        PutDynamicFlag(cfg, tileId, false);
                        PutPushFlag(cfg, tileId, false);
                        Save(cfg);
                        SysCfgSetOn(tileId, false);
                    }
                }
                else if (on)
                {
                    if (!cfgOn || !PushOn(cfg, tileId))
                    {
                        PutDynamicFlag(cfg, tileId, true);
                        PutPushFlag(cfg, tileId, true);
                        Save(cfg);
                    }
                    SysCfgSetOn(tileId, true);
                    RestoreTile(tileId, cfg, out err);
                }
                else
                {
                    PutDynamicFlag(cfg, tileId, false);
                    PutPushFlag(cfg, tileId, false);
                    Save(cfg);
                    SysCfgSetOn(tileId, false);
                    MakeStatic(tileId, out err);
                }
            }
            catch (Exception ex) { err = ex.Message; }
            if (!string.IsNullOrEmpty(err))
            {
                try { App.WriteAlways("syswatch 同步失败 tile=" + tileId + (on ? " 切动态" : " 切静态") + "：" + err); } catch { }
            }
            else
            {
            }
            try { RefreshRuntime(); } catch { }
            try { FireDynamicChanged(); } catch { }
        }
        public static void PurgeTile(int tileId, string uid)
        {
            try
            {
                UpdateConfig(c =>
                {
                    string key = "T" + tileId;
                    if (c.Folders != null) c.Folders.Remove(key);
                    if (c.PickedFolders != null) { c.PickedFolders.Remove(key); c.PickedFolders.Remove(tileId.ToString()); }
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
                    return true;
                });
            }
            catch { }
            try
            {
                _lastPushed.TryRemove(tileId, out _); _lastSig.TryRemove(tileId, out _);
                _showNames.TryRemove(tileId, out _);
                lock (_unitDueLock) { _unitDueAt.Remove(tileId); }
            } catch { }
            try { RefreshRuntime(); FireDynamicChanged(); } catch { }
            TileContentStore.RemoveForUid(uid);
        }
        public static bool UpdateConfig(Func<SlideConfig, bool> mutate)
        {
            if (mutate == null) return false;
            lock (_saveLock)
            {
                var c = Load();
                if (LoadFailed && !LoadedFromBackup) return false;
                bool changed;
                try { changed = mutate(c); }
                catch { return false; }
                if (!changed) return true;
                return Save(c);
            }
        }
        private static string ConfigPath => Path.Combine(StudioStore.DataDir, "slides.json");
        private static string BackupPath => ConfigPath + ".bak";
        public static bool LoadFailed { get; private set; }
        public static bool LoadedFromBackup { get; private set; }
        public static string LastLoadError { get; private set; } = "";
        public static SlideConfig Load()
        {
            lock (_saveLock)
            {
                LoadFailed = false;
                LoadedFromBackup = false;
                LastLoadError = "";
                if (!File.Exists(ConfigPath))
                {
                    if (File.Exists(BackupPath)) return LoadFromBackup("配置文件不见了");
                    return new SlideConfig();
                }
                string err = "";
                try
                {
                    var loaded = JsonSerializer.Deserialize<SlideConfig>(File.ReadAllText(ConfigPath))
                                 ?? new SlideConfig();
                    loaded.PlayMode = NormalizePlayMode(loaded.PlayMode);
                    return loaded;
                }
                catch (Exception ex) { err = ex.Message; }
                if (File.Exists(BackupPath))
                {
                    var fromBak = LoadFromBackup(err);
                    if (fromBak != null) return fromBak;
                }
                LoadFailed = true;
                LoadedFromBackup = false;
                LastLoadError = string.IsNullOrEmpty(err) ? "读取失败" : err;
                return new SlideConfig();
            }
        }
        private static SlideConfig LoadFromBackup(string reason)
        {
            try
            {
                if (!File.Exists(BackupPath)) return null;
                var b = JsonSerializer.Deserialize<SlideConfig>(File.ReadAllText(BackupPath));
                if (b == null) return null;
                LoadFailed = true;
                LoadedFromBackup = true;
                LastLoadError = reason ?? "";
                b.PlayMode = NormalizePlayMode(b.PlayMode);
                return b;
            }
            catch { return null; }
        }
        public static bool Save(SlideConfig c)
        {
            if (c == null) return false;
            lock (_saveLock)
            {
                if (LoadFailed && !LoadedFromBackup) return false;
                try
                {
                    string json = JsonSerializer.Serialize(c, new JsonSerializerOptions
                    {
                        WriteIndented = true,
                        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
                    });
                    string err;
                    bool ok = FileIo.WriteAtomic(ConfigPath, json, BackupPath, out err);
                    if (ok)
                    {
                        try
                        {
                            var fi = new FileInfo(ConfigPath);
                            _cfgStampTicks = fi.LastWriteTimeUtc.Ticks;
                            _cfgStampLen = fi.Length;
                        }
                        catch { }
                    }
                    return ok;
                }
                catch { return false; }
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
        public const int MaxImages = 3000;
        public const int MaxDepth = 8;
        public static List<string> ListImages(string folder)
        {
            bool truncated;
            return ListImages(folder, out truncated);
        }
        public static List<string> ListImages(string folder, out bool truncated)
        {
            var list = new List<string>();
            truncated = false;
            if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) return list;
            var visited = new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);
            WalkImages(folder, list, 0, ref truncated, visited);
            list.Sort(StringComparer.OrdinalIgnoreCase);
            if (list.Count > MaxImages)
            {
                list.RemoveRange(MaxImages, list.Count - MaxImages);
                truncated = true;
            }
            return list;
        }
        private static void WalkImages(string dir, List<string> list, int depth, ref bool truncated, System.Collections.Generic.HashSet<string> visited = null)
        {
            if (depth > MaxDepth) { return; }
            if (visited != null)
            {
                string key;
                try { key = Path.GetFullPath(dir); } catch { key = dir; }
                if (!visited.Add(key)) return;
            }
            if (list.Count >= MaxImages) { truncated = true; return; }
            try
            {
                var files = Directory.GetFiles(dir);
                Array.Sort(files, StringComparer.OrdinalIgnoreCase);
                foreach (string f in files)
                {
                    if (!ImageDecode.IsImageExt(f)) continue;
                    if (!ImageDecode.CanDecode(f)) { try { App.Log(Tag + "跳过坏图 " + f); } catch { } continue; }
                    if (list.Count >= MaxImages) { truncated = true; return; }
                    list.Add(f);
                }
                var dirs = Directory.GetDirectories(dir);
                Array.Sort(dirs, StringComparer.OrdinalIgnoreCase);
                foreach (string d in dirs)
                {
                    if (list.Count >= MaxImages) { truncated = true; return; }
                    if (SkipDir(d)) continue;
                    WalkImages(d, list, depth + 1, ref truncated, visited);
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
                if (c.TilePictures != null)
                    foreach (var kv in c.TilePictures)
                        if (kv.Value != null && kv.Value.ValidCount() > 0) return true;
                return HasAnyImages(c);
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
                    if (ImageDecode.IsImageExt(f)) return true;
                foreach (string d in Directory.GetDirectories(dir))
                {
                    if (SkipDir(d)) continue;
                    if (HasImageQuick(d, depth + 1)) return true;
                }
            }
            catch { }
            return false;
        }
        private static void MarkStoppedOnFail(SlideConfig cfg)
        {
            try
            {
                if (cfg != null) cfg.Enabled = false;
                var cur = Load();
                if (LoadFailed && !LoadedFromBackup) return;
                if (cur.Enabled)
                {
                    cur.Enabled = false;
                    Save(cur);
                }
            }
            catch { }
        }
        private static void ColdResetToFirst(bool clearTiles, DateTime now)
        {
            if (clearTiles)
            {
                try
                {
                    foreach (var t in StudioStore.Load().Tiles)
                    {
                        string err;
                        TilePusher.Clear(TilePusher.Aumid(StudioPack.PackageName, t.Id), out err);
                    }
                }
                catch { }
            }
            lock (_engineStateLock)
            {
                _lastPushed.Clear();
                _lastSig.Clear();
                ClearHealQueue();
                _settleIds = null;
                _settlePaths = null;
                _settleAt = DateTime.MinValue;
                _replayIds = null;
                _replayPaths = null;
                _replayAt = DateTime.MinValue;
                lock (_listsLock)
                {
                    if (_units != null)
                        foreach (var u in _units) { u.Cursor = 0; u.Pushed = 0; u.Rounds = 0; u.Done = false; }
                }
                _slotNo = 0;
                _rounds = 0;
                _lastScheduleHour = -1;
                _lastPushAt = DateTime.MinValue;
                _epoch = DateTime.MinValue;
                _beatNextAt = now;
                _resyncNextAt = DateTime.MinValue;
                _beatRetryPending = false;
                _needsResync = true;
                _openSeenAt = now;
                _lastStartOpen = false;
                _closedTicks = 0;
                SaveShownSlot(-1);
            }
        }
        private static void ResetRuntimePositions(SlideConfig cfg, bool menuMode, out bool waitMenu)
        {
            _rounds = 0;
            waitMenu = WaitStartMenu(cfg);
            _slotNo = waitMenu ? NextSlot() : 0;
            if (waitMenu && !cfg.ResetOnOpen)
            {
                try
                {
                    long shown = ReadShownSlot();
                    if (shown >= 0 && shown + 1 > _slotNo) _slotNo = shown + 1;
                    var st = ReadShownTiles();
                    foreach (var kv in st) if (kv.Value + 1 > _slotNo) _slotNo = kv.Value + 1;
                }
                catch { }
            }
            _lastReloadToken = ReadReloadToken();
            _lastStartOpen = menuMode ? false : StartMenuOpen();
            _closedTicks = _lastStartOpen ? 0 : 2;
            _epoch = DateTime.MinValue;
            _beatNextAt = DateTime.MinValue;
            _resyncNextAt = DateTime.MinValue;
            _beatRetryPending = false;
            _openSeenAt = DateTime.MinValue;
            _lastPushAt = DateTime.MinValue;
            _lastPushed.Clear();
            _lastSig.Clear();
            _lastScheduleHour = -1;
            _needsResync = false;
        }
        private static bool AnyTilePackageInstalled()
        {
            try
            {
                if (StudioPack.UseSmallPacks)
                {
                    foreach (var t in StudioStore.Load().Tiles)
                        if (TilePusher.IsTileInstalled(StudioPack.PackageName, t.Id)) return true;
                    return false;
                }
            }
            catch { }
            return TilePusher.IsPackageInstalled(StudioPack.PackageName);
        }
        public static void Start(SlideConfig cfg)
        {
            lock (_engineStateLock)
            {
                StopTimers();
                _cfg = cfg;
                _daemon = false;
                if (!AnyTilePackageInstalled())
                {
                    MarkStoppedOnFail(cfg);
                    Set("容器包未安装，先去主页生成并安装。");
                    return;
                }
                BuildLists(cfg);
                if (PlayableCount == 0)
                {
                    try
                    {
                        var c2 = Load();
                        bool changed = false;
                        foreach (var t in StudioStore.Load().Tiles)
                        {
                            bool has = c2.HasValidPics(t.Id) || FolderImages(c2, t.Id, new Dictionary<string, List<string>>()).Count > 0;
                            if (!has) continue;
                            if (!DynamicOn(c2, t.Id)) { PutDynamicFlag(c2, t.Id, true); changed = true; }
                            if (!PushOn(c2, t.Id)) { PutPushFlag(c2, t.Id, true); changed = true; }
                        }
                        if (changed)
                        {
                            Save(c2);
                            cfg = c2;
                            _cfg = cfg;
                            BuildLists(cfg);
                        }
                    }
                    catch { }
                }
                if (PlayableCount == 0)
                {
                    MarkStoppedOnFail(cfg);
                    Set("暂无可播放图片：先选图或选文件夹，并确认文件存在。");
                    return;
                }
                if (!TakeEngineOwner())
                {
                    cfg.Enabled = true;
                    Save(cfg);
                    RequestReload();
                    Set("常驻进程正在运行，已通知它恢复轮播。");
                    return;
                }
                cfg.Enabled = true;
                Save(cfg);
                ApplyPushOptions(cfg);
                bool menuMode = string.Equals(cfg.Mode, "startmenu", StringComparison.OrdinalIgnoreCase);
                bool waitMenu;
                ResetRuntimePositions(cfg, menuMode, out waitMenu);
                int ms = IntervalMs(cfg);
                _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(Math.Max(100, ms)) };
                _timer.Tick += Tick;
                _timer.Start();
                if (App.DebugLog) App.Log(Tag + "引擎已启动，Enabled 写回 true");
                if (menuMode)
                {
                    Set(StartMessage(cfg, PlayableCount));
                }
                else if (waitMenu)
                {
                    if (_lastStartOpen) QueueForcedTick();
                    Set(StartMessage(cfg, PlayableCount));
                }
                else
                {
                    if (AnimatePeek)
                    {
                        PrimePeekAll(cfg);
                        PrepareOnceAfterPrime();
                    }
                    QueueForcedTick();
                }
            }
        }
        public static void StartDaemon(SlideConfig cfg)
        {
            lock (_engineStateLock)
            {
                StopTimers();
                _daemon = false;
                _cfg = cfg;
                if (!AnyTilePackageInstalled())
                {
                    MarkStoppedOnFail(cfg);
                    BackgroundService.WriteState("error", "容器包没装");
                    return;
                }
                BuildLists(cfg);
                if (PlayableCount == 0)
                {
                    try
                    {
                        var c2 = Load();
                        bool changed = false;
                        foreach (var t in StudioStore.Load().Tiles)
                        {
                            bool has = c2.HasValidPics(t.Id) || FolderImages(c2, t.Id, new Dictionary<string, List<string>>()).Count > 0;
                            if (!has) continue;
                            if (!DynamicOn(c2, t.Id)) { PutDynamicFlag(c2, t.Id, true); changed = true; }
                            if (!PushOn(c2, t.Id)) { PutPushFlag(c2, t.Id, true); changed = true; }
                        }
                        if (changed) { Save(c2); cfg = c2; _cfg = cfg; BuildLists(cfg); }
                    }
                    catch { }
                }
                if (PlayableCount == 0)
                {
                    MarkStoppedOnFail(cfg);
                    BackgroundService.WriteState("error", "没找到可播放的图片");
                    return;
                }
                if (!TakeEngineOwner())
                {
                    BackgroundService.WriteState("idle", "已有另一个进程在跑引擎");
                    return;
                }
                _daemon = true;
                cfg.Enabled = true;
                Save(cfg);
                ApplyPushOptions(cfg);
                bool menuMode = string.Equals(cfg.Mode, "startmenu", StringComparison.OrdinalIgnoreCase);
                bool waitMenu;
                ResetRuntimePositions(cfg, menuMode, out waitMenu);
                int ms = IntervalMs(cfg);
                _threadTimer = new System.Threading.Timer(
                    _ => { try { TickOnce(false); } catch { } },
                    null, ms, ms);
                if (!menuMode)
                {
                    if (waitMenu)
                    {
                        if (_lastStartOpen) QueueForcedTick();
                    }
                    else
                    {
                        if (AnimatePeek)
                        {
                            PrimePeekAll(cfg);
                            PrepareOnceAfterPrime();
                        }
                        QueueForcedTick();
                    }
                }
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
            TilePusher.PeekFixedTag = false;
            TilePusher.PeekIntraMs = Math.Max(0, Math.Min(200, cfg.PeekStepGapMs));
        }
        private static int PushParallelism(SlideConfig cfg)
        {
            int n = cfg != null ? cfg.MaxPushParallel : 64;
            return Math.Max(1, Math.Min(256, n <= 0 ? 64 : n));
        }
        private static int PushParallelismFor(SlideConfig cfg, int count)
        {
            return Math.Max(PushParallelism(cfg), Math.Min(256, Math.Max(1, count)));
        }
        public static void StopDaemon()
        {
            bool wasOwning = _threadTimer != null;
            CancelBeat();
            System.Threading.Volatile.Write(ref _forcedTickQueued, 0);
            if (_threadTimer != null)
            {
                _threadTimer.Dispose();
                _threadTimer = null;
            }
            _daemon = false;
            if (wasOwning)
            {
                WaitForTickIdle(3000);
                ResetToFirstFrame("常驻引擎已停止，磁贴已回到第一张。");
            }
        }
        private static void PrimePeekAll(SlideConfig cfg, Dictionary<int, string> current = null)
        {
            var picked = new Dictionary<int, string>();
            List<PlayUnit> units;
            Dictionary<int, TilePicSet> pics4;
            Dictionary<int, List<string>> perTile;
            SnapshotLists(out units, out pics4, out perTile);
            if (current != null)
            {
                foreach (var kv in current)
                    if (!string.IsNullOrEmpty(kv.Value)) picked[kv.Key] = kv.Value;
            }
            foreach (int id in TargetIds(cfg))
            {
                if (picked.ContainsKey(id)) continue;
                if (!perTile.TryGetValue(id, out var files) || files.Count == 0) continue;
                picked[id] = files[0];
            }
            var picked4 = new Dictionary<int, TilePicSet>();
            var pick4 = new Dictionary<int, SizePick>();
            foreach (var kv in pics4)
            {
                if (!kv.Value.Any) continue;
                string cur = null;
                if (current != null) current.TryGetValue(kv.Key, out cur);
                var pk = MakePick(kv.Value, kv.Key, 0, cur);
                if (string.IsNullOrEmpty(pk.Main)) continue;
                picked4[kv.Key] = kv.Value;
                pick4[kv.Key] = pk;
                if (!picked.ContainsKey(kv.Key)) picked[kv.Key] = pk.Main;
            }
            if (picked.Count == 0) return;
            {
                var warm = new List<string>(picked.Values);
                TilePusher.PreStage(warm);
            }
            var ids4 = new List<int>(picked4.Keys);
            ids4.Sort();
            foreach (int id in ids4)
            {
                string aumid = TilePusher.Aumid(StudioPack.PackageName, id);
                string err;
                var pk = pick4[id];
                string mode = ResolveAnimMode(cfg, id);
                TilePusher.PrimePeekEx(aumid, pk.L, pk.W, pk.M, pk.S, out err, mode);
            }
            var idsF = new List<int>();
            foreach (var kv in picked)
                if (!picked4.ContainsKey(kv.Key)) idsF.Add(kv.Key);
            idsF.Sort();
            foreach (int id in idsF)
            {
                string aumid = TilePusher.Aumid(StudioPack.PackageName, id);
                string err;
                string mode = ResolveAnimMode(cfg, id);
                TilePusher.PrimePeek(aumid, picked[id], out err, mode);
            }
            foreach (var kv in picked) _lastPushed[kv.Key] = kv.Value;
        }
        private static bool ResyncVisible(List<PlayUnit> units,
                                          Dictionary<int, TilePicSet> pics4,
                                          Dictionary<int, List<string>> perTile,
                                          string playMode, DateTime now, int gen)
        {
            long target = _slotNo;
            var ordered = new List<PlayUnit>(units);
            ordered.Sort((a, b) =>
            {
                int ia = a.Ids.Count > 0 ? a.Ids[0] : int.MaxValue;
                int ib = b.Ids.Count > 0 ? b.Ids[0] : int.MaxValue;
                return ia.CompareTo(ib);
            });
            var targets = new List<PushTarget>();
            foreach (var u in ordered)
            {
                if (u.Done) continue;
                int idx = (int)target;
                foreach (int id in u.Ids)
                {
                    TilePicSet set4 = null;
                    List<string> files = null;
                    pics4.TryGetValue(id, out set4);
                    perTile.TryGetValue(id, out files);
                    var t = MakeTarget(id, set4, files, idx);
                    if (t != null) targets.Add(t);
                }
            }
            if (targets.Count == 0)
            {
                _needsResync = false;
                _beatRetryPending = false;
                _resyncNextAt = DateTime.MinValue;
                _beatNextAt = now;
                return false;
            }
            targets.Sort((a, b) => a.Id.CompareTo(b.Id));
            {
                var warm = new List<string>(targets.Count);
                foreach (var t in targets)
                    if (!string.IsNullOrWhiteSpace(t.Path)) warm.Add(t.Path);
                TilePusher.PreStage(warm);
            }
            int ok = 0;
            var pending = new List<int>();
            for (int i = 0; i < targets.Count; i++)
            {
                if (AlreadyAt(targets[i])) ok++;
                else pending.Add(i);
            }
            var peekPos = new List<int>();
            var flipItems = new List<TilePusher.FlipItem>();
            var flipPos = new List<int>();
            foreach (int i in pending)
            {
                var t = targets[i];
                if (ResolveAnimMode(_cfg, t.Id) == "peek")
                {
                    peekPos.Add(i);
                }
                else
                {
                    flipItems.Add(new TilePusher.FlipItem
                    {
                        Aumid = t.Aumid, NewImage = t.Path, TileId = t.Id, ReadyXml = FinalXmlOf(t)
                    });
                    flipPos.Add(i);
                }
            }
            if (peekPos.Count > 0)
            {
                var opt = new System.Threading.Tasks.ParallelOptions
                {
                    MaxDegreeOfParallelism = PushParallelismFor(_cfg, peekPos.Count)
                };
                System.Threading.Tasks.Parallel.For(0, peekPos.Count, opt, k =>
                {
                    var t = targets[peekPos[k]];
                    string pe;
                    var pp = BuildPeekPairFor(t);
                    if (TilePusher.PushPeekOne(pp, "resync", out pe)
                        && gen == System.Threading.Volatile.Read(ref _cancelGen))
                    {
                        MarkPushed(t);
                        System.Threading.Interlocked.Increment(ref ok);
                    }
                });
            }
            if (flipItems.Count > 0)
            {
                string ftag;
                List<int> failed;
                TilePusher.PushFlipBatch(flipItems, out ftag, out failed, null);
                var badSet = new HashSet<int>(failed ?? new List<int>());
                for (int b = 0; b < flipItems.Count; b++)
                {
                    if (badSet.Contains(b)) continue;
                    if (gen != System.Threading.Volatile.Read(ref _cancelGen)) continue;
                    MarkPushed(targets[flipPos[b]]);
                    System.Threading.Interlocked.Increment(ref ok);
                }
            }
            if (gen != System.Threading.Volatile.Read(ref _cancelGen))
            {
                _needsResync = true;
                _beatRetryPending = true;
                return true;
            }
            bool allOk = ok == targets.Count;
            if (allOk)
            {
                SaveShownSlot(target);
                _slotNo = target + 1;
                ClearHealQueue();
                _epoch = now;
                _beatNextAt = now.AddMilliseconds(Math.Max(200, RealBeatMs(_cfg, targets.Count)));
                _needsResync = false;
                _beatRetryPending = false;
                _resyncNextAt = DateTime.MinValue;
                foreach (var u in units) u.Pushed = 0;
                App.Log(Tag + "重新对齐到第 " + target + " 拍：" + ok + "/" + targets.Count
                    + " 块 PlayMode=" + playMode);
            }
            else
            {
                _needsResync = true;
                _beatRetryPending = true;
                try { SaveShownTilesFromLastPushed(target); } catch { }
                int delay = (int)Math.Min(1500L, Math.Max(200L, RealBeatMs(_cfg, targets.Count)));
                _resyncNextAt = now.AddMilliseconds(delay);
                App.Log(Tag + "重新对齐未完成：第 " + target + " 拍 " + ok + "/" + targets.Count
                    + " 块，稍后只补未到位的 PlayMode=" + playMode);
            }
            PlaybackLog.Write("resync", "slot", target, "tiles", targets.Count, "ok", ok,
                "playMode", playMode, "allOk", allOk);
            return true;
        }
        private static List<string> FolderImages(SlideConfig cfg, int tileId, Dictionary<string, List<string>> cache)
        {
            string folder = FolderFor(cfg, tileId);
            if (string.IsNullOrEmpty(folder)) return new List<string>();
            string key;
            try { key = Path.GetFullPath(folder); } catch { key = folder; }
            if (cache.TryGetValue(key, out var cached)) return cached;
            var list = ListImages(folder);
            cache[key] = list;
            return list;
        }
        private static void BuildLists(SlideConfig cfg)
        {
            lock (_listsLock)
            {
                _perTile.Clear();
                _pics4.Clear();
                _units = new List<PlayUnit>();
                var tilesSnap = StudioStore.Load().Tiles;
                _showNames.Clear();
                foreach (var st in tilesSnap)
                {
                    if (st == null) continue;
                    _showNames[st.Id] = st.ShowTileName;
                }
                var folderCache = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
                int playable = 0;
                foreach (var t in tilesSnap)
                {
                    if (SlideQueue.IsQueueMode(cfg, t.Id)) continue;
                    if (!CanPlay(cfg, t.Id)) continue;
                    if (cfg.HasPics(t.Id))
                    {
                        if (cfg.PicsOf(t.Id).ValidCount() > 0) playable++;
                        continue;
                    }
                    if (FolderImages(cfg, t.Id, folderCache).Count > 0) playable++;
                }
                int commonMs = PlayIntervalMs(cfg, playable);
                foreach (var t in tilesSnap)
                {
                    if (SlideQueue.IsQueueMode(cfg, t.Id)) continue;
                    if (!CanPlay(cfg, t.Id)) continue;
                    if (cfg.HasPics(t.Id))
                    {
                        var set = cfg.PicsOf(t.Id);
                        int n = Math.Max(Math.Max(set.PickLength("medium"), set.PickLength("wide")), Math.Max(set.PickLength("large"), set.PickLength("small")));
                        if (n <= 0) continue;
                        _pics4[t.Id] = set;
                        var u4 = new PlayUnit { Mode = UnitMode(cfg, t.Id), IntervalMs = UnitIntervalMs(cfg, t.Id, commonMs), Total = Math.Max(1, n) };
                        u4.Ids.Add(t.Id);
                        _units.Add(u4);
                        continue;
                    }
                    var files = FolderImages(cfg, t.Id, folderCache);
                    if (files.Count == 0) continue;
                    _perTile[t.Id] = files;
                    var u = new PlayUnit { Mode = UnitMode(cfg, t.Id), IntervalMs = UnitIntervalMs(cfg, t.Id, commonMs), Total = Math.Max(1, files.Count) };
                    u.Ids.Add(t.Id);
                    _units.Add(u);
                }
            }
        }
        private static string UnitGroup(SlideConfig cfg, int tileId)
        {
            if (cfg == null || cfg.TileGroups == null) return "";
            return cfg.TileGroups.TryGetValue("T" + tileId, out string g) ? (g ?? "") : "";
        }
        private static string UnitMode(SlideConfig cfg, int tileId)
        {
            string m = null;
            if (cfg != null && cfg.TileMode != null)
                cfg.TileMode.TryGetValue("T" + tileId, out m);
            if (string.IsNullOrWhiteSpace(m))
            {
                string g = UnitGroup(cfg, tileId);
                if (g.Length > 0 && cfg != null && cfg.GroupMode != null)
                    cfg.GroupMode.TryGetValue(g, out m);
            }
            if (string.IsNullOrWhiteSpace(m) && cfg != null) m = cfg.Mode;
            m = (m ?? "loop").Trim().ToLowerInvariant();
            if (m != "once") m = "loop";
            return m;
        }
        private static int UnitIntervalMs(SlideConfig cfg, int tileId, int commonMs)
        {
            int sec = 0;
            if (cfg != null && cfg.TileInterval != null)
                cfg.TileInterval.TryGetValue("T" + tileId, out sec);
            if (sec <= 0 && cfg != null)
            {
                string g = UnitGroup(cfg, tileId);
                if (g.Length > 0 && cfg.GroupInterval != null)
                    cfg.GroupInterval.TryGetValue(g, out sec);
            }
            if (sec <= 0) return commonMs;
            long ms = (long)Math.Max(1, Math.Min(86400, sec)) * 1000;
            return (int)Math.Max(800, Math.Min(86400000L, ms));
        }
        private static void SnapshotLists(out List<PlayUnit> units,
                                          out Dictionary<int, TilePicSet> pics4,
                                          out Dictionary<int, List<string>> perTile)
        {
            lock (_listsLock)
            {
                units = new List<PlayUnit>(_units);
                pics4 = new Dictionary<int, TilePicSet>(_pics4);
                perTile = new Dictionary<int, List<string>>(_perTile);
            }
        }
        private static bool AllUnitsDone()
        {
            lock (_listsLock)
            {
                if (_units == null || _units.Count == 0) return false;
                foreach (var u in _units) if (!u.Done) return false;
                return true;
            }
        }
        private static void PrepareOnceAfterPrime()
        {
            lock (_listsLock)
            {
                foreach (var u in _units)
                {
                    if (!string.Equals(u.Mode, "once", StringComparison.OrdinalIgnoreCase)) continue;
                    u.Total = Math.Max(0, u.Total - 1);
                    u.Rounds = 0;
                    if (u.Total <= 0) u.Done = true;
                }
            }
        }
        private static string ListsSignature(SlideConfig c)
        {
            if (c == null) return "";
            try
            {
                return JsonSerializer.Serialize(new
                {
                    c.Folder,
                    c.Folders,
                    c.TilePictures,
                    c.TilePush,
                    c.TileDynamic,
                    c.TilePlay,
                    c.QueueMode,
                    c.Mode,
                    c.TileMode,
                    c.TileGroups,
                    c.GroupMode,
                    c.TileInterval,
                    c.GroupInterval,
                    c.Groups
                });
            }
            catch { return ""; }
        }
        private static SlideConfig LoadChangedConfig()
        {
            try
            {
                if (!File.Exists(ConfigPath)) return null;
                var fi = new FileInfo(ConfigPath);
                long len = fi.Length;
                long ticks = fi.LastWriteTimeUtc.Ticks;
                if (ticks == _cfgStampTicks && len == _cfgStampLen) return null;
                var disk = Load();
                if (LoadFailed && !LoadedFromBackup) return null;
                _cfgStampTicks = ticks;
                _cfgStampLen = len;
                disk.PlayMode = NormalizePlayMode(disk.PlayMode);
                return disk;
            }
            catch { return null; }
        }
        private static bool WaitCancelable(int ms, int gen)
        {
            int left = Math.Max(0, ms);
            while (left > 0)
            {
                if (gen != System.Threading.Volatile.Read(ref _cancelGen)) return false;
                int step = Math.Min(25, left);
                System.Threading.Thread.Sleep(step);
                left -= step;
            }
            return gen == System.Threading.Volatile.Read(ref _cancelGen);
        }
        private static void CancelBeat()
        {
            System.Threading.Interlocked.Increment(ref _cancelGen);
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
            return false;
        }
        public static bool LiveTileOn(int tileId)
        {
            bool sysOn = false;
            bool known = false;
            try
            {
                var sys = TileSysState.Of(tileId);
                if (sys == TileSysState.Sys.Enabled) { sysOn = true; known = true; }
                else if (TileSysState.IsOff(sys)) { sysOn = false; known = true; }
            }
            catch { }
            if (known)
            {
                return sysOn;
            }
            try { return DynamicOn(Load(), tileId); } catch { return false; }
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
            if (on)
            {
                if (!UpdateConfig(c => { PutPushFlag(c, tileId, true); PutDynamicFlag(c, tileId, true); return true; })) return;
                RefreshRuntime();
                FireDynamicChanged();
                try { string e2; RestoreTile(tileId, Load(), out e2); } catch { }
                return;
            }
            if (!UpdateConfig(c => { PutPushFlag(c, tileId, false); PutDynamicFlag(c, tileId, false); return true; })) return;
            ClearHealQueue();
            RefreshRuntime();
            FireDynamicChanged();
        }
        public static void SetPushAll(bool on)
        {
            if (!UpdateConfig(c =>
            {
                foreach (var t in StudioStore.Load().Tiles) { PutPushFlag(c, t.Id, on); PutDynamicFlag(c, t.Id, on); }
                return true;
            })) return;
            if (!on)
            {
                ClearHealQueue();
                _settleIds = null; _settlePaths = null; _settleAt = DateTime.MinValue;
                _replayIds = null; _replayPaths = null; _replayAt = DateTime.MinValue;
            }
            RefreshRuntime();
            FireDynamicChanged();
        }
        public static bool SyncCfgFromSys(int tileId, out string why)
        {
            why = "";
            try
            {
                var sys = TileSysState.Of(tileId);
                bool on;
                if (sys == TileSysState.Sys.Enabled) on = true;
                else if (TileSysState.IsOff(sys)) on = false;
                else { why = TileSysState.SysText(sys); return false; }
                var c = Load();
                if (LoadFailed && !LoadedFromBackup) { why = "配置读不到"; return false; }
                if (on)
                {
                    if (!DynamicOn(c, tileId) || !PushOn(c, tileId))
                    {
                        PutDynamicFlag(c, tileId, true);
                        PutPushFlag(c, tileId, true);
                    }
                    else return true;
                }
                else
                {
                    if (DynamicOn(c, tileId) || PushOn(c, tileId))
                    {
                        PutDynamicFlag(c, tileId, false);
                        PutPushFlag(c, tileId, false);
                    }
                    else return true;
                }
                if (!Save(c)) { why = "保存失败：" + (StudioStore.LastSaveError ?? ""); return false; }
                SysCfgSetOn(tileId, on);
                return true;
            }
            catch (Exception ex) { why = ex.Message; return false; }
        }
        public static void RestoreTileForTilesPage(int tileId, out string error)
        {
            var c = Load();
            RestoreTile(tileId, c, out error);
        }
        public static void MarkNewTileStatic(int tileId)
        {
            if (!UpdateConfig(c => { PutDynamicFlag(c, tileId, false); PutPushFlag(c, tileId, false); return true; })) return;
            SysCfgSetOn(tileId, false);
            try { NoteSysBaseline(tileId); } catch { }
            RefreshRuntime();
            FireDynamicChanged();
        }
        public static void SetDynamicFromSystem(int tileId, bool on)
        {
            var c = Load();
            bool prev = DynamicOn(c, tileId);
            string sysWhy;
            bool sysOk = on ? TileSysState.TryEnable(tileId, out sysWhy) : TileSysState.TryDisable(tileId, out sysWhy);
            if (!sysOk)
            {
                LastNote = (on ? "开动态" : "关动态") + "失败：系统开关没改成（" + (string.IsNullOrWhiteSpace(sysWhy) ? TileSysState.SysText(TileSysState.Of(tileId)) : sysWhy) + "）。";
                try { App.WriteAlways("[switch] 磁贴管理 tile=" + tileId + (on ? " 开动态" : " 关动态") + " 改系统开关失败：" + sysWhy); } catch { }
                return;
            }
            try { SuppressSysWatch(tileId); } catch { }
            string pushErr = null;
            try { if (on) RestoreTile(tileId, c, out pushErr); else MakeStatic(tileId, out pushErr); } catch (Exception ex) { pushErr = ex.Message; }
            PutDynamicFlag(c, tileId, on);
            PutPushFlag(c, tileId, on);
            if (!Save(c))
            {
                LastNote = "切换失败：保存动态标记失败：" + (StudioStore.LastSaveError ?? "");
                return;
            }
            SysCfgSetOn(tileId, on);
            if (!string.IsNullOrEmpty(pushErr))
            {
                LastNote = (on ? "开动态" : "关动态") + "已改开关，这块没推图（" + pushErr + "）。";
                try { App.WriteAlways("[switch] 磁贴管理 tile=" + tileId + " 开关已改，没推图：" + pushErr); } catch { }
            }
            else LastNote = "";
            try { NoteSysBaseline(tileId); } catch { }
            RefreshRuntime();
            FireDynamicChanged();
        }
        public static void SetDynamic(int tileId, bool on)
        {
            var c = Load();
            if (LoadFailed && !LoadedFromBackup) return;
            bool prev = DynamicOn(c, tileId);
            string err = null;
            LastNote = "";
            LastNote = "";
            string pushErr = null;
            string enWhy = "";
            if (on)
            {
                var sys0 = TileSysState.Sys.Unknown;
                try { sys0 = TileSysState.Of(tileId); } catch { }
                if (TileSysState.IsOff(sys0))
                    enWhy = "开始菜单里这块的动态磁贴还关着，请在开始菜单右键打开后再切动态：";
                RestoreTile(tileId, c, out pushErr);
            }
            else MakeStatic(tileId, out pushErr);
            PutDynamicFlag(c, tileId, on);
            PutPushFlag(c, tileId, on);
            if (!Save(c)) err = "保存动态标记失败：" + (StudioStore.LastSaveError ?? "");
            if (err == null)
            {
                SysCfgSetOn(tileId, on);
                if (on && !string.IsNullOrEmpty(enWhy))
                    LastNote = string.IsNullOrEmpty(LastNote) ? (enWhy + TileSysState.SysText(TileSysState.Of(tileId)) + "。") : (LastNote + " " + enWhy + TileSysState.SysText(TileSysState.Of(tileId)) + "。");
            }
            if (err != null)
            {
                PutDynamicFlag(c, tileId, prev);
                PutPushFlag(c, tileId, prev);
                Save(c);
                SysCfgSetOn(tileId, prev);
                LastNote = "切换失败：" + err;
                try { App.WriteAlways("切换失败 tile=" + tileId + (on ? " 切动态" : " 切静态") + "：" + err); } catch { }
            }
            else
            {
                if (!string.IsNullOrEmpty(pushErr))
                {
                    string warn = "动态层补推失败（" + pushErr + "），系统动态磁贴开关已" + (on ? "打开" : "关闭") + "。";
                    LastNote = string.IsNullOrEmpty(LastNote) ? warn : (LastNote + " " + warn);
                    try { App.WriteAlways("[switch] tile=" + tileId + (on ? " 切动态" : " 切静态") + "已保存；" + warn); } catch { }
                }
                try
                {
                    App.WriteAlways("[switch] tile=" + tileId + (on ? " 应用内切动态：请以开始菜单开关为准；开始菜单已开则显示通知层动态组" : " 应用内切静态：请以开始菜单开关为准；开始菜单已关则回落包内静态组") + "（不重打小包）");
                }
                catch { }
            }
            RefreshRuntime();
            FireDynamicChanged();
        }
        private static void RestoreTile(int tileId, SlideConfig c, out string error)
        {
            error = null;
            string aumid = TilePusher.Aumid(StudioPack.PackageName, tileId);
            if (SlideQueue.IsQueueMode(c, tileId))
            {
                var slots = new System.Collections.Generic.List<string>();
                foreach (var p in SlideQueue.Slots(c, tileId))
                    if (!string.IsNullOrWhiteSpace(p) && System.IO.File.Exists(p)) slots.Add(p);
                if (slots.Count > 0)
                {
                    try
                    {
                        string qerr = SlideQueue.PushAsync(tileId, slots).GetAwaiter().GetResult();
                        if (!string.IsNullOrEmpty(qerr))
                        {
                            error = "队列模式恢复失败：" + qerr;
                            try { App.WriteAlways("[queue] 切动态恢复队列失败 tile=" + tileId + "：" + qerr); } catch { }
                        }
                    }
                    catch (Exception ex)
                    {
                        error = "队列模式恢复失败：" + ex.GetType().Name + "：" + ex.Message;
                        try { App.WriteAlways("[queue] 切动态恢复队列异常 tile=" + tileId + "：" + ex.Message); } catch { }
                    }
                    return;
                }
            }
            var t = StudioStore.Load().Find(tileId);
            if (t != null)
            {
                string rL = UserPic(t.Large), rW = UserPic(t.Wide), rM = UserPic(t.Medium), rS = UserPic(t.Small);
                if (string.IsNullOrEmpty(rL) && string.IsNullOrEmpty(rW) && string.IsNullOrEmpty(rM) && string.IsNullOrEmpty(rS))
                {
                    string _first = null;
                    try { _first = FirstImageFor(c, tileId); } catch { }
                    if (!string.IsNullOrWhiteSpace(_first) && File.Exists(_first)) { rM = _first; rL = _first; rW = _first; rS = _first; }
                }
                string eL = rL, eW = rW, eM = rM, eS = rS;
                string err3 = null;
                {
                    string mode = ResolveAnimMode(c, tileId);
                    if (!string.IsNullOrWhiteSpace(mode) && mode.Equals("peek", System.StringComparison.OrdinalIgnoreCase))
                    {
                        string pkImg = !string.IsNullOrEmpty(eM) ? eM : (!string.IsNullOrEmpty(eL) ? eL : (!string.IsNullOrEmpty(eW) ? eW : eS));
                        string perr;
                        if (!PushCurrentSizeMode(aumid, tileId, pkImg, mode, out perr)) err3 = perr;
                    }
                    else
                    {
                        err3 = TilePusher.PushToggleFlip(aumid, eL, eW, eM, eS, t.ShowTileName, tileId, "TOGGLE");
                    }
                }
                if (err3 == null)
                {
                    string mark = !string.IsNullOrEmpty(rM) ? rM : (!string.IsNullOrEmpty(rL) ? rL : rW);
                    if (!string.IsNullOrEmpty(mark)) _lastPushed[tileId] = mark;
                    return;
                }
                error = err3;
            }
            else error = "没有这块磁贴";
        }
        public static void SetAllDynamicFromSystem(bool on)
        {
            var tiles = StudioStore.Load().Tiles;
            var failedIds = new HashSet<int>();
            var reasons = new List<string>();
            try { SuppressSysWatchAll(10); } catch { }
            foreach (var t in tiles)
            {
                string why;
                bool ok = on ? TileSysState.TryEnable(t.Id, out why) : TileSysState.TryDisable(t.Id, out why);
                if (!ok) { failedIds.Add(t.Id); reasons.Add("T" + t.Id + "：" + (string.IsNullOrWhiteSpace(why) ? "系统开关没改成" : why)); }
            }
            var c = Load();
            var prevOn = new Dictionary<int, bool>();
            foreach (var t in tiles) prevOn[t.Id] = DynamicOn(c, t.Id);
            foreach (var t in tiles)
            {
                if (failedIds.Contains(t.Id)) continue;
                PutDynamicFlag(c, t.Id, on);
                PutPushFlag(c, t.Id, on);
                SysCfgSetOn(t.Id, on);
            }
            Save(c);
            foreach (var t in tiles)
            {
                if (failedIds.Contains(t.Id)) continue;
                string e;
                if (on) RestoreTile(t.Id, c, out e); else MakeStatic(t.Id, out e);
                if (!string.IsNullOrEmpty(e))
                {
                    try { App.WriteAlways("[switch] 全部" + (on ? "动态" : "静态") + " T" + t.Id + " 开关已改，没推图：" + e); } catch { }
                }
            }
            Save(c);
            try { ReseedSysWatch(); } catch { }
            LastNote = failedIds.Count > 0 ? ((on ? "全部动态" : "全部静态") + "有失败：" + string.Join("；", reasons) + "。") : "";
            try { App.WriteAlways("[switch] 托盘全部" + (on ? "动态" : "静态") + " 已改系统开关" + (failedIds.Count > 0 ? "，失败 " + failedIds.Count + " 块：" + string.Join("；", reasons) : "，全部成功")); } catch { }
            RefreshRuntime();
            FireDynamicChanged();
        }
        public static void SetDynamicAll(bool on)
        {
            var c = Load();
            var tiles = StudioStore.Load().Tiles;
            if (LoadFailed && !LoadedFromBackup) return;
            foreach (var t in tiles)
            {
                PutDynamicFlag(c, t.Id, on);
                PutPushFlag(c, t.Id, on);
            }
            Save(c);
            LastNote = "";
            int blocked = 0, fixedOk = 0, userOff = 0, policyOff = 0, noHandler = 0, unknown = 0;
            string firstWhy = "";
            foreach (var t in tiles)
            {
                if (!on) continue;
                var sys = TileSysState.Of(t.Id);
                if (sys == TileSysState.Sys.Enabled) continue;
                if (sys == TileSysState.Sys.Disabled)
                {
                    fixedOk++;
                    continue;
                }
                if (sys == TileSysState.Sys.DisabledForUser) userOff++;
                else if (sys == TileSysState.Sys.DisabledByPolicy) policyOff++;
                else if (sys == TileSysState.Sys.NoHandler) noHandler++;
                else unknown++;
            }
            var opt = new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = 8 };
            int offOk = 0, offFail = 0;
            string offWhy = "";
            int enFail = 0;
            string enWhyAll = "";
            var failedIds = new System.Collections.Concurrent.ConcurrentBag<int>();
            var failWhy = new System.Collections.Concurrent.ConcurrentDictionary<int, string>();
            System.Threading.Tasks.Parallel.ForEach(tiles, opt, t =>
            {
                string e;
                if (on)
                {
                    RestoreTile(t.Id, c, out e);
                }
                else MakeStatic(t.Id, out e);
                if (!string.IsNullOrEmpty(e)) { failedIds.Add(t.Id); failWhy[t.Id] = e; }
            });
            if (!failedIds.IsEmpty)
            {
                foreach (var fid in failedIds) { PutDynamicFlag(c, fid, !on); PutPushFlag(c, fid, !on); }
                Save(c);
                var fl = new List<int>(failedIds); fl.Sort();
                enFail = fl.Count;
                var fb = new System.Text.StringBuilder(); fb.Append("失败块：");
                for (int i = 0; i < fl.Count; i++) { if (i > 0) fb.Append("、"); fb.Append("T").Append(fl[i]).Append("(").Append(failWhy.TryGetValue(fl[i], out var w0) ? w0 : "未知原因").Append(")"); }
                enWhyAll = fb.ToString();
                try { App.WriteAlways("[switch] 全部" + (on ? "开" : "关") + "动态有失败，已回滚配置：" + enWhyAll); } catch { }
            }
            if (on)
            {
                var parts = new List<string>();
                if (fixedOk > 0) parts.Add("其中 " + fixedOk + " 块之前被系统关掉了，已经自动帮你打开");
                if (blocked > 0) parts.Add(blocked + " 块被系统关掉后自动恢复失败" + (firstWhy.Length > 0 ? "（" + firstWhy + "）" : ""));
                if (userOff > 0) parts.Add(userOff + " 块因系统通知设置对当前用户关闭，需要你在系统设置里手动打开");
                if (policyOff > 0) parts.Add(policyOff + " 块被系统策略或应用清单禁止");
                if (noHandler > 0) parts.Add(noHandler + " 块在系统里没有通知项，请重新生成并安装容器包");
                if (unknown > 0) parts.Add(unknown + " 块读不到系统开关状态");
                if (enFail > 0) parts.Add(enFail + " 块的系统动态磁贴开关没打开" + (enWhyAll.Length > 0 ? "（" + enWhyAll + "）" : ""));
                if (parts.Count > 0) LastNote = string.Join("；", parts) + "。";
            }
            else
            {
                try { App.WriteAlways("[switch] 全切静态（应用内配置；开始菜单开关以各块右键为准）"); } catch { }
            }
            RefreshRuntime();
            FireDynamicChanged();
        }
        private static void MakeStatic(int tileId, out string error)
        {
            error = null;
            try
            {
                var t = StudioStore.Load().Find(tileId);
                if (t == null) { error = "没有这块磁贴"; return; }
                string aumid = TilePusher.Aumid(StudioPack.PackageName, tileId);
                string sL = UserPic(t.StaticLarge), sW = UserPic(t.StaticWide), sM = UserPic(t.StaticMedium), sS = UserPic(t.StaticSmall);
                if (!string.IsNullOrEmpty(sL) || !string.IsNullOrEmpty(sW) || !string.IsNullOrEmpty(sM) || !string.IsNullOrEmpty(sS))
                {
                    string xml = TilePusher.BuildXml(sL, sW, sM, sS, "", t.ShowTileName, tileId);
                    string e2;
                    if (!TilePusher.PushRawTagged(aumid, xml, "static_" + tileId, out e2)) { error = e2; return; }
                    return;
                }
                string e3;
                if (!TilePusher.Clear(aumid, out e3)) error = e3;
            }
            catch (Exception ex) { error = ex.Message; }
        }
        public static bool RestoreSaved(int tileId, out string error)
        {
            return PushDynamicLayer(tileId, out error);
        }
        private static bool StagedImagesAlive(string xml) { return StagedImagesAlive(xml, 0); }
        private static bool StagedImagesAlive(string xml, int tileId)
        {
            try
            {
                string fam = StudioPack.PackageName + "_" + TilePusher.CertHash;
                try { if (StudioPack.UseSmallPacks && tileId > 0) fam = StudioPack.TilePackageName(tileId) + "_" + TilePusher.CertHash; } catch { }
                string localState = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "Packages", fam, "LocalState");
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
        private static bool EnsureBlankPics(int tileId, out string sq, out string wide)
        {
            sq = ""; wide = "";
            try
            {
                string dir = Path.Combine(StudioStore.DataDir, "tiles", "T" + tileId);
                string s = Path.Combine(dir, "solid_sq.png");
                string w = Path.Combine(dir, "solid_wide.png");
                if (File.Exists(s) && File.Exists(w) && new FileInfo(s).Length > 0 && new FileInfo(w).Length > 0)
                {
                    sq = s; wide = w;
                    return true;
                }
                string s2, w2;
                if (!AppIcon.WriteBlank(dir, out s2, out w2)) return false;
                if (string.IsNullOrEmpty(s2) || string.IsNullOrEmpty(w2)) return false;
                if (!File.Exists(s2) || !File.Exists(w2)) return false;
                sq = s2; wide = w2;
                return true;
            }
            catch { return false; }
        }
        public static bool PushDynamicLayer(int tileId, out string error)
        {
            error = null;
            var t = StudioStore.Load().Find(tileId);
            if (t == null) { error = "没有这块磁贴"; return false; }
            string aumid = TilePusher.Aumid(StudioPack.PackageName, tileId);
            string l = UserPic(t.Large), w = UserPic(t.Wide);
            string m = UserPic(t.Medium), s = UserPic(t.Small);
            if (l == "" && w == "" && m == "" && s == "")
            {
                return TilePusher.Clear(aumid, out error);
            }
            {
                string m1 = ResolveAnimMode(Load(), tileId);
                if (!string.IsNullOrWhiteSpace(m1) && m1.Equals("peek", System.StringComparison.OrdinalIgnoreCase))
                {
                    string pkImg1 = !string.IsNullOrEmpty(m) ? m : (!string.IsNullOrEmpty(l) ? l : (!string.IsNullOrEmpty(w) ? w : s));
                    string perr1;
                    bool okP1 = PushCurrentSizeMode(aumid, tileId, pkImg1, m1, out perr1);
                    error = okP1 ? null : perr1;
                    return okP1;
                }
            }
            error = TilePusher.PushToggleFlip(aumid, l, w, m, s, t.ShowTileName, tileId, "RESTOREDYN");
            return error == null;
        }
        public static bool RestoreOriginal(int tileId, out string error)
        {
            return PushDynamicLayer(tileId, out error);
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
                try { lock (_sysCfgLock) { foreach (var _id2 in _sysTileIds) _sysCfgOn[_id2] = DynamicOn(c, _id2); } } catch { }
                if (!IsRunning) { _cfg = c; return; }
                CancelBeat();
                WaitForTickIdle(3000);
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
            bool wasRunning = IsRunning;
            ColdResetToFirst(false, DateTime.Now);
            try { RequestReload(); } catch { }
            if (!wasRunning)
            {
                var cfg = Load();
                if (LoadFailed && !LoadedFromBackup)
                {
                    Set("幻灯片配置读取失败，先修复 slides.json 或它的 .bak 副本。");
                    return;
                }
                Start(cfg);
                return;
            }
            Set("已清干净 " + cleared + "/" + tiles.Count + " 块磁贴，下一拍从第一张重新开始。");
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
        private static string ReadReloadToken()
        {
            try
            {
                string path = Path.Combine(StudioStore.DataDir, "reload.cmd");
                return File.Exists(path) ? File.ReadAllText(path).Trim() : null;
            }
            catch { return null; }
        }
        private static string ShownSlotPath => Path.Combine(StudioStore.DataDir, "shown.slot");
        private static long ReadShownSlot()
        {
            try
            {
                string path = ShownSlotPath;
                if (File.Exists(path))
                {
                    long v;
                    if (long.TryParse(File.ReadAllText(path).Trim(), out v) && v >= 0) return v;
                }
            }
            catch { }
            return -1;
        }
        private static long NextSlot()
        {
            long shown = ReadShownSlot();
            return shown >= 0 ? shown + 1 : 0;
        }
        private static void SaveShownSlot(long slot)
        {
            try { File.WriteAllText(ShownSlotPath, slot.ToString()); } catch { }
        }
        private static string ShownTilePath => Path.Combine(StudioStore.DataDir, "shown.tiles");
        private static System.Collections.Generic.Dictionary<int, long> ReadShownTiles()
        {
            var d = new System.Collections.Generic.Dictionary<int, long>();
            try
            {
                string path = ShownTilePath;
                if (!File.Exists(path)) return d;
                foreach (var line in File.ReadAllLines(path))
                {
                    if (string.IsNullOrWhiteSpace(line)) continue;
                    var parts = line.Split('=');
                    if (parts.Length != 2) continue;
                    int id; long slot;
                    if (int.TryParse(parts[0].Trim().TrimStart('T'), out id) && long.TryParse(parts[1].Trim(), out slot))
                        d[id] = slot;
                }
            }
            catch { }
            return d;
        }
        private static void SaveShownTile(int tileId, long slot)
        {
            try
            {
                var d = ReadShownTiles();
                d[tileId] = slot;
                var sb = new System.Text.StringBuilder();
                foreach (var kv in d) sb.Append("T").Append(kv.Key).Append("=").Append(kv.Value).AppendLine();
                File.WriteAllText(ShownTilePath, sb.ToString());
            }
            catch { }
        }
        private static void SaveShownTilesFromLastPushed(long slot)
        {
            try
            {
                var d = ReadShownTiles();
                foreach (var kv in _lastPushed) if (!string.IsNullOrWhiteSpace(kv.Value)) d[kv.Key] = slot;
                var sb = new System.Text.StringBuilder();
                foreach (var kv in d) sb.Append("T").Append(kv.Key).Append("=").Append(kv.Value).AppendLine();
                File.WriteAllText(ShownTilePath, sb.ToString());
            }
            catch { }
        }
        private static bool WaitStartMenu(SlideConfig cfg)
        {
            return cfg != null && cfg.OnlyStartMenu && cfg.Mode != "startmenu" && AnimatePeek;
        }
        private static void StopTimers()
        {
            CancelBeat();
            System.Threading.Volatile.Write(ref _forcedTickQueued, 0);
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
            _settleIds = null; _settlePaths = null; _settleAt = DateTime.MinValue;
            _replayIds = null; _replayPaths = null; _replayAt = DateTime.MinValue;
            ClearHealQueue();
        }
        public static void Stop()
        {
            WaitForTickIdle(5000);
            lock (_engineStateLock)
            {
                StopTimers();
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
                Set("已停止。");
            }
            WaitForTickIdle(3000);
            ResetToFirstFrame("已停止，磁贴已回到第一张。");
        }
        public static void ResetToFirstFrame(string note = null)
        {
            try
            {
                var cfg = Load();
                if (LoadFailed && !LoadedFromBackup) return;
                var ids = new List<int>();
                var paths = new List<string>();
                foreach (var t in StudioStore.Load().Tiles)
                {
                    string p = FirstImageFor(cfg, t.Id);
                    if (string.IsNullOrWhiteSpace(p)) continue;
                    ids.Add(t.Id);
                    paths.Add(p);
                }
                if (ids.Count == 0)
                {
                    SaveShownSlot(0);
                    if (!string.IsNullOrEmpty(note)) Set(note);
                    return;
                }
                int ok = 0;
                var opt = new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = PushParallelismFor(cfg, ids.Count) };
                System.Threading.Tasks.Parallel.For(0, ids.Count, opt, i =>
                {
                    string aumid = TilePusher.Aumid(StudioPack.PackageName, ids[i]);
                    string e0;
                    if (PushCurrentSize(aumid, ids[i], paths[i], out e0))
                        System.Threading.Interlocked.Increment(ref ok);
                    else
                        PlaybackLog.Write("reset_fail", "tile", ids[i], "error", e0 ?? "");
                });
                if (ok == ids.Count) SaveShownSlot(0);
                PlaybackLog.Write("reset", "tiles", ids.Count, "ok", ok);
                App.Log(Tag + "死亡机制：已把 " + ok + "/" + ids.Count + " 块推回第一张");
                if (!string.IsNullOrEmpty(note))
                    Set(ok == ids.Count ? note
                        : "已停止，但有 " + (ids.Count - ok) + " 块磁贴没回到第一张，下次开始会从上次成功的位置继续。");
            }
            catch { }
        }
        private struct SizePick
        {
            public string L, W, M, S, Main;
            public int OvL, OvW, OvM, OvS;
            public string FitL, FitW, FitM, FitS;
        }
        private sealed class PushTarget
        {
            public int Id;
            public string Aumid;
            public TilePicSet Set;
            public List<string> Files;
            public int Slot;
            public SizePick Pick;
            public string Path;
            public string FinalXml;
            public bool ShowName;
        }
        private static SizePick MakePick(TilePicSet st, int tileId, int tick, string fixedImg = null)
        {
            var pk = new SizePick();
            if (!string.IsNullOrWhiteSpace(fixedImg))
            {
                pk.L = fixedImg; pk.W = fixedImg; pk.M = fixedImg; pk.S = fixedImg; pk.Main = fixedImg;
                pk.FitL = "cover"; pk.FitW = "cover"; pk.FitM = "cover"; pk.FitS = "cover";
                return pk;
            }
            if (st == null) return pk;
            string mImg = st.Pick("medium", tick);
            string wImg = st.Pick("wide", tick);
            string lImg = st.Pick("large", tick);
            string sImg = st.Pick("small", tick);
            if (string.IsNullOrWhiteSpace(mImg) && string.IsNullOrWhiteSpace(wImg) && string.IsNullOrWhiteSpace(lImg) && string.IsNullOrWhiteSpace(sImg)) return pk;
            if (string.IsNullOrWhiteSpace(mImg)) mImg = "";
            if (string.IsNullOrWhiteSpace(wImg)) wImg = "";
            if (string.IsNullOrWhiteSpace(lImg)) lImg = "";
            if (string.IsNullOrWhiteSpace(sImg)) sImg = "";
            var pm = st.ParamOf("medium");
            var pw = st.ParamOf("wide");
            var pl = st.ParamOf("large");
            var ps = st.ParamOf("small");
            int om = pm.Enabled ? pm.Overlay : 0;
            int ow = pw.Enabled ? pw.Overlay : 0;
            int ol = pl.Enabled ? pl.Overlay : 0;
            int os = ps.Enabled ? ps.Overlay : 0;
            string fm = pm.Fit == "contain" ? "contain" : "cover";
            string fw = pw.Fit == "contain" ? "contain" : "cover";
            string fl = pl.Fit == "contain" ? "contain" : "cover";
            string fs = ps.Fit == "contain" ? "contain" : "cover";
            pk.M = mImg; pk.L = lImg; pk.S = sImg; pk.W = wImg; pk.Main = !string.IsNullOrWhiteSpace(mImg) ? mImg : (!string.IsNullOrWhiteSpace(lImg) ? lImg : (!string.IsNullOrWhiteSpace(wImg) ? wImg : sImg));
            pk.OvL = ol; pk.OvM = om; pk.OvS = os; pk.OvW = ow;
            pk.FitL = fl; pk.FitM = fm; pk.FitS = fs; pk.FitW = fw;
            return pk;
        }
        private static PushTarget MakeTarget(int id, TilePicSet set, List<string> files, int slot)
        {
            string aumid = TilePusher.Aumid(StudioPack.PackageName, id);
            if (set != null && set.Any)
            {
                var pk = MakePick(set, id, slot);
                if (string.IsNullOrWhiteSpace(pk.Main)) return null;
                return new PushTarget
                {
                    Id = id, Aumid = aumid, Set = set, Files = files,
                    Slot = slot, Pick = pk, Path = pk.Main, ShowName = ShowNameOf(id)
                };
            }
            if (files == null || files.Count == 0) return null;
            string p = files[Mod(slot, files.Count)];
            if (string.IsNullOrWhiteSpace(p)) return null;
            var fpk = new SizePick
            {
                L = p, W = p, M = p, S = p, Main = p,
                FitL = "cover", FitW = "cover", FitM = "cover", FitS = "cover"
            };
            return new PushTarget
            {
                Id = id, Aumid = aumid, Set = null, Files = files,
                Slot = slot, Pick = fpk, Path = p, ShowName = ShowNameOf(id)
            };
        }
        private static SizePick OldPickFor(PushTarget t, int oldSlot)
        {
            var empty = new SizePick();
            if (t == null || oldSlot < 0) return empty;
            if (t.Set != null && t.Set.Any) return MakePick(t.Set, t.Id, oldSlot);
            if (t.Files == null || t.Files.Count == 0) return empty;
            string p = t.Files[Mod(oldSlot, t.Files.Count)];
            if (string.IsNullOrWhiteSpace(p)) return empty;
            return new SizePick
            {
                L = p, W = p, M = p, S = p, Main = p,
                FitL = "cover", FitW = "cover", FitM = "cover", FitS = "cover"
            };
        }
        private static string FinalXmlOf(PushTarget t)
        {
            if (!string.IsNullOrEmpty(t.FinalXml)) return t.FinalXml;
            var pk = t.Pick;
            if (t.Set != null && !string.IsNullOrWhiteSpace(pk.Main))
            {
                t.FinalXml = TilePusher.BuildXmlFrameEx(
                    pk.L, pk.W, pk.M, pk.S, false,
                    pk.OvL, pk.OvW, pk.OvM, pk.OvS,
                    pk.FitL, pk.FitW, pk.FitM, pk.FitS, null, t.ShowName, t.Id);
            }
            else
            {
                t.FinalXml = TilePusher.BuildXmlFrameEx(
                    t.Path, t.Path, t.Path, t.Path, false,
                    0, 0, 0, 0, "cover", "cover", "cover", "cover", null, t.ShowName, t.Id);
            }
            return t.FinalXml;
        }
        private static string BuildPeekFrameFor(PushTarget t, SizePick oldPk)
        {
            var np = t.Pick;
            return TilePusher.BuildPeekPairEx(
                oldPk.L, oldPk.W, oldPk.M, oldPk.S, np.L, np.W, np.M, np.S,
                np.OvL, np.OvW, np.OvM, np.OvS,
                np.FitL, np.FitW, np.FitM, np.FitS);
        }
        private static string PeekSettleXmlOf(PushTarget t)
        {
            var pk = t.Pick;
            string m = string.IsNullOrWhiteSpace(pk.M) ? t.Path : pk.M;
            string w = string.IsNullOrWhiteSpace(pk.W) ? m : pk.W;
            return TilePusher.BuildPeekSettleXml(pk.L, pk.W, pk.M, pk.S, pk.FitL, pk.FitW, pk.FitM, pk.FitS);
        }
        private static TilePusher.PeekPair BuildPeekPairFor(PushTarget t)
        {
            string old = null;
            _lastPushed.TryGetValue(t.Id, out old);
            if (string.IsNullOrWhiteSpace(old)) old = t.Path;
            var np = t.Pick;
            string frameXml;
            if (!SamePath(old, t.Path))
            {
                var oldPk = OldPickFor(t, t.Slot - 1);
                if (string.IsNullOrWhiteSpace(oldPk.Main) || !SamePath(oldPk.Main, old))
                {
                    oldPk = new SizePick
                    {
                        L = old, W = old, M = old, S = old, Main = old,
                        FitL = "cover", FitW = "cover", FitM = "cover", FitS = "cover"
                    };
                }
                frameXml = BuildPeekFrameFor(t, oldPk);
            }
            else
            {
                frameXml = TilePusher.BuildPeekPairEx(
                    old, old, old, old, np.L, np.W, np.M, np.S, np.OvL, np.OvW, np.OvM, np.OvS,
                    np.FitL, np.FitW, np.FitM, np.FitS);
            }
            return new TilePusher.PeekPair
            {
                Aumid = t.Aumid, OldImage = old, NewImage = t.Path,
                TileId = t.Id, Mode = "peek", ReadyXml = PeekSettleXmlOf(t),
                FrameXml = frameXml
            };
        }
        private static string TargetSig(PushTarget t)
        {
            if (t.Set != null && !string.IsNullOrWhiteSpace(t.Pick.Main))
            {
                var pk = t.Pick;
                return ResolveAnimMode(_cfg, t.Id) + "|" + pk.L + "|" + pk.M + "|" + pk.W + "|" + pk.S + "|" + pk.OvL + "|" + pk.OvM + "|" + pk.OvW + "|" + pk.OvS + "|" + pk.FitL + "|" + pk.FitM + "|" + pk.FitW + "|" + pk.FitS + "|sn" + (t.ShowName ? "1" : "0");
            }
            return ResolveAnimMode(_cfg, t.Id) + "|" + (t.Path ?? "") + "|sn" + (t.ShowName ? "1" : "0");
        }
        private static bool SamePath(string a, string b)
        {
            return !string.IsNullOrWhiteSpace(a) && string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
        }
        private static void MarkPushed(PushTarget t)
        {
            _lastPushed[t.Id] = t.Path;
            _lastSig[t.Id] = TargetSig(t);
            try { SaveShownTile(t.Id, _slotNo); } catch { }
        }
        private static bool AlreadyAt(PushTarget t)
        {
            if (t == null) return false;
            string sig;
            if (!_lastSig.TryGetValue(t.Id, out sig)) return false;
            if (!string.Equals(sig, TargetSig(t), StringComparison.Ordinal)) return false;
            string p;
            return _lastPushed.TryGetValue(t.Id, out p) && SamePath(p, t.Path);
        }
        private static bool PushCurrentSize(string aumid, int tileId, string img, out string err)
        {
            err = null;
            if (string.IsNullOrWhiteSpace(img)) { err = "没图"; return false; }
            string xml = OneSizeXml(tileId, img);
            if (string.IsNullOrWhiteSpace(xml)) { err = "没图"; return false; }
            return TilePusher.PushStatic(aumid, xml, img, "first_frame", out err);
        }
        private static bool PushCurrentSizeMode(string aumid, int tileId, string img, string forceMode, out string err)
        {
            err = null;
            if (string.IsNullOrWhiteSpace(img)) { err = "没图"; return false; }
            string mode = string.IsNullOrWhiteSpace(forceMode) ? ResolveAnimMode(_cfg, tileId) : NormalizeAnimMode(forceMode);
            bool sn = ShowNameOf(tileId);
            if (string.Equals(mode, "peek", StringComparison.OrdinalIgnoreCase))
            {
                var pp = new TilePusher.PeekPair
                {
                    Aumid = aumid, OldImage = img, NewImage = img, TileId = tileId,
                    Mode = "peek", ReadyXml = TilePusher.BuildXmlFrameEx(img, img, img, img, true, 0, 0, 0, 0, "cover", "cover", "cover", "cover", null, sn, tileId)
                };
                bool ok2 = TilePusher.PushPeekOne(pp, "settle_current", out err);
                return ok2;
            }
            string e = TilePusher.PushAnimatedEx(aumid, img, img, img, img, "flip", 0, "SETTLE_CURRENT",
                0, 0, 0, 0, "cover", "cover", "cover", "cover", sn, tileId);
            err = e;
            return e == null;
        }
        private static string FourXml(string img, bool showName = false, int tileId = 0)
        {
            if (string.IsNullOrWhiteSpace(img)) return "";
            return TilePusher.BuildXmlFrameEx(img, img, img, img, false,
                0, 0, 0, 0, "cover", "cover", "cover", "cover", null, showName, tileId);
        }
        private static string OneSizeXml(int tileId, string img)
        {
            return FourXml(img, ShowNameOf(tileId), tileId);
        }
        private static string FirstImageFor(SlideConfig c, int tileId)
        {
            if (c.HasPics(tileId))
            {
                var set = c.PicsOf(tileId);
                return MakePick(set, tileId, 0).Main;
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
        private static void Tick(object sender, object e)
        {
            if (System.Threading.Volatile.Read(ref _tickBusy) == 1) return;
            Task.Run(() => { try { TickOnce(false); } catch { } });
        }
        private static void TickOnce(bool force)
        {
            if (force) CancelBeat();
            if (!EnterTick(force)) return;
            try
            {
                int gen = System.Threading.Volatile.Read(ref _cancelGen);
                PumpHealQueue();
                TickOnceCore(force, gen);
            }
            finally { System.Threading.Volatile.Write(ref _tickBusy, 0); }
        }
        private static int _forcedTickQueued;
        private static void QueueForcedTick()
        {
            if (System.Threading.Interlocked.CompareExchange(ref _forcedTickQueued, 1, 0) != 0) return;
            Task.Run(() =>
            {
                try
                {
                    while (System.Threading.Volatile.Read(ref _forcedTickQueued) == 1)
                    {
                        CancelBeat();
                        if (!EnterTick(true)) continue;
                        try
                        {
                            int gen = System.Threading.Volatile.Read(ref _cancelGen);
                            PumpHealQueue();
                            TickOnceCore(true, gen);
                        }
                        finally { System.Threading.Volatile.Write(ref _tickBusy, 0); }
                        System.Threading.Interlocked.Exchange(ref _forcedTickQueued, 0);
                    }
                }
                catch {  System.Threading.Interlocked.Exchange(ref _forcedTickQueued, 0); }
            });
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
                try
                {
                    var _fc = Load();
                    var _nIds = new List<int>(); var _nPaths = new List<string>();
                    var _nPics = job.Pics == null ? null : new List<TilePicSet>();
                    var _nSlots = job.Slots == null ? null : new List<int>();
                    var _nOlds = job.Olds == null ? null : new List<string>();
                    var _nReady = job.ReadyXmls == null ? null : new List<string>();
                    for (int _k = 0; _k < job.Ids.Count; _k++)
                    {
                        if (!CanPlay(_fc, job.Ids[_k])) continue;
                        _nIds.Add(job.Ids[_k]);
                        _nPaths.Add(job.Paths != null && _k < job.Paths.Count ? job.Paths[_k] : null);
                        if (_nPics != null) _nPics.Add(job.Pics != null && _k < job.Pics.Count ? job.Pics[_k] : null);
                        if (_nSlots != null) _nSlots.Add(job.Slots != null && _k < job.Slots.Count ? job.Slots[_k] : 0);
                        if (_nOlds != null) _nOlds.Add(job.Olds != null && _k < job.Olds.Count ? job.Olds[_k] : null);
                        if (_nReady != null) _nReady.Add(job.ReadyXmls != null && _k < job.ReadyXmls.Count ? job.ReadyXmls[_k] : null);
                    }
                    if (_nIds.Count == 0) continue;
                    job.Ids = _nIds; job.Paths = _nPaths; job.Pics = _nPics; job.Slots = _nSlots; job.Olds = _nOlds; job.ReadyXmls = _nReady;
                }
                catch { }
                var opt = new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = PushParallelismFor(_cfg, job.Ids.Count) };
                int n = job.Ids.Count;
                string fixTag = job.Mode == "flip" ? job.FlipTag : null;
                System.Threading.Tasks.Parallel.For(0, n, opt, j =>
                {
                    string p = job.Paths[j];
                    string pl = p, pw = p, pm = p, ps = p;
                    int ovl = 0, ovw = 0, ovm = 0, ovs = 0;
                    string fl = "cover", fw = "cover", fm = "cover", fs = "cover";
                    if (job.Pics[j] != null)
                    {
                        var pk = MakePick(job.Pics[j], job.Ids[j], job.Slots[j]);
                        pl = pk.L; pw = pk.W; pm = pk.M; ps = pk.S;
                        ovl = pk.OvL; ovw = pk.OvW; ovm = pk.OvM; ovs = pk.OvS;
                        fl = pk.FitL; fw = pk.FitW; fm = pk.FitM; fs = pk.FitS;
                    }
                    string ready = job.ReadyXmls != null && j < job.ReadyXmls.Count ? job.ReadyXmls[j] : null;
                    TilePusher.PushSilentFix(
                        TilePusher.Aumid(StudioPack.PackageName, job.Ids[j]),
                        pl, pw, pm, ps, fixTag, ovl, ovw, ovm, ovs, fl, fw, fm, fs, ready, out _);
                });
                PlaybackLog.Write("flip_heal", "tiles", job.Ids.Count, "left", job.RoundsLeft, "tag", fixTag ?? "(new)");
                job.NextAt = DateTime.Now.AddMilliseconds(Math.Max(200, job.GapMs));
                lock (_healLock) { if (job.RoundsLeft > 0) _healQueue.Add(job); }
            }
        }
        private static void EnqueueHeal(string mode, List<int> ids, List<string> paths,
                                        List<TilePicSet> pics, List<int> slots, int rounds, int gapMs,
                                        string flipTag = null, string peekTag = null,
                                        List<string> olds = null, List<string> readyXmls = null)
        {
            if (rounds <= 0 || ids == null || ids.Count == 0) return;
            var job = new HealJob
            {
                Ids = ids, Paths = paths, Pics = pics, Slots = slots, Olds = olds,
                Mode = mode, FlipTag = flipTag, PeekTag = peekTag, ReadyXmls = readyXmls,
                RoundsLeft = rounds, GapMs = gapMs,
                NextAt = DateTime.Now.AddMilliseconds(Math.Max(200, gapMs))
            };
            lock (_healLock) { _healQueue.Add(job); }
        }
        private static void ClearHealQueue()
        {
            lock (_healLock) { _healQueue.Clear(); }
        }
        private static int _tickCounter;
        private static void TickOnceCore(bool force, int gen)
        {
            if (_cfg == null) return;
            if (!force && System.Threading.Interlocked.Increment(ref _tickCounter) % 20 == 0) { try { BuildLists(_cfg); } catch { } }
            List<PlayUnit> units;
            Dictionary<int, TilePicSet> pics4;
            Dictionary<int, List<string>> perTile;
            SnapshotLists(out units, out pics4, out perTile);
            if (_daemon)
            {
                if (OtherEngineAlive()) return;
                if (!EnabledOnDisk()) return;
            }
            try
            {
                var disk = LoadChangedConfig();
                if (disk != null)
                {
                    bool listsChanged = ListsSignature(_cfg) != ListsSignature(disk);
                    bool playModeChanged = !string.Equals(_cfg.PlayMode, disk.PlayMode, StringComparison.OrdinalIgnoreCase);
                    bool animChanged = AnimSignature(_cfg) != AnimSignature(disk);
                    bool beatChanged = _cfg.BeatMs != disk.BeatMs || _cfg.BeatSafety != disk.BeatSafety
                        || _cfg.Interval != disk.Interval || _cfg.Unit != disk.Unit;
                    _cfg = disk;
                    ApplyPushOptions(_cfg);
                    if (listsChanged)
                    {
                        BuildLists(_cfg);
                        SnapshotLists(out units, out pics4, out perTile);
                    }
                    if (playModeChanged || beatChanged)
                    {
                        int newMs = PlayIntervalMs(_cfg, units.Count);
                        foreach (var u in units)
                        {
                            int id = u.Ids.Count > 0 ? u.Ids[0] : 0;
                            u.IntervalMs = UnitIntervalMs(_cfg, id, newMs);
                        }
                        App.Log(Tag + "配置热更新：间隔 " + newMs + "ms BeatMs=" + _cfg.BeatMs
                            + " 块数=" + units.Count);
                    }
                    if (playModeChanged || animChanged)
                    {
                        _lastSig.Clear();
                        _lastPushed.Clear();
                        _needsResync = true;
                        _beatRetryPending = false;
                        _resyncNextAt = DateTime.MinValue;
                        _beatNextAt = DateTime.Now;
                        App.Log(Tag + "配置热更新：动画或编排已切换，续当前槽位（slot=" + _slotNo + "）按新形态推下一帧 PlayMode=" + _cfg.PlayMode
                            + " AnimMode=" + _cfg.AnimMode);
                    }
                }
                string rp = Path.Combine(StudioStore.DataDir, "reload.cmd");
                string token = "";
                if (File.Exists(rp))
                {
                    try { token = File.ReadAllText(rp).Trim(); } catch { token = ""; }
                }
                if (!string.IsNullOrEmpty(token) && token != _lastReloadToken)
                {
                    _lastReloadToken = token;
                    var fresh = Load();
                    if (!(LoadFailed && !LoadedFromBackup))
                    {
                        _cfg = fresh;
                        ApplyPushOptions(_cfg);
                    }
                    BuildLists(_cfg);
                    SnapshotLists(out units, out pics4, out perTile);
                    ColdResetToFirst(false, DateTime.Now);
                    App.Log(Tag + "收到重建令牌 " + token + "：重置到第一张 PlayMode=" + _cfg.PlayMode
                        + " AnimMode=" + _cfg.AnimMode);
                }
            }
            catch { }
            if (units.Count == 0)
            {
                try { BuildLists(_cfg); SnapshotLists(out units, out pics4, out perTile); } catch { }
                if (units.Count == 0)
                {
                    if (!_daemon)
                    {
                        Set("播放列表为空，已停止。补齐图片后再点开始。");
                        StopTimers();
                    }
                    else
                    {
                        BackgroundService.WriteState("idle", "播放列表为空");
                    }
                    return;
                }
            }
            if (string.Equals(_cfg.Mode, "once", StringComparison.OrdinalIgnoreCase) && AllUnitsDone())
            {
                Stop();
                Set("单次播放已推完，自动停止。");
                return;
            }
            var now = DateTime.Now;
            bool anchoredNow = false;
            bool isSchedule = _cfg.Mode == "schedule";
            string playMode = NormalizePlayMode(_cfg.PlayMode);
            if (isSchedule && !force && _lastScheduleHour == now.Hour) return;
            if (force) { AnchorAll(now); anchoredNow = true; }
            if (_settleIds != null && _settleIds.Count > 0 && now >= _settleAt)
            {
                var sids = _settleIds; var spaths = _settlePaths;
                _settleIds = null; _settlePaths = null; _settleAt = DateTime.MinValue;
                var opt0 = new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = PushParallelismFor(_cfg, sids.Count) };
                System.Threading.Tasks.Parallel.For(0, sids.Count, opt0, i =>
                {
                    if (!CanPlay(_cfg, sids[i])) return;
                    string aumid = TilePusher.Aumid(StudioPack.PackageName, sids[i]);
                    string e2;
                    PushCurrentSize(aumid, sids[i], spaths[i], out e2);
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
                            Mode = ResolveAnimMode(_cfg, rIds[i]), ReadyXml = OneSizeXml(rIds[i], rPaths[i])
                        });
                    }
                    int rgap = _cfg.PeekFrameGapMs < 60 ? 60 : _cfg.PeekFrameGapMs;
                    int rreps = _cfg.PeekFrameRepeats < 1 ? 1 : _cfg.PeekFrameRepeats;
                    var peekPairs = new List<TilePusher.PeekPair>();
                    foreach (var pr in pairs)
                    {
                        if (!CanPlay(_cfg, pr.TileId)) continue;
                        try
                        {
                            if (ResolveAnimMode(_cfg, pr.TileId) == "peek")
                                peekPairs.Add(pr);
                            else
                            {
                                string _re;
                                TilePusher.PushStatic(pr.Aumid, pr.ReadyXml, pr.NewImage, "replay_flip", out _re);
                            }
                        }
                        catch { }
                    }
                    if (peekPairs.Count > 0) TilePusher.PushPeekPairBatch(peekPairs, rgap, rreps);
                    PlaybackLog.Write("replay_anim", "tiles", rIds.Count, "reps", rreps, "gap", rgap);
                }
            }
            if (_cfg.Mode == "startmenu" && !force)
            {
                bool open = StartMenuOpen();
                if (!open)
                {
                    if (_lastStartOpen)
                    {
                        _lastStartOpen = false;
                        _openSeenAt = DateTime.MinValue;
                        _epoch = DateTime.MinValue;
                    }
                    return;
                }
                if (_lastStartOpen) return;
                if (_openSeenAt == DateTime.MinValue)
                {
                    _openSeenAt = now;
                    AnchorAll(now);
                }
                int menuSettle = Math.Max(MinStartMenuSettleMs, _cfg.StartMenuSettleMs < 0 ? 0 : _cfg.StartMenuSettleMs);
                if ((now - _openSeenAt).TotalMilliseconds < menuSettle) return;
                _lastStartOpen = true;
                if (_cfg.ResetOnOpen)
                {
                    _slotNo = 0;
                    foreach (var u in units) { u.Cursor = 0; u.Pushed = 0; u.Rounds = 0; u.Done = false; }
                    _lastSig.Clear();
                    _lastPushed.Clear();
                }
                else
                {
                    try
                    {
                        long shown = ReadShownSlot();
                        if (shown >= 0 && shown + 1 > _slotNo) _slotNo = shown + 1;
                    }
                    catch { }
                }
            }
            bool closePush = false;
            if (_cfg.OnlyStartMenu && _cfg.Mode != "startmenu" && !force)
            {
                bool open = StartMenuOpen();
                if (AnimatePeek)
                {
                    if (!open)
                    {
                        if (_lastStartOpen || _needsResync)
                        {
                            _lastStartOpen = false;
                            _openSeenAt = DateTime.MinValue;
                            _epoch = DateTime.MinValue;
                            _replayIds = null; _replayPaths = null; _replayAt = DateTime.MinValue;
                            try { SaveShownSlot(_slotNo); SaveShownTilesFromLastPushed(_slotNo); } catch { }
                            _needsResync = true;
                        }
                        if (_lastPushed.Count == 0)
                        {
                            if (App.DebugLog) App.Log(Tag + "首推前菜单未检出，仍先推首帧，避免完全不推");
                            _needsResync = false;
                        }
                        else
                        {
                            return;
                        }
                    }
                    _closedTicks = 0;
                    bool rising = !_lastStartOpen;
                    _lastStartOpen = true;
                    if (rising)
                    {
                        _openSeenAt = now;
                        _epoch = DateTime.MinValue;
                        _resyncNextAt = DateTime.MinValue;
                        foreach (var u in units) u.Pushed = 0;
                        if (_cfg.ResetOnOpen)
                        {
                            _slotNo = 0;
                            foreach (var u in units) { u.Cursor = 0; u.Rounds = 0; u.Done = false; }
                            _lastSig.Clear();
                            _lastPushed.Clear();
                        }
                        else
                        {
                            try
                            {
                                long shown = ReadShownSlot();
                                if (shown >= 0 && shown + 1 > _slotNo) _slotNo = shown + 1;
                                var st = ReadShownTiles();
                                foreach (var u in units)
                                {
                                    if (u.Ids.Count == 0) continue;
                                    int uid0 = u.Ids[0];
                                    long uslot;
                                    if (!st.TryGetValue(uid0, out uslot)) continue;
                                    if (uslot + 1 > _slotNo) _slotNo = uslot + 1;
                                }
                            }
                            catch { }
                        }
                        _needsResync = true;
                        if (_cfg.ResetOnOpen) { _lastSig.Clear(); _lastPushed.Clear(); }
                    }
                    if (_openSeenAt == DateTime.MinValue) _openSeenAt = now.AddMilliseconds(-1000);
                    double since = (now - _openSeenAt).TotalMilliseconds;
                    int settle = Math.Max(MinStartMenuSettleMs, _cfg.StartMenuSettleMs < 0 ? 0 : _cfg.StartMenuSettleMs);
                    if (since < settle) return;
                    if (_needsResync)
                    {
                        if (now < _resyncNextAt) return;
                        if (ResyncVisible(units, pics4, perTile, playMode, now, gen)) return;
                    }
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
                    }
                    if (_closedTicks >= 2) closePush = true;
                    if (!closePush) return;
                }
            }
            if (_needsResync && !(_cfg.OnlyStartMenu && _cfg.Mode != "startmenu" && !force))
            {
                if (now < _resyncNextAt) return;
                if (ResyncVisible(units, pics4, perTile, playMode, now, gen)) return;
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
            var ordered = new List<PlayUnit>(units);
            ordered.Sort((a, b) =>
            {
                int ia = a.Ids.Count > 0 ? a.Ids[0] : int.MaxValue;
                int ib = b.Ids.Count > 0 ? b.Ids[0] : int.MaxValue;
                return ia.CompareTo(ib);
            });
            if (now < _beatNextAt) return;
            if (gen != System.Threading.Volatile.Read(ref _cancelGen)) return;
            lock (_healLock)
            {
                if (_healQueue.Count > 0) return;
            }
            var targets = new List<PushTarget>();
            var pushUnits = new List<PlayUnit>();
            foreach (var u in ordered)
            {
                if (u.Done) continue;
                int uid0 = u.Ids.Count > 0 ? u.Ids[0] : 0;
                DateTime dueAt;
                lock (_unitDueLock)
                {
                    if (!_unitDueAt.TryGetValue(uid0, out dueAt)) dueAt = DateTime.MinValue;
                }
                if (dueAt != DateTime.MinValue && now < dueAt) continue;
                int idx = (int)_slotNo;
                bool any = false;
                foreach (int id in u.Ids)
                {
                    TilePicSet set4 = null;
                    List<string> files = null;
                    pics4.TryGetValue(id, out set4);
                    perTile.TryGetValue(id, out files);
                    var t = MakeTarget(id, set4, files, idx);
                    if (t == null) continue;
                    targets.Add(t);
                    any = true;
                }
                if (any) pushUnits.Add(u);
            }
            if (targets.Count == 0) return;
            lock (_unitDueLock)
            {
                foreach (var pu in pushUnits)
                {
                    int pid0 = pu.Ids.Count > 0 ? pu.Ids[0] : 0;
                    if (pid0 > 0) _unitDueAt[pid0] = now.AddMilliseconds(Math.Max(200, pu.IntervalMs));
                }
            }
            targets.Sort((a, b) => a.Id.CompareTo(b.Id));
            bool retryPending = _beatRetryPending;
            var skipped = new bool[targets.Count];
            int skipCount = 0;
            for (int i = 0; i < targets.Count; i++)
            {
                if (AlreadyAt(targets[i]))
                {
                    skipped[i] = true;
                    skipCount++;
                }
            }
            {
                var warm = new List<string>(targets.Count);
                for (int i = 0; i < targets.Count; i++)
                    if (!skipped[i] && !string.IsNullOrWhiteSpace(targets[i].Path)) warm.Add(targets[i].Path);
                if (warm.Count > 0) TilePusher.PreStage(warm);
            }
            int ok = 0;
            bool aborted = false;
            var failedTiles = new List<int>();
            {
                int okAll = skipCount;
                var stamps = new long[targets.Count];
                var landed = new bool[targets.Count];
                var sw = System.Diagnostics.Stopwatch.StartNew();
                Func<bool> isCancelled = () => gen != System.Threading.Volatile.Read(ref _cancelGen);
                var flipItems = new List<TilePusher.FlipItem>();
                var flipOrig = new List<int>();
                var peekItems = new List<TilePusher.PeekPair>();
                var peekByOrig = new Dictionary<int, TilePusher.PeekPair>();
                var peekOrig = new List<int>();
                var finalXml = new string[targets.Count];
                var pushModes = new string[targets.Count];
                for (int i = 0; i < targets.Count; i++)
                {
                    if (skipped[i]) { landed[i] = true; continue; }
                    var t = targets[i];
                    string mode = ResolveAnimMode(_cfg, t.Id);
                    pushModes[i] = mode;
                    finalXml[i] = FinalXmlOf(t);
                    if (mode == "peek")
                    {
                        var pp = BuildPeekPairFor(t);
                        peekItems.Add(pp);
                        peekByOrig[i] = pp;
                        peekOrig.Add(i);
                    }
                    else
                    {
                        flipItems.Add(new TilePusher.FlipItem
                        {
                            Aumid = t.Aumid, NewImage = t.Path, TileId = t.Id,
                            ReadyXml = finalXml[i]
                        });
                        flipOrig.Add(i);
                    }
                }
                PlaybackLog.Write("beat", "round", _rounds + 1, "tiles", targets.Count,
                    "push", targets.Count - skipCount, "units", pushUnits.Count,
                    "retry", retryPending ? 1 : 0,
                    "epoch", _epoch.ToString("yyyy-MM-dd HH:mm:ss.fff"),
                    "epochAgeMs", _epoch == DateTime.MinValue ? -1 : (long)(now - _epoch).TotalMilliseconds);
                string flipTag = null;
                bool flipAllOk = false;
                if (flipItems.Count > 0)
                {
                    var flipFailed = new List<int>();
                    string ferr = null;
                    if (string.Equals(playMode, "rotate", StringComparison.OrdinalIgnoreCase))
                    {
                        flipTag = TilePusher.NewFlipRunTag();
                        int cg = _cfg.CascadeGapMs > 0 ? Math.Min(2000, _cfg.CascadeGapMs) : 350;
                        for (int b = 0; b < flipItems.Count; b++)
                        {
                            if (b > 0 && !isCancelled()) WaitCancelable(cg, gen);
                            var one = flipItems[b];
                            string e1;
                            if (!TilePusher.PushFlipOne(one.Aumid, one.ReadyXml, one.NewImage, flipTag, out e1))
                            {
                                flipFailed.Add(b);
                                if (ferr == null) ferr = e1;
                            }
                        }
                    }
                    else
                    {
                        ferr = TilePusher.PushFlipBatch(flipItems, out flipTag, out flipFailed, isCancelled);
                    }
                    var fset = new HashSet<int>(flipFailed ?? new List<int>());
                    var okOrig = new List<int>();
                    for (int b = 0; b < flipItems.Count; b++)
                    {
                        int i = flipOrig[b];
                        var tg = targets[i];
                        string actualMode = pushModes[i] == "peek" ? "peek" : "flip";
                        stamps[i] = sw.ElapsedMilliseconds;
                        if (fset.Contains(b))
                        {
                            PlaybackLog.Write("tile_done", "tile", tg.Id, "ms", sw.ElapsedMilliseconds,
                                "mode", actualMode, "ok", false, "error", ferr ?? "");
                            continue;
                        }
                        landed[i] = true;
                        okOrig.Add(i);
                        System.Threading.Interlocked.Increment(ref okAll);
                        MarkPushed(tg);
                        PlaybackLog.Write("tile_done", "tile", tg.Id, "ms", sw.ElapsedMilliseconds,
                            "new", TilePusher.StagedUri(tg.Path), "mode", actualMode, "ok", true);
                    }
                    flipAllOk = fset.Count == 0;
                    if (flipAllOk && !isCancelled()
                        && _cfg.FlipGuardMs > 0 && _cfg.FlipHealRounds > 0)
                    {
                        var hIds = new List<int>(); var hPaths = new List<string>();
                        var hPics = new List<TilePicSet>(); var hSlots = new List<int>();
                        var hXml = new List<string>();
                        foreach (int i in okOrig)
                        {
                            var tg = targets[i];
                            hIds.Add(tg.Id); hPaths.Add(tg.Path);
                            hPics.Add(tg.Set); hSlots.Add(tg.Slot);
                            hXml.Add(finalXml[i]);
                        }
                        EnqueueHeal("flip", hIds, hPaths, hPics, hSlots,
                            _cfg.FlipHealRounds,
                            Math.Max(200, Math.Max(_cfg.FlipHealGapMs, _cfg.FlipSettleMs)),
                            flipTag, null, null, hXml);
                    }
                }
                if (peekItems.Count > 0)
                {
                    int gap = _cfg.PeekFrameGapMs < 60 ? 60 : _cfg.PeekFrameGapMs;
                    int reps = _cfg.PeekFrameRepeats < 1 ? 1 : _cfg.PeekFrameRepeats;
                    int hold = reps * gap;
                    if (hold < 450) hold = 450;
                    if (hold > 2000) hold = 2000;
                    int cg = _cfg.CascadeGapMs > 0
                        ? Math.Min(2000, _cfg.CascadeGapMs)
                        : 350;
                    bool cascade = string.Equals(playMode, "rotate", StringComparison.OrdinalIgnoreCase)
                        && peekItems.Count > 1;
                    string peekTag;
                    List<int> peekFailed;
                    string perr = TilePusher.PushPeekOnce(peekItems, hold, cascade, cg,
                        out peekTag, out peekFailed, isCancelled);
                    var pset = new HashSet<int>(peekFailed ?? new List<int>());
                    for (int b = 0; b < peekItems.Count; b++)
                    {
                        int i = peekOrig[b];
                        var tg = targets[i];
                        stamps[i] = sw.ElapsedMilliseconds;
                        if (pset.Contains(b))
                        {
                            PlaybackLog.Write("tile_done", "tile", tg.Id, "ms", sw.ElapsedMilliseconds,
                                "mode", "peek", "ok", false, "error", perr ?? "");
                            continue;
                        }
                        landed[i] = true;
                        System.Threading.Interlocked.Increment(ref okAll);
                        MarkPushed(tg);
                        PlaybackLog.Write("tile_done", "tile", tg.Id, "ms", sw.ElapsedMilliseconds,
                            "new", TilePusher.StagedUri(tg.Path), "mode", "peek", "ok", true);
                    }
                }
                if (isCancelled())
                {
                    aborted = true;
                    _needsResync = true;
                    _beatRetryPending = true;
                }
                else if (!force && _cfg.OnlyStartMenu && _cfg.Mode != "startmenu" && !StartMenuOpen())
                {
                    _needsResync = true;
                    _beatRetryPending = true;
                }
                var pending = new List<int>();
                for (int i = 0; i < targets.Count; i++) if (!landed[i]) pending.Add(i);
                for (int attempt = 0; !aborted && attempt <= BeatMaxRetry && pending.Count > 0; attempt++)
                {
                    if (attempt > 0 && !WaitCancelable(BeatRetryGapMs, gen))
                    {
                        aborted = true;
                        _needsResync = true;
                        _beatRetryPending = true;
                        break;
                    }
                    if (gen != System.Threading.Volatile.Read(ref _cancelGen))
                    {
                        aborted = true;
                        _needsResync = true;
                        _beatRetryPending = true;
                        break;
                    }
                    var still = new List<int>();
                    foreach (int i in pending)
                    {
                        var tg = targets[i];
                        string e2;
                        bool retryOk;
                        if (pushModes[i] == "peek")
                        {
                            TilePusher.PeekPair pp;
                            if (peekByOrig.TryGetValue(i, out pp))
                                retryOk = TilePusher.PushPeekOne(pp, "retry", out e2);
                            else
                                retryOk = TilePusher.PushPeekSettle(tg.Aumid, PeekSettleXmlOf(tg), tg.Path, "retry", out e2);
                        }
                        else
                        {
                            retryOk = TilePusher.PushStatic(tg.Aumid, finalXml[i], tg.Path, "retry", out e2);
                        }
                        if (retryOk)
                        {
                            landed[i] = true;
                            stamps[i] = sw.ElapsedMilliseconds;
                            System.Threading.Interlocked.Increment(ref okAll);
                            MarkPushed(tg);
                        }
                        else
                        {
                            still.Add(i);
                            if (App.DebugLog) App.Log("补推仍失败 T" + tg.Id + "：" + e2);
                        }
                    }
                    pending = still;
                }
                ok = okAll;
                for (int i = 0; i < targets.Count; i++) if (!landed[i]) failedTiles.Add(targets[i].Id);
                if (App.DebugLog)
                {
                    var sb = new System.Text.StringBuilder();
                    sb.Append(Tag).Append("本轮一起推 ").Append(targets.Count).Append(" 块")
                      .Append(pushUnits.Count).Append(" 个单元，跳过 ").Append(skipCount)
                      .Append(" 块，重试 ").Append(retryPending ? 1 : 0).Append("，完成时刻(ms)：");
                    for (int i = 0; i < targets.Count; i++)
                        sb.Append(" T").Append(targets[i].Id).Append("=").Append(stamps[i])
                          .Append("[").Append(System.IO.Path.GetFileName(targets[i].Path)).Append("]");
                    sb.Append("，总耗时 ").Append(sw.ElapsedMilliseconds).Append("ms");
                    if (ok < targets.Count) sb.Append("，").Append(targets.Count - ok).Append(" 块没推上去");
                    App.Log(sb.ToString());
                }
            }
            if (aborted || gen != System.Threading.Volatile.Read(ref _cancelGen)) return;
            if (EnableSettleRepush && anchoredNow && targets.Count > 0)
            {
                var sids = new List<int>(targets.Count);
                var spaths = new List<string>(targets.Count);
                foreach (var t in targets) { sids.Add(t.Id); spaths.Add(t.Path); }
                _settleIds = sids;
                _settlePaths = spaths;
                _settleAt = now.AddMilliseconds(220);
            }
            int total = targets.Count;
            _lastPushAt = DateTime.Now;
            bool beatOk = (ok == total) && total > 0;
            if (beatOk)
            {
                SaveShownSlot(_slotNo);
                foreach (var u in pushUnits)
                {
                    AdvanceCursor(u);
                    u.Rounds++;
                    if (u.Mode == "once" && u.Rounds >= u.Total) u.Done = true;
                }
                if (isSchedule) _lastScheduleHour = now.Hour;
                _slotNo++;
                _rounds++;
                _beatRetryPending = false;
            }
            else
            {
                _beatRetryPending = true;
                try { SaveShownTilesFromLastPushed(_slotNo); } catch { }
                PlaybackLog.Write("beat_fail", "slot", _slotNo, "ok", ok, "total", total,
                    "failed", string.Join(",", failedTiles));
                if (App.DebugLog)
                    App.Log(Tag + "第 " + _slotNo + " 拍 " + (total - ok) + " 块补推仍未上，保留槽位下次只补未到位块");
            }
            string failText = beatOk || failedTiles.Count == 0 ? ""
                : "；未成功：" + string.Join("、", failedTiles.ConvertAll(x => StudioStore.NameOf(x)));
            int healRounds = Math.Max(0, _cfg.FlipHealRounds);
            int healSpan = healRounds > 0 ? healRounds * Math.Max(200, _cfg.FlipHealGapMs) : 0;
            int safety = Math.Max(0, Math.Min(100, _cfg.BeatSafety));
            int renderPad = 150 + safety * 25;
            int userBeat = PlayIntervalMs(_cfg, total);
            int nextIn = RealBeatMs(_cfg, total);
            _beatNextAt = DateTime.Now.AddMilliseconds(Math.Max(200, nextIn));
            PlaybackLog.Write("beat", "slot", _slotNo, "tiles", total,
                "userBeat", userBeat, "healSpan", healSpan, "pad", renderPad,
                "nextInMs", nextIn, "ok", ok, "allOk", beatOk);
            _replayIds = null; _replayPaths = null; _replayAt = DateTime.MinValue;
            if (string.Equals(_cfg.Mode, "once", StringComparison.OrdinalIgnoreCase) && AllUnitsDone())
            {
                Stop();
                Set("单次播放已推完，自动停止。");
                return;
            }
            if (!_cfg.ShowStatus)
            {
                if (_rounds == 1)
                    Set("已启动：" + ok + "/" + total + " 块磁贴在轮播状态显示已关闭。" + failText);
                else
                    Set(failText.Length > 0 ? "已推 " + ok + "/" + total + " 块" + failText : "");
                if (_daemon)
                    BackgroundService.WriteState("running",
                        ok + "/" + total + " 块磁贴在轮播");
                return;
            }
            Set("已推 " + ok + "/" + total + " 块 · " + DateTime.Now.ToString("HH:mm:ss") + failText);
            if (_daemon)
                BackgroundService.WriteState("running", "已推 " + ok + "/" + total + " 块" + failText);
        }
        private static int Mod(int v, int n)
        {
            if (n <= 0) return 0;
            int r = v % n;
            return r < 0 ? r + n : r;
        }
        private static int AdvanceCursor(PlayUnit u)
        {
            u.Cursor++;
            return u.Cursor;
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
            lock (_listsLock)
            {
                foreach (var u in _units)
                    if (u.IntervalMs > 0 && u.IntervalMs < min) min = u.IntervalMs;
            }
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
                    ? "默认等前一张动画播完再播下一张" + EffectiveIntervalMs(cfg) + "ms 一拍"
                    : "按固定 " + GlobalIntervalSec(cfg) + " 秒一拍";
                return "已启动：" + tileCount + " 块磁贴，打开开始菜单看换图和动画 —— " + rhythm + "。";
            }
            var secs = new List<int>();
            List<PlayUnit> units;
            lock (_listsLock) { units = new List<PlayUnit>(_units); }
            foreach (var u in units)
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
                case "once": return "只播一次";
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
            try
            {
                var h = StatusChanged;
                if (h != null) h(s);
            }
            catch { }
        }
    }
}
