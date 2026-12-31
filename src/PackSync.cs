using System;
using System.Threading.Tasks;
namespace TTTTileStudio
{
    internal static class PackSync
    {
        public static async Task<bool> ApplyAsync(StudioConfig cfg, Action<string> say)
        {
            Action<string> s = say ?? delegate { };
            if (cfg == null) return false;
            Action<string> h = delegate (string m) { try { s(m); } catch { } };
            PackQueue.Status += h;
            try { return await PackQueue.Request(true); }
            finally { PackQueue.Status -= h; }
        }
    }
}
