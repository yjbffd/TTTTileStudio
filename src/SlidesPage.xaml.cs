using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Text;
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Windows.ApplicationModel.DataTransfer;
using Windows.Storage;
namespace TTTTileStudio
{
    public sealed partial class SlidesPage : Page
    {
        private sealed class StateRef
        {
            public int TileId;
            public string Kind;
        }
        private static readonly string[] Kinds = { "large", "wide", "medium", "small" };
        private sealed class CardUi
        {
            public int TileId;
            public StateRef Ref;
            public Grid Slot;
            public ComboBox StateBox;
            public ComboBox AnimBox;
            public ToggleSwitch Push;
            public TextBlock SysSize;
        }
        private bool _loading = true;
        private bool _syncingSys;
        private volatile bool _sysReading;
        private bool _hooked;
        private DispatcherTimer _sysTimer;
        private readonly Dictionary<int, string> _viewState = new Dictionary<int, string>();
        private Dictionary<int, string> _actualState = new Dictionary<int, string>();
        private readonly Dictionary<int, CardUi> _cards = new Dictionary<int, CardUi>();
        public SlidesPage()
        {
            InitializeComponent();
            Loaded += OnLoaded;
            Unloaded += OnUnloaded;
        }
        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            if (!_hooked)
            {
                _hooked = true;
                SlideEngine.StatusChanged += OnEngineStatus;
            }
            Init();
            if (_sysTimer == null)
            {
                _sysTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
                _sysTimer.Tick += OnSysTimerTick;
            }
            _sysTimer.Start();
        }
        private void OnUnloaded(object sender, RoutedEventArgs e)
        {
            if (_sysTimer != null) _sysTimer.Stop();
            if (_hooked)
            {
                _hooked = false;
                SlideEngine.StatusChanged -= OnEngineStatus;
            }
        }
        private void OnEngineStatus(string s)
        {
            if (string.IsNullOrEmpty(s)) return;
            if (!s.Contains("失败") && !s.Contains("✘") && !s.Contains("出错") && !s.Contains("没保存")) return;
            try
            {
                DispatcherQueue.TryEnqueue(() => { TxtStatus.Text = s ?? ""; });
            }
            catch { }
        }
        private async void OnSysTimerTick(object sender, object e)
        {
            if (_sysReading) return;
            _sysReading = true;
            try
            {
                var now = await System.Threading.Tasks.Task.Run(() => StartTileSizeReader.ReadOurs());
                if (SameState(_actualState, now)) return;
                _actualState = now;
                foreach (var ui in _cards.Values) UpdateSysUi(ui);
            }
            catch { }
            finally { _sysReading = false; }
        }
        private static bool SameState(Dictionary<int, string> a, Dictionary<int, string> b)
        {
            if (a == null || b == null) return false;
            if (a.Count != b.Count) return false;
            foreach (var kv in a)
            {
                if (!b.TryGetValue(kv.Key, out string v) || !string.Equals(v, kv.Value, StringComparison.Ordinal)) return false;
            }
            return true;
        }
        private void UpdateSysUi(CardUi ui)
        {
            if (ui == null) return;
            string sys;
            bool known = StartTileSizeReader.TryKindFor(ui.TileId, out sys) && !string.IsNullOrEmpty(sys);
            string kind = _viewState.TryGetValue(ui.TileId, out string vk) && !string.IsNullOrEmpty(vk)
                ? vk
                : (known ? sys : "medium");
            if (ui.SysSize != null)
            {
                if (known)
                {
                    ui.SysSize.Text = "系统尺寸：" + KindName(sys)
                        + (string.Equals(sys, kind, StringComparison.OrdinalIgnoreCase) ? "" : "（编辑尺寸：" + KindName(kind) + "）");
                }
                else
                {
                    ui.SysSize.Text = "系统尺寸：未识别";
                }
            }
            if (string.Equals(kind, ui.Ref.Kind, StringComparison.OrdinalIgnoreCase)) return;
            ui.Ref.Kind = kind;
            if (ui.StateBox != null)
            {
                int idx = Array.IndexOf(Kinds, kind);
                _syncingSys = true;
                try { ui.StateBox.SelectedIndex = idx < 0 ? 2 : idx; }
                finally { _syncingSys = false; }
            }
            RefreshPreview(ui.TileId);
        }
        private void Init()
        {
            try { MigrateFolders(); } catch { }
            var c = SlideEngine.Load();
            _loading = true;
            try
            {
                CmbPlayMode.SelectedIndex = string.Equals(c.PlayMode, "rotate", StringComparison.OrdinalIgnoreCase) ? 1 : 0;
                CmbAnimMode.SelectedIndex = string.Equals(c.AnimMode, "peek", StringComparison.OrdinalIgnoreCase) ? 1 : 0;
            }
            finally { _loading = false; }
            _actualState = StartTileSizeReader.ReadOurs();
            BuildTileCards();
            SyncPushAllToggle();
            SyncRememberToggle();
            var _st0 = SlideEngine.Status ?? "";
            if (_st0.Contains("失败") || _st0.Contains("✘") || _st0.Contains("出错")) TxtStatus.Text = _st0;
        }
        private void StyleRememberTab(bool remember)
        {
            try
            {
                if (BtnRememberOn != null)
                {
                    BtnRememberOn.Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(remember ? Windows.UI.Color.FromArgb(255, 232, 62, 140) : Windows.UI.Color.FromArgb(38, 128, 128, 128));
                    BtnRememberOn.Foreground = new Microsoft.UI.Xaml.Media.SolidColorBrush(remember ? Windows.UI.Color.FromArgb(255, 255, 255, 255) : Windows.UI.Color.FromArgb(210, 255, 255, 255));
                    BtnRememberOn.BorderBrush = new Microsoft.UI.Xaml.Media.SolidColorBrush(remember ? Windows.UI.Color.FromArgb(255, 232, 62, 140) : Windows.UI.Color.FromArgb(70, 128, 128, 128));
                }
            }
            catch { }
        }
        private void SyncRememberToggle()
        {
            try { StyleRememberTab(!SlideEngine.Load().ResetOnOpen); } catch { }
        }
        private async void OnRememberClick(object sender, RoutedEventArgs e)
        {
            bool remember = SlideEngine.Load().ResetOnOpen;
            try
            {
                await System.Threading.Tasks.Task.Run(delegate
                {
                    SlideEngine.UpdateConfig(c =>
                    {
                        bool wantReset = !remember;
                        if (c.ResetOnOpen == wantReset) return false;
                        c.ResetOnOpen = wantReset;
                        return true;
                    });
                });
                StyleRememberTab(remember);
                TxtStatus.Text = remember ? "记忆推图已开：下次打开接着上次的图推" : "从头推已开：每次打开开始菜单从第一张重推";
            }
            catch (Exception ex) { TxtStatus.Text = "记忆推图设置失败：" + ex.Message; }
        }
        private void SyncPushAllToggle()
        {
            if (TglPushAll == null) return;
            var c = SlideEngine.Load();
            bool anyOn = false;
            foreach (var ui in _cards.Values)
            {
                if (SlideEngine.PushOn(c, ui.TileId)) { anyOn = true; break; }
            }
            bool prev = _loading;
            _loading = true;
            try { TglPushAll.IsOn = anyOn; }
            finally { _loading = prev; }
        }
        private void OnPushAllToggled(object sender, RoutedEventArgs e)
        {
            if (_loading || TglPushAll == null) return;
            bool want = TglPushAll.IsOn;
            SlideEngine.SetPushAll(want);
            var after = SlideEngine.Load();
            bool prev = _loading;
            _loading = true;
            try
            {
                foreach (var ui in _cards.Values)
                {
                    if (ui.Push != null)
                        ui.Push.IsOn = SlideEngine.PushOn(after, ui.TileId);
                }
            }
            finally { _loading = prev; }
            TxtStatus.Text = want ? "已开启" : "已关闭";
        }
        private void FillPreview(CardUi ui)
        {
            if (ui == null) return;
            var c = SlideEngine.Load();
            ui.Slot.Children.Clear();
            ui.Slot.Children.Add(BuildPreview(c, ui.TileId, ui.Ref.Kind, ui.Ref));
        }
        private void RefreshPreview(int tileId)
        {
            CardUi ui;
            if (_cards.TryGetValue(tileId, out ui)) FillPreview(ui);
        }
        private void RefreshAllPreviews()
        {
            var c = SlideEngine.Load();
            foreach (var ui in _cards.Values)
            {
                ui.Slot.Children.Clear();
                ui.Slot.Children.Add(BuildPreview(c, ui.TileId, ui.Ref.Kind, ui.Ref));
            }
        }
        private static string KindName(string kind)
        {
            switch (kind)
            {
                case "large": return "大磁贴";
                case "wide": return "宽磁贴";
                case "small": return "小磁贴";
                default: return "中磁贴";
            }
        }
        private string ViewKind(int tileId)
        {
            if (_viewState.TryGetValue(tileId, out string k) && !string.IsNullOrEmpty(k)) return k;
            if (_actualState.TryGetValue(tileId, out string a) && !string.IsNullOrEmpty(a)) return a;
            return "medium";
        }
        private static void MigrateFolders()
        {
            var c = SlideEngine.Load();
            if (SlideEngine.LoadFailed && !SlideEngine.LoadedFromBackup) return;
            bool changed = false;
            var migrated = new HashSet<int>();
            var ids = new List<int>();
            foreach (var t in StudioStore.Load().Tiles) ids.Add(t.Id);
            if (c.TilePictures != null)
            {
                foreach (var key in c.TilePictures.Keys)
                {
                    int id;
                    if (key != null && key.Length > 1 && key[0] == 'T'
                        && int.TryParse(key.Substring(1), out id) && !ids.Contains(id)) ids.Add(id);
                }
            }
            foreach (int id in ids)
            {
                bool hasEntry = c.TilePictures != null && c.TilePictures.TryGetValue("T" + id, out var existing) && existing != null;
                string folder = SlideEngine.FolderFor(c, id);
                bool hasFolder = !string.IsNullOrWhiteSpace(folder) && Directory.Exists(folder);
                if (!hasEntry && !hasFolder) continue;
                var set = c.PicsOf(id);
                bool setChanged = set.Migrate();
                if (hasFolder)
                {
                    var files = SlideEngine.ListImages(folder);
                    if (files.Count > 0)
                    {
                        set.Ensure();
                        int before = set.Medium.Count;
                        foreach (var f in files) if (!set.Medium.Contains(f)) set.Medium.Add(f);
                        if (set.Medium.Count != before) setChanged = true;
                        if (set.Medium.Count > 0) migrated.Add(id);
                    }
                }
                if (setChanged) changed = true;
            }
            foreach (int id in migrated)
            {
                if (c.Folders != null && c.Folders.Remove("T" + id)) changed = true;
                if (c.PickedFolders != null)
                {
                    if (c.PickedFolders.Remove("T" + id)) changed = true;
                    if (c.PickedFolders.Remove(id.ToString())) changed = true;
                }
            }
            if (!string.IsNullOrWhiteSpace(c.Folder))
            {
                bool pending = false;
                foreach (int id in ids)
                {
                    string f = SlideEngine.FolderFor(c, id);
                    if (f.Length > 0 && string.Equals(f, c.Folder, StringComparison.OrdinalIgnoreCase) && !migrated.Contains(id))
                    {
                        pending = true;
                        break;
                    }
                }
                if (!pending) { c.Folder = ""; changed = true; }
            }
            if (!changed) return;
            bool savedMig = SlideEngine.UpdateConfig(cfg =>
            {
                foreach (int mid in migrated)
                {
                    TilePicSet srcSet = null;
                    try { var cc = SlideEngine.Load(); if (cc != null) srcSet = c.PicsOf(mid); } catch { }
                    if (srcSet != null)
                    {
                        var dst = cfg.PicsOf(mid); dst.Ensure();
                        foreach (string f in srcSet.Medium) if (!dst.Medium.Contains(f)) dst.Medium.Add(f);
                    }
                    if (cfg.Folders != null && cfg.Folders.Remove("T" + mid)) { }
                    if (cfg.PickedFolders != null)
                    {
                        cfg.PickedFolders.Remove("T" + mid);
                        cfg.PickedFolders.Remove(mid.ToString());
                    }
                }
                if (!string.IsNullOrWhiteSpace(cfg.Folder))
                {
                    bool pend = false;
                    foreach (int id2 in ids)
                    {
                        string f2 = SlideEngine.FolderFor(cfg, id2);
                        if (f2.Length > 0 && string.Equals(f2, cfg.Folder, StringComparison.OrdinalIgnoreCase) && !migrated.Contains(id2)) { pend = true; break; }
                    }
                    if (!pend) cfg.Folder = "";
                }
                return true;
            });
            if (!savedMig) return;
            SlideEngine.RefreshRuntime();
        }
        private static StateRef RefOf(object sender)
        {
            return (sender as FrameworkElement)?.Tag as StateRef;
        }
        private sealed class FrameFactory : IElementFactory
        {
            private readonly StateRef _ref;
            private readonly bool _wide;
            private readonly Action<StateRef> _open;
            public FrameFactory(StateRef stateRef, bool wide, Action<StateRef> open)
            {
                _ref = stateRef;
                _wide = wide;
                _open = open;
            }
            public UIElement GetElement(ElementFactoryGetArgs args)
            {
                string path = args.Data as string ?? "";
                int w = _wide ? 150 : 88;
                int h = _wide ? 74 : 88;
                var img = new Image { Stretch = Stretch.UniformToFill };
                try
                {
                    img.Source = new BitmapImage
                    {
                        UriSource = new Uri(path),
                        DecodePixelWidth = _wide ? 320 : 192,
                        CreateOptions = BitmapCreateOptions.IgnoreImageCache
                    };
                }
                catch { }
                var holder = new Border
                {
                    Width = w, Height = h,
                    CornerRadius = new CornerRadius(4),
                    Background = new SolidColorBrush(Windows.UI.Color.FromArgb(28, 128, 128, 128)),
                    Child = img
                };
                var frame = new Border
                {
                    Width = w + 2, Height = h + 2,
                    CornerRadius = new CornerRadius(5),
                    BorderBrush = new SolidColorBrush(Windows.UI.Color.FromArgb(70, 128, 128, 128)),
                    BorderThickness = new Thickness(1),
                    Child = holder
                };
                frame.Tapped += delegate { _open(_ref); };
                return frame;
            }
            public void RecycleElement(ElementFactoryRecycleArgs args)
            {
                var frame = args.Element as Border;
                var holder = frame?.Child as Border;
                var img = holder?.Child as Image;
                if (img != null) img.Source = null;
            }
        }
        private async void OpenStatePicker(StateRef r)
        {
            if (r == null) return;
            await ShowPickerAsync(r.TileId, r.Kind);
        }
        private Grid BuildPreview(SlideConfig c, int tileId, string kind, StateRef stateRef)
        {
            bool wide = kind == "wide";
            var set = c.PicsOf(tileId);
            bool fellBack;
            var items = set.Existing(kind); fellBack = false;
            int missing = set.MissingCount(kind);
            string info;
            if (items.Count == 0) info = "没有可用的图片";
            else
            {
                info = items.Count + " 张可用";
                if (fellBack) info += " · 本组没有可用图片";
                if (missing > 0) info += " · 缺失 " + missing + " 张";
            }
            var title = new TextBlock
            {
                Text = info,
                FontSize = 12,
                Opacity = items.Count == 0 || missing > 0 ? 0.95 : 0.75,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 4),
                VerticalAlignment = VerticalAlignment.Bottom
            };
            var strip = new ScrollViewer
            {
                HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollMode = ScrollMode.Auto,
                VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
                VerticalScrollMode = ScrollMode.Disabled,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                Height = wide ? 108 : 124,
                Content = new ItemsRepeater
                {
                    Margin = new Thickness(0, 0, 0, 14),
                    Layout = new StackLayout { Orientation = Orientation.Horizontal, Spacing = 8 },
                    ItemsSource = items,
                    ItemTemplate = new FrameFactory(stateRef, wide, OpenStatePicker)
                }
            };
            var host = new Grid();
            host.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            host.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            Grid.SetRow(title, 0);
            host.Children.Add(title);
            Grid.SetRow(strip, 1);
            host.Children.Add(strip);
            return host;
        }
        private Border BuildCard(SlideConfig c, TileEntry t)
        {
            var card = new Border
            {
                Background = new SolidColorBrush(Windows.UI.Color.FromArgb(18, 0, 0, 0)),
                BorderBrush = new SolidColorBrush(Windows.UI.Color.FromArgb(40, 128, 128, 128)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(14),
                AllowDrop = true,
                Tag = t.Id
            };
            card.DragOver += OnFolderDragOver;
            card.Drop += OnFolderDrop;
            string kind = ViewKind(t.Id);
            var stateRef = new StateRef { TileId = t.Id, Kind = kind };
            var grid = new Grid { ColumnSpacing = 14 };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(272) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var left = new StackPanel { Spacing = 8, VerticalAlignment = VerticalAlignment.Center };
            var head = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
            head.Children.Add(new Image
            {
                Width = 32, Height = 32,
                Source = TilesPage.ThumbFor(t),
                VerticalAlignment = VerticalAlignment.Center
            });
            head.Children.Add(new TextBlock
            {
                Text = StudioStore.ShowName(t),
                FontSize = 14, FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center
            });
            left.Children.Add(head);
            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            var state = new ComboBox
            {
                Width = 128, FontSize = 12,
                VerticalAlignment = VerticalAlignment.Center,
                Tag = stateRef
            };
            int sel = 0;
            for (int i = 0; i < Kinds.Length; i++)
            {
                state.Items.Add(new ComboBoxItem { Content = KindName(Kinds[i]), Tag = Kinds[i] });
                if (Kinds[i] == kind) sel = i;
            }
            state.SelectedIndex = sel;
            state.SelectionChanged += OnStateChanged;
            row.Children.Add(state);
            var push = new ToggleSwitch
            {
                IsOn = SlideEngine.PushOn(c, t.Id),
                OnContent = "推图", OffContent = "",
                MinWidth = 0, VerticalAlignment = VerticalAlignment.Center
            };
            int tileId = t.Id;
            push.Toggled += async (s, e) =>
            {
                if (_loading) return;
                int tid = tileId; bool want = push.IsOn;
                string nm = "";
                bool onNow;
                try { onNow = await Task.Run(delegate { SlideEngine.SetPush(tid, want); nm = StudioStore.NameOf(tid); return SlideEngine.PushOn(SlideEngine.Load(), tid); }); }
                catch { onNow = want; }
                if (string.IsNullOrEmpty(nm)) { try { nm = StudioStore.NameOf(tid); } catch { } }
                if (onNow != want)
                {
                    _loading = true;
                    try { push.IsOn = onNow; }
                    finally { _loading = false; }
                    TxtStatus.Text = nm + " 推图开关没保存上，请检查 slides.json。";
                    return;
                }
                SyncPushAllToggle();
            };
            row.Children.Add(push);
            left.Children.Add(row);
            var animRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
            animRow.Children.Add(new TextBlock
            {
                Text = "切换动画", FontSize = 12, Opacity = 0.8,
                VerticalAlignment = VerticalAlignment.Center
            });
            var anim = new ComboBox
            {
                Width = 96, FontSize = 12,
                VerticalAlignment = VerticalAlignment.Center,
                Tag = t.Id
            };
            anim.Items.Add(new ComboBoxItem { Content = "flip", Tag = "flip" });
            anim.Items.Add(new ComboBoxItem { Content = "peek", Tag = "peek" });
            anim.SelectedIndex = string.Equals(SlideEngine.GetTileAnimMode(t.Id), "peek",
                StringComparison.OrdinalIgnoreCase) ? 1 : 0;
            anim.SelectionChanged += OnTileAnimChanged;
            animRow.Children.Add(anim);
            left.Children.Add(animRow);
            var sysText = new TextBlock { FontSize = 12, Opacity = 0.8, TextWrapping = TextWrapping.Wrap };
            left.Children.Add(sysText);
            var btns = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            var pickBtn = new Button { Content = "选图", FontSize = 12, Tag = stateRef };
            pickBtn.Click += OnPickPics;
            var folderBtn = new Button { Content = "选文件夹", FontSize = 12, Tag = stateRef };
            folderBtn.Click += OnPickFolder;
            btns.Children.Add(pickBtn);
            btns.Children.Add(folderBtn);
            left.Children.Add(btns);
            Grid.SetColumn(left, 0);
            grid.Children.Add(left);
            var slot = new Grid { VerticalAlignment = VerticalAlignment.Stretch };
            slot.Children.Add(BuildPreview(c, t.Id, kind, stateRef));
            Grid.SetColumn(slot, 1);
            grid.Children.Add(slot);
            var ui = new CardUi
            {
                TileId = t.Id, Ref = stateRef, Slot = slot, StateBox = state, AnimBox = anim,
                Push = push, SysSize = sysText
            };
            _cards[t.Id] = ui;
            UpdateSysUi(ui);
            card.Child = grid;
            return card;
        }
        private void BuildTileCards()
        {
            _loading = true;
            try
            {
                TileCards.Children.Clear();
                _cards.Clear();
                var c = SlideEngine.Load();
                var studio = StudioStore.Load();
                foreach (var t in studio.Tiles)
                    TileCards.Children.Add(BuildCard(c, t));
            }
            catch { }
            finally { _loading = false; }
        }
        private void OnStateChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_loading || _syncingSys) return;
            var cb = sender as ComboBox;
            var r = cb?.Tag as StateRef;
            var it = cb?.SelectedItem as ComboBoxItem;
            if (r == null || it == null) return;
            string k = it.Tag as string;
            if (string.IsNullOrEmpty(k)) return;
            _viewState[r.TileId] = k;
            r.Kind = k;
            RefreshPreview(r.TileId);
        }
        private void OnAnimModeChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_loading) return;
            var it = CmbAnimMode.SelectedItem as ComboBoxItem;
            string mode = it?.Tag as string;
            if (string.IsNullOrEmpty(mode)) return;
            SlideEngine.SetGlobalAnimMode(mode);
            int idx = mode == "peek" ? 1 : 0;
            _loading = true;
            try
            {
                foreach (var ui in _cards.Values)
                    if (ui.AnimBox != null) ui.AnimBox.SelectedIndex = idx;
            }
            finally { _loading = false; }
            TxtStatus.Text = "已切换";
        }
        private void OnTileAnimChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_loading) return;
            var cb = sender as ComboBox;
            if (cb == null || !(cb.Tag is int)) return;
            int tileId = (int)cb.Tag;
            var it = cb.SelectedItem as ComboBoxItem;
            string mode = it?.Tag as string;
            if (string.IsNullOrEmpty(mode)) return;
            SlideEngine.SetTileAnimMode(tileId, mode);
            TxtStatus.Text = "已切换";
        }
        private async void OnPickGlobalFolder(object sender, RoutedEventArgs e)
        {
            try
            {
                string picked = await NativePicker.PickFolderAsync();
                if (string.IsNullOrWhiteSpace(picked)) return;
                await ApplyGlobalFolder(picked);
            }
            catch (Exception ex) { TxtStatus.Text = "导入文件夹失败：" + ex.Message; }
        }
        private async Task ApplyGlobalFolder(string picked)
        {
            bool truncated;
            string imported = await RunImport(() => ImageGallery.ImportFolder(picked));
            var files = SlideEngine.ListImages(imported, out truncated);
            if (files.Count == 0)
            {
                TxtStatus.Text = "这个文件夹里没有图片";
                return;
            }
            var c = SlideEngine.Load();
            if (SlideEngine.LoadFailed && !SlideEngine.LoadedFromBackup)
            {
                TxtStatus.Text = "幻灯片配置读取失败，先修复 slides.json 或它的 .bak 副本。";
                return;
            }
            int valid = 0;
            foreach (var f in files) if (File.Exists(f)) valid++;
            int failed = files.Count - valid;
            int added = 0, existed = 0, skippedTiles = 0, tiles = 0;
            foreach (var t in StudioStore.Load().Tiles)
            {
                if (c.HasPics(t.Id)) { skippedTiles++; continue; }
                var set = c.PicsOf(t.Id);
                set.Ensure();
                string tk = _actualState.TryGetValue(t.Id, out string av) && !string.IsNullOrEmpty(av) ? av : "medium";
                var list = set.Of(tk);
                int add = 0, old = 0;
                foreach (var f in files)
                {
                    if (!File.Exists(f)) continue;
                    if (list.Contains(f)) { old++; continue; }
                    list.Add(f);
                    add++;
                }
                added += add; existed += old;
                if (add > 0) tiles++;
            }
            string report = "新增 " + added + " 张，已存在 " + existed + (failed > 0 ? " 张，失败 " + failed + " 张" : " 张")
                + "，跳过磁贴 " + skippedTiles + " 块";
            if (truncated) report += "。超过 " + SlideEngine.MaxImages + " 张上限，只处理了前 " + files.Count + " 张";
            if (added == 0)
            {
                string head = tiles == 0 && skippedTiles > 0 ? "每块磁贴都已有图，没有可写入的磁贴：" : "未写入新图片：";
                TxtStatus.Text = head + report + "。";
                return;
            }
            bool savedOk = SlideEngine.UpdateConfig(cfg =>
            {
                foreach (var t in StudioStore.Load().Tiles)
                {
                    if (cfg.HasPics(t.Id)) continue;
                    var s2 = cfg.PicsOf(t.Id); s2.Ensure();
                    string tk = _actualState.TryGetValue(t.Id, out string av) && !string.IsNullOrEmpty(av) ? av : "medium";
                    var list2 = s2.Of(tk);
                    foreach (var f in files)
                    {
                        if (!File.Exists(f)) continue;
                        if (!list2.Contains(f)) list2.Add(f);
                    }
                }
                return true;
            });
            if (!savedOk)
            {
                TxtStatus.Text = "保存幻灯片配置失败，未应用这次导入。";
                return;
            }
            SlideEngine.RefreshRuntime();
            RefreshAllPreviews();
            if (failed > 0) TxtStatus.Text = "导入不完整：" + report + "。";
        }
        private async Task ApplyTileFolder(int id, string kind, string picked)
        {
            bool truncated;
            string imported = await RunImport(() => ImageGallery.ImportFolder(picked));
            var files = SlideEngine.ListImages(imported, out truncated);
            if (files.Count == 0)
            {
                TxtStatus.Text = "这个文件夹里没有图片";
                return;
            }
            var c = SlideEngine.Load();
            if (SlideEngine.LoadFailed && !SlideEngine.LoadedFromBackup)
            {
                TxtStatus.Text = "幻灯片配置读取失败，先修复 slides.json 或它的 .bak 副本。";
                return;
            }
            var set = c.PicsOf(id);
            set.Ensure();
            var list = set.Of(kind);
            int added = 0, existed = 0, failed = 0;
            foreach (var f in files)
            {
                if (!File.Exists(f)) { failed++; continue; }
                if (list.Contains(f)) { existed++; continue; }
                list.Add(f);
                added++;
            }
            string report = "新增 " + added + " 张，已存在 " + existed + " 张"
                + (failed > 0 ? "，失败 " + failed + " 张" : "");
            if (truncated) report += "。超过 " + SlideEngine.MaxImages + " 张上限，只处理了前 " + files.Count + " 张";
            if (added == 0)
            {
                TxtStatus.Text = StudioStore.NameOf(id) + "：" + report + "。";
                return;
            }
            bool stillThere = false;
            try { foreach (var t0 in StudioStore.Load().Tiles) if (t0.Id == id) { stillThere = true; break; } } catch { }
            if (!stillThere) { TxtStatus.Text = StudioStore.NameOf(id) + " 已不存在，导入的文件没有写入。"; return; }
            bool savedOk = SlideEngine.UpdateConfig(cfg =>
            {
                var s2 = cfg.PicsOf(id); s2.Ensure();
                var list2 = s2.Of(kind);
                foreach (var f in files)
                {
                    if (!File.Exists(f)) continue;
                    if (!list2.Contains(f)) list2.Add(f);
                }
                return true;
            });
            if (!savedOk)
            {
                TxtStatus.Text = "保存幻灯片配置失败，未应用这次导入。";
                return;
            }
            SlideEngine.RefreshRuntime();
            RefreshPreview(id);
            if (failed > 0) TxtStatus.Text = StudioStore.NameOf(id) + " 导入不完整：" + report + "。";
        }
        private void OnFolderDragOver(object sender, DragEventArgs e)
        {
            e.AcceptedOperation = e.DataView.Contains(StandardDataFormats.StorageItems)
                ? DataPackageOperation.Copy : DataPackageOperation.None;
            e.Handled = true;
        }
        private async void OnFolderDrop(object sender, DragEventArgs e)
        {
            e.Handled = true;
            try
            {
                if (!e.DataView.Contains(StandardDataFormats.StorageItems)) return;
                var items = await e.DataView.GetStorageItemsAsync();
                string picked = null;
                foreach (var it in items)
                {
                    if (it is StorageFolder sf) { picked = sf.Path; break; }
                    if (it is StorageFile f && Directory.Exists(f.Path)) { picked = f.Path; break; }
                }
                if (string.IsNullOrWhiteSpace(picked)) return;
                if (sender is FrameworkElement fe && fe.Tag is int id) await ApplyTileFolder(id, ViewKind(id), picked);
                else await ApplyGlobalFolder(picked);
            }
            catch (Exception ex) { TxtStatus.Text = "导入文件夹失败：" + ex.Message; }
        }
        private async Task<string> RunImport(Func<string> f)
        {
            return await Task.Run(f);
        }
        private void ShowEngineStatus()
        {
            string s = SlideEngine.Status ?? "";
            string n = SlideEngine.LastNote ?? "";
            if (n.Length > 0 && s.IndexOf(n, StringComparison.Ordinal) < 0) s = s.Length == 0 ? n : s + " " + n;
            if (s.Contains("失败") || s.Contains("✘") || s.Contains("出错") || s.Contains("没保存")) TxtStatus.Text = s;
        }
        private async void OnStartClick(object sender, RoutedEventArgs e)
        {
            if (SlideEngine.IsRunning)
            {
                TxtStatus.Text = "已开始";
                return;
            }
            var c = SlideEngine.Load();
            if (SlideEngine.LoadFailed && !SlideEngine.LoadedFromBackup)
            {
                TxtStatus.Text = "幻灯片配置读取失败，先修复 slides.json 或它的 .bak 副本。";
                return;
            }
            TxtStatus.Text = "已开始";
            try { await Task.Run(delegate { SlideEngine.Start(c); }); } catch (Exception ex) { TxtStatus.Text = "开始失败：" + ex.Message; return; }
            if (SlideEngine.IsRunning) TxtStatus.Text = "已开始，正在播放";
            ShowEngineStatus();
            if (SlideEngine.IsRunning && (TxtStatus.Text.Contains("失败") || TxtStatus.Text.Contains("✘") || TxtStatus.Text.Contains("出错"))) TxtStatus.Text = "已开始，正在播放";
        }
        private async void OnStopClick(object sender, RoutedEventArgs e)
        {
            TxtStatus.Text = "已停止";
            try { await Task.Run(delegate { SlideEngine.Stop(); }); } catch { }
            ShowEngineStatus();
        }
        private async void OnReloadClick(object sender, RoutedEventArgs e)
        {
            TxtStatus.Text = "已重载";
            try { await Task.Run(delegate { SlideEngine.Reload(); }); } catch (Exception ex) { TxtStatus.Text = "重载失败：" + ex.Message; return; }
            ShowEngineStatus();
        }
        private async void OnPlayModeChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_loading) return;
            try
            {
                string want = CmbPlayMode.SelectedIndex == 1 ? "rotate" : "sync";
                await Task.Run(delegate
                {
                    SlideEngine.UpdateConfig(c =>
                    {
                        if (string.Equals(c.PlayMode, want, StringComparison.OrdinalIgnoreCase)) return false;
                        c.PlayMode = want;
                        return true;
                    });
                    SlideEngine.RequestReload();
                });
                TxtStatus.Text = "已切换";
            }
            catch (Exception ex)
            {
                TxtStatus.Text = "切换播放编排失败：" + ex.Message;
            }
        }
        private async void OnPickPics(object sender, RoutedEventArgs e)
        {
            var r = RefOf(sender);
            if (r == null) return;
            await ShowPickerAsync(r.TileId, r.Kind);
        }
        private int _pickerBusy;
        private async Task ShowPickerAsync(int id, string size)
        {
            if (System.Threading.Interlocked.Exchange(ref _pickerBusy, 1) == 1) return;
            try { await ShowPickerCore(id, size); }
            catch (Exception ex) { TxtStatus.Text = "选图失败：" + ex.Message; }
            finally { System.Threading.Interlocked.Exchange(ref _pickerBusy, 0); }
        }
        private async Task ShowPickerCore(int id, string size)
        {
            var c = SlideEngine.Load();
            var set = c.PicsOf(id);
            set.Ensure();
            string name = null;
            try
            {
                foreach (var t in StudioStore.Load().Tiles)
                    if (t.Id == id) { name = StudioStore.ShowName(t); break; }
            }
            catch { }
            var dlg = new PicPickerDialog(id, set, name, size) { XamlRoot = XamlRoot };
            try { var mw = Window.Current.Content as FrameworkElement; if (mw != null) dlg.ApplyDialogTheme(mw.ActualTheme); } catch { }
            var shownTask = dlg.ShowAsync(); dlg.ApplyDialogWidth(); await shownTask;
            if (!dlg.Saved) return;
            try
            {
                bool tileStillThere = false;
                try { foreach (var t0 in StudioStore.Load().Tiles) if (t0.Id == id) { tileStillThere = true; break; } } catch { }
                if (!tileStillThere)
                {
                    TxtStatus.Text = StudioStore.NameOf(id) + " 已不存在，选择的图片没有写入。";
                    return;
                }
                await Task.Run(() => ImageGallery.ImportPicSet(set));
                bool savedOk = SlideEngine.UpdateConfig(cfg =>
                {
                    if (cfg.TilePictures == null) cfg.TilePictures = new Dictionary<string, TilePicSet>();
                    cfg.TilePictures["T" + id] = set;
                    return true;
                });
                if (!savedOk) { TxtStatus.Text = "保存幻灯片配置失败，选择的图片没有写入。"; return; }
                SlideEngine.RefreshRuntime();
                RefreshPreview(id);
                var _sum = dlg.Summary();
                if (!string.IsNullOrEmpty(_sum) && _sum.Contains("失败")) TxtStatus.Text = StudioStore.NameOf(id) + "：" + _sum;
            }
            catch (Exception ex) { TxtStatus.Text = "导入选图失败：" + ex.Message; }
        }
        private async void OnPickFolder(object sender, RoutedEventArgs e)
        {
            var r = RefOf(sender);
            if (r == null) return;
            try
            {
                string picked = await NativePicker.PickFolderAsync();
                if (string.IsNullOrWhiteSpace(picked)) return;
                await ApplyTileFolder(r.TileId, r.Kind, picked);
            }
            catch (Exception ex) { TxtStatus.Text = "导入文件夹失败：" + ex.Message; }
        }
    }
}
