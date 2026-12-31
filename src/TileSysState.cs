using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Windows.UI.Notifications;
namespace TTTTileStudio
{
    public static class TileSysState
    {
        public enum Sys
        {
            Enabled,
            Disabled,
            DisabledForUser,
            DisabledByPolicy,
            NoHandler,
            Unknown
        }
        public static bool IsOff(Sys s)
        {
            return s == Sys.Disabled || s == Sys.DisabledForUser || s == Sys.DisabledByPolicy;
        }
        public static string SysText(Sys s)
        {
            switch (s)
            {
                case Sys.Enabled: return "系统动态磁贴已开启";
                case Sys.Disabled: return "这块磁贴的动态磁贴被系统单独关掉了";
                case Sys.DisabledForUser: return "系统通知设置对当前用户关闭了通知，程序不会改动这项设置";
                case Sys.DisabledByPolicy: return "被系统策略或应用清单禁止显示动态磁贴";
                case Sys.NoHandler: return "系统里还没有这块磁贴对应的通知项，请生成并安装容器包";
                default: return "读不到系统动态磁贴开关状态";
            }
        }
        public static Sys Of(int tileId)
        {
            try
            {
                Sys db = OfFromDb(tileId);
                if (db != Sys.Unknown) return db;
            }
            catch { }
            return Of(TilePusher.Aumid(StudioPack.PackageName, tileId));
        }
        public static Sys Of(string aumid)
        {
            try
            {
                var up = TileUpdateManager.CreateTileUpdaterForApplication(aumid);
                switch (up.Setting)
                {
                    case NotificationSetting.Enabled: return Sys.Enabled;
                    case NotificationSetting.DisabledForApplication: return Sys.Disabled;
                    case NotificationSetting.DisabledForUser: return Sys.DisabledForUser;
                    case NotificationSetting.DisabledByGroupPolicy: return Sys.DisabledByPolicy;
                    case NotificationSetting.DisabledByManifest: return Sys.DisabledByPolicy;
                    default: return Sys.Unknown;
                }
            }
            catch (Exception ex)
            {
                int hr = 0;
                try { hr = System.Runtime.InteropServices.Marshal.GetHRForException(ex); } catch { }
                if (hr == unchecked((int)0x803E0105) || hr == unchecked((int)0x80070490))
                    return Sys.NoHandler;
                return Sys.Unknown;
            }
        }
        private static Sys OfFromDb(int tileId)
        {
            string db = DbPath;
            if (!File.Exists(db)) return Sys.Unknown;
            string aumid = TilePusher.Aumid(StudioPack.PackageName, tileId).Replace("'", "''");
            string sql = "SELECT hs.Value FROM HandlerSettings hs JOIN NotificationHandler nh ON hs.HandlerId=nh.RecordId WHERE hs.SettingKey='s:tile' AND nh.PrimaryId='" + aumid + "';";
            for (int attempt = 0; attempt < 3; attempt++)
            {
                IntPtr dbHandle = IntPtr.Zero;
                try
                {
                    if (Sqlite3.OpenV2(db, out dbHandle, 0x01) != 0)
                    {
                        System.Threading.Thread.Sleep(120 * (attempt + 1));
                        continue;
                    }
                    Sqlite3.BusyTimeout(dbHandle, 600);
                    string[] holder = new string[1];
                    Sqlite3.ExecCb callback = delegate (IntPtr a, int cols, IntPtr[] argv, IntPtr[] names)
                    {
                        try { if (cols >= 1 && argv != null && argv.Length > 0 && argv[0] != IntPtr.Zero) holder[0] = Marshal.PtrToStringUTF8(argv[0]); } catch { }
                        return 0;
                    };
                    int rc = Sqlite3.ExecCb2(dbHandle, Sqlite3.Utf8Z(sql), callback, IntPtr.Zero, out IntPtr errMsg);
                    if (rc != 0)
                    {
                        System.Threading.Thread.Sleep(120 * (attempt + 1));
                        continue;
                    }
                    if (holder[0] == null) return Sys.NoHandler;
                    int v;
                    if (!int.TryParse(holder[0].Trim(), out v)) return Sys.Unknown;
                    return v != 0 ? Sys.Enabled : Sys.Disabled;
                }
                catch { return Sys.Unknown; }
                finally
                {
                    if (dbHandle != IntPtr.Zero) { try { Sqlite3.Close(dbHandle); } catch { } }
                }
            }
            return Sys.Unknown;
        }
        private static string DbPath
        {
            get
            {
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    @"Microsoft\Windows\Notifications\wpndatabase.db");
            }
        }
        private static readonly object _lock = new object();
        public static bool TryEnable(int tileId)
        {
            return TryEnable(tileId, out _);
        }
        public static bool TryEnable(int tileId, out string reason)
        {
            lock (_lock) { return TryEnableCore(tileId, out reason); }
        }
        private static bool TryEnableCore(int tileId, out string reason)
        {
            reason = "";
            try
            {
                var before = Of(tileId);
                if (before == Sys.Enabled) return true;
                if (before != Sys.Disabled)
                {
                    reason = SysText(before);
                    return false;
                }
                int changed = SetSysTileFlag(tileId, true);
                if (changed < 0) { reason = "通知数据库打不开或被占用"; return false; }
                if (changed == 0) { reason = "通知数据库里没有找到这块磁贴的记录"; return false; }
                var after = before;
                for (int i = 0; i < 6; i++)
                {
                    System.Threading.Thread.Sleep(150);
                    after = Of(tileId);
                    if (after == Sys.Enabled) return true;
                }
                reason = "写入后系统状态仍为：" + SysText(after);
                return false;
            }
            catch (Exception ex) { reason = ex.Message; return false; }
        }
        public static bool TryDisable(int tileId, out string reason)
        {
            lock (_lock) { return TryDisableCore(tileId, out reason); }
        }
        private static bool TryDisableCore(int tileId, out string reason)
        {
            reason = "";
            try
            {
                var before = Of(tileId);
                if (before == Sys.Disabled) return true;
                if (before != Sys.Enabled)
                {
                    reason = SysText(before);
                    return false;
                }
                int changed = SetSysTileFlag(tileId, false);
                if (changed < 0) { reason = "通知数据库打不开或被占用"; return false; }
                if (changed == 0) { reason = "通知数据库里没有找到这块磁贴的记录"; return false; }
                var after = before;
                for (int i = 0; i < 6; i++)
                {
                    System.Threading.Thread.Sleep(150);
                    after = Of(tileId);
                    if (after == Sys.Disabled) return true;
                }
                reason = "写入后系统状态仍为：" + SysText(after);
                return false;
            }
            catch (Exception ex) { reason = ex.Message; return false; }
        }
        private static int SetSysTileFlag(int tileId, bool on)
        {
            string db = DbPath;
            if (!File.Exists(db)) return -1;
            string aumid = TilePusher.Aumid(StudioPack.PackageName, tileId).Replace("'", "''");
            string sql =
                "UPDATE HandlerSettings SET Value=" + (on ? "1" : "0") +
                " WHERE SettingKey='s:tile' AND HandlerId IN " +
                "(SELECT RecordId FROM NotificationHandler WHERE PrimaryId='" + aumid + "');";
            for (int attempt = 0; attempt < 5; attempt++)
            {
                IntPtr dbHandle = IntPtr.Zero;
                try
                {
                    if (Sqlite3.OpenV2(db, out dbHandle, 0x02) != 0)
                    {
                        System.Threading.Thread.Sleep(120 * (attempt + 1));
                        continue;
                    }
                    Sqlite3.BusyTimeout(dbHandle, 600);
                    if (Sqlite3.Exec(dbHandle, sql) != 0)
                    {
                        System.Threading.Thread.Sleep(120 * (attempt + 1));
                        continue;
                    }
                    return Sqlite3.Changes(dbHandle);
                }
                finally
                {
                    if (dbHandle != IntPtr.Zero) { try { Sqlite3.Close(dbHandle); } catch { } }
                }
            }
            return -1;
        }
        private static class Sqlite3
        {
            private const string Dll = "winsqlite3.dll";
            [DllImport(Dll, ExactSpelling = true, CallingConvention = CallingConvention.Cdecl)]
            private static extern int sqlite3_open_v2(byte[] filename, out IntPtr db, int flags, IntPtr vfs);
            [DllImport(Dll, ExactSpelling = true, CallingConvention = CallingConvention.Cdecl)]
            private static extern int sqlite3_busy_timeout(IntPtr db, int ms);
            [DllImport(Dll, ExactSpelling = true, CallingConvention = CallingConvention.Cdecl)]
            private static extern int sqlite3_exec(IntPtr db, byte[] sql, IntPtr callback, IntPtr arg, IntPtr errmsg);
            public delegate int ExecCb(IntPtr arg, int cols, IntPtr[] argv, IntPtr[] colNames);
            [DllImport(Dll, ExactSpelling = true, CallingConvention = CallingConvention.Cdecl, EntryPoint = "sqlite3_exec")]
            public static extern int ExecCb2(IntPtr db, byte[] sql, ExecCb callback, IntPtr arg, out IntPtr errmsg);
            [DllImport(Dll, ExactSpelling = true, CallingConvention = CallingConvention.Cdecl)]
            private static extern int sqlite3_close(IntPtr db);
            [DllImport(Dll, ExactSpelling = true, CallingConvention = CallingConvention.Cdecl)]
            private static extern int sqlite3_changes(IntPtr db);
            public static byte[] Utf8Z(string s)
            {
                var b = new byte[Encoding.UTF8.GetByteCount(s) + 1];
                Encoding.UTF8.GetBytes(s, 0, s.Length, b, 0);
                return b;
            }
            public static int OpenV2(string path, out IntPtr db, int flags)
            {
                return sqlite3_open_v2(Utf8Z(path), out db, flags, IntPtr.Zero);
            }
            public static int BusyTimeout(IntPtr db, int ms) { return sqlite3_busy_timeout(db, ms); }
            public static int Exec(IntPtr db, string sql)
            {
                return sqlite3_exec(db, Utf8Z(sql), IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
            }
            public static int Close(IntPtr db) { return sqlite3_close(db); }
            public static int Changes(IntPtr db) { return sqlite3_changes(db); }
        }
    }
}
