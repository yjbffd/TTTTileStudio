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
                string[] pairs = new[]
                {
                    mainExe,
                    Path.Combine(dir, baseName + ".runtimeconfig.json"),
                    Path.Combine(dir, baseName + ".deps.json")
                };
                foreach (var src in pairs)
                {
                    if (!File.Exists(src)) continue;
                    string dst = Path.Combine(dir,
                        Path.GetFileName(src) == Path.GetFileName(mainExe)
                            ? EngineExeName
                            : EngineExeName.Replace(".exe", "") + Path.GetExtension(src));
                    if (string.Equals(Path.GetFullPath(src), Path.GetFullPath(dst),
                        StringComparison.OrdinalIgnoreCase)) continue;
                    File.Copy(src, dst, true);
                }
                return File.Exists(target) ? target : mainExe;
            }
            catch { return Process.GetCurrentProcess().MainModule.FileName; }
        }

        public static string DaemonStatePath
        {
            get { return Path.Combine(StudioStore.DataDir, "daemon.json"); }
        }


        public static int RunDaemon()
        {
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
            try
            {
                bool createdNew;
                _daemonMutex = new System.Threading.Mutex(true, "Global\\TTTTileStudio.Daemon", out createdNew);
                _ownsDaemonLock = createdNew;
                return createdNew;
            }
            catch
            {
                _ownsDaemonLock = false;
                return false;
            }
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
            try
            {
                string f = Path.Combine(StudioStore.DataDir, "daemon.stop");
                File.WriteAllText(f, DateTime.Now.ToString("s"));
            }
            catch { }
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

        public static void WriteState(string state, string detail)
        {
            if (state == _lastState && detail == _lastDetail) return;
            _lastState = state;
            _lastDetail = detail;
            try
            {
                var sb = new StringBuilder();
                sb.Append("{\"state\":\"").Append(state).Append("\",");
                sb.Append("\"detail\":\"").Append(detail.Replace("\"", "'")).Append("\",");
                sb.Append("\"time\":\"").Append(DateTime.Now.ToString("s")).Append("\"}");
                string tmp = DaemonStatePath + ".tmp";
                File.WriteAllText(tmp, sb.ToString(), new UTF8Encoding(false));
                if (File.Exists(DaemonStatePath)) File.Delete(DaemonStatePath);
                File.Move(tmp, DaemonStatePath);
            }
            catch { }
        }

        public static bool TaskInstalled(out string detail)
        {
            detail = "";
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = "schtasks.exe",
                    Arguments = "/Query /TN \"" + TaskName + "\" /FO LIST",
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                };
                using (var p = Process.Start(psi))
                {
                    if (p == null) { detail = "启动 schtasks 失败"; return false; }
                    string o = p.StandardOutput.ReadToEnd();
                    p.WaitForExit();
                    if (p.ExitCode == 0) { detail = "已注册"; return true; }
                    detail = "未注册";
                    return false;
                }
            }
            catch (Exception ex) { detail = ex.Message; return false; }
        }

        public static bool InstallTask(out string detail)
        {
            detail = "";
            string exe = PrepareEngineExe();

            string ps = BuildTaskScript(exe);
            string scriptPath = Path.Combine(StudioStore.DataDir, "install_task.ps1");
            try
            {
                File.WriteAllText(scriptPath, ps, new UTF8Encoding(true));
            }
            catch (Exception ex) { detail = "写脚本失败：" + ex.Message; return false; }

            string outp, err;
            RunHidden("powershell.exe",
                "-NoProfile -ExecutionPolicy Bypass -File \"" + scriptPath + "\"",
                out outp, out err);
            bool ok = TaskInstalled(out detail) && detail == "已注册"
                      && TaskExecuteIs(out _, exe);
            if (ok) return true;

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
                detail = "注册失败隐藏和提权都不行：" + ex.Message;
                return false;
            }

            bool finalOk = TaskInstalled(out detail) && detail == "已注册"
                           && TaskExecuteIs(out _, exe);
            if (!finalOk && detail == "已注册")
                detail = "任务指向的 exe 不对需要提权重装";
            return finalOk;
        }


        public static bool TaskExecuteIs(out string execute, string expected)
        {
            execute = "";
            try
            {
                string outp, err;
                RunHidden("schtasks.exe", "/Query /TN \"" + TaskName + "\" /FO LIST /V",
                    out outp, out err);
                foreach (string line in outp.Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries))
                {
                    string l = line.Trim();
                    if (l.StartsWith("要运行的任务:", StringComparison.Ordinal) ||
                        l.StartsWith("Task to run:", StringComparison.Ordinal))
                    {
                        int c = l.IndexOf(':');
                        if (c >= 0) execute = l.Substring(c + 1).Trim();
                        break;
                    }
                }
                if (string.IsNullOrEmpty(execute)) return false;

                string exePart = execute.Trim();
                if (exePart.StartsWith("\""))
                {
                    int endQ = exePart.IndexOf('"', 1);
                    if (endQ > 1) exePart = exePart.Substring(1, endQ - 1);
                }
                else
                {
                    int exeIdx = exePart.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
                    if (exeIdx > 0) exePart = exePart.Substring(0, exeIdx + 4);
                }

                return string.Equals(Path.GetFileName(exePart), Path.GetFileName(expected),
                    StringComparison.OrdinalIgnoreCase);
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
                    p.WaitForExit();
                    stdout = so.Result;
                    stderr = se.Result;
                    return p.ExitCode;
                }
            }
            catch (Exception ex) { stdout = ""; stderr = ex.Message; return -1; }
        }

        private static string BuildTaskScript(string exe)
        {
            return
"$ErrorActionPreference = 'Stop'\r\n" +
"$exe = '" + exe.Replace("'", "''") + "'\r\n" +
"$name = '" + TaskName + "'\r\n" +
"try {\r\n" +
"  $act = New-ScheduledTaskAction -Execute $exe -Argument '" + TaskCommand + "'\r\n" +
"  $trg = New-ScheduledTaskTrigger -AtLogOn\r\n" +
"  $me = [Security.Principal.WindowsIdentity]::GetCurrent().Name\r\n" +
"  $pr = New-ScheduledTaskPrincipal -UserId $me -LogonType Interactive -RunLevel Highest\r\n" +
"  $st = New-ScheduledTaskSettingsSet -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries -ExecutionTimeLimit ([TimeSpan]::Zero) -RestartCount 999 -RestartInterval (New-TimeSpan -Minutes 1)\r\n" +
"  # 运行中的任务无法 Unregister/覆盖，必须先停掉，否则老 exe 路径一直留着\r\n" +
"  Stop-ScheduledTask -TaskName $name -ErrorAction SilentlyContinue\r\n" +
"  Unregister-ScheduledTask -TaskName $name -Confirm:$false -ErrorAction SilentlyContinue\r\n" +
"  Register-ScheduledTask -TaskName $name -Action $act -Trigger $trg -Principal $pr -Settings $st -Force | Out-Null\r\n" +
"  Start-ScheduledTask -TaskName $name\r\n" +
"} catch { }\r\n";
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

            string scriptPath = Path.Combine(StudioStore.DataDir, "remove_task.ps1");
            try
            {
                File.WriteAllText(scriptPath,
"$ErrorActionPreference = 'Continue'\r\n" +
"Stop-ScheduledTask -TaskName '" + TaskName + "' -ErrorAction SilentlyContinue\r\n" +
"Unregister-ScheduledTask -TaskName '" + TaskName + "' -Confirm:$false -ErrorAction SilentlyContinue\r\n" +
"exit 0\r\n", new UTF8Encoding(true));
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
            catch (Exception ex) { detail = ex.Message; return false; }

            bool ok2 = !TaskInstalled(out detail);
            detail = ok2 ? "已移除" : detail;
            return ok2;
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
                bool ok = TaskInstalled(out d) && d == "已注册";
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


        public static bool DaemonRunning()
        {
            try
            {
                string o, e2;
                RunHidden("schtasks.exe", "/Query /TN \"" + TaskName + "\" /FO LIST", out o, out e2);
                if (o.IndexOf("Running", StringComparison.OrdinalIgnoreCase) >= 0
                    || o.Contains("正在运行")) return true;

                string name = Path.GetFileNameWithoutExtension(EngineExeName);
                var procs = Process.GetProcessesByName(name);
                bool any = procs.Length > 0;
                foreach (var p in procs) { try { p.Dispose(); } catch { } }
                return any;
            }
            catch { return false; }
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
