using System;
using System.Collections.Generic;
using System.Text;
namespace TTTTileStudio
{
    public static class PlaybackLog
    {
        private const int Cap = 400;
        private static readonly object _lock = new object();
        private static readonly List<string> _ring = new List<string>();
        public static void Write(string kind, params object[] kv)
        {
            try
            {
                var sb = new StringBuilder();
                sb.Append(DateTime.Now.ToString("HH:mm:ss.fff")).Append(' ').Append(kind ?? "");
                if (kv != null)
                {
                    for (int i = 0; i < kv.Length; i += 2)
                    {
                        object k = kv[i];
                        object v = i + 1 < kv.Length ? kv[i + 1] : null;
                        if (i + 1 < kv.Length) sb.Append(' ').Append(k).Append('=').Append(v);
                        else sb.Append(' ').Append(k);
                    }
                }
                string line = sb.ToString();
                lock (_lock)
                {
                    if (_ring.Count >= Cap) _ring.RemoveAt(0);
                    _ring.Add(line);
                }
                bool bad = kind != null
                    && (kind.IndexOf("fail", StringComparison.OrdinalIgnoreCase) >= 0
                        || kind.IndexOf("error", StringComparison.OrdinalIgnoreCase) >= 0);
                if (bad) App.WriteLog("[play] " + line);
                else if (IsBasicKind(kind)) App.WriteBasic("[play] " + line);
                else if (App.DebugLog) App.Log("[play] " + line);
            }
            catch { }
        }
        private static bool IsBasicKind(string kind)
        {
            switch (kind)
            {
                case "beat":
                case "resync":
                case "reset":
                case "anim_peek":
                case "anim_flip":
                case "pair_step":
                case "push4":
                case "push":
                case "flip_heal":
                case "replay_anim":
                case "peek_anim_pin":
                case "cold_fix":
                case "apply":
                    return true;
                default:
                    return false;
            }
        }
        public static string[] Snapshot()
        {
            lock (_lock) return _ring.ToArray();
        }
    }
}
