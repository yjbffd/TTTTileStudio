using System;
using System.Threading.Tasks;

namespace TTTTileStudio
{
    internal static class PackSync
    {
        public static async Task<bool> ApplyAsync(StudioConfig cfg, Action<string> say)
        {
            Action<string> s = say ?? delegate { };

            if (cfg == null || cfg.Tiles.Count == 0)
            {
                s("配置空了，正在卸载容器包…");
                return await Task.Run(delegate
                {
                    return Uninstaller.RemoveContainerPackage(delegate { });
                });
            }

            s("正在重建容器包" + cfg.Tiles.Count + " 块…");
            string err = null;
            bool ok = await Task.Run(delegate
            {
                string e;
                if (!StudioPack.Build(cfg, out e)) { err = e; return false; }
                return StudioPack.QuickUpdate(out e) || StudioPack.Install(true, out e);
            });
            if (!ok) s("重建失败：" + (err ?? string.Join(" | ", StudioPack.Log)));
            return ok;
        }
    }
}
