using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Microsoft.Win32;
namespace TTTTileStudio
{
    public class SteamApp
    {
        public string Name { get; set; }
        public string AppId { get; set; }
        public string Type { get; set; }
        public string Display
        {
            get { return Name + "　[" + AppId + "]" + (string.IsNullOrEmpty(Type) ? "" : "　" + Type); }
        }
    }
    public sealed class SteamPickerDialog : ContentDialog
    {
        public string ResultAppId = "";
        public string ResultName = "";
        private TextBox _txtFilter;
        private TextBox _txtAppId;
        private ListView _lst;
        private TextBlock _txtCount;
        private List<SteamApp> _all = new List<SteamApp>();
        private bool _scanned;
        private bool _scanning;
        public SteamPickerDialog()
        {
            Title = "添加 Steam 应用";
            PrimaryButtonText = "添加";
            CloseButtonText = "取消";
            DefaultButton = ContentDialogButton.Primary;
            var root = new StackPanel { Spacing = 10, Width = 470 };
            var top = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            var btnRefresh = new Button { Content = "刷新" };
            btnRefresh.Click += delegate { InvalidateCache(); Scan(); };
            _txtCount = new TextBlock { VerticalAlignment = VerticalAlignment.Center, Opacity = 0.6 };
            top.Children.Add(btnRefresh);
            top.Children.Add(_txtCount);
            root.Children.Add(top);
            _txtFilter = new TextBox { PlaceholderText = "按名称或 AppID 过滤…" };
            _txtFilter.TextChanged += delegate { ApplyFilter(); };
            root.Children.Add(_txtFilter);
            _lst = new ListView
            {
                Height = 250,
                SelectionMode = ListViewSelectionMode.Single,
                DisplayMemberPath = "Display"
            };
            _lst.DoubleTapped += delegate
            {
                var a = _lst.SelectedItem as SteamApp;
                if (a != null) { ResultAppId = a.AppId; ResultName = a.Name; Hide(); }
            };
            root.Children.Add(_lst);
            _txtAppId = new TextBox { PlaceholderText = "或直接填 AppID数字，如 730" };
            root.Children.Add(_txtAppId);
            root.Children.Add(new TextBlock
            {
                Text = "双击列表项直接添加；添加后启动命令 = steam://rungameid/<AppID>。",
                Opacity = 0.6,
                FontSize = 12,
                TextWrapping = TextWrapping.Wrap
            });
            Content = root;
            PrimaryButtonClick += OnPrimary;
            Loaded += delegate { Scan(); };
        }
        private async void Scan()
        {
            if (_scanning) return;
            _scanning = true;
            try
            {
                _txtCount.Text = "正在读取 Steam 库…";
                var list = await Task.Run(() => ScanSteamApps());
                _all = list;
                _scanned = true;
                ApplyFilter();
            }
            finally { _scanning = false; }
        }
        private void ApplyFilter()
        {
            if (_lst == null) return;
            string f = (_txtFilter.Text ?? "").Trim();
            var shown = _all.FindAll(a =>
                f.Length == 0 ||
                (a.Name ?? "").IndexOf(f, StringComparison.OrdinalIgnoreCase) >= 0 ||
                a.AppId.Contains(f));
            _lst.ItemsSource = shown;
            _txtCount.Text = _scanned
                ? shown.Count + " / " + _all.Count + " 个应用"
                : _txtCount.Text;
        }
        private void OnPrimary(ContentDialog sender, ContentDialogButtonClickEventArgs args)
        {
            string id = (_txtAppId.Text ?? "").Trim();
            var picked = _lst.SelectedItem as SteamApp;
            if (id.Length == 0 && picked != null) id = picked.AppId;
            long n = 0;
            if (id.Length == 0 || !long.TryParse(id, out n))
            {
                args.Cancel = true;
                _txtAppId.PlaceholderText = "先选一个应用，或填数字 AppID";
                return;
            }
            ResultAppId = id;
            ResultName = picked != null && picked.AppId == id ? picked.Name : "";
            if (string.IsNullOrEmpty(ResultName))
            {
                foreach (var a in _all)
                    if (a.AppId == id) { ResultName = a.Name; break; }
            }
        }
        private static List<SteamApp> _cache;
        public static List<SteamApp> ScanSteamApps()
        {
            if (_cache != null) return _cache;
            var list = new List<SteamApp>();
            try
            {
                string steam = SteamRoot();
                if (steam.Length == 0) { _cache = list; return list; }
                var libs = CollectLibraries(steam);
                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (string lib in libs)
                {
                    string sa = Path.Combine(lib, "steamapps");
                    if (!Directory.Exists(sa)) continue;
                    foreach (string acf in Directory.GetFiles(sa, "appmanifest_*.acf"))
                    {
                        try
                        {
                            string txt = File.ReadAllText(acf);
                            string appid = Regex.Match(txt, "\"appid\"\\s+\"(\\d+)\"").Groups[1].Value;
                            string name = Regex.Match(txt, "\"name\"\\s+\"([^\"]*)\"").Groups[1].Value;
                            string type = Regex.Match(txt, "\"type\"\\s+\"([^\"]*)\"").Groups[1].Value;
                            if (appid.Length == 0 || string.IsNullOrEmpty(name)) continue;
                            if (!seen.Add(appid)) continue;
                            list.Add(new SteamApp { Name = name, AppId = appid, Type = type });
                        }
                        catch { }
                    }
                }
                list.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
                _cache = list;
            }
            catch { }
            return list;
        }
        private static string SteamRoot()
        {
            string[] regPaths =
            {
                @"HKEY_CURRENT_USER\Software\Valve\Steam",
                @"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Valve\Steam",
                @"HKEY_LOCAL_MACHINE\SOFTWARE\Valve\Steam"
            };
            string[] regNames = { "SteamPath", "InstallPath", "InstallPath" };
            for (int i = 0; i < regPaths.Length; i++)
            {
                try
                {
                    string s = Registry.GetValue(regPaths[i], regNames[i], null) as string;
                    if (!string.IsNullOrEmpty(s) && Directory.Exists(s)) return s;
                }
                catch { }
            }
            try
            {
                string pf86 = Environment.GetEnvironmentVariable("ProgramFiles(x86)");
                if (string.IsNullOrEmpty(pf86))
                    pf86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
                if (!string.IsNullOrEmpty(pf86))
                {
                    string s = Path.Combine(pf86, "Steam");
                    if (Directory.Exists(s)) return s;
                }
            }
            catch { }
            return "";
        }
        private static List<string> CollectLibraries(string steam)
        {
            var libs = new List<string>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            Action<string> add = p =>
            {
                if (string.IsNullOrWhiteSpace(p)) return;
                string full;
                try { full = Path.GetFullPath(p.Trim()).TrimEnd('\\', '/'); }
                catch { return; }
                if (!Directory.Exists(full)) return;
                if (seen.Add(full)) libs.Add(full);
            };
            add(steam);
            try
            {
                string vdf = Path.Combine(steam, "steamapps", "libraryfolders.vdf");
                if (File.Exists(vdf))
                    foreach (Match m in Regex.Matches(File.ReadAllText(vdf), "\"path\"\\s+\"([^\"]+)\""))
                        add(m.Groups[1].Value.Replace("\\\\", "\\"));
            }
            catch { }
            return libs;
        }
        public static void InvalidateCache() { _cache = null; }
        public static string FindIconImage(string appId)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(appId)) return "";
                string steam = SteamRoot();
                if (steam.Length == 0) return "";
                var libs = CollectLibraries(steam);
                foreach (string lib in libs)
                {
                    string dir = Path.Combine(lib, "appcache", "librarycache", appId);
                    if (!Directory.Exists(dir)) continue;
                    string[] preferred =
                    {
                        "logo.png", "logo_schinese.png", "logo_english.png",
                        "library_600x900.jpg", "library_600x900_schinese.jpg",
                        "header.jpg", "header_schinese.jpg"
                    };
                    foreach (string n in preferred)
                    {
                        string f = Path.Combine(dir, n);
                        if (File.Exists(f)) return f;
                    }
                    foreach (string f in Directory.GetFiles(dir))
                    {
                        string e = Path.GetExtension(f).ToLowerInvariant();
                        if (e == ".png" || e == ".jpg" || e == ".jpeg") return f;
                    }
                }
            }
            catch { }
            return "";
        }
    }
}
