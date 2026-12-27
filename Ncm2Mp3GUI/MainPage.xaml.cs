using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.Windows.Storage.Pickers;
using System.Collections.ObjectModel;
using Windows.ApplicationModel.DataTransfer;
using Windows.Storage;
using Ncm2Mp3;
using Ncm2Mp3GUI.Helpers;
using Microsoft.UI;

namespace Ncm2Mp3GUI
{
    // 这个文件只放“页面 / 窗口 / 拖放区 / 打开文件窗口”相关的东西。
    // 其余按功能拆到同名的 partial 文件里：
    //   MainPage.xaml.Items.cs  —— 列表条目：添加、播放、另存为、删除、清空、保存全部
    //   MainPage.xaml.Search.cs —— 搜索框：建议内容、过滤、查询按钮
    public sealed partial class MainPage : Page
    {
        internal List<NcmTrackInfo> TrackInfos = new List<NcmTrackInfo>();
        internal string TempDirPath = Path.Combine(Path.GetTempPath(), TempFolderStringHelper.Generate("N2MGUI"));
        private int _coverIndex = 0; // 追加多批文件时封面文件名继续递增，避免覆盖
        private string _activeQuery = string.Empty; // 当前生效的搜索关键字（空 = 不过滤）
        private readonly ObservableCollection<string> _suggestions = new(); // 搜索框的建议内容（ItemsSource 只设一次，之后原地增删）
        private bool _isClearing;      // “清空列表”的收起动画进行中
        private bool _queryButtonHooked; // 是否已给模板里的查询按钮挂上 Click
        private bool _isWindowActive = true; // 主窗口当前是否处于活动状态（被文件对话框占着时为 false）

        public MainPage()
        {
            InitializeComponent();

            // 建议列表始终用同一个集合并原地更新：整体替换 ItemsSource 会让 AutoSuggestBox 的下拉列表复位（要点两次才选中）。
            SearchBox.ItemsSource = _suggestions;
            // 点进搜索框就展开建议列表（AutoSuggestBox 默认要输入文字才展开）。
            SearchBox.GotFocus += SearchBox_GotFocus;
            // 查询按钮在 AutoSuggestBox 的模板里，等控件 Loaded 后再找到它挂 Click 兜底。
            SearchBox.Loaded += SearchBox_Loaded;
        }

        private void MainPage_Loaded(object sender, RoutedEventArgs e)
        {
            // 软件退出时清空本次运行创建的 N2MGUI********.tmp 临时目录
            App.MainWindow.Closed += MainWindow_Closed;
            App.MainWindow.Activated += MainWindow_Activated;
        }

        private void MainWindow_Activated(object sender, WindowActivatedEventArgs args)
        {
            _isWindowActive = args.WindowActivationState != WindowActivationState.Deactivated;
        }

        /// <summary>
        /// 文件对话框弹出时主窗口会被禁用（不再活动）。文件选择器往往在对话框还没完全收起时
        /// 就把结果交回来，这时添加的条目会在对话框仍然盖着窗口时就把入场动画播完，看起来像没播。
        /// 这里等主窗口重新激活（或超时）再继续。
        /// </summary>
        private async Task WaitForWindowActivationAsync()
        {
            if (_isWindowActive) return;

            var tcs = new TaskCompletionSource();
            void OnActivated(object sender, WindowActivatedEventArgs args)
            {
                if (args.WindowActivationState == WindowActivationState.Deactivated) return;
                tcs.TrySetResult();
            }

            App.MainWindow.Activated += OnActivated;
            try
            {
                // 兜底超时：万一 Activated 不会再来，也不要一直卡着不添加文件
                await Task.WhenAny(tcs.Task, Task.Delay(1000));
            }
            finally
            {
                App.MainWindow.Activated -= OnActivated;
            }
        }

        private void MainWindow_Closed(object sender, WindowEventArgs args)
        {
            try
            {
                if (Directory.Exists(TempDirPath))
                {
                    Directory.Delete(TempDirPath, true);
                }
            }
            catch (Exception)
            {
                // 文件仍被占用等情况：忽略，系统会在后续清理临时目录
            }
        }

        /// <summary>弹出提示框（要挂在当前窗口的 XamlRoot 上，所以留在页面里；实现见 Helpers/DialogHelper）。</summary>
        private Task ShowMessageAsync(string message) => DialogHelper.ShowMessageAsync(XamlRoot, message);

        private async void DropAera_Click(object sender, RoutedEventArgs e)
        {
            var picker = new FileOpenPicker(XamlRoot.ContentIslandEnvironment.AppWindowId)
            {
                ViewMode = PickerViewMode.List,
                SuggestedStartLocation = PickerLocationId.MusicLibrary
            };
            picker.FileTypeFilter.Add(".ncm");

            var result = await picker.PickMultipleFilesAsync();
            if (result is null) return;
            List<string> filePaths = new List<string>();
            foreach (var file in result)
            {
                filePaths.Add(file.Path);
            }
            await WaitForWindowActivationAsync(); // 等文件对话框收起、主窗口重新激活，添加动画才看得见
            ConvertAndAddItems(filePaths);
        }

        private async void LoadFromFolderButton_Click(object sender, RoutedEventArgs e)
        {
            var picker = new FolderPicker(XamlRoot.ContentIslandEnvironment.AppWindowId)
            {
                ViewMode = PickerViewMode.List,
                SuggestedStartLocation = PickerLocationId.MusicLibrary
            };
            var result = await picker.PickSingleFolderAsync();
            if (result is null) return;
            List<string> filePaths = new List<string>();
            var dirPath = result.Path;
            foreach(var file in Directory.EnumerateFiles(dirPath))
            {
                if (File.Exists(file) && Path.GetExtension(file) == ".ncm") filePaths.Add(file);
            }
            ConvertAndAddItems(filePaths);
        }

        private async void DropAera_Drop(object sender, DragEventArgs e)
        {
            DashBorder.Stroke = new SolidColorBrush(Colors.Gray);
            if (!e.DataView.Contains(StandardDataFormats.StorageItems)) return; // 没东西就返回
            var items = await e.DataView.GetStorageItemsAsync();
            var files = items.OfType<StorageFile>().ToList(); // 过滤掉文件夹
            List<string> filePaths = new List<string>();
            foreach (var file in files)
            {
                if (file.FileType.ToLower() == ".ncm")
                {
                    filePaths.Add(file.Path);
                }
            }
            ConvertAndAddItems(filePaths);
        }

        private void DropAera_DragEnter(object sender, DragEventArgs e)
        {
            DashBorder.Stroke = new SolidColorBrush((Windows.UI.Color)Application.Current.Resources["SystemAccentColor"]);
        }

        private void DropAera_DragLeave(object sender, DragEventArgs e)
        {
            DashBorder.Stroke = new SolidColorBrush(Colors.Gray);
        }

        private void DropAera_DragOver(object sender, DragEventArgs e)
        {
            e.AcceptedOperation = DataPackageOperation.Copy;
            e.DragUIOverride.IsGlyphVisible = false; // 隐藏默认的拖放图标
            e.DragUIOverride.Caption = App.GetLocalizedString("DropAera/DragOverCaption"); // 设置自定义提示文本
        }
    }
}
