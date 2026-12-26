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
                string exe = Path.Combine(AppContext.BaseDirectory, "TTTTileStudio.exe");
                using (var k = Registry.CurrentUser.CreateSubKey(ArpKeyPath))
                {
                    if (k == null) return;
                    k.SetValue("DisplayName", "TTTTile Studio");
                    k.SetValue("DisplayIcon", exe);
                    k.SetValue("DisplayVersion", "1.0.1");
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

        public static bool Run(bool purgeData, bool removeProgramDir, bool quiet, Action<string> progress)
        {
            Action<string> say = s => { try { progress?.Invoke(s); } catch { } };
            bool ok = true;

            say("停止后台轮播服务…");
            try
            {
                BackgroundService.RequestStop();
                string d;
                BackgroundService.RemoveTask(out d);
            }
            catch (Exception ex) { say("  后台任务：" + ex.Message); }

            KillScheduledTask(say);

            say("结束其它实例…");
            KillOtherInstances(say);

            say("卸载容器包开始菜单里的磁贴会一起消失…");
            if (!RemovePackage(say)) ok = false;

            say("清理包缓存与临时图床…");
            DeleteDirs(say, PackageCacheDirs());
            if (Directory.Exists(PublicTileDir))
                DeleteDir(say, PublicTileDir);

            say("删除打包产物 data\\包…");
            string pack = Path.Combine(StudioStore.DataDir, "包");
            if (Directory.Exists(pack)) DeleteDir(say, pack);

            say("移除自签名证书…");
            RemoveCertificates(say, quiet);

            RemoveArpEntry();

            if (purgeData)
            {
                say("删除 data 目录…");
                string data = StudioStore.DataDir;
                if (Directory.Exists(data)) DeleteDir(say, data);
            }
            else say("data 目录保留磁贴配置和图片都还在");

            if (removeProgramDir) ScheduleSelfDelete(say);
            else say("程序目录保留：" + AppContext.BaseDirectory);

            say(ok ? "卸载完成。" : "卸载完成，但有一步没成功见上面的提示。");
            return ok;
        }

        private static void KillScheduledTask(Action<string> say)
        {
            try
            {
                RunHidden("schtasks.exe", "/End /TN \"" + BackgroundService.TaskName + "\"");
                RunHidden("schtasks.exe", "/Delete /TN \"" + BackgroundService.TaskName + "\" /F");
            }
            catch { }
        }

        private static void KillOtherInstances(Action<string> say)
        {
            try
            {
                int me = Process.GetCurrentProcess().Id;
                foreach (var p in Process.GetProcessesByName("TTTTileStudio"))
                {
                    if (p.Id == me) continue;
                    try { p.Kill(); } catch { }
                }


                string own = (AppContext.BaseDirectory ?? "").TrimEnd('\\', '/');
                foreach (var p in Process.GetProcessesByName("Tile"))
                {
                    try
                    {
                        string exe = p.MainModule.FileName;
                        if (string.IsNullOrEmpty(exe)) continue;
                        if (!exe.StartsWith(own, StringComparison.OrdinalIgnoreCase)) continue;
                        p.Kill();
                    }
                    catch { }
                }
                System.Threading.Thread.Sleep(400);
            }
            catch (Exception ex) { say("  " + ex.Message); }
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
                    if (n.StartsWith(StudioPack.PackageName + "_", StringComparison.OrdinalIgnoreCase))
                        list.Add(d);
                }
            }
            catch { }
            return list;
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
                        if (string.Equals(p.Id.Name, StudioPack.PackageName, StringComparison.OrdinalIgnoreCase))
                            hits.Add(p);
                    }
                    catch { }
                }

                if (hits.Count == 0) { say("  没有安装这个包"); return true; }

                foreach (var p in hits)
                {
                    string full = p.Id.FullName;
                    say("  卸载 " + full);
                    try
                    {
                        var task = pm.RemovePackageAsync(full).AsTask();
                        if (!task.Wait(60000)) say("  超时，跳过");
                        else if (task.Result != null && task.Result.ExtendedErrorCode != null)
                            say("  " + task.Result.ExtendedErrorCode.Message);
                    }
                    catch (Exception ex) { say("  " + ex.Message); }
                }
                return true;
            }
            catch (Exception ex)
            {
                say("  卸包失败：" + ex.Message);
                return false;
            }
        }

        private static void RemoveCertificates(Action<string> say, bool quiet)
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
                                if (IsOurs(c)) st.Remove(c);
                            st.Close();
                        }
                    }
                    catch { }
                }
            }


            var thumbs = RootCertThumbprints();
            if (thumbs.Count == 0) { say("  证书已清干净"); return; }

            if (quiet)
            {
                say("  受信任根里还有 " + thumbs.Count + " 张静默模式不弹框，需要手动确认一次");
                return;
            }

            say("  受信任根里有 " + thumbs.Count + " 张，接下来 Windows 会弹确认框，点是即可");
            foreach (string th in thumbs)
            {
                RunHidden("certutil.exe", "-user -delstore Root " + th);
                RunHidden("certutil.exe", "-delstore Root " + th);
            }

            int rest = RootCertThumbprints().Count;
            if (rest == 0) say("  证书已清干净");
            else say("  还有 " + rest + " 张根证书没删掉需要管理员权限，或以管理员身份再卸载一次");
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
            try { return (c.Subject ?? "").IndexOf("CN=TTTTile Identity", StringComparison.OrdinalIgnoreCase) >= 0; }
            catch { return false; }
        }

        private static void DeleteDirs(Action<string> say, IEnumerable<string> dirs)
        {
            foreach (string d in dirs) DeleteDir(say, d);
        }

        private static void DeleteDir(Action<string> say, string dir)
        {
            try
            {
                Directory.Delete(dir, true);
            }
            catch (Exception ex)
            {
                try
                {
                    foreach (string f in Directory.GetFiles(dir, "*", SearchOption.AllDirectories))
                    { try { File.Delete(f); } catch { } }
                    Directory.Delete(dir, true);
                }
                catch { say("  删不掉 " + dir + "：" + ex.Message); }
            }
        }

        private static void ScheduleSelfDelete(Action<string> say)
        {
            try
            {
                string dir = AppContext.BaseDirectory.TrimEnd('\\');
                var psi = new ProcessStartInfo("cmd.exe",
                    "/c timeout /t 3 /nobreak >nul & rmdir /s /q \"" + dir + "\"")
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    WindowStyle = ProcessWindowStyle.Hidden
                };
                Process.Start(psi);
                say("程序目录会在本窗口关闭后删除：" + dir);
            }
            catch (Exception ex) { say("  删除程序目录失败：" + ex.Message); }
        }

        private static void RunHidden(string file, string args)
        {
            try
            {
                var psi = new ProcessStartInfo(file, args)
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                };
                using (var p = Process.Start(psi))
                {
                    if (p == null) return;
                    p.StandardOutput.ReadToEnd();
                    p.StandardError.ReadToEnd();
                    p.WaitForExit(15000);
                }
            }
            catch { }
        }
    }
}
