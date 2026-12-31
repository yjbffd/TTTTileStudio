using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Runtime.InteropServices;
namespace TTTTileStudio
{
    public static class StudioPack
    {
        public const string PackageName = "TTTTileStudio.Wall";
        public const string Publisher = "CN=TTTTile Identity";
        public static string TilePackageName(int tileId)
        {
            return "TTTTileStudio.T" + tileId;
        }
        public static string TileVersionFile(int tileId)
        {
            return Path.Combine(StudioStore.DataDir, "包版本_T" + tileId + ".txt");
        }
        public static bool UseSmallPacks
        {
            get
            {
                try { return !string.Equals(Environment.GetEnvironmentVariable("TTT_BIGPACK") ?? "", "1", StringComparison.Ordinal); }
                catch { return true; }
            }
        }
        private static string CertPassword { get; set; } = "";
        [DllImport("crypt32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool CryptProtectData(ref DATA_BLOB pDataIn, string szDataDescr, ref DATA_BLOB pOptionalEntropy, IntPtr pvReserved, ref CRYPTPROTECT_PROMPTSTRUCT pPromptStruct, uint dwFlags, out DATA_BLOB pDataOut);
        [DllImport("crypt32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool CryptUnprotectData(ref DATA_BLOB pDataIn, string szDataDescr, ref DATA_BLOB pOptionalEntropy, IntPtr pvReserved, ref CRYPTPROTECT_PROMPTSTRUCT pPromptStruct, uint dwFlags, out DATA_BLOB pDataOut);
        [DllImport("kernel32.dll")] private static extern IntPtr LocalFree(IntPtr hMem);
        [StructLayout(LayoutKind.Sequential)] private struct DATA_BLOB { public uint cbData; public IntPtr pbData; }
        [StructLayout(LayoutKind.Sequential)] private struct CRYPTPROTECT_PROMPTSTRUCT { public uint cbPrompt; public uint dwPromptFlags; public IntPtr hwndApp; public uint dwFlags; }
        private static byte[] DpapiProtect(byte[] data)
        {
            var ib = new DATA_BLOB { cbData = (uint)data.Length, pbData = Marshal.AllocHGlobal(data.Length) };
            try { Marshal.Copy(data, 0, ib.pbData, (int)ib.cbData); var ob = new DATA_BLOB(); var ent = new DATA_BLOB(); var ps = new CRYPTPROTECT_PROMPTSTRUCT(); if (!CryptProtectData(ref ib, null, ref ent, IntPtr.Zero, ref ps, 0, out ob)) throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error(), "CryptProtectData"); return BlobToBytes(ob); }
            finally { Marshal.FreeHGlobal(ib.pbData); }
        }
        private static byte[] DpapiUnprotect(byte[] data)
        {
            var ib = new DATA_BLOB { cbData = (uint)data.Length, pbData = Marshal.AllocHGlobal(data.Length) };
            try { Marshal.Copy(data, 0, ib.pbData, (int)ib.cbData); var ob = new DATA_BLOB(); var ent = new DATA_BLOB(); var ps = new CRYPTPROTECT_PROMPTSTRUCT(); if (!CryptUnprotectData(ref ib, null, ref ent, IntPtr.Zero, ref ps, 0, out ob)) throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error(), "CryptUnprotectData"); return BlobToBytes(ob); }
            finally { Marshal.FreeHGlobal(ib.pbData); }
        }
        private static byte[] BlobToBytes(DATA_BLOB output)
        {
            try { var b = new byte[output.cbData]; Marshal.Copy(output.pbData, b, 0, (int)output.cbData); return b; }
            finally { if (output.pbData != IntPtr.Zero) LocalFree(output.pbData); }
        }
        private static string TileName(TileEntry t)
        {
            string n = StudioStore.ShowName(t);
            return string.IsNullOrWhiteSpace(n) ? ("T" + t.Id) : n.Trim();
        }
        public static readonly List<string> Log = new List<string>();
        public static void FlushLogToAppLog()
        {
            try
            {
                string[] snap;
                lock (Log) snap = Log.ToArray();
                try { Log.Clear(); } catch { }
                foreach (string s in snap)
                {
                    if (string.IsNullOrWhiteSpace(s)) continue;
                    try { App.WriteAlways("[packlog] " + s); } catch { }
                }
            }
            catch { }
        }
        public static string PackageDir => Path.Combine(StudioStore.DataDir, "包");
        public static string MsixPath => Path.Combine(PackageDir, "TTTTileStudio.msix");
        private static string _sdkDirCache;
        public static string SdkDir
        {
            get
            {
                if (!string.IsNullOrEmpty(_sdkDirCache)) return _sdkDirCache;
                foreach (string cand in new[]
                {
                    Path.Combine(StudioStore.DataDir, "sdk"),
                    Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TTTTileStudio", "sdk"),
                    Path.Combine(Path.GetTempPath(), "TTTTileStudio", "sdk")
                })
                {
                    try
                    {
                        Directory.CreateDirectory(cand);
                        string probe = Path.Combine(cand, ".probe");
                        File.WriteAllText(probe, "ok");
                        File.Delete(probe);
                        _sdkDirCache = cand;
                        return cand;
                    }
                    catch { }
                }
                _sdkDirCache = Path.Combine(StudioStore.DataDir, "sdk");
                return _sdkDirCache;
            }
        }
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
        public static bool HasCompletePackage()
        {
            try
            {
                if (UseSmallPacks)
                {
                    var cfg = StudioStore.Load();
                    if (cfg == null || cfg.Tiles == null || cfg.Tiles.Count == 0) return false;
                    foreach (var t in cfg.Tiles)
                    {
                        string d = Path.Combine(PackageDir, "T" + t.Id);
                        if (!File.Exists(Path.Combine(d, "TTTTileStudio.T" + t.Id + ".msix"))) return false;
                        if (!File.Exists(Path.Combine(d, "AppxManifest.xml"))) return false;
                        if (!File.Exists(Path.Combine(d, "install.ps1"))) return false;
                    }
                    return File.Exists(Path.Combine(PackageDir, "cert.cer"));
                }
                return File.Exists(MsixPath) && File.Exists(InstallScript)
                    && File.Exists(Path.Combine(PackageDir, "AppxManifest.xml"))
                    && File.Exists(Path.Combine(PackageDir, "cert.cer"));
            }
            catch { return false; }
        }
        public static string TileMsixPath(int tileId)
        {
            return Path.Combine(PackageDir, "T" + tileId, TilePackageName(tileId) + ".msix");
        }
        public static void RefreshStageFiles()
        {
            try
            {
                var cfg = StudioStore.Load();
                if (cfg == null || cfg.Tiles == null) return;
                string cerSrc = Path.Combine(PackageDir, "cert.cer");
                foreach (var t in cfg.Tiles)
                {
                    if (t == null) continue;
                    string d = Path.Combine(PackageDir, "T" + t.Id);
                    try { Directory.CreateDirectory(d); } catch { }
                    try { File.WriteAllText(Path.Combine(d, "install.ps1"), InstallPs1For(TilePackageName(t.Id), TilePackageName(t.Id) + ".msix"), new UTF8Encoding(true)); } catch { }
                    try { if (File.Exists(cerSrc) && File.Exists(Path.Combine(d, "cert.cer"))) File.Copy(cerSrc, Path.Combine(d, "cert.cer"), true); } catch { }
                }
            }
            catch { }
        }
        public static string TileInstallScript(int tileId)
        {
            return Path.Combine(PackageDir, "T" + tileId, "install.ps1");
        }
        private static void DeleteDir(string dir)
        {
            if (!Directory.Exists(dir)) return;
            try { ClearReadonly(dir); } catch { }
            for (int i = 0; i < 4; i++)
            {
                try { Directory.Delete(dir, true); return; }
                catch { try { System.Threading.Thread.Sleep(120); } catch { } }
            }
            try
            {
                string junk = dir + "_junk" + DateTime.Now.Ticks;
                Directory.Move(dir, junk);
                System.Threading.ThreadPool.QueueUserWorkItem(_ => { try { ClearReadonly(junk); Directory.Delete(junk, true); } catch { } });
            }
            catch { }
        }
        private static void ClearReadonly(string dir)
        {
            foreach (string f in Directory.GetFiles(dir, "*", SearchOption.AllDirectories))
            { try { File.SetAttributes(f, FileAttributes.Normal); } catch { } }
            foreach (string d in Directory.GetDirectories(dir, "*", SearchOption.AllDirectories))
            { try { File.SetAttributes(d, FileAttributes.Directory); } catch { } }
        }
        private static string PrepareStage(string preferred)
        {
            DeleteDir(preferred);
            foreach (string cand in new[]
            {
                preferred,
                preferred + "_" + DateTime.Now.Ticks,
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TTTTileStudio", "packstage_" + DateTime.Now.Ticks),
                Path.Combine(Path.GetTempPath(), "TTTTileStudio-packstage_" + DateTime.Now.Ticks)
            })
            {
                try
                {
                    Directory.CreateDirectory(cand);
                    string probe = Path.Combine(cand, ".probe");
                    File.WriteAllText(probe, "ok");
                    File.Delete(probe);
                    return cand;
                }
                catch { }
            }
            throw new IOException("工作区建不出来：" + preferred);
        }
        private static bool BuildCore(StudioConfig cfg, out string error)
        {
            error = null;
            Log.Clear();
            if (UseSmallPacks)
            {
                try { return BuildSmallPacks(cfg, out error); }
                catch (Exception ex) { error = ex.GetType().Name + "：" + ex.Message; Log.Add("FAIL " + error); return false; }
            }
            string stage = PackageDir + "_stage";
            string old = PackageDir + "_old";
            try
            {
                if (cfg.Tiles.Count == 0) throw new Exception("还没有磁贴，先在磁贴管理里新建一块。");
                Directory.CreateDirectory(StudioStore.DataDir);
                stage = PrepareStage(stage);
                ExtractResources();
                Log.Add("资源已释放");
                TryCopyCert(stage);
                string assets = Path.Combine(stage, "Assets");
                string tiles = Path.Combine(stage, "Tiles");
                Directory.CreateDirectory(assets);
                Directory.CreateDirectory(tiles);
                var phBytes = new System.Collections.Generic.Dictionary<string, byte[]>();
                phBytes["44"] = TransparentPngBytes(44, 44);
                phBytes["71"] = TransparentPngBytes(71, 71);
                phBytes["150"] = TransparentPngBytes(150, 150);
                phBytes["310"] = TransparentPngBytes(310, 310);
                phBytes["wide"] = TransparentPngBytes(310, 150);
                byte[] tileExeBytes = ReadResource("Studio.Res.Tile.exe");
                var staticDone = new System.Collections.Concurrent.ConcurrentBag<int>();
                var failures = new System.Collections.Concurrent.ConcurrentBag<string>();
                var reuseCount = new int[1];
                System.Threading.Tasks.Parallel.ForEach(cfg.Tiles,
                    new System.Threading.Tasks.ParallelOptions
                    {
                        MaxDegreeOfParallelism = Math.Max(2, Environment.ProcessorCount)
                    },
                    t =>
                    {
                        int id = t.Id;
                        string sig = TilePackSig(t, tileExeBytes);
                        try
                        {
                            string td = Path.Combine(tiles, "T" + id);
                            Directory.CreateDirectory(td);
                            try { PackingTile?.Invoke(id); } catch { }
                            if (TryRestoreTileCache(id, sig, assets, td))
                            {
                                System.Threading.Interlocked.Increment(ref reuseCount[0]);
                                foreach (string k in new[] { "44", "71", "150", "310", "wide" })
                                {
                                    string pth = Path.Combine(assets, "B" + id + "_" + k + ".png");
                                    if (!File.Exists(pth))
                                        WriteResource(phBytes[k], pth);
                                }
                                return;
                            }
                            foreach (string k in new[] { "44", "71", "150", "310", "wide" })
                                WriteResource(phBytes[k], Path.Combine(assets, "B" + id + "_" + k + ".png"));
                            WriteResource(tileExeBytes, Path.Combine(td, "Tile.exe"));
                            string cfgText = LaunchCfg(t);
                            string cfgErr;
                            if (!FileIo.WriteAtomic(Path.Combine(td, "launch.cfg"), cfgText, null, out cfgErr))
                                throw new IOException("launch.cfg 写入失败：" + cfgErr);
                            if (!File.Exists(Path.Combine(td, "launch.cfg")))
                                throw new IOException("launch.cfg 没有生成");
                            string se;
                            if (StaticTiles.WriteForTile(id, t, out se, assets, false))
                                staticDone.Add(id);
                            else if (!string.IsNullOrEmpty(se) && !se.Contains("还没有图"))
                                failures.Add(se);
                            SaveTileCache(id, sig, assets, td);
                        }
                        catch (Exception ex) { failures.Add("T" + id + "：" + ex.Message); }
                    });
                if (reuseCount[0] > 0) Log.Add("复用未改磁贴 " + reuseCount[0] + " 块的现成图和配置，省去重写");
                if (!failures.IsEmpty)
                    throw new Exception("资源写入失败：" + string.Join("；", failures.OrderBy(x => x)));
                foreach (var t in cfg.Tiles)
                {
                    string td2 = Path.Combine(tiles, "T" + t.Id);
                    if (!File.Exists(Path.Combine(td2, "Tile.exe")) || !File.Exists(Path.Combine(td2, "launch.cfg")))
                        throw new Exception("有磁贴缺少启动文件，没法生成能点的磁贴：" + "T" + t.Id);
                }
                foreach (int id in staticDone.OrderBy(x => x)) Log.Add("T" + id + " 静态图已换成用户图片");
                var logoMap = DeduplicateAssets(assets);
                WriteResource(TransparentPngBytes(50, 50), Path.Combine(assets, "StoreLogo.png"));
                EnsureLocalCert(stage);
                File.WriteAllText(Path.Combine(stage, "AppxManifest.xml"),
                    BuildManifest(cfg, logoMap), new UTF8Encoding(false));
                try { string _mv2 = System.Text.RegularExpressions.Regex.Match(File.ReadAllText(Path.Combine(stage, "AppxManifest.xml")), "Version=\"([0-9.]+)\"").Groups[1].Value; if (!string.IsNullOrEmpty(_mv2)) File.WriteAllText(Path.Combine(StudioStore.DataDir, "包版本.txt"), _mv2); } catch { }
                File.WriteAllText(Path.Combine(stage, "install.ps1"), InstallPs1(), new UTF8Encoding(true));
                Log.Add("清单与静态图已写好" + cfg.Tiles.Count + " 块");
                string packDir = Path.Combine(stage, "pack");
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
                File.Copy(Path.Combine(stage, "AppxManifest.xml"),
                          Path.Combine(packDir, "AppxManifest.xml"), true);
                BuildPri(packDir, stage);
                string stageMsix = Path.Combine(stage, "TTTTileStudio.msix");
                RunTool(Path.Combine(SdkDir, "makeappx.exe"),
                    "pack /o /d \"" + packDir + "\" /p \"" + stageMsix + "\" /nv");
                RunTool(Path.Combine(SdkDir, "signtool.exe"),
                    "sign /fd SHA256 /f \"" + Path.Combine(stage, "cert.pfx")
                    + "\" /p " + CertPassword + " \"" + stageMsix + "\"");
                if (!File.Exists(stageMsix)) throw new Exception("没有生成 msix");
                DeleteDir(packDir);
                DeleteDir(old);
                bool hadOld = Directory.Exists(PackageDir);
                bool swapped = false;
                try
                {
                    if (hadOld) Directory.Move(PackageDir, old);
                    Directory.Move(stage, PackageDir);
                    swapped = true;
                }
                catch { swapped = false; }
                if (!swapped)
                {
                    if (!Directory.Exists(PackageDir) && Directory.Exists(old))
                    { try { Directory.Move(old, PackageDir); } catch { } }
                    Directory.CreateDirectory(PackageDir);
                    foreach (string f in Directory.GetFiles(stage, "*", SearchOption.AllDirectories))
                    {
                        string rel = f.Substring(stage.Length).TrimStart('\\', '/');
                        if (rel.StartsWith(".tilecache", StringComparison.OrdinalIgnoreCase)) continue;
                        string dst = Path.Combine(PackageDir, rel);
                        string ddir = Path.GetDirectoryName(dst);
                        if (!string.IsNullOrEmpty(ddir)) Directory.CreateDirectory(ddir);
                        File.Copy(f, dst, true);
                    }
                    if (!File.Exists(MsixPath)) throw new Exception("新包产物没能落到正式包目录。");
                }
                DeleteDir(old);
                Log.Add("msix 已签名：" + MsixPath);
                return true;
            }
            catch (Exception ex)
            {
                DeleteDir(stage);
                error = ex.GetType().Name + "：" + ex.Message;
                Log.Add("FAIL " + error);
                return false;
            }
        }
        private static void TryCopyCert(string stage)
        {
            try
            {
                foreach (string n in new[] { "cert.pfx", "cert.cer" })
                {
                    string src = Path.Combine(PackageDir, n);
                    if (File.Exists(src)) File.Copy(src, Path.Combine(stage, n), true);
                }
            }
            catch { }
        }
        private static void EnsureLocalCert(string dir)
        {
            string pfx = Path.Combine(dir, "cert.pfx");
            string cer = Path.Combine(dir, "cert.cer");
            string stampFile = Path.Combine(StudioStore.DataDir, "cert.thumb");
            string pwdFile = Path.Combine(StudioStore.DataDir, "cert.pwd");
            try
            {
                if (string.IsNullOrEmpty(CertPassword) && File.Exists(pwdFile))
                {
                    string raw = File.ReadAllText(pwdFile).Trim();
                    if (raw.StartsWith("DPAPI1:", StringComparison.Ordinal))
                    {
                        byte[] enc = Convert.FromBase64String(raw.Substring(7));
                        byte[] dec = DpapiUnprotect(enc);
                        CertPassword = Encoding.UTF8.GetString(dec);
                        try { App.WriteAlways("[cert] 证书密码已从密码文件载入"); } catch { }
                    }
                    else
                    {
                        CertPassword = raw;
                        try
                        {
                            if (!string.IsNullOrEmpty(raw))
                            {
                                byte[] e2 = DpapiProtect(Encoding.UTF8.GetBytes(raw));
                                File.WriteAllText(pwdFile, "DPAPI1:" + Convert.ToBase64String(e2), new UTF8Encoding(false));
                            }
                        }
                        catch { }
                    }
                }
                if (File.Exists(pfx) && File.Exists(cer))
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
                        if (validBc && existing.NotAfter > DateTime.Now.AddDays(1))
                        {
                            try
                            {
                                if (!File.Exists(stampFile)) File.WriteAllText(stampFile, existing.Thumbprint);
                                if (!File.Exists(pwdFile) && !string.IsNullOrEmpty(CertPassword))
                                {
                                    byte[] e3 = DpapiProtect(Encoding.UTF8.GetBytes(CertPassword));
                                    File.WriteAllText(pwdFile, "DPAPI1:" + Convert.ToBase64String(e3), new UTF8Encoding(false));
                                }
                            }
                            catch { }
                            return;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                if (File.Exists(pfx) && File.Exists(cer))
                    Log.Add("证书校验暂时失败，保留旧证书未覆盖：" + ex.Message);
            }
            try
            {
                string oldThumb = "";
                try { if (File.Exists(stampFile)) oldThumb = File.ReadAllText(stampFile).Trim(); } catch { }
                bool hasPfx = File.Exists(pfx), hasCer = File.Exists(cer);
                if (hasPfx && !hasCer)
                {
                    try
                    {
                        using (var regen = new X509Certificate2(pfx, CertPassword))
                        {
                            File.WriteAllBytes(cer, regen.Export(X509ContentType.Cert));
                            if (!File.Exists(stampFile)) File.WriteAllText(stampFile, regen.Thumbprint);
                            return;
                        }
                    }
                    catch (Exception rex)
                    {
                        string rmsg = "证书 cer 文件缺失且再生失败：" + rex.Message + "。可能是密码文件换机后解不开。请在设置-关于里点“重置证书”（会先卸载旧磁贴包再换发新证书）。";
                        Log.Add(rmsg);
                        try { App.WriteAlways("[cert] " + rmsg); } catch { }
                        throw new InvalidOperationException(rmsg);
                    }
                }
                if (!string.IsNullOrWhiteSpace(oldThumb) && !(hasPfx && hasCer))
                {
                    string msg = "证书文件丢失（pfx=" + hasPfx + " cer=" + hasCer + "，旧指纹=" + oldThumb + "）。为避免发布者变更导致已装磁贴更新失败，已暂停换发新证书。请先清理旧包或恢复证书文件（不要直接删 cert.thumb）。";
                    Log.Add(msg);
                    try { App.WriteAlways("[cert] " + msg); } catch { }
                    throw new InvalidOperationException(msg);
                }
                if (hasPfx && hasCer)
                {
                    try { using (var probe = new X509Certificate2(pfx, CertPassword)) { } }
                    catch (Exception pex)
                    {
                        string msg2 = "现有证书读取失败，已保留旧证书未覆盖：" + pex.Message;
                        Log.Add(msg2);
                        try { App.WriteAlways("[cert] " + msg2); } catch { }
                        throw new InvalidOperationException(msg2);
                    }
                }
            }
            catch (InvalidOperationException) { throw; }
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
                    {
                        byte[] enc = DpapiProtect(Encoding.UTF8.GetBytes(pwd));
                        File.WriteAllText(pwdFile, "DPAPI1:" + Convert.ToBase64String(enc), new UTF8Encoding(false));
                    }
                    CertPassword = pwd;
                }
            }
        }
        public sealed class CertStatusInfo
        {
            public bool FileExists;
            public string Thumbprint = "";
            public string NotBeforeText = "";
            public string NotAfterText = "";
            public bool InCurrentUser;
            public bool InLocalMachine;
            public string CerPath = "";
        }
        private static CertStatusInfo _certCache;
        private static string _certCacheKey = "";
        public static void InvalidateCertCache() { _certCache = null; _certCacheKey = ""; }
        public static CertStatusInfo GetCertStatus()
        {
            try
            {
                string pfxC = Path.Combine(PackageDir, "cert.pfx");
                string cerC = Path.Combine(PackageDir, "cert.cer");
                string keyC = "";
                try { if (File.Exists(cerC)) { var _f = new FileInfo(cerC); keyC = _f.Length + ":" + _f.LastWriteTimeUtc.Ticks; } else keyC = "none"; } catch { }
                if (_certCache != null && _certCacheKey == keyC) return _certCache;
            }
            catch { }
            var info = new CertStatusInfo();
            try
            {
                string pfx = Path.Combine(PackageDir, "cert.pfx");
                string cer = Path.Combine(PackageDir, "cert.cer");
                info.CerPath = cer;
                if (!File.Exists(cer) && File.Exists(pfx))
                {
                    try { EnsureCertFilesExist(); } catch { }
                }
                if (!File.Exists(cer)) return info;
                info.FileExists = true;
                X509Certificate2 cert;
                try { cert = new X509Certificate2(cer); }
                catch { return info; }
                using (cert)
                {
                    info.Thumbprint = cert.Thumbprint ?? "";
                    try { info.NotBeforeText = cert.NotBefore.ToString("yyyy-MM-dd"); } catch { }
                    try { info.NotAfterText = cert.NotAfter.ToString("yyyy-MM-dd"); } catch { }
                    bool InStore(StoreLocation loc)
                    {
                        try
                        {
                            using (var st = new X509Store(StoreName.Root, loc))
                            {
                                st.Open(OpenFlags.ReadOnly);
                                return st.Certificates.Find(X509FindType.FindByThumbprint, cert.Thumbprint, false).Count > 0;
                            }
                        }
                        catch { return false; }
                    }
                    info.InCurrentUser = InStore(StoreLocation.CurrentUser);
                    info.InLocalMachine = InStore(StoreLocation.LocalMachine);
                }
            }
            catch { }
            try
            {
                string cerC2 = Path.Combine(PackageDir, "cert.cer");
                string keyC2 = "";
                try { if (File.Exists(cerC2)) { var _f2 = new FileInfo(cerC2); keyC2 = _f2.Length + ":" + _f2.LastWriteTimeUtc.Ticks; } else keyC2 = "none"; } catch { }
                _certCacheKey = keyC2;
                _certCache = info;
            }
            catch { }
            return info;
        }
        public static void EnsureCertFilesExist()
        {
            Directory.CreateDirectory(PackageDir);
            EnsureLocalCert(PackageDir);
            try
            {
                string pfx = Path.Combine(PackageDir, "cert.pfx");
                string cer = Path.Combine(PackageDir, "cert.cer");
                if (!File.Exists(cer) && File.Exists(pfx))
                {
                    EnsureLocalCertPasswordLoaded();
                    using (var c2 = new X509Certificate2(pfx, CertPassword))
                        File.WriteAllBytes(cer, c2.Export(X509ContentType.Cert));
                }
            }
            catch { }
        }
        private static void EnsureLocalCertPasswordLoaded()
        {
            try
            {
                if (!string.IsNullOrEmpty(CertPassword)) return;
                string pwdFile = Path.Combine(StudioStore.DataDir, "cert.pwd");
                if (!File.Exists(pwdFile)) return;
                string raw = File.ReadAllText(pwdFile).Trim();
                if (raw.StartsWith("DPAPI1:", StringComparison.Ordinal))
                {
                    byte[] enc = Convert.FromBase64String(raw.Substring(7));
                    CertPassword = Encoding.UTF8.GetString(DpapiUnprotect(enc));
                }
                else CertPassword = raw;
            }
            catch { }
        }
        public static bool ResetCert(out string reason)
        {
            reason = null;
            try
            {
                try { App.WriteAlways("[cert] 开始重置证书：先卸载旧磁贴包"); } catch { }
                try { Uninstaller.RemoveContainerPackage(s => { try { App.WriteAlways("[cert] " + s); } catch { } }); } catch (Exception ex) { reason = "卸载旧磁贴包失败：" + ex.Message + "。请先在设置里卸载/清理旧包再重置。"; return false; }
                try
                {
                    var cfg = StudioStore.Load();
                    var allIds = new System.Collections.Generic.List<int>();
                    if (cfg != null && cfg.Tiles != null) foreach (var t in cfg.Tiles) if (t != null) allIds.Add(t.Id);
                    Uninstaller.RemoveSmallPacks(allIds, s => { try { App.WriteAlways("[cert] " + s); } catch { } });
                }
                catch { }
                try { foreach (string fn in new[] { "cert.thumb", "cert.pwd" }) { string fp = Path.Combine(StudioStore.DataDir, fn); if (File.Exists(fp)) File.Delete(fp); } } catch (Exception ex) { reason = "清理旧证书记录失败：" + ex.Message; return false; }
                try { foreach (string fn in new[] { "cert.pfx", "cert.cer" }) { string fp = Path.Combine(PackageDir, fn); if (File.Exists(fp)) File.Delete(fp); } } catch (Exception ex) { reason = "清理旧证书文件失败：" + ex.Message; return false; }
                CertPassword = "";
                try { App.WriteAlways("[cert] 旧证书已清，重新发证"); } catch { }
                bool ok = InstallCertNow(out reason);
                if (ok) { try { App.WriteAlways("[cert] 重置证书完成"); } catch { } }
                return ok;
            }
            catch (Exception ex)
            {
                reason = "重置证书失败：" + ex.Message;
                try { App.WriteAlways("[cert] " + reason); } catch { }
                return false;
            }
        }
        public static bool InstallCertNow(out string reason)
        {
            reason = null;
            try
            {
                EnsureCertFilesExist();
                var st = GetCertStatus();
                if (!st.FileExists) { reason = "证书文件不存在，生成失败，请看日志。"; return false; }
                string cerPath = st.CerPath;
                using (var cert = new X509Certificate2(cerPath))
                {
                    if (!st.InCurrentUser)
                    {
                        try
                        {
                            using (var su = new X509Store(StoreName.Root, StoreLocation.CurrentUser))
                            {
                                su.Open(OpenFlags.ReadWrite);
                                su.Add(cert);
                                su.Close();
                            }
                            try { App.WriteAlways("[cert] 已装入当前用户受信任根 thumb=" + cert.Thumbprint); } catch { }
                        }
                        catch (Exception ex)
                        {
                            reason = "装入当前用户证书库失败：" + ex.Message;
                            try { App.WriteAlways("[cert] " + reason); } catch { }
                            return false;
                        }
                    }
                    if (!st.InLocalMachine)
                    {
                        string ps = "$ErrorActionPreference='Stop'; $c=New-Object System.Security.Cryptography.X509Certificates.X509Certificate2('" + cerPath.Replace("'", "''") + "'); $s=New-Object System.Security.Cryptography.X509Certificates.X509Store('Root','LocalMachine'); $s.Open('ReadWrite'); $s.Add($c); $s.Close(); 'CERT_MACHINE_ADDED'";
                        var psi = new ProcessStartInfo
                        {
                            FileName = "powershell.exe",
                            Arguments = "-NoProfile -ExecutionPolicy Bypass -Command \"" + ps + "\"",
                            UseShellExecute = true,
                            Verb = "runas",
                            CreateNoWindow = true,
                            WindowStyle = ProcessWindowStyle.Hidden
                        };
                        Process p = null;
                        try { p = Process.Start(psi); }
                        catch (Exception ex)
                        {
                            int nep = 0;
                            try { nep = ex is System.ComponentModel.Win32Exception we ? we.NativeErrorCode : 0; } catch { }
                            if (nep == 1223 || (ex.Message ?? "").IndexOf("cancel", StringComparison.OrdinalIgnoreCase) >= 0)
                                reason = "已取消管理员授权";
                            else
                                reason = "装入本机证书库失败（UAC）：" + ex.Message;
                            try { App.WriteAlways("[cert] " + reason); } catch { }
                            return false;
                        }
                        using (p)
                        {
                            if (!p.WaitForExit(180000))
                            {
                                try { p.Kill(true); } catch { }
                                reason = "装入本机证书库超时（可能 UAC 未确认）。";
                                try { App.WriteAlways("[cert] " + reason); } catch { }
                                return false;
                            }
                            if (p.ExitCode != 0)
                            {
                                reason = "装入本机证书库失败，退出码 " + p.ExitCode + "。";
                                try { App.WriteAlways("[cert] " + reason); } catch { }
                                return false;
                            }
                        }
                        try { App.WriteAlways("[cert] 已装入本机受信任根 thumb=" + cert.Thumbprint); } catch { }
                    }
                }
                return true;
            }
            catch (Exception ex)
            {
                reason = "安装证书失败：" + ex.GetType().Name + "：" + ex.Message;
                try { App.WriteAlways("[cert] " + reason); } catch { }
                return false;
            }
        }
        public static bool BuildAndInstall(StudioConfig cfg, out string error)
        {
            if (!Build(cfg, out error)) { FlushLogToAppLog(); return false; }
            bool ok;
            if (UseSmallPacks) ok = InstallSmallPacks(cfg, false, out error);
            else ok = Install(false, out error);
            if (!ok)
            {
                string e1 = error;
                if (UseSmallPacks) ok = InstallSmallPacks(cfg, true, out error);
                else ok = Install(true, out error);
                if (!ok) error = e1;
            }
            if (ok) error = null;
            FlushLogToAppLog();
            return ok;
        }
        private static bool InstallSmallPacks(StudioConfig cfg, bool elevate, out string error)
        {
            error = null;
            try
            {
                var want = new System.Collections.Generic.HashSet<int>();
                foreach (var t in cfg.Tiles) want.Add(t.Id);
                try { var freshW = StudioStore.Load(); if (freshW != null && freshW.Tiles != null) foreach (var ft in freshW.Tiles) if (ft != null) want.Add(ft.Id); } catch { }
                var installed = new System.Collections.Generic.Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                try
                {
                    var pm0 = new Windows.Management.Deployment.PackageManager();
                    foreach (var p in pm0.FindPackagesForUser(string.Empty))
                    {
                        string nm = null; string ver = null;
                        try { nm = p.Id.Name; var v = p.Id.Version; ver = v.Major + "." + v.Minor + "." + v.Build + "." + v.Revision; } catch { }
                        if (!string.IsNullOrEmpty(nm)) installed[nm] = ver ?? "";
                    }
                }
                catch { }
                var failures = new System.Collections.Generic.List<string>();
                var sysRestore = new System.Collections.Generic.List<int>();
                var onlyBuilt = new System.Collections.Generic.HashSet<int>(LastBuiltTiles);
                bool restrictToBuilt = onlyBuilt.Count > 0;
                foreach (var t in cfg.Tiles)
                {
                    if (restrictToBuilt && !onlyBuilt.Contains(t.Id)) { Log.Add("T" + t.Id + " 未重打，跳过安装"); continue; }
                    string pkg = TilePackageName(t.Id);
                    string manifestPath = Path.Combine(PackageDir, "T" + t.Id, "AppxManifest.xml");
                    string wantVer = "";
                    try
                    {
                        if (File.Exists(manifestPath))
                        {
                            var mx = System.Text.RegularExpressions.Regex.Match(File.ReadAllText(manifestPath), "Version=\"" + "([0-9.]+)\"");
                            if (mx.Success) wantVer = mx.Groups[1].Value;
                        }
                    }
                    catch { }
                    string haveVer;
                    bool have = installed.TryGetValue(pkg, out haveVer);
                    if (have && !string.IsNullOrEmpty(wantVer) && string.Equals(haveVer, wantVer, StringComparison.OrdinalIgnoreCase))
                    {
                        Log.Add("T" + t.Id + " 小包已是最新 v" + wantVer + "，跳过安装");
                        continue;
                    }
                    try { PackingTile?.Invoke(t.Id); } catch { }
                    bool sysTileWasOn = false;
                    try { sysTileWasOn = TileSysState.Of(t.Id) == TileSysState.Sys.Enabled; } catch { }
                    string script = TileInstallScript(t.Id);
                    if (!File.Exists(script)) { failures.Add("T" + t.Id + " 装包失败：安装脚本不见了"); break; }
                    string res = Path.Combine(PackageDir, "T" + t.Id, "install_result.txt");
                    try { File.Delete(res); } catch { }
                    string runReason;
                    if (!RunInstallScript(script, elevate, out runReason))
                    {
                        string rr = string.IsNullOrWhiteSpace(runReason) ? "安装脚本没跑完" : runReason;
                        try { App.WriteAlways("[pack] T" + t.Id + " " + rr); } catch { }
                        failures.Add("T" + t.Id + " 装包失败：" + rr);
                        break;
                    }
                    for (int i = 0; i < 40; i++)
                    {
                        if (File.Exists(res) && File.ReadAllText(res).Contains("END")) break;
                        System.Threading.Thread.Sleep(250);
                    }
                    string result = "";
                    try { result = File.Exists(res) ? File.ReadAllText(res) : ""; } catch { }
                    if (result.Contains("ERROR=") || !result.Contains("END"))
                    {
                        string _em = "";
                        try { var _m2 = System.Text.RegularExpressions.Regex.Match(result ?? "", "ERROR=([^\r\n]+)"); if (_m2.Success) _em = _m2.Groups[1].Value.Trim(); } catch { }
                        if (string.IsNullOrEmpty(_em)) _em = "没等到安装结束";
                        failures.Add("T" + t.Id + " 装包失败：" + _em);
                        break;
                    }
                    else
                    {
                        try { VerifyingTile?.Invoke(t.Id); } catch { }
                        Log.Add("T" + t.Id + "装包完成");
                        if (sysTileWasOn) sysRestore.Add(t.Id);
                    }
                }
                if (failures.Count == 0)
                {
                    try
                    {
                        var pm2 = new Windows.Management.Deployment.PackageManager();
                        var toRemove = new System.Collections.Generic.List<string>();
                        foreach (var p in pm2.FindPackagesForUser(string.Empty))
                        {
                            string nm = null; string full = null;
                            try { nm = p.Id.Name; full = p.Id.FullName; } catch { }
                            if (string.IsNullOrEmpty(nm) || string.IsNullOrEmpty(full)) continue;
                            if (string.Equals(nm, PackageName, StringComparison.OrdinalIgnoreCase)) { toRemove.Add(full); continue; }
                            int tid;
                            if (TryParseSmallPackName(nm, out tid) && !want.Contains(tid)) toRemove.Add(full);
                        }
                        foreach (string full in toRemove)
                        {
                            try
                            {
                                var task = pm2.RemovePackageAsync(full).AsTask();
                                bool done = task.Wait(60000);
                                Log.Add("卸载旧包 " + full + "：" + (done ? "OK" : "超时"));
                            }
                            catch (Exception ex) { Log.Add("卸载旧包失败（不影响小包）：" + ex.Message); }
                        }
                    }
                    catch { }
                }
                TilePusher.InvalidatePackageCache();
                if (failures.Count > 0)
                {
                    error = string.Join("；", failures.ToArray());
                    return false;
                }
                return true;
            }
            catch (Exception ex) { error = ex.Message; return false; }
        }
        private static void CopyInstallResultToLog(string result, string tag)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(result)) return;
                foreach (string raw in result.Replace("\r\n", "\n").Replace("\r", "\n").Split('\n'))
                {
                    string ln = (raw ?? "").TrimEnd();
                    if (ln.Length == 0) continue;
                    try { App.WriteAlways("[install " + (tag ?? "") + "] " + ln); } catch { }
                }
            }
            catch { }
        }
        private static bool TryParseSmallPackName(string name, out int id)
        {
            id = 0;
            if (string.IsNullOrEmpty(name)) return false;
            const string pre = "TTTTileStudio.T";
            if (!name.StartsWith(pre, StringComparison.OrdinalIgnoreCase)) return false;
            int v;
            bool ok = int.TryParse(name.Substring(pre.Length), out v);
            id = ok ? v : 0;
            return ok;
        }
        private static bool RunInstallScript(string script, bool elevate)
        {
            string reason;
            return RunInstallScript(script, elevate, out reason);
        }
        private static bool RunInstallScript(string script, bool elevate, out string reason)
        {
            reason = null;
            Process p = null;
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = "powershell.exe",
                    Arguments = "-NoProfile -ExecutionPolicy Bypass -File \"" + script + "\"",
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
                try { p = Process.Start(psi); }
                catch (Exception ex)
                {
                    int nep = 0;
                    try { nep = ex is System.ComponentModel.Win32Exception we ? we.NativeErrorCode : 0; } catch { }
                    if (nep == 1223 || (ex.Message ?? "").IndexOf("取消", StringComparison.Ordinal) >= 0
                        || (ex.Message ?? "").IndexOf("cancel", StringComparison.OrdinalIgnoreCase) >= 0)
                        reason = "UAC 已取消：你取消了管理员授权，安装脚本没跑起来。";
                    else
                        reason = "安装脚本启动失败：" + ex.GetType().Name + "：" + ex.Message;
                    try { App.WriteAlways("[pack] " + reason + " script=" + script + " elevate=" + elevate); } catch { }
                    return false;
                }
                if (p == null) { reason = "安装脚本启动失败：没拿到进程。"; return false; }
                using (p)
                {
                    if (!elevate)
                    {
                        var so = p.StandardOutput.ReadToEndAsync();
                        var se = p.StandardError.ReadToEndAsync();
                        bool exited = p.WaitForExit(180000);
                        try { System.Threading.Tasks.Task.WaitAll(new System.Threading.Tasks.Task[] { so, se }, 5000); } catch { }
                        if (!exited)
                        {
                            try { p.Kill(true); } catch { }
                            reason = "安装脚本超时（3 分钟），已中止。";
                            try { App.WriteAlways("[pack] " + reason + " script=" + script); } catch { }
                            return false;
                        }
                        try
                        {
                            string soOut = so.IsCompletedSuccessfully ? so.Result : "";
                            string seOut = se.IsCompletedSuccessfully ? se.Result : "";
                            if (!string.IsNullOrWhiteSpace(soOut)) { try { App.WriteAlways("[pack][script-out] " + OneLine(soOut)); } catch { } }
                            if (!string.IsNullOrWhiteSpace(seOut)) { try { App.WriteAlways("[pack][script-err] " + OneLine(seOut)); } catch { } }
                        }
                        catch { }
                        try
                        {
                            if (p.ExitCode != 0)
                            {
                                reason = "安装脚本退出码异常（" + p.ExitCode + "）。";
                                try { App.WriteAlways("[pack] " + reason + " script=" + script); } catch { }
                                return false;
                            }
                        }
                        catch { }
                    }
                    else if (!p.WaitForExit(300000))
                    {
                        reason = "提权安装脚本超时（5 分钟，可能 UAC 没点是），已中止。";
                        try { App.WriteAlways("[pack] " + reason + " script=" + script); } catch { }
                        return false;
                    }
                }
                return true;
            }
            catch (Exception ex)
            {
                reason = "安装脚本启动失败：" + ex.GetType().Name + "：" + ex.Message;
                try { App.WriteAlways("[pack] " + reason + " script=" + script + " elevate=" + elevate); } catch { }
                return false;
            }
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
                    if (!elevate)
                    {
                        var so = p.StandardOutput.ReadToEndAsync();
                        var se = p.StandardError.ReadToEndAsync();
                        bool exited = p.WaitForExit(180000);
                        try { System.Threading.Tasks.Task.WaitAll(new System.Threading.Tasks.Task[] { so, se }, 5000); } catch { }
                        if (!exited)
                        {
                            try { p.Kill(true); } catch { }
                            error = "安装脚本超时，已中止。";
                            return false;
                        }
                    }
                    else if (!p.WaitForExit(300000))
                    {
                        error = "安装脚本超时，已中止。";
                        return false;
                    }
                }
                for (int i = 0; i < 60; i++)
                {
                    if (File.Exists(InstallResult) && File.ReadAllText(InstallResult).Contains("END")) break;
                    System.Threading.Thread.Sleep(500);
                }
                if (!File.Exists(InstallResult))
                {
                    error = "安装脚本没有写出结果，不能确认安装成功（脚本可能被取消或崩溃）。";
                    try { App.WriteAlways("[pack] 安装脚本没有写出结果，不能确认安装成功 elevate=" + elevate); } catch { }
                    return false;
                }
                string result = File.ReadAllText(InstallResult);
                CopyInstallResultToLog(result, "BIG");
                if (result.Contains("ERROR=") || !result.Contains("END"))
                {
                    error = result.Contains("ERROR=")
                        ? result
                        : "安装脚本没有跑完缺少 END 标记，不能确认安装成功。";
                    return false;
                }
                Log.Add("安装结果：" + result.Replace("\r\n", " | "));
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
                int qec;
                string qout, qerr;
                if (RunProcess("sc.exe", "query type= service state= all", 20000, out qec, out qout, out qerr))
                {
                    foreach (string line in qout.Split('\n'))
                    {
                        string s = line.Trim();
                        if (!s.StartsWith("SERVICE_NAME:", StringComparison.OrdinalIgnoreCase)) continue;
                        string v = s.Substring("SERVICE_NAME:".Length).Trim();
                        if (v.StartsWith("WpnUserService", StringComparison.OrdinalIgnoreCase)) { name = v; break; }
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
                int ec;
                string outp, err;
                if (!RunProcess("sc.exe", "query \"" + name + "\"", 10000, out ec, out outp, out err)) return "";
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
            catch { }
            return "";
        }
        public static void RunHidden(string file, string args)
        {
            int ec;
            string so, se;
            RunProcess(file, args, 15000, out ec, out so, out se);
        }
        public static bool RunProcess(string file, string args, int timeoutMs, out int exitCode, out string stdout, out string stderr)
        {
            exitCode = -1;
            stdout = "";
            stderr = "";
            try
            {
                var psi = new ProcessStartInfo(file, args)
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    StandardOutputEncoding = Encoding.UTF8,
                    StandardErrorEncoding = Encoding.UTF8
                };
                using (var p = Process.Start(psi))
                {
                    if (p == null) return false;
                    var so = p.StandardOutput.ReadToEndAsync();
                    var se = p.StandardError.ReadToEndAsync();
                    bool exited = p.WaitForExit(timeoutMs);
                    if (!exited)
                    {
                        try { p.Kill(true); } catch { }
                        try { System.Threading.Tasks.Task.WaitAll(new System.Threading.Tasks.Task[] { so, se }, 3000); } catch { }
                        return false;
                    }
                    try { System.Threading.Tasks.Task.WaitAll(new System.Threading.Tasks.Task[] { so, se }, 5000); } catch { }
                    stdout = so.IsCompletedSuccessfully ? so.Result : "";
                    stderr = se.IsCompletedSuccessfully ? se.Result : "";
                    exitCode = p.ExitCode;
                    return true;
                }
            }
            catch (Exception ex) { stderr = ex.Message; return false; }
        }
        private static void ExtractResources()
        {
            Directory.CreateDirectory(SdkDir);
            var asm = typeof(StudioPack).Assembly;
            foreach (string f in SdkFiles)
            {
                string target = Path.Combine(SdkDir, f);
                byte[] bytes;
                using (var s = asm.GetManifestResourceStream("Studio.Res.sdk." + f))
                {
                    if (s == null) throw new Exception("内嵌的打包工具缺失：" + f);
                    using (var ms = new MemoryStream()) { s.CopyTo(ms); bytes = ms.ToArray(); }
                }
                bool same = false;
                try
                {
                    if (File.Exists(target))
                    {
                        var fi = new FileInfo(target);
                        if (fi.Length == bytes.Length)
                        {
                            using (var sha = SHA256.Create())
                            {
                                byte[] cur;
                                using (var fs = new FileStream(target, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                                    cur = sha.ComputeHash(fs);
                                same = cur.AsSpan().SequenceEqual(sha.ComputeHash(bytes));
                            }
                        }
                    }
                }
                catch { same = false; }
                if (same) continue;
                string tmp = target + ".new";
                File.WriteAllBytes(tmp, bytes);
                File.Move(tmp, target, true);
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
        private static byte[] TransparentPngBytes(int w, int h)
        {
            using (var bmp = new System.Drawing.Bitmap(w, h, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
            using (var ms = new MemoryStream())
            {
                bmp.Save(ms, System.Drawing.Imaging.ImageFormat.Png);
                return ms.ToArray();
            }
        }
        private static void WriteResource(byte[] bytes, string target)
        {
            string dir = Path.GetDirectoryName(target);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            string tmp = target + "." + Environment.ProcessId + "." + Environment.CurrentManagedThreadId + ".tmp";
            try
            {
                File.WriteAllBytes(tmp, bytes);
                File.Move(tmp, target, true);
            }
            finally
            {
                try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
            }
            var fi = new FileInfo(target);
            if (!fi.Exists || fi.Length != bytes.Length)
                throw new IOException("写入失败：" + target);
            if (bytes.Length > 8 && bytes[0] == 0x89 && bytes[1] == 0x50 && bytes[2] == 0x4E && bytes[3] == 0x47)
            {
                try
                {
                    using (var img = System.Drawing.Image.FromFile(target)) { if (img.Width <= 0) throw new IOException("无法解码"); }
                }
                catch (Exception ex) { throw new IOException("图片无法解码：" + target + " " + ex.Message); }
            }
        }
        private static void Extract(string resName, string target)
        {
            WriteResource(ReadResource(resName), target);
        }
        private static void BuildPri(string packDir, string stageDir)
        {
            try
            {
                string cf = Path.Combine(stageDir, "priconfig.xml");
                File.WriteAllText(cf, PriConfig(), new UTF8Encoding(false));
                string pri = Path.Combine(packDir, "resources.pri");
                RunTool(Path.Combine(SdkDir, "makepri.exe"),
                    "new /pr \"" + packDir + "\" /cf \"" + cf + "\" /of \"" + pri
                    + "\" /in " + PackageName + " /o");
                if (!File.Exists(pri)) throw new Exception("makepri 没有输出 resources.pri");
                File.Copy(pri, Path.Combine(stageDir, "resources.pri"), true);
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
            int ec;
            string o, e;
            if (!RunProcess(exe, args, 180000, out ec, out o, out e))
                throw new Exception(Path.GetFileName(exe) + " 超时或无法启动");
            if (ec != 0)
                throw new Exception(Path.GetFileName(exe) + " 失败(" + ec + ")：" + o + " " + e);
            Log.Add(Path.GetFileName(exe) + " OK");
        }
        public static string Unquote(string s)
        {
            s = (s ?? "").Trim();
            if (s.Length >= 2 && s[0] == '"' && s[s.Length - 1] == '"')
                return s.Substring(1, s.Length - 2).Trim();
            return s;
        }
        private static string OneLine(string s)
        {
            return (s ?? "").Replace("\r", " ").Replace("\n", " ").Trim();
        }
        private static string LaunchCfg(TileEntry t)
        {
            string cmd = Unquote(t.Command);
            string args = OneLine(t.Args);
            string work = OneLine(t.WorkDir);
            try
            {
                if (cmd.Length > 0 && Directory.Exists(cmd) && !LooksLikeUrl(cmd))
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
            bool url = t.IsUrl || LooksLikeUrl(cmd);
            if (url)
                return "kind=url\r\n"
                     + "value=" + cmd + "\r\n"
                     + "args=\r\n"
                     + "workdir=\r\n"
                     + "elevate=0\r\n";
            return "kind=exe\r\n"
                 + "value=" + cmd + "\r\n"
                 + "args=" + args + "\r\n"
                 + "workdir=" + work + "\r\n"
                 + "elevate=" + (t.Elevate ? "1" : "0") + "\r\n";
        }
        public static void SplitCommand(string raw, out string file, out string args)
        {
            file = "";
            args = "";
            string s = (raw ?? "").Trim();
            if (s.Length == 0) return;
            try
            {
                if (Directory.Exists(s) || LooksLikeUrl(s) || File.Exists(s)) { file = s; return; }
            }
            catch { }
            if (s[0] == '"')
            {
                int q = s.IndexOf('"', 1);
                if (q > 1)
                {
                    file = s.Substring(1, q - 1).Trim();
                    args = s.Substring(q + 1).Trim();
                    return;
                }
            }
            for (int i = 1; i < s.Length; i++)
            {
                if (s[i] != ' ') continue;
                string head = s.Substring(0, i).Trim();
                if (head.Length == 0) continue;
                bool exists = false;
                try { exists = File.Exists(head) || Directory.Exists(head); } catch { }
                if (exists) { file = head; args = s.Substring(i + 1).Trim(); return; }
            }
            int dash = s.IndexOf(" -", StringComparison.Ordinal);
            if (dash > 0)
            {
                file = s.Substring(0, dash).Trim();
                args = s.Substring(dash + 1).Trim();
                return;
            }
            int slash = s.IndexOf(" /", StringComparison.Ordinal);
            if (slash > 0)
            {
                file = s.Substring(0, slash).Trim();
                args = s.Substring(slash + 1).Trim();
                return;
            }
            file = s;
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
        private static bool TryParseAssetName(string name, out int id, out string suffix)
        {
            id = 0;
            suffix = "";
            if (string.IsNullOrEmpty(name) || name[0] != 'B') return false;
            int i = 1;
            while (i < name.Length && char.IsDigit(name[i])) i++;
            if (i <= 1 || i >= name.Length || name[i] != '_') return false;
            if (!int.TryParse(name.Substring(1, i - 1), out id)) return false;
            suffix = name.Substring(i);
            return suffix.EndsWith(".png", StringComparison.OrdinalIgnoreCase);
        }
        private static string TilePackSig(TileEntry t, byte[] tileExeBytes)
        {
            try
            {
                var parts = new List<string>();
                parts.Add("v7staticbase");
                parts.Add("id=" + t.Id);
                parts.Add("name=" + (t.Name ?? ""));
                foreach (string sz in new[] { "large", "wide", "medium", "small" })
                {
                    string p = t.StaticImageOf(sz) ?? "";
                    string st = "";
                    try
                    {
                        if (!string.IsNullOrEmpty(p) && File.Exists(p))
                        {
                            var fi = new FileInfo(p);
                            st = fi.Length + ":" + fi.LastWriteTimeUtc.Ticks;
                        }
                    }
                    catch { st = "?"; }
                    parts.Add("static-" + sz + "=" + st);
                }
                parts.Add("iconsrc=" + (t.IconSrc ?? ""));
                { string _sb = t.SidebarImage ?? ""; string _sst = ""; try { if (!string.IsNullOrEmpty(_sb) && File.Exists(_sb)) { var _fi = new FileInfo(_sb); _sst = _fi.Length + ":" + _fi.LastWriteTimeUtc.Ticks; } } catch { _sst = "?"; } parts.Add("sidebarimg=" + _sb + "|" + _sst); }
                parts.Add("origicon=" + (t.OriginalIcon ? "1" : "0"));
                parts.Add("showname=" + (t.ShowTileName ? "1" : "0"));
                parts.Add("sidebarblank=" + (t.SidebarBlank ? "1" : "0"));
                try { parts.Add("sidebar=" + (SettingsStore.Load().SidebarOriginalIcon ? "1" : "0")); } catch { }
                parts.Add("cmd=" + (t.Command ?? "") + "|" + (t.Args ?? "") + "|" + (t.WorkDir ?? "") + "|" + (t.IsUrl ? "1" : "0") + "|" + (t.Elevate ? "1" : "0"));
                parts.Add("ratio=" + t.IconRatio + "|" + t.RatioLarge + "|" + t.RatioWide + "|" + t.RatioMedium + "|" + t.RatioSmall);
                if (tileExeBytes != null)
                {
                    using (var sha = SHA256.Create())
                        parts.Add("tileexe=" + Convert.ToHexString(sha.ComputeHash(tileExeBytes)));
                }
                string raw = string.Join(";", parts);
                using (var sha = SHA256.Create())
                    return Convert.ToHexString(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(raw)));
            }
            catch { return ""; }
        }
        public static readonly System.Collections.Generic.List<int> LastBuiltTiles = new System.Collections.Generic.List<int>();
        private static string TileCacheDir()
        {
            return Path.Combine(StudioStore.DataDir, ".tilecache");
        }
        private static bool TryRestoreTileCache(int id, string sig, string assetsDir, string td)
        {
            try
            {
                if (string.IsNullOrEmpty(sig)) return false;
                string cacheDir = TileCacheDir();
                string sigFile = Path.Combine(cacheDir, "T" + id + ".sig");
                if (!File.Exists(sigFile)) return false;
                if ((File.ReadAllText(sigFile).Trim()) != sig) return false;
                string srcAssets = Path.Combine(cacheDir, "T" + id + "_assets");
                string srcTiles = Path.Combine(cacheDir, "T" + id + "_tiles");
                if (!Directory.Exists(srcAssets) || !Directory.Exists(srcTiles)) return false;
                if (!File.Exists(Path.Combine(srcTiles, "Tile.exe")) || !File.Exists(Path.Combine(srcTiles, "launch.cfg"))) return false;
                Directory.CreateDirectory(assetsDir);
                Directory.CreateDirectory(td);
                foreach (string f in Directory.GetFiles(srcAssets))
                    File.Copy(f, Path.Combine(assetsDir, Path.GetFileName(f)), true);
                foreach (string f in Directory.GetFiles(srcTiles))
                    File.Copy(f, Path.Combine(td, Path.GetFileName(f)), true);
                return true;
            }
            catch { return false; }
        }
        private static bool SaveTileCache(int id, string sig, string assetsDir, string td)
        {
            try
            {
                if (string.IsNullOrEmpty(sig)) return false;
                string cacheDir = TileCacheDir();
                string srcAssets = Path.Combine(cacheDir, "T" + id + "_assets");
                string srcTiles = Path.Combine(cacheDir, "T" + id + "_tiles");
                DeleteDir(srcAssets);
                DeleteDir(srcTiles);
                Directory.CreateDirectory(srcAssets);
                Directory.CreateDirectory(srcTiles);
                foreach (string f in Directory.GetFiles(assetsDir, "B" + id + "_*.png"))
                    File.Copy(f, Path.Combine(srcAssets, Path.GetFileName(f)), true);
                foreach (string f in Directory.GetFiles(td))
                    File.Copy(f, Path.Combine(srcTiles, Path.GetFileName(f)), true);
                if (!File.Exists(Path.Combine(srcTiles, "Tile.exe")) || !File.Exists(Path.Combine(srcTiles, "launch.cfg"))) return false;
                File.WriteAllText(sigFileFor(cacheDir, id), sig);
                return true;
            }
            catch { return false; }
        }
        private static string sigFileFor(string cacheDir, int id)
        {
            return Path.Combine(cacheDir, "T" + id + ".sig");
        }
        private static string HashFile(string path)
        {
            try
            {
                using (var sha = SHA256.Create())
                using (var fs = File.OpenRead(path))
                    return Convert.ToHexString(sha.ComputeHash(fs));
            }
            catch { return ""; }
        }
        private static bool DeleteAsset(string path)
        {
            try
            {
                if (File.Exists(path)) File.Delete(path);
                return true;
            }
            catch { return false; }
        }
        private static Dictionary<int, Dictionary<string, string>> DeduplicateAssets(string assets)
        {
            var map = new Dictionary<int, Dictionary<string, string>>();
            var entries = new List<Tuple<int, string, string>>();
            try
            {
                foreach (string path in Directory.GetFiles(assets, "B*.png"))
                {
                    int id;
                    string suffix;
                    if (!TryParseAssetName(Path.GetFileName(path), out id, out suffix)) continue;
                    entries.Add(Tuple.Create(id, suffix, path));
                }
            }
            catch { return map; }
            entries.Sort((a, b) =>
            {
                int c = a.Item1.CompareTo(b.Item1);
                return c != 0 ? c : string.Compare(a.Item2, b.Item2, StringComparison.OrdinalIgnoreCase);
            });
            var familyCanon = new Dictionary<string, string>();
            var baseCanon = new Dictionary<string, string>();
            int removed = 0;
            long freed = 0;
            string[] singleSuffixes = { "_71.png", "_150.png", "_310.png", "_wide.png" };
            foreach (var grp in entries.GroupBy(e => e.Item1))
            {
                int id = grp.Key;
                var group = grp.ToList();
                if (!map.TryGetValue(id, out var one))
                {
                    one = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                    map[id] = one;
                }
                var family = group.Where(e => e.Item2.Equals("_44.png", StringComparison.OrdinalIgnoreCase)
                    || e.Item2.StartsWith("_44.targetsize-", StringComparison.OrdinalIgnoreCase)).ToList();
                bool hasBase44 = family.Any(e => e.Item2.Equals("_44.png", StringComparison.OrdinalIgnoreCase));
                if (hasBase44)
                {
                    var parts = new List<string>();
                    foreach (var e in family.OrderBy(x => x.Item2, StringComparer.OrdinalIgnoreCase))
                        parts.Add(e.Item2 + "|" + HashFile(e.Item3));
                    string famKey = string.Join(";", parts);
                    string canon;
                    if (familyCanon.TryGetValue(famKey, out canon))
                    {
                        foreach (var e in family)
                        {
                            long len = 0;
                            try { len = new FileInfo(e.Item3).Length; } catch { }
                            if (!DeleteAsset(e.Item3)) continue;
                            removed++;
                            freed += len;
                        }
                    }
                    else
                    {
                        canon = "B" + id + "_44.png";
                        familyCanon[famKey] = canon;
                    }
                    one["_44.png"] = canon;
                }
                foreach (string suffix in singleSuffixes)
                {
                    var e = group.FirstOrDefault(x => x.Item2.Equals(suffix, StringComparison.OrdinalIgnoreCase));
                    if (e == null) continue;
                    string key = suffix + "|" + HashFile(e.Item3);
                    string canon;
                    if (baseCanon.TryGetValue(key, out canon))
                    {
                        long len = 0;
                        try { len = new FileInfo(e.Item3).Length; } catch { }
                        if (DeleteAsset(e.Item3))
                        {
                            removed++;
                            freed += len;
                        }
                    }
                    else
                    {
                        canon = Path.GetFileName(e.Item3);
                        baseCanon[key] = canon;
                    }
                    one[suffix] = canon;
                }
            }
            if (removed > 0)
                Log.Add("图片去重：合并 " + removed + " 个重复文件，少占 " + (freed / 1024) + " KB");
            return map;
        }
        private static string LogoAsset(Dictionary<int, Dictionary<string, string>> logoMap,
                                        int id, string suffix)
        {
            string file;
            if (logoMap != null && logoMap.TryGetValue(id, out var one)
                && one.TryGetValue(suffix, out file) && !string.IsNullOrEmpty(file))
                return "Assets\\" + file;
            return "Assets\\B" + id + suffix;
        }
        public static System.Action<int> PackingTile;
        public static System.Action<int> VerifyingTile;
        private static bool BuildSmallPacks(StudioConfig cfg, out string error)
        {
            error = null;
            try { LastBuiltTiles.Clear(); } catch { }
            if (cfg == null || cfg.Tiles == null || cfg.Tiles.Count == 0)
            { error = "还没有磁贴，先在磁贴管理里新建一块。"; return false; }
            Directory.CreateDirectory(StudioStore.DataDir);
            Directory.CreateDirectory(PackageDir);
            ExtractResources();
            Log.Add("资源已释放");
            string stageRoot = PrepareStage(Path.Combine(StudioStore.DataDir, ".smallpack_stage"));
            try
            {
                TryCopyCert(stageRoot);
                EnsureLocalCert(stageRoot);
                byte[] tileExeBytes = ReadResource("Studio.Res.Tile.exe");
                var phBytes = new System.Collections.Generic.Dictionary<string, byte[]>();
                phBytes["44"] = TransparentPngBytes(44, 44);
                phBytes["71"] = TransparentPngBytes(71, 71);
                phBytes["150"] = TransparentPngBytes(150, 150);
                phBytes["310"] = TransparentPngBytes(310, 310);
                phBytes["wide"] = TransparentPngBytes(310, 150);
                string certPfx = Path.Combine(stageRoot, "cert.pfx");
                string certCer = Path.Combine(stageRoot, "cert.cer");
                var failures = new System.Collections.Generic.List<string>();
                int rebuilt = 0, kept = 0;
                foreach (var t in cfg.Tiles)
                {
                    int id = t.Id;
                    string sig = TilePackSig(t, tileExeBytes);
                    string tileDir = Path.Combine(PackageDir, "T" + id);
                    string msixPath = Path.Combine(tileDir, TilePackageName(id) + ".msix");
                    string sigFile = Path.Combine(tileDir, ".sig");
                    bool upToDate = false;
                    try
                    {
                        if (File.Exists(msixPath) && File.Exists(sigFile)
                            && string.Equals(File.ReadAllText(sigFile).Trim(), sig, StringComparison.OrdinalIgnoreCase))
                            upToDate = true;
                    }
                    catch { }
                    if (upToDate && File.Exists(msixPath))
                    {
                        kept++;
                        continue;
                    }
                    try
                    {
                        string work = Path.Combine(stageRoot, "T" + id);
                        Directory.CreateDirectory(work);
                        string assets = Path.Combine(work, "Assets");
                        string tilesDir = Path.Combine(work, "Tiles");
                        string td = Path.Combine(tilesDir, "T" + id);
                        Directory.CreateDirectory(assets);
                        Directory.CreateDirectory(td);
                        foreach (string k in new[] { "44", "71", "150", "310", "wide" })
                            WriteResource(phBytes[k], Path.Combine(assets, "B" + id + "_" + k + ".png"));
                        WriteResource(tileExeBytes, Path.Combine(td, "Tile.exe"));
                        string cfgText = LaunchCfg(t);
                        string cfgErr;
                        if (!FileIo.WriteAtomic(Path.Combine(td, "launch.cfg"), cfgText, null, out cfgErr))
                            throw new IOException("launch.cfg 写入失败：" + cfgErr);
                        if (!File.Exists(Path.Combine(td, "launch.cfg")))
                            throw new IOException("launch.cfg 没有生成");
                        string se;
                        StaticTiles.WriteForTile(id, t, out se, assets, false);
                        if (!File.Exists(Path.Combine(td, "Tile.exe")) || !File.Exists(Path.Combine(td, "launch.cfg")))
                            throw new Exception("启动文件没写全");
                        var logoMapOne = new System.Collections.Generic.Dictionary<int, System.Collections.Generic.Dictionary<string, string>>();
                        var one = new System.Collections.Generic.Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                        foreach (string suf in new[] { "_44.png", "_71.png", "_150.png", "_310.png", "_wide.png" })
                            one[suf] = "B" + id + suf;
                        logoMapOne[id] = one;
                        WriteResource(TransparentPngBytes(50, 50), Path.Combine(assets, "StoreLogo.png"));
                        string manifest = BuildManifestTile(t, logoMapOne);
                        try { string _mv = System.Text.RegularExpressions.Regex.Match(manifest, "Version=\"([0-9.]+)\"").Groups[1].Value; if (!string.IsNullOrEmpty(_mv)) File.WriteAllText(TileVersionFile(id), _mv); } catch { }
                        File.WriteAllText(Path.Combine(work, "AppxManifest.xml"), manifest, new UTF8Encoding(false));
                        string packDir = Path.Combine(work, "pack");
                        Directory.CreateDirectory(Path.Combine(packDir, "Assets"));
                        Directory.CreateDirectory(Path.Combine(packDir, "Tiles", "T" + id));
                        foreach (string f in Directory.GetFiles(assets))
                            File.Copy(f, Path.Combine(packDir, "Assets", Path.GetFileName(f)), true);
                        foreach (string f in Directory.GetFiles(td))
                            File.Copy(f, Path.Combine(packDir, "Tiles", "T" + id, Path.GetFileName(f)), true);
                        File.Copy(Path.Combine(work, "AppxManifest.xml"), Path.Combine(packDir, "AppxManifest.xml"), true);
                        BuildPriForTile(packDir, work, TilePackageName(id));
                        string stageMsix = Path.Combine(work, TilePackageName(id) + ".msix");
                        RunTool(Path.Combine(SdkDir, "makeappx.exe"),
                            "pack /o /d \"" + packDir + "\" /p \"" + stageMsix + "\" /nv");
                        RunTool(Path.Combine(SdkDir, "signtool.exe"),
                            "sign /fd SHA256 /f \"" + certPfx + "\" /p " + CertPassword + " \"" + stageMsix + "\"");
                        if (!File.Exists(stageMsix)) throw new Exception("没有生成小包");
                        Directory.CreateDirectory(tileDir);
                        File.Copy(Path.Combine(work, "AppxManifest.xml"), Path.Combine(tileDir, "AppxManifest.xml"), true);
                        File.Copy(stageMsix, msixPath, true);
                        File.Copy(certCer, Path.Combine(tileDir, "cert.cer"), true);
                        File.WriteAllText(sigFile, sig ?? "", new UTF8Encoding(false));
                        File.WriteAllText(Path.Combine(tileDir, "install.ps1"),
                            InstallPs1For(TilePackageName(id), TilePackageName(id) + ".msix"), new UTF8Encoding(true));
                        rebuilt++;
                        try { if (!LastBuiltTiles.Contains(id)) LastBuiltTiles.Add(id); } catch { }
                    }
                    catch (Exception ex) { failures.Add("T" + id + "：" + ex.GetType().Name + " " + ex.Message); }
                }
                Log.Add("小包：重打 " + rebuilt + " 块，未改跳过 " + kept + " 块，证书共用一张");
                try { App.WriteAlways("[pack] 打包汇总：重打 " + rebuilt + " 块，未改跳过 " + kept + " 块"); } catch { }
                if (File.Exists(certCer)) File.Copy(certCer, Path.Combine(PackageDir, "cert.cer"), true);
                if (File.Exists(certPfx)) File.Copy(certPfx, Path.Combine(PackageDir, "cert.pfx"), true);
                foreach (var t in cfg.Tiles)
                {
                    string s = Path.Combine(PackageDir, "T" + t.Id, "install.ps1");
                    if (!File.Exists(s))
                        File.WriteAllText(s, InstallPs1For(TilePackageName(t.Id), TilePackageName(t.Id) + ".msix"), new UTF8Encoding(true));
                    string c1 = Path.Combine(PackageDir, "T" + t.Id, "cert.cer");
                    if (!File.Exists(c1) && File.Exists(certCer)) File.Copy(certCer, c1, true);
                }
                if (failures.Count > 0)
                {
                    error = "小包生成失败：" + string.Join("；", failures.ToArray());
                    Log.Add("FAIL " + error);
                    return false;
                }
                return true;
            }
            finally { try { DeleteDir(stageRoot); } catch { } }
        }
        private static void BuildPriForTile(string packDir, string stageDir, string pkgName)
        {
            try
            {
                string cf = Path.Combine(stageDir, "priconfig.xml");
                File.WriteAllText(cf, PriConfig(), new UTF8Encoding(false));
                string pri = Path.Combine(packDir, "resources.pri");
                RunTool(Path.Combine(SdkDir, "makepri.exe"),
                    "new /pr \"" + packDir + "\" /cf \"" + cf + "\" /of \"" + pri + "\" /in " + pkgName + " /o");
                if (!File.Exists(pri)) throw new Exception("makepri 没有输出 resources.pri");
                File.Copy(pri, Path.Combine(stageDir, "resources.pri"), true);
            }
            catch (Exception ex)
            {
                Log.Add("resources.pri 生成失败，图标会退回带背板：" + ex.Message);
            }
        }
        private static void AppendShowNameOnTiles(StringBuilder sb, TileEntry t)
        {
            bool showName = t.ShowTileName;
            if (!showName) return;
            sb.AppendLine("          <uap:ShowNameOnTiles>");
            sb.AppendLine("            <uap:ShowOn Tile=\"square150x150Logo\" />");
            sb.AppendLine("            <uap:ShowOn Tile=\"wide310x150Logo\" />");
            sb.AppendLine("            <uap:ShowOn Tile=\"square310x310Logo\" />");
            sb.AppendLine("          </uap:ShowNameOnTiles>");
        }
        private static string BuildManifestTile(TileEntry t, Dictionary<int, Dictionary<string, string>> logoMap)
        {
            string pkgName = TilePackageName(t.Id);
            string version = NextVersionForTile(t.Id);
            var sb = new StringBuilder();
            sb.AppendLine("<?xml version=\"1.0\" encoding=\"utf-8\"?>");
            sb.AppendLine("<Package");
            sb.AppendLine("  xmlns=\"http://schemas.microsoft.com/appx/manifest/foundation/windows10\"");
            sb.AppendLine("  xmlns:uap=\"http://schemas.microsoft.com/appx/manifest/uap/windows10\"");
            sb.AppendLine("  xmlns:uap10=\"http://schemas.microsoft.com/appx/manifest/uap/windows10/10\"");
            sb.AppendLine("  xmlns:rescap=\"http://schemas.microsoft.com/appx/manifest/foundation/windows10/restrictedcapabilities\"");
            sb.AppendLine("  IgnorableNamespaces=\"uap uap10 rescap\">");
            sb.AppendLine();
            sb.AppendLine("  <Identity Name=\"" + pkgName + "\" Publisher=\"" + Publisher
                + "\" Version=\"" + version + "\" ProcessorArchitecture=\"neutral\" />");
            sb.AppendLine();
            sb.AppendLine("  <Properties>");
            sb.AppendLine("    <DisplayName>TTTTile Studio 磁贴</DisplayName>");
            sb.AppendLine("    <PublisherDisplayName>TTTTile Studio</PublisherDisplayName>");
            sb.AppendLine("    <Logo>Assets\\StoreLogo.png</Logo>");
            sb.AppendLine("  </Properties>");
            sb.AppendLine();
            sb.AppendLine("  <Resources>");
            sb.AppendLine("    <Resource Language=\"zh-CN\" />");
            sb.AppendLine("  </Resources>");
            sb.AppendLine();
            sb.AppendLine("  <Dependencies>");
            sb.AppendLine("    <TargetDeviceFamily Name=\"Windows.Desktop\" MinVersion=\"10.0.17763.0\" MaxVersionTested=\"10.0.26100.0\" />");
            sb.AppendLine("  </Dependencies>");
            sb.AppendLine();
            sb.AppendLine("  <Capabilities>");
            sb.AppendLine("    <rescap:Capability Name=\"runFullTrust\" />");
            sb.AppendLine("    <rescap:Capability Name=\"unvirtualizedResources\" />");
            sb.AppendLine("  </Capabilities>");
            sb.AppendLine();
            sb.AppendLine("  <Applications>");
            string n = System.Security.SecurityElement.Escape(TileName(t));
            string id = t.Id.ToString();
            sb.AppendLine("    <Application Id=\"Tile" + id + "\" Executable=\"Tiles\\T" + id + "\\Tile.exe\" EntryPoint=\"Windows.FullTrustApplication\">");
            sb.AppendLine("      <uap:VisualElements");
            sb.AppendLine("        DisplayName=\"" + n + "\"");
            sb.AppendLine("        Description=\"由 TTTTile Studio 生成的磁贴\"");
            sb.AppendLine("        BackgroundColor=\"transparent\"");
            sb.AppendLine("        Square150x150Logo=\"" + LogoAsset(logoMap, t.Id, "_150.png") + "\"");
            sb.AppendLine("        Square44x44Logo=\"" + LogoAsset(logoMap, t.Id, "_44.png") + "\">");
            sb.AppendLine("        <uap:DefaultTile");
            sb.AppendLine("          ShortName=\"" + n + "\"");
            sb.AppendLine("          Square71x71Logo=\"" + LogoAsset(logoMap, t.Id, "_71.png") + "\"");
            sb.AppendLine("          Wide310x150Logo=\"" + LogoAsset(logoMap, t.Id, "_wide.png") + "\"");
            sb.AppendLine("          Square310x310Logo=\"" + LogoAsset(logoMap, t.Id, "_310.png") + "\">");
            AppendShowNameOnTiles(sb, t);
            sb.AppendLine("        </uap:DefaultTile>");
            sb.AppendLine("      </uap:VisualElements>");
            sb.AppendLine("    </Application>");
            sb.AppendLine("  </Applications>");
            sb.AppendLine("</Package>");
            return sb.ToString();
        }
        private static string BuildManifest(StudioConfig cfg, Dictionary<int, Dictionary<string, string>> logoMap)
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
            sb.AppendLine("  </Properties>");
            sb.AppendLine();
            sb.AppendLine("  <Resources>");
            sb.AppendLine("    <Resource Language=\"zh-CN\" />");
            sb.AppendLine("  </Resources>");
            sb.AppendLine();
            sb.AppendLine("  <Dependencies>");
            sb.AppendLine("    <TargetDeviceFamily Name=\"Windows.Desktop\" MinVersion=\"10.0.17763.0\" MaxVersionTested=\"10.0.26100.0\" />");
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
                sb.AppendLine("    <Application Id=\"Tile" + id + "\" Executable=\"Tiles\\T" + id + "\\Tile.exe\" EntryPoint=\"Windows.FullTrustApplication\">");
                sb.AppendLine("      <uap:VisualElements");
                sb.AppendLine("        DisplayName=\"" + n + "\"");
                sb.AppendLine("        Description=\"由 TTTTile Studio 生成的磁贴\"");
                sb.AppendLine("        BackgroundColor=\"transparent\"");
                sb.AppendLine("        Square150x150Logo=\"" + LogoAsset(logoMap, t.Id, "_150.png") + "\"");
                sb.AppendLine("        Square44x44Logo=\"" + LogoAsset(logoMap, t.Id, "_44.png") + "\">");
                sb.AppendLine("        <uap:DefaultTile");
                sb.AppendLine("          ShortName=\"" + n + "\"");
                sb.AppendLine("          Square71x71Logo=\"" + LogoAsset(logoMap, t.Id, "_71.png") + "\"");
                sb.AppendLine("          Wide310x150Logo=\"" + LogoAsset(logoMap, t.Id, "_wide.png") + "\"");
                sb.AppendLine("          Square310x310Logo=\"" + LogoAsset(logoMap, t.Id, "_310.png") + "\">");
                AppendShowNameOnTiles(sb, t);
                sb.AppendLine("        </uap:DefaultTile>");
                sb.AppendLine("      </uap:VisualElements>");
                sb.AppendLine("    </Application>");
            }
            sb.AppendLine("  </Applications>");
            sb.AppendLine("</Package>");
            return sb.ToString();
        }
        private static string NextVersionForTile(int tileId)
        {
            string f = TileVersionFile(tileId);
            var floor = new int[4];
            var av = typeof(StudioPack).Assembly.GetName().Version;
            floor[0] = av != null ? av.Major : 1;
            floor[1] = av != null ? Math.Max(0, av.Minor) : 0;
            floor[2] = Math.Max(1, (int)(DateTime.UtcNow.Date - new DateTime(2025, 1, 1)).TotalDays);
            floor[3] = Math.Max(0, (int)(DateTime.UtcNow.TimeOfDay.TotalSeconds / 2));
            if (floor[2] > 65535) { floor[2] = 65535; }
            var cand = new int[4];
            bool hasFile = false;
            try
            {
                if (File.Exists(f))
                {
                    var parts = File.ReadAllText(f).Trim().Split('.');
                    if (parts.Length == 4)
                    {
                        hasFile = true;
                        for (int i = 0; i < 4; i++)
                            if (!int.TryParse(parts[i], out cand[i]) || cand[i] < 0 || cand[i] > 65535) hasFile = false;
                    }
                }
            }
            catch { hasFile = false; }
            if (hasFile)
            {
                cand[3]++;
                if (cand[3] > 65535) { cand[3] = 0; cand[2]++; }
                if (cand[2] > 65535) { cand[2] = 0; cand[1]++; }
                if (cand[1] > 65535) { cand[1] = 0; cand[0]++; }
                if (cand[0] > 65535) { cand[0] = 65535; cand[1] = 65535; cand[2] = 65535; cand[3] = 65535; }
            }
            try
            {
                var pm = new Windows.Management.Deployment.PackageManager();
                string want = TilePackageName(tileId);
                foreach (var p in pm.FindPackagesForUser(string.Empty))
                {
                    if (!string.Equals(p.Id.Name, want, StringComparison.OrdinalIgnoreCase)) continue;
                    var v = p.Id.Version;
                    int[] cur = { v.Major, v.Minor, v.Build, v.Revision };
                    if (CompareVer(cand, cur) <= 0) { Array.Copy(cur, cand, 4); cand[3]++; if (cand[3] > 65535) { cand[3] = 0; cand[2]++; } }
                }
            }
            catch { }
            if (!hasFile || CompareVer(cand, floor) < 0) Array.Copy(floor, cand, 4);
            string s = cand[0] + "." + cand[1] + "." + cand[2] + "." + cand[3];
            return s;
        }
        private static string NextVersion()
        {
            string f = Path.Combine(StudioStore.DataDir, "包版本.txt");
            var floor = new int[4];
            var av = typeof(StudioPack).Assembly.GetName().Version;
            floor[0] = av != null ? av.Major : 1;
            floor[1] = av != null ? Math.Max(0, av.Minor) : 0;
            floor[2] = Math.Max(1, (int)(DateTime.UtcNow.Date - new DateTime(2025, 1, 1)).TotalDays);
            floor[3] = Math.Max(0, (int)(DateTime.UtcNow.TimeOfDay.TotalSeconds / 2));
            if (floor[2] > 65535) { floor[2] = 65535; }
            var cand = new int[4];
            bool hasFile = false;
            try
            {
                if (File.Exists(f))
                {
                    var parts = File.ReadAllText(f).Trim().Split('.');
                    if (parts.Length == 4)
                    {
                        hasFile = true;
                        for (int i = 0; i < 4; i++)
                            if (!int.TryParse(parts[i], out cand[i]) || cand[i] < 0 || cand[i] > 65535) hasFile = false;
                    }
                }
            }
            catch { hasFile = false; }
            if (hasFile)
            {
                cand[3]++;
                if (cand[3] > 65535) { cand[3] = 0; cand[2]++; }
                if (cand[2] > 65535) { cand[2] = 0; cand[1]++; }
                if (cand[1] > 65535) { cand[1] = 0; cand[0]++; }
                if (cand[0] > 65535) { cand[0] = 65535; cand[1] = 65535; cand[2] = 65535; cand[3] = 65535; }
            }
            try
            {
                var pm = new Windows.Management.Deployment.PackageManager();
                foreach (var p in pm.FindPackagesForUser(string.Empty))
                {
                    if (p.Id.Name != PackageName) continue;
                    var v = p.Id.Version;
                    int[] cur = { v.Major, v.Minor, v.Build, v.Revision };
                    if (CompareVer(cand, cur) <= 0) { Array.Copy(cur, cand, 4); cand[3]++; if (cand[3] > 65535) { cand[3] = 0; cand[2]++; } }
                }
            }
            catch { }
            if (!hasFile || CompareVer(cand, floor) < 0) Array.Copy(floor, cand, 4);
            string s = cand[0] + "." + cand[1] + "." + cand[2] + "." + cand[3];
            return s;
        }
        private static int CompareVer(int[] a, int[] b)
        {
            for (int i = 0; i < 4; i++)
                if (a[i] != b[i]) return a[i] < b[i] ? -1 : 1;
            return 0;
        }
        private static string InstallPs1For(string pkgName, string msixFile)
        {
            return InstallPs1Template.Replace("__PKGNAME__", pkgName).Replace("__MSIX__", msixFile);
        }
        private static string InstallPs1Template
        {
            get { return "$ErrorActionPreference = 'Stop'\n$base = Split-Path -Parent $MyInvocation.MyCommand.Path\n$log = Join-Path $base 'install_result.txt'\n$null = New-Item -ItemType Directory -Force -Path $base | Out-Null\nSet-Content -Path $log -Value ('START ' + (Get-Date -Format 'HH:mm:ss')) -Encoding UTF8\nfunction W([string]$s) { Add-Content -Path $log -Value $s -Encoding UTF8 }\ntry {\n  $cer = New-Object System.Security.Cryptography.X509Certificates.X509Certificate2((Join-Path $base 'cert.cer'))\n  $need = $true\n  try {\n    $probe = New-Object System.Security.Cryptography.X509Certificates.X509Store('Root','LocalMachine')\n    $probe.Open('ReadOnly')\n    if ($probe.Certificates.Find('FindByThumbprint',$cer.Thumbprint,$false).Count -gt 0) { $need = $false }\n    $probe.Close()\n  } catch { }\n  $userOk = $false\n  try {\n    $ustore = New-Object System.Security.Cryptography.X509Certificates.X509Store('Root','CurrentUser')\n    $ustore.Open('ReadWrite')\n    $ustore.Add($cer)\n    $ustore.Close()\n    $userOk = $true\n    W 'CERT_USER_ADDED'\n  } catch { W ('CERT_USER_SKIP ' + $_.Exception.Message) }\n  $machineOk = $need\n  try {\n    $lstore = New-Object System.Security.Cryptography.X509Certificates.X509Store('Root','LocalMachine')\n    $lstore.Open('ReadWrite')\n    $lstore.Add($cer)\n    $lstore.Close()\n    $machineOk = $true\n    W 'CERT_MACHINE_ADDED'\n  } catch { W ('CERT_MACHINE_SKIP ' + $_.Exception.Message) }\n  if (-not $need) { W 'CERT_OK' }\n  # 两库都没装上就别硬装包了，免得只报不直观的证书错误查不到根源。\n  if (-not $userOk -and -not $machineOk) { throw '证书未装入受信任根：当前用户库和本机库都没装上，请先在程序设置-关于里安装证书（本机库需要管理员授权），再打包安装。' }\n\n  $name = '__PKGNAME__'\n  $msix = Join-Path $base '__MSIX__'\n\n  $done = $false\n  $lastErr = ''\n  try { Get-Process -Name 'Tile' -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue; Start-Sleep -Milliseconds 600 } catch { }\n  Add-AppxPackage -Path $msix\n  W 'UPDATED'\n\n  $p = @(Get-AppxPackage -Name $name)\n  if ($p.Count -eq 0) { throw '注册后没有找到包' }\n  W ('OK ' + $p[0].PackageFullName)\n  W ('FAMILY ' + $p[0].PackageFamilyName)\n} catch {\n  W ('ERROR=' + $_.Exception.Message)\n}\nW 'END'\n"; }
        }
        private static string InstallPs1()
        {
            return
@"$ErrorActionPreference = 'Stop'
$base = Split-Path -Parent $MyInvocation.MyCommand.Path
$log = Join-Path $base 'install_result.txt'
$null = New-Item -ItemType Directory -Force -Path $base | Out-Null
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
  $userOk = $false
  try {
    $ustore = New-Object System.Security.Cryptography.X509Certificates.X509Store('Root','CurrentUser')
    $ustore.Open('ReadWrite')
    $ustore.Add($cer)
    $ustore.Close()
    $userOk = $true
    W 'CERT_USER_ADDED'
  } catch { W ('CERT_USER_SKIP ' + $_.Exception.Message) }
  $machineOk = $need
  try {
    $lstore = New-Object System.Security.Cryptography.X509Certificates.X509Store('Root','LocalMachine')
    $lstore.Open('ReadWrite')
    $lstore.Add($cer)
    $lstore.Close()
    $machineOk = $true
    W 'CERT_MACHINE_ADDED'
  } catch { W ('CERT_MACHINE_SKIP ' + $_.Exception.Message) }
  if (-not $need) { W 'CERT_OK' }
  if (-not $userOk -and -not $machineOk) { throw '证书未装入受信任根，请先安装证书再打包。' }
  $name = 'TTTTileStudio.Wall'
  $msix = Join-Path $base 'TTTTileStudio.msix'
  $done = $false
  $lastErr = ''
  try { Get-Process -Name 'Tile' -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue; Start-Sleep -Milliseconds 600 } catch { }
  Add-AppxPackage -Path $msix
  W 'UPDATED'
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
