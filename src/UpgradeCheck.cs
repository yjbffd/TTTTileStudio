using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
namespace TTTTileStudio
{
    public static class UpgradeCheck
    {
        public const string MarkerName = "upgrade_from.txt";
        private static string MarkerPath => Path.Combine(StudioStore.DataDir, MarkerName);
        private static string Norm(string p)
        {
            if (string.IsNullOrWhiteSpace(p)) return "";
            string s = p.Trim().Trim('"');
            try { s = Path.GetFullPath(s); } catch { }
            return s.TrimEnd('\\', '/');
        }
        private static bool Under(string path, string root, out string rest)
        {
            rest = "";
            if (root.Length == 0 || string.IsNullOrWhiteSpace(path)) return false;
            string n;
            try { n = Path.GetFullPath(Environment.ExpandEnvironmentVariables(path.Trim().Trim('"'))); }
            catch { return false; }
            n = n.TrimEnd('\\', '/');
            if (n.Length <= root.Length + 1) return false;
            if (!n.StartsWith(root, StringComparison.OrdinalIgnoreCase)) return false;
            if (n[root.Length] != '\\' && n[root.Length] != '/') return false;
            rest = n.Substring(root.Length);
            return true;
        }
        private static string RemapOnly(string raw, string oldDir, string newDir)
        {
            if (string.IsNullOrWhiteSpace(raw)) return raw;
            string t = raw.Trim();
            if (t.Contains("://")) return raw;
            if (!Under(t, oldDir, out string rest)) return raw;
            string moved = newDir + rest;
            if (File.Exists(moved) || Directory.Exists(moved)) return moved;
            return raw;
        }
        private static string FixRef(string raw, string oldDir, string newDir, bool checkMissing,
            ref int fixedN, ref int missingN, ref int okN)
        {
            if (string.IsNullOrWhiteSpace(raw)) return raw;
            string t = raw.Trim();
            if (t.Contains("://")) return raw;
            string expanded;
            try { expanded = Environment.ExpandEnvironmentVariables(t); } catch { expanded = t; }
            if (!Path.IsPathRooted(expanded)) return raw;
            if (Under(expanded, oldDir, out string rest))
            {
                string moved = newDir + rest;
                if (File.Exists(moved) || Directory.Exists(moved)) { fixedN++; return moved; }
                if (File.Exists(expanded) || Directory.Exists(expanded)) { okN++; return raw; }
                missingN++;
                return raw;
            }
            if (File.Exists(expanded) || Directory.Exists(expanded)) { okN++; return raw; }
            if (checkMissing) missingN++;
            return raw;
        }
        public static string RunIfPending()
        {
            string marker = MarkerPath;
            if (!File.Exists(marker)) return "";
            string oldRaw = "";
            try { oldRaw = File.ReadAllText(marker, Encoding.UTF8).Trim().Trim('"'); } catch { }
            try { File.Delete(marker); } catch { }
            string oldDir = Norm(oldRaw);
            string newDir = Norm(AppContext.BaseDirectory);
            if (oldRaw.Length == 0 || oldDir.Length == 0 || string.Equals(oldDir, newDir, StringComparison.OrdinalIgnoreCase))
                return "";
            var sb = new StringBuilder();
            sb.AppendLine("本地配置已从旧目录复制到新目录：" + newDir);
            sb.AppendLine("旧目录副本保留在：" + oldDir);
            sb.AppendLine("");
            int cmdOk = 0, cmdFixed = 0, cmdMiss = 0;
            int imgOk = 0, imgFixed = 0, imgMiss = 0;
            try
            {
                var cfg = StudioStore.Load();
                if (StudioStore.LoadFailed && !StudioStore.LoadedFromBackup)
                {
                    sb.AppendLine("启动目标：studio.json 读取失败，未检查");
                    sb.AppendLine("磁贴图片：studio.json 读取失败，未检查");
                }
                else
                {
                    bool changed = false;
                    foreach (var t in cfg.Tiles)
                    {
                        string v;
                        v = FixRef(t.Command, oldDir, newDir, true, ref cmdFixed, ref cmdMiss, ref cmdOk);
                        if (v != t.Command) { t.Command = v; changed = true; }
                        v = FixRef(t.WorkDir, oldDir, newDir, true, ref cmdFixed, ref cmdMiss, ref cmdOk);
                        if (v != t.WorkDir) { t.WorkDir = v; changed = true; }
                        v = RemapOnly(t.IconSrc, oldDir, newDir);
                        if (v != t.IconSrc) { t.IconSrc = v; changed = true; }
                        v = FixRef(t.Large, oldDir, newDir, true, ref imgFixed, ref imgMiss, ref imgOk);
                        if (v != t.Large) { t.Large = v; changed = true; }
                        v = FixRef(t.Wide, oldDir, newDir, true, ref imgFixed, ref imgMiss, ref imgOk);
                        if (v != t.Wide) { t.Wide = v; changed = true; }
                        v = FixRef(t.Medium, oldDir, newDir, true, ref imgFixed, ref imgMiss, ref imgOk);
                        if (v != t.Medium) { t.Medium = v; changed = true; }
                        v = FixRef(t.Small, oldDir, newDir, true, ref imgFixed, ref imgMiss, ref imgOk);
                        if (v != t.Small) { t.Small = v; changed = true; }
                        v = FixRef(t.StaticLarge, oldDir, newDir, true, ref imgFixed, ref imgMiss, ref imgOk);
                        if (v != t.StaticLarge) { t.StaticLarge = v; changed = true; }
                        v = FixRef(t.StaticWide, oldDir, newDir, true, ref imgFixed, ref imgMiss, ref imgOk);
                        if (v != t.StaticWide) { t.StaticWide = v; changed = true; }
                        v = FixRef(t.StaticMedium, oldDir, newDir, true, ref imgFixed, ref imgMiss, ref imgOk);
                        if (v != t.StaticMedium) { t.StaticMedium = v; changed = true; }
                        v = FixRef(t.StaticSmall, oldDir, newDir, true, ref imgFixed, ref imgMiss, ref imgOk);
                        if (v != t.StaticSmall) { t.StaticSmall = v; changed = true; }
                    }
                    if (changed) StudioStore.Save(cfg);
                    sb.AppendLine("启动目标：正常 " + cmdOk + " 项，已改写为当前目录 " + cmdFixed + " 项，找不到 " + cmdMiss + " 项");
                    sb.AppendLine("磁贴图片：正常 " + imgOk + " 项，已改写为当前目录 " + imgFixed + " 项，找不到 " + imgMiss + " 项");
                }
            }
            catch (Exception ex)
            {
                sb.AppendLine("磁贴配置检查失败：" + ex.Message);
            }
            try
            {
                var sc = SlideEngine.Load();
                if (SlideEngine.LoadFailed && !SlideEngine.LoadedFromBackup)
                {
                    sb.AppendLine("幻灯片：slides.json 读取失败，未检查");
                }
                else
                {
                    bool changed = false;
                    int folOk = 0, folFixed = 0, folMiss = 0;
                    int sImgOk = 0, sImgFixed = 0, sImgMiss = 0;
                    string v;
                    v = FixRef(sc.Folder, oldDir, newDir, true, ref folFixed, ref folMiss, ref folOk);
                    if (v != sc.Folder) { sc.Folder = v; changed = true; }
                    if (sc.Folders != null)
                    {
                        foreach (string k in new List<string>(sc.Folders.Keys))
                        {
                            v = FixRef(sc.Folders[k], oldDir, newDir, true, ref folFixed, ref folMiss, ref folOk);
                            if (v != sc.Folders[k]) { sc.Folders[k] = v; changed = true; }
                        }
                    }
                    if (sc.PickedFolders != null)
                    {
                        foreach (string k in new List<string>(sc.PickedFolders.Keys))
                        {
                            v = FixRef(sc.PickedFolders[k], oldDir, newDir, true, ref folFixed, ref folMiss, ref folOk);
                            if (v != sc.PickedFolders[k]) { sc.PickedFolders[k] = v; changed = true; }
                        }
                    }
                    if (sc.TilePictures != null)
                    {
                        foreach (var kv in sc.TilePictures)
                        {
                            var set = kv.Value;
                            if (set == null) continue;
                            changed |= FixList(set.Medium, oldDir, newDir, ref sImgFixed, ref sImgMiss, ref sImgOk);
                            changed |= FixList(set.Wide, oldDir, newDir, ref sImgFixed, ref sImgMiss, ref sImgOk);
                        }
                    }
                    if (changed)
                    {
                        SlideEngine.UpdateConfig(cfg =>
                        {
                            bool ch2 = false;
                            string vv;
                            vv = FixRef(cfg.Folder, oldDir, newDir, true, ref folFixed, ref folMiss, ref folOk);
                            if (vv != (cfg.Folder ?? "")) { cfg.Folder = vv; ch2 = true; }
                            if (cfg.Folders != null)
                            {
                                foreach (string k in new List<string>(cfg.Folders.Keys))
                                {
                                    vv = FixRef(cfg.Folders[k], oldDir, newDir, true, ref folFixed, ref folMiss, ref folOk);
                                    if (vv != (cfg.Folders[k] ?? "")) { cfg.Folders[k] = vv; ch2 = true; }
                                }
                            }
                            if (cfg.PickedFolders != null)
                            {
                                foreach (string k in new List<string>(cfg.PickedFolders.Keys))
                                {
                                    vv = FixRef(cfg.PickedFolders[k], oldDir, newDir, true, ref folFixed, ref folMiss, ref folOk);
                                    if (vv != (cfg.PickedFolders[k] ?? "")) { cfg.PickedFolders[k] = vv; ch2 = true; }
                                }
                            }
                            if (cfg.TilePictures != null)
                            {
                                foreach (var kv in cfg.TilePictures)
                                {
                                    var set = kv.Value;
                                    if (set == null) continue;
                                    ch2 |= FixList(set.Medium, oldDir, newDir, ref sImgFixed, ref sImgMiss, ref sImgOk);
                                    ch2 |= FixList(set.Wide, oldDir, newDir, ref sImgFixed, ref sImgMiss, ref sImgOk);
                                }
                            }
                            return ch2;
                        });
                    }
                    sb.AppendLine("幻灯片目录：正常 " + folOk + " 项，已改写为当前目录 " + folFixed + " 项，找不到 " + folMiss + " 项");
                    sb.AppendLine("幻灯片图片：正常 " + sImgOk + " 项，已改写为当前目录 " + sImgFixed + " 项，找不到 " + sImgMiss + " 项");
                }
            }
            catch (Exception ex)
            {
                sb.AppendLine("幻灯片配置检查失败：" + ex.Message);
            }
            try
            {
                string detail;
                bool installed = BackgroundService.TaskInstalled(out detail);
                if (installed)
                    sb.AppendLine("后台任务：已注册，指向当前目录");
                else if (!string.IsNullOrEmpty(detail) && detail.IndexOf(oldDir, StringComparison.OrdinalIgnoreCase) >= 0)
                    sb.AppendLine("后台任务：仍指向旧目录（" + detail + "），请在“设置”页重新安装后台任务");
                else
                    sb.AppendLine("后台任务：" + (string.IsNullOrEmpty(detail) ? "未注册" : detail));
            }
            catch (Exception ex)
            {
                sb.AppendLine("后台任务：检查失败（" + ex.Message + "）");
            }
            sb.AppendLine("");
            sb.AppendLine("找不到的启动目标或图片请在对应页面重新选择；旧目录里的原始文件仍在，未删除。");
            return sb.ToString();
        }
        private static bool FixList(List<string> list, string oldDir, string newDir,
            ref int fixedN, ref int missingN, ref int okN)
        {
            if (list == null) return false;
            bool changed = false;
            for (int i = 0; i < list.Count; i++)
            {
                string v = FixRef(list[i], oldDir, newDir, true, ref fixedN, ref missingN, ref okN);
                if (v != list[i]) { list[i] = v; changed = true; }
            }
            return changed;
        }
        public static void ShowReport(Microsoft.UI.Xaml.Window w, string text)
        {
            _ = ShowReportAsync(w, text);
        }
        private static async System.Threading.Tasks.Task ShowReportAsync(Microsoft.UI.Xaml.Window w, string text)
        {
            try
            {
                await System.Threading.Tasks.Task.Delay(900);
                var root = w.Content as Microsoft.UI.Xaml.FrameworkElement;
                if (root == null || root.XamlRoot == null) return;
                var dlg = new Microsoft.UI.Xaml.Controls.ContentDialog
                {
                    Title = "升级迁移检查",
                    Content = new Microsoft.UI.Xaml.Controls.ScrollViewer
                    {
                        MaxHeight = 360,
                        Content = new Microsoft.UI.Xaml.Controls.TextBlock
                        {
                            Text = text,
                            TextWrapping = Microsoft.UI.Xaml.TextWrapping.Wrap,
                            IsTextSelectionEnabled = true
                        }
                    },
                    CloseButtonText = "知道了",
                    DefaultButton = Microsoft.UI.Xaml.Controls.ContentDialogButton.Close,
                    XamlRoot = root.XamlRoot
                };
                await dlg.ShowAsync();
            }
            catch { }
        }
    }
}
