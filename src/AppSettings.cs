using System;
using System.IO;
using System.Text.Json;

namespace TTTTileStudio
{
    public class AppSettings
    {
        public bool DebugLog { get; set; } = false;

        public string Theme { get; set; } = "system";

        public string LogDir { get; set; } = "";

        public bool CopyShortcutToApp { get; set; } = false;

        public bool KeepRunning { get; set; } = false;

        public bool AutoStartSlides { get; set; } = true;

        public bool EngineKeepAlive { get; set; } = false;

        public string CloseAction { get; set; } = "ask";

        public bool HideMigrateBanner { get; set; } = false;

        public bool SyncIconRatio { get; set; } = false;

        public bool SkipCropAlways { get; set; } = false;

        public string AppName { get; set; } = "";

        public string AppIconPath { get; set; } = "";

        public string TrayIconPath { get; set; } = "";

        public bool SidebarOriginalIcon { get; set; } = true;

        public bool OriginalIconDefaulted { get; set; } = false;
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

        public static string DisplayAppName()
        {
            try
            {
                string n = (Load().AppName ?? "").Trim();
                return n.Length > 0 ? n : DefaultAppName;
            }
            catch { return DefaultAppName; }
        }

        public static AppSettings Load()
        {
            try
            {
                if (File.Exists(Path_))
                    return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(Path_), Opt)
                           ?? new AppSettings();
            }
            catch { }
            return new AppSettings();
        }

        public static void Save(AppSettings s)
        {
            try
            {
                string tmp = Path_ + ".tmp";
                File.WriteAllText(tmp, JsonSerializer.Serialize(s, Opt));
                if (File.Exists(Path_)) File.Delete(Path_);
                File.Move(tmp, Path_);
            }
            catch { }
        }
    }
}
