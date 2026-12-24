using Microsoft.UI.Xaml;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Windows.Storage;
using Windows.Storage.Pickers;
using WinRT.Interop;

namespace TTTTileStudio
{
    public static class NativePicker
    {
        public static readonly string[] ImageExts =
            { ".png", ".jpg", ".jpeg", ".bmp", ".gif", ".webp", ".tif", ".tiff" };
        public static readonly string[] ExeExts =
            { ".exe", ".bat", ".cmd", ".lnk", ".url" };

        private static Window Owner => App.MainWindow;

        private static void InitializePicker(object picker)
        {
            InitializeWithWindow.Initialize(picker, WindowNative.GetWindowHandle(Owner));
        }

        public static async Task<string> PickFileAsync(IEnumerable<string> extensions, string title = null)
        {
            try
            {
                var picker = new FileOpenPicker();
                if (!string.IsNullOrEmpty(title)) picker.CommitButtonText = title;
                if (extensions != null)
                {
                    foreach (string ext in extensions) picker.FileTypeFilter.Add(ext);
                }
                else picker.FileTypeFilter.Add("*");

                InitializePicker(picker);
                var file = await picker.PickSingleFileAsync();
                return file?.Path;
            }
            catch { return null; }
        }

        public static Task<string> PickImageAsync()
        {
            return PickFileAsync(ImageExts, "选择图片");
        }

        public static async Task<List<string>> PickImagesAsync()
        {
            var list = new List<string>();
            try
            {
                var picker = new FileOpenPicker();
                picker.CommitButtonText = "加入";
                foreach (string ext in ImageExts) picker.FileTypeFilter.Add(ext);
                InitializePicker(picker);
                var files = await picker.PickMultipleFilesAsync();
                if (files == null) return list;
                foreach (var f in files)
                {
                    if (f != null && !string.IsNullOrEmpty(f.Path)) list.Add(f.Path);
                }
            }
            catch { }
            return list;
        }

        public static Task<string> PickExecutableAsync()
        {
            return PickFileAsync(ExeExts, "选择程序");
        }

        public static async Task<string> PickFolderAsync()
        {
            try
            {
                var picker = new FolderPicker();
                picker.FileTypeFilter.Add("*");
                InitializePicker(picker);
                var folder = await picker.PickSingleFolderAsync();
                return folder?.Path;
            }
            catch { return null; }
        }
    }
}
