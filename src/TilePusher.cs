using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using Windows.Data.Xml.Dom;
using Windows.UI.Notifications;
namespace TTTTileStudio
{
    public struct TileTextLine
    {
        public string Style;
        public string Text;
        public TileTextLine(string style, string text)
        {
            Style = string.IsNullOrEmpty(style) ? "body" : style;
            Text = text ?? "";
        }
    }
    public static class TilePusher
    {
        public const string CertHash = "REPLACE_WITH_PUBLISHER_HASH";
        public static string Aumid(string packageName, int tileId)
        {
            try
            {
                if (StudioPack.UseSmallPacks)
                    packageName = StudioPack.TilePackageName(tileId);
            }
            catch { }
            return packageName + "_" + CertHash + "!Tile" + tileId;
        }
        private static string LocalStateFor(int tileId)
        {
            try
            {
                string family = StudioPack.UseSmallPacks
                    ? StudioPack.TilePackageName(tileId) + "_" + CertHash
                    : StudioPack.PackageName + "_" + CertHash;
                string dir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "Packages", family, "LocalState");
                Directory.CreateDirectory(dir);
                return dir;
            }
            catch { return PackageLocalState(); }
        }
        public static bool Push(string aumid, string large, string wide, string medium, string small,
                                string text, out string error, bool showName = false)
        {
            return PushReplace(aumid, large, wide, medium, small, text, out error, showName);
        }
        private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, (bool Value, DateTime At)> _pkgCache
            = new System.Collections.Concurrent.ConcurrentDictionary<string, (bool, DateTime)>(StringComparer.OrdinalIgnoreCase);
        public static bool IsTileInstalled(string packageName, int tileId)
        {
            try
            {
                if (StudioPack.UseSmallPacks)
                    return IsPackageInstalled(StudioPack.TilePackageName(tileId));
            }
            catch { }
            return IsPackageInstalled(packageName);
        }
        public static bool IsPackageInstalled(string packageName)
        {
            string key = packageName ?? "";
            (bool Value, DateTime At) cached;
            if (_pkgCache.TryGetValue(key, out cached) && (DateTime.Now - cached.At).TotalSeconds < 2)
                return cached.Value;
            bool found = false;
            bool queried = true;
            try
            {
                var pm = new Windows.Management.Deployment.PackageManager();
                foreach (var p in pm.FindPackagesForUser(string.Empty))
                    if (p.Id.Name == packageName) { found = true; break; }
            }
            catch { queried = false; }
            if (queried) _pkgCache[key] = (found, DateTime.Now);
            return found;
        }
        public static void InvalidatePackageCache()
        {
            _pkgCache.Clear();
        }
        public static bool PushRaw(string aumid, string xml, out string error)
        {
            return PushRawTagged(aumid, xml, "current", out error);
        }
        public static bool PushRawTagged(string aumid, string xml, string tag, out string error)
        {
            error = null;
            try
            {
                var doc = new XmlDocument();
                doc.LoadXml(xml);
                var updater = TileUpdateManager.CreateTileUpdaterForApplication(aumid);
                EnsureQueueOff(aumid, updater);
                updater.Update(new TileNotification(doc) { Tag = tag });
                MarkPushed(aumid);
                return true;
            }
            catch (Exception ex)
            {
                error = ex.GetType().Name + "：" + ex.Message;
                return false;
            }
        }
        public static string PushFlipBatch(string aumid, string large, string wide, string medium, string small,
                                           string sharedTag, out string error)
        {
            error = null;
            try
            {
                string xml = BuildXmlFrameEx(large, wide, medium, small, false,
                    0, 0, 0, 0, "cover", "cover", "cover", "cover");
                var doc = new XmlDocument();
                doc.LoadXml(xml);
                var updater = TileUpdateManager.CreateTileUpdaterForApplication(aumid);
                EnsureQueueOff(aumid, updater);
                updater.Update(new TileNotification(doc) { Tag = sharedTag });
                MarkPushed(aumid);
                return null;
            }
            catch (Exception ex)
            {
                error = ex.GetType().Name + "：" + ex.Message;
                return error;
            }
        }
        public static bool PushReplace(string aumid, string large, string wide, string medium,
                                       string small, string text, out string error, bool showName = false)
        {
            error = null;
            try
            {
                string xml = BuildXml(large, wide, medium, small, text, showName, TileIdOf(aumid));
                var doc = new XmlDocument();
                doc.LoadXml(xml);
                var updater = TileUpdateManager.CreateTileUpdaterForApplication(aumid);
                EnsureQueueOff(aumid, updater);
                updater.Update(new TileNotification(doc) { Tag = FixedTagOf(aumid) });
                MarkPushed(aumid);
                return true;
            }
            catch (Exception ex)
            {
                error = ex.GetType().Name + "：" + ex.Message;
                return false;
            }
        }
        public static void DisableQueueAll(TileUpdater updater)
        {
            DisableQueueAllCore(updater);
        }
        private static bool DisableQueueAllCore(TileUpdater updater)
        {
            bool ok = true;
            try { updater.EnableNotificationQueue(false); } catch { ok = false; }
            try { updater.EnableNotificationQueueForSquare150x150(false); } catch { ok = false; }
            try { updater.EnableNotificationQueueForWide310x150(false); } catch { ok = false; }
            try { updater.EnableNotificationQueueForSquare310x310(false); } catch { ok = false; }
            return ok;
        }
        private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, byte> _queuePushing
            = new System.Collections.Concurrent.ConcurrentDictionary<string, byte>(StringComparer.OrdinalIgnoreCase);
        private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, byte> _queueOffDone
            = new System.Collections.Concurrent.ConcurrentDictionary<string, byte>(StringComparer.OrdinalIgnoreCase);
        private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, long> _lastQueueTick
            = new System.Collections.Concurrent.ConcurrentDictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        public static void ResetQueueState(string aumid)
        {
            if (string.IsNullOrEmpty(aumid)) return;
            byte b;
            long t;
            _queueOffDone.TryRemove(aumid, out b);
            _lastQueueTick.TryRemove(aumid, out t);
        }
        private static bool IsQueueModeBlock(string aumid)
        {
            try
            {
                int id = TileIdOf(aumid);
                if (id <= 0) return false;
                return SlideQueue.IsQueueMode(SlideEngine.Load(), id);
            }
            catch { return false; }
        }
        private static bool QueueBusyOrRecent(string aumid)
        {
            try
            {
                if (string.IsNullOrEmpty(aumid)) return false;
                if (_queuePushing.ContainsKey(aumid)) return true;
                long t;
                if (_lastQueueTick.TryGetValue(aumid, out t) && Environment.TickCount64 - t < 5000) return true;
                return IsQueueModeBlock(aumid);
            }
            catch { return false; }
        }
        private static void EnsureQueueOff(string aumid, TileUpdater updater)
        {
            if (!DisableQueueOnPush) return;
            if (string.IsNullOrEmpty(aumid)) return;
            if (_queuePushing.ContainsKey(aumid)) return;
            if (_queueOffDone.ContainsKey(aumid)) return;
            if (IsQueueModeBlock(aumid)) return;
            if (!DisableQueueAllCore(updater)) return;
            _queueOffDone[aumid] = 1;
        }
        public static void PeekLog(string s) { }
        public static string PeekLogSnapshot() { return ""; }
        public static string StagedUri(string image)
        {
            try { return StageImage(image); } catch { return ""; }
        }
        public static string StagedUriFor(string image, int tileId)
        {
            try { return StageImageC(image, tileId); } catch { return ""; }
        }
        private static int TileIdOf(string aumid)
        {
            try
            {
                int i = (aumid ?? "").LastIndexOf("!Tile", StringComparison.OrdinalIgnoreCase);
                if (i < 0) return 0;
                int n;
                return int.TryParse(aumid.Substring(i + 5), out n) ? n : 0;
            }
            catch { return 0; }
        }
        public static async Task<string> PushQueueAsync(string aumid, IList<string> images)
        {
            PeekLog("QUEUE START aumid=" + aumid + " count=" + (images == null ? 0 : images.Count));
            var gate = GateFor(aumid);
            bool locked = false;
            bool marked = false;
            try
            {
                await gate.WaitAsync().ConfigureAwait(false);
                locked = true;
                ResetQueueState(aumid);
                if (!string.IsNullOrEmpty(aumid))
                {
                    _queuePushing[aumid] = 1;
                    marked = true;
                    long qnow = Environment.TickCount64;
                    _lastQueueTick[aumid] = qnow;
                    int qtid = TileIdOf(aumid);
                    if (qtid > 0) _lastSwitchTick[qtid] = qnow;
                }
                var updater = TileUpdateManager.CreateTileUpdaterForApplication(aumid);
                updater.Clear();
                MarkPushed(aumid);
                await Task.Delay(300).ConfigureAwait(false);
                updater.EnableNotificationQueue(true);
                updater.EnableNotificationQueueForSquare150x150(true);
                updater.EnableNotificationQueueForWide310x150(true);
                updater.EnableNotificationQueueForSquare310x310(true);
                int n = images == null ? 0 : Math.Min(5, images.Count);
                int gen = (int)System.Threading.Interlocked.Increment(ref _switchTag);
                for (int i = 0; i < n; i++)
                {
                    string src = StagedUriFor(images[i], TileIdOf(aumid));
                    if (string.IsNullOrWhiteSpace(src)) continue;
                    var doc = new XmlDocument();
                    string xml = BuildPeekXml(src, i, n);
                    doc.LoadXml(xml);
                    string tag = "s" + gen + "_" + i;
                    updater.Update(new TileNotification(doc)
                    {
                        Tag = tag,
                        ExpirationTime = DateTimeOffset.Now.AddDays(30)
                    });
                    MarkPushed(aumid);
                    PeekLog("UPDATE " + tag + " " + src
                        + " peek=" + (xml.Contains("placement=\"peek\"") ? "Y" : "N")
                        + " bg=" + (xml.Contains("placement=\"background\"") ? "Y" : "N"));
                }
                if (!string.IsNullOrEmpty(aumid))
                {
                    long qend = Environment.TickCount64;
                    _lastQueueTick[aumid] = qend;
                    int qtid2 = TileIdOf(aumid);
                    if (qtid2 > 0) _lastSwitchTick[qtid2] = qend;
                }
                PeekLog("QUEUE DONE gen=" + gen + " n=" + n);
                return null;
            }
            catch (Exception ex)
            {
                PeekLog("QUEUE FAIL " + ex.GetType().Name + " " + ex.Message);
                return ex.GetType().Name + "：" + ex.Message;
            }
            finally
            {
                if (marked && !string.IsNullOrEmpty(aumid))
                {
                    byte b;
                    _queuePushing.TryRemove(aumid, out b);
                }
                if (locked) { try { gate.Release(); } catch { } }
            }
        }
        public static string BuildPeekXmlForTest(string src, int index, int total)
            => BuildPeekXml(src, index, total);
        public static string BuildPeekMixXml(string oldSrc, string newSrc)
        {
            string bg = Escape(StageImage(oldSrc));
            string pk = Escape(StageImage(newSrc));
            var sb = new System.Text.StringBuilder();
            sb.Append("<tile><visual version=\"3\">");
            foreach (var t in new[] { "TileLarge", "TileWide", "TileMedium" })
            {
                sb.Append("<binding template=\"").Append(t).Append("\" branding=\"none\">");
                sb.Append("<image placement=\"background\" src=\"").Append(bg).Append("\" hint-overlay=\"45\"/>");
                sb.Append("<image placement=\"peek\" src=\"").Append(pk).Append("\" hint-crop=\"none\" hint-overlay=\"0\"/>");
                sb.Append("</binding>");
            }
            sb.Append("</visual></tile>");
            return sb.ToString();
        }
        private static string BuildPeekXml(string src, int index, int total)
        {
            var sb = new StringBuilder();
            sb.Append("<tile><visual version=\"3\" arguments=\"action=slide&amp;slot=")
              .Append(index).Append("\">");
            AppendPeekBinding(sb, "TileLarge", src, index, total);
            AppendPeekBinding(sb, "TileWide", src, index, total);
            AppendPeekBinding(sb, "TileMedium", src, index, total);
            sb.Append("</visual></tile>");
            return sb.ToString();
        }
        private static void AppendPeekBinding(StringBuilder sb, string template, string src,
                                              int index, int total)
        {
            sb.Append("<binding template=\"").Append(template).Append("\" branding=\"none\">");
            sb.Append("<image placement=\"background\" src=\"").Append(Escape(src))
              .Append("\" hint-overlay=\"45\"/>");
            sb.Append("<image placement=\"peek\" src=\"").Append(Escape(src))
              .Append("\" hint-overlay=\"0\" hint-crop=\"none\"/>");
            sb.Append("</binding>");
        }
        public static string BuildXmlFrame(string src, bool peek = false)
        {
            string staged = Escape(StageImage(src));
            var sb = new StringBuilder();
            sb.Append("<tile><visual version=\"3\">");
            if (string.IsNullOrWhiteSpace(staged))
            {
                sb.Append("</visual></tile>");
                return sb.ToString();
            }
            foreach (var t in new[] { "TileLarge", "TileWide", "TileMedium" })
            {
                sb.Append("<binding template=\"").Append(t).Append("\" branding=\"none\">");
                if (peek)
                {
                    sb.Append("<image placement=\"background\" src=\"").Append(staged)
                      .Append("\" hint-overlay=\"45\"/>");
                    sb.Append("<image placement=\"peek\" src=\"").Append(staged)
                      .Append("\" hint-crop=\"none\" hint-overlay=\"0\"/>");
                }
                else
                {
                    sb.Append("<image placement=\"background\" src=\"").Append(staged)
                      .Append("\" hint-overlay=\"0\"/>");
                }
                sb.Append("</binding>");
            }
            sb.Append("</visual></tile>");
            return sb.ToString();
        }
        public static string BuildXmlFrameExA(string aumid, string large, string wide, string medium, string small,
        bool peek = false,
        int overlayLarge = 0, int overlayWide = 0,
        int overlayMedium = 0, int overlaySmall = 0,
        string fitLarge = "cover", string fitWide = "cover",
        string fitMedium = "cover", string fitSmall = "cover",
        System.Collections.Generic.Dictionary<string, string> stagedMap = null)
        {
            int hint = TileIdOf(aumid);
            var sb = new StringBuilder();
            sb.Append("<tile><visual version=\"3\">");
            AppendFrameBindingA(sb, "TileLarge", large, peek, overlayLarge, fitLarge, hint, stagedMap);
            AppendFrameBindingA(sb, "TileWide", wide, peek, overlayWide, fitWide, hint, stagedMap);
            AppendFrameBindingA(sb, "TileMedium", medium, peek, overlayMedium, fitMedium, hint, stagedMap);
            AppendFrameBindingA(sb, "TileSmall", small, peek, overlaySmall, fitSmall, hint, stagedMap);
            sb.Append("</visual></tile>");
            return sb.ToString();
        }
        private static void AppendFrameBindingA(StringBuilder sb, string template, string src,
                                               bool peek, int overlay, string fit, int hint,
                                               System.Collections.Generic.Dictionary<string, string> stagedMap = null)
        {
            if (string.IsNullOrWhiteSpace(src)) return;
            string staged = Escape(StageOnceC(src, hint, stagedMap));
            int ov = overlay < 0 ? 0 : (overlay > 100 ? 100 : overlay);
            string crop = fit == "contain" ? " hint-crop=\"none\"" : "";
            sb.Append("<binding template=\"").Append(template).Append("\" branding=\"none\">");
            int bgOverlay = peek && ov == 0 ? 45 : ov;
            sb.Append("<image placement=\"background\" src=\"").Append(staged)
              .Append("\" hint-overlay=\"").Append(bgOverlay).Append("\"").Append(crop).Append("/>");
            if (peek)
            {
                sb.Append("<image placement=\"peek\" src=\"").Append(staged)
                  .Append("\" hint-crop=\"none\" hint-overlay=\"0\"/>");
            }
            sb.Append("</binding>");
        }
        private static string StageKey(string path, int hint)
        {
            return (hint > 0 ? hint.ToString() : "0") + "|" + (path ?? "");
        }
        private static string StageOnceC(string path, int hint, System.Collections.Generic.Dictionary<string, string> stagedMap)
        {
            if (string.IsNullOrWhiteSpace(path)) return "";
            string u;
            string k = StageKey(path, hint);
            if (stagedMap != null && stagedMap.TryGetValue(k, out u)) return u;
            u = StageImageC(path, hint > 0 ? hint : TileHintOfPath(path));
            if (stagedMap != null) stagedMap[k] = u;
            return u;
        }
        public static string BuildXmlFrameEx(string large, string wide, string medium, string small,
                                             bool peek = false,
                                             int overlayLarge = 0, int overlayWide = 0,
                                             int overlayMedium = 0, int overlaySmall = 0,
                                             string fitLarge = "cover", string fitWide = "cover",
                                             string fitMedium = "cover", string fitSmall = "cover",
                                             System.Collections.Generic.Dictionary<string, string> stagedMap = null, bool showName = false, int tileHint = 0)
        {
            var sb = new StringBuilder();
            sb.Append("<tile><visual version=\"3\">");
            AppendFrameBinding(sb, "TileLarge", large, peek, overlayLarge, fitLarge, stagedMap, showName, tileHint);
            AppendFrameBinding(sb, "TileWide", wide, peek, overlayWide, fitWide, stagedMap, showName, tileHint);
            AppendFrameBinding(sb, "TileMedium", medium, peek, overlayMedium, fitMedium, stagedMap, showName, tileHint);
            AppendFrameBinding(sb, "TileSmall", small, peek, overlaySmall, fitSmall, stagedMap, false, tileHint);
            sb.Append("</visual></tile>");
            return sb.ToString();
        }
        private static void AppendFrameBinding(StringBuilder sb, string template, string src,
                                               bool peek, int overlay, string fit,
                                               System.Collections.Generic.Dictionary<string, string> stagedMap = null, bool showName = false, int tileHint = 0)
        {
            string staged = string.IsNullOrWhiteSpace(src)
                ? FallbackUriFor(tileHint)
                : Escape(StageOnceC(src, tileHint > 0 ? tileHint : TileHintOfPath(src), stagedMap));
            int ov = overlay < 0 ? 0 : (overlay > 100 ? 100 : overlay);
            string crop = fit == "contain" ? " hint-crop=\"none\"" : "";
            string brand = showName && !string.Equals(template, "TileSmall", StringComparison.OrdinalIgnoreCase) ? "name" : "none";
            sb.Append("<binding template=\"").Append(template).Append("\" branding=\"").Append(brand).Append("\">");
            int bgOverlay = peek && ov == 0 ? 45 : ov;
            sb.Append("<image placement=\"background\" src=\"").Append(staged)
              .Append("\" hint-overlay=\"").Append(bgOverlay).Append("\"").Append(crop).Append("/>");
            if (peek)
            {
                sb.Append("<image placement=\"peek\" src=\"").Append(staged)
                  .Append("\" hint-crop=\"none\" hint-overlay=\"0\"/>");
            }
            sb.Append("</binding>");
        }
        public static string BuildPeekPairEx(string oldLarge, string oldWide, string oldMedium, string oldSmall,
                                             string newLarge, string newWide, string newMedium, string newSmall,
                                             int overlayLarge, int overlayWide,
                                             int overlayMedium, int overlaySmall,
                                             string fitLarge, string fitWide,
                                             string fitMedium, string fitSmall,
                                             System.Collections.Generic.Dictionary<string, string> stagedMap = null)
        {
            var sb = new StringBuilder();
            sb.Append("<tile><visual version=\"3\">");
            AppendPairBinding(sb, "TileLarge", oldLarge, newLarge, overlayLarge, fitLarge, stagedMap);
            AppendPairBinding(sb, "TileWide", oldWide, newWide, overlayWide, fitWide, stagedMap);
            AppendPairBinding(sb, "TileMedium", oldMedium, newMedium, overlayMedium, fitMedium, stagedMap);
            AppendPairBinding(sb, "TileSmall", oldSmall, newSmall, overlaySmall, fitSmall, stagedMap);
            sb.Append("</visual></tile>");
            return sb.ToString();
        }
        public static string BuildPeekSettleXml(string large, string wide, string medium, string small,
                                                string fitLarge, string fitWide,
                                                string fitMedium, string fitSmall,
                                                System.Collections.Generic.Dictionary<string, string> stagedMap = null)
        {
            return BuildPeekPairEx(large, wide, medium, small, large, wide, medium, small, 0, 0, 0, 0,
                fitLarge, fitWide, fitMedium, fitSmall, stagedMap);
        }
        private static string StageOnce(string path, System.Collections.Generic.Dictionary<string, string> stagedMap)
        {
            if (string.IsNullOrWhiteSpace(path)) return "";
            string u;
            if (stagedMap != null && stagedMap.TryGetValue(path, out u)) return u;
            u = StageImage(path);
            if (stagedMap != null) stagedMap[path] = u;
            return u;
        }
        public static string BuildXmlFrameExForTile(int tileId, string xml, bool peek)
        {
            if (string.IsNullOrWhiteSpace(xml)) return xml;
            var sb = new StringBuilder();
            int pos = 0;
            while (true)
            {
                int open = xml.IndexOf("<binding", pos, StringComparison.OrdinalIgnoreCase);
                if (open < 0) { sb.Append(xml, pos, xml.Length - pos); break; }
                sb.Append(xml, pos, open - pos);
                int close = xml.IndexOf("</binding>", open, StringComparison.OrdinalIgnoreCase);
                if (close < 0) { sb.Append(xml, open, xml.Length - open); break; }
                int end = close + "</binding>".Length;
                string seg = xml.Substring(open, end - open);
                string peekTag = "<image placement=\"peek\"";
                int p = seg.IndexOf(peekTag, StringComparison.OrdinalIgnoreCase);
                if (peek && p < 0)
                {
                    int bg = seg.IndexOf("<image placement=\"background\"", StringComparison.OrdinalIgnoreCase);
                    int slash = bg >= 0 ? seg.IndexOf("/>", bg, StringComparison.Ordinal) : -1;
                    if (slash >= 0)
                    {
                        string bgTag = seg.Substring(bg, slash + 2 - bg);
                        int srcPos = bgTag.IndexOf(" src=\"", StringComparison.OrdinalIgnoreCase);
                        int srcEnd = srcPos >= 0 ? bgTag.IndexOf('"', srcPos + 6) : -1;
                        if (srcEnd > srcPos)
                        {
                            string src = bgTag.Substring(srcPos + 6, srcEnd - srcPos - 6);
                            int insertAt = slash + 2;
                            seg = seg.Insert(insertAt, "<image placement=\"peek\" src=\"" + src
                                + "\" hint-crop=\"none\" hint-overlay=\"0\"/>");
                            int bg2 = seg.IndexOf("<image placement=\"background\"", StringComparison.OrdinalIgnoreCase);
                            int ov2 = bg2 >= 0 ? seg.IndexOf(" hint-overlay=\"", bg2, StringComparison.OrdinalIgnoreCase) : -1;
                            int ovEnd = ov2 >= 0 ? seg.IndexOf('"', ov2 + 15) : -1;
                            if (ov2 >= 0 && ovEnd > ov2)
                                seg = seg.Remove(ov2, ovEnd + 1 - ov2);
                        }
                    }
                }
                else if (!peek)
                {
                    while (true)
                    {
                        int q = seg.IndexOf("<image placement=\"peek\"", StringComparison.OrdinalIgnoreCase);
                        if (q < 0) break;
                        int tagEnd = seg.IndexOf("/>", q, StringComparison.Ordinal);
                        if (tagEnd < 0) break;
                        seg = seg.Remove(q, tagEnd + 2 - q);
                    }
                    int bg3 = seg.IndexOf("<image placement=\"background\"", StringComparison.OrdinalIgnoreCase);
                    int ov3 = bg3 >= 0 ? seg.IndexOf(" hint-overlay=\"", bg3, StringComparison.OrdinalIgnoreCase) : -1;
                    int ovEnd3 = ov3 >= 0 ? seg.IndexOf('"', ov3 + 15) : -1;
                    if (ov3 >= 0 && ovEnd3 > ov3)
                        seg = seg.Remove(ov3, ovEnd3 + 1 - ov3);
                }
                sb.Append(seg);
                pos = end;
            }
            return sb.ToString();
        }
        private static void AppendPairBinding(StringBuilder sb, string template,
                                              string oldImage, string newImage,
                                              int overlay, string fit,
                                              System.Collections.Generic.Dictionary<string, string> stagedMap = null)
        {
            if (string.IsNullOrWhiteSpace(newImage) && string.IsNullOrWhiteSpace(oldImage)) return;
            string stagedNew = string.IsNullOrWhiteSpace(newImage) ? "" : Escape(StageOnce(newImage, stagedMap));
            string stagedOld = string.IsNullOrWhiteSpace(oldImage) ? stagedNew : Escape(StageOnce(oldImage, stagedMap));
            if (string.IsNullOrWhiteSpace(stagedNew)) stagedNew = stagedOld;
            if (string.IsNullOrWhiteSpace(stagedOld)) return;
            int ov = overlay < 0 ? 0 : (overlay > 100 ? 100 : overlay);
            string crop = fit == "contain" ? " hint-crop=\"none\"" : "";
            sb.Append("<binding template=\"").Append(template).Append("\" branding=\"none\">");
            sb.Append("<image placement=\"background\" src=\"").Append(stagedOld)
              .Append("\" hint-overlay=\"").Append(ov).Append("\"").Append(crop).Append("/>");
            sb.Append("<image placement=\"peek\" src=\"").Append(stagedNew)
              .Append("\" hint-crop=\"none\" hint-overlay=\"0\"/>");
            sb.Append("</binding>");
        }
        public static string Stage(string localPath) => StageImage(localPath);
        public static void PreStage(IList<string> paths)
        {
            if (paths == null) return;
            foreach (var p in paths)
            {
                if (string.IsNullOrWhiteSpace(p)) continue;
                try { StageImage(p); } catch { }
            }
        }
        public static bool Clear(string aumid, out string error)
        {
            error = null;
            try
            {
                var updater = TileUpdateManager.CreateTileUpdaterForApplication(aumid);
                if (DisableQueueAllCore(updater) && !string.IsNullOrEmpty(aumid)) _queueOffDone[aumid] = 1;
                updater.Clear();
                MarkPushed(aumid);
                int ctid = TileIdOf(aumid);
                if (ctid > 0) _lastSwitchTick[ctid] = Environment.TickCount64;
                return true;
            }
            catch (Exception ex)
            {
                error = ex.GetType().Name + "：" + ex.Message;
                return false;
            }
        }
        public static string BuildXml(string large, string wide, string medium, string small, string text,
                                      bool showName = false, int tileId = 0)
        {
            return BuildXmlEx(large, wide, medium, small, text, text, text, text, showName, tileId);
        }
        public static string BuildXmlEx(string large, string wide, string medium, string small,
                                        string tLarge, string tWide, string tMedium, string tSmall,
                                        bool showName = false, int tileId = 0)
        {
            return BuildXmlEx(large, wide, medium, small,
                WrapOne(tLarge), WrapOne(tWide), WrapOne(tMedium), WrapOne(tSmall),
                "center", "center", "center", "center", showName, tileId);
        }
        public static string BuildXmlEx(string large, string wide, string medium, string small,
                                        IList<TileTextLine> tLarge, IList<TileTextLine> tWide,
                                        IList<TileTextLine> tMedium, IList<TileTextLine> tSmall,
                                        string alignLarge = "center", string alignWide = "center",
                                        string alignMedium = "center", string alignSmall = "center",
                                        bool showName = false, int tileId = 0)
        {
            var sb = new StringBuilder();
            sb.Append("<tile>\r\n");
            sb.Append("  <visual version=\"3\">\r\n");
            AppendBinding(sb, "TileLarge", large, tLarge, alignLarge, showName, false);
            AppendBinding(sb, "TileWide", wide, tWide, alignWide, showName, false);
            AppendBinding(sb, "TileMedium", medium, tMedium, alignMedium, showName, false);
            AppendBinding(sb, "TileSmall", small, tSmall, alignSmall, false, false);
            sb.Append("  </visual>\r\n");
            sb.Append("</tile>");
            return sb.ToString();
        }
        private static IList<TileTextLine> WrapOne(string text)
        {
            var list = new List<TileTextLine>();
            if (!string.IsNullOrWhiteSpace(text)) list.Add(new TileTextLine("body", text));
            return list;
        }
        public static string BuildXmlPeek(string image, string text, bool showName = false, int tileId = 0)
        {
            var sb = new StringBuilder();
            sb.Append("<tile>\r\n");
            sb.Append("  <visual version=\"3\">\r\n");
            AppendBinding(sb, "TileLarge", image, WrapOne(text), "center", showName, true);
            AppendBinding(sb, "TileWide", image, WrapOne(text), "center", showName, true);
            AppendBinding(sb, "TileMedium", image, WrapOne(text), "center", showName, true);
            AppendBinding(sb, "TileSmall", image, WrapOne(text), "center", false, true);
            sb.Append("  </visual>\r\n");
            sb.Append("</tile>");
            return sb.ToString();
        }
        private static string BuildXmlStealth(string image)
        {
            var sb = new StringBuilder();
            sb.Append("<tile><visual version=\"3\">");
            foreach (var t in new[] { "TileLarge", "TileWide", "TileMedium", "TileSmall" })
            {
                if (string.IsNullOrWhiteSpace(image)) continue;
                string staged = Escape(StageImage(image));
                sb.Append("<binding template=\"").Append(t).Append("\" branding=\"none\">");
                sb.Append("<image placement=\"background\" src=\"").Append(staged).Append("\" hint-overlay=\"0\"/>");
                sb.Append("<image placement=\"peek\" src=\"").Append(staged)
                  .Append("\" hint-crop=\"none\" hint-overlay=\"0\"/>");
                sb.Append("</binding>");
            }
            sb.Append("</visual></tile>");
            return sb.ToString();
        }
        public static string PushStealthCut(string aumid, string image, string tag, int overlay, out string error)
        {
            error = null;
            try
            {
                if (string.IsNullOrWhiteSpace(image)) { error = "没图"; return error; }
                var doc = new XmlDocument();
                doc.LoadXml(BuildXmlStealth(image));
                var u = TileUpdateManager.CreateTileUpdaterForApplication(aumid);
                EnsureQueueOff(aumid, u);
                string useTag = PeekFixedTag
                    ? FixedTagOf(aumid)
                    : (string.IsNullOrWhiteSpace(tag)
                        ? "cut" + System.Threading.Interlocked.Increment(ref _switchTag)
                        : tag);
                u.Update(new TileNotification(doc)
                {
                    Tag = useTag,
                    ExpirationTime = DateTimeOffset.Now.AddDays(1)
                });
                MarkPushed(aumid);
                PlaybackLog.Write("stealth_cut", "tile", TileIdOf(aumid), "tag", useTag,
                    "sameTag", string.IsNullOrWhiteSpace(tag) ? 0 : 1, "uri", StagedUri(image));
                return null;
            }
            catch (Exception ex)
            {
                error = ex.GetType().Name + "：" + ex.Message;
                return error;
            }
        }
        public static bool PushPeek(string aumid, string image, string text, out string error)
        {
            error = null;
            try
            {
                if (string.IsNullOrWhiteSpace(image)) { error = "没图"; return false; }
                string xml = BuildXmlPeek(image, text);
                var doc = new XmlDocument();
                doc.LoadXml(xml);
                var updater = TileUpdateManager.CreateTileUpdaterForApplication(aumid);
                EnsureQueueOff(aumid, updater);
                long tag = System.Threading.Interlocked.Increment(ref _switchTag);
                updater.Update(new TileNotification(doc)
                {
                    Tag = PeekFixedTag ? FixedTagOf(aumid) : ("peek" + tag),
                    ExpirationTime = DateTimeOffset.Now.AddDays(1)
                });
                MarkPushed(aumid);
                PeekLog("PUSH PEEK " + aumid + " tag=peek" + tag + " img=" + image);
                return true;
            }
            catch (Exception ex)
            {
                error = ex.GetType().Name + "：" + ex.Message;
                PeekLog("PUSH PEEK FAIL " + error);
                return false;
            }
        }
        private static long _switchTag;
        public static void SeedSwitchTag(long value)
        {
            System.Threading.Interlocked.Exchange(ref _switchTag, value);
        }
        public static string BuildSingleMediumFrame(string medium, bool showName, int tileHint)
        {
            var sb = new System.Text.StringBuilder();
            sb.Append("<tile><visual version=\"3\">");
            AppendFrameBinding(sb, "TileMedium", medium, false, 0, "cover", null, showName, tileHint);
            sb.Append("</visual></tile>");
            return sb.ToString();
        }
        private static string UniqueFlipTag()
        {
            long n = System.Threading.Interlocked.Increment(ref _switchTag);
            long t = DateTime.UtcNow.Ticks % 100000000L;
            return "fl" + t.ToString() + "_" + (n % 100000L).ToString();
        }
        public static string PushAnimated(string aumid, string image, string mode, int clearDelayMs, string logKind)
        {
            string error;
            try
            {
                if (string.IsNullOrWhiteSpace(image)) return "没图";
                string m = (mode ?? "peek").ToLowerInvariant();
                if (m != "flip" && m != "fade") m = "peek";
                if (clearDelayMs > 0) System.Threading.Thread.Sleep(clearDelayMs);
                bool withPeek = m == "peek";
                string fixedTag = m == "fade" ? "fx" : null;
                if (!PushFrame(aumid, image, withPeek, fixedTag, out error, logKind,
                               m == "peek" ? "PEEK" : (m == "fade" ? "FADE" : "FLIP"))) return error;
                return null;
            }
            catch (Exception ex)
            {
                string err = ex.GetType().Name + "：" + ex.Message;
                PeekLog((logKind ?? "SWITCH") + " FAIL " + err);
                return err;
            }
        }
        public static bool PushPeekFrame(string aumid, string image, out string error, string logKind = "SWITCH")
            => PushFrame(aumid, image, true, null, out error, logKind);
        public static string PushFlipToggle(string aumid,
                                            string large, string wide, string medium, string small,
                                            string oldLarge, string oldWide, string oldMedium, string oldSmall,
                                            string logKind)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(large) && string.IsNullOrWhiteSpace(medium)
                    && string.IsNullOrWhiteSpace(wide) && string.IsNullOrWhiteSpace(small))
                    return "没图";
                string xml = BuildXmlFrameEx(large, wide, medium, small, false,
                                             0, 0, 0, 0, "cover", "cover", "cover", "cover");
                var doc = new XmlDocument();
                doc.LoadXml(xml);
                var updater = TileUpdateManager.CreateTileUpdaterForApplication(aumid);
                try { if (DisableQueueAllCore(updater) && !string.IsNullOrEmpty(aumid)) _queueOffDone[aumid] = 1; } catch { }
                long tag = System.Threading.Interlocked.Increment(ref _switchTag);
                string useTag = "fl" + tag;
                updater.Update(new TileNotification(doc)
                {
                    Tag = useTag,
                    ExpirationTime = DateTimeOffset.Now.AddDays(1)
                });
                MarkPushed(aumid);
                PeekLog((logKind ?? "TOGGLE") + " FLIP " + aumid + " tag=" + useTag
                    + " EX4 L=" + System.IO.Path.GetFileName(large ?? "")
                    + " W=" + System.IO.Path.GetFileName(wide ?? "")
                    + " M=" + System.IO.Path.GetFileName(medium ?? "")
                    + " S=" + System.IO.Path.GetFileName(small ?? ""));
                PlaybackLog.Write("push4", "tile", TileIdOf(aumid), "mode", "FLIP",
                    "tag", useTag, "uriL", StagedUri(large), "uriW", StagedUri(wide),
                    "uriM", StagedUri(medium), "uriS", StagedUri(small),
                    "uriOldM", StagedUri(oldMedium), "why", logKind ?? "TOGGLE");
                return null;
            }
            catch (Exception ex)
            {
                string err = ex.GetType().Name + "：" + ex.Message;
                PeekLog((logKind ?? "TOGGLE") + " FLIP FAIL " + err);
                return err;
            }
        }
        public static int SwitchFlipSettleMs { get; set; } = 500;
        private static readonly System.Collections.Concurrent.ConcurrentDictionary<int, long> _lastSwitchTick
            = new System.Collections.Concurrent.ConcurrentDictionary<int, long>();
        public static long LastSwitchTick(int tileId)
        {
            long v;
            return _lastSwitchTick.TryGetValue(tileId, out v) ? v : 0;
        }
        private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, long> _lastFrameTick
            = new System.Collections.Concurrent.ConcurrentDictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, long> _lastFrameSeq
            = new System.Collections.Concurrent.ConcurrentDictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        private static long _pushSeq;
        private static void MarkPushed(string aumid)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(aumid)) return;
                _lastFrameTick[aumid] = Environment.TickCount64;
                _lastFrameSeq[aumid] = System.Threading.Interlocked.Increment(ref _pushSeq);
            }
            catch { }
        }
        private static long LastPushSeq(string aumid)
        {
            long v;
            if (string.IsNullOrWhiteSpace(aumid)) return 0;
            return _lastFrameSeq.TryGetValue(aumid, out v) ? v : 0;
        }
        private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, System.Threading.SemaphoreSlim> _tileGates
            = new System.Collections.Concurrent.ConcurrentDictionary<string, System.Threading.SemaphoreSlim>(StringComparer.OrdinalIgnoreCase);
        private static System.Threading.SemaphoreSlim GateFor(string aumid)
        {
            string key = aumid ?? "";
            return _tileGates.GetOrAdd(key, delegate { return new System.Threading.SemaphoreSlim(1, 1); });
        }
        public static string PushFlipPair(string aumid,
                                          string oldLarge, string oldWide, string oldMedium, string oldSmall,
                                          string newLarge, string newWide, string newMedium, string newSmall,
                                          bool showName, int tileId, string logKind)
        {
            return PushFlipPairEx(aumid, oldLarge, oldWide, oldMedium, oldSmall,
                newLarge, newWide, newMedium, newSmall, showName, showName, tileId, logKind);
        }
        public static string PushFlipPairEx(string aumid,
                                          string oldLarge, string oldWide, string oldMedium, string oldSmall,
                                          string newLarge, string newWide, string newMedium, string newSmall,
                                          bool oldShowName, bool newShowName, int tileId, string logKind)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(newLarge) && string.IsNullOrWhiteSpace(newMedium)
                    && string.IsNullOrWhiteSpace(newWide) && string.IsNullOrWhiteSpace(newSmall))
                    return "没图";
                int _hint = tileId > 0 ? tileId : TileIdOf(aumid);
                var exp = DateTimeOffset.Now.AddDays(1);
                bool hasOld = !string.IsNullOrWhiteSpace(oldLarge) || !string.IsNullOrWhiteSpace(oldWide)
                    || !string.IsNullOrWhiteSpace(oldMedium) || !string.IsNullOrWhiteSpace(oldSmall);
                string oldXml = hasOld
                    ? BuildXmlFrameEx(oldLarge, oldWide, oldMedium, oldSmall, false,
                        0, 0, 0, 0, "cover", "cover", "cover", "cover", null, oldShowName, _hint)
                    : null;
                string xml = BuildXmlFrameEx(newLarge, newWide, newMedium, newSmall, false,
                    0, 0, 0, 0, "cover", "cover", "cover", "cover", null, newShowName, _hint);
                string baseTag = null;
                string baseErr = null;
                if (hasOld)
                {
                    baseTag = UniqueFlipTag();
                    baseErr = PushTileXml(aumid, oldXml, baseTag, exp);
                    if (baseErr != null)
                    {
                        PlaybackLog.Write("push4", "tile", _hint, "mode", "FLIPBASEFAIL",
                            "tag", baseTag, "why", logKind ?? "TOGGLEPAIR", "error", baseErr);
                        return baseErr;
                    }
                    int gap = Math.Max(0, SwitchFlipSettleMs);
                    if (gap > 0) System.Threading.Thread.Sleep(gap);
                }
                string useTag = UniqueFlipTag();
                string pushErr = PushTileXml(aumid, xml, useTag, exp);
                if (pushErr != null) return pushErr;
                _lastSwitchTick[_hint] = Environment.TickCount64;
                ResetKeptStaged(_hint);
                RememberKeptStaged(_hint, oldLarge);
                RememberKeptStaged(_hint, oldWide);
                RememberKeptStaged(_hint, oldMedium);
                RememberKeptStaged(_hint, oldSmall);
                RememberKeptStaged(_hint, newLarge);
                RememberKeptStaged(_hint, newWide);
                RememberKeptStaged(_hint, newMedium);
                RememberKeptStaged(_hint, newSmall);
                TileCleaner.RequestLocalStateCleanup(_hint);
                PlaybackLog.Write("push4", "tile", tileId > 0 ? tileId : TileIdOf(aumid), "mode", "FLIP",
                    "tag", useTag, "baseTag", baseTag ?? "", "gapMs", hasOld ? Math.Max(0, SwitchFlipSettleMs) : 0,
                    "uriL", StageImageC(newLarge, _hint), "uriW", StageImageC(newWide, _hint),
                    "uriM", StageImageC(newMedium, _hint), "uriS", StageImageC(newSmall, _hint),
                    "uriOldL", StageImageC(oldLarge, _hint), "uriOldW", StageImageC(oldWide, _hint),
                    "uriOldM", StageImageC(oldMedium, _hint), "uriOldS", StageImageC(oldSmall, _hint),
                    "peekLayer", 0, "why", logKind ?? "TOGGLEPAIR");
                return null;
            }
            catch (Exception ex)
            {
                string err = ex.GetType().Name + "：" + ex.Message;
                PlaybackLog.Write("push4", "tile", tileId > 0 ? tileId : TileIdOf(aumid), "mode", "FLIPFAIL",
                    "why", logKind ?? "TOGGLEPAIR", "error", err);
                return err;
            }
        }
        public static string PushToggleFlip(string aumid,
                                            string large, string wide, string medium, string small,
                                            bool showName, int tileId, string logKind)
        {
            return PushFlipPair(aumid, null, null, null, null, large, wide, medium, small,
                showName, tileId, logKind ?? "TOGGLE");
        }
        public static string PushAnimatedEx(string aumid,
                                            string large, string wide, string medium, string small,
                                            string mode, int clearDelayMs, string logKind,
                                            int ovLarge = 0, int ovWide = 0, int ovMedium = 0, int ovSmall = 0,
                                            string fitLarge = "cover", string fitWide = "cover",
                                            string fitMedium = "cover", string fitSmall = "cover",
                                            bool showName = false, int tileHint = 0)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(large) && string.IsNullOrWhiteSpace(medium)
                    && string.IsNullOrWhiteSpace(wide) && string.IsNullOrWhiteSpace(small))
                    return "没图";
                string m = (mode ?? "peek").ToLowerInvariant();
                if (m != "flip" && m != "fade") m = "peek";
                if (clearDelayMs > 0) System.Threading.Thread.Sleep(clearDelayMs);
                bool withPeek = m == "peek";
                string fixedTag = m == "fade" ? "fx" : null;
                string xml = BuildXmlFrameEx(large, wide, medium, small, withPeek,
                                             ovLarge, ovWide, ovMedium, ovSmall,
                                             fitLarge, fitWide, fitMedium, fitSmall, null, showName, tileHint > 0 ? tileHint : TileIdOf(aumid));
                var doc = new XmlDocument();
                doc.LoadXml(xml);
                var updater = TileUpdateManager.CreateTileUpdaterForApplication(aumid);
                EnsureQueueOff(aumid, updater);
                long tag = System.Threading.Interlocked.Increment(ref _switchTag);
                string useTag = (m == "flip" || m == "fade") ? ("sw" + tag) : (PeekFixedTag ? FixedTagOf(aumid) : ("sw" + tag));
                updater.Update(new TileNotification(doc)
                {
                    Tag = useTag,
                    ExpirationTime = DateTimeOffset.Now.AddDays(1)
                });
                MarkPushed(aumid);
                string modeName = m == "peek" ? "PEEK" : (m == "fade" ? "FADE" : "FLIP");
                PeekLog((logKind ?? "SWITCH") + " " + modeName
                    + " " + aumid + " tag=" + useTag + " EX4 L=" + System.IO.Path.GetFileName(large ?? "")
                    + " W=" + System.IO.Path.GetFileName(wide ?? "")
                    + " M=" + System.IO.Path.GetFileName(medium ?? "")
                    + " S=" + System.IO.Path.GetFileName(small ?? ""));
                PlaybackLog.Write("push4", "tile", TileIdOf(aumid), "mode", modeName,
                    "tag", useTag, "uriL", StagedUri(large), "uriW", StagedUri(wide),
                    "uriM", StagedUri(medium), "uriS", StagedUri(small),
                    "why", logKind ?? "SWITCH");
                return null;
            }
            catch (Exception ex)
            {
                string err = ex.GetType().Name + "：" + ex.Message;
                PeekLog((logKind ?? "SWITCH") + " EX4 FAIL " + err);
                return err;
            }
        }
        public static string PushRawAnimated(string aumid, string xml, string mode,
                                             string logKind, int tileId = 0)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(xml)) return "没图";
                string m = (mode ?? "peek").ToLowerInvariant();
                if (m != "flip" && m != "fade" && m != "peek") m = "peek";
                var doc = new XmlDocument();
                doc.LoadXml(xml);
                var updater = TileUpdateManager.CreateTileUpdaterForApplication(aumid);
                EnsureQueueOff(aumid, updater);
                long tag = System.Threading.Interlocked.Increment(ref _switchTag);
                bool withPeek = m == "peek";
                string useTag = withPeek && PeekFixedTag ? FixedTagOf(aumid) : ("sw" + tag);
                updater.Update(new TileNotification(doc)
                {
                    Tag = useTag,
                    ExpirationTime = DateTimeOffset.Now.AddDays(1)
                });
                MarkPushed(aumid);
                string modeName = withPeek ? "PEEK" : (m == "fade" ? "FADE" : "FLIP");
                string peekAttr = xml.IndexOf("placement=\"peek\"", StringComparison.OrdinalIgnoreCase) >= 0 ? "Y" : "N";
                PlaybackLog.Write("push4", "tile", TileIdOf(aumid), "mode", modeName,
                    "tag", useTag, "peekXml", peekAttr, "why", logKind ?? "RAW");
                return null;
            }
            catch (Exception ex)
            {
                string err = ex.GetType().Name + "：" + ex.Message;
                PlaybackLog.Write("push4", "tile", TileIdOf(aumid), "mode", "RAW",
                    "why", logKind ?? "RAW", "error", err);
                return err;
            }
        }
        public static string PushSilentFix(string aumid,
                                           string large, string wide, string medium, string small,
                                           string fixedTag, out string error)
        {
            return PushSilentFix(aumid, large, wide, medium, small, fixedTag, 0, 0, 0, 0, "cover", "cover", "cover", "cover", null, out error);
        }
        public static string PushSilentFix(string aumid,
                                           string large, string wide, string medium, string small,
                                           string fixedTag,
                                           int ovL, int ovW, int ovM, int ovS,
                                           string fitL, string fitW, string fitM, string fitS,
                                           string readyXml, out string error)
        {
            error = null;
            try
            {
                string xml = !string.IsNullOrEmpty(readyXml)
                    ? readyXml
                    : BuildXmlFrameEx(large, wide, medium, small, false,
                        ovL, ovW, ovM, ovS, fitL, fitW, fitM, fitS);
                var doc = new XmlDocument();
                doc.LoadXml(xml);
                var updater = TileUpdateManager.CreateTileUpdaterForApplication(aumid);
                EnsureQueueOff(aumid, updater);
                string tag = string.IsNullOrWhiteSpace(fixedTag)
                    ? (PeekFixedTag ? FixedTagOf(aumid) : "fx" + System.Threading.Interlocked.Increment(ref _switchTag))
                    : fixedTag;
                updater.Update(new TileNotification(doc)
                {
                    Tag = tag,
                    ExpirationTime = DateTimeOffset.Now.AddDays(1)
                });
                MarkPushed(aumid);
                RememberKeptStaged(TileIdOf(aumid), !string.IsNullOrWhiteSpace(medium) ? medium : (large ?? wide ?? small));
                PlaybackLog.Write("silent_fix", "tile", TileIdOf(aumid), "tag", tag,
                    "uri", StagedUri(large ?? wide ?? medium ?? small));
                return null;
            }
            catch (Exception ex)
            {
                error = ex.GetType().Name + "：" + ex.Message;
                return error;
            }
        }
        public class PeekPair
        {
            public string Aumid;
            public string OldImage;
            public string NewImage;
            public int TileId;
            public string Mode = "peek";
            public string ReadyXml;
            public string FrameXml;
        }
        public class FlipItem
        {
            public string Aumid;
            public string NewImage;
            public int TileId;
            public string ReadyXml;
        }
        private static bool IsCancelled(Func<bool> cancelled)
        {
            try { return cancelled != null && cancelled(); }
            catch { return false; }
        }
        private static bool WaitCancelable(int ms, Func<bool> cancelled)
        {
            int left = Math.Max(0, ms);
            while (left > 0)
            {
                if (IsCancelled(cancelled)) return false;
                int step = Math.Min(20, left);
                System.Threading.Thread.Sleep(step);
                left -= step;
            }
            return !IsCancelled(cancelled);
        }
        private static string ExtractSrcs(string xml)
        {
            try
            {
                var list = new List<string>();
                foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(xml ?? "", "src=\"([^\"]+)\""))
                    if (!list.Contains(m.Groups[1].Value)) list.Add(m.Groups[1].Value);
                return string.Join(",", list);
            }
            catch { return ""; }
        }
        private static string PushTileXml(string aumid, string xml, string tag, DateTimeOffset exp)
        {
            var gate = GateFor(aumid);
            bool locked = false;
            try
            {
                gate.Wait();
                locked = true;
                var doc = new XmlDocument();
                doc.LoadXml(xml);
                var updater = TileUpdateManager.CreateTileUpdaterForApplication(aumid);
                EnsureQueueOff(aumid, updater);
                updater.Update(new TileNotification(doc)
                {
                    Tag = tag,
                    ExpirationTime = exp
                });
                MarkPushed(aumid);
                return null;
            }
            catch (Exception ex)
            {
                return ex.GetType().Name + "：" + ex.Message;
            }
            finally
            {
                if (locked) { try { gate.Release(); } catch { } }
            }
        }
        public static string PushFlipBatch(IList<FlipItem> items, out string flipTag, out List<int> failed,
                                           Func<bool> cancelled = null)
        {
            string error = null;
            flipTag = null;
            failed = new List<int>();
            try
            {
                if (items == null || items.Count == 0) return null;
                string run = System.Threading.Interlocked.Increment(ref _switchTag).ToString();
                string runFlipTag = "fl" + run;
                flipTag = runFlipTag;
                var exp = DateTimeOffset.Now.AddDays(1);
                var bad = new SortedSet<int>();
                var badLock = new object();
                var opt = new System.Threading.Tasks.ParallelOptions
                {
                    MaxDegreeOfParallelism = Math.Min(256, Math.Max(1, items.Count))
                };
                Func<int, bool> pushOne = i =>
                {
                    if (cancelled != null && cancelled())
                    {
                        lock (badLock) bad.Add(i);
                        return false;
                    }
                    var it = items[i];
                    if (it == null || string.IsNullOrWhiteSpace(it.Aumid))
                    {
                        lock (badLock) bad.Add(i);
                        return false;
                    }
                    try
                    {
                        string fx = string.IsNullOrEmpty(it.ReadyXml)
                            ? BuildXmlFrame(it.NewImage, false)
                            : it.ReadyXml;
                        if (fx.IndexOf("<binding", StringComparison.Ordinal) < 0)
                        {
                            lock (badLock) bad.Add(i);
                            return false;
                        }
                        string err = PushTileXml(it.Aumid, fx, runFlipTag, exp);
                        if (err != null)
                        {
                            lock (badLock)
                            {
                                if (error == null) error = err;
                                bad.Add(i);
                            }
                            return false;
                        }
                        RememberKeptStaged(it.TileId, it.NewImage);
                        PlaybackLog.Write("pair_step", "run", run, "tile", TileIdOf(it.Aumid),
                            "phase", "flip", "tag", runFlipTag, "uri", StagedUri(it.NewImage), "mode", "flip",
                            "peekLayer", fx.IndexOf("placement=\"peek\"", StringComparison.OrdinalIgnoreCase) >= 0 ? 1 : 0,
                            "srcs", ExtractSrcs(fx));
                        lock (badLock) bad.Remove(i);
                        return true;
                    }
                    catch (Exception ex)
                    {
                        lock (badLock)
                        {
                            if (error == null) error = ex.Message;
                            bad.Add(i);
                        }
                        return false;
                    }
                };
                System.Threading.Tasks.Parallel.For(0, items.Count, opt, i => { pushOne(i); });
                for (int round = 0; round < 3 && bad.Count > 0; round++)
                {
                    if (cancelled != null && cancelled()) break;
                    int[] retry;
                    lock (badLock) retry = new List<int>(bad).ToArray();
                    if (round > 0) System.Threading.Thread.Sleep(15);
                    var retryOpt = new System.Threading.Tasks.ParallelOptions
                    {
                        MaxDegreeOfParallelism = Math.Min(256, Math.Max(1, retry.Length))
                    };
                    System.Threading.Tasks.Parallel.For(0, retry.Length, retryOpt, k => { pushOne(retry[k]); });
                }
                failed = new List<int>(bad);
                PlaybackLog.Write("anim_flip", "run", run, "tiles", items.Count, "failed", failed.Count);
                return failed.Count > 0 ? (error ?? "失败") : null;
            }
            catch (Exception ex)
            {
                failed = new List<int>();
                if (items != null)
                    for (int i = 0; i < items.Count; i++) failed.Add(i);
                return ex.GetType().Name + "：" + ex.Message;
            }
        }
        private static readonly System.Collections.Generic.Dictionary<int, HashSet<string>> _keptStaged =
            new System.Collections.Generic.Dictionary<int, HashSet<string>>();
        private static readonly object _keptLock = new object();
        private static void RememberKeptStaged(int tileId, string newImage)
        {
            try
            {
                if (tileId <= 0 || string.IsNullOrWhiteSpace(newImage)) return;
                string n = "";
                string state = LocalStateFor(tileId);
                bool ok = false;
                if (_normalizeImages)
                {
                    var fi = new FileInfo(newImage);
                    if (!string.IsNullOrEmpty(state) && fi.Exists)
                    {
                        string h = HashName(fi.FullName).ToString("X8");
                        string nn = "n" + h + "_" + fi.Length.ToString("x")
                                  + "_" + fi.LastWriteTimeUtc.Ticks.ToString() + ".png";
                        n = nn;
                        ok = File.Exists(Path.Combine(state, nn));
                    }
                }
                else ok = StageRaw(newImage, state, out n) && !string.IsNullOrEmpty(n);
                if (ok && !string.IsNullOrEmpty(n))
                {
                    lock (_keptLock)
                    {
                        HashSet<string> set;
                        if (!_keptStaged.TryGetValue(tileId, out set))
                        {
                            set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                            _keptStaged[tileId] = set;
                        }
                        set.Add(n);
                    }
                }
            }
            catch { }
        }
        private static System.Collections.Generic.HashSet<string> KeptStagedNames()
        {
            lock (_keptLock)
            {
                var all = new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var set in _keptStaged.Values)
                    foreach (var name in set) all.Add(name);
                return all;
            }
        }
        private static void ResetKeptStaged(int tileId)
        {
            if (tileId <= 0) return;
            lock (_keptLock) { _keptStaged[tileId] = new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase); }
        }
        private static System.Collections.Generic.HashSet<string> KeptStagedFor(int tileId)
        {
            lock (_keptLock)
            {
                System.Collections.Generic.HashSet<string> set;
                if (_keptStaged.TryGetValue(tileId, out set))
                    return new System.Collections.Generic.HashSet<string>(set, StringComparer.OrdinalIgnoreCase);
                return new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);
            }
        }
        public static int PruneTileLocalState(int tileId, int keepNewest, out long freedBytes)
        {
            freedBytes = 0;
            int removed = 0;
            try
            {
                if (tileId <= 0) return 0;
                string state = LocalStateFor(tileId);
                if (string.IsNullOrEmpty(state) || !Directory.Exists(state)) return 0;
                var keep = KeptStagedFor(tileId);
                try
                {
                    var tc = TileContentStore.Load(tileId);
                    string xml = tc != null ? (tc.Xml ?? "") : "";
                    foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(
                        xml, "ms-appdata:///local/([^\"\\<>\\s]+)", System.Text.RegularExpressions.RegexOptions.IgnoreCase))
                    {
                        string n = Uri.UnescapeDataString(m.Groups[1].Value);
                        if (!string.IsNullOrEmpty(n)) keep.Add(Path.GetFileName(n));
                    }
                }
                catch { }
                try
                {
                    var cfg = StudioStore.Load();
                    var t = cfg.Find(tileId);
                    if (t != null)
                    {
                        foreach (string p in new[] { t.Large, t.Wide, t.Medium, t.Small,
                                                     t.StaticLarge, t.StaticWide, t.StaticMedium, t.StaticSmall,
                                                     t.SidebarImage, t.IconSrc })
                        {
                            if (string.IsNullOrWhiteSpace(p)) continue;
                            string lp = p.Trim();
                            if (lp.StartsWith("ms-appdata:", StringComparison.OrdinalIgnoreCase)
                                || lp.StartsWith("http", StringComparison.OrdinalIgnoreCase)) continue;
                            if (lp.StartsWith("file:///", StringComparison.OrdinalIgnoreCase))
                            {
                                try { lp = new Uri(lp).LocalPath; } catch { continue; }
                            }
                            FileInfo fi;
                            try { fi = new FileInfo(lp); } catch { continue; }
                            if (!fi.Exists) continue;
                            string h = HashName(fi.FullName).ToString("X8");
                            keep.Add("n" + h + "_" + fi.Length.ToString("x")
                                + "_" + fi.LastWriteTimeUtc.Ticks.ToString() + ".png");
                            string ext = string.IsNullOrEmpty(fi.Extension) ? ".png" : fi.Extension.ToLowerInvariant();
                            keep.Add("i" + h + "_" + fi.Length.ToString("x")
                                + "_" + fi.LastWriteTimeUtc.Ticks.ToString("x") + ext);
                        }
                    }
                }
                catch { }
                var files = new System.Collections.Generic.List<FileInfo>();
                foreach (var f in new DirectoryInfo(state).GetFiles())
                {
                    if (!f.Name.StartsWith("i", StringComparison.OrdinalIgnoreCase)
                        && !f.Name.StartsWith("n", StringComparison.OrdinalIgnoreCase)) continue;
                    if (f.Name.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase)) continue;
                    files.Add(f);
                }
                files.Sort((a, b) => b.LastWriteTimeUtc.CompareTo(a.LastWriteTimeUtc));
                int budget = Math.Max(0, keepNewest);
                foreach (var f in files)
                {
                    if (keep.Contains(f.Name)) continue;
                    if (budget > 0) { budget--; continue; }
                    try
                    {
                        long len = f.Length;
                        f.Delete();
                        freedBytes += len;
                        removed++;
                    }
                    catch { }
                }
            }
            catch { }
            return removed;
        }
        public static string NewFlipRunTag()
        {
            return "fl" + System.Threading.Interlocked.Increment(ref _switchTag);
        }
        public static bool PushFlipOne(string aumid, string readyXml, string newImage, string runTag,
                                       out string error)
        {
            error = null;
            try
            {
                if (string.IsNullOrWhiteSpace(aumid))
                {
                    error = "没块";
                    return false;
                }
                string fx = string.IsNullOrEmpty(readyXml)
                    ? BuildXmlFrame(newImage, false)
                    : readyXml;
                if (fx.IndexOf("<binding", StringComparison.Ordinal) < 0)
                {
                    error = "图已失效";
                    return false;
                }
                string tag = string.IsNullOrWhiteSpace(runTag) ? NewFlipRunTag() : runTag;
                error = PushTileXml(aumid, fx, tag, DateTimeOffset.Now.AddDays(1));
                if (error != null) return false;
                RememberKeptStaged(TileIdOf(aumid), newImage);
                PlaybackLog.Write("pair_step", "tile", TileIdOf(aumid),
                    "phase", "flip", "tag", tag, "uri", StagedUri(newImage), "mode", "flip_cascade",
                    "peekLayer", fx.IndexOf("placement=\"peek\"", StringComparison.OrdinalIgnoreCase) >= 0 ? 1 : 0,
                    "srcs", ExtractSrcs(fx));
                return true;
            }
            catch (Exception ex)
            {
                error = ex.GetType().Name + "：" + ex.Message;
                return false;
            }
        }
        public static string PushPeekPairBatch(IList<PeekPair> items, int gapMs, int repeats = 4)
        {
            string peekTag;
            List<int> failed;
            return PushPeekBatch(items, gapMs, repeats, false, 0, out peekTag, out failed);
        }
        public static string PushPeekPairBatch(IList<PeekPair> items, int gapMs, int repeats, out string flipTag)
        {
            flipTag = null;
            string peekTag;
            List<int> failed;
            return PushPeekBatch(items, gapMs, repeats, false, 0, out peekTag, out failed);
        }
        public static string PushPeekPairBatch(IList<PeekPair> items, int gapMs, int repeats,
                                               out string flipTag, out string peekTag)
        {
            flipTag = null;
            List<int> failed;
            return PushPeekBatch(items, gapMs, repeats, false, 0, out peekTag, out failed);
        }
        public static string PushPeekPairBatch(IList<PeekPair> items, int gapMs, int repeats,
                                               out string flipTag, out string peekTag, out List<int> failed)
        {
            flipTag = null;
            return PushPeekBatch(items, gapMs, repeats, false, 0, out peekTag, out failed);
        }
        private static string PushPeekFrameAt(PeekPair it, int k, string run, DateTimeOffset exp, string why = null)
        {
            string oldU = string.IsNullOrWhiteSpace(it.OldImage) ? it.NewImage : it.OldImage;
            string xml = !string.IsNullOrWhiteSpace(it.FrameXml)
                ? it.FrameXml
                : BuildXmlPeekPair(oldU, it.NewImage, "", false, PeekBgOverlay);
            if (xml.IndexOf("<binding", StringComparison.Ordinal) < 0) return "图已失效";
            if (string.Equals(it.Mode, "flip", StringComparison.OrdinalIgnoreCase)
                && xml.IndexOf("placement=\"peek\"", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                xml = BuildXmlFrameEx(it.NewImage, it.NewImage, it.NewImage, it.NewImage, false, 0, 0, 0, 0, "cover", "cover", "cover", "cover");
            }
            string tag = it.Mode == "flip"
                ? "fl" + System.Threading.Interlocked.Increment(ref _switchTag)
                : (PeekFixedTag ? FixedTagOf(it.Aumid) : ("ps" + run + "_" + k));
            string err = PushTileXml(it.Aumid, xml, tag, exp);
            if (err != null) return err;
            if (string.IsNullOrEmpty(why))
                PlaybackLog.Write("pair_step", "run", run, "tile", TileIdOf(it.Aumid),
                    "phase", "peek" + k, "tag", tag, "uri", StagedUri(it.NewImage), "mode", "peek",
                    "frame", k, "noQ", DisableQueueOnPush ? 0 : 1, "fixedTag", PeekFixedTag ? 1 : 0);
            else
                PlaybackLog.Write("pair_step", "run", run, "tile", TileIdOf(it.Aumid),
                    "phase", "peek" + k, "tag", tag, "uri", StagedUri(it.NewImage), "mode", "peek",
                    "frame", k, "noQ", DisableQueueOnPush ? 0 : 1, "fixedTag", PeekFixedTag ? 1 : 0,
                    "why", why);
            return null;
        }
        private const string PeekResetXml = "<tile><visual version=\"3\"></visual></tile>";
        private const int PeekResetDelay = 1500;
        private static void PushPeekResetOne(string aumid, string tag, DateTimeOffset exp)
        {
            var gate = GateFor(aumid);
            bool locked = false;
            try
            {
                if (string.IsNullOrWhiteSpace(aumid)) return;
                gate.Wait();
                locked = true;
                var doc = new XmlDocument();
                doc.LoadXml(PeekResetXml);
                var updater = TileUpdateManager.CreateTileUpdaterForApplication(aumid);
                if (!QueueBusyOrRecent(aumid)) EnsureQueueOff(aumid, updater);
                updater.Update(new TileNotification(doc)
                {
                    Tag = tag,
                    ExpirationTime = exp
                });
                MarkPushed(aumid);
            }
            catch { }
            finally
            {
                if (locked) { try { gate.Release(); } catch { } }
            }
        }
        private static void SchedulePeekReset(IList<PeekPair> items, string run, DateTimeOffset exp)
        {
            try
            {
                if (items == null || items.Count == 0) return;
                var copy = new List<PeekPair>(items);
                var seqAt = new long[copy.Count];
                for (int i = 0; i < copy.Count; i++)
                    seqAt[i] = copy[i] == null ? 0 : LastPushSeq(copy[i].Aumid);
                int delay = PeekResetDelay;
                System.Threading.Tasks.Task.Run(() =>
                {
                    try
                    {
                        if (delay > 0) System.Threading.Thread.Sleep(delay);
                        int maxPara = Math.Min(256, Math.Max(1, copy.Count));
                        var opt = new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = maxPara };
                        System.Threading.Tasks.Parallel.For(0, copy.Count, opt, i =>
                        {
                            var it = copy[i];
                            if (it == null) return;
                            string aumid = it.Aumid;
                            bool newer = false;
                            try { newer = LastPushSeq(aumid) != seqAt[i]; }
                            catch { newer = false; }
                            if (newer)
                            {
                                try { App.WriteAlways("[peek-reset] 新推帧已在途，仍补收尾帧 T" + TileIdOf(aumid)); } catch { }
                            }
                            string ferr = PushPeekFinal(it, run, i, 1, exp);
                            if (!string.IsNullOrEmpty(ferr)) { try { App.WriteAlways("[peek-reset] 收尾帧失败 T" + TileIdOf(aumid) + "：" + ferr); } catch { } }
                        });
                    }
                    catch { }
                });
            }
            catch { }
        }
        private static string PushPeekFinal(PeekPair it, string run, int itemIndex, int pass, DateTimeOffset exp)
        {
            string xml = !string.IsNullOrWhiteSpace(it.ReadyXml)
                ? it.ReadyXml
                : BuildXmlPeekPair(it.NewImage, it.NewImage, "", false, 0);
            if (xml.IndexOf("<binding", StringComparison.Ordinal) < 0) return "图已失效";
            if (string.Equals(it.Mode, "flip", StringComparison.OrdinalIgnoreCase)
                && xml.IndexOf("placement=\"peek\"", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                xml = BuildXmlFrameEx(it.NewImage, it.NewImage, it.NewImage, it.NewImage, false, 0, 0, 0, 0, "cover", "cover", "cover", "cover");
            }
            string tag = it.Mode == "flip"
                ? ("fl" + System.Threading.Interlocked.Increment(ref _switchTag))
                : (PeekFixedTag ? FixedTagOf(it.Aumid) : ("pf" + run + "_" + itemIndex));
            string err = PushTileXml(it.Aumid, xml, tag, exp);
            if (err != null) return err;
            PlaybackLog.Write("pair_step", "run", run, "tile", TileIdOf(it.Aumid),
                "phase", "final" + pass, "tag", tag, "uri", StagedUri(it.NewImage), "mode", "peek_final",
                "noQ", DisableQueueOnPush ? 0 : 1, "fixedTag", PeekFixedTag ? 1 : 0);
            return null;
        }
        public static bool PushPeekOne(PeekPair it, string logKind, out string error)
        {
            error = null;
            try
            {
                if (it == null || string.IsNullOrWhiteSpace(it.Aumid) || string.IsNullOrWhiteSpace(it.NewImage))
                {
                    error = "没图";
                    return false;
                }
                string run = System.Threading.Interlocked.Increment(ref _switchTag).ToString();
                var exp = DateTimeOffset.Now.AddDays(1);
                string err = PushPeekFrameAt(it, 0, run, exp, logKind ?? "");
                if (err != null) { error = err; return false; }
                SchedulePeekReset(new[] { it }, run, exp);
                return true;
            }
            catch (Exception ex)
            {
                error = ex.GetType().Name + "：" + ex.Message;
                return false;
            }
        }
        public static bool PushPeekSettle(string aumid, string newImage, out string error)
        {
            return PushPeekSettle(aumid, null, newImage, "settle", out error);
        }
        public static bool PushPeekSettle(string aumid, string settleXml, string newImage,
                                          string logKind, out string error)
        {
            error = null;
            try
            {
                if (string.IsNullOrWhiteSpace(aumid)) { error = "没块"; return false; }
                string xml = settleXml;
                if (string.IsNullOrWhiteSpace(xml) || xml.IndexOf("<binding", StringComparison.Ordinal) < 0)
                {
                    if (string.IsNullOrWhiteSpace(newImage)) { error = "没图"; return false; }
                    xml = BuildXmlPeekPair(newImage, newImage, "", false, 0);
                }
                if (xml.IndexOf("<binding", StringComparison.Ordinal) < 0) { error = "图已失效"; return false; }
                bool xmlPeek = xml.IndexOf("placement=\"peek\"", StringComparison.OrdinalIgnoreCase) >= 0;
                if (xmlPeek)
                {
                    int hint = TileIdOf(aumid);
                    if (!string.IsNullOrWhiteSpace(newImage))
                        xml = BuildXmlFrameEx(newImage, newImage, newImage, newImage, false,
                            0, 0, 0, 0, "cover", "cover", "cover", "cover", null, false, hint);
                    else
                    {
                        xml = BuildXmlFrameExForTile(hint, xml, false);
                        if (xml.IndexOf("placement=\"peek\"", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            error = "图已失效";
                            return false;
                        }
                    }
                }
                string tag = (!PeekFixedTag || xmlPeek)
                    ? ("ps" + System.Threading.Interlocked.Increment(ref _switchTag))
                    : FixedTagOf(aumid);
                error = PushTileXml(aumid, xml, tag, DateTimeOffset.Now.AddDays(1));
                if (error != null) return false;
                PlaybackLog.Write("pair_step", "tile", TileIdOf(aumid), "phase", "settle",
                    "tag", tag, "uri", StagedUri(newImage ?? ""), "why", logKind ?? "settle",
                    "mode", "peek_final", "fixedTag", PeekFixedTag ? 1 : 0);
                return true;
            }
            catch (Exception ex)
            {
                error = ex.GetType().Name + "：" + ex.Message;
                return false;
            }
        }
        public static bool PushStatic(string aumid, string readyXml, string image, string logKind, out string error)
        {
            error = null;
            try
            {
                if (string.IsNullOrWhiteSpace(aumid)) { error = "没块"; return false; }
                string xml = readyXml;
                if (string.IsNullOrWhiteSpace(xml) || xml.IndexOf("<binding", StringComparison.Ordinal) < 0)
                {
                    if (string.IsNullOrWhiteSpace(image)) { error = "没图"; return false; }
                    xml = BuildXmlFrameEx(image, image, image, image, false,
                        0, 0, 0, 0, "cover", "cover", "cover", "cover");
                }
                if (xml.IndexOf("<binding", StringComparison.Ordinal) < 0) { error = "图已失效"; return false; }
                bool xmlPeekS = xml.IndexOf("placement=\"peek\"", StringComparison.OrdinalIgnoreCase) >= 0;
                if (xmlPeekS)
                {
                    int hint = TileIdOf(aumid);
                    if (!string.IsNullOrWhiteSpace(image))
                        xml = BuildXmlFrameEx(image, image, image, image, false,
                            0, 0, 0, 0, "cover", "cover", "cover", "cover", null, false, hint);
                    else
                    {
                        xml = BuildXmlFrameExForTile(hint, xml, false);
                        if (xml.IndexOf("placement=\"peek\"", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            error = "图已失效";
                            return false;
                        }
                    }
                }
                string tag = (!PeekFixedTag || xmlPeekS)
                    ? ("ps" + System.Threading.Interlocked.Increment(ref _switchTag))
                    : FixedTagOf(aumid);
                error = PushTileXml(aumid, xml, tag, DateTimeOffset.Now.AddDays(1));
                if (error != null) return false;
                PlaybackLog.Write("pair_step", "tile", TileIdOf(aumid), "phase", "static",
                    "tag", tag, "uri", StagedUri(image ?? ""), "why", logKind ?? "static",
                    "fixedTag", PeekFixedTag ? 1 : 0);
                return true;
            }
            catch (Exception ex)
            {
                error = ex.GetType().Name + "：" + ex.Message;
                return false;
            }
        }
        public static string PushPeekBatch(IList<PeekPair> items, int gapMs, int repeats,
                                           bool cascade, int cascadeGapMs,
                                           out string peekTag, out List<int> failed,
                                           Func<bool> cancelled = null)
        {
            string error = null;
            peekTag = null;
            failed = new List<int>();
            try
            {
                if (items == null || items.Count == 0) return null;
                if (gapMs < 60) gapMs = 60;
                if (repeats < 1) repeats = 1;
                if (cascadeGapMs < 0) cascadeGapMs = 0;
                string run = System.Threading.Interlocked.Increment(ref _switchTag).ToString();
                peekTag = "ps" + run + "_" + (repeats - 1);
                var exp = DateTimeOffset.Now.AddDays(1);
                var bad = new SortedSet<int>();
                var badLock = new object();
                int maxPara = Math.Min(256, Math.Max(1, items.Count));
                Action<int, string> failedAdd = (i, err) =>
                {
                    lock (badLock)
                    {
                        if (error == null) error = err;
                        bad.Add(i);
                    }
                };
                if (cascade && items.Count > 1)
                {
                    var order = new List<int>();
                    for (int i = 0; i < items.Count; i++)
                    {
                        var it = items[i];
                        if (it == null || string.IsNullOrWhiteSpace(it.Aumid)
                            || string.IsNullOrWhiteSpace(it.NewImage))
                        {
                            failedAdd(i, "没图");
                            continue;
                        }
                        order.Add(i);
                    }
                    order.Sort((a, b) => items[a].TileId.CompareTo(items[b].TileId));
                    int step = Math.Max(60, cascadeGapMs);
                    var events = new List<(long at, int idx, int kind, int pass)>();
                    for (int pos = 0; pos < order.Count; pos++)
                    {
                        int i = order[pos];
                        long baseMs = (long)pos * step;
                        for (int k = 0; k < repeats; k++)
                            events.Add((baseMs + (long)k * gapMs, i, 0, k));
                        long finAt = baseMs + (long)repeats * gapMs;
                        events.Add((finAt, i, 1, 0));
                    }
                    events.Sort((a, b) =>
                    {
                        int c = a.at.CompareTo(b.at);
                        if (c != 0) return c;
                        c = a.idx.CompareTo(b.idx);
                        if (c != 0) return c;
                        return a.kind.CompareTo(b.kind);
                    });
                    var sw = System.Diagnostics.Stopwatch.StartNew();
                    foreach (var ev in events)
                    {
                        long wait = ev.at - sw.ElapsedMilliseconds;
                        if (wait > 0 && !IsCancelled(cancelled))
                        {
                            int left = (int)Math.Min(wait, int.MaxValue);
                            while (left > 0)
                            {
                                if (IsCancelled(cancelled)) break;
                                int sl = Math.Min(20, left);
                                System.Threading.Thread.Sleep(sl);
                                left -= sl;
                            }
                        }
                        var it = items[ev.idx];
                        string err;
                        if (ev.kind == 0)
                        {
                            err = PushPeekFrameAt(it, ev.pass, run, exp);
                            if (err != null) failedAdd(ev.idx, err);
                        }
                        else
                        {
                            err = PushPeekFinal(it, run, ev.idx, ev.pass, exp);
                            if (err != null) failedAdd(ev.idx, err);
                            else lock (badLock) bad.Remove(ev.idx);
                        }
                    }
                }
                else
                {
                    var opt = new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = maxPara };
                    for (int k = 0; k < repeats; k++)
                    {
                        int frame = k;
                        System.Threading.Tasks.Parallel.For(0, items.Count, opt, i =>
                        {
                            var it = items[i];
                            if (it == null || string.IsNullOrWhiteSpace(it.Aumid)
                                || string.IsNullOrWhiteSpace(it.NewImage))
                            {
                                failedAdd(i, "没图");
                                return;
                            }
                            string err = PushPeekFrameAt(it, frame, run, exp);
                            if (err != null) failedAdd(i, err);
                        });
                        if (k < repeats - 1 && !IsCancelled(cancelled))
                            WaitCancelable(gapMs, cancelled);
                    }
                    if (!IsCancelled(cancelled)) WaitCancelable(90, cancelled);
                    if (!IsCancelled(cancelled))
                    {
                        System.Threading.Tasks.Parallel.For(0, items.Count, opt, i =>
                        {
                            var it = items[i];
                            if (it == null || string.IsNullOrWhiteSpace(it.Aumid)
                                || string.IsNullOrWhiteSpace(it.NewImage))
                            {
                                failedAdd(i, "没图");
                                return;
                            }
                            string err = PushPeekFinal(it, run, i, 0, exp);
                            if (err != null) failedAdd(i, err);
                            else lock (badLock) bad.Remove(i);
                        });
                    }
                }
                for (int pass = 0; pass < 3; pass++)
                {
                    int[] retry;
                    lock (badLock) retry = new List<int>(bad).ToArray();
                    if (retry.Length == 0) break;
                    if (pass > 0) System.Threading.Thread.Sleep(25);
                    var retryOpt = new System.Threading.Tasks.ParallelOptions
                    {
                        MaxDegreeOfParallelism = Math.Min(256, Math.Max(1, retry.Length))
                    };
                    System.Threading.Tasks.Parallel.For(0, retry.Length, retryOpt, r =>
                    {
                        int i = retry[r];
                        var it = items[i];
                        if (it == null || string.IsNullOrWhiteSpace(it.Aumid)
                            || string.IsNullOrWhiteSpace(it.NewImage))
                            return;
                        string e;
                        if (PushPeekSettle(it.Aumid, it.NewImage, out e))
                            lock (badLock) bad.Remove(i);
                    });
                }
                failed = new List<int>(bad);
                PlaybackLog.Write("anim_peek", "run", run, "tiles", items.Count, "cascade", cascade ? 1 : 0,
                    "cascadeGapMs", cascadeGapMs, "repeats", repeats, "gapMs", gapMs, "failed", failed.Count);
                return failed.Count > 0 ? (error ?? "失败") : null;
            }
            catch (Exception ex)
            {
                failed = new List<int>();
                if (items != null)
                    for (int i = 0; i < items.Count; i++) failed.Add(i);
                return ex.GetType().Name + "：" + ex.Message;
            }
        }
        public static string PushPeekOnce(IList<PeekPair> items, int holdMs, bool cascade, int cascadeGapMs,
                                          out string peekTag, out List<int> failed,
                                          Func<bool> cancelled = null)
        {
            string error = null;
            peekTag = null;
            failed = new List<int>();
            try
            {
                if (items == null || items.Count == 0) return null;
                if (holdMs < 60) holdMs = 60;
                if (holdMs > 3000) holdMs = 3000;
                if (cascadeGapMs < 0) cascadeGapMs = 0;
                string run = System.Threading.Interlocked.Increment(ref _switchTag).ToString();
                peekTag = "ps" + run + "_0";
                var exp = DateTimeOffset.Now.AddDays(1);
                var bad = new SortedSet<int>();
                var badLock = new object();
                int maxPara = Math.Min(256, Math.Max(1, items.Count));
                Action<int, string> failedAdd = (i, err) =>
                {
                    lock (badLock)
                    {
                        if (error == null) error = err;
                        bad.Add(i);
                    }
                };
                Func<int, string> framePush = i =>
                {
                    var it = items[i];
                    if (it == null || string.IsNullOrWhiteSpace(it.Aumid)
                        || string.IsNullOrWhiteSpace(it.NewImage))
                    {
                        failedAdd(i, "没图");
                        return "没图";
                    }
                    string err = PushPeekFrameAt(it, 0, run, exp);
                    if (err != null) failedAdd(i, err);
                    return err;
                };
                if (cascade && items.Count > 1)
                {
                    var order = new List<int>();
                    for (int i = 0; i < items.Count; i++)
                    {
                        var it = items[i];
                        if (it == null || string.IsNullOrWhiteSpace(it.Aumid)
                            || string.IsNullOrWhiteSpace(it.NewImage))
                        {
                            failedAdd(i, "没图");
                            continue;
                        }
                        order.Add(i);
                    }
                    order.Sort((a, b) => items[a].TileId.CompareTo(items[b].TileId));
                    int step = Math.Max(60, cascadeGapMs);
                    var sw = System.Diagnostics.Stopwatch.StartNew();
                    for (int pos = 0; pos < order.Count; pos++)
                    {
                        long at = (long)pos * step;
                        long wait = at - sw.ElapsedMilliseconds;
                        if (wait > 0 && !IsCancelled(cancelled))
                        {
                            int left = (int)Math.Min(wait, int.MaxValue);
                            while (left > 0)
                            {
                                if (IsCancelled(cancelled)) break;
                                int sl = Math.Min(15, left);
                                System.Threading.Thread.Sleep(sl);
                                left -= sl;
                            }
                        }
                        if (IsCancelled(cancelled)) break;
                        framePush(order[pos]);
                    }
                }
                else
                {
                    var opt = new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = maxPara };
                    System.Threading.Tasks.Parallel.For(0, items.Count, opt, i => framePush(i));
                }
                for (int pass = 1; pass <= 2; pass++)
                {
                    int[] retry;
                    lock (badLock) retry = new List<int>(bad).ToArray();
                    if (retry.Length == 0) break;
                    if (IsCancelled(cancelled)) break;
                    System.Threading.Thread.Sleep(25);
                    var retryOpt = new System.Threading.Tasks.ParallelOptions
                    {
                        MaxDegreeOfParallelism = Math.Min(256, Math.Max(1, retry.Length))
                    };
                    System.Threading.Tasks.Parallel.For(0, retry.Length, retryOpt, r =>
                    {
                        int i = retry[r];
                        var it = items[i];
                        if (it == null || string.IsNullOrWhiteSpace(it.Aumid)
                            || string.IsNullOrWhiteSpace(it.NewImage))
                            return;
                        string e = PushPeekFrameAt(it, pass, run, exp, "retry");
                        if (e == null)
                            lock (badLock) bad.Remove(i);
                    });
                }
                failed = new List<int>(bad);
                List<PeekPair> sent;
                lock (badLock)
                {
                    sent = new List<PeekPair>(items.Count);
                    for (int i = 0; i < items.Count; i++)
                        if (!bad.Contains(i) && items[i] != null) sent.Add(items[i]);
                }
                SchedulePeekReset(sent, run, exp);
                PlaybackLog.Write("anim_peek", "run", run, "tiles", items.Count, "cascade", cascade ? 1 : 0,
                    "cascadeGapMs", cascadeGapMs, "repeats", 1, "gapMs", holdMs, "failed", failed.Count);
                return failed.Count > 0 ? (error ?? "失败") : null;
            }
            catch (Exception ex)
            {
                failed = new List<int>();
                if (items != null)
                    for (int i = 0; i < items.Count; i++) failed.Add(i);
                return ex.GetType().Name + "：" + ex.Message;
            }
        }
        private static string PushPeekBatchLegacy(IList<PeekPair> items, int gapMs, int repeats,
                                           bool cascade, int cascadeGapMs,
                                           out string peekTag, out List<int> failed,
                                           Func<bool> cancelled = null)
        {
            string error = null;
            peekTag = null;
            failed = new List<int>();
            try
            {
                if (items == null || items.Count == 0) return null;
                if (gapMs < 60) gapMs = 60;
                if (repeats < 1) repeats = 1;
                if (cascadeGapMs < 0) cascadeGapMs = 0;
                string run = System.Threading.Interlocked.Increment(ref _switchTag).ToString();
                peekTag = "ps" + run + "_" + (repeats - 1);
                var exp = DateTimeOffset.Now.AddDays(1);
                var bad = new SortedSet<int>();
                var badLock = new object();
                int maxPara = Math.Min(256, Math.Max(1, items.Count));
                if (cascade && items.Count > 1)
                {
                    var order = new List<int>();
                    for (int i = 0; i < items.Count; i++) order.Add(i);
                    order.Sort((a, b) =>
                    {
                        int ta = items[a] != null ? items[a].TileId : int.MaxValue;
                        int tb = items[b] != null ? items[b].TileId : int.MaxValue;
                        return ta.CompareTo(tb);
                    });
                    var opt = new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = maxPara };
                    System.Threading.Tasks.Parallel.For(0, order.Count, opt, pos =>
                    {
                        int i = order[pos];
                        int delay = pos * Math.Max(60, cascadeGapMs);
                        if (!IsCancelled(cancelled)) WaitCancelable(delay, cancelled);
                        var it = items[i];
                        if (it == null || string.IsNullOrWhiteSpace(it.Aumid)
                            || string.IsNullOrWhiteSpace(it.NewImage))
                        {
                            lock (badLock) bad.Add(i);
                            return;
                        }
                        for (int k = 0; k < repeats; k++)
                        {
                            string err = PushPeekFrameAt(it, k, run, exp);
                            if (err != null)
                            {
                                lock (badLock)
                                {
                                    if (error == null) error = err;
                                    bad.Add(i);
                                }
                            }
                            else
                            {
                                lock (badLock) bad.Remove(i);
                            }
                            if (k < repeats - 1 && !IsCancelled(cancelled))
                                WaitCancelable(gapMs, cancelled);
                        }
                        string ferr = PushPeekFinal(it, run, i, 0, exp);
                        if (ferr != null)
                        {
                            lock (badLock)
                            {
                                if (error == null) error = ferr;
                                bad.Add(i);
                            }
                        }
                        else
                        {
                            lock (badLock) bad.Remove(i);
                        }
                        if (!IsCancelled(cancelled) && WaitCancelable(80, cancelled))
                        {
                            string ferr2 = PushPeekFinal(it, run, i, 1, exp);
                            if (ferr2 != null)
                            {
                                lock (badLock)
                                {
                                    if (error == null) error = ferr2;
                                    bad.Add(i);
                                }
                            }
                            else
                            {
                                lock (badLock) bad.Remove(i);
                            }
                        }
                    });
                }
                else
                {
                    for (int k = 0; k < repeats; k++)
                    {
                        var opt = new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = maxPara };
                        System.Threading.Tasks.Parallel.For(0, items.Count, opt, i =>
                        {
                            var it = items[i];
                            if (it == null || string.IsNullOrWhiteSpace(it.Aumid)
                                || string.IsNullOrWhiteSpace(it.NewImage))
                            {
                                lock (badLock) bad.Add(i);
                                return;
                            }
                            string err = PushPeekFrameAt(it, k, run, exp);
                            if (err != null)
                            {
                                lock (badLock)
                                {
                                    if (error == null) error = err;
                                    bad.Add(i);
                                }
                            }
                            else
                            {
                                lock (badLock) bad.Remove(i);
                            }
                        });
                        if (k < repeats - 1 && !IsCancelled(cancelled))
                            WaitCancelable(gapMs, cancelled);
                    }
                    bool stopped = IsCancelled(cancelled);
                    var optFinal = new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = maxPara };
                    System.Threading.Tasks.Parallel.For(0, items.Count, optFinal, i =>
                    {
                        var it = items[i];
                        if (it == null || string.IsNullOrWhiteSpace(it.Aumid)
                            || string.IsNullOrWhiteSpace(it.NewImage))
                        {
                            lock (badLock) bad.Add(i);
                            return;
                        }
                        string ferr = PushPeekFinal(it, run, i, 0, exp);
                        if (ferr != null)
                        {
                            lock (badLock)
                            {
                                if (error == null) error = ferr;
                                bad.Add(i);
                            }
                        }
                        else
                        {
                            lock (badLock) bad.Remove(i);
                        }
                    });
                    if (!stopped && WaitCancelable(80, cancelled))
                    {
                        System.Threading.Tasks.Parallel.For(0, items.Count, optFinal, i =>
                        {
                            var it = items[i];
                            if (it == null || string.IsNullOrWhiteSpace(it.Aumid)
                                || string.IsNullOrWhiteSpace(it.NewImage))
                            {
                                lock (badLock) bad.Add(i);
                                return;
                            }
                            string ferr = PushPeekFinal(it, run, i, 1, exp);
                            if (ferr != null)
                            {
                                lock (badLock)
                                {
                                    if (error == null) error = ferr;
                                    bad.Add(i);
                                }
                            }
                        });
                    }
                }
                for (int pass = 0; pass < 3; pass++)
                {
                    int[] retry;
                    lock (badLock) retry = new List<int>(bad).ToArray();
                    if (retry.Length == 0) break;
                    var retryOpt = new System.Threading.Tasks.ParallelOptions
                    {
                        MaxDegreeOfParallelism = Math.Min(256, Math.Max(1, retry.Length))
                    };
                    System.Threading.Tasks.Parallel.For(0, retry.Length, retryOpt, r =>
                    {
                        int i = retry[r];
                        var it = items[i];
                        if (it == null || string.IsNullOrWhiteSpace(it.Aumid)
                            || string.IsNullOrWhiteSpace(it.NewImage))
                            return;
                        string e;
                        if (PushPeekSettle(it.Aumid, it.NewImage, out e))
                            lock (badLock) bad.Remove(i);
                    });
                }
                failed = new List<int>(bad);
                PlaybackLog.Write("anim_peek", "run", run, "tiles", items.Count, "cascade", cascade ? 1 : 0,
                    "cascadeGapMs", cascadeGapMs, "repeats", repeats, "gapMs", gapMs, "failed", failed.Count);
                return failed.Count > 0 ? (error ?? "失败") : null;
            }
            catch (Exception ex)
            {
                failed = new List<int>();
                if (items != null)
                    for (int i = 0; i < items.Count; i++) failed.Add(i);
                return ex.GetType().Name + "：" + ex.Message;
            }
        }
        public static string PushPeekTwoStepBatch(IList<PeekPair> items, int stepGapMs, out string error)
        {
            error = null;
            string err = null;
            try
            {
                if (items == null || items.Count == 0) { error = "没块"; return error; }
                int gap = stepGapMs < 60 ? 60 : (stepGapMs > 2000 ? 2000 : stepGapMs);
                var exp = DateTimeOffset.Now.AddDays(1);
                int intra = _peekIntraMs < 0 ? 0 : (_peekIntraMs > 200 ? 200 : _peekIntraMs);
                if (intra == 0) intra = 40;
                foreach (var it in items)
                {
                    try
                    {
                        string oldU = string.IsNullOrWhiteSpace(it.OldImage) ? it.NewImage : it.OldImage;
                        string tag = PeekFixedTag
                            ? FixedTagOf(it.Aumid)
                            : ("p2" + System.Threading.Interlocked.Increment(ref _switchTag));
                        var doc = new XmlDocument();
                        doc.LoadXml(BuildXmlPeekPair(oldU, it.NewImage, "", false, PeekBgOverlay));
                        var u = TileUpdateManager.CreateTileUpdaterForApplication(it.Aumid);
                        MaybeDisableQueue(it.Aumid, u);
                        u.Update(new TileNotification(doc) { Tag = tag, ExpirationTime = exp });
                        MarkPushed(it.Aumid);
                    }
                    catch (Exception ex) { err = ex.Message; }
                    if (intra > 0) System.Threading.Thread.Sleep(intra);
                }
                System.Threading.Thread.Sleep(gap);
                const int PinPasses = 4;
                for (int pass = 0; pass < PinPasses; pass++)
                {
                    foreach (var it in items)
                    {
                        try
                        {
                            string tag = PeekFixedTag
                                ? FixedTagOf(it.Aumid)
                                : ("f" + System.Threading.Interlocked.Increment(ref _switchTag));
                            var doc = new XmlDocument();
                            doc.LoadXml(BuildXmlFrame(it.NewImage, false));
                            var u = TileUpdateManager.CreateTileUpdaterForApplication(it.Aumid);
                            u.Update(new TileNotification(doc) { Tag = tag, ExpirationTime = exp });
                            MarkPushed(it.Aumid);
                        }
                        catch (Exception ex) { err = ex.Message; }
                        if (intra > 0) System.Threading.Thread.Sleep(intra);
                    }
                    System.Threading.Thread.Sleep(Math.Max(250, gap / 2));
                }
                PlaybackLog.Write("peek_anim_pin", "tiles", items.Count, "gap", gap,
                    "intra", intra, "fixedTag", PeekFixedTag ? 1 : 0, "pinPasses", PinPasses);
                return err;
            }
            catch (Exception ex)
            {
                error = ex.GetType().Name + "：" + ex.Message;
                return error;
            }
        }
        public static string PushPeekTwoStep(string aumid, string oldImage, string newImage,
                                             int stepGapMs, out string error)
        {
            error = null;
            try
            {
                if (string.IsNullOrWhiteSpace(newImage)) { error = "没图"; return error; }
                int gap = stepGapMs < 150 ? 150 : (stepGapMs > 1200 ? 1200 : stepGapMs);
                var u = TileUpdateManager.CreateTileUpdaterForApplication(aumid);
                MaybeDisableQueue(aumid, u);
                string tag = PeekFixedTag
                    ? FixedTagOf(aumid)
                    : ("p2" + System.Threading.Interlocked.Increment(ref _switchTag));
                var exp = DateTimeOffset.Now.AddDays(1);
                string oldU = string.IsNullOrWhiteSpace(oldImage) ? newImage : oldImage;
                var d1 = new XmlDocument();
                d1.LoadXml(BuildXmlPeekPair(oldU, newImage, "", false, PeekBgOverlay));
                u.Update(new TileNotification(d1) { Tag = tag, ExpirationTime = exp });
                MarkPushed(aumid);
                System.Threading.Thread.Sleep(gap);
                var d2 = new XmlDocument();
                d2.LoadXml(BuildXmlPeekPair(newImage, newImage, "", false, 0));
                u.Update(new TileNotification(d2) { Tag = tag, ExpirationTime = exp });
                MarkPushed(aumid);
                System.Threading.Thread.Sleep(gap);
                var d3 = new XmlDocument();
                d3.LoadXml(BuildXmlPeekPair(newImage, newImage, "", false, 0));
                u.Update(new TileNotification(d3) { Tag = tag, ExpirationTime = exp });
                MarkPushed(aumid);
                PlaybackLog.Write("peek2step", "tile", TileIdOf(aumid), "tag", tag,
                    "old", StagedUri(oldU), "new", StagedUri(newImage), "gap", gap);
                return null;
            }
            catch (Exception ex)
            {
                error = ex.GetType().Name + "：" + ex.Message;
                return error;
            }
        }
        private static int _peekIntraMs = 0;
        public static int PeekIntraMs { get => _peekIntraMs; set => _peekIntraMs = value; }
        public static bool PeekFixedTag { get; set; } = true;
        public static string FixedTagOf(string aumid) => "T" + TileIdOf(aumid);
        public static void PrimeClear(string aumid, int clearDelayMs, out string error)
        {
            error = null;
            try
            {
                var updater = TileUpdateManager.CreateTileUpdaterForApplication(aumid);
                DisableQueueAll(updater);
                updater.Clear();
                if (clearDelayMs > 0) System.Threading.Thread.Sleep(clearDelayMs);
            }
            catch (Exception ex)
            {
                error = ex.GetType().Name + "：" + ex.Message;
                PeekLog("PRIME CLEAR FAIL " + error);
            }
        }
        public static void PrimePeekEx(string aumid, string large, string wide, string medium, string small,
                                       out string error, string mode = "peek")
        {
            error = PushAnimatedEx(aumid, large, wide, medium, small, mode, 0, "PRIME");
            PeekLog("PRIME EX4 " + aumid + " mode=" + mode + " ok=" + (error == null));
        }
        public static string PushPlain(string aumid, string image, string logKind, out string error)
        {
            error = null;
            try
            {
                if (string.IsNullOrWhiteSpace(image)) { error = "没图"; return error; }
                string px = BuildXmlFrame(image, false);
                if (px.IndexOf("<binding", StringComparison.Ordinal) < 0) { error = "图已失效"; return error; }
                var doc = new XmlDocument();
                doc.LoadXml(px);
                var u = TileUpdateManager.CreateTileUpdaterForApplication(aumid);
                EnsureQueueOff(aumid, u);
                string tag = PeekFixedTag ? FixedTagOf(aumid) : ("fx" + TileIdOf(aumid));
                u.Update(new TileNotification(doc)
                {
                    Tag = tag,
                    ExpirationTime = DateTimeOffset.Now.AddDays(1)
                });
                MarkPushed(aumid);
                PlaybackLog.Write("push", "tile", TileIdOf(aumid), "mode", "PLAIN",
                    "tag", tag, "uri", StagedUri(image), "why", logKind ?? "cascade", "peekLayer", false);
                return null;
            }
            catch (Exception ex)
            {
                error = ex.GetType().Name + "：" + ex.Message;
                return error;
            }
        }
        public static bool DisableQueueOnPush { get; set; } = true;
        private static void MaybeDisableQueue(string aumid, TileUpdater updater)
        {
            EnsureQueueOff(aumid, updater);
        }
        private static bool PushFrame(string aumid, string image, bool withPeek, string fixedTag,
                                      out string error, string logKind, string animLabel = null)
        {
            error = null;
            try
            {
                if (string.IsNullOrWhiteSpace(image)) { error = "没图"; return false; }
                string xml = withPeek ? BuildXmlPeek(image, "") : BuildXmlFrame(image);
                var doc = new XmlDocument();
                doc.LoadXml(xml);
                var updater = TileUpdateManager.CreateTileUpdaterForApplication(aumid);
                EnsureQueueOff(aumid, updater);
                long tag = System.Threading.Interlocked.Increment(ref _switchTag);
                string useTag = !withPeek ? ("sw" + tag) : (PeekFixedTag ? FixedTagOf(aumid) : (fixedTag ?? ("sw" + tag)));
                updater.Update(new TileNotification(doc)
                {
                    Tag = useTag,
                    ExpirationTime = DateTimeOffset.Now.AddDays(1)
                });
                MarkPushed(aumid);
                PeekLog((logKind ?? "SWITCH") + " " + (animLabel ?? (withPeek ? "PEEK" : "FLIP")) + " " + aumid
                    + " tag=" + useTag + " img=" + image
                    + " peek=" + (xml.Contains("placement=\"peek\"") ? "Y" : "N"));
                PlaybackLog.Write("push", "tile", TileIdOf(aumid), "mode", animLabel ?? (withPeek ? "PEEK" : "FLIP"),
                    "tag", useTag, "uri", StagedUri(image), "src", image, "why", logKind ?? "SWITCH",
                    "peekLayer", xml.Contains("placement=\"peek\""));
                return true;
            }
            catch (Exception ex)
            {
                error = ex.GetType().Name + "：" + ex.Message;
                PeekLog((logKind ?? "SWITCH") + " FRAME FAIL " + error);
                return false;
            }
        }
        public static void PrimePeek(string aumid, string image, out string error, string mode = "peek")
        {
            error = null;
            try
            {
                error = PushAnimated(aumid, image, mode, 0, "PRIME");
                PeekLog("PRIME " + aumid + " mode=" + mode + " ok=" + (error == null) + " img=" + image);
            }
            catch (Exception ex)
            {
                error = ex.GetType().Name + "：" + ex.Message;
                PeekLog("PRIME FAIL " + error);
            }
        }
        public static string BuildXmlPeekPair(string oldImage, string newImage, string text,
                                              bool showName = false, int bgOverlay = 0, int tileId = 0)
        {
            var sb = new StringBuilder();
            sb.Append("<tile>\r\n");
            sb.Append("  <visual version=\"3\">\r\n");
            AppendBindingPeek(sb, "TileLarge", oldImage, newImage, WrapOne(text), "center", showName, bgOverlay);
            AppendBindingPeek(sb, "TileWide", oldImage, newImage, WrapOne(text), "center", showName, bgOverlay);
            AppendBindingPeek(sb, "TileMedium", oldImage, newImage, WrapOne(text), "center", showName, bgOverlay);
            AppendBindingPeek(sb, "TileSmall", oldImage, newImage, WrapOne(text), "center", false, bgOverlay);
            sb.Append("  </visual>\r\n");
            sb.Append("</tile>");
            return sb.ToString();
        }
        private static void AppendBindingPeek(StringBuilder sb, string template,
                                              string oldImage, string newImage,
                                              IList<TileTextLine> lines, string align,
                                              bool showName, int bgOverlay)
        {
            string a = align == "left" || align == "right" ? align : "center";
            var effective = new List<TileTextLine>();
            if (lines != null)
                foreach (var l in lines)
                    if (!string.IsNullOrWhiteSpace(l.Text)) effective.Add(l);
            bool hasNew = !string.IsNullOrWhiteSpace(newImage);
            bool hasOld = !string.IsNullOrWhiteSpace(oldImage);
            if (!hasNew && effective.Count == 0 && !showName) return;
            sb.Append("    <binding template=\"").Append(template).Append("\"");
            sb.Append(" branding=\"").Append(showName && template != "TileSmall" ? "name" : "none").Append("\"");
            sb.Append(">\r\n");
            if (hasNew)
            {
                string stagedNew = Escape(StageImage(newImage));
                string stagedBg = hasOld ? Escape(StageImage(oldImage)) : stagedNew;
                int ov = bgOverlay < 0 ? 0 : (bgOverlay > 100 ? 100 : bgOverlay);
                sb.Append("      <image src=\"").Append(stagedBg)
                  .Append("\" placement=\"background\"");
                if (ov > 0) sb.Append(" hint-overlay=\"").Append(ov).Append("\"");
                sb.Append(" />\r\n");
                sb.Append("      <image src=\"").Append(stagedNew)
                  .Append("\" placement=\"peek\" hint-crop=\"none\" hint-overlay=\"0\" />\r\n");
            }
            foreach (var l in effective)
            {
                sb.Append("      <text hint-style=\"").Append(l.Style)
                  .Append("\" hint-wrap=\"true\" hint-align=\"").Append(a).Append("\">")
                  .Append(Escape(l.Text)).Append("</text>\r\n");
            }
            sb.Append("    </binding>\r\n");
        }
        private static void AppendBinding(StringBuilder sb, string template, string image,
                                          IList<TileTextLine> lines, string align = "center",
                                          bool showName = false, bool peek = false)
        {
            bool hasImage = !string.IsNullOrWhiteSpace(image);
            string a = align == "left" || align == "right" ? align : "center";
            var effective = new List<TileTextLine>();
            if (lines != null)
                foreach (var l in lines)
                    if (!string.IsNullOrWhiteSpace(l.Text)) effective.Add(l);
            if (!hasImage && effective.Count == 0 && !showName) return;
            sb.Append("    <binding template=\"").Append(template).Append("\"");
            sb.Append(" branding=\"").Append(showName && template != "TileSmall" ? "name" : "none").Append("\"");
            sb.Append(">\r\n");
            if (hasImage)
            {
                string staged = Escape(StageImage(image));
                sb.Append("      <image src=\"").Append(staged)
                  .Append("\" placement=\"background\"");
                int bgOv = PeekBgOverlay < 0 ? 0 : (PeekBgOverlay > 100 ? 100 : PeekBgOverlay);
                if (peek && bgOv > 0) sb.Append(" hint-overlay=\"").Append(bgOv).Append("\"");
                sb.Append(" />\r\n");
                if (peek)
                    sb.Append("      <image src=\"").Append(staged)
                      .Append("\" placement=\"peek\" hint-overlay=\"0\" hint-crop=\"none\" />\r\n");
            }
            foreach (var l in effective)
            {
                sb.Append("      <text hint-style=\"").Append(l.Style)
                  .Append("\" hint-wrap=\"true\" hint-align=\"").Append(a).Append("\">")
                  .Append(Escape(l.Text)).Append("</text>\r\n");
            }
            sb.Append("    </binding>\r\n");
        }
        private const int NormalizeSize = 310;
        private static readonly object ConvertLock = new object();
        private static volatile bool _normalizeImages = false;
        public static bool NormalizeImages { get => _normalizeImages; set => _normalizeImages = value; }
        public static int PeekBgOverlay { get; set; } = 0;
        private static string _fallbackImg;
        private static string FallbackUri()
        {
            return FallbackUriFor(0);
        }
        private static string FallbackUriFor(int tileId)
        {
            try
            {
                string state = tileId > 0 ? LocalStateFor(tileId) : PackageLocalState();
                if (string.IsNullOrEmpty(state))
                {
                    string p0 = Path.Combine(AsciiStageDir(), "fallback_empty.png");
                    if (!File.Exists(p0) || new FileInfo(p0).Length <= 0) WriteTransparentPng(p0);
                    return ToUri(p0);
                }
                string p = Path.Combine(state, "fallback_empty.png");
                if (!File.Exists(p) || new FileInfo(p).Length <= 0) WriteTransparentPng(p);
                return "ms-appdata:///local/" + Path.GetFileName(p);
            }
            catch { return ""; }
        }
        private static void WriteTransparentPng(string path)
        {
            string tmp = path + "." + System.Threading.Interlocked.Increment(ref _stageSeq) + ".tmp";
            using (var bmp = new System.Drawing.Bitmap(512, 512,
                       System.Drawing.Imaging.PixelFormat.Format32bppArgb))
            {
                bmp.Save(tmp, System.Drawing.Imaging.ImageFormat.Png);
            }
            File.Move(tmp, path, true);
        }
        private static int _stageSeq;
        private static string StageImage(string localPath) { return StageImageC(localPath, TileHintOfPath(localPath)); }
        private static int TileHintOfPath(string localPath)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(localPath)) return 0;
                string s = localPath.Replace('/', '\\');
                for (int i = s.Length - 2; i >= 1; i--)
                {
                    if (s[i] != 'T') continue;
                    if (s[i - 1] != '\\') continue;
                    int j = i + 1, id = 0; bool any = false;
                    while (j < s.Length && char.IsDigit(s[j])) { id = id * 10 + (s[j] - '0'); j++; any = true; }
                    if (any && j < s.Length && s[j] == '\\' && id > 0) return id;
                }
            }
            catch { }
            return 0;
        }
        private static string StageImageC(string localPath, int tileIdHint)
        {
            if (string.IsNullOrWhiteSpace(localPath)) return "";
            if (localPath.StartsWith("ms-appdata:", StringComparison.OrdinalIgnoreCase)
                || localPath.StartsWith("file:///", StringComparison.OrdinalIgnoreCase)
                || localPath.StartsWith("http", StringComparison.OrdinalIgnoreCase))
                return localPath;
            try
            {
                var src = new FileInfo(localPath);
                try
                {
                    string localState = tileIdHint > 0 ? LocalStateFor(tileIdHint) : PackageLocalState();
                    if (!string.IsNullOrEmpty(localState))
                    {
                        if (_normalizeImages)
                        {
                            string normalizedName = TryNormalizedName(src, localState);
                            if (normalizedName != null)
                                return "ms-appdata:///local/" + normalizedName;
                        }
                        string name;
                        if (StageRaw(localPath, localState, out name))
                            return "ms-appdata:///local/" + name;
                    }
                }
                catch { }
                string root = AsciiStageDir();
                string name2;
                if (StageRaw(localPath, root, out name2))
                    return ToUri(Path.Combine(root, name2));
                try { App.WriteKey("图片暂存失败：" + localPath); } catch { }
                return FallbackUri();
            }
            catch (Exception ex)
            {
                try { App.WriteKey("图片暂存异常：" + localPath + " " + ex.Message); } catch { }
                return FallbackUri();
            }
        }
        private static bool StageRaw(string sourcePath, string dir, out string name)
        {
            name = null;
            string tmp = null;
            for (int attempt = 0; attempt < 6; attempt++)
            {
                try
                {
                    var fi = new FileInfo(sourcePath);
                    long len = fi.Length;
                    long ticks = fi.LastWriteTimeUtc.Ticks;
                    string ext = string.IsNullOrEmpty(fi.Extension) ? ".png" : fi.Extension.ToLowerInvariant();
                    string pathHash = HashName(fi.FullName).ToString("X8");
                    string n = "i" + pathHash
                               + "_" + len.ToString("x") + "_" + ticks.ToString("x") + ext;
                    string dest = Path.Combine(dir, n);
                    var dst = new FileInfo(dest);
                    if (dst.Exists && dst.Length == len && dst.LastWriteTimeUtc.Ticks == ticks)
                    {
                        name = n;
                        return true;
                    }
                    if (len <= 0)
                    {
                        System.Threading.Thread.Sleep(40);
                        continue;
                    }
                    tmp = dest + "." + System.Threading.Interlocked.Increment(ref _stageSeq).ToString() + ".tmp";
                    using (var input = new FileStream(sourcePath, FileMode.Open, FileAccess.Read,
                               FileShare.ReadWrite | FileShare.Delete))
                    using (var output = new FileStream(tmp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    {
                        input.CopyTo(output);
                        output.Flush();
                    }
                    var after = new FileInfo(sourcePath);
                    if (after.Length != len || after.LastWriteTimeUtc.Ticks != ticks)
                    {
                        try { File.Delete(tmp); } catch { }
                        tmp = null;
                        continue;
                    }
                    File.Move(tmp, dest, true);
                    tmp = null;
                    name = n;
                    return true;
                }
                catch
                {
                    if (tmp != null)
                    {
                        try { File.Delete(tmp); } catch { }
                        tmp = null;
                    }
                    System.Threading.Thread.Sleep(60 << attempt);
                }
            }
            return false;
        }
        private static string TryNormalizedName(FileInfo src, string localState)
        {
            try
            {
                string hash = HashName(src.FullName).ToString("X8");
                string name = "n" + hash + "_" + src.Length.ToString("x")
                            + "_" + src.LastWriteTimeUtc.Ticks.ToString() + ".png";
                string dest = Path.Combine(localState, name);
                var dst = new FileInfo(dest);
                if (dst.Exists && dst.Length > 0) return name;
                lock (ConvertLock)
                {
                    if (File.Exists(dest) && new FileInfo(dest).Length > 0) return name;
                    if (!NormalizeToPng(src.FullName, dest)) return null;
                    CleanupStaleConverted(localState, hash, name);
                }
                return name;
            }
            catch { return null; }
        }
        private static void CleanupStaleRaw(string dir, string pathHash, string keepName)
        {
            try
            {
                string prefix = "i" + pathHash + "_";
                foreach (string f in Directory.GetFiles(dir, prefix + "*"))
                {
                    string n = Path.GetFileName(f);
                    if (string.Equals(n, keepName, StringComparison.OrdinalIgnoreCase)) continue;
                    try { File.Delete(f); } catch { }
                }
            }
            catch { }
        }
        public static int PruneLocalStateCache(int maxFiles, out long freedBytes)
        {
            freedBytes = 0;
            int removed = 0;
            try
            {
                try
                {
                    if (StudioPack.UseSmallPacks)
                    {
                        foreach (var t in StudioStore.Load().Tiles)
                            removed += PruneOneLocalState(LocalStateFor(t.Id), maxFiles, ref freedBytes);
                        return removed;
                    }
                }
                catch { }
                string localState = PackageLocalState();
                removed += PruneOneLocalState(localState, maxFiles, ref freedBytes);
            }
            catch { }
            return removed;
        }
        private static int PruneOneLocalState(string localState, int maxFiles, ref long freedBytes)
        {
            int removed = 0;
            if (string.IsNullOrEmpty(localState) || !Directory.Exists(localState)) return 0;
            var all = new DirectoryInfo(localState).GetFiles();
            var files = new System.Collections.Generic.List<FileInfo>();
            foreach (var f in all)
                if (f.Name.StartsWith("i", StringComparison.OrdinalIgnoreCase)
                    || f.Name.StartsWith("n", StringComparison.OrdinalIgnoreCase))
                    files.Add(f);
            if (files.Count <= maxFiles) return 0;
            var keep = KeptStagedNames();
            files.Sort((a, b) => b.LastWriteTimeUtc.CompareTo(a.LastWriteTimeUtc));
            int budget = Math.Max(0, maxFiles);
            foreach (var f in files)
            {
                if (budget > 0) { budget--; continue; }
                if (keep.Contains(f.Name)) continue;
                try
                {
                    long len = f.Length;
                    f.Delete();
                    freedBytes += len;
                    removed++;
                }
                catch { }
            }
            return removed;
        }
        private static void CleanupStaleConverted(string localState, string hash, string keepName)
        {
            try
            {
                foreach (string f in Directory.GetFiles(localState, "n*.png"))
                {
                    string n = Path.GetFileName(f);
                    if (n == keepName) continue;
                    if (n.Length > 10 && n.StartsWith("n" + hash + "_", StringComparison.Ordinal))
                    {
                        try { File.Delete(f); } catch { }
                    }
                }
            }
            catch { }
        }
        private static bool NormalizeToPng(string srcPath, string destPath)
        {
            Bitmap canvas = null;
            try
            {
                using (var img = ImageDecode.Load(srcPath))
                {
                    if (img == null) return false;
                    canvas = new Bitmap(NormalizeSize, NormalizeSize, PixelFormat.Format32bppArgb);
                    using (var g = Graphics.FromImage(canvas))
                    {
                        g.Clear(Color.Transparent);
                        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        g.SmoothingMode = SmoothingMode.HighQuality;
                        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                        int sw = img.Width, sh = img.Height;
                        if (sw <= 0 || sh <= 0) return false;
                        float scale = Math.Min((float)NormalizeSize / sw, (float)NormalizeSize / sh);
                        int dw = Math.Max(1, (int)Math.Round(sw * scale));
                        int dh = Math.Max(1, (int)Math.Round(sh * scale));
                        g.DrawImage(img, new Rectangle((NormalizeSize - dw) / 2, (NormalizeSize - dh) / 2, dw, dh));
                    }
                }
                string tmp = destPath + "." + System.Threading.Interlocked.Increment(ref _stageSeq) + ".tmp";
                canvas.Save(tmp, ImageFormat.Png);
                canvas.Dispose();
                canvas = null;
                File.Move(tmp, destPath, true);
                return true;
            }
            catch
            {
                return false;
            }
            finally
            {
                if (canvas != null) canvas.Dispose();
            }
        }
        private static readonly string _localStateDir = InitLocalState();
        private static string InitLocalState()
        {
            try
            {
                string family = StudioPack.UseSmallPacks
                    ? StudioPack.TilePackageName(1) + "_" + CertHash
                    : StudioPack.PackageName + "_" + CertHash;
                string dir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "Packages", family, "LocalState");
                Directory.CreateDirectory(dir);
                return dir;
            }
            catch { return null; }
        }
        private static string PackageLocalState() => _localStateDir;
        private static readonly string _asciiStageDir = InitAsciiStageDir();
        private static string InitAsciiStageDir()
        {
            var candidates = new List<string>();
            try
            {
                string pub = Environment.GetEnvironmentVariable("PUBLIC");
                if (!string.IsNullOrWhiteSpace(pub))
                    candidates.Add(Path.Combine(pub, "TTTTileStudio", "tiles"));
            }
            catch { }
            try
            {
                string common = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
                if (!string.IsNullOrWhiteSpace(common))
                    candidates.Add(Path.Combine(common, "TTTTileStudio", "tiles"));
            }
            catch { }
            foreach (string c in candidates)
            {
                try { Directory.CreateDirectory(c); return c; }
                catch { }
            }
            string fallback = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "TTTTileStudio", "tiles");
            try { Directory.CreateDirectory(fallback); } catch { }
            return fallback;
        }
        private static string AsciiStageDir() => _asciiStageDir;
        private static uint HashName(string s)
        {
            unchecked
            {
                uint h = 2166136261;
                foreach (char c in s) { h ^= c; h *= 16777619; }
                return h;
            }
        }
        public static string ToUri(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return "";
            if (path.StartsWith("file:///", StringComparison.OrdinalIgnoreCase)) return path;
            string p = path.Replace('\\', '/');
            var sb = new StringBuilder("file:///");
            foreach (char c in p)
            {
                if (c < 128 && (char.IsLetterOrDigit(c) || c == '/' || c == ':'
                                || c == '.' || c == '-' || c == '_' || c == '~'))
                {
                    sb.Append(c);
                }
                else
                {
                    foreach (byte b in Encoding.UTF8.GetBytes(c.ToString()))
                        sb.Append('%').Append(b.ToString("X2"));
                }
            }
            return sb.ToString();
        }
        private static string Escape(string s)
        {
            return (s ?? "")
                .Replace("&", "&amp;")
                .Replace("<", "&lt;")
                .Replace(">", "&gt;")
                .Replace("\"", "&quot;");
        }
    }
}

