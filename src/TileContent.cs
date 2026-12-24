using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace TTTTileStudio
{
    public class TextLineDto
    {
        public string Style { get; set; } = "default";
        public string Text { get; set; } = "";
    }

    public class TileContent
    {
        public Dictionary<string, List<TextLineDto>> Lines { get; set; }
            = new Dictionary<string, List<TextLineDto>>();

        public string Xml { get; set; } = "";

        public string Align { get; set; } = "center";

        public Dictionary<string, string> Aligns { get; set; } = new Dictionary<string, string>();

        public string AlignOf(string key)
        {
            if (Aligns != null && !string.IsNullOrEmpty(key))
            {
                string v;
                if (Aligns.TryGetValue(key, out v) && (v == "left" || v == "center")) return v;
            }
            return Align == "left" ? "left" : "center";
        }

        public void SetAlign(string key, string value)
        {
            if (string.IsNullOrEmpty(key)) return;
            if (Aligns == null) Aligns = new Dictionary<string, string>();
            Aligns[key] = value == "left" ? "left" : "center";
        }

        public bool XmlDirty { get; set; }

        public bool Pushed { get; set; }

        public string PushedAt { get; set; } = "";

        public List<TextLineDto> LinesOf(string key)
        {
            if (Lines == null) Lines = new Dictionary<string, List<TextLineDto>>();
            List<TextLineDto> list;
            if (!Lines.TryGetValue(key, out list) || list == null)
            {
                list = new List<TextLineDto>();
                Lines[key] = list;
            }
            return list;
        }
    }

    public static class TileContentStore
    {
        private static readonly JsonSerializerOptions Opt = new JsonSerializerOptions
        {
            WriteIndented = true,
            Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        };

        public static string Dir
        {
            get
            {
                string d = Path.Combine(StudioStore.DataDir, "tile-content");
                Directory.CreateDirectory(d);
                return d;
            }
        }

        private static string PathOf(int tileId)
        {
            string uid = "";
            try
            {
                var t = StudioStore.Load().Find(tileId);
                if (t != null) uid = t.Uid;
            }
            catch { }
            if (string.IsNullOrEmpty(uid)) uid = "T" + tileId;
            return Path.Combine(Dir, uid + ".json");
        }

        public static TileContent Load(int tileId)
        {
            try
            {
                string p = PathOf(tileId);
                if (File.Exists(p))
                    return JsonSerializer.Deserialize<TileContent>(File.ReadAllText(p), Opt)
                           ?? new TileContent();
            }
            catch { }
            return new TileContent();
        }

        public static void Save(int tileId, TileContent c)
        {
            if (c == null) return;
            try
            {
                string p = PathOf(tileId);
                string tmp = p + ".tmp";
                File.WriteAllText(tmp, JsonSerializer.Serialize(c, Opt));
                File.Move(tmp, p, true);
            }
            catch { }
        }

        public static bool IsPushed(int tileId)
        {
            return Load(tileId).Pushed;
        }

        public static void RemoveForUid(string uid)
        {
            if (string.IsNullOrEmpty(uid)) return;
            try
            {
                string p = Path.Combine(Dir, uid + ".json");
                if (File.Exists(p)) File.Delete(p);
            }
            catch { }
        }

        public static void MarkPushed(int tileId, TileContent c)
        {
            if (c != null) { c.Pushed = true; c.PushedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"); }
            Save(tileId, c);
            SetDynamicFlag(tileId, true);
        }

        public static void MarkCleared(int tileId)
        {
            var c = Load(tileId);
            c.Pushed = false;
            c.PushedAt = "";
            Save(tileId, c);
            SetDynamicFlag(tileId, false);
        }

        public static void SetDynamicFlag(int tileId, bool on)
        {
            try
            {
                var s = SlideEngine.Load();
                if (s.TileDynamic == null) s.TileDynamic = new Dictionary<string, bool>();
                if (s.TilePlay == null) s.TilePlay = new Dictionary<string, bool>();
                s.TileDynamic["T" + tileId] = on;
                s.TilePlay["T" + tileId] = on;
                SlideEngine.Save(s);
            }
            catch { }
        }

        public static bool ReconcileDynamic()
        {
            bool changed = false;
            try
            {
                var s = SlideEngine.Load();
                if (s.TileDynamic == null) s.TileDynamic = new Dictionary<string, bool>();
                if (s.TilePlay == null) s.TilePlay = new Dictionary<string, bool>();
                foreach (var t in StudioStore.Load().Tiles)
                {
                    string key = "T" + t.Id;
                    if (!s.TileDynamic.ContainsKey(key))
                    {
                        s.TileDynamic[key] = s.TilePlay.TryGetValue(key, out bool old) ? old : Load(t.Id).Pushed;
                        changed = true;
                    }
                    if (!s.TilePlay.ContainsKey(key) || s.TilePlay[key] != s.TileDynamic[key])
                    {
                        s.TilePlay[key] = s.TileDynamic[key];
                        changed = true;
                    }
                }
                if (changed) SlideEngine.Save(s);
            }
            catch { }
            return changed;
        }
    }
}
