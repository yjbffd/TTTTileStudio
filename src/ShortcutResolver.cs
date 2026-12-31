using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
namespace TTTTileStudio
{
    public static class ShortcutResolver
    {
        [ComImport, Guid("00021401-0000-0000-C000-000000000046")]
        private class CShellLink { }
        [ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown),
         Guid("000214F9-0000-0000-C000-000000000046")]
        private interface IShellLinkW
        {
            void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszFile, int cch,
                IntPtr pfd, uint fFlags);
            void GetIDList(out IntPtr ppidl);
            void SetIDList(IntPtr pidl);
            void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszName, int cch);
            void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string pszName);
            void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszDir, int cch);
            void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string pszDir);
            void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszArgs, int cch);
            void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string pszArgs);
            void GetHotkey(out short pwHotkey);
            void SetHotkey(short wHotkey);
            void GetShowCmd(out int piShowCmd);
            void SetShowCmd(int iShowCmd);
            void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszIconPath,
                int cch, out int piIcon);
            void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string pszPath, int iIcon);
            void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string pszPathRel, uint dwReserved);
            void Resolve(IntPtr hwnd, uint fFlags);
            void SetPath([MarshalAs(UnmanagedType.LPWStr)] string pszFile);
        }
        [ComImport, Guid("0000010B-0000-0000-C000-000000000046"),
         InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IPersistFile
        {
            void GetClassID(out Guid pClassID);
            [PreserveSig] int IsDirty();
            void Load([MarshalAs(UnmanagedType.LPWStr)] string pszFileName, uint dwMode);
            void Save([MarshalAs(UnmanagedType.LPWStr)] string pszFileName, bool fRemember);
            void SaveCompleted([MarshalAs(UnmanagedType.LPWStr)] string pszFileName);
            void GetCurFile([MarshalAs(UnmanagedType.LPWStr)] out string ppszFileName);
        }
        public static string ResolveTarget(string lnkPath)
        {
            string args, workDir;
            return Resolve(lnkPath, out args, out workDir);
        }
        public static string Resolve(string lnkPath, out string args, out string workDir)
        {
            args = "";
            workDir = "";
            IShellLinkW sl = null;
            IPersistFile pf = null;
            try
            {
                sl = (IShellLinkW)new CShellLink();
                pf = (IPersistFile)sl;
                pf.Load(lnkPath, 0);
                var sb = new StringBuilder(2048);
                sl.GetPath(sb, sb.Capacity, IntPtr.Zero, 0);
                var ab = new StringBuilder(4096);
                sl.GetArguments(ab, ab.Capacity);
                var wb = new StringBuilder(2048);
                sl.GetWorkingDirectory(wb, wb.Capacity);
                args = ab.ToString().Trim();
                workDir = wb.ToString().Trim();
                return sb.ToString();
            }
            catch { return ""; }
            finally
            {
                if (pf != null) { try { Marshal.ReleaseComObject(pf); } catch { } pf = null; }
                if (sl != null) { try { Marshal.ReleaseComObject(sl); } catch { } sl = null; }
            }
        }
        public static string CopyToApp(string lnkPath)
        {
            try
            {
                string dir = Path.Combine(StudioStore.DataDir, "shortcuts");
                Directory.CreateDirectory(dir);
                string name = Path.GetFileName(lnkPath);
                string dest = Path.Combine(dir, name);
                if (File.Exists(dest))
                {
                    byte[] srcBytes = File.ReadAllBytes(lnkPath);
                    byte[] dstBytes = File.ReadAllBytes(dest);
                    bool same = srcBytes.Length == dstBytes.Length;
                    if (same)
                        for (int i = 0; i < srcBytes.Length; i++)
                            if (srcBytes[i] != dstBytes[i]) { same = false; break; }
                    if (!same)
                        dest = Path.Combine(dir,
                            Path.GetFileNameWithoutExtension(name) + "_" +
                            DateTime.Now.ToString("yyyyMMdd_HHmmss") + "_" + Guid.NewGuid().ToString("N").Substring(0, 6) + ".lnk");
                }
                File.Copy(lnkPath, dest, true);
                return dest;
            }
            catch { return lnkPath; }
        }
        public static string Process(string path)
        {
            string args, workDir;
            return Process(path, out args, out workDir);
        }
        public static string Process(string path, out string args, out string workDir)
        {
            args = "";
            workDir = "";
            if (string.IsNullOrEmpty(path)) return path;
            if (path.EndsWith(".url", StringComparison.OrdinalIgnoreCase))
            {
                string url = ResolveUrlFile(path);
                return string.IsNullOrEmpty(url) ? path : url;
            }
            if (path.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase))
            {
                var st = SettingsStore.Load();
                if (st.CopyShortcutToApp) return CopyToApp(path);
                string target = Resolve(path, out args, out workDir);
                if (string.IsNullOrEmpty(target)) { args = ""; workDir = ""; return path; }
                return target;
            }
            return path;
        }
        private static string ResolveUrlFile(string path)
        {
            try
            {
                foreach (string line in File.ReadAllLines(path))
                {
                    string s = line.Trim();
                    if (s.StartsWith("URL=", StringComparison.OrdinalIgnoreCase))
                    {
                        string url = s.Substring(4).Trim();
                        if (url.Length > 0) return url;
                    }
                }
            }
            catch { }
            return "";
        }
    }
}
