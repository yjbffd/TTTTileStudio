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
            psi.UseShellExecute = true;
            psi.FileName = value;

            if (kind == "exe")
            {
                psi.Arguments = args;
                psi.WorkingDirectory = string.IsNullOrEmpty(work) ? dir : work;
            }

            if (elevate == "1" && kind == "exe")
                psi.Verb = "runas";

            Process.Start(psi);
        }
        catch
        {
        }
    }
}
