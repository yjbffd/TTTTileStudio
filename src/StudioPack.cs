using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;

namespace TTTTileStudio
{
    public static class StudioPack
    {
        public const string PackageName = "TTTTileStudio.Wall";
        public const string Publisher = "CN=TTTTile Identity";
        private static string CertPassword { get; set; } = "";

        private static string TileName(TileEntry t)
        {
            string n = StudioStore.ShowName(t);
            return string.IsNullOrWhiteSpace(n) ? ("T" + t.Id) : n.Trim();
        }

        public static readonly List<string> Log = new List<string>();

        public static string PackageDir => Path.Combine(StudioStore.DataDir, "包");
        public static string MsixPath => Path.Combine(PackageDir, "TTTTileStudio.msix");
        public static string SdkDir => Path.Combine(StudioStore.DataDir, "sdk");
        public static string InstallScript => Path.Combine(PackageDir, "install.ps1");
        public static string InstallResult => Path.Combine(PackageDir, "install_result.txt");

        private static readonly string[] SdkFiles =
        {
            "makeappx.exe", "makepri.exe", "signtool.exe", "appxpackaging.dll", "appxsip.dll", "opcservices.dll",
            "Microsoft.Windows.Build.Appx.AppxPackaging.dll.manifest",
            "Microsoft.Windows.Build.Appx.AppxSip.dll.manifest",
            "Microsoft.Windows.Build.Appx.OpcServices.dll.manifest"
        };

        private static readonly object _buildLock = new object();

        public static bool Build(StudioConfig cfg, out string error)
        {

            lock (_buildLock) return BuildCore(cfg, out error);
        }

        private static bool BuildCore(StudioConfig cfg, out string error)
        {
            error = null;
            Log.Clear();
            try
            {
                if (cfg.Tiles.Count == 0) throw new Exception("还没有磁贴，先在磁贴管理里新建一块。");

                Directory.CreateDirectory(PackageDir);
                ExtractResources();
                Log.Add("资源已释放");

                string assets = Path.Combine(PackageDir, "Assets");
                string tiles = Path.Combine(PackageDir, "Tiles");
                Directory.CreateDirectory(assets);
                Directory.CreateDirectory(tiles);

                foreach (string f in Directory.GetFiles(assets)) { try { File.Delete(f); } catch { } }
                foreach (string d in Directory.GetDirectories(tiles))
                    foreach (string f in Directory.GetFiles(d)) { try { File.Delete(f); } catch { } }

                var phBytes = new System.Collections.Generic.Dictionary<string, byte[]>();
                foreach (string k in new[] { "44", "71", "150", "310", "wide" })
                    phBytes[k] = ReadResource("Studio.Res.ph_" + k + ".png");
                byte[] tileExeBytes = ReadResource("Studio.Res.Tile.exe");

                var staticDone = new System.Collections.Generic.List<int>();
                System.Threading.Tasks.Parallel.ForEach(cfg.Tiles,
                    new System.Threading.Tasks.ParallelOptions
                    {
                        MaxDegreeOfParallelism = Math.Max(2, Environment.ProcessorCount)
                    },
                    t =>
                    {
                        int id = t.Id;
                        foreach (string k in new[] { "44", "71", "150", "310", "wide" })
                            WriteResource(phBytes[k], Path.Combine(assets, "B" + id + "_" + k + ".png"));

                        string td = Path.Combine(tiles, "T" + id);
                        Directory.CreateDirectory(td);
                        WriteResource(tileExeBytes, Path.Combine(td, "Tile.exe"));
                        try
                        {
                            File.WriteAllText(Path.Combine(td, "launch.cfg"), LaunchCfg(t), new UTF8Encoding(false));
                        }
                        catch { }

                        string se;
                        if (StaticTiles.WriteForTile(id, t, out se))
                            lock (staticDone) staticDone.Add(id);
                    });
                staticDone.Sort();
                foreach (int id in staticDone) Log.Add("T" + id + " 静态图已换成用户图片");

                Extract("Studio.Res.ph_store.png", Path.Combine(assets, "StoreLogo.png"));
                EnsureLocalCert();

                var liveIds = new HashSet<int>(cfg.Tiles.Select(t => t.Id));
                foreach (string d in Directory.GetDirectories(tiles))
                {
                    string dn = Path.GetFileName(d);
                    if (dn.StartsWith("T") && int.TryParse(dn.Substring(1), out int oid) && !liveIds.Contains(oid))
                    {
                        try { Directory.Delete(d, true); Log.Add("已清残留 Tiles\\" + dn); } catch { }
                    }
                }

                File.WriteAllText(Path.Combine(PackageDir, "AppxManifest.xml"),
                    BuildManifest(cfg), new UTF8Encoding(false));
                File.WriteAllText(InstallScript, InstallPs1(), new UTF8Encoding(true));
                Log.Add("清单与静态图已写好" + cfg.Tiles.Count + " 块");

                string packDir = Path.Combine(PackageDir, "pack");
                if (Directory.Exists(packDir))
                {
                    try { Directory.Delete(packDir, true); }
                    catch
                    {
                        foreach (string f in Directory.GetFiles(packDir, "*", SearchOption.AllDirectories))
                        { try { File.Delete(f); } catch { } }
                    }
                }
                Directory.CreateDirectory(Path.Combine(packDir, "Assets"));
                Directory.CreateDirectory(Path.Combine(packDir, "Tiles"));

                var copies = new System.Collections.Generic.List<System.Tuple<string, string>>();
                foreach (string f in Directory.GetFiles(assets))
                    copies.Add(System.Tuple.Create(f, Path.Combine(packDir, "Assets", Path.GetFileName(f))));
                foreach (string d in Directory.GetDirectories(tiles))
                {
                    string target = Path.Combine(packDir, "Tiles", Path.GetFileName(d));
                    Directory.CreateDirectory(target);
                    foreach (string f in Directory.GetFiles(d))
                        copies.Add(System.Tuple.Create(f, Path.Combine(target, Path.GetFileName(f))));
                }
                System.Threading.Tasks.Parallel.ForEach(copies,
                    new System.Threading.Tasks.ParallelOptions
                    {
                        MaxDegreeOfParallelism = Math.Max(2, Environment.ProcessorCount)
                    },
                    pair => File.Copy(pair.Item1, pair.Item2, true));

                File.Copy(Path.Combine(PackageDir, "AppxManifest.xml"),
                          Path.Combine(packDir, "AppxManifest.xml"), true);

                BuildPri(packDir);

                try { File.Delete(MsixPath); } catch { }
                RunTool(Path.Combine(SdkDir, "makeappx.exe"),
                    "pack /o /d \"" + packDir + "\" /p \"" + MsixPath + "\" /nv");
                RunTool(Path.Combine(SdkDir, "signtool.exe"),
                    "sign /fd SHA256 /f \"" + Path.Combine(PackageDir, "cert.pfx")
                    + "\" /p " + CertPassword + " \"" + MsixPath + "\"");
                try { Directory.Delete(packDir, true); } catch { }

                Log.Add("msix 已签名：" + MsixPath);
                return true;
            }
            catch (Exception ex)
            {
                error = ex.GetType().Name + "：" + ex.Message;
                Log.Add("FAIL " + error);
                return false;
            }
        }



        private static void EnsureLocalCert()
        {
            string pfx = Path.Combine(PackageDir, "cert.pfx");
            string cer = Path.Combine(PackageDir, "cert.cer");
            string stampFile = Path.Combine(StudioStore.DataDir, "cert.thumb");
            string pwdFile = Path.Combine(StudioStore.DataDir, "cert.pwd");
            try
            {
                if (string.IsNullOrEmpty(CertPassword) && File.Exists(pwdFile))
                    CertPassword = File.ReadAllText(pwdFile).Trim();

                if (File.Exists(pfx) && File.Exists(cer) && File.Exists(stampFile))
                {
                    using (var existing = new X509Certificate2(pfx, CertPassword))
                    {
                        bool validBc = false;
                        foreach (var ext in existing.Extensions)
                        {
                            if (ext is X509BasicConstraintsExtension bc)
                            {
                                validBc = !bc.CertificateAuthority;
                                break;
                            }
                        }
                        if (validBc
                            && existing.Thumbprint == File.ReadAllText(stampFile).Trim()
                            && existing.NotAfter > DateTime.Now.AddDays(30))
                            return;
                    }
                }
            }
            catch { }

            string pwd = Guid.NewGuid().ToString("N");
            using (var rsa = RSA.Create(2048))
            {
                var req = new CertificateRequest(Publisher, rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
                req.CertificateExtensions.Add(new X509BasicConstraintsExtension(false, false, 0, true));
                req.CertificateExtensions.Add(new X509KeyUsageExtension(
                    X509KeyUsageFlags.DigitalSignature | X509KeyUsageFlags.KeyEncipherment, true));
                req.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension(
                    new OidCollection { new Oid("1.3.6.1.5.5.7.3.3") }, false));
                var now = DateTimeOffset.Now;
                using (var cert = req.CreateSelfSigned(now.AddDays(-1), now.AddYears(10)))
                {
                    File.WriteAllBytes(pfx, cert.Export(X509ContentType.Pfx, pwd));
                    File.WriteAllBytes(cer, cert.Export(X509ContentType.Cert));
                    File.WriteAllText(stampFile, cert.Thumbprint);
                    File.WriteAllText(pwdFile, pwd, new UTF8Encoding(false));
                    CertPassword = pwd;
                }
            }
        }

        public static bool BuildAndInstall(StudioConfig cfg, out string error)
        {
            if (!Build(cfg, out error)) return false;
            if (!Install(false, out error) && !Install(true, out error)) return false;
            error = null;
            return true;
        }

        public static bool Install(bool elevate, out string error)
        {
            error = null;
            try
            {
                if (!File.Exists(MsixPath)) throw new Exception("还没生成包，先点生成并安装。");
                try { File.Delete(InstallResult); } catch { }

                var psi = new ProcessStartInfo
                {
                    FileName = "powershell.exe",
                    Arguments = "-NoProfile -ExecutionPolicy Bypass -File \"" + InstallScript + "\"",
                    UseShellExecute = elevate,
                    CreateNoWindow = true,
                    WindowStyle = ProcessWindowStyle.Hidden
                };
                if (elevate) psi.Verb = "runas";
                else
                {
                    psi.RedirectStandardOutput = true;
                    psi.RedirectStandardError = true;
                }

                using (var p = Process.Start(psi))
                {
                    if (p == null) throw new Exception("启动安装脚本失败");
                    if (!elevate) { p.StandardOutput.ReadToEnd(); p.StandardError.ReadToEnd(); }
                    p.WaitForExit();
                }

                for (int i = 0; i < 60; i++)
                {
                    if (File.Exists(InstallResult) && File.ReadAllText(InstallResult).Contains("END")) break;
                    System.Threading.Thread.Sleep(500);
                }
                if (!File.Exists(InstallResult))
                {
                    error = "安装脚本没有写出结果，不能确认安装成功。";
                    return false;
                }
                string result = File.ReadAllText(InstallResult);
                if (result.Contains("ERROR=") || !result.Contains("END"))
                {
                    error = result.Contains("ERROR=")
                        ? result
                        : "安装脚本没有跑完缺少 END 标记，不能确认安装成功。";
                    return false;
                }
                Log.Add("安装结果：" + result.Replace("\r\n", " | "));

                RestartWpnUserService();
                TilePusher.InvalidatePackageCache();

                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }

        public static bool QuickUpdate(out string error)
        {
            return Install(false, out error);
        }

        public static void RestartWpnUserService()
        {
            try
            {
                string name = null;
                var psi = new ProcessStartInfo("sc.exe", "query type= service state= all")
                {
                    RedirectStandardOutput = true,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    StandardOutputEncoding = Encoding.UTF8
                };
                using (var p = Process.Start(psi))
                {
                    if (p != null)
                    {
                        string outp = p.StandardOutput.ReadToEnd();
                        p.WaitForExit();
                        foreach (string line in outp.Split('\n'))
                        {
                            string s = line.Trim();
                            if (!s.StartsWith("SERVICE_NAME:", StringComparison.OrdinalIgnoreCase)) continue;
                            string v = s.Substring("SERVICE_NAME:".Length).Trim();
                            if (v.StartsWith("WpnUserService", StringComparison.OrdinalIgnoreCase)) { name = v; break; }
                        }
                    }
                }
                if (string.IsNullOrEmpty(name)) return;

                RunHidden("sc.exe", "stop \"" + name + "\"");
                for (int i = 0; i < 24; i++)
                {
                    if (QueryServiceState(name) == "STOPPED") break;
                    System.Threading.Thread.Sleep(250);
                }
                RunHidden("sc.exe", "start \"" + name + "\"");
                for (int i = 0; i < 24; i++)
                {
                    if (QueryServiceState(name) == "RUNNING") break;
                    System.Threading.Thread.Sleep(250);
                }
                Log.Add("已重启通知服务：" + name + " (" + QueryServiceState(name) + ")");
            }
            catch (Exception ex)
            {
                Log.Add("重启通知服务失败不影响装包：" + ex.Message);
            }
        }

        private static string QueryServiceState(string name)
        {
            try
            {
                var psi = new ProcessStartInfo("sc.exe", "query \"" + name + "\"")
                {
                    RedirectStandardOutput = true,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    StandardOutputEncoding = Encoding.UTF8
                };
                using (var p = Process.Start(psi))
                {
                    if (p == null) return "";
                    string outp = p.StandardOutput.ReadToEnd();
                    p.WaitForExit(5000);
                    foreach (string line in outp.Split('\n'))
                    {
                        string s = line.Trim();
                        if (!s.StartsWith("STATE", StringComparison.OrdinalIgnoreCase)) continue;
                        int colon = s.IndexOf(':');
                        if (colon < 0) continue;

                        string v = s.Substring(colon + 1).Trim();
                        int sp = v.LastIndexOf(' ');
                        string word = (sp >= 0 ? v.Substring(sp + 1) : v).ToUpperInvariant();
                        if (word == "4") return "RUNNING";
                        if (word == "1") return "STOPPED";
                        return word;
                    }
                }
            }
            catch { }
            return "";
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
                    p.WaitForExit(8000);
                }
            }
            catch { }
        }

        private static void ExtractResources()
        {
            Directory.CreateDirectory(SdkDir);
            var asm = typeof(StudioPack).Assembly;
            foreach (string f in SdkFiles)
            {
                string target = Path.Combine(SdkDir, f);
                if (File.Exists(target)) continue;
                using (var s = asm.GetManifestResourceStream("Studio.Res.sdk." + f))
                {
                    if (s == null) throw new Exception("内嵌的打包工具缺失：" + f);
                    using (var o = File.Create(target)) s.CopyTo(o);
                }
            }
        }

        private static byte[] ReadResource(string resName)
        {
            using (var s = typeof(StudioPack).Assembly.GetManifestResourceStream(resName))
            {
                if (s == null) throw new Exception("内嵌资源缺失：" + resName);
                using (var ms = new MemoryStream()) { s.CopyTo(ms); return ms.ToArray(); }
            }
        }

        private static void WriteResource(byte[] bytes, string target)
        {
            if (File.Exists(target) && new FileInfo(target).Length == bytes.Length) return;
            try
            {
                using (var o = File.Create(target)) o.Write(bytes, 0, bytes.Length);
            }
            catch
            {
                if (!File.Exists(target)) throw;
            }
        }

        private static void Extract(string resName, string target)
        {
            WriteResource(ReadResource(resName), target);
        }

        private static void BuildPri(string packDir)
        {
            try
            {
                string cf = Path.Combine(PackageDir, "priconfig.xml");
                File.WriteAllText(cf, PriConfig(), new UTF8Encoding(false));

                string pri = Path.Combine(packDir, "resources.pri");
                RunTool(Path.Combine(SdkDir, "makepri.exe"),
                    "new /pr \"" + packDir + "\" /cf \"" + cf + "\" /of \"" + pri
                    + "\" /in " + PackageName + " /o");

                if (!File.Exists(pri)) throw new Exception("makepri 没有输出 resources.pri");

                File.Copy(pri, Path.Combine(PackageDir, "resources.pri"), true);
                Log.Add("resources.pri 已生成应用列表改用无背板图标");
            }
            catch (Exception ex)
            {
                Log.Add("resources.pri 生成失败，图标会退回带背板：" + ex.Message);
            }
        }

        private static string PriConfig()
        {
            var sb = new StringBuilder();
            sb.AppendLine("<?xml version='1.0' encoding='UTF-8' standalone='yes'?>");
            sb.AppendLine("<resources targetOsVersion='10.0.0' majorVersion='1'>");
            sb.AppendLine("  <index root='\\' startIndexAt='\\'>");
            sb.AppendLine("    <default>");
            sb.AppendLine("      <qualifier name='Language' value='zh-CN'/>");
            sb.AppendLine("      <qualifier name='Contrast' value='standard'/>");
            sb.AppendLine("      <qualifier name='Scale' value='100'/>");
            sb.AppendLine("      <qualifier name='HomeRegion' value='001'/>");
            sb.AppendLine("      <qualifier name='TargetSize' value='256'/>");
            sb.AppendLine("      <qualifier name='LayoutDirection' value='LTR'/>");
            sb.AppendLine("      <qualifier name='Theme' value='dark'/>");
            sb.AppendLine("      <qualifier name='AlternateForm' value=''/>");
            sb.AppendLine("      <qualifier name='DXFeatureLevel' value='DX9'/>");
            sb.AppendLine("      <qualifier name='Configuration' value=''/>");
            sb.AppendLine("      <qualifier name='DeviceFamily' value='Universal'/>");
            sb.AppendLine("      <qualifier name='Custom' value=''/>");
            sb.AppendLine("    </default>");
            sb.AppendLine("    <indexer-config type='folder' foldernameAsQualifier='true' filenameAsQualifier='true' qualifierDelimiter='.'/>");
            sb.AppendLine("    <indexer-config type='resw' convertDotsToSlashes='true' initialPath=''/>");
            sb.AppendLine("    <indexer-config type='resjson' initialPath=''/>");
            sb.AppendLine("    <indexer-config type='PRI'/>");
            sb.AppendLine("  </index>");
            sb.AppendLine("</resources>");
            return sb.ToString();
        }

        private static void RunTool(string exe, string args)
        {
            if (!File.Exists(exe)) throw new Exception("找不到 " + exe);
            var psi = new ProcessStartInfo(exe, args)
            {
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };
            using (var p = Process.Start(psi))
            {
                string o = p.StandardOutput.ReadToEnd();
                string e = p.StandardError.ReadToEnd();
                p.WaitForExit();
                if (p.ExitCode != 0)
                    throw new Exception(Path.GetFileName(exe) + " 失败(" + p.ExitCode + ")：" + o + " " + e);
                Log.Add(Path.GetFileName(exe) + " OK");
            }
        }

        private static string LaunchCfg(TileEntry t)
        {
            string cmd = (t.Command ?? "").Trim();

            try
            {
                if (cmd.Length > 0 && Directory.Exists(cmd))
                {
                    string explorer = Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
                    return "kind=exe\r\n"
                         + "value=" + explorer + "\r\n"
                         + "args=\"" + cmd + "\"\r\n"
                         + "workdir=\r\n"
                         + "elevate=0\r\n";
                }
            }
            catch { }

            bool url = LooksLikeUrl(cmd);
            return "kind=" + (url ? "url" : "exe") + "\r\n"
                 + "value=" + cmd + "\r\n"
                 + "args=\r\n"
                 + "workdir=\r\n"
                 + "elevate=" + (t.Elevate && !url ? "1" : "0") + "\r\n";
        }

        public static bool LooksLikeUrl(string s)
        {
            s = (s ?? "").Trim();
            if (s.Length == 0) return false;

            int colon = s.IndexOf(':');
            if (colon <= 0 || colon > 16) return false;
            for (int i = 0; i < colon; i++)
            {
                char c = s[i];
                if (!(char.IsLetterOrDigit(c) || c == '+' || c == '-' || c == '.')) return false;
            }

            if (colon == 1 && s.Length > 2 && (s[2] == '\\' || s[2] == '/')) return false;
            return true;
        }


        private static string BuildManifest(StudioConfig cfg)
        {
            var sb = new StringBuilder();
            sb.AppendLine("<?xml version=\"1.0\" encoding=\"utf-8\"?>");
            sb.AppendLine("<Package");
            sb.AppendLine("  xmlns=\"http://schemas.microsoft.com/appx/manifest/foundation/windows10\"");
            sb.AppendLine("  xmlns:uap=\"http://schemas.microsoft.com/appx/manifest/uap/windows10\"");
            sb.AppendLine("  xmlns:uap10=\"http://schemas.microsoft.com/appx/manifest/uap/windows10/10\"");
            sb.AppendLine("  xmlns:rescap=\"http://schemas.microsoft.com/appx/manifest/foundation/windows10/restrictedcapabilities\"");
            sb.AppendLine("  IgnorableNamespaces=\"uap uap10 rescap\">");
            sb.AppendLine();
            sb.AppendLine("  <Identity Name=\"" + PackageName + "\" Publisher=\"" + Publisher
                + "\" Version=\"" + NextVersion() + "\" ProcessorArchitecture=\"neutral\" />");
            sb.AppendLine();
            sb.AppendLine("  <Properties>");
            sb.AppendLine("    <DisplayName>TTTTile Studio 磁贴</DisplayName>");
            sb.AppendLine("    <PublisherDisplayName>TTTTile Studio</PublisherDisplayName>");
            sb.AppendLine("    <Logo>Assets\\StoreLogo.png</Logo>");
            sb.AppendLine("    <uap10:AllowExternalContent>true</uap10:AllowExternalContent>");
            sb.AppendLine("  </Properties>");
            sb.AppendLine();
            sb.AppendLine("  <Resources>");
            sb.AppendLine("    <Resource Language=\"zh-CN\" />");
            sb.AppendLine("  </Resources>");
            sb.AppendLine();
            sb.AppendLine("  <Dependencies>");
            sb.AppendLine("    <TargetDeviceFamily Name=\"Windows.Desktop\" MinVersion=\"10.0.19041.0\" MaxVersionTested=\"10.0.26100.0\" />");
            sb.AppendLine("  </Dependencies>");
            sb.AppendLine();
            sb.AppendLine("  <Capabilities>");
            sb.AppendLine("    <rescap:Capability Name=\"runFullTrust\" />");
            sb.AppendLine("    <rescap:Capability Name=\"unvirtualizedResources\" />");
            sb.AppendLine("  </Capabilities>");
            sb.AppendLine();
            sb.AppendLine("  <Applications>");

            foreach (var t in cfg.Tiles)
            {
                string n = System.Security.SecurityElement.Escape(TileName(t));
                string id = t.Id.ToString();
                sb.AppendLine("    <Application Id=\"Tile" + id + "\" Executable=\"Tiles\\T" + id + "\\Tile.exe\"");
                sb.AppendLine("      uap10:TrustLevel=\"mediumIL\" uap10:RuntimeBehavior=\"win32App\">");
                sb.AppendLine("      <uap:VisualElements");
                sb.AppendLine("        DisplayName=\"" + n + "\"");
                sb.AppendLine("        Description=\"由 TTTTile Studio 生成的磁贴\"");

                sb.AppendLine("        BackgroundColor=\"transparent\"");
                sb.AppendLine("        Square150x150Logo=\"Assets\\B" + id + "_150.png\"");
                sb.AppendLine("        Square44x44Logo=\"Assets\\B" + id + "_44.png\">");
                sb.AppendLine("        <uap:DefaultTile");
                sb.AppendLine("          ShortName=\"" + n + "\"");
                sb.AppendLine("          Square71x71Logo=\"Assets\\B" + id + "_71.png\"");
                sb.AppendLine("          Wide310x150Logo=\"Assets\\B" + id + "_wide.png\"");
                sb.AppendLine("          Square310x310Logo=\"Assets\\B" + id + "_310.png\">");
                sb.AppendLine("        </uap:DefaultTile>");
                sb.AppendLine("      </uap:VisualElements>");
                sb.AppendLine("    </Application>");
            }

            sb.AppendLine("  </Applications>");
            sb.AppendLine("</Package>");
            return sb.ToString();
        }

        private static string NextVersion()
        {
            string f = Path.Combine(StudioStore.DataDir, "包版本.txt");
            int n = 0;
            try { if (File.Exists(f)) int.TryParse(File.ReadAllText(f).Trim(), out n); } catch { }
            n++;
            try { File.WriteAllText(f, n.ToString()); } catch { }
            return "1.0.1." + n;
        }


        private static string InstallPs1()
        {
            return
@"$ErrorActionPreference = 'Stop'
$base = Split-Path -Parent $MyInvocation.MyCommand.Path
$log = Join-Path $base 'install_result.txt'
Set-Content -Path $log -Value ('START ' + (Get-Date -Format 'HH:mm:ss')) -Encoding UTF8
function W([string]$s) { Add-Content -Path $log -Value $s -Encoding UTF8 }
try {
  # 证书只要装过一次就够了。这里先用只读方式查，缺了才尝试写 ——
  # 程序平时是普通权限运行的，非提权时写 LocalMachine 会抛异常，
  # 那种情况只记一笔 CERT_SKIP，不能让它把整个安装带崩。
  $cer = New-Object System.Security.Cryptography.X509Certificates.X509Certificate2((Join-Path $base 'cert.cer'))
  $need = $true
  try {
    $probe = New-Object System.Security.Cryptography.X509Certificates.X509Store('Root','LocalMachine')
    $probe.Open('ReadOnly')
    if ($probe.Certificates.Find('FindByThumbprint',$cer.Thumbprint,$false).Count -gt 0) { $need = $false }
    $probe.Close()
  } catch { }
  if ($need) {
    try {
      $store = New-Object System.Security.Cryptography.X509Certificates.X509Store('Root','LocalMachine')
      $store.Open('ReadWrite')
      $store.Add($cer)
      $store.Close()
      W 'CERT_ADDED'
    } catch { W ('CERT_SKIP ' + $_.Exception.Message) }
  } else { W 'CERT_OK' }

  $name = 'TTTTileStudio.Wall'
  $msix = Join-Path $base 'TTTTileStudio.msix'

  $done = $false
  try { Add-AppxPackage -Path $msix -ExternalLocation $base; $done = $true; W 'UPDATED' } catch { W ('UPDATE_SKIP ' + $_.Exception.Message) }

  if (-not $done) {
    $old = @(Get-AppxPackage -Name $name)
    foreach ($o in $old) { Remove-AppxPackage -Package $o.PackageFullName -ErrorAction SilentlyContinue; W ('REMOVED ' + $o.Version) }
    if ($old.Count -gt 0) { Start-Sleep -Milliseconds 900 }
    for ($i = 0; $i -lt 4 -and -not $done; $i++) {
      try { Add-AppxPackage -Path $msix -ExternalLocation $base; $done = $true }
      catch { W ('RETRY ' + ($i+1) + ' : ' + $_.Exception.Message); Start-Sleep -Milliseconds 1200 }
    }
  }
  if (-not $done) { throw 'Add-AppxPackage 多次失败' }

  $p = @(Get-AppxPackage -Name $name)
  if ($p.Count -eq 0) { throw '注册后没有找到包' }
  W ('OK ' + $p[0].PackageFullName)
  W ('FAMILY ' + $p[0].PackageFamilyName)
} catch {
  W ('ERROR=' + $_.Exception.Message)
}
W 'END'
";
        }
    }
}
