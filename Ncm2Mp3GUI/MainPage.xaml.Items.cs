using Microsoft.UI.Xaml;
using Microsoft.Windows.Storage.Pickers;
using Windows.Storage;
using Windows.System;
using Ncm2Mp3;
using Ncm2Mp3GUI.Helpers;
using Ncm2Mp3GUI.Models;
using System.Linq.Expressions;

namespace Ncm2Mp3GUI
{
    // MainPage 的“列表条目”部分：把选中的 ncm 转换后加入列表，以及条目上的播放 / 另存为 / 删除、
    // 还有“保存全部”和“清空列表”两个按钮。窗口、拖放区、搜索框分别在 MainPage.xaml.cs 和 MainPage.xaml.Search.cs。
    public sealed partial class MainPage
    {
        /// <summary>把一批 .ncm 文件转换成音频并追加到列表末尾（同名文件自动改名，不会清空已有列表）。</summary>
        private void ConvertAndAddItems(List<string> filePaths)
        {
            if (filePaths == null || filePaths.Count == 0) return;
            // 追加到列表末尾：不再删除已有的临时目录 / 列表，同名文件用 (2)、(3)… 区分
            Directory.CreateDirectory(TempDirPath);
            Directory.CreateDirectory(Path.Combine(TempDirPath, "Covers"));
            Directory.CreateDirectory(Path.Combine(TempDirPath, "Output"));
            foreach (var filePath in filePaths)
            {
                if(File.Exists(filePath))
                {
                    var trackInfo = NcmConverter.ReadTrackInfo(filePath);
                    // 封面存成临时目录下的本地文件，文件名用序号而不是歌曲标题
                    // （标题可能含 \ / : * ? " < > | 等非法字符，也可能重名），扩展名按图片内容判断。
                    // ImagePath 直接传这个本地路径，由 MediaItemControl 自己读取解码。
                    string coverPath = string.Empty;
                    if (trackInfo.Cover != null && trackInfo.Cover.Length > 0)
                    {
                        coverPath = Path.Combine(TempDirPath, "Covers", $"cover_{_coverIndex++}{FileSystemHelper.GetImageExtension(trackInfo.Cover)}");
                        File.WriteAllBytes(coverPath, trackInfo.Cover);
                    }
                    var outputfilename = $"{Path.GetFileNameWithoutExtension(filePath)}.{trackInfo.Metadata.DeclaredFormat}";
                    var outputPath = FileSystemHelper.GetUniqueTempPath(Path.Combine(TempDirPath, "Output"), outputfilename);
                    var item = new MediaItem
                    {
                        ImagePath = coverPath,
                        OutputPath = outputPath,
                        GetTempOutputFile = () => 
                        {
                            if (!File.Exists(filePath)) throw new FileNotFoundException($"源文件不存在：{filePath}");
                            if (!File.Exists(outputPath))
                            {
                                // 转换后的音频文件不存在时才执行转换，避免重复转换
                                NcmConverter.Convert(filePath, outputPath);
                            }
                            return outputPath;
                        },
                        ConvertTo = outputPath =>
                        {
                            if (!File.Exists(outputPath))
                            {
                                NcmConverter.Convert(filePath, outputPath);
                            }
                        },
                        DeleteTempOutputFile = () => FileSystemHelper.TryDeleteTempFile(outputPath),
                        SourcePath = filePath,
                        Title = trackInfo.Metadata.Title,
                        Subtitle = App.GetLocalizedString("MediaItemControl/SubtitleFormat")
                            .Replace("{AR}", trackInfo.Metadata.Artist)
                            .Replace("{AL}", trackInfo.Metadata.Album)
                            .Replace("{F}", trackInfo.Metadata.DeclaredFormat.ToUpper())
                            .Replace("{L}", trackInfo.AudioLength.ToString(@"mm\:ss")),
                    };
                    item.PlayCommand = new RelayCommand(_ => _ = PlayItemAsync(item));
                    item.SaveAsCommand = new RelayCommand(_ => _ = SaveItemAsAsync(item));
                    item.DeleteCommand = new RelayCommand(_ => DeleteItem(item));
                    // 正在搜索时，新条目同样按“歌名是否包含关键字”决定显示 / 隐藏
                    item.IsVisible = _activeQuery.Length == 0 || StringHelper.ContainsIgnoreCase(item.Title, _activeQuery);
                    MediaList.AddItem(item);
                    UpdateSearchSuggestions(); // 把歌名加入搜索框的建议内容
                    MediaListEmptyTip.Visibility = Visibility.Collapsed;
                    MediaList.Visibility = Visibility.Visible;
                }
            }
        }

        /// <summary>用系统 shell 调起与音频关联的程序，播放临时目录里的输出文件。</summary>
        private async Task PlayItemAsync(MediaItem item)
        {
            if (item.SavedPath != string.Empty && File.Exists(item.SavedPath))
            {
                // 如果用户已经保存过这个条目，就直接播放保存后的文件，而不是转换临时文件
                try
                {
                    var file = await StorageFile.GetFileFromPathAsync(item.SavedPath);
                    var res = await Launcher.LaunchFileAsync(file);
                    if (!res)
                    {
                        await ShowMessageAsync(App.GetLocalizedString("MainPage/PlayFailedMessage"));
                    }
                }
                catch (Exception)
                {
                    await ShowMessageAsync(App.GetLocalizedString("MainPage/PlayFailedMessage"));
                }
                return;
            } else item.SavedPath = string.Empty; // 如果保存后的文件没了，清空避免下次判断出问题
            string outputpath;
            try { outputpath = item.GetTempOutputFile(); }
            catch (FileNotFoundException ex)
            {
                await ShowMessageAsync(App.GetLocalizedString("MainPage/SourceNotFoundMessage").Replace("{MESSAGE}", ex.Message));
                return;
            }
            if (string.IsNullOrEmpty(outputpath) || !File.Exists(outputpath)) return;
            try
            {
                var file = await StorageFile.GetFileFromPathAsync(outputpath);
                if (!await Launcher.LaunchFileAsync(file))
                {
                    await ShowMessageAsync(App.GetLocalizedString("MainPage/PlayFailedMessage"));
                }
            }
            catch (Exception)
            {
                await ShowMessageAsync(App.GetLocalizedString("MainPage/PlayFailedMessage"));
            }
        }

        /// <summary>弹出保存单个文件的窗口，把临时目录里的输出文件另存到用户选择的位置。</summary>
        private async Task SaveItemAsAsync(MediaItem item)
        {
            try
            {
                string extension = Path.GetExtension(item.OutputPath);
                var picker = new FileSavePicker(XamlRoot.ContentIslandEnvironment.AppWindowId)
                {
                    SuggestedStartLocation = PickerLocationId.MusicLibrary,
                    SuggestedFileName = Path.GetFileNameWithoutExtension(item.OutputPath),
                    DefaultFileExtension = extension
                };
                picker.FileTypeChoices.Add(App.GetLocalizedString("MainPage/AudioFileTypeName"), new List<string> { extension });

                var result = await picker.PickSaveFileAsync();
                if (result is null) return; // 用户取消了保存
                item.ConvertTo(result.Path);
                item.SavedPath = result.Path; // 保存成功后设置保存路径
            }
            catch (Exception ex)
            {
                await ShowMessageAsync(App.GetLocalizedString("MainPage/SaveFailedMessage").Replace("{MESSAGE}", ex.Message));
            }
        }

        /// <summary>删除列表条目，并清理该条目在临时目录里对应的输出音频、原始 ncm 副本和封面。</summary>
        private void DeleteItem(MediaItem item)
        {
            MediaList.RemoveItem(item);
            item.DeleteTempOutputFile();
            FileSystemHelper.TryDeleteTempFile(item.SourcePath);
            FileSystemHelper.TryDeleteTempFile(item.ImagePath);
            UpdateEmptyTip();
            UpdateSearchSuggestions(); // 同步移除搜索框里对应的建议
        }

        private void UpdateEmptyTip()
        {
            bool hasItems = MediaList.Items.Count > 0;
            MediaList.Visibility = hasItems ? Visibility.Visible : Visibility.Collapsed;
            MediaListEmptyTip.Visibility = hasItems ? Visibility.Collapsed : Visibility.Visible;
        }

        private async void ClearButton_Click(object sender, RoutedEventArgs e)
        {
            if (_isClearing) return; // 动画进行中，避免重复触发
            _isClearing = true;
            try
            {
                var items = MediaList.Items.ToList(); // 下面会清空集合，先把条目记下来
                if (items.Count > 0)
                {
                    await MediaList.PlayRemoveAllAnimationAsync(); // 先让所有条目播完退出动画
                }

                MediaList.ClearItems();
                // 同时删除这些条目在临时目录里对应的输出音频、原始 ncm 副本和封面
                foreach (var item in items)
                {
                    item.DeleteTempOutputFile();
                    FileSystemHelper.TryDeleteTempFile(item.SourcePath);
                    FileSystemHelper.TryDeleteTempFile(item.ImagePath);
                }
                _coverIndex = 0;
                _activeQuery = string.Empty;
                SearchBox.Text = string.Empty; // 触发的是 ProgrammaticChange，不会误走用户输入分支
                UpdateSearchSuggestions();
                UpdateEmptyTip();
            }
            finally
            {
                _isClearing = false;
            }
        }

        private async void SaveAllButton_Click(object sender, RoutedEventArgs e)
        {
            if (MediaList.Items.Count == 0) return;
            try
            {
                var picker = new FolderPicker(XamlRoot.ContentIslandEnvironment.AppWindowId)
                {
                    SuggestedStartLocation = PickerLocationId.MusicLibrary,
                    CommitButtonText = App.GetLocalizedString("MainPage/SaveAllCommitButtonText"),
                };
                var result = await picker.PickSingleFolderAsync();
                if (result is null) return; // 用户取消了选择

                foreach (var item in MediaList.Items)
                {
                    var path = Path.Combine(result.Path, Path.GetFileName(item.OutputPath));
                    item.ConvertTo(path);
                    item.SavedPath = path;
                }
            }
            catch (Exception ex)
            {
                await ShowMessageAsync(App.GetLocalizedString("MainPage/SaveFailedMessage").Replace("{MESSAGE}", ex.Message));
            }
        }
    }
}
