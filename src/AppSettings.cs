using System;
using System.IO;
using System.Text.Json;
namespace TTTTileStudio
{
    public class AppSettings
    {
        public bool DebugLog { get; set; } = false;
        public string LogLevel { get; set; } = "";
        public string Theme { get; set; } = "system";
        public bool CopyShortcutToApp { get; set; } = false;
        public bool KeepRunning { get; set; } = false;
        public bool AutoStartSlides { get; set; } = true;
        public bool EngineKeepAlive { get; set; } = false;
        public string CloseAction { get; set; } = "ask";
        public bool HideMigrateBanner { get; set; } = false;
        public bool SyncIconRatio { get; set; } = true;
        public string TileSort { get; set; } = "time";
        public bool TilesSyncIconRatio { get; set; } = false;
        public bool SkipCropAlways { get; set; } = false;
        public string AppName { get; set; } = "";
        public string AppIconPath { get; set; } = "";
        public string TrayIconPath { get; set; } = "";
        public bool SidebarOriginalIcon { get; set; } = true;
        public bool OriginalIconDefaulted { get; set; } = false;
        public int HomeLastTileId { get; set; } = 0;
        public string HomeLastSize { get; set; } = "";
        public bool HomeLastStatic { get; set; } = false;
        public bool HomeMemoryUsed { get; set; } = false;
        public string HomeLastPage { get; set; } = "";
        public bool CertPromptDismissed { get; set; } = false;
    }
    public static class SettingsStore
    {
        private static string Path_
        {
            get { return System.IO.Path.Combine(StudioStore.DataDir, "settings.json"); }
        }
        private static readonly JsonSerializerOptions Opt = new JsonSerializerOptions
        {
            WriteIndented = true,
            Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        };
        public const string DefaultAppName = "TTTTile Studio";
        public static string EffectiveLogLevel(AppSettings s)
        {
            string l = s == null ? "" : (s.LogLevel ?? "").Trim().ToLowerInvariant();
            if (l == "off" || l == "error" || l == "basic" || l == "debug") return l;
            return s != null && s.DebugLog ? "debug" : "off";
        }
        public static string DisplayAppName()
        {
            try
            {
                string n = (Load().AppName ?? "").Trim();
                return n.Length > 0 ? n : DefaultAppName;
            }
            catch { return DefaultAppName; }
        }
        private static readonly object _lock = new object();
        public static AppSettings Load()
        {
            lock (_lock)
            {
                try
                {
                    if (File.Exists(Path_))
                    {
                        var c = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(Path_), Opt);
                        if (c != null) return c;
                    }
                }
                catch { }
                try
                {
                    string bak = Path_ + ".bak";
                    if (File.Exists(bak))
                    {
                        var c2 = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(bak), Opt);
                        if (c2 != null) return c2;
                    }
                }
                catch { }
                return new AppSettings();
            }
        }
        public static bool Save(AppSettings s)
        {
            if (s == null) return false;
            lock (_lock)
            {
                try
                {
                    string err;
                    return FileIo.WriteAtomic(Path_, JsonSerializer.Serialize(s, Opt), Path_ + ".bak", out err);
                }
                catch { return false; }
            }
        }
    }
}
