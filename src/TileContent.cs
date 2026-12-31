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
        public static bool LastLoadFailed { get; private set; }
        public static string LastError { get; private set; } = "";
        public static TileContent Load(int tileId)
        {
            LastLoadFailed = false;
            LastError = "";
            try
            {
                string p = PathOf(tileId);
                if (File.Exists(p))
                {
                    try
                    {
                        var c = JsonSerializer.Deserialize<TileContent>(File.ReadAllText(p), Opt);
                        if (c != null) return c;
                        LastLoadFailed = true;
                        LastError = "内容为空";
                    }
                    catch (Exception ex)
                    {
                        LastLoadFailed = true;
                        LastError = ex.Message;
                    }
                }
            }
            catch (Exception ex)
            {
                LastLoadFailed = true;
                LastError = ex.Message;
            }
            return new TileContent();
        }
        public static bool Save(int tileId, TileContent c)
        {
            if (c == null) return false;
            try
            {
                string p = PathOf(tileId);
                string err;
                return FileIo.WriteAtomic(p, JsonSerializer.Serialize(c, Opt), p + ".bak", out err);
            }
            catch { return false; }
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
                if (File.Exists(p + ".bak")) File.Delete(p + ".bak");
            }
            catch { }
        }
        public static void MarkPushed(int tileId, TileContent c)
        {
            if (c != null) { c.Pushed = true; c.PushedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"); }
            if (!Save(tileId, c)) return;
        }
        public static void MarkCleared(int tileId)
        {
            var c = Load(tileId);
            c.Pushed = false;
            c.PushedAt = "";
            if (!Save(tileId, c)) return;
            SetDynamicFlag(tileId, false);
        }
        public static void SetDynamicFlag(int tileId, bool on)
        {
            try
            {
                SlideEngine.UpdateConfig(s =>
                {
                    if (s.TileDynamic == null) s.TileDynamic = new Dictionary<string, bool>();
                    if (s.TilePlay == null) s.TilePlay = new Dictionary<string, bool>();
                    if (s.TilePush == null) s.TilePush = new Dictionary<string, bool>();
                    s.TileDynamic["T" + tileId] = on;
                    s.TilePlay["T" + tileId] = on;
                    s.TilePush["T" + tileId] = on;
                    return true;
                });
            }
            catch { }
        }
        public static bool ReconcileDynamic()
        {
            bool changed = false;
            try
            {
                SlideEngine.UpdateConfig(s =>
                {
                    if (s.TileDynamic == null) s.TileDynamic = new Dictionary<string, bool>();
                    if (s.TilePlay == null) s.TilePlay = new Dictionary<string, bool>();
                    foreach (var t in StudioStore.Load().Tiles)
                    {
                        string key = "T" + t.Id;
                        if (!s.TileDynamic.ContainsKey(key)) continue;
                        if (!s.TilePlay.ContainsKey(key) || s.TilePlay[key] != s.TileDynamic[key])
                        {
                            s.TilePlay[key] = s.TileDynamic[key];
                            changed = true;
                        }
                    }
                    return changed;
                });
            }
            catch { }
            return changed;
        }
    }
}
