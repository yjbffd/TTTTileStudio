using System;
using System.Collections.Generic;
namespace TTTTileStudio
{
    public static class WebName
    {
        private static readonly Dictionary<string, string> Known = new Dictionary<string, string>
        {
            { "cyhaoka.vip", "电脑开荒网" },
            { "deepseek.com", "DeepSeek" },
            { "chatgpt.com", "ChatGPT" },
            { "openai.com", "OpenAI" },
            { "baidu.com", "百度" },
            { "zhihu.com", "知乎" },
            { "bilibili.com", "哔哩哔哩" },
            { "taobao.com", "淘宝" },
            { "jd.com", "京东" },
            { "qq.com", "腾讯QQ" },
            { "weixin.qq.com", "微信" },
            { "douyin.com", "抖音" },
            { "xiaohongshu.com", "小红书" },
            { "163.com", "网易" },
            { "sina.com.cn", "新浪" },
            { "github.com", "GitHub" },
            { "youtube.com", "YouTube" },
            { "google.com", "Google" },
            { "microsoft.com", "微软" },
            { "steamcommunity.com", "Steam 社区" },
        };
        private static readonly Dictionary<string, string> SchemeNames = new Dictionary<string, string>
        {
            { "steam", "Steam" },
            { "fevergames", "第五人格" },
            { "mailto", "邮件" },
            { "tel", "电话" },
            { "ms-windows-store", "微软商店" },
            { "shell", "系统位置" },
            { "explorer", "文件资源管理器" },
        };
        private static readonly string[] DropPrefixes =
            { "www", "chat", "www2", "web", "m", "app", "cn", "en", "docs", "api" };
        private static readonly HashSet<string> MultiSuffix = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "com.cn", "net.cn", "org.cn", "gov.cn", "edu.cn", "ac.cn", "mil.cn",
            "co.uk", "org.uk", "ac.uk", "gov.uk", "me.uk", "net.uk", "ltd.uk", "plc.uk",
            "co.jp", "ne.jp", "or.jp", "ac.jp", "go.jp", "ed.jp", "gr.jp", "lg.jp",
            "com.au", "net.au", "org.au", "edu.au", "gov.au", "asn.au", "id.au",
            "com.hk", "edu.hk", "gov.hk", "idv.hk", "net.hk", "org.hk",
            "com.tw", "edu.tw", "gov.tw", "idv.tw", "net.tw", "org.tw",
            "com.sg", "edu.sg", "gov.sg", "net.sg", "org.sg",
            "co.kr", "ne.kr", "or.kr", "re.kr", "go.kr", "ac.kr",
            "com.br", "net.br", "org.br", "gov.br", "edu.br",
            "co.in", "net.in", "org.in", "gen.in", "firm.in", "ind.in", "ac.in", "edu.in", "gov.in", "res.in",
            "co.nz", "net.nz", "org.nz", "govt.nz", "ac.nz",
            "co.za", "org.za", "net.za", "gov.za", "ac.za",
            "com.mx", "org.mx", "gob.mx", "edu.mx", "net.mx",
            "com.tr", "net.tr", "org.tr", "gov.tr", "edu.tr",
            "com.ru", "net.ru", "org.ru", "pp.ru",
            "com.my", "net.my", "org.my", "gov.my", "edu.my",
            "com.ph", "com.vn", "com.ar", "com.co", "com.pe", "com.ua", "com.pl",
            "co.il", "org.il", "ac.il", "gov.il", "muni.il",
            "co.id", "or.id", "ac.id", "go.id", "web.id", "my.id", "biz.id",
            "co.th", "or.th", "ac.th", "go.th", "in.th",
            "com.eg", "com.sa", "com.ng", "com.pk", "com.bd",
        };
        public static string Guess(string command)
        {
            string s = (command ?? "").Trim();
            if (s.Length == 0) return "";
            int colon = s.IndexOf(':');
            if (colon <= 0) return "";
            string scheme = s.Substring(0, colon).ToLowerInvariant();
            if (scheme == "http" || scheme == "https")
            {
                string host = "";
                try
                {
                    host = new Uri(s).Host.ToLowerInvariant();
                }
                catch
                {
                    int slash = s.IndexOf('/', colon + 3);
                    host = (slash > 0 ? s.Substring(colon + 3, slash - colon - 3)
                                      : s.Substring(colon + 3)).ToLowerInvariant();
                }
                while (host.StartsWith("www.", StringComparison.OrdinalIgnoreCase))
                    host = host.Substring(4);
                host = host.TrimEnd('.');
                if (host.Length == 0) return "";
                string cached = WebIcon.CachedName(host);
                if (cached.Length > 0) return cached;
                if (Known.TryGetValue(host, out string exact)) return exact;
                string bestKey = null;
                foreach (var kv in Known)
                {
                    if (!host.EndsWith("." + kv.Key, StringComparison.OrdinalIgnoreCase)) continue;
                    if (bestKey == null || kv.Key.Length > bestKey.Length) bestKey = kv.Key;
                }
                if (bestKey != null) return Known[bestKey];
                if (System.Net.IPAddress.TryParse(host, out _)) return host;
                var parts = host.Split(new[] { '.' }, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length < 2) return host;
                int suffixLen = 1;
                if (parts.Length >= 2 && MultiSuffix.Contains(parts[parts.Length - 2] + "." + parts[parts.Length - 1]))
                    suffixLen = 2;
                if (parts.Length <= suffixLen) return host;
                int idx = parts.Length - suffixLen - 1;
                string main = parts[idx];
                if (Array.Exists(DropPrefixes, p => string.Equals(p, main, StringComparison.OrdinalIgnoreCase)))
                {
                    if (idx == 0) return host;
                    main = parts[idx - 1];
                }
                if (main.Length == 0) return host;
                return char.ToUpperInvariant(main[0]) + main.Substring(1).ToLowerInvariant();
            }
            if (SchemeNames.TryGetValue(scheme, out string sn)) return sn;
            if (scheme.Length > 0 && scheme.Length <= 20)
                return char.ToUpperInvariant(scheme[0]) + scheme.Substring(1).ToLowerInvariant();
            return "";
        }
    }
}
