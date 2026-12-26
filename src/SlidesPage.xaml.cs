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
        }

        private bool _loading = true;
        private readonly Dictionary<int, string> _viewState = new Dictionary<int, string>();
        private Dictionary<int, string> _actualState = new Dictionary<int, string>();
        private readonly Dictionary<int, CardUi> _cards = new Dictionary<int, CardUi>();

        public SlidesPage()
        {
            InitializeComponent();
            Loaded += delegate { Init(); };
        }

        private void Init()
        {
            try { MigrateFolders(); } catch { }
            var c = SlideEngine.Load();
            CmbPlayMode.SelectedIndex = string.Equals(c.PlayMode, "rotate", StringComparison.OrdinalIgnoreCase) ? 1 : 0;
            _actualState = StartTileSizeReader.ReadOurs();
            BuildTileCards();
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
            bool changed = false;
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
                if (set.Migrate()) changed = true;
                if (!set.Any && hasFolder)
                {
                    var files = SlideEngine.ListImages(folder);
                    set.Ensure();
                    foreach (var f in files) if (!set.Medium.Contains(f)) set.Medium.Add(f);
                    if (set.Medium.Count > 0) changed = true;
                }
            }
            if (!string.IsNullOrWhiteSpace(c.Folder)) { c.Folder = ""; changed = true; }
            if (c.Folders != null && c.Folders.Count > 0) { c.Folders.Clear(); changed = true; }
            if (c.PickedFolders != null && c.PickedFolders.Count > 0) { c.PickedFolders.Clear(); changed = true; }
            if (!changed) return;
            SlideEngine.Save(c);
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
            await ShowPickerAsync(r.TileId, r.Kind == "wide" ? "wide" : "medium");
        }

        private Grid BuildPreview(SlideConfig c, int tileId, string kind, StateRef stateRef)
        {
            bool wide = kind == "wide";
            var set = c.PicsOf(tileId);
            var list = TilePicSet.Filled(wide ? set.Wide : set.Medium);
            var items = new List<string>();
            foreach (var p in list)
                if (File.Exists(p)) items.Add(p);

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
            push.Toggled += (s, e) =>
            {
                if (_loading) return;
                SlideEngine.SetPush(tileId, push.IsOn);
                TxtStatus.Text = StudioStore.NameOf(tileId) + (push.IsOn ? " 已开始推图" : " 已停止推图");
            };
            row.Children.Add(push);
            left.Children.Add(row);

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
            _cards[t.Id] = new CardUi { TileId = t.Id, Ref = stateRef, Slot = slot };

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
            if (_loading) return;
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
            string imported = await RunImport(() => ImageGallery.ImportFolder(picked));
            var files = SlideEngine.ListImages(imported);
            if (files.Count == 0)
            {
                TxtStatus.Text = "这个文件夹里没有图片";
                return;
            }
            var c = SlideEngine.Load();
            int n = 0;
            foreach (var t in StudioStore.Load().Tiles)
            {
                if (c.HasPics(t.Id)) continue;
                var set = c.PicsOf(t.Id);
                set.Ensure();
                foreach (var f in files) if (!set.Medium.Contains(f)) set.Medium.Add(f);
                n++;
            }
            if (n == 0)
            {
                TxtStatus.Text = "每块磁贴都已有图";
                return;
            }
            SlideEngine.Save(c);
            SlideEngine.RefreshRuntime();
            RefreshAllPreviews();
            TxtStatus.Text = "已给 " + n + " 块磁贴加入 " + files.Count + " 张";
        }

        private async Task ApplyTileFolder(int id, string kind, string picked)
        {
            string imported = await RunImport(() => ImageGallery.ImportFolder(picked));
            var files = SlideEngine.ListImages(imported);
            if (files.Count == 0)
            {
                TxtStatus.Text = "这个文件夹里没有图片";
                return;
            }
            var c = SlideEngine.Load();
            var set = c.PicsOf(id);
            set.Ensure();
            var list = kind == "wide" ? set.Wide : set.Medium;
            foreach (var f in files) if (!list.Contains(f)) list.Add(f);
            SlideEngine.Save(c);
            SlideEngine.RefreshRuntime();
            RefreshPreview(id);
            TxtStatus.Text = StudioStore.NameOf(id) + " 已加入 " + files.Count + " 张";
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

        private void OnStartClick(object sender, RoutedEventArgs e)
        {
            if (SlideEngine.IsRunning)
            {
                TxtStatus.Text = "已在播放中";
                return;
            }
            var c = SlideEngine.Load();
            c.Unit = "sec";
            SlideEngine.Start(c);
            TxtStatus.Text = "已开始播放" + (string.IsNullOrEmpty(SlideEngine.LastNote) ? "" : "：" + SlideEngine.LastNote);
        }

        private void OnStopClick(object sender, RoutedEventArgs e)
        {
            SlideEngine.Stop();
            TxtStatus.Text = "已停止";
        }

        private void OnNextClick(object sender, RoutedEventArgs e)
        {
            SlideEngine.Next();
            TxtStatus.Text = "已推下一张";
        }

        private void OnReloadClick(object sender, RoutedEventArgs e)
        {
            SlideEngine.Reload();
            TxtStatus.Text = "已清空推送，下一拍重新换图";
        }

        private void OnPlayModeChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_loading) return;
            try
            {
                var c = SlideEngine.Load();
                string want = CmbPlayMode.SelectedIndex == 1 ? "rotate" : "sync";
                if (string.Equals(c.PlayMode, want, StringComparison.OrdinalIgnoreCase)) return;
                c.PlayMode = want;
                SlideEngine.Save(c);
                SlideEngine.RefreshRuntime();
                SlideEngine.RequestReload();
                TxtStatus.Text = "已切为" + (want == "rotate" ? "轮播" : "同步") + "，下一拍生效。";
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
            await ShowPickerAsync(r.TileId, r.Kind == "wide" ? "wide" : "medium");
        }

        private async Task ShowPickerAsync(int id, string size)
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
            await dlg.ShowAsync();
            if (!dlg.Saved) return;

            try
            {
                await Task.Run(() => ImageGallery.ImportPicSet(set));
                c = SlideEngine.Load();
                c.TilePictures["T" + id] = set;
                SlideEngine.Save(c);
                SlideEngine.RefreshRuntime();
                RefreshPreview(id);
                TxtStatus.Text = StudioStore.NameOf(id) + " 已选图：" + dlg.Summary();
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
