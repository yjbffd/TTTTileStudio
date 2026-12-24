using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Text;
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;

namespace TTTTileStudio
{
    public sealed partial class SlidesPage : Page
    {
        private bool _loading = true;

        public SlidesPage()
        {
            InitializeComponent();
            Loaded += delegate { Init(); };
        }

        private void Init()
        {
            _loading = true;
            BuildTileCards();
            _loading = false;
        }

        /// <summary>拖滑杆的落盘节流：拖动时只更新文字，停手 300ms 才写一次盘。
        /// 每动一格就写盘 + RefreshRuntime 会把磁盘和引擎刷爆，界面也会卡。</summary>
//        private void QueueApply()
//        {
//            if (_applyTimer == null)
//            {
//                _applyTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) };
//                _applyTimer.Tick += delegate
//                {
//                    _applyTimer.Stop();
//                    ApplySlidersToConfig();
//                };
//            }
//            _applyTimer.Stop();
//            _applyTimer.Start();
//        }

//        private void RefreshGlobal()
//        {
//            var c = SlideEngine.Load();
//            if (SldBeatMs != null)
//            {
//                int beat = SlideEngine.PlayIntervalMs(c, 8);
//                SldBeatMs.Value = Math.Max(SldBeatMs.Minimum, Math.Min(SldBeatMs.Maximum, beat));
//                SldBeatSafety.Value = Math.Max(0, Math.Min(100, c.BeatSafety));
//                SldSettleMs.Value = Math.Max(SldSettleMs.Minimum, Math.Min(SldSettleMs.Maximum, c.StartMenuSettleMs));
//                SldClearMs.Value = Math.Max(SldClearMs.Minimum, Math.Min(SldClearMs.Maximum, c.ClearPeekDelayMs));
//                SldFlipGuard.Value = Math.Max(SldFlipGuard.Minimum, Math.Min(SldFlipGuard.Maximum, c.FlipGuardMs));
//                SldFlipHeal.Value = Math.Max(SldFlipHeal.Minimum, Math.Min(SldFlipHeal.Maximum, c.FlipHealRounds));
//                SldHealGap.Value = Math.Max(SldHealGap.Minimum, Math.Min(SldHealGap.Maximum, c.FlipHealGapMs));
//                SldCascade.Value = Math.Max(SldCascade.Minimum, Math.Min(SldCascade.Maximum, c.CascadeGapMs));
//            }
//            CmbPlayMode.SelectedIndex = (c.PlayMode == "rotate") ? 1 : 0;
//            if (CascadeGroup != null)
//                CascadeGroup.Visibility = c.PlayMode == "rotate" ? Visibility.Visible : Visibility.Collapsed;
//            RefreshGlobalFolderText(c);
//            UpdateAllValueLabels();
//            UpdateBeatSafetyHint(c);
//            ShowEffectiveInterval(c);
//        }

//        /// <summary>把滑杆当前值写成文字。拖的时候只调它，不写盘。</summary>
//        private void UpdateAllValueLabels()
//        {
//            if (TxtBeatValue == null || SldBeatMs == null) return;
//            TxtBeatValue.Text = SecText(SldBeatMs.Value);
//            TxtSafetyValue.Text = ((int)Math.Round(SldBeatSafety.Value)) + " / 100";
//            TxtSettleValue.Text = ((int)Math.Round(SldSettleMs.Value)) + " ms";
//            TxtClearValue.Text = ((int)Math.Round(SldClearMs.Value)) + " ms";
//            TxtFlipGuardValue.Text = ((int)Math.Round(SldFlipGuard.Value)) + " ms";
//            TxtFlipHealValue.Text = ((int)Math.Round(SldFlipHeal.Value)) + " 轮";
//            TxtHealGapValue.Text = ((int)Math.Round(SldHealGap.Value)) + " ms";
//            TxtCascadeValue.Text = SldCascade.Value <= 0 ? "同时换" : ((int)Math.Round(SldCascade.Value)) + " ms";
//        }

        private static string SecText(double ms)
        {
            double s = ms / 1000.0;
            return (Math.Abs(s - Math.Round(s)) < 0.05)
                ? ((int)Math.Round(s)) + " 秒"
                : s.ToString("0.0") + " 秒";
        }

        /// <summary>把滑杆读回配置并落盘。滑杆的范围就是合法范围，不需要再校验。</summary>
//        private void ApplySlidersToConfig()
//        {
//            if (SldBeatMs == null) return;
//            try
//            {
//                var c = SlideEngine.Load();
//                c.BeatMs = (int)Math.Round(SldBeatMs.Value);
//                c.BeatSafety = (int)Math.Round(SldBeatSafety.Value);
//                c.StartMenuSettleMs = (int)Math.Round(SldSettleMs.Value);
//                c.ClearPeekDelayMs = (int)Math.Round(SldClearMs.Value);
//                c.FlipGuardMs = (int)Math.Round(SldFlipGuard.Value);
//                c.FlipHealRounds = (int)Math.Round(SldFlipHeal.Value);
//                c.FlipHealGapMs = (int)Math.Round(SldHealGap.Value);
//                c.CascadeGapMs = (int)Math.Round(SldCascade.Value);
//                SlideEngine.Save(c);
//                SlideEngine.RefreshRuntime();
//                UpdateAllValueLabels();
//                UpdateBeatSafetyHint(c);
//                ShowEffectiveInterval(c);
//            }
//            catch (Exception ex) { TxtStatus.Text = "保存失败：" + ex.Message; }
//        }

//        private void OnBeatSliderChanged(object sender, RangeBaseValueChangedEventArgs e)
//        {
//            if (_loading || TxtBeatValue == null) return;
//            UpdateAllValueLabels();
//            QueueApply();
//        }

//        private void OnBeatSafetyChanged(object sender, RangeBaseValueChangedEventArgs e)
//        {
//            if (_loading || TxtSafetyValue == null) return;
//            UpdateAllValueLabels();
//            QueueApply();
//        }

//        private void OnSettleSliderChanged(object sender, RangeBaseValueChangedEventArgs e)
//        {
//            if (_loading || TxtSettleValue == null) return;

//            UpdateAllValueLabels();
//            QueueApply();
//        }

//        private void OnClearSliderChanged(object sender, RangeBaseValueChangedEventArgs e)
//        {
//            if (_loading || TxtClearValue == null) return;
//            UpdateAllValueLabels();
//            QueueApply();
//        }

//        private void OnFlipGuardChanged(object sender, RangeBaseValueChangedEventArgs e)
//        {
//            if (_loading || TxtFlipGuardValue == null) return;
//            UpdateAllValueLabels();
//            QueueApply();
//        }

//        private void OnFlipHealChanged(object sender, RangeBaseValueChangedEventArgs e)
//        {
//            if (_loading || TxtFlipHealValue == null) return;
//            UpdateAllValueLabels();
//            QueueApply();
//        }

//        private void OnHealGapChanged(object sender, RangeBaseValueChangedEventArgs e)
//        {
//            if (_loading || TxtHealGapValue == null) return;
//            UpdateAllValueLabels();
//            QueueApply();
//        }

//        private void OnCascadeChanged(object sender, RangeBaseValueChangedEventArgs e)
//        {
//            if (_loading || TxtCascadeValue == null) return;
//            UpdateAllValueLabels();
//            QueueApply();
//        }

//        /// <summary>稳度提示：这个档位下渲染余量多少、8 块实际一拍多长。</summary>
//        private void UpdateBeatSafetyHint(SlideConfig c)
//        {
//            if (TxtBeatSafetyHint == null) return;
//            if (c == null) c = SlideEngine.Load();
//            int pad = 150 + Math.Max(0, Math.Min(100, c.BeatSafety)) * 25;
//            TxtBeatSafetyHint.Text = "渲染余量 " + pad + "ms";
//        }

        private void RefreshGlobalFolderText(SlideConfig c)
        {
            string folder = c.Folder ?? "";
            TxtGlobalFolder.Text = string.IsNullOrWhiteSpace(folder) ? "还没选（每块磁贴可单独选）" : folder;
        }

        private async void OnPickGlobalFolder(object sender, RoutedEventArgs e)
        {
            try
            {
                string picked = await NativePicker.PickFolderAsync();
                if (string.IsNullOrWhiteSpace(picked)) return;

                string imported = await RunImport(() => ImageGallery.ImportFolder(picked));
                var c = SlideEngine.Load();
                SlideEngine.SetFolder(c, 0, imported);
                if (c.Folders != null) c.Folders.Clear();
                SlideEngine.Save(c);
                SlideEngine.RefreshRuntime();
                RefreshGlobalFolderText(c);
                BuildTileCards();
                TxtStatus.Text = "所有磁贴现在都用这个文件夹（已清掉每块单独选的文件夹）。"
                    + (imported != picked ? " 图片已导入 C 盘图库。" : "");
            }
            catch (Exception ex) { TxtStatus.Text = "导入文件夹失败：" + ex.Message; }
        }

        private async System.Threading.Tasks.Task<string> RunImport(System.Func<string> f)
        {
            return await System.Threading.Tasks.Task.Run(f);
        }

        /// <summary>引擎按真实可播块数排拍，界面也按同一个数显示，块数涨到几十块时数字才不会骗人。</summary>
        private static int PlayableTileCount()
        {
            try
            {
                var c = SlideEngine.Load();
                int n = 0;
                foreach (var t in StudioStore.Load().Tiles)
                    if (SlideEngine.DynamicOn(c, t.Id) && SlideEngine.PushOn(c, t.Id)) n++;
                return n;
            }
            catch { return 0; }
        }

        /// <summary>把「实际一拍」算给用户看：和引擎排节拍用的是同一个函数（RealBeatMs），
        /// 所以这里显示多少，磁贴就真的多少毫秒换一次。</summary>
//        private void ShowEffectiveInterval(SlideConfig c)
//        {
//            try
//            {
//                if (c == null) c = SlideEngine.Load();
//                int count = PlayableTileCount();
//                int real = SlideEngine.RealBeatMs(c, count);
//                if (TxtBeatLimit != null) TxtBeatLimit.Text = "实际 " + SecText(real) + "（" + count + " 块）";
//                if (TxtPlayModeHint != null) TxtPlayModeHint.Text = "";
//            }
//            catch { }
//        }

//        /// <summary>显眼的那个保存按钮：滑杆本来已经即时生效，这里整份确认一次并报出结果。</summary>
//        private void OnSaveGlobal(object sender, RoutedEventArgs e)
//        {
//            if (_applyTimer != null) _applyTimer.Stop();
//            ApplySlidersToConfig();
//            var c = SlideEngine.Load();
//            int count = PlayableTileCount();
//            if (GlobalStatus != null)
//                GlobalStatus.Text = "已保存并生效："
//                    + (c.PlayMode == "rotate" ? "轮播" : "同步") + " · flip 翻转 · 一拍 "
//                    + SecText(SlideEngine.RealBeatMs(c, count)) + "（" + count + " 块）。下一拍就按这个走。";
//        }

        private void OnStartClick(object sender, RoutedEventArgs e)
        {
            // 幂等：已经在跑就别重来，避免快速连点把状态机搅乱。
            if (SlideEngine.IsRunning)
            {
                TxtStatus.Text = "已经在播放中。";
                return;
            }
            var c = SlideEngine.Load();
            c.Unit = "sec";
            // Enabled=true 和写盘交给 Start 内部统一做（一处真值），这里不再自己 Save：

            SlideEngine.Start(c);
            TxtStatus.Text = "已开始播放：" + (SlideEngine.LastNote ?? "打开开始菜单看效果");
        }

        private void OnStopClick(object sender, RoutedEventArgs e)
        {
            SlideEngine.Stop();
            TxtStatus.Text = "已停止。";
        }


        private void OnNextClick(object sender, RoutedEventArgs e)
        {

            SlideEngine.Next();
            TxtStatus.Text = "已推下一张（同步对齐到这一拍）。";
        }

        private void OnReloadClick(object sender, RoutedEventArgs e)
        {

            SlideEngine.Reload();
            TxtStatus.Text = "已清干净所有磁贴的推送，下一拍重新换图。";
        }

        private void BuildTileCards()
        {
            TileCards.Children.Clear();
            var c = SlideEngine.Load();
            var studio = StudioStore.Load();
            foreach (var t in studio.Tiles)
            {
                var card = new Border
                {
                    Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(
                        Windows.UI.Color.FromArgb(18, 0, 0, 0)),
                    BorderBrush = new Microsoft.UI.Xaml.Media.SolidColorBrush(
                        Windows.UI.Color.FromArgb(40, 128, 128, 128)),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new Microsoft.UI.Xaml.CornerRadius(6),
                    Padding = new Thickness(14)
                };

                var root = new StackPanel { Spacing = 8 };

                var head = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
                var thumb = new Image
                {
                    Width = 32, Height = 32,
                    Source = TilesPage.ThumbFor(t),
                    VerticalAlignment = VerticalAlignment.Center
                };
                head.Children.Add(thumb);
                var title = new TextBlock
                {
                    Text = StudioStore.ShowName(t),
                    FontSize = 14, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                    VerticalAlignment = VerticalAlignment.Center
                };
                head.Children.Add(title);
                root.Children.Add(head);

                var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 14 };

                var dyn = new ToggleSwitch
                {
                    Header = "推图",
                    IsOn = SlideEngine.PushOn(c, t.Id),
                    OnContent = "推图", OffContent = ""
                };
                int tileId = t.Id;
                dyn.Toggled += (s, e) =>
                {
                    if (_loading) return;
                    SlideEngine.SetPush(tileId, dyn.IsOn);
                    TxtStatus.Text = StudioStore.NameOf(tileId)
                        + (dyn.IsOn ? " 已开始推图。" : " 已停止推图（磁贴仍是动态）。");
                };
                row.Children.Add(dyn);

                string folder = SlideEngine.FolderFor(c, t.Id);
                bool hasPics = c.HasPics(t.Id);
                var picSet = c.PicsOf(t.Id);
                string picSummary = hasPics
                    ? "大 " + picSet.Large.Count + " · 宽 " + picSet.Wide.Count
                      + " · 中 " + picSet.Medium.Count + " · 小 " + picSet.Small.Count + " 张"
                    : (string.IsNullOrWhiteSpace(folder) ? "还没选图" : folder);

                var picBox = new TextBlock
                {
                    Text = picSummary,
                    FontSize = 12, Opacity = 0.7, TextWrapping = TextWrapping.Wrap,
                    Tag = t.Id
                };
                var picBtn = new Button { Content = "选图", Tag = t.Id, FontSize = 12 };
                picBtn.Click += OnPickPics;

                var folderBtn = new Button { Content = "选文件夹", Tag = t.Id, FontSize = 12, Opacity = 0.65 };
                folderBtn.Click += OnPickFolder;

                var picRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
                picRow.Children.Add(picBtn);
                picRow.Children.Add(folderBtn);
                picRow.Children.Add(picBox);

                root.Children.Add(row);
                root.Children.Add(picRow);
                card.Child = root;
                TileCards.Children.Add(card);
            }
        }

        /// <summary>「播放编排」下拉**选完立即生效**：写 PlayMode → 重建列表 → 让常驻引擎
        /// 下一拍就按新编排走。以前只能靠页面底部「保存」，只改下拉不点保存会完全不生效，
        /// 表现就是「选轮播也是同步、选同步也是同步」。</summary>
        private void OnPlayModeChanged(object sender, SelectionChangedEventArgs e)
        {
            // 控件初始化阶段（还没加载完配置）触发时不要写盘，否则会把配置覆盖成默认值。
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

//        private void UpdatePlayModeHint(string mode)
//        {
//            bool rotate = string.Equals(mode, "rotate", StringComparison.OrdinalIgnoreCase);
//            string text = rotate ? "轮播（每块按组内序号错开一张）" : "同步（全屏同一张）";
//            if (TxtPlayModeHint != null) TxtPlayModeHint.Text = "已立即生效";
//            if (CascadeGroup != null)
//                CascadeGroup.Visibility = rotate ? Visibility.Visible : Visibility.Collapsed;
//            TxtStatus.Text = "播放编排已切为：" + text + "，已立即生效。";
//            ShowEffectiveInterval(SlideEngine.Load());
//        }

        private async void OnPickPics(object sender, RoutedEventArgs e)
        {
            if ((sender as Button)?.Tag is not int id) return;
            var c = SlideEngine.Load();
            var set = c.PicsOf(id);
            string name = null;
            try
            {
                foreach (var t in StudioStore.Load().Tiles)
                    if (t.Id == id) { name = StudioStore.ShowName(t); break; }
            }
            catch { }

            var dlg = new PicPickerDialog(id, set, name) { XamlRoot = XamlRoot };
            await dlg.ShowAsync();
            if (!dlg.Saved)
            {
                BuildTileCards();
                return;
            }

            try
            {
                await System.Threading.Tasks.Task.Run(() => ImageGallery.ImportPicSet(set));
                c = SlideEngine.Load();
                c.TilePictures["T" + id] = set;
                SlideEngine.Save(c);
                SlideEngine.RefreshRuntime();
                BuildTileCards();
                TxtStatus.Text = StudioStore.NameOf(id) + " 已选图：" + dlg.Summary() + "（已导入 C 盘图库）。开始播放后按这个顺序换。";
            }
            catch (Exception ex) { TxtStatus.Text = "导入选图失败：" + ex.Message; }
        }

        private async void OnPickFolder(object sender, RoutedEventArgs e)
        {
            if ((sender as Button)?.Tag is not int id) return;
            try
            {
                string picked = await NativePicker.PickFolderAsync();
                if (string.IsNullOrWhiteSpace(picked)) return;
                string imported = await RunImport(() => ImageGallery.ImportFolder(picked));
                var c = SlideEngine.Load();
                SlideEngine.SetFolder(c, id, imported);
                SlideEngine.Save(c);
                SlideEngine.RefreshRuntime();
                BuildTileCards();
                TxtStatus.Text = StudioStore.NameOf(id) + " 图片文件夹已更新"
                    + (imported != picked ? "，图片已导入 C 盘图库" : "") + "（有手动选图时以选图为准）。";
            }
            catch (Exception ex) { TxtStatus.Text = "导入文件夹失败：" + ex.Message; }
        }
    }
}
