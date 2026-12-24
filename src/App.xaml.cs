using Microsoft.UI.Xaml;
using System;
using System.IO;
using System.Runtime.InteropServices;

namespace TTTTileStudio
{
    public partial class App : Application
    {
        public static Window MainWindow { get; private set; }

        public static int SelectedTileId = 1;

        public App()
        {
            Log("App ctor");
            UnhandledException += (s, e) =>
            {
                CrashLog("UNHANDLED " + e.Exception);
                e.Handled = true;
            };
            AppDomain.CurrentDomain.UnhandledException += (s, e) =>
                CrashLog("DOMAIN " + e.ExceptionObject);
            System.Threading.Tasks.TaskScheduler.UnobservedTaskException += (s, e) =>
            {
                CrashLog("TASK " + e.Exception);
                e.SetObserved();
            };
            InitializeComponent();
            Log("InitializeComponent done");
        }

        public static void CrashLog(string s) { try { System.IO.File.AppendAllText(System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"TTT_crash.txt"), DateTime.Now.ToString("HH:mm:ss")+" "+s+"\r\n"); } catch {} }

        protected override void OnLaunched(LaunchActivatedEventArgs args)
        {

            if (Array.IndexOf(Environment.GetCommandLineArgs(), "/barrierpush") >= 0)
            {
                RunBarrierPush();
                Exit();
                return;
            }

            if (Array.IndexOf(Environment.GetCommandLineArgs(), "/waterfallpush") >= 0)
            {
                RunWaterfallPush();
                Exit();
                return;
            }

            if (Array.IndexOf(Environment.GetCommandLineArgs(), "/animpush") >= 0)
            {
                RunAnimPush();
                Exit();
                return;
            }


            if (Array.IndexOf(Environment.GetCommandLineArgs(), "/peekpush") >= 0)
            {
                RunPeekPush();
                Exit();
                return;
            }

            if (Array.IndexOf(Environment.GetCommandLineArgs(), "/pinpush") >= 0)
            {
                RunPinPush();
                Exit();
                return;
            }

            if (Array.IndexOf(Environment.GetCommandLineArgs(), "/peekmix") >= 0)
            {
                RunPeekMix();
                Exit();
                return;
            }


            if (Array.IndexOf(Environment.GetCommandLineArgs(), "/queuepush") >= 0)
            {
                RunQueuePush();
                Exit();
                return;
            }

            if (Array.IndexOf(Environment.GetCommandLineArgs(), "/barrierclear") >= 0)
            {
                RunBarrierClear();
                Exit();
                return;
            }

            if (Array.IndexOf(Environment.GetCommandLineArgs(), "/solidtest") >= 0)
            {
                int id = 1;
                try { int.TryParse(Environment.GetEnvironmentVariable("TTT_SOLID_TILE"), out id); } catch { }
                if (id <= 0) id = 1;
                var cfg = StudioStore.Load();
                var t = cfg.Find(id);
                string note = "";
                bool ok = false;
                if (t == null) note = "no tile " + id;
                else
                {
                    string dir = Path.Combine(StudioStore.DataDir, "tiles", "T" + id);
                    string sq, wd;
                    bool made = AppIcon.WriteSolid(dir, t.IconBg ?? "", t.Command ?? "", out sq, out wd);
                    note = "bg=" + (t.IconBg ?? "(default)") + " made=" + made
                         + " sq=" + (sq == "" ? "-" : Path.GetFileName(sq));
                    if (made)
                    {
                        t.Large = sq; t.Medium = sq; t.Small = sq; t.Wide = wd;
                        StudioStore.Save(cfg);
                        string err;
                        ok = TilePusher.Push(TilePusher.Aumid(StudioPack.PackageName, id),
                            sq, wd, sq, sq, "", out err);
                        if (!ok) note += " pushErr=" + err;
                    }
                }
                try
                {
                    App.NoWrite(Path.Combine(StudioStore.DataDir, "solidtest.txt"),
                        (ok ? "SOLID_OK" : "SOLID_FAIL") + "\r\n" + note,
                        new System.Text.UTF8Encoding(false));
                }
                catch { }
                Exit();
                return;
            }

            if (Array.IndexOf(Environment.GetCommandLineArgs(), "/pushcurrent") >= 0)
            {
                int id = 1;
                try { int.TryParse(Environment.GetEnvironmentVariable("TTT_PUSH_TILE"), out id); } catch { }
                if (id <= 0) id = 1;
                var t = StudioStore.Load().Find(id);
                string err = "", note = "";
                bool ok = false;
                if (t == null) note = "no tile " + id;
                else
                {
                    string label = "";
                    note = "images=" + t.Large + " | " + t.Wide + " | " + t.Medium + " | " + t.Small;
                    ok = TilePusher.Push(TilePusher.Aumid(StudioPack.PackageName, id),
                        t.Large, t.Wide, t.Medium, t.Small, label, out err);
                }
                try
                {
                    App.NoWrite(Path.Combine(StudioStore.DataDir, "pushcurrent.txt"),
                        (ok ? "PUSH_OK" : "PUSH_FAIL " + err) + "\r\n" + note,
                        new System.Text.UTF8Encoding(false));
                }
                catch { }
                Exit();
                return;
            }

            if (Array.IndexOf(Environment.GetCommandLineArgs(), "/buildonly") >= 0)
            {
                string err;
                bool ok = StudioPack.Build(StudioStore.Load(), out err);
                try
                {
                    App.NoWrite(Path.Combine(StudioStore.DataDir, "buildonly.txt"),
                        (ok ? "BUILD_OK" : "BUILD_FAIL " + err) + "\r\n" + string.Join("\r\n", StudioPack.Log),
                        new System.Text.UTF8Encoding(false));
                }
                catch { }
                Exit();
                return;
            }

            if (Array.IndexOf(Environment.GetCommandLineArgs(), "/installonly") >= 0)
            {
                string err;
                bool ok = StudioPack.Install(true, out err);
                try
                {
                    App.NoWrite(Path.Combine(StudioStore.DataDir, "installonly.txt"),
                        (ok ? "INSTALL_OK" : "INSTALL_FAIL " + err),
                        new System.Text.UTF8Encoding(false));
                }
                catch { }
                Exit();
                return;
            }

            if (Array.IndexOf(Environment.GetCommandLineArgs(), "/install") >= 0)
            {
                var cfg = StudioStore.Load();
                if (cfg.Tiles.Count == 0 && !cfg.ClearedByUser)
                {
                    string ph = Placeholder.Make(1);
                    var t = new TileEntry { Id = 1, Name = StudioStore.DefaultName(1) };
                    foreach (string k in new[] { "large", "wide", "medium", "small" }) t.SetImage(k, ph);
                    cfg.Tiles.Add(t);
                    StudioStore.Save(cfg);
                }
                string err;
                bool ok = StudioPack.BuildAndInstall(cfg, out err);
                string daemon = "";
                try { BackgroundService.EnsureAutoStart(out daemon); } catch { }
                try
                {
                    File.WriteAllText(Path.Combine(StudioStore.DataDir, "install-result.txt"),
                        (ok ? "INSTALL_OK" : "INSTALL_FAIL " + err) + "\r\n"
                        + "daemon: " + daemon + "\r\n"
                        + string.Join("\r\n", StudioPack.Log),
                        new System.Text.UTF8Encoding(false));
                }
                catch { }
                Exit();
                return;
            }

            if (Array.IndexOf(Environment.GetCommandLineArgs(), "/uninstall") >= 0)
            {
                var argv = Environment.GetCommandLineArgs();
                bool quiet = Array.IndexOf(argv, "/quiet") >= 0;
                bool purge = Array.IndexOf(argv, "/purge") >= 0;
                bool removeDir = Array.IndexOf(argv, "/removedir") >= 0;

                var sb = new System.Text.StringBuilder();
                try
                {
                    Uninstaller.Run(purge, removeDir, quiet, s =>
                    {
                        sb.AppendLine(s);
                        WriteLog("[uninstall] " + s);
                    });
                }
                catch (Exception ex) { sb.AppendLine("FAIL " + ex); }

                try
                {
                    App.NoWrite(Path.Combine(StudioStore.DataDir, "uninstall.txt"),
                        sb.ToString(), new System.Text.UTF8Encoding(false));
                }
                catch { }

                if (!quiet)
                {

                    ShowUninstallReport(sb.ToString());
                }
                Exit();
                return;
            }

            if (Array.IndexOf(Environment.GetCommandLineArgs(), "/icontest") >= 0)
            {
                var argv = Environment.GetCommandLineArgs();
                RunIconTest(argv.Length > 1 ? argv[argv.Length - 1] : "");
                Exit();
                return;
            }

            if (Array.IndexOf(Environment.GetCommandLineArgs(), "/peekprobe") >= 0)
            {
                var argv3 = Environment.GetCommandLineArgs();
                int rounds = 1, gapMs = 4000, tileId2 = 1;
                for (int i = 0; i < argv3.Length - 1; i++)
                {
                    if (argv3[i] == "/peekprobe") { int.TryParse(argv3[i + 1], out rounds); }
                    if (argv3[i] == "/gap") { int.TryParse(argv3[i + 1], out gapMs); }
                    if (argv3[i] == "/tile") { int.TryParse(argv3[i + 1], out tileId2); }
                }
                var tp = Environment.GetCommandLineArgs();
                string peekImg = "", bgImg = "";
                for (int i = 0; i < tp.Length - 1; i++)
                {
                    if (tp[i] == "/peek") peekImg = tp[i + 1];
                    if (tp[i] == "/bg") bgImg = tp[i + 1];
                }
                var th2 = new System.Threading.Thread(() => RunPeekProbe(tileId2, rounds, gapMs, peekImg, bgImg));
                th2.IsBackground = true;
                th2.Start();
                return;
            }

            if (Array.IndexOf(Environment.GetCommandLineArgs(), "/peekanim") >= 0)
            {
                var pv = Environment.GetCommandLineArgs();
                string from = "", to = "";
                int f3 = PeekAnimator.Frames, m3 = PeekAnimator.FrameMs, id3 = 1;
                for (int i = 0; i < pv.Length - 1; i++)
                {
                    if (pv[i] == "/from") from = pv[i + 1];
                    if (pv[i] == "/to") to = pv[i + 1];
                    if (pv[i] == "/frames") int.TryParse(pv[i + 1], out f3);
                    if (pv[i] == "/frame") int.TryParse(pv[i + 1], out m3);
                    if (pv[i] == "/tile") int.TryParse(pv[i + 1], out id3);
                }
                var fa = from; var ta = to; var fb3 = f3; var mb3 = m3; var ib3 = id3;
                var tpe = new System.Threading.Thread(() =>
                {
                    string r = PeekAnimator.Play(
                        TilePusher.Aumid(StudioPack.PackageName, ib3), fa, ta, fb3, mb3);
                    try
                    {
                        App.NoWrite(Path.Combine(StudioStore.DataDir, "peekanim.txt"),
                            (r == null ? "ANIM_OK" : "ANIM_FAIL " + r),
                            new System.Text.UTF8Encoding(false));
                    }
                    catch { }
                    System.Environment.Exit(0);
                });
                tpe.IsBackground = true;
                tpe.Start();
                return;
            }

            if (Array.IndexOf(Environment.GetCommandLineArgs(), "/animprobe") >= 0)
            {
                var av = Environment.GetCommandLineArgs();
                int frames = 12, frameMs = 60, aid = 1;
                string list = "";
                bool same = false;
                for (int i = 0; i < av.Length - 1; i++)
                {
                    if (av[i] == "/animprobe") { int.TryParse(av[i + 1], out frames); }
                    if (av[i] == "/frame") { int.TryParse(av[i + 1], out frameMs); }
                    if (av[i] == "/tile") { int.TryParse(av[i + 1], out aid); }
                    if (av[i] == "/files") list = av[i + 1];
                }
                same = Array.IndexOf(av, "/sametag") >= 0;
                var f2 = frames; var m2 = frameMs; var a2 = aid; var l2 = list; var s2 = same;
                var tha = new System.Threading.Thread(() => RunAnimProbe(a2, f2, m2, l2, s2));
                tha.IsBackground = true;
                tha.Start();
                return;
            }

            if (Array.IndexOf(Environment.GetCommandLineArgs(), "/pushafter") >= 0)
            {
                var argv2 = Environment.GetCommandLineArgs();
                int delay = 5;
                for (int i = 0; i < argv2.Length - 1; i++)
                    if (argv2[i] == "/pushafter") { int.TryParse(argv2[i + 1], out delay); break; }
                if (delay < 1) delay = 1;

                var tDelay = delay;
                var th = new System.Threading.Thread(() => RunPushAfter(tDelay));
                th.IsBackground = true;
                th.Start();
                return;
            }

            if (Array.IndexOf(Environment.GetCommandLineArgs(), "/pushtest") >= 0)
            {
                RunPushTest();
                Exit();
                return;
            }

            if (Array.IndexOf(Environment.GetCommandLineArgs(), "/cleartile") >= 0)
            {
                RunClearTile();
                Exit();
                return;
            }

            if (Array.IndexOf(Environment.GetCommandLineArgs(), "/togglecheck") >= 0)
            {
                RunToggleCheck();
                Exit();
                return;
            }

            if (Array.IndexOf(Environment.GetCommandLineArgs(), "/tilestate") >= 0)
            {
                RunTileState();
                Exit();
                return;
            }

            if (Array.IndexOf(Environment.GetCommandLineArgs(), "/fixtile") >= 0)
            {
                RunFixTile();
                Exit();
                return;
            }

            Log("OnLaunched");

            var settings = SettingsStore.Load();
            App.DebugLog = settings.DebugLog;
            if (App.DebugLog) Log("settings loaded, debug log ON");

            if (!settings.OriginalIconDefaulted)
            {
                try
                {
                    StudioStore.SetOriginalIconAll(false);
                    if (Directory.Exists(StudioPack.PackageDir))
                    {
                        foreach (var t in StudioStore.Load().Tiles)
                        {
                            string se;
                            StaticTiles.WriteForTile(t.Id, t, out se);
                        }
                    }
                }
                catch { }
                settings.OriginalIconDefaulted = true;
                SettingsStore.Save(settings);
            }

            if (Array.IndexOf(Environment.GetCommandLineArgs(), "/tray") >= 0)
            {
                try
                {
                    int rc = BackgroundService.RunDaemon();
                    Exit();
                    return;
                }
                catch (Exception ex)
                {
                    WriteLog("daemon FAIL: " + ex);
                    Exit();
                    return;
                }
            }

            try
            {

                if (!AcquireGuiMutex())
                {
                    Log("second instance -> activate existing");
                    if (ActivateExisting())
                    {
                        Exit();
                        return;
                    }
                    Log("wake failed, starting a fresh window anyway");

                }

                StartWakeListener();

                Uninstaller.EnsureArpEntry();

                if (settings.KeepRunning || settings.EngineKeepAlive)
                {
                    System.Threading.Tasks.Task.Run(() =>
                    {
                        string d;
                        bool ok = BackgroundService.EnsureAutoStart(out d);
                        WriteLog("daemon auto: " + (ok ? "ok " : "fail ") + d);
                    });
                }

                var w = new MainWindow();
                Log("MainWindow created");
                MainWindow = w;
                w.Activate();
                Log("Activated");

                if (settings.AutoStartSlides)
                {
                    w.DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Normal, () =>
                    {
                        System.Threading.Tasks.Task.Run(async () =>
                        {
                            try
                            {
                                if (!SlideEngine.HasPlayableContent()) return;
                                await System.Threading.Tasks.Task.Delay(500);
                                if (SlideEngine.IsRunning || SlideEngine.OtherEngineAlive()) return;
                                var cfg = SlideEngine.Load();
                                w.DispatcherQueue.TryEnqueue(
                                    Microsoft.UI.Dispatching.DispatcherQueuePriority.Normal,
                                    () =>
                                    {
                                        SlideEngine.Start(cfg);
                                        WriteLog("auto-start slides: done");
                                    });
                            }
                            catch (Exception ex) { WriteLog("auto-start slides FAIL: " + ex.Message); }
                        });
                    });
                }
            }
            catch (Exception ex)
            {
                CrashLog("LAUNCH FAIL " + ex);
                Log("LAUNCH FAIL: " + ex);
                throw;
            }
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "MessageBoxW")]
        private static extern int MessageBoxW(IntPtr hWnd, string text, string caption, uint type);

        private static void ShowUninstallReport(string text)
        {
            try { MessageBoxW(IntPtr.Zero, text, "TTTTile Studio 卸载", 0x40); } catch { }
        }

        private static void RunIconTest(string target)
        {
            var sb = new System.Text.StringBuilder();
            sb.AppendLine("target=" + target);
            sb.AppendLine("file=" + File.Exists(target) + " dir=" + Directory.Exists(target));
            try
            {
                string outDir = Environment.GetEnvironmentVariable("TTT_ICON_OUT");
                if (string.IsNullOrWhiteSpace(outDir)) outDir = Path.Combine(StudioStore.DataDir, "icontest");
                string sq = "", wide = "";
                double ratio = 0;
                double.TryParse(Environment.GetEnvironmentVariable("TTT_ICON_RATIO"),
                    System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out ratio);
                string bg = Environment.GetEnvironmentVariable("TTT_ICON_BG") ?? "";
                int loop = 1;
                int.TryParse(Environment.GetEnvironmentVariable("TTT_ICON_LOOP"), out loop);
                if (loop < 1) loop = 1;
                var sw = System.Diagnostics.Stopwatch.StartNew();
                bool ok = false;
                for (int i = 0; i < loop; i++)
                    ok = AppIcon.GenerateForTile(target, outDir, out sq, out wide, ratio, bg);
                sw.Stop();
                sb.AppendLine("ratio=" + ratio + " bg=" + bg);
                sb.AppendLine("ms=" + sw.ElapsedMilliseconds + " loop=" + loop);
                sb.AppendLine("ok=" + ok);
                sb.AppendLine("square=" + sq);
                sb.AppendLine("wide=" + wide);
                foreach (string p in new[] { sq, wide })
                {
                    if (string.IsNullOrEmpty(p) || !File.Exists(p)) continue;
                    sb.AppendLine(Path.GetFileName(p) + " " + new FileInfo(p).Length + " bytes");
                }
            }
            catch (Exception ex) { sb.AppendLine("FAIL " + ex); }

            try
            {
                App.NoWrite(Path.Combine(StudioStore.DataDir, "icontest.txt"),
                    sb.ToString(), new System.Text.UTF8Encoding(false));
            }
            catch { }
        }

        private static void RunAnimPush()
        {
            int n = 1;
            try { int.TryParse(Environment.GetEnvironmentVariable("TTT_BARRIER_N"), out n); } catch { }
            if (n < 1) n = 1;
            if (n > 24) n = 24;

            string mode = (Environment.GetEnvironmentVariable("TTT_ANIM_MODE") ?? "flip").ToLowerInvariant();
            if (mode != "peek" && mode != "fade") mode = "flip";

            int repeats = 4;
            try { int.TryParse(Environment.GetEnvironmentVariable("TTT_ANIM_REPEATS"), out repeats); } catch { }
            if (repeats < 1) repeats = 1;
            if (repeats > 12) repeats = 12;
            int gapMs = 70;
            try { int.TryParse(Environment.GetEnvironmentVariable("TTT_ANIM_GAP_MS"), out gapMs); } catch { }
            if (gapMs < 0) gapMs = 0;
            if (gapMs > 500) gapMs = 500;

            bool finishAlign = Environment.GetEnvironmentVariable("TTT_ANIM_FINISH") != "0";

            string uri = "ms-appdata:///local/s" + n.ToString("00") + ".png";
            System.Func<string> makeFlip = () =>
            {
                string bg = "<image src=\"" + uri + "\" placement=\"background\" hint-overlay=\"0\"/>";
                string s = "<tile><visual version=\"3\">";
                foreach (var t in new[] { "TileLarge", "TileWide", "TileMedium", "TileSmall" })
                    s += "<binding template=\"" + t + "\" branding=\"none\">" + bg + "</binding>";
                return s + "</visual></tile>";
            };
            System.Func<string> makePeek = () =>
            {
                string bgs = "<image src=\"" + uri + "\" placement=\"background\" hint-overlay=\"45\"/>"
                    + "<image src=\"" + uri + "\" placement=\"peek\" hint-overlay=\"0\" hint-crop=\"none\"/>";
                string s = "<tile><visual version=\"3\">";
                foreach (var t in new[] { "TileLarge", "TileWide", "TileMedium", "TileSmall" })
                    s += "<binding template=\"" + t + "\" branding=\"none\">" + bgs + "</binding>";
                return s + "</visual></tile>";
            };


            bool align = false;
            try { align = Environment.GetEnvironmentVariable("TTT_ANIM_ALIGN") == "1"; } catch { }
            int clearWaitMs = 120;
            try { int.TryParse(Environment.GetEnvironmentVariable("TTT_ANIM_CLEAR_WAIT"), out clearWaitMs); } catch { }
            if (clearWaitMs < 0) clearWaitMs = 0;
            if (clearWaitMs > 2000) clearWaitMs = 2000;
            if (align)
            {
                System.Threading.Tasks.Parallel.For(1, 9, id =>
                {
                    try
                    {
                        string aumid = TilePusher.Aumid(StudioPack.PackageName, id);
                        var u = Windows.UI.Notifications.TileUpdateManager.CreateTileUpdaterForApplication(aumid);
                        u.Clear();
                    }
                    catch { }
                });
                if (clearWaitMs > 0) System.Threading.Thread.Sleep(clearWaitMs);

                int oldN = 0;
                try { int.TryParse(Environment.GetEnvironmentVariable("TTT_ANIM_OLD"), out oldN); } catch { }
                if (oldN >= 1 && oldN <= 24)
                {
                    string oldUri = "ms-appdata:///local/s" + oldN.ToString("00") + ".png";
                    string obg = "<image src=\"" + oldUri + "\" placement=\"background\" hint-overlay=\"0\"/>";
                    string oldXml = "<tile><visual version=\"3\">";
                    foreach (var t in new[] { "TileLarge", "TileWide", "TileMedium", "TileSmall" })
                        oldXml += "<binding template=\"" + t + "\" branding=\"none\">" + obg + "</binding>";
                    oldXml += "</visual></tile>";
                    string oldTag = "ao" + DateTime.UtcNow.Ticks.ToString("X");
                    System.Threading.Tasks.Parallel.For(1, 9, id =>
                    {
                        try
                        {
                            string aumid = TilePusher.Aumid(StudioPack.PackageName, id);
                            TilePusher.PushRawTagged(aumid, oldXml, oldTag, out string e);
                        }
                        catch { }
                    });
                    System.Threading.Thread.Sleep(60);
                }
            }

            string run = DateTime.UtcNow.Ticks.ToString("X");
            var sw = System.Diagnostics.Stopwatch.StartNew();
            string err = null;
            if (mode == "fade")
            {
                string xml = makeFlip();
                System.Threading.Tasks.Parallel.For(1, 9, id =>
                {
                    try
                    {
                        string aumid = TilePusher.Aumid(StudioPack.PackageName, id);
                        TilePusher.PushRawTagged(aumid, xml, "fx", out string e);
                        if (e != null) err = e;
                    }
                    catch (Exception ex) { err = ex.Message; }
                });
            }
            else if (mode == "flip")
            {
                string xml = makeFlip();
                string tag = "af" + run;
                System.Threading.Tasks.Parallel.For(1, 9, id =>
                {
                    try
                    {
                        string aumid = TilePusher.Aumid(StudioPack.PackageName, id);
                        TilePusher.PushRawTagged(aumid, xml, tag, out string e);
                        if (e != null) err = e;
                    }
                    catch (Exception ex) { err = ex.Message; }
                });


                int flipDelayMs = 450;
                try { int.TryParse(Environment.GetEnvironmentVariable("TTT_FLIP_FINISH_DELAY"), out flipDelayMs); } catch { }
                if (flipDelayMs < 0) flipDelayMs = 0;
                if (flipDelayMs > 2000) flipDelayMs = 2000;
                if (flipDelayMs > 0)
                {
                    System.Threading.Thread.Sleep(flipDelayMs);
                    string fixTag = tag;
                    System.Threading.Tasks.Parallel.For(1, 9, id =>
                    {
                        try
                        {
                            string aumid = TilePusher.Aumid(StudioPack.PackageName, id);
                            TilePusher.PushRawTagged(aumid, xml, fixTag, out string e);
                            if (e != null) err = e;
                        }
                        catch (Exception ex) { err = ex.Message; }
                    });
                }
            }
            else
            {
                for (int k = 0; k < repeats; k++)
                {
                    string xml = makePeek();
                    string tag = "ap" + run + "_" + k;
                    System.Threading.Tasks.Parallel.For(1, 9, id =>
                    {
                        try
                        {
                            string aumid = TilePusher.Aumid(StudioPack.PackageName, id);
                            TilePusher.PushRawTagged(aumid, xml, tag, out string e);
                            if (e != null) err = e;
                        }
                        catch (Exception ex) { err = ex.Message; }
                    });
                    if (k < repeats - 1 && gapMs > 0) System.Threading.Thread.Sleep(gapMs);
                }


                if (finishAlign)
                {
                    int tailDelayMs = 450;
                    try { int.TryParse(Environment.GetEnvironmentVariable("TTT_ANIM_FINISH_DELAY"), out tailDelayMs); } catch { }
                    if (tailDelayMs < 0) tailDelayMs = 0;
                    if (tailDelayMs > 3000) tailDelayMs = 3000;
                    if (tailDelayMs > 0) System.Threading.Thread.Sleep(tailDelayMs);


                    string xmlMode = Environment.GetEnvironmentVariable("TTT_ANIM_FINISH_XML") ?? "flip";
                    if (xmlMode != "peek") xmlMode = "flip";
                    string tailXml = xmlMode == "peek" ? makePeek() : makeFlip();

                    string tagMode = Environment.GetEnvironmentVariable("TTT_ANIM_FINISH_TAG") ?? "same";
                    string tailTag = tagMode == "new" ? ("at" + run)
                                   : tagMode == "fixed" ? "ap_tail"
                                   : ("ap" + run + "_" + (repeats - 1));
                    System.Threading.Tasks.Parallel.For(1, 9, id =>
                    {
                        try
                        {
                            string aumid = TilePusher.Aumid(StudioPack.PackageName, id);
                            TilePusher.PushRawTagged(aumid, tailXml, tailTag, out string e);
                            if (e != null) err = e;
                        }
                        catch (Exception ex) { err = ex.Message; }
                    });
                }
            }
            sw.Stop();

            string ack = "N=" + n + " mode=" + mode + " repeats=" + repeats + " gap=" + gapMs
                + "ms uri=" + uri + " elapsed=" + sw.Elapsed.TotalMilliseconds.ToString("F1") + "ms"
                + " at=" + DateTime.Now.ToString("HH:mm:ss.fff")
                + (err != null ? " err=" + err : "");
            try
            {
                App.NoWrite(Path.Combine(StudioStore.DataDir, "barrier_ack.txt"), ack,
                    new System.Text.UTF8Encoding(false));
            }
            catch { }
        }

        private static void RunPeekMix()
        {
            int n = 1, old = 0;
            try { int.TryParse(Environment.GetEnvironmentVariable("TTT_BARRIER_N"), out n); } catch { }
            try { int.TryParse(Environment.GetEnvironmentVariable("TTT_PEEK_OLD"), out old); } catch { }
            if (n < 1) n = 1; if (n > 24) n = 24;
            if (old < 1) old = (n > 1) ? n - 1 : 24;
            string newU = "ms-appdata:///local/s" + n.ToString("00") + ".png";
            string oldU = "ms-appdata:///local/s" + old.ToString("00") + ".png";
            string err = null;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            System.Threading.Tasks.Parallel.For(1, 9, id =>
            {
                try
                {
                    string aumid = TilePusher.Aumid(StudioPack.PackageName, id);
                    TilePusher.PushRawTagged(aumid, TilePusher.BuildPeekMixXml(oldU, newU), "pm" + DateTime.UtcNow.Ticks, out string e);
                    if (e != null) err = e;
                }
                catch (Exception ex) { err = ex.Message; }
            });
            sw.Stop();
            string ack = "PEEKMIX new=s" + n.ToString("00") + " old=s" + old.ToString("00")
                + " elapsed=" + sw.Elapsed.TotalMilliseconds.ToString("F1") + "ms" + (err != null ? " err=" + err : "");
            try { App.NoWrite(Path.Combine(StudioStore.DataDir, "barrier_ack.txt"), ack, new System.Text.UTF8Encoding(false)); } catch { }
        }

        private static void RunPinPush()
        {
            int n = 1, first = 1, count = 8;
            try { int.TryParse(Environment.GetEnvironmentVariable("TTT_BARRIER_N"), out n); } catch { }
            string sf = Environment.GetEnvironmentVariable("TTT_BARRIER_FIRST");
            string sc = Environment.GetEnvironmentVariable("TTT_BARRIER_COUNT");
            if (!string.IsNullOrEmpty(sf)) int.TryParse(sf, out first);
            if (!string.IsNullOrEmpty(sc)) int.TryParse(sc, out count);
            if (n < 1) n = 1; if (n > 24) n = 24;
            if (first < 1) first = 1; if (count < 1) count = 1;
            string uri = "ms-appdata:///local/s" + n.ToString("00") + ".png";
            string binding = "<image src=\"" + uri + "\" placement=\"background\" hint-overlay=\"0\"/>";
            string xml = "<tile><visual version=\"3\">";
            foreach (var t in new[] { "TileLarge", "TileWide", "TileMedium", "TileSmall" })
                xml += "<binding template=\"" + t + "\" branding=\"none\">" + binding + "</binding>";
            xml += "</visual></tile>";
            string[] results = new string[count];
            System.Threading.Tasks.Parallel.For(0, count, i =>
            {
                int id = first + i;
                try
                {
                    string aumid = TilePusher.Aumid(StudioPack.PackageName, id);
                    bool ok = TilePusher.PushRawTagged(aumid, xml, "pin", out string e);
                    results[i] = id + ":" + (ok ? "ok" : "fail " + e);
                }
                catch (Exception ex) { results[i] = id + ":ex " + ex.Message; }
            });
            try { App.NoWrite(Path.Combine(StudioStore.DataDir, "barrier_ack.txt"),
                "PIN n=" + n + " " + string.Join(" ", results), new System.Text.UTF8Encoding(false)); } catch { }
        }

        private static void RunPeekPush()
        {
            int n = 1, old = 0;
            try { int.TryParse(Environment.GetEnvironmentVariable("TTT_BARRIER_N"), out n); } catch { }
            try { int.TryParse(Environment.GetEnvironmentVariable("TTT_PEEK_OLD"), out old); } catch { }
            if (n < 1) n = 1; if (n > 24) n = 24;
            if (old < 1) old = (n > 1) ? n - 1 : 24;

            int repeats = 4, gapMs = 70;
            try { int.TryParse(Environment.GetEnvironmentVariable("TTT_ANIM_REPEATS"), out repeats); } catch { }
            try { int.TryParse(Environment.GetEnvironmentVariable("TTT_ANIM_GAP_MS"), out gapMs); } catch { }
            if (repeats < 2) repeats = 2; if (repeats > 12) repeats = 12;
            if (gapMs < 60) gapMs = 60; if (gapMs > 500) gapMs = 500;

            string newPath = "ms-appdata:///local/s" + n.ToString("00") + ".png";
            string oldPath = "ms-appdata:///local/s" + old.ToString("00") + ".png";

            TilePusher.SeedSwitchTag(DateTime.UtcNow.Ticks % 1000000000L);


            var sw = System.Diagnostics.Stopwatch.StartNew();
            string err = null;
            System.Threading.Tasks.Parallel.For(1, 9, id =>
            {
                try
                {
                    string aumid = TilePusher.Aumid(StudioPack.PackageName, id);
                    var one = new System.Collections.Generic.List<TilePusher.PeekPair>
                    {
                        new TilePusher.PeekPair
                        {
                            Aumid = aumid, OldImage = oldPath, NewImage = newPath,
                            TileId = id, Mode = "peek"
                        }
                    };
                    string e = TilePusher.PushPeekPairBatch(one, gapMs, repeats);
                    if (e != null) err = e;
                }
                catch (Exception ex) { err = ex.Message; }
            });
            sw.Stop();
            string ack = "PEEKPUSH new=s" + n.ToString("00") + " old=s" + old.ToString("00")
                + " repeats=" + repeats + " gap=" + gapMs + "ms tiles=8 perTile=true"
                + " elapsed=" + sw.Elapsed.TotalMilliseconds.ToString("F1") + "ms"
                + (err != null ? " err=" + err : "");
            try
            {
                App.NoWrite(Path.Combine(StudioStore.DataDir, "barrier_ack.txt"), ack,
                    new System.Text.UTF8Encoding(false));
            }
            catch { }
        }

        private static void RunQueuePush()
        {
            int tile = 1, start = 1;
            try { int.TryParse(Environment.GetEnvironmentVariable("TTT_BARRIER_TILE"), out tile); } catch { }
            try { int.TryParse(Environment.GetEnvironmentVariable("TTT_PEEK_OLD"), out start); } catch { }
            if (tile < 0) tile = 0; if (tile > 8) tile = 0;
            if (start < 1) start = 1; if (start > 20) start = 20;
            var imgs = new System.Collections.Generic.List<string>();
            for (int k = 0; k < 5; k++)
                imgs.Add("ms-appdata:///local/s" + (start + k).ToString("00") + ".png");

            string err = null;
            int lo = tile == 0 ? 1 : tile, hi = tile == 0 ? 8 : tile;
            try
            {
                long gen = DateTime.UtcNow.Ticks % 100000;
                System.Threading.Tasks.Parallel.For(lo, hi + 1, id =>
                {
                    try
                    {
                        string aumid = TilePusher.Aumid(StudioPack.PackageName, id);
                        var updater = Windows.UI.Notifications.TileUpdateManager.CreateTileUpdaterForApplication(aumid);
                        updater.Clear();
                        updater.EnableNotificationQueue(true);
                        updater.EnableNotificationQueueForSquare150x150(true);
                        updater.EnableNotificationQueueForWide310x150(true);
                        updater.EnableNotificationQueueForSquare310x310(true);
                        for (int k = 0; k < imgs.Count; k++)
                        {
                            string staged = TilePusher.StagedUri(imgs[k]);
                            if (string.IsNullOrEmpty(staged)) continue;
                            var doc = new Windows.Data.Xml.Dom.XmlDocument();
                            doc.LoadXml(TilePusher.BuildPeekXmlForTest(staged, k, imgs.Count));
                            updater.Update(new Windows.UI.Notifications.TileNotification(doc)
                            {
                                Tag = "q" + gen + "_" + k,
                                ExpirationTime = DateTimeOffset.Now.AddDays(30)
                            });
                        }
                    }
                    catch (Exception ex) { err = ex.Message; }
                });
            }
            catch (Exception ex) { err = ex.Message; }
            string ack = "QUEUEPUSH tile=" + (tile == 0 ? "all" : tile.ToString()) + " start=s" + start.ToString("00")
                + " n=5" + (err != null ? " err=" + err : "");
            try { App.NoWrite(Path.Combine(StudioStore.DataDir, "barrier_ack.txt"), ack, new System.Text.UTF8Encoding(false)); }
            catch { }
        }

        private static void RunBarrierPush()
        {
            int n = 1;
            try { int.TryParse(Environment.GetEnvironmentVariable("TTT_BARRIER_N"), out n); } catch { }
            if (n < 1) n = 1;
            if (n > 24) n = 24;

            int firstTile = 1, tileCount = 8;
            string sf = Environment.GetEnvironmentVariable("TTT_BARRIER_FIRST");
            string sc = Environment.GetEnvironmentVariable("TTT_BARRIER_COUNT");
            if (!string.IsNullOrEmpty(sf) && int.TryParse(sf, out int f)) firstTile = f;
            if (!string.IsNullOrEmpty(sc) && int.TryParse(sc, out int c)) tileCount = c;
            if (firstTile < 1) firstTile = 1;
            if (tileCount < 1) tileCount = 1;

            string uri = "ms-appdata:///local/s" + n.ToString("00") + ".png";
            string binding = "<image src=\"" + uri + "\" placement=\"background\" />";
            string xml = "<tile><visual version=\"3\">"
                + "<binding template=\"TileLarge\">" + binding + "</binding>"
                + "<binding template=\"TileWide\">" + binding + "</binding>"
                + "<binding template=\"TileMedium\">" + binding + "</binding>"
                + "<binding template=\"TileSmall\">" + binding + "</binding>"
                + "</visual></tile>";

            string tag = "b" + DateTime.UtcNow.Ticks.ToString("X");
            var sw = System.Diagnostics.Stopwatch.StartNew();
            string[] results = new string[tileCount];
            System.Threading.Tasks.Parallel.For(0, tileCount, i =>
            {
                int id = firstTile + i;
                try
                {
                    string aumid = TilePusher.Aumid(StudioPack.PackageName, id);
                    bool ok = TilePusher.PushRawTagged(aumid, xml, tag, out string err);
                    results[i] = id + ":" + (ok ? "ok" : "fail " + err);
                }
                catch (Exception ex) { results[i] = id + ":ex " + ex.Message; }
            });

            int flipDelayMs = 250;
            try { int.TryParse(Environment.GetEnvironmentVariable("TTT_FLIP_FINISH_DELAY"), out flipDelayMs); } catch { }
            if (flipDelayMs < 0) flipDelayMs = 0;
            if (flipDelayMs > 2000) flipDelayMs = 2000;
            if (flipDelayMs > 0)
            {
                System.Threading.Thread.Sleep(flipDelayMs);
                string fixTag = tag;
                System.Threading.Tasks.Parallel.For(0, tileCount, i =>
                {
                    int id = firstTile + i;
                    try
                    {
                        string aumid = TilePusher.Aumid(StudioPack.PackageName, id);
                        TilePusher.PushRawTagged(aumid, xml, fixTag, out string e);
                    }
                    catch { }
                });
            }
            sw.Stop();

            string ack = "N=" + n + " uri=" + uri + " tiles=" + tileCount + " elapsed=" + sw.Elapsed.TotalMilliseconds.ToString("F1") + "ms"
                + " at=" + DateTime.Now.ToString("HH:mm:ss.fff")
                + "\r\n" + string.Join("\r\n", results);
            try
            {
                App.NoWrite(Path.Combine(StudioStore.DataDir, "barrier_ack.txt"), ack,
                    new System.Text.UTF8Encoding(false));
            }
            catch { }
        }

        private static void RunWaterfallPush()
        {
            int n = 1;
            try { int.TryParse(Environment.GetEnvironmentVariable("TTT_BARRIER_N"), out n); } catch { }
            if (n < 1) n = 1;
            if (n > 24) n = 24;

            int stepMs = 70;
            try { int.TryParse(Environment.GetEnvironmentVariable("TTT_WF_STEP_MS"), out stepMs); } catch { }
            if (stepMs < 0) stepMs = 0;
            if (stepMs > 500) stepMs = 500;

            int firstTile = 1, tileCount = 8;
            string sf = Environment.GetEnvironmentVariable("TTT_BARRIER_FIRST");
            string sc = Environment.GetEnvironmentVariable("TTT_BARRIER_COUNT");
            if (!string.IsNullOrEmpty(sf) && int.TryParse(sf, out int f)) firstTile = f;
            if (!string.IsNullOrEmpty(sc) && int.TryParse(sc, out int c)) tileCount = c;
            if (firstTile < 1) firstTile = 1;
            if (tileCount < 1) tileCount = 1;

            string uri = "ms-appdata:///local/s" + n.ToString("00") + ".png";
            string binding = "<image src=\"" + uri + "\" placement=\"background\" />";
            string xml = "<tile><visual version=\"3\">"
                + "<binding template=\"TileLarge\">" + binding + "</binding>"
                + "<binding template=\"TileWide\">" + binding + "</binding>"
                + "<binding template=\"TileMedium\">" + binding + "</binding>"
                + "<binding template=\"TileSmall\">" + binding + "</binding>"
                + "</visual></tile>";

            var sw = System.Diagnostics.Stopwatch.StartNew();
            var results = new System.Collections.Generic.List<string>();
            for (int i = 0; i < tileCount; i++)
            {
                int id = firstTile + i;

                string tag = "w" + id + "_" + DateTime.UtcNow.Ticks.ToString("X");
                long atMs = sw.ElapsedMilliseconds;
                try
                {
                    string aumid = TilePusher.Aumid(StudioPack.PackageName, id);
                    bool ok = TilePusher.PushRawTagged(aumid, xml, tag, out string err);
                    results.Add(id + ":" + (ok ? "ok" : "fail " + err) + "@" + atMs + "ms");
                }
                catch (Exception ex) { results.Add(id + ":ex " + ex.Message + "@" + atMs + "ms"); }
                if (i < tileCount - 1 && stepMs > 0) System.Threading.Thread.Sleep(stepMs);
            }
            sw.Stop();

            string ack = "N=" + n + " uri=" + uri + " step=" + stepMs + "ms tiles=" + tileCount
                + " elapsed=" + sw.Elapsed.TotalMilliseconds.ToString("F1") + "ms"
                + " at=" + DateTime.Now.ToString("HH:mm:ss.fff")
                + "\r\n" + string.Join("\r\n", results);
            try
            {
                App.NoWrite(Path.Combine(StudioStore.DataDir, "barrier_ack.txt"), ack,
                    new System.Text.UTF8Encoding(false));
            }
            catch { }
        }

        private static void RunBarrierClear()
        {
            try
            {
                for (int id = 1; id <= 8; id++)
                {
                    string aumid = TilePusher.Aumid(StudioPack.PackageName, id);
                    var updater = Windows.UI.Notifications.TileUpdateManager.CreateTileUpdaterForApplication(aumid);
                    updater.Clear();
                }
            }
            catch { }
        }

        private static void RunPushTest()
        {
            var sb = new System.Text.StringBuilder();
            int tileId = 1;
            try { int.TryParse(Environment.GetEnvironmentVariable("TTT_PUSH_TILE"), out tileId); } catch { }
            if (tileId <= 0) tileId = 1;
            string variant = Environment.GetEnvironmentVariable("TTT_PUSH_VARIANT") ?? "current";

            string xml;
            switch (variant)
            {
                case "textonly":
                    xml = "<tile><visual version=\"3\"><binding template=\"TileLarge\">"
                        + "<text hint-style=\"title\">纯文字测试</text>"
                        + "<text hint-style=\"body\">第二行</text>"
                        + "</binding></visual></tile>";
                    break;
                case "imageonly":
                    xml = File.Exists(Path.Combine(StudioStore.DataDir, "last-tile.xml"))
                        ? System.Text.RegularExpressions.Regex.Replace(
                            File.ReadAllText(Path.Combine(StudioStore.DataDir, "last-tile.xml")),
                            "<text[^>]*>[^<]*</text>", "")
                        : "";
                    break;
                default:
                    xml = File.Exists(Path.Combine(StudioStore.DataDir, "last-tile.xml"))
                        ? File.ReadAllText(Path.Combine(StudioStore.DataDir, "last-tile.xml")) : "";
                    break;
            }

            sb.AppendLine("tile=" + tileId + " variant=" + variant);
            sb.AppendLine("xml=" + xml);
            string err;
            bool ok = false;
            try
            {
                string aumid = TilePusher.Aumid(StudioPack.PackageName, tileId);
                sb.AppendLine("aumid=" + aumid);
                ok = TilePusher.PushRaw(aumid, xml, out err);
                sb.AppendLine("ok=" + ok + " err=" + err);
            }
            catch (Exception ex) { sb.AppendLine("FAIL " + ex); }

            try
            {
                App.NoWrite(Path.Combine(StudioStore.DataDir, "pushtest.txt"),
                    sb.ToString(), new System.Text.UTF8Encoding(false));
            }
            catch { }
        }

        private static void RunPeekProbe(int tileId, int rounds, int gapMs, string peekImg, string bgImg)
        {
            var sb = new System.Text.StringBuilder();
            sb.AppendLine("peekprobe tile=" + tileId + " rounds=" + rounds + " gap=" + gapMs + "ms");
            sb.AppendLine("peek=" + peekImg);
            sb.AppendLine("bg=" + bgImg);
            Flush(sb);
            try
            {
                string aumid = TilePusher.Aumid(StudioPack.PackageName, tileId);
                var updater = Windows.UI.Notifications.TileUpdateManager.CreateTileUpdaterForApplication(aumid);

                updater.Clear();
                System.Threading.Thread.Sleep(400);
                sb.AppendLine("cleared at " + DateTime.Now.ToString("HH:mm:ss.fff"));
                Flush(sb);
                TilePusher.DisableQueueAll(updater);

                for (int k = 0; k < rounds; k++)
                {
                    var doc = new Windows.Data.Xml.Dom.XmlDocument();
                    string xml = TilePusher.BuildXmlFrame(peekImg);
                    doc.LoadXml(xml);
                    string tag = "probe" + k;
                    updater.Update(new Windows.UI.Notifications.TileNotification(doc)
                    {
                        Tag = tag,
                        ExpirationTime = DateTimeOffset.Now.AddMinutes(5)
                    });
                    sb.AppendLine("round " + k + " tag=" + tag + " at " + DateTime.Now.ToString("HH:mm:ss.fff"));
                    Flush(sb);
                    if (k < rounds - 1) System.Threading.Thread.Sleep(gapMs);
                }
                sb.AppendLine("done");
            }
            catch (Exception ex) { sb.AppendLine("FAIL " + ex); }
            Flush(sb);
            System.Environment.Exit(0);
        }

        private static void RunAnimProbe(int tileId, int frames, int frameMs, string fileList, bool sameTag)
        {
            var sb = new System.Text.StringBuilder();
            sb.AppendLine("animprobe tile=" + tileId + " frames=" + frames + " frame=" + frameMs + "ms");
            Flush(sb);
            try
            {
                string[] names = (fileList ?? "").Split(',');
                string ls = System.IO.Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "Packages", StudioPack.PackageName + "_" + TilePusher.CertHash, "LocalState");
                string aumid = TilePusher.Aumid(StudioPack.PackageName, tileId);
                var updater = Windows.UI.Notifications.TileUpdateManager.CreateTileUpdaterForApplication(aumid);
                updater.Clear();
                System.Threading.Thread.Sleep(400);
                updater.EnableNotificationQueue(false);
                updater.EnableNotificationQueueForSquare150x150(false);
                updater.EnableNotificationQueueForWide310x150(false);
                updater.EnableNotificationQueueForSquare310x310(false);
                DateTimeOffset exp = DateTimeOffset.Now.AddMinutes(10);
                string gen = (DateTime.UtcNow.Ticks % 100000).ToString();
                for (int k = 0; k < frames && k < names.Length; k++)
                {
                    string src = "ms-appdata:///local/" + names[k].Trim();
                    var doc = new Windows.Data.Xml.Dom.XmlDocument();
                    doc.LoadXml(TilePusher.BuildXmlFrame(src));
                    string tg = sameTag ? "animfix" : ("anim" + gen + "_" + k);
                    updater.Update(new Windows.UI.Notifications.TileNotification(doc)
                    {
                        Tag = tg,
                        ExpirationTime = exp
                    });
                    sb.AppendLine("frame " + k + " " + names[k] + " tag=" + tg + " at " + DateTime.Now.ToString("HH:mm:ss.fff"));
                    Flush(sb);
                    if (k < frames - 1) System.Threading.Thread.Sleep(frameMs);
                }
                sb.AppendLine("done");
            }
            catch (Exception ex) { sb.AppendLine("FAIL " + ex); }
            Flush(sb);
            System.Environment.Exit(0);
        }

        private static void RunPushAfter(int seconds)
        {
            var sb = new System.Text.StringBuilder();
            int tileId = 1;
            try { int.TryParse(Environment.GetEnvironmentVariable("TTT_PUSH_TILE"), out tileId); } catch { }
            if (tileId <= 0) tileId = 1;

            sb.AppendLine("pushafter delay=" + seconds + "s tile=" + tileId
                + " at " + DateTime.Now.ToString("HH:mm:ss.fff"));
            try
            {
                var cfg = SlideEngine.Load();
                var slots = new System.Collections.Generic.List<string>();
                foreach (var p in SlideQueue.Slots(cfg, tileId))
                    if (!string.IsNullOrWhiteSpace(p) && System.IO.File.Exists(p)) slots.Add(p);
                sb.AppendLine("slots=" + slots.Count);
                for (int k = 0; k < seconds; k++)
                {
                    sb.AppendLine("tick " + k + " " + DateTime.Now.ToString("HH:mm:ss.fff"));
                    System.Threading.Thread.Sleep(1000);
                }
                string aumid = TilePusher.Aumid(StudioPack.PackageName, tileId);
                sb.AppendLine("push at " + DateTime.Now.ToString("HH:mm:ss.fff"));
                Flush(sb);

                var err = System.Threading.Tasks.Task.Run(
                    () => SlideQueue.PushAsync(tileId, slots)).GetAwaiter().GetResult();
                sb.AppendLine("result=" + (err == null ? "OK" : err));
            }
            catch (Exception ex) { sb.AppendLine("FAIL " + ex); }

            try
            {
                App.NoWrite(Path.Combine(StudioStore.DataDir, "pushafter.txt"),
                    sb.ToString(), new System.Text.UTF8Encoding(false));
            }
            catch { }
        }

        private static void Flush(System.Text.StringBuilder sb)
        {
            try
            {
                App.NoWrite(Path.Combine(StudioStore.DataDir, "pushafter.txt"),
                    sb.ToString(), new System.Text.UTF8Encoding(false));
            }
            catch { }
        }

        private static void RunClearTile()
        {
            var sb = new System.Text.StringBuilder();
            int tileId = 1;
            try { int.TryParse(Environment.GetEnvironmentVariable("TTT_CLEAR_TILE"), out tileId); } catch { }
            if (tileId <= 0) tileId = 1;

            sb.AppendLine("tile=" + tileId);
            try
            {
                sb.AppendLine("before: dynamic=" + SlideEngine.DynamicOn(SlideEngine.Load(), tileId)
                              + " pushed=" + TileContentStore.IsPushed(tileId));

                SlideEngine.SetDynamic(tileId, false);
                TileContentStore.MarkCleared(tileId);

                sb.AppendLine("after: dynamic=" + SlideEngine.DynamicOn(SlideEngine.Load(), tileId)
                              + " pushed=" + TileContentStore.IsPushed(tileId));
                sb.AppendLine("ok");
            }
            catch (Exception ex) { sb.AppendLine("FAIL " + ex); }

            try
            {
                App.NoWrite(Path.Combine(StudioStore.DataDir, "cleartile.txt"),
                    sb.ToString(), new System.Text.UTF8Encoding(false));
            }
            catch { }
        }

        private static void RunToggleCheck()
        {
            var sb = new System.Text.StringBuilder();
            int tileId = 1;
            try { int.TryParse(Environment.GetEnvironmentVariable("TTT_TOGGLE_TILE"), out tileId); } catch { }
            if (tileId <= 0) tileId = 1;

            sb.AppendLine("tile=" + tileId);
            try
            {
                sb.AppendLine("hasContent=" + !string.IsNullOrWhiteSpace(TileContentStore.Load(tileId).Xml));
                DumpFlags(sb, "初始", tileId);

                SlideEngine.SetDynamic(tileId, false);
                DumpFlags(sb, "关后", tileId);

                SlideEngine.SetDynamic(tileId, true);
                DumpFlags(sb, "开后", tileId);

                sb.AppendLine("ok");
            }
            catch (Exception ex) { sb.AppendLine("FAIL " + ex); }

            try
            {
                App.NoWrite(Path.Combine(StudioStore.DataDir, "togglecheck.txt"),
                    sb.ToString(), new System.Text.UTF8Encoding(false));
            }
            catch { }
        }

        private static void DumpFlags(System.Text.StringBuilder sb, string tag, int tileId)
        {
            var c = SlideEngine.Load();
            sb.AppendLine("[" + tag + "] 磁贴管理(动态)=" + SlideEngine.DynamicOn(c, tileId)
                + "  幻灯片(播放)=" + SlideEngine.PlayOn(c, tileId)
                + "  pushed=" + TileContentStore.IsPushed(tileId)
                + "  TileDynamic=" + FlagOf(c.TileDynamic, tileId)
                + "  TilePlay=" + FlagOf(c.TilePlay, tileId));
        }

        private static void RunFixTile()
        {
            int id = 1;
            try
            {
                string v = Environment.GetEnvironmentVariable("TTT_FIX_TILE");
                if (!string.IsNullOrEmpty(v)) int.TryParse(v, out id);
            }
            catch { }

            var sb = new System.Text.StringBuilder();
            try
            {
                sb.AppendLine("tile=" + id);
                sb.AppendLine("before=" + TileSysState.Of(id));
                bool ok = TileSysState.TryEnable(id);
                sb.AppendLine("TryEnable=" + ok);
                sb.AppendLine("after=" + TileSysState.Of(id));
            }
            catch (Exception ex)
            {
                sb.AppendLine("ERR " + ex.GetType().Name + ": " + ex.Message);
            }

            try
            {
                App.NoWrite(Path.Combine(StudioStore.DataDir, "fixtile.txt"),
                    sb.ToString(), new System.Text.UTF8Encoding(false));
            }
            catch { }
        }

        private static void RunTileState()
        {
            var sb = new System.Text.StringBuilder();
            foreach (var t in StudioStore.Load().Tiles)
            {
                string aumid = TilePusher.Aumid(StudioPack.PackageName, t.Id);
                sb.Append("T" + t.Id + " " + aumid + "  ");
                try
                {
                    var up = Windows.UI.Notifications.TileUpdateManager
                        .CreateTileUpdaterForApplication(aumid);
                    sb.Append("Setting=" + up.Setting);
                }
                catch (Exception ex)
                {
                    sb.Append("ERR " + ex.GetType().Name + ": " + ex.Message);
                }
                sb.AppendLine();
            }

            try
            {
                App.NoWrite(Path.Combine(StudioStore.DataDir, "tilestate.txt"),
                    sb.ToString(), new System.Text.UTF8Encoding(false));
            }
            catch { }
        }

        private static string FlagOf(System.Collections.Generic.Dictionary<string, bool> d, int tileId)
        {
            if (d == null) return "-";
            return d.TryGetValue("T" + tileId, out bool v) ? v.ToString() : "-";
        }

        private static System.Threading.Mutex _guiMutex;

        private static bool AcquireGuiMutex()
        {
            try
            {
                bool createdNew;
                _guiMutex = new System.Threading.Mutex(true, @"Global\TTTTileStudio.GUI", out createdNew);
                if (createdNew) return true;
                _guiMutex.Dispose();
                _guiMutex = null;
                return false;
            }
            catch { return true; }
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string cls, string title);
        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr h, int cmd);
        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr h);

        private static readonly string WakeEventName = @"Global\TTTTileStudio.Wake";
        private static System.Threading.EventWaitHandle _wakeHandle;
        private static System.Threading.Thread _wakeThread;

        private static bool ActivateExisting()
        {

            try
            {
                IntPtr h = FindWindowEx(IntPtr.Zero, IntPtr.Zero, "WinUIDesktopWin32WindowClass", "TTTTile Studio");
                if (h != IntPtr.Zero)
                {
                    ShowWindow(h, 9);
                    SetForegroundWindow(h);
                    return true;
                }
            }
            catch { }

            try
            {
                using (var ev = System.Threading.EventWaitHandle.OpenExisting(WakeEventName))
                {
                    ev.Set();
                    return true;
                }
            }
            catch { }

            return false;
        }

        private static void StartWakeListener()
        {
            try
            {
                _wakeHandle = new System.Threading.EventWaitHandle(false,
                    System.Threading.EventResetMode.AutoReset, WakeEventName);
                _wakeThread = new System.Threading.Thread(() =>
                {
                    while (_wakeHandle != null)
                    {
                        try { _wakeHandle.WaitOne(); }
                        catch { return; }
                        try
                        {
                            var w = MainWindow as MainWindow;
                            if (w != null)
                            {

                                w.DispatcherQueue.TryEnqueue(() => w.ShowFromWake());
                            }
                        }
                        catch { }
                    }
                })
                { IsBackground = true };
                _wakeThread.Start();
            }
            catch { }
        }

        public static bool DebugLog { get; set; }

        public static void Log(string s) { }

        public static void WriteLog(string s) { }

        public static void NoWrite(string path, string content, System.Text.Encoding enc = null) { }
    }
}
