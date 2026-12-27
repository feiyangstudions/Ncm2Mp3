# Ncm2Mp3

一个桌面工具：把网易云音乐下载的 `.ncm` 文件解密转换为 `.mp3` / `.flac`。

解密逻辑在独立的类库 `Ncm2Mp3` 中（不依赖 UI），界面在 `Ncm2Mp3GUI` 中。

## 功能

- **添加文件**：点击虚线区域选择文件（可多选），或直接把 `.ncm` 文件拖进窗口；也可以「从文件夹导入」批量添加。多次添加的内容会**追加**到列表末尾，不会清空已有条目。
- **条目信息**：每条显示封面、歌名，以及「艺人 / 专辑 / 实际格式 / 时长」。
- **播放**：用系统关联的播放程序打开转换出来的音频。
- **另存为**：弹出保存单个文件的对话框（确认按钮显示为「另存为」），把音频保存到指定位置。
- **删除**：删除列表条目，同时清理它在临时目录里对应的输出音频、原始 `.ncm` 副本和封面。
- **保存全部**：选一个文件夹，把列表里所有条目的输出音频复制过去。
- **清空列表**：清空所有条目，并清理临时目录里的对应文件。
- **搜索**：搜索框会给出列表中的歌名建议；按「歌名包含」过滤，不匹配的条目隐藏，清空搜索框后恢复显示。
- **列表动画**：条目添加（滑入淡入）、被搜索隐藏 / 重新显示、删除、清空列表都有过渡动画。
- **临时文件清理**：程序运行期间在 `%TEMP%` 下创建 `N2MGUI********.tmp` 目录存放中间文件，退出时自动整体删除。
- **本地化**：界面文本支持简体中文（`zh-CN`）和英文（`en-US`）。

## 环境要求

- Windows 10 1809（17763）或更高版本
- .NET 10 SDK（项目目标框架 `net10.0-windows10.0.26100.0`）
- Visual Studio 2022 或更高版本（安装「Windows 应用开发」相关组件），或直接使用 `dotnet` CLI
- NuGet 包：`Microsoft.WindowsAppSDK`、`Microsoft.Windows.SDK.BuildTools`、`Microsoft.Windows.SDK.BuildTools.WinApp`

项目以非打包（unpackaged）方式构建，自带 Windows 应用 SDK 运行时（`WindowsAppSDKSelfContained=true`）。

## 构建与运行

```powershell
# 构建整个解决方案
dotnet build Ncm2Mp3GUI.slnx

# 只构建界面项目
dotnet build Ncm2Mp3GUI/Ncm2Mp3GUI.csproj

# 运行
dotnet run --project Ncm2Mp3GUI/Ncm2Mp3GUI.csproj
```

也可以在 Visual Studio 中打开 `Ncm2Mp3GUI.slnx` 后直接启动调试（平台可选 x86 / x64 / ARM64）。

## 项目结构

```
Ncm2Mp3GUI.slnx                     解决方案
Ncm2Mp3/                            .ncm 解密类库（net8.0，无 UI 依赖）
  NcmConverter.cs                   解密入口：ReadTrackInfo / Convert，以及可替换的密钥与前缀
  NcmFile.cs, NcmStreamMask.cs      文件结构与流密钥处理
  NcmMetadata.cs, NcmTrackInfo.cs   元数据与解析结果
  NcmAudioFormat.cs, NcmFormatException.cs
  Id3v2TagBuilder.cs                ID3v2 标签写入
  MiniJson.cs                       轻量 JSON 解析
Ncm2Mp3GUI/                         WinUI 3 界面项目
  App.xaml(.cs)                     应用入口、全局资源、本地化字符串读取
  MainWindow.xaml(.cs)              主窗口（自定义标题栏 + 页面框架）
  MainPage.xaml                    主页面布局
  MainPage.xaml.cs                  页面状态字段、构造函数、窗口生命周期、拖放区、选择文件的入口
  MainPage.xaml.Items.cs            列表条目：添加（转换）、播放、另存为、删除、清空列表、保存全部
  MainPage.xaml.Search.cs           搜索框：建议内容、过滤、查询按钮
  Controls/MediaListControl.xaml(.cs)  列表控件（ScrollViewer + ItemsControl）
  Controls/MediaItemControl.xaml(.cs)  单个条目控件（封面、信息、按钮、动画）
  Models/MediaItem.cs               条目数据模型（含 IsVisible，用于搜索过滤）
  Models/RelayCommand.cs            命令实现
  Helpers/FileSystemHelper.cs       临时文件相关：唯一路径、按文件头判断图片扩展名、安全删除
  Helpers/VisualTreeHelperExtensions.cs  视觉树中按名称查找元素的扩展方法
  Helpers/StringHelper.cs           字符串辅助（忽略大小写的包含判断）
  Helpers/DialogHelper.cs           消息提示框
  TempFolderStringHelper.cs         临时目录名生成
  Strings/zh-CN/Resources.resw      简体中文资源
  Strings/en-US/Resources.resw      英文资源
  Assets/                           图标等资源
externals/FToolkit/                 第三方控件程序集
```

## 代码组织约定

- `MainPage` 使用 `partial` 拆分：`MainPage.xaml.cs` 只放与页面 / 窗口 / 拖放区 / 文件选择窗口相关的代码，其余按功能放进 `MainPage.xaml.Items.cs`、`MainPage.xaml.Search.cs`。
- 与界面无关的小工具放在 `Helpers/` 下的静态类里。
- 列表容器必须处在有高度约束的布局中（页面根用 `Grid`，列表所在行用 `*`），否则 `ScrollViewer` 拿不到可用高度，滚动条不会出现。

## 本地化约定

- 代码里用 `App.GetLocalizedString("页面名/键名")` 读取资源（代码里用正斜杠），例如 `App.GetLocalizedString("MainPage/SaveFailedMessage")`；而 `.resw` 里的键名写成 `页面名.键名`，例如 `MainPage.SaveFailedMessage`。
- XAML 里用 `x:Uid="控件名"`，对应的资源键为 `控件名` 加属性名，例如 `PlayButton.ToolTipService.ToolTip`、`ClearButton.Text`。
- 新增文本时请在 `Strings/zh-CN/Resources.resw` 与 `Strings/en-US/Resources.resw` 中同步添加同名键。

## 临时文件

- 每次启动会在 `%TEMP%` 下创建 `N2MGUI********.tmp`：
  - 根目录：添加时复制进来的 `.ncm` 副本
  - `Output/`：转换后的 `.mp3` / `.flac`
  - `Covers/`：封面图片
- 「另存为」「保存全部」会把文件复制到用户选择的位置；删除条目、清空列表会清理对应的临时文件；程序退出时会删除整个临时目录。
