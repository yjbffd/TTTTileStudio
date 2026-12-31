using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Threading.Tasks;
using Microsoft.Win32;
namespace TTTTileStudio
{
    public static class Uninstaller
    {
        public const string ArpKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\TTTTileStudio";
        public const string InnoArpKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\{A8D6F0C2-7B31-4E28-9F54-2C1B8D3E6A11}_is1";
        public static string DisplayVersion()
        {
            try
            {
                var v = typeof(Uninstaller).Assembly.GetName().Version;
                return v != null ? v.Major + "." + v.Minor + "." + v.Build : "1.1.0";
            }
            catch { return "1.1.0"; }
        }
        private static bool HasInstallerArpEntry()
        {
            foreach (var root in new[] { Registry.CurrentUser, Registry.LocalMachine })
            {
                try
                {
                    using (var k = root.OpenSubKey(InnoArpKeyPath))
                        if (k != null) return true;
                }
                catch { }
            }
            return false;
        }
        private static bool IsInstalledLayout()
        {
            return HasInstallerArpEntry();
        }
        public static string PublicTileDir
        {
            get
            {
                try
                {
                    string pub = Environment.GetEnvironmentVariable("PUBLIC");
                    if (!string.IsNullOrWhiteSpace(pub)) return Path.Combine(pub, "TTTTileStudio");
                    string common = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
                    if (!string.IsNullOrWhiteSpace(common)) return Path.Combine(common, "TTTTileStudio");
                }
                catch { }
                return Path.Combine(Path.GetTempPath(), "TTTTileStudio");
            }
        }
        public static void EnsureArpEntry()
        {
            try
            {
                if (IsInstalledLayout())
                {
                    RemoveArpEntry();
                    return;
                }
                string exe = Path.Combine(AppContext.BaseDirectory, "TTTTileStudio.exe");
                using (var k = Registry.CurrentUser.CreateSubKey(ArpKeyPath))
                {
                    if (k == null) return;
                    k.SetValue("DisplayName", "TTTTile Studio");
                    k.SetValue("DisplayIcon", exe);
                    k.SetValue("DisplayVersion", DisplayVersion());
                    k.SetValue("Publisher", "TTTTile Studio");
                    k.SetValue("InstallLocation", AppContext.BaseDirectory);
                    k.SetValue("UninstallString", "\"" + exe + "\" /uninstall");
                    k.SetValue("QuietUninstallString", "\"" + exe + "\" /uninstall /quiet");
                    k.SetValue("NoModify", 1, RegistryValueKind.DWord);
                    k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                    try
                    {
                        long size = 0;
                        foreach (string f in Directory.GetFiles(AppContext.BaseDirectory, "*", SearchOption.TopDirectoryOnly))
                            size += new FileInfo(f).Length;
                        k.SetValue("EstimatedSize", (int)(size / 1024), RegistryValueKind.DWord);
                    }
                    catch { }
                }
            }
            catch { }
        }
        public static void RemoveArpEntry()
        {
            try { Registry.CurrentUser.DeleteSubKeyTree(ArpKeyPath, false); } catch { }
        }
        private static bool RemoveInstallerArtifacts(Action<string> say)
        {
            bool ok = true;
            foreach (var root in new[] { Registry.CurrentUser, Registry.LocalMachine })
            {
                try
                {
                    using (var k = root.OpenSubKey(InnoArpKeyPath))
                    {
                        if (k == null) continue;
                    }
                    root.DeleteSubKeyTree(InnoArpKeyPath, false);
                    using (var after = root.OpenSubKey(InnoArpKeyPath))
                    {
                        if (after != null)
                        {
                            ok = false;
                            say("  安装记录未能删除，需要管理员权限：" + InnoArpKeyPath);
                        }
                    }
                }
                catch (Exception ex)
                {
                    ok = false;
                    say("  安装记录清理失败：" + ex.Message);
                }
            }
            var links = new List<string>();
            try
            {
                string start = Environment.GetFolderPath(Environment.SpecialFolder.StartMenu);
                string programs = Path.Combine(start, "Programs");
                links.Add(Path.Combine(programs, "TTTTile Studio.lnk"));
                string group = Path.Combine(programs, "TTTTile Studio");
                links.Add(Path.Combine(group, "TTTTile Studio.lnk"));
                foreach (string desktop in new[]
                {
                    Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                    Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory)
                })
                {
                    if (!string.IsNullOrWhiteSpace(desktop))
                        links.Add(Path.Combine(desktop, "TTTTile Studio.lnk"));
                }
                foreach (string lnk in links)
                {
                    try
                    {
                        if (!File.Exists(lnk)) continue;
                        File.Delete(lnk);
                        if (File.Exists(lnk))
                        {
                            ok = false;
                            say("  快捷方式删不掉：" + lnk);
                        }
                    }
                    catch (Exception ex)
                    {
                        ok = false;
                        say("  快捷方式清理失败：" + ex.Message);
                    }
                }
                try
                {
                    if (Directory.Exists(group) && Directory.GetFileSystemEntries(group).Length == 0)
                        Directory.Delete(group, false);
                }
                catch { }
            }
            catch { }
            try
            {
                foreach (string name in new[] { "unins000.exe", "unins000.dat" })
                {
                    string p = Path.Combine(AppContext.BaseDirectory, name);
                    try { if (File.Exists(p)) File.SetAttributes(p, FileAttributes.Normal); } catch { }
                    try { if (File.Exists(p)) File.Delete(p); } catch { }
                }
            }
            catch { }
            return ok;
        }
        public static bool Run(bool purgeData, bool removeProgramDir, bool quiet, Action<string> progress)
        {
            Action<string> say = s => { try { progress?.Invoke(s); } catch { } };
            var failed = new List<string>();
            say("停止后台轮播服务…");
            try
            {
                BackgroundService.RequestStop();
                string d;
                if (!BackgroundService.RemoveTask(out d))
                {
                    failed.Add("移除后台任务");
                    say("  后台任务：" + d);
                }
            }
            catch (Exception ex) { failed.Add("移除后台任务"); say("  后台任务：" + ex.Message); }
            if (!KillScheduledTask(say)) failed.Add("删除后台计划任务");
            say("结束其它实例…");
            if (!KillOtherInstances(say)) failed.Add("结束其它实例");
            say("卸载容器包开始菜单里的磁贴会一起消失…");
            if (!RemovePackage(say)) failed.Add("卸载容器包");
            say("清理包缓存与临时图床…");
            if (!DeleteDirs(say, PackageCacheDirs())) failed.Add("清理包缓存");
            if (purgeData)
            {
                if (Directory.Exists(PublicTileDir) && !DeleteDir(say, PublicTileDir)) failed.Add("清理公共临时图床目录");
            }
            else if (Directory.Exists(PublicTileDir))
            {
                say("  公共临时图床目录保留（保留数据）：" + PublicTileDir);
            }
            say("删除打包产物 data\\包…");
            foreach (string pn in new[] { "包", "包_stage", "包_old" })
            {
                string pack = Path.Combine(StudioStore.DataDir, pn);
                if (Directory.Exists(pack)) DeleteDir(say, pack);
            }
            say("移除自签名证书…");
            if (!RemoveCertificates(say, quiet)) failed.Add("移除自签名证书");
            if (IsInstalledLayout())
            {
                say("清理安装器记录与快捷方式…");
                if (!RemoveInstallerArtifacts(say)) failed.Add("清理安装器记录与快捷方式");
            }
            else RemoveArpEntry();
            if (purgeData)
            {
                say("删除 data 目录…");
                string data = StudioStore.DataDir;
                if (Directory.Exists(data) && !DeleteDir(say, data)) failed.Add("删除 data 目录");
            }
            else say("保留磁贴配置和图片：" + StudioStore.DataDir);
            if (removeProgramDir)
            {
                string keep = "";
                if (!purgeData)
                {
                    string data = Path.GetFullPath(StudioStore.DataDir).TrimEnd('\\', '/');
                    string baseDir = Path.GetFullPath(AppContext.BaseDirectory).TrimEnd('\\', '/');
                    if (data.StartsWith(baseDir + "\\", StringComparison.OrdinalIgnoreCase) || string.Equals(data, baseDir, StringComparison.OrdinalIgnoreCase))
                        keep = data;
                }
                bool started = ScheduleSelfDelete(say, keep);
                if (!started) failed.Add("删除程序目录");
            }
            else say("保留程序目录：" + AppContext.BaseDirectory);
            if (failed.Count == 0)
            {
                say("卸载完成。");
                return true;
            }
            say("卸载未完成，以下步骤失败：" + string.Join("、", failed) + "。可以修正后再次点击卸载重试。");
            foreach (string f in failed) say("  未完成：" + f);
            return false;
        }
        private static bool TaskExists()
        {
            int ec; string so, se;
            if (!StudioPack.RunProcess("schtasks.exe", "/Query /TN \"" + BackgroundService.TaskName + "\"", 15000, out ec, out so, out se))
                return true;
            return ec == 0;
        }
        private static bool KillScheduledTask(Action<string> say)
        {
            try
            {
                if (!TaskExists()) return true;
                int ec; string so, se;
                StudioPack.RunProcess("schtasks.exe", "/End /TN \"" + BackgroundService.TaskName + "\"", 15000, out ec, out so, out se);
                StudioPack.RunProcess("schtasks.exe", "/Delete /TN \"" + BackgroundService.TaskName + "\" /F", 15000, out ec, out so, out se);
                if (TaskExists()) { say("  计划任务没能删除，可能仍被占用"); return false; }
                return true;
            }
            catch (Exception ex) { say("  计划任务：" + ex.Message); return false; }
        }
        private static bool KillOtherInstances(Action<string> say)
        {
            bool ok = true;
            string own = Path.GetFullPath(AppContext.BaseDirectory ?? "").TrimEnd('\\', '/');
            int me = Process.GetCurrentProcess().Id;
            foreach (string name in new[] { "TTTTileStudio", "Tile" })
            {
                foreach (var p in Process.GetProcessesByName(name))
                {
                    try
                    {
                        if (p.Id == me) continue;
                        string exe = "";
                        try { exe = p.MainModule != null ? p.MainModule.FileName : ""; } catch { exe = ""; }
                        if (string.IsNullOrEmpty(exe)) continue;
                        string full = Path.GetFullPath(exe);
                        if (!full.StartsWith(own + "\\", StringComparison.OrdinalIgnoreCase)) continue;
                        bool closed = false;
                        try
                        {
                            if (p.CloseMainWindow())
                            {
                                closed = p.WaitForExit(4000);
                            }
                        }
                        catch { }
                        if (!closed)
                        {
                            try { p.Kill(); closed = p.WaitForExit(3000); } catch { closed = p.HasExited; }
                        }
                        if (!closed) { ok = false; say("  关不掉 " + name + "（PID " + p.Id + "）"); }
                    }
                    catch (Exception ex) { say("  " + ex.Message); }
                }
            }
            if (!ok) say("  另一个实例仍在运行，请先手动退出后重试");
            System.Threading.Thread.Sleep(200);
            return ok;
        }
        private static IEnumerable<string> PackageCacheDirs()
        {
            var list = new List<string>();
            try
            {
                string packages = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Packages");
                if (!Directory.Exists(packages)) return list;
                foreach (string d in Directory.GetDirectories(packages))
                {
                    string n = Path.GetFileName(d);
                    if (n.StartsWith(StudioPack.PackageName + "_", StringComparison.OrdinalIgnoreCase)
                        || n.StartsWith("TTTTileStudio.T", StringComparison.OrdinalIgnoreCase))
                        list.Add(d);
                }
            }
            catch { }
            return list;
        }
        public static bool RemoveSmallPacks(System.Collections.Generic.IEnumerable<int> keepIds, Action<string> say)
        {
            Action<string> s = say ?? delegate { };
            var keep = new System.Collections.Generic.HashSet<int>();
            if (keepIds != null) foreach (int id in keepIds) keep.Add(id);
            try
            {
                var pm = new Windows.Management.Deployment.PackageManager();
                var hits = new List<Windows.ApplicationModel.Package>();
                foreach (var p in pm.FindPackagesForUser(""))
                {
                    try
                    {
                        string nm = p.Id.Name;
                        if (string.Equals(nm, StudioPack.PackageName, StringComparison.OrdinalIgnoreCase)) { hits.Add(p); continue; }
                        int tid;
                        if (int.TryParse(nm != null && nm.StartsWith("TTTTileStudio.T", StringComparison.OrdinalIgnoreCase) ? nm.Substring("TTTTileStudio.T".Length) : "", out tid)
                            && !keep.Contains(tid)) hits.Add(p);
                    }
                    catch { }
                }
                bool ok = true;
                foreach (var p in hits)
                {
                    string full = p.Id.FullName;
                    s("  卸载小包 " + full);
                    try
                    {
                        var task = pm.RemovePackageAsync(full).AsTask();
                        if (!task.Wait(60000)) { ok = false; s("  卸载超时：" + full); }
                        else if (task.IsFaulted) { ok = false; s("  " + (task.Exception != null ? task.Exception.GetBaseException().Message : "卸载失败")); }
                        else if (task.Result != null && task.Result.ExtendedErrorCode != null) { ok = false; s("  " + task.Result.ExtendedErrorCode.Message); }
                    }
                    catch (Exception ex) { ok = false; s("  " + ex.Message); }
                }
                return ok;
            }
            catch (Exception ex) { s("  卸小包失败：" + ex.Message); return false; }
        }
        public static bool RemoveContainerPackage(Action<string> say)
        {
            Action<string> s = say ?? delegate { };
            return RemovePackage(s);
        }
        private static bool RemovePackage(Action<string> say)
        {
            try
            {
                var pm = new Windows.Management.Deployment.PackageManager();
                var hits = new List<Windows.ApplicationModel.Package>();
                foreach (var p in pm.FindPackagesForUser(""))
                {
                    try
                    {
                        if (string.Equals(p.Id.Name, StudioPack.PackageName, StringComparison.OrdinalIgnoreCase)
                            || p.Id.Name.StartsWith("TTTTileStudio.T", StringComparison.OrdinalIgnoreCase))
                            hits.Add(p);
                    }
                    catch { }
                }
                if (hits.Count == 0) { say("  没有安装这个包"); return true; }
                bool ok = true;
                foreach (var p in hits)
                {
                    string full = p.Id.FullName;
                    say("  卸载 " + full);
                    try
                    {
                        var task = pm.RemovePackageAsync(full).AsTask();
                        if (!task.Wait(60000)) { ok = false; say("  卸载超时：" + full); }
                        else if (task.IsFaulted) { ok = false; say("  " + (task.Exception != null ? task.Exception.GetBaseException().Message : "卸载失败")); }
                        else if (task.Result != null && task.Result.ExtendedErrorCode != null)
                        {
                            ok = false;
                            say("  " + task.Result.ExtendedErrorCode.Message + "（0x" + task.Result.ExtendedErrorCode.HResult.ToString("X8") + "）");
                        }
                    }
                    catch (Exception ex) { ok = false; say("  " + ex.Message); }
                }
                try
                {
                    foreach (var p in pm.FindPackagesForUser(""))
                    {
                        if (string.Equals(p.Id.Name, StudioPack.PackageName, StringComparison.OrdinalIgnoreCase)
                            || p.Id.Name.StartsWith("TTTTileStudio.T", StringComparison.OrdinalIgnoreCase))
                        {
                            say("  容器包仍存在：" + p.Id.FullName);
                            ok = false;
                        }
                    }
                }
                catch { }
                return ok;
            }
            catch (Exception ex)
            {
                say("  卸包失败：" + ex.Message);
                return false;
            }
        }
        private static bool RemoveCertificates(Action<string> say, bool quiet)
        {
            string[] soft = { "TrustedPeople", "TrustedPublisher" };
            foreach (string storeName in soft)
            {
                foreach (var loc in new[] { StoreLocation.CurrentUser, StoreLocation.LocalMachine })
                {
                    try
                    {
                        using (var st = new X509Store(storeName, loc))
                        {
                            st.Open(OpenFlags.ReadWrite);
                            foreach (var c in st.Certificates.Cast<X509Certificate2>().ToList())
                                if (IsOurs(c) && !quiet) st.Remove(c);
                            st.Close();
                        }
                    }
                    catch { }
                }
            }
            bool softLeft = false;
            foreach (string storeName in soft)
            {
                foreach (var loc in new[] { StoreLocation.CurrentUser, StoreLocation.LocalMachine })
                {
                    try
                    {
                        using (var st = new X509Store(storeName, loc))
                        {
                            st.Open(OpenFlags.ReadOnly);
                            foreach (var c in st.Certificates)
                                if (IsOurs(c)) softLeft = true;
                            st.Close();
                        }
                    }
                    catch { }
                }
            }
            var thumbs = RootCertThumbprints();
            if (thumbs.Count == 0 && !softLeft) { say("  证书已清干净"); return true; }
            if (quiet)
            {
                say("  证书还有 " + (thumbs.Count + (softLeft ? 1 : 0)) + " 项未清理（静默模式不弹框），可再次运行卸载并确认");
                return false;
            }
            say("  受信任根里有 " + thumbs.Count + " 张，接下来 Windows 会弹确认框，点是即可");
            foreach (string th in thumbs)
            {
                RunHidden("certutil.exe", "-user -delstore Root " + th);
                RunHidden("certutil.exe", "-delstore Root " + th);
            }
            int rest = RootCertThumbprints().Count;
            if (rest == 0 && !softLeft) { say("  证书已清干净"); return true; }
            say("  还有 " + (rest + (softLeft ? 1 : 0)) + " 项证书没删掉，需要管理员权限；其余卸载继续。想清干净可再以管理员身份卸载一次并确认。");
            return false;
        }
        private static List<string> RootCertThumbprints()
        {
            var list = new List<string>();
            foreach (var loc in new[] { StoreLocation.CurrentUser, StoreLocation.LocalMachine })
            {
                try
                {
                    using (var st = new X509Store(StoreName.Root, loc))
                    {
                        st.Open(OpenFlags.ReadOnly);
                        foreach (var c in st.Certificates.Cast<X509Certificate2>())
                            if (IsOurs(c)) list.Add(c.Thumbprint);
                        st.Close();
                    }
                }
                catch { }
            }
            return list.Distinct().ToList();
        }
        private static bool IsOurs(X509Certificate2 c)
        {
            try
            {
                string stamp = "";
                try
                {
                    string f = Path.Combine(StudioStore.DataDir, "cert.thumb");
                    if (File.Exists(f)) stamp = File.ReadAllText(f).Trim();
                }
                catch { }
                if (stamp.Length > 0)
                    return string.Equals(c.Thumbprint, stamp, StringComparison.OrdinalIgnoreCase);
                return (c.Subject ?? "").IndexOf("CN=TTTTile Identity", StringComparison.OrdinalIgnoreCase) >= 0;
            }
            catch { return false; }
        }
        private static bool DeleteDirs(Action<string> say, IEnumerable<string> dirs)
        {
            bool ok = true;
            foreach (string d in dirs) if (!DeleteDir(say, d)) ok = false;
            return ok;
        }
        private static bool DeleteDir(Action<string> say, string dir)
        {
            bool deleted = false;
            try
            {
                Directory.Delete(dir, true);
                deleted = !Directory.Exists(dir);
            }
            catch (Exception ex)
            {
                try
                {
                    foreach (string f in Directory.GetFiles(dir, "*", SearchOption.AllDirectories))
                    { try { File.Delete(f); } catch { } }
                    Directory.Delete(dir, true);
                    deleted = !Directory.Exists(dir);
                    if (!deleted) say("  还有文件删不掉：" + dir);
                }
                catch { deleted = false; }
                if (!deleted) say("  删不掉 " + dir + "：" + ex.Message);
            }
            return deleted;
        }
        private static bool ScheduleSelfDelete(Action<string> say, string keepDir)
        {
            string script = "";
            try
            {
                string dir = Path.GetFullPath(AppContext.BaseDirectory).TrimEnd('\\');
                string keep = string.IsNullOrEmpty(keepDir) ? "" : Path.GetFullPath(keepDir).TrimEnd('\\');
                script = Path.Combine(Path.GetTempPath(), "ttt_uninstall_" + Guid.NewGuid().ToString("N").Substring(0, 8) + ".cmd");
                var sb = new StringBuilder();
                sb.AppendLine("@echo off");
                sb.AppendLine("chcp 65001 >nul");
                sb.AppendLine("timeout /t 3 /nobreak >nul");
                sb.AppendLine("cd /d \"" + Path.GetTempPath().TrimEnd('\\') + "\"");
                if (keep.Length == 0)
                {
                    sb.AppendLine("rmdir /s /q \"" + dir + "\" >nul 2>nul");
                }
                else
                {
                    if (string.Equals(keep, dir, StringComparison.OrdinalIgnoreCase))
                    {
                        sb.AppendLine("del /f /q \"" + dir + "\\*.*\" >nul 2>nul");
                    }
                    else
                    {
                        sb.AppendLine("for /d %%D in (\"" + dir + "\\*\") do if /I not \"%%~fD\"==\"" + keep + "\" rmdir /s /q \"%%~fD\" >nul 2>nul");
                        sb.AppendLine("del /f /q \"" + dir + "\\*.*\" >nul 2>nul");
                        sb.AppendLine("if /I not exist \"" + keep + "\\*\" rmdir \"" + dir + "\" >nul 2>nul");
                    }
                }
                sb.AppendLine("del /f /q \"%~f0\" >nul 2>nul");
                File.WriteAllText(script, sb.ToString(), new UTF8Encoding(false));
                var psi = new ProcessStartInfo("cmd.exe", "/c \"" + script + "\"")
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    WindowStyle = ProcessWindowStyle.Hidden
                };
                var proc = Process.Start(psi);
                if (proc == null) throw new Exception("无法启动清理进程");
                say(keep.Length == 0
                    ? "程序目录会在本窗口关闭后删除：" + dir
                    : "程序目录会在本窗口关闭后删除，保留数据目录：" + keep);
                return true;
            }
            catch (Exception ex)
            {
                try { if (script.Length > 0 && File.Exists(script)) File.Delete(script); } catch { }
                say("  删除程序目录失败：" + ex.Message);
                return false;
            }
        }
        private static void RunHidden(string file, string args)
        {
            int ec; string so, se;
            StudioPack.RunProcess(file, args, 30000, out ec, out so, out se);
        }
    }
}
