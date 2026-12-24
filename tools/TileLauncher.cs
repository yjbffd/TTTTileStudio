// TTTTile Studio 磁贴启动器（无窗口）
// 每个磁贴一个独立副本，读取同目录 launch.cfg 决定启动什么。
// 编译产物：assets\Tile.exe（作为内嵌资源 Studio.Res.Tile.exe 打进包）
//
// launch.cfg 支持字段：
//   kind=exe|url     启动类型（url 交给系统默认关联）
//   value=...        程序路径 / 网址 / 协议链接
//   args=...         参数（仅 exe）
//   workdir=...      工作目录（仅 exe）
//   elevate=1        以管理员运行（ProcessStartInfo.Verb = "runas"，会弹 UAC）

using System;
using System.Diagnostics;
using System.IO;
using System.Text;

internal static class TileLauncher
{
    [STAThread]
    private static void Main()
    {
        try
        {
            string dir = AppDomain.CurrentDomain.BaseDirectory;
            string cfg = Path.Combine(dir, "launch.cfg");
            if (!File.Exists(cfg)) return;

            string kind = "exe";
            string value = "";
            string args = "";
            string work = "";
            string elevate = "";

            foreach (string line in File.ReadAllLines(cfg, Encoding.UTF8))
            {
                int p = line.IndexOf('=');
                if (p <= 0) continue;
                string k = line.Substring(0, p).Trim();
                string v = line.Substring(p + 1).Trim();
                if (k == "kind") kind = v;
                else if (k == "value") value = v;
                else if (k == "args") args = v;
                else if (k == "workdir") work = v;
                else if (k == "elevate") elevate = v;
            }

            if (value.Length == 0) return;

            var psi = new ProcessStartInfo();
            psi.UseShellExecute = true;      // runas / 协议链接都要求 ShellExecute
            psi.FileName = value;

            if (kind == "exe")
            {
                psi.Arguments = args;
                psi.WorkingDirectory = string.IsNullOrEmpty(work) ? dir : work;
            }

            // 勾了「以管理员运行」→ 真正提权（会弹一次 UAC）
            if (elevate == "1" && kind == "exe")
                psi.Verb = "runas";

            Process.Start(psi);
        }
        catch
        {
            // 启动失败（含用户取消 UAC）静默退出，别弹错误窗口破坏磁贴体验
        }
    }
}
