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
                if (host.StartsWith("www.", StringComparison.OrdinalIgnoreCase))
                    host = host.Substring(4);
                if (host.Length == 0) return "";

                string cached = WebIcon.CachedName(host);
                if (cached.Length > 0) return cached;

                foreach (var kv in Known)
                    if (host == kv.Key || host.EndsWith("." + kv.Key)) return kv.Value;

                var parts = host.Split('.');
                string main = host;
                if (parts.Length >= 3) main = parts[parts.Length - 2];
                else if (parts.Length == 2) main = parts[0];

                foreach (string p in DropPrefixes)
                    if (string.Equals(main, p, StringComparison.OrdinalIgnoreCase) && parts.Length >= 3)
                        main = parts[parts.Length - 2];

                if (main.Length == 0) return "";

                return char.ToUpperInvariant(main[0]) + main.Substring(1).ToLowerInvariant();
            }

            if (SchemeNames.TryGetValue(scheme, out string sn)) return sn;

            if (scheme.Length > 0 && scheme.Length <= 20)
                return char.ToUpperInvariant(scheme[0]) + scheme.Substring(1).ToLowerInvariant();

            return "";
        }
    }
}
