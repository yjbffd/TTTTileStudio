using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
namespace TTTTileStudio
{
    public static class WebIcon
    {
        private static readonly HttpClient Http = CreateClient();
        private static readonly TimeSpan CacheLife = TimeSpan.FromDays(7);
        private static HttpClient CreateClient()
        {
            var h = new HttpClientHandler
            {
                AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate | DecompressionMethods.Brotli,
                AllowAutoRedirect = true,
                MaxAutomaticRedirections = 6,
            };
            var c = new HttpClient(h);
            c.Timeout = TimeSpan.FromSeconds(8);
            c.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent",
                "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/126.0 Safari/537.36");
            c.DefaultRequestHeaders.TryAddWithoutValidation("Accept",
                "text/html,application/xhtml+xml,*/*;q=0.8");
            c.DefaultRequestHeaders.TryAddWithoutValidation("Accept-Language", "zh-CN,zh;q=0.9,en;q=0.8");
            return c;
        }
        public static string CacheDir
        {
            get
            {
                string d = Path.Combine(StudioStore.DataDir, "web");
                try { Directory.CreateDirectory(d); } catch { }
                return d;
            }
        }
        public static string UrlOf(string command)
        {
            string s = (command ?? "").Trim();
            if (s.Length == 0) return "";
            int colon = s.IndexOf(':');
            if (colon <= 0) return "";
            string scheme = s.Substring(0, colon).ToLowerInvariant();
            if (scheme != "http" && scheme != "https") return "";
            return s;
        }
        public static string HostOf(string url)
        {
            string s = UrlOf(url);
            if (s.Length == 0) return "";
            try { return new Uri(s).Host.ToLowerInvariant(); }
            catch
            {
                int i = s.IndexOf("://", StringComparison.Ordinal);
                if (i < 0) return "";
                string rest = s.Substring(i + 3);
                int cut = rest.IndexOfAny(new[] { '/', '?', '#' });
                if (cut >= 0) rest = rest.Substring(0, cut);
                return rest.ToLowerInvariant();
            }
        }
        private static string Key(string host)
        {
            var sb = new StringBuilder();
            foreach (char ch in host)
                sb.Append(char.IsLetterOrDigit(ch) ? ch : '_');
            string k = sb.ToString().Trim('_');
            if (k.Length == 0) k = "site";
            if (k.Length > 80) k = k.Substring(0, 80);
            return k;
        }
        public static string CachedName(string host)
        {
            try
            {
                string f = Path.Combine(CacheDir, Key(host) + ".name");
                if (!File.Exists(f)) return "";
                if (DateTime.Now - File.GetLastWriteTime(f) > CacheLife) return "";
                return File.ReadAllText(f, Encoding.UTF8).Trim();
            }
            catch { return ""; }
        }
        private static void SaveName(string host, string name)
        {
            try
            {
                if (string.IsNullOrEmpty(name)) return;
                File.WriteAllText(Path.Combine(CacheDir, Key(host) + ".name"), name, new UTF8Encoding(false));
            }
            catch { }
        }
        public static async Task<string> FetchNameAsync(string url, bool force = false)
        {
            string host = HostOf(url);
            if (host.Length == 0) return "";
            if (!force)
            {
                string c = CachedName(host);
                if (c.Length > 0) return c;
            }
            string html = "";
            try
            {
                using (var resp = await Http.GetAsync(url).ConfigureAwait(false))
                {
                    if (!resp.IsSuccessStatusCode) return "";
                    if (resp.Content != null)
                    {
                        byte[] bytes = await resp.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
                        if (bytes == null || bytes.Length == 0 || bytes.Length > 2 * 1024 * 1024) return "";
                        html = DecodeHtml(bytes, resp.Content.Headers.ContentType?.CharSet);
                    }
                }
            }
            catch { }
            string name = NameFromHtml(html);
            if (name.Length == 0) name = WebName.Guess(url);
            SaveName(host, name);
            return name;
        }
        private static string DecodeHtml(byte[] bytes, string charset)
        {
            if (bytes == null || bytes.Length == 0) return "";
            var enc = Encoding.UTF8;
            string cs = (charset ?? "").Trim().Trim('"');
            if (cs.Length > 0)
            {
                try { enc = Encoding.GetEncoding(cs); } catch { }
            }
            if (enc.CodePage == Encoding.UTF8.CodePage)
            {
                string probe = Encoding.UTF8.GetString(bytes, 0, Math.Min(bytes.Length, 8192));
                int bad = 0;
                foreach (char ch in probe) if (ch == '\uFFFD') bad++;
                if (bad > 3)
                {
                    try
                    {
                        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
                        enc = Encoding.GetEncoding("gb18030");
                    }
                    catch { }
                }
            }
            try { return enc.GetString(bytes); } catch { return ""; }
        }
        private static readonly Regex ReTitle =
            new Regex(@"<title[^>]*>(.*?)</title>", RegexOptions.IgnoreCase | RegexOptions.Singleline);
        private static readonly Regex ReMeta =
            new Regex(@"<meta\b[^>]*>", RegexOptions.IgnoreCase | RegexOptions.Singleline);
        private static readonly Regex ReAttr =
            new Regex(@"([a-zA-Z:_-]+)\s*=\s*(""[^""]*""|'[^']*'|[^\s>]+)", RegexOptions.Singleline);
        private static System.Collections.Generic.Dictionary<string, string> Attrs(string tag)
        {
            var d = new System.Collections.Generic.Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (Match m in ReAttr.Matches(tag))
            {
                string k = m.Groups[1].Value.ToLowerInvariant();
                string v = m.Groups[2].Value.Trim();
                if (v.Length >= 2 && ((v[0] == '"' && v[v.Length - 1] == '"') || (v[0] == '\'' && v[v.Length - 1] == '\'')))
                    v = v.Substring(1, v.Length - 2);
                if (!d.ContainsKey(k)) d[k] = v;
            }
            return d;
        }
        private static string NameFromHtml(string html)
        {
            if (string.IsNullOrEmpty(html)) return "";
            string site = "";
            string app = "";
            foreach (Match m in ReMeta.Matches(html))
            {
                var a = Attrs(m.Value);
                string prop = a.TryGetValue("property", out string p) ? p : (a.TryGetValue("name", out string n) ? n : "");
                if (prop.Length == 0) continue;
                if (!a.TryGetValue("content", out string content)) continue;
                if (prop.Equals("og:site_name", StringComparison.OrdinalIgnoreCase) && site.Length == 0) site = content;
                else if (prop.Equals("application-name", StringComparison.OrdinalIgnoreCase) && app.Length == 0) app = content;
            }
            if (Clean(site).Length > 0) return Trim(Clean(site));
            if (Clean(app).Length > 0) return Trim(Clean(app));
            var mt = ReTitle.Match(html);
            if (!mt.Success) return "";
            string raw = Clean(mt.Groups[1].Value);
            if (raw.Length == 0) return "";
            string[] seps = { " - ", " – ", " — ", "_", "|", "｜", " · ", "·", " (" };
            string best = raw;
            foreach (string sep in seps)
            {
                int i = raw.IndexOf(sep, StringComparison.Ordinal);
                if (i <= 0) continue;
                string head = raw.Substring(0, i).Trim();
                if (head.Length >= 2 && head.Length <= 20) { best = head; break; }
            }
            return Trim(best);
        }
        private static string Trim(string s)
        {
            s = (s ?? "").Trim();
            if (s.Length > 20) s = s.Substring(0, 20).Trim();
            return s;
        }
        private static string Clean(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            s = Regex.Replace(s, @"<[^>]*>", " ");
            s = WebUtility.HtmlDecode(s);
            s = s.Replace('\u00A0', ' ').Replace("\r", " ").Replace("\n", " ").Replace("\t", " ");
            s = Regex.Replace(s, @"\s{2,}", " ").Trim();
            return s;
        }
    }
}
