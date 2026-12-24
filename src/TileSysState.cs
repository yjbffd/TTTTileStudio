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
            Unknown
        }

        public static Sys Of(int tileId)
        {
            return Of(TilePusher.Aumid(StudioPack.PackageName, tileId));
        }

        public static Sys Of(string aumid)
        {
            try
            {
                var up = TileUpdateManager.CreateTileUpdaterForApplication(aumid);
                return up.Setting == NotificationSetting.Enabled ? Sys.Enabled : Sys.Disabled;
            }
            catch
            {
                return Sys.Unknown;
            }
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

        public static bool TryEnable(int tileId)
        {
            try
            {
                if (Of(tileId) == Sys.Enabled) return true;
                return SetSysTileFlag(tileId, true);
            }
            catch { return false; }
        }

        private static bool SetSysTileFlag(int tileId, bool on)
        {
            string db = DbPath;
            if (!File.Exists(db)) return false;

            string aumid = TilePusher.Aumid(StudioPack.PackageName, tileId).Replace("'", "''");
            string sql =
                "UPDATE HandlerSettings SET Value=" + (on ? "1" : "0") +
                " WHERE SettingKey='s:tile' AND HandlerId IN " +
                "(SELECT RecordId FROM NotificationHandler WHERE PrimaryId='" + aumid + "');";

            IntPtr dbHandle = IntPtr.Zero;
            try
            {
                if (Sqlite3.OpenV2(db, out dbHandle, 0x02) != 0) return false;

                Sqlite3.BusyTimeout(dbHandle, 400);
                return Sqlite3.Exec(dbHandle, sql) == 0;
            }
            finally
            {
                if (dbHandle != IntPtr.Zero) { try { Sqlite3.Close(dbHandle); } catch { } }
            }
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

            [DllImport(Dll, ExactSpelling = true, CallingConvention = CallingConvention.Cdecl)]
            private static extern int sqlite3_close(IntPtr db);

            private static byte[] Utf8Z(string s)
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
        }
    }
}
