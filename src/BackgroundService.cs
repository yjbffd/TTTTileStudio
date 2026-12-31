using System;
using System.Diagnostics;
using System.IO;
using System.Text;
namespace TTTTileStudio
{
    public static class BackgroundService
    {
        public const string TaskName = "TTTTileStudio Slide";
        public const string TaskCommand = "/tray";
        public const string EngineExeName = "磁贴动画引擎.exe";
        public static string PrepareEngineExe()
        {
            try
            {
                string mainExe = Process.GetCurrentProcess().MainModule.FileName;
                string dir = Path.GetDirectoryName(mainExe);
                string baseName = Path.GetFileNameWithoutExtension(mainExe);
                string target = Path.Combine(dir, EngineExeName);
                string engineBase = Path.GetFileNameWithoutExtension(EngineExeName);
                string[] pairs = new[]
                {
                    mainExe,
                    Path.Combine(dir, baseName + ".runtimeconfig.json"),
                    Path.Combine(dir, baseName + ".deps.json")
                };
                foreach (var src in pairs)
                {
                    if (!File.Exists(src)) continue;
                    string srcName = Path.GetFileName(src);
                    string suffix;
                    if (string.Equals(srcName, Path.GetFileName(mainExe), StringComparison.OrdinalIgnoreCase))
                        suffix = "";
                    else if (srcName.StartsWith(baseName, StringComparison.OrdinalIgnoreCase))
                        suffix = srcName.Substring(baseName.Length);
                    else
                        suffix = Path.GetExtension(src);
                    string dst = Path.Combine(dir, engineBase + suffix);
                    if (string.Equals(Path.GetFullPath(src), Path.GetFullPath(dst),
                        StringComparison.OrdinalIgnoreCase)) continue;
                    File.Copy(src, dst, true);
                }
                return File.Exists(target) ? target : mainExe;
            }
            catch { return Process.GetCurrentProcess().MainModule.FileName; }
        }
        public static string ExpectedEngineExe()
        {
            try
            {
                string mainExe = Process.GetCurrentProcess().MainModule.FileName;
                string target = Path.Combine(Path.GetDirectoryName(mainExe), EngineExeName);
                return File.Exists(target) ? target : mainExe;
            }
            catch { return ""; }
        }
        public static string DaemonStatePath
        {
            get { return Path.Combine(StudioStore.DataDir, "daemon.json"); }
        }
        public static int RunDaemon()
        {
            try
            {
                if (StopRequested())
                {
                    App.WriteAlways("[daemon] 检测到停止标记，常驻直接退出，不接手");
                    return 0;
                }
            }
            catch { }
            App.WriteLog("daemon: 常驻进程启动");
            if (!AcquireDaemonLock())
            {
                App.WriteLog("daemon: 已经有常驻实例在跑，退出");
                return 0;
            }
            try
            {
                var cfg = SlideEngine.Load();
                if (!cfg.Enabled)
                {
                    App.WriteLog("daemon: 幻灯片没开，不需要常驻");
                    WriteState("stopped", "幻灯片未开启");
                    return 0;
                }
                WriteState("running", "幻灯片轮播中常驻");
                SlideEngine.StartDaemon(cfg);
                bool owning = SlideEngine.IsRunning;
                App.WriteLog(owning
                    ? "daemon: 幻灯片已启动，等退出信号"
                    : "daemon: 界面正在轮播，常驻待命每 2 秒尝试接手");
                int tick = 0;
                while (true)
                {
                    System.Threading.Thread.Sleep(500);
                    if (StopRequested())
                    {
                        App.WriteLog("daemon: 收到退出信号");
                        SlideEngine.StopDaemon();
                        WriteState("stopped", "已停止");
                        return 0;
                    }
                    if (owning && !SlideEngine.IsRunning)
                    {
                        owning = false;
                        WriteState("idle", "幻灯片已停止，常驻待命");
                    }
                    if (!owning && (++tick % 4) == 0)
                    {
                        var fresh = SlideEngine.Load();
                        if (!fresh.Enabled)
                        {
                            App.WriteLog("daemon: 幻灯片未开启，退出常驻");
                            WriteState("stopped", "幻灯片未开启");
                            return 0;
                        }
                        cfg = fresh;
                        SlideEngine.StartDaemon(cfg);
                        owning = SlideEngine.IsRunning;
                        App.WriteLog(owning
                            ? "daemon: 已接手界面已退出"
                            : "daemon: 仍被别的进程占用，继续待命");
                        if (owning) WriteState("running", "幻灯片轮播中常驻");
                    }
                }
            }
            catch (Exception ex)
            {
                App.WriteLog("daemon FAIL: " + ex);
                WriteState("error", ex.Message);
                return 1;
            }
            finally
            {
                ReleaseDaemonLock();
            }
        }
        private static string _stopFile = "";
        private static System.Threading.Mutex _daemonMutex;
        private static bool _ownsDaemonLock;
        private static bool AcquireDaemonLock()
        {
            string name = @"Global\TTTTileStudio.Daemon";
            System.Threading.Mutex mx = null;
            try
            {
                bool createdNew;
                mx = new System.Threading.Mutex(false, name, out createdNew);
                bool got = false;
                try { got = mx.WaitOne(0); }
                catch (System.Threading.AbandonedMutexException) { got = true; }
                if (got) { _daemonMutex = mx; _ownsDaemonLock = true; return true; }
                try { mx.Dispose(); } catch { }
            }
            catch { try { if (mx != null) mx.Dispose(); } catch { } }
            _daemonMutex = null; _ownsDaemonLock = false; return false;
        }
        private static void ReleaseDaemonLock()
        {
            if (!_ownsDaemonLock) return;
            try
            {
                if (_daemonMutex != null) _daemonMutex.ReleaseMutex();
            }
            catch { }
            finally
            {
                try { if (_daemonMutex != null) _daemonMutex.Dispose(); } catch { }
                _daemonMutex = null;
                _ownsDaemonLock = false;
            }
        }
        private static bool StopRequested()
        {
            try
            {
                if (_stopFile == "")
                    _stopFile = Path.Combine(StudioStore.DataDir, "daemon.stop");
                return File.Exists(_stopFile);
            }
            catch { return false; }
        }
        public static void RequestStop()
        {
            string f = Path.Combine(StudioStore.DataDir, "daemon.stop");
            for (int i = 0; i < 2; i++)
            {
                try { File.WriteAllText(f, DateTime.Now.ToString("s")); return; }
                catch (Exception ex) { try { App.WriteAlways("[exit] 写停后台标记失败（第" + (i + 1) + "次）：" + ex.Message); } catch { } }
            }
        }
        public static void ClearStop()
        {
            try
            {
                string f = Path.Combine(StudioStore.DataDir, "daemon.stop");
                if (File.Exists(f)) File.Delete(f);
            }
            catch { }
        }
        private static string _lastState;
        private static string _lastDetail;
        private static readonly object _stateLock = new object();
        public static void WriteState(string state, string detail)
        {
            state = state ?? "";
            detail = detail ?? "";
            lock (_stateLock)
            {
                if (state == _lastState && detail == _lastDetail) return;
                try
                {
                    string path = DaemonStatePath;
                    string dir = Path.GetDirectoryName(path);
                    if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                    string json = System.Text.Json.JsonSerializer.Serialize(new
                    {
                        state,
                        detail,
                        time = DateTime.Now.ToString("s")
                    });
                    string tmp = path + "." + System.Diagnostics.Process.GetCurrentProcess().Id + ".tmp";
                    File.WriteAllText(tmp, json, new UTF8Encoding(false));
                    File.Move(tmp, path, true);
                    _lastState = state;
                    _lastDetail = detail;
                }
                catch { }
            }
        }
        private static void SplitCommand(string raw, out string exe, out string args)
        {
            exe = "";
            args = "";
            string s = (raw ?? "").Trim();
            if (s.Length == 0) return;
            if (s.StartsWith("\""))
            {
                int endQ = s.IndexOf('"', 1);
                if (endQ > 1)
                {
                    exe = s.Substring(1, endQ - 1);
                    args = s.Substring(endQ + 1).Trim();
                    return;
                }
            }
            int ei = s.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
            if (ei > 0 && (s.Length == ei + 4 || char.IsWhiteSpace(s[ei + 4])))
            {
                exe = s.Substring(0, ei + 4);
                args = s.Substring(ei + 4).Trim();
                return;
            }
            int sp = s.IndexOf(' ');
            if (sp > 0) { exe = s.Substring(0, sp); args = s.Substring(sp + 1).Trim(); }
            else exe = s;
        }
        private static bool TryQueryTaskExecutable(out string raw, out string exe, out string args)
        {
            raw = "";
            exe = "";
            args = "";
            try
            {
                string outp, err;
                int code = RunHidden("schtasks.exe", "/Query /TN \"" + TaskName + "\" /FO LIST /V",
                    out outp, out err);
                if (code != 0 || string.IsNullOrEmpty(outp)) return false;
                foreach (string line in outp.Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries))
                {
                    string l = line.Trim();
                    if (l.StartsWith("要运行的任务:", StringComparison.Ordinal) ||
                        l.StartsWith("Task to run:", StringComparison.OrdinalIgnoreCase) ||
                        (raw.Length == 0 && l.IndexOf(".exe", StringComparison.OrdinalIgnoreCase) >= 0))
                    {
                        int c = l.IndexOf(':');
                        if (c >= 0) raw = l.Substring(c + 1).Trim();
                        break;
                    }
                }
                if (string.IsNullOrEmpty(raw)) return false;
                SplitCommand(raw, out exe, out args);
                return exe.Length > 0;
            }
            catch { return false; }
        }
        private static string FullOrRaw(string path)
        {
            try { return Path.GetFullPath(path); } catch { return path ?? ""; }
        }
        public static bool TaskInstalled(out string detail)
        {
            detail = "";
            try
            {
                string raw, exe, args;
                if (!TryQueryTaskExecutable(out raw, out exe, out args))
                {
                    detail = "未注册";
                    return false;
                }
                string expected = ExpectedEngineExe();
                if (expected.Length == 0) { detail = "定位当前程序目录失败"; return false; }
                string gotFull = FullOrRaw(exe), expFull = FullOrRaw(expected);
                if (!string.Equals(gotFull, expFull, StringComparison.OrdinalIgnoreCase))
                {
                    detail = "任务指向其他位置：" + gotFull + "（当前程序：" + expFull + "）";
                    return false;
                }
                if (args.IndexOf(TaskCommand, StringComparison.OrdinalIgnoreCase) < 0)
                {
                    detail = "任务参数不对：" + (args.Length == 0 ? "缺少 " + TaskCommand : args);
                    return false;
                }
                detail = "已注册";
                return true;
            }
            catch (Exception ex) { detail = ex.Message; return false; }
        }
        private static string ReadScriptResult(string path)
        {
            try
            {
                if (!File.Exists(path)) return "";
                string s = File.ReadAllText(path).Trim();
                if (s.StartsWith("OK", StringComparison.OrdinalIgnoreCase)) return "";
                if (s.StartsWith("FAIL:", StringComparison.OrdinalIgnoreCase)) s = s.Substring(5).Trim();
                return s;
            }
            catch { return ""; }
        }
        private static bool IsCancelled(Exception ex)
        {
            try
            {
                var w = ex as System.ComponentModel.Win32Exception;
                if (w != null && w.NativeErrorCode == 1223) return true;
                string m = ex.Message ?? "";
                return m.IndexOf("canceled", StringComparison.OrdinalIgnoreCase) >= 0
                    || m.IndexOf("cancelled", StringComparison.OrdinalIgnoreCase) >= 0
                    || m.IndexOf("取消", StringComparison.Ordinal) >= 0;
            }
            catch { return false; }
        }
        public static bool InstallTask(out string detail)
        {
            detail = "";
            string exe = PrepareEngineExe();
            string resultPath = Path.Combine(StudioStore.DataDir, "install_task_result.txt");
            try { if (File.Exists(resultPath)) File.Delete(resultPath); } catch { }
            string ps = BuildTaskScript(exe, resultPath);
            string scriptPath = Path.Combine(StudioStore.DataDir, "install_task.ps1");
            try
            {
                Directory.CreateDirectory(StudioStore.DataDir);
                File.WriteAllText(scriptPath, ps, new UTF8Encoding(true));
            }
            catch (Exception ex) { detail = "写脚本失败：" + ex.Message; return false; }
            string outp, err;
            RunHidden("powershell.exe",
                "-NoProfile -ExecutionPolicy Bypass -File \"" + scriptPath + "\"",
                out outp, out err);
            bool ok = TaskInstalled(out detail) && TaskExecuteIs(out _, exe);
            if (ok) return true;
            try { if (File.Exists(resultPath)) File.Delete(resultPath); } catch { }
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = "powershell.exe",
                    Arguments = "-NoProfile -ExecutionPolicy Bypass -File \"" + scriptPath + "\"",
                    UseShellExecute = true,
                    Verb = "runas",
                    WindowStyle = ProcessWindowStyle.Hidden
                };
                using (var p = Process.Start(psi))
                {
                    if (p == null) { detail = "启动安装脚本失败"; return false; }
                    p.WaitForExit();
                }
            }
            catch (Exception ex)
            {
                detail = IsCancelled(ex)
                    ? "已取消管理员授权，后台任务没有安装"
                    : "注册失败隐藏和提权都不行：" + ex.Message;
                return false;
            }
            string scriptMsg = ReadScriptResult(resultPath);
            bool finalOk = TaskInstalled(out detail) && TaskExecuteIs(out _, exe);
            if (!finalOk)
            {
                if (detail == "未注册" && scriptMsg.Length > 0) detail = "注册脚本失败：" + scriptMsg;
                else if (detail == "已注册") detail = "任务指向的 exe 不对需要提权重装";
                else if (detail == "未注册") detail = "注册脚本没有生效，任务仍不存在";
            }
            return finalOk;
        }
        public static bool TaskExecuteIs(out string execute, string expected)
        {
            execute = "";
            try
            {
                string raw, exe, args;
                if (!TryQueryTaskExecutable(out raw, out exe, out args)) return false;
                execute = raw;
                if (!string.Equals(FullOrRaw(exe), FullOrRaw(expected), StringComparison.OrdinalIgnoreCase))
                    return false;
                return args.IndexOf(TaskCommand, StringComparison.OrdinalIgnoreCase) >= 0;
            }
            catch { return false; }
        }
        private static int RunHidden(string fileName, string arguments, out string stdout, out string stderr)
        {
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = fileName,
                    Arguments = arguments,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                };
                using (var p = Process.Start(psi))
                {
                    if (p == null) { stdout = ""; stderr = "启动失败"; return -1; }
                    var so = p.StandardOutput.ReadToEndAsync();
                    var se = p.StandardError.ReadToEndAsync();
                    if (!p.WaitForExit(60000))
                    {
                        try { p.Kill(true); } catch { }
                        stdout = ""; stderr = "等待超时，已中止。";
                        return -1;
                    }
                    stdout = so.Result;
                    stderr = se.Result;
                    return p.ExitCode;
                }
            }
            catch (Exception ex) { stdout = ""; stderr = ex.Message; return -1; }
        }
        private static string BuildTaskScript(string exe, string resultPath)
        {
            return
"$ErrorActionPreference = 'Stop'\r\n" +
"$exe = '" + exe.Replace("'", "''") + "'\r\n" +
"$name = '" + TaskName + "'\r\n" +
"$result = '" + resultPath.Replace("'", "''") + "'\r\n" +
"try {\r\n" +
"  $act = New-ScheduledTaskAction -Execute $exe -Argument '" + TaskCommand + "'\r\n" +
"  $trg = New-ScheduledTaskTrigger -AtLogOn\r\n" +
"  $me = [Security.Principal.WindowsIdentity]::GetCurrent().Name\r\n" +
"  $pr = New-ScheduledTaskPrincipal -UserId $me -LogonType Interactive -RunLevel Highest\r\n" +
"  $st = New-ScheduledTaskSettingsSet -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries -ExecutionTimeLimit ([TimeSpan]::Zero) -RestartCount 3 -RestartInterval (New-TimeSpan -Minutes 1) -MultipleInstances IgnoreNew\r\n" +
"  Stop-ScheduledTask -TaskName $name -ErrorAction SilentlyContinue\r\n" +
"  Unregister-ScheduledTask -TaskName $name -Confirm:$false -ErrorAction SilentlyContinue\r\n" +
"  Register-ScheduledTask -TaskName $name -Action $act -Trigger $trg -Principal $pr -Settings $st -Force | Out-Null\r\n" +
"  Start-ScheduledTask -TaskName $name\r\n" +
"  Set-Content -LiteralPath $result -Value 'OK' -Encoding UTF8\r\n" +
"} catch {\r\n" +
"  Set-Content -LiteralPath $result -Value ('FAIL: ' + $_.Exception.Message) -Encoding UTF8\r\n" +
"  exit 1\r\n" +
"}\r\n";
        }
        public static bool RemoveTask(out string detail)
        {
            detail = "";
            string outp, err;
            RunHidden("schtasks.exe", "/End /TN \"" + TaskName + "\"", out outp, out err);
            int code = RunHidden("schtasks.exe", "/Delete /TN \"" + TaskName + "\" /F", out outp, out err);
            if (code == 0)
            {
                bool ok = !TaskInstalled(out detail);
                detail = ok ? "已移除" : detail;
                return ok;
            }
            bool gone = !TaskInstalled(out detail);
            if (gone) { detail = "已移除"; return true; }
            string resultPath = Path.Combine(StudioStore.DataDir, "remove_task_result.txt");
            string scriptPath = Path.Combine(StudioStore.DataDir, "remove_task.ps1");
            try
            {
                Directory.CreateDirectory(StudioStore.DataDir);
                if (File.Exists(resultPath)) File.Delete(resultPath);
                File.WriteAllText(scriptPath,
"$ErrorActionPreference = 'Stop'\r\n" +
"$name = '" + TaskName + "'\r\n" +
"$result = '" + resultPath.Replace("'", "''") + "'\r\n" +
"try {\r\n" +
"  Stop-ScheduledTask -TaskName $name -ErrorAction SilentlyContinue\r\n" +
"  Unregister-ScheduledTask -TaskName $name -Confirm:$false -ErrorAction Stop\r\n" +
"  Set-Content -LiteralPath $result -Value 'OK' -Encoding UTF8\r\n" +
"} catch {\r\n" +
"  Set-Content -LiteralPath $result -Value ('FAIL: ' + $_.Exception.Message) -Encoding UTF8\r\n" +
"  exit 1\r\n" +
"}\r\n", new UTF8Encoding(true));
            }
            catch (Exception ex) { detail = ex.Message; return false; }
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = "powershell.exe",
                    Arguments = "-NoProfile -ExecutionPolicy Bypass -File \"" + scriptPath + "\"",
                    UseShellExecute = true,
                    Verb = "runas",
                    WindowStyle = ProcessWindowStyle.Hidden
                };
                using (var p = Process.Start(psi))
                {
                    if (p == null) { detail = "启动失败"; return false; }
                    p.WaitForExit();
                }
            }
            catch (Exception ex)
            {
                detail = IsCancelled(ex)
                    ? "已取消管理员授权，后台任务没有卸载"
                    : ex.Message;
                return false;
            }
            string scriptMsg = ReadScriptResult(resultPath);
            bool ok2 = !TaskInstalled(out detail);
            if (ok2) { detail = "已移除"; return true; }
            if (scriptMsg.Length > 0) detail = "卸载脚本失败：" + scriptMsg;
            return false;
        }
        public static bool EnsureAutoStart(out string detail)
        {
            detail = "";
            try
            {
                ClearStop();
                if (!InstallTask(out detail)) return false;
                string o, e2;
                RunHidden("schtasks.exe", "/Run /TN \"" + TaskName + "\"", out o, out e2);
                string d;
                bool ok = TaskInstalled(out d) && d == "已注册" && (DaemonRunning() || ReadDaemonStatus().Contains("running"));
                detail = ok ? "已就绪" : ("任务没装上：" + d);
                return ok;
            }
            catch (Exception ex)
            {
                detail = ex.Message;
                return false;
            }
        }
        public static void RunTask()
        {
            try
            {
                string o, e2;
                RunHidden("schtasks.exe", "/Run /TN \"" + TaskName + "\"", out o, out e2);
            }
            catch { }
        }
        public static bool DaemonRunningLight()
        {
            try
            {
                string name = Path.GetFileNameWithoutExtension(EngineExeName);
                var procs = Process.GetProcessesByName(name);
                bool any = false;
                foreach (var p in procs)
                {
                    try
                    {
                        string cmd = "";
                        try { cmd = p.MainModule.FileName ?? ""; } catch { }
                        if (p.Id != Environment.ProcessId && DaemonOwnedByOther()) any = true;
                    }
                    catch { }
                    finally { try { p.Dispose(); } catch { } }
                }
                return any;
            }
            catch { return false; }
        }
        public static bool DaemonRunning()
        {
            try
            {
                string o, e2;
                RunHidden("schtasks.exe", "/Query /TN \"" + TaskName + "\" /FO LIST", out o, out e2);
                if (o.IndexOf("Running", StringComparison.OrdinalIgnoreCase) >= 0
                    || o.Contains("正在运行")) return true;
                return DaemonOwnedByOther();
            }
            catch { return false; }
        }
        private static bool DaemonOwnedByOther()
        {
            foreach (string name in new[] { @"Global\TTTTileStudio.Daemon" })
            {
                System.Threading.Mutex mx = null;
                try
                {
                    if (System.Threading.Mutex.TryOpenExisting(name, out mx))
                    {
                        try { mx.Dispose(); } catch { }
                        return true;
                    }
                }
                catch { try { if (mx != null) mx.Dispose(); } catch { } }
            }
            return false;
        }
        public static string ReadDaemonStatus()
        {
            try
            {
                if (File.Exists(DaemonStatePath))
                    return File.ReadAllText(DaemonStatePath);
            }
            catch { }
            return "";
        }
    }
}
