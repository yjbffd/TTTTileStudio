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

        public const string CertHash = "970eqkhg1n02c";

        public static string Aumid(string packageName, int tileId)
        {
            return packageName + "_" + CertHash + "!Tile" + tileId;
        }

        public static bool Push(string aumid, string large, string wide, string medium, string small,
                                string text, out string error, bool showName = false)
        {
            return PushReplace(aumid, large, wide, medium, small, text, out error, showName);
        }

        private static DateTime _pkgCacheAt = DateTime.MinValue;
        private static string _pkgCacheName = "";
        private static bool _pkgCacheValue;

        public static bool IsPackageInstalled(string packageName)
        {
            if (string.Equals(_pkgCacheName, packageName, StringComparison.Ordinal)
                && (DateTime.Now - _pkgCacheAt).TotalSeconds < 2)
                return _pkgCacheValue;
            bool found = false;
            try
            {
                var pm = new Windows.Management.Deployment.PackageManager();
                foreach (var p in pm.FindPackagesForUser(string.Empty))
                    if (p.Id.Name == packageName) { found = true; break; }
            }
            catch { }
            _pkgCacheName = packageName ?? "";
            _pkgCacheValue = found;
            _pkgCacheAt = DateTime.Now;
            return found;
        }

        public static void InvalidatePackageCache()
        {
            _pkgCacheAt = DateTime.MinValue;
            _pkgCacheName = "";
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
                DisableQueueAll(updater);
                updater.Update(new TileNotification(doc) { Tag = tag });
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
                DisableQueueAll(updater);
                updater.Update(new TileNotification(doc) { Tag = sharedTag });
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
                string xml = BuildXml(large, wide, medium, small, text, showName);
                var doc = new XmlDocument();
                doc.LoadXml(xml);
                var updater = TileUpdateManager.CreateTileUpdaterForApplication(aumid);
                DisableQueueAll(updater);
                updater.Update(new TileNotification(doc) { Tag = FixedTagOf(aumid) });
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
            try { updater.EnableNotificationQueue(false); } catch { }
            try { updater.EnableNotificationQueueForSquare150x150(false); } catch { }
            try { updater.EnableNotificationQueueForWide310x150(false); } catch { }
            try { updater.EnableNotificationQueueForSquare310x310(false); } catch { }
        }

        public static void PeekLog(string s) { }

        public static string PeekLogSnapshot() { return ""; }

        public static string StagedUri(string image)
        {
            try { return StageImage(image); } catch { return ""; }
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
            try
            {
                var updater = TileUpdateManager.CreateTileUpdaterForApplication(aumid);
                updater.Clear();

                await Task.Delay(300);

                updater.EnableNotificationQueue(true);
                updater.EnableNotificationQueueForSquare150x150(true);
                updater.EnableNotificationQueueForWide310x150(true);
                updater.EnableNotificationQueueForSquare310x310(true);

                int n = images == null ? 0 : Math.Min(5, images.Count);
                int gen = (int)(DateTime.UtcNow.Ticks % 100000);
                for (int i = 0; i < n; i++)
                {
                    string src = StageImage(images[i]);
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
                    PeekLog("UPDATE " + tag + " " + src
                        + " peek=" + (xml.Contains("placement=\"peek\"") ? "Y" : "N")
                        + " bg=" + (xml.Contains("placement=\"background\"") ? "Y" : "N"));
                }
                PeekLog("QUEUE DONE gen=" + gen + " n=" + n);
                return null;
            }
            catch (Exception ex)
            {
                PeekLog("QUEUE FAIL " + ex.GetType().Name + " " + ex.Message);
                return ex.GetType().Name + "：" + ex.Message;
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

        public static string BuildXmlFrameEx(string large, string wide, string medium, string small,
                                             bool peek = false,
                                             int overlayLarge = 0, int overlayWide = 0,
                                             int overlayMedium = 0, int overlaySmall = 0,
                                             string fitLarge = "cover", string fitWide = "cover",
                                             string fitMedium = "cover", string fitSmall = "cover")
        {
            var sb = new StringBuilder();
            sb.Append("<tile><visual version=\"3\">");
            AppendFrameBinding(sb, "TileLarge", large, peek, overlayLarge, fitLarge);
            AppendFrameBinding(sb, "TileWide", wide, peek, overlayWide, fitWide);
            AppendFrameBinding(sb, "TileMedium", medium, peek, overlayMedium, fitMedium);
            AppendFrameBinding(sb, "TileSmall", small, peek, overlaySmall, fitSmall);
            sb.Append("</visual></tile>");
            return sb.ToString();
        }

        private static void AppendFrameBinding(StringBuilder sb, string template, string src,
                                               bool peek, int overlay, string fit)
        {
            if (string.IsNullOrWhiteSpace(src)) return;
            string staged = Escape(StageImage(src));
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

                DisableQueueAll(updater);
                updater.Clear();
                return true;
            }
            catch (Exception ex)
            {
                error = ex.GetType().Name + "：" + ex.Message;
                return false;
            }
        }

        public static string BuildXml(string large, string wide, string medium, string small, string text,
                                      bool showName = false)
        {
            return BuildXmlEx(large, wide, medium, small, text, text, text, text, showName);
        }

        public static string BuildXmlEx(string large, string wide, string medium, string small,
                                        string tLarge, string tWide, string tMedium, string tSmall,
                                        bool showName = false)
        {
            return BuildXmlEx(large, wide, medium, small,
                WrapOne(tLarge), WrapOne(tWide), WrapOne(tMedium), WrapOne(tSmall),
                "center", "center", "center", "center", showName);
        }

        public static string BuildXmlEx(string large, string wide, string medium, string small,
                                        IList<TileTextLine> tLarge, IList<TileTextLine> tWide,
                                        IList<TileTextLine> tMedium, IList<TileTextLine> tSmall,
                                        string alignLarge = "center", string alignWide = "center",
                                        string alignMedium = "center", string alignSmall = "center",
                                        bool showName = false)
        {
            var sb = new StringBuilder();
            sb.Append("<tile>\r\n");
            sb.Append("  <visual version=\"3\">\r\n");
            AppendBinding(sb, "TileLarge", large, tLarge, alignLarge, showName);
            AppendBinding(sb, "TileWide", wide, tWide, alignWide, showName);
            AppendBinding(sb, "TileMedium", medium, tMedium, alignMedium, showName);
            AppendBinding(sb, "TileSmall", small, tSmall, alignSmall, showName);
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

        public static string BuildXmlPeek(string image, string text, bool showName = false)
        {
            var sb = new StringBuilder();
            sb.Append("<tile>\r\n");
            sb.Append("  <visual version=\"3\">\r\n");
            AppendBinding(sb, "TileLarge", image, WrapOne(text), "center", false, true);
            AppendBinding(sb, "TileWide", image, WrapOne(text), "center", false, true);
            AppendBinding(sb, "TileMedium", image, WrapOne(text), "center", false, true);
            AppendBinding(sb, "TileSmall", image, WrapOne(text), "center", showName, true);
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
                DisableQueueAll(u);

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
                DisableQueueAll(updater);

                long tag = System.Threading.Interlocked.Increment(ref _switchTag);
                updater.Update(new TileNotification(doc)
                {
                    Tag = PeekFixedTag ? FixedTagOf(aumid) : ("peek" + tag),
                    ExpirationTime = DateTimeOffset.Now.AddDays(1)
                });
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

        public static string PushAnimated(string aumid, string image, string mode, int clearDelayMs, string logKind)
        {
            string error;
            try
            {
                if (string.IsNullOrWhiteSpace(image)) return "没图";
                string m = (mode ?? "peek").ToLowerInvariant();
                if (m != "flip" && m != "fade") m = "peek";   // 老配置残留 none 也按 peek，保证一定有动画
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

        public static string PushAnimatedEx(string aumid,
                                            string large, string wide, string medium, string small,
                                            string mode, int clearDelayMs, string logKind,
                                            int ovLarge = 0, int ovWide = 0, int ovMedium = 0, int ovSmall = 0,
                                            string fitLarge = "cover", string fitWide = "cover",
                                            string fitMedium = "cover", string fitSmall = "cover")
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
                                             fitLarge, fitWide, fitMedium, fitSmall);

                var doc = new XmlDocument();
                doc.LoadXml(xml);
                var updater = TileUpdateManager.CreateTileUpdaterForApplication(aumid);
                DisableQueueAll(updater);
                long tag = System.Threading.Interlocked.Increment(ref _switchTag);
                string useTag = PeekFixedTag ? FixedTagOf(aumid) : (fixedTag ?? ("sw" + tag));
                updater.Update(new TileNotification(doc)
                {
                    Tag = useTag,
                    ExpirationTime = DateTimeOffset.Now.AddDays(1)
                });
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

        public static string PushSilentFix(string aumid,
                                           string large, string wide, string medium, string small,
                                           string fixedTag, out string error)
        {
            error = null;
            try
            {
                string xml = BuildXmlFrameEx(large, wide, medium, small, false,
                    0, 0, 0, 0, "cover", "cover", "cover", "cover");
                var doc = new XmlDocument();
                doc.LoadXml(xml);
                var updater = TileUpdateManager.CreateTileUpdaterForApplication(aumid);
                DisableQueueAll(updater);

                string tag = string.IsNullOrWhiteSpace(fixedTag)
                    ? "fx" + System.Threading.Interlocked.Increment(ref _switchTag)
                    : fixedTag;
                updater.Update(new TileNotification(doc)
                {
                    Tag = tag,
                    ExpirationTime = DateTimeOffset.Now.AddDays(1)
                });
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
        }

        public static string PushPeekPairBatch(IList<PeekPair> items, int gapMs, int repeats = 4)
        {
            string ignored;
            return PushPeekPairBatch(items, gapMs, repeats, out ignored);
        }

        public static string PushPeekPairBatch(IList<PeekPair> items, int gapMs, int repeats, out string flipTag)
        {
            string ignored;
            return PushPeekPairBatch(items, gapMs, repeats, out flipTag, out ignored);
        }

        public static string PushPeekPairBatch(IList<PeekPair> items, int gapMs, int repeats,
                                               out string flipTag, out string peekTag)
        {
            string error = null;
            flipTag = null;
            peekTag = null;
            try
            {
                if (items == null || items.Count == 0) return null;
                if (gapMs < 60) gapMs = 60;
                if (repeats < 1) repeats = 1;
                var opt = new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = 16 };
                int flipCount = 0, peekCount = 0;
                foreach (var it in items) { if (it.Mode == "flip") flipCount++; else peekCount++; }

                string run = System.Threading.Interlocked.Increment(ref _switchTag).ToString();
                string runFlipTag = "fl" + run;
                flipTag = runFlipTag;
                if (flipCount > 0)
                {
                    string xmlAll = null;
                    bool sameXml = true;
                    foreach (var it in items)
                    {
                        if (it.Mode != "flip") continue;
                        string fx = string.IsNullOrEmpty(it.ReadyXml)
                            ? BuildXmlFrame(it.NewImage, false)
                            : it.ReadyXml;
                        if (xmlAll == null) xmlAll = fx;
                        else if (fx != xmlAll) { sameXml = false; break; }
                    }
                    if (sameXml && xmlAll != null)
                    {
                        var docAll = new XmlDocument();
                        docAll.LoadXml(xmlAll);
                        var optAll = new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = 16 };
                        Action sendAll = () =>
                        {
                            System.Threading.Tasks.Parallel.ForEach(items, optAll, it =>
                            {
                                if (it.Mode != "flip") return;
                                try
                                {
                                    var u = TileUpdateManager.CreateTileUpdaterForApplication(it.Aumid);
                                    DisableQueueAll(u);
                                    var doc = new XmlDocument();
                                    doc.LoadXml(xmlAll);
                                    u.Update(new TileNotification(doc)
                                    {
                                        Tag = runFlipTag,
                                        ExpirationTime = DateTimeOffset.Now.AddDays(1)
                                    });
                                    PlaybackLog.Write("pair_step", "run", run, "tile", TileIdOf(it.Aumid),
                                        "phase", "flip", "tag", runFlipTag, "uri", StagedUri(it.NewImage), "mode", "flip");
                                }
                                catch (Exception ex)
                                {
                                    System.Threading.Interlocked.CompareExchange(ref error, ex.Message, null);
                                }
                            });
                        };
                        sendAll();
                        // 同一份 XML + 同一个 Tag 在翻转落定后再推一次：
                        // 已到位的块画面零变化（同 Tag 原地替换、不重播动画），
                        // 只把被 Shell 排到后面的底部一两块纠正过来。
                        if (error == null)
                        {
                            System.Threading.Thread.Sleep(250);
                            sendAll();
                        }
                        return error;
                    }
                }





                if (gapMs > 0) System.Threading.Thread.Sleep(gapMs);



                if (flipCount > 0)
                {
                    System.Threading.Tasks.Parallel.ForEach(items, opt, it =>
                    {
                        if (it.Mode != "flip") return;
                        try
                        {
                            string fx = string.IsNullOrEmpty(it.ReadyXml)
                                ? BuildXmlFrame(it.NewImage, false)
                                : it.ReadyXml;
                            if (fx.IndexOf("<binding", StringComparison.Ordinal) < 0) return;
                            var doc = new XmlDocument();
                            doc.LoadXml(fx);
                            var u = TileUpdateManager.CreateTileUpdaterForApplication(it.Aumid);
                            DisableQueueAll(u);
                            string flipTagUse = "fl" + run;
                            u.Update(new TileNotification(doc)
                            {
                                Tag = flipTagUse,
                                ExpirationTime = DateTimeOffset.Now.AddDays(1)
                            });
                            PlaybackLog.Write("pair_step", "run", run, "tile", TileIdOf(it.Aumid),
                                "phase", "flip", "tag", flipTagUse, "uri", StagedUri(it.NewImage), "mode", "flip");
                        }
                        catch (Exception ex)
                        {
                            System.Threading.Interlocked.CompareExchange(ref error, ex.Message, null);
                        }
                    });
                }


                if (peekCount > 0)
                {
                    string lastTag = null;
                    for (int k = 0; k < repeats; k++)
                    {
                        int kk = k;
                        string tagK = "ps" + run + "_" + k;
                        if (k == repeats - 1) lastTag = tagK;
                        System.Threading.Tasks.Parallel.ForEach(items, opt, it =>
                        {
                            if (it.Mode == "flip") return;
                            try
                            {
                                var doc = new XmlDocument();
                                doc.LoadXml(BuildXmlPeekPair(it.OldImage, it.NewImage, "", false, PeekBgOverlay));
                                var u = TileUpdateManager.CreateTileUpdaterForApplication(it.Aumid);
                                MaybeDisableQueue(u);
                                string useTag = PeekFixedTag ? FixedTagOf(it.Aumid) : tagK;
                                u.Update(new TileNotification(doc)
                                {
                                    Tag = useTag,
                                    ExpirationTime = DateTimeOffset.Now.AddDays(1)
                                });
                                PlaybackLog.Write("pair_step", "run", run, "tile", TileIdOf(it.Aumid),
                                    "phase", "peek" + kk, "tag", useTag,
                                    "uri", StagedUri(it.NewImage), "mode", "peek", "frame", kk,
                                    "noQ", DisableQueueOnPush ? 0 : 1,
                                    "fixedTag", PeekFixedTag ? 1 : 0);
                            }
                            catch (Exception ex)
                            {
                                System.Threading.Interlocked.CompareExchange(ref error, ex.Message, null);
                            }
                        });
                        if (k < repeats - 1) System.Threading.Thread.Sleep(gapMs);
                    }
                    peekTag = lastTag;
                }
                PeekLog("ANIMPAIR flip=" + flipCount + " peek=" + peekCount + " repeats=" + repeats + " gap=" + gapMs + "ms");
                PlaybackLog.Write("anim_pair", "run", run, "flip", flipCount, "peek", peekCount,
                    "repeats", repeats, "gapMs", gapMs);
                return error;
            }
            catch (Exception ex) { return ex.GetType().Name + "：" + ex.Message; }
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
                if (intra == 0) intra = 40;   // 0 会让 8 块挤在同一毫秒，Shell 只处理两三块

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
                        MaybeDisableQueue(u);
                        u.Update(new TileNotification(doc) { Tag = tag, ExpirationTime = exp });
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
                MaybeDisableQueue(u);
                string tag = PeekFixedTag
                    ? FixedTagOf(aumid)
                    : ("p2" + System.Threading.Interlocked.Increment(ref _switchTag));
                var exp = DateTimeOffset.Now.AddDays(1);

                string oldU = string.IsNullOrWhiteSpace(oldImage) ? newImage : oldImage;

                var d1 = new XmlDocument();
                d1.LoadXml(BuildXmlPeekPair(oldU, newImage, "", false, PeekBgOverlay));
                u.Update(new TileNotification(d1) { Tag = tag, ExpirationTime = exp });

                System.Threading.Thread.Sleep(gap);

                var d2 = new XmlDocument();
                d2.LoadXml(BuildXmlPeekPair(newImage, newImage, "", false, 0));
                u.Update(new TileNotification(d2) { Tag = tag, ExpirationTime = exp });

                System.Threading.Thread.Sleep(gap);

                var d3 = new XmlDocument();
                d3.LoadXml(BuildXmlPeekPair(newImage, newImage, "", false, 0));
                u.Update(new TileNotification(d3) { Tag = tag, ExpirationTime = exp });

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
                DisableQueueAll(u);
                string tag = PeekFixedTag ? FixedTagOf(aumid) : ("fx" + TileIdOf(aumid));
                u.Update(new TileNotification(doc)
                {
                    Tag = tag,
                    ExpirationTime = DateTimeOffset.Now.AddDays(1)
                });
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

        private static void MaybeDisableQueue(TileUpdater updater)
        {
            if (DisableQueueOnPush) DisableQueueAll(updater);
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
                DisableQueueAll(updater);
                long tag = System.Threading.Interlocked.Increment(ref _switchTag);
                string useTag = PeekFixedTag ? FixedTagOf(aumid) : (fixedTag ?? ("sw" + tag));
                updater.Update(new TileNotification(doc)
                {
                    Tag = useTag,
                    ExpirationTime = DateTimeOffset.Now.AddDays(1)
                });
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
                                              bool showName = false, int bgOverlay = 0)
        {
            var sb = new StringBuilder();
            sb.Append("<tile>\r\n");
            sb.Append("  <visual version=\"3\">\r\n");
            AppendBindingPeek(sb, "TileLarge", oldImage, newImage, WrapOne(text), "center", false, bgOverlay);
            AppendBindingPeek(sb, "TileWide", oldImage, newImage, WrapOne(text), "center", false, bgOverlay);
            AppendBindingPeek(sb, "TileMedium", oldImage, newImage, WrapOne(text), "center", false, bgOverlay);
            AppendBindingPeek(sb, "TileSmall", oldImage, newImage, WrapOne(text), "center", showName, bgOverlay);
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
            try
            {
                if (_fallbackImg == null || !File.Exists(_fallbackImg))
                {
                    string p = Path.Combine(AsciiStageDir(), "fallback.png");
                    if (!File.Exists(p))
                    {
                        using (var bmp = new System.Drawing.Bitmap(512, 512,
                                   System.Drawing.Imaging.PixelFormat.Format32bppArgb))
                        {
                            using (var g = System.Drawing.Graphics.FromImage(bmp))
                                g.Clear(System.Drawing.Color.FromArgb(43, 43, 49));
                            bmp.Save(p, System.Drawing.Imaging.ImageFormat.Png);
                        }
                    }
                    _fallbackImg = p;
                }
                return ToUri(_fallbackImg);
            }
            catch { return ""; }
        }

        private static string StageImage(string localPath)
        {
            if (string.IsNullOrWhiteSpace(localPath)) return "";
            if (localPath.StartsWith("ms-appdata:", StringComparison.OrdinalIgnoreCase)
                || localPath.StartsWith("file:///", StringComparison.OrdinalIgnoreCase)
                || localPath.StartsWith("http", StringComparison.OrdinalIgnoreCase))
                return localPath;

            bool ascii = true;
            foreach (char c in localPath) { if (c >= 128) { ascii = false; break; } }

            if (ascii) return File.Exists(localPath) ? ToUri(localPath) : FallbackUri();

            try
            {
                var src = new FileInfo(localPath);
                if (!src.Exists) return FallbackUri();

                try
                {
                    string localState = PackageLocalState();
                    if (!string.IsNullOrEmpty(localState))
                    {

                        if (_normalizeImages)
                        {
                            string normalizedName = TryNormalizedName(src, localState);
                            if (normalizedName != null)
                                return "ms-appdata:///local/" + normalizedName;
                        }

                        string ext = string.IsNullOrEmpty(src.Extension) ? ".png" : src.Extension.ToLowerInvariant();
                        string name = "i" + HashName(localPath).ToString("X8") + ext;
                        string dest = Path.Combine(localState, name);
                        var dst = new FileInfo(dest);
                        if (!dst.Exists || src.Length != dst.Length || src.LastWriteTimeUtc > dst.LastWriteTimeUtc)
                            File.Copy(localPath, dest, true);
                        return "ms-appdata:///local/" + name;
                    }
                }
                catch { }

                string root = AsciiStageDir();
                string ext2 = string.IsNullOrEmpty(src.Extension) ? ".png" : src.Extension.ToLowerInvariant();
                string name2 = "i" + HashName(localPath).ToString("X8") + ext2;
                string fallbackDest = Path.Combine(root, name2);
                var fb = new FileInfo(fallbackDest);
                if (!fb.Exists || src.Length != fb.Length || src.LastWriteTimeUtc > fb.LastWriteTimeUtc)
                    File.Copy(localPath, fallbackDest, true);

                return ToUri(fallbackDest);
            }
            catch
            {
                return FallbackUri();
            }
        }

        private static string TryNormalizedName(FileInfo src, string localState)
        {
            try
            {
                string hash = HashName(src.FullName).ToString("X8");
                string name = "n" + hash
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
                using (var fs = new FileStream(srcPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (var img = Image.FromStream(fs, false, false))
                {
                    canvas = new Bitmap(NormalizeSize, NormalizeSize, PixelFormat.Format32bppArgb);
                    using (var g = Graphics.FromImage(canvas))
                    {
                        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        g.SmoothingMode = SmoothingMode.HighQuality;
                        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                        int sw = img.Width, sh = img.Height;
                        float scale = Math.Max((float)NormalizeSize / sw, (float)NormalizeSize / sh);
                        int dw = (int)Math.Ceiling(sw * scale), dh = (int)Math.Ceiling(sh * scale);
                        g.DrawImage(img, new Rectangle((NormalizeSize - dw) / 2, (NormalizeSize - dh) / 2, dw, dh));
                    }
                }
                string tmp = destPath + ".tmp";
                canvas.Save(tmp, ImageFormat.Png);
                canvas.Dispose();
                canvas = null;
                if (File.Exists(destPath)) File.Delete(destPath);
                File.Move(tmp, destPath);
                return true;
            }
            catch
            {
                return false;
            }
            finally
            {
                if (canvas != null) canvas.Dispose();

                try { if (File.Exists(destPath + ".tmp")) File.Delete(destPath + ".tmp"); } catch { }
            }
        }

        private static readonly string _localStateDir = InitLocalState();

        private static string InitLocalState()
        {
            try
            {
                string family = StudioPack.PackageName + "_" + CertHash;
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
            string[] candidates =
            {
                @"C:\Users\Public\TTTTileStudio\tiles",
                @"C:\ProgramData\TTTTileStudio\tiles"
            };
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

