using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Threading;
using Windows.Data.Xml.Dom;
using Windows.UI.Notifications;

namespace TTTTileStudio
{
    public static class PeekAnimator
    {
        public const int Size = 320;

        public static int FrameMs = 150;

        public static int Frames = 10;

        private static readonly object ComposeLock = new object();

        private static string LocalStateDir => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Packages", StudioPack.PackageName + "_" + TilePusher.CertHash, "LocalState");

        public static string Play(string aumid, string fromPath, string toPath, int frames, int frameMs)
        {
            string run = (DateTime.UtcNow.Ticks % 100000000).ToString("D8");
            string dir = Path.Combine(StudioStore.DataDir, "anim", run);
            System.Collections.Generic.List<string> files = null;
            try
            {
                string toLocal = ToLocal(toPath);
                string fromLocal = ToLocal(fromPath);
                if (toLocal == null || !File.Exists(toLocal))
                    return "no target image: " + toPath;
                if (frames < 2) frames = 2;
                if (frameMs < 100) frameMs = 100;

                lock (ComposeLock)
                {
                    Directory.CreateDirectory(dir);
                    files = BuildFrames(fromLocal, toLocal, frames, dir);
                }
                if (files.Count == 0) return "no frames built";

                var updater = TileUpdateManager.CreateTileUpdaterForApplication(aumid);

                TilePusher.DisableQueueAll(updater);

                DateTimeOffset exp = DateTimeOffset.Now.AddMinutes(10);
                for (int i = 0; i < files.Count; i++)
                {
                    var doc = new XmlDocument();
                    doc.LoadXml(TilePusher.BuildXmlFrame(TilePusher.Stage(files[i]), true));
                    updater.Update(new TileNotification(doc)
                    {

                        Tag = i == 0 ? "slide" : ("pk" + run + "_" + i),
                        ExpirationTime = exp
                    });
                    TilePusher.PeekLog("PEEK " + run + " " + i + "/" + files.Count + (i == 0 ? " tag=slide" : " tag=new"));
                    if (i < files.Count - 1) Thread.Sleep(frameMs);
                }
                TilePusher.PeekLog("PEEK DONE " + run + " frames=" + files.Count);
                return null;
            }
            catch (Exception ex)
            {
                TilePusher.PeekLog("PEEK FAIL " + run + " " + ex.GetType().Name + " " + ex.Message);
                return ex.GetType().Name + "：" + ex.Message;
            }
            finally
            {
                if (Environment.GetEnvironmentVariable("TTT_KEEP_FRAMES") != "1")
                {
                    if (files != null)
                        foreach (string f in files)
                            try { File.Delete(f); } catch { }
                    try { Directory.Delete(dir, true); } catch { }
                }
            }
        }

        private static System.Collections.Generic.List<string> BuildFrames(
            string fromPath, string toPath, int frames, string dir)
        {
            var list = new System.Collections.Generic.List<string>();
            string basePath = (fromPath != null && File.Exists(fromPath)) ? fromPath : toPath;

            for (int i = 0; i < frames; i++)
            {
                int bandH = (int)Math.Round((double)Size * (i + 1) / frames);
                if (bandH < 1) bandH = 1;
                if (bandH > Size) bandH = Size;

                string dest = Path.Combine(dir, "f" + i.ToString("D2") + ".png");

                using (var bmp = new Bitmap(Size, Size))
                {
                    using (var g = Graphics.FromImage(bmp))
                    {
                        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        g.PixelOffsetMode = PixelOffsetMode.HighQuality;

                        DrawCover(g, basePath, new Rectangle(0, 0, Size, Size));

                        var band = new Rectangle(0, 0, Size, bandH);
                        var old = g.Clip;
                        g.SetClip(band);
                        DrawCover(g, toPath, new Rectangle(0, bandH - Size, Size, Size));
                        g.Clip = old;

                        if (bandH < Size)
                        {
                            using (var pen = new Pen(Color.FromArgb(120, 0, 0, 0), 2f))
                                g.DrawLine(pen, 0, bandH - 1, Size, bandH - 1);
                        }
                    }
                    bmp.Save(dest, ImageFormat.Png);
                }
                list.Add(dest);
            }
            return list;
        }

        private static void DrawCover(Graphics g, string path, Rectangle dest)
        {
            using (var ms = new MemoryStream(File.ReadAllBytes(path)))
            using (var img = Image.FromStream(ms))
            {
                float s = Math.Max((float)dest.Width / img.Width, (float)dest.Height / img.Height);
                int w = (int)Math.Ceiling(img.Width * s);
                int h = (int)Math.Ceiling(img.Height * s);
                int x = dest.X + (dest.Width - w) / 2;
                int y = dest.Y + (dest.Height - h) / 2;
                g.DrawImage(img, x, y, w, h);
            }
        }

        private static string ToLocal(string p)
        {
            if (string.IsNullOrWhiteSpace(p)) return null;
            if (p.StartsWith("ms-appdata:///local/", StringComparison.OrdinalIgnoreCase))
            {
                string f = Path.Combine(LocalStateDir, p.Substring("ms-appdata:///local/".Length));
                return File.Exists(f) ? f : null;
            }
            if (p.StartsWith("file:///", StringComparison.OrdinalIgnoreCase))
            {
                string f = new Uri(p).LocalPath;
                return File.Exists(f) ? f : null;
            }
            return File.Exists(p) ? p : null;
        }
    }
}
