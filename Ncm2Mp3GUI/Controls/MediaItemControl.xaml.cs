using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Data;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml.Media.Animation;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Navigation;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Threading.Tasks;
using System.Windows.Input;
using Windows.Foundation;
using Windows.Foundation.Collections;
using Windows.Storage.Streams;

namespace Ncm2Mp3GUI.Controls
{
    public sealed partial class MediaItemControl : UserControl
    {
        public MediaItemControl()
        {
            InitializeComponent();
            Loaded += MediaItemControl_Loaded; // 进入可视树时播放入场动画
        }

        /// <summary>本地图片文件路径（如 D:\Temp\Covers\cover_0.png），不是 URI 字符串。</summary>
        public static readonly DependencyProperty ImagePathProperty =
            DependencyProperty.Register(nameof(ImagePath), typeof(string),
                typeof(MediaItemControl),
                new PropertyMetadata(string.Empty, OnImagePathChanged));

        public string ImagePath
        {
            get => (string)GetValue(ImagePathProperty);
            set => SetValue(ImagePathProperty, value);
        }

        public static readonly DependencyProperty TitleProperty =
            DependencyProperty.Register(nameof(Title), typeof(string),
                typeof(MediaItemControl), new PropertyMetadata(string.Empty));

        public string Title
        {
            get => (string)GetValue(TitleProperty);
            set => SetValue(TitleProperty, value);
        }

        public static readonly DependencyProperty SubtitleProperty =
            DependencyProperty.Register(nameof(Subtitle), typeof(string),
                typeof(MediaItemControl), new PropertyMetadata(string.Empty));

        public string Subtitle
        {
            get => (string)GetValue(SubtitleProperty);
            set => SetValue(SubtitleProperty, value);
        }

        // 每次换路径就自增，异步解码完成后据此丢弃过期的结果
        private int _imageLoadId;

        private static async void OnImagePathChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var c = (MediaItemControl)d;
            var path = e.NewValue as string;
            int loadId = ++c._imageLoadId;

            if (string.IsNullOrWhiteSpace(path))
            {
                c.ImageSource = null;
                return;
            }

            try
            {
                // 直接把本地文件读进内存再解码：不依赖 file:/// URI 解析，
                // 也不会让 BitmapImage 长期占用文件句柄（否则下次清理临时目录会失败）。
                byte[] bytes = await File.ReadAllBytesAsync(path);
                if (loadId != c._imageLoadId) return; // 期间路径又变了，丢弃过期结果
                if (bytes.Length == 0)
                {
                    c.ImageSource = null;
                    return;
                }

                var bitmap = new BitmapImage();
                using (var stream = new InMemoryRandomAccessStream())
                {
                    using (var writer = new DataWriter(stream.GetOutputStreamAt(0)))
                    {
                        writer.WriteBytes(bytes);
                        await writer.StoreAsync();
                        await writer.FlushAsync();
                        writer.DetachStream();
                    }

                    stream.Seek(0);
                    await bitmap.SetSourceAsync(stream);
                }

                if (loadId != c._imageLoadId) return;
                c.ImageSource = bitmap;
            }
            catch (Exception)
            {
                // 文件不存在 / 不是可解码的图片：这一项留空，不影响列表其余项
                if (loadId == c._imageLoadId) c.ImageSource = null;
            }
        }

        // 泛型特性只能是基础类型，所以手动实现依赖属性
        public static readonly DependencyProperty ImageSourceProperty =
            DependencyProperty.Register(nameof(ImageSource), typeof(ImageSource),
                typeof(MediaItemControl), new PropertyMetadata(null));

        public ImageSource ImageSource
        {
            get => (ImageSource)GetValue(ImageSourceProperty);
            set => SetValue(ImageSourceProperty, value);
        }
        public static readonly DependencyProperty PlayCommandProperty =
            DependencyProperty.Register(nameof(PlayCommand), typeof(ICommand),
                typeof(MediaItemControl), new PropertyMetadata(null));

        public ICommand? PlayCommand
        {
            get => (ICommand?)GetValue(PlayCommandProperty);
            set => SetValue(PlayCommandProperty, value);
        }

        public static readonly DependencyProperty SaveAsCommandProperty =
            DependencyProperty.Register(nameof(SaveAsCommand), typeof(ICommand),
                typeof(MediaItemControl), new PropertyMetadata(null));

        public ICommand? SaveAsCommand
        {
            get => (ICommand?)GetValue(SaveAsCommandProperty);
            set => SetValue(SaveAsCommandProperty, value);
        }

        public static readonly DependencyProperty DeleteCommandProperty =
            DependencyProperty.Register(nameof(DeleteCommand), typeof(ICommand),
                typeof(MediaItemControl), new PropertyMetadata(null));

        public ICommand? DeleteCommand
        {
            get => (ICommand?)GetValue(DeleteCommandProperty);
            set => SetValue(DeleteCommandProperty, value);
        }

        // ================= 条目动画（添加 / 隐藏 / 删除） =================

        private const int ShowDurationMs = 220;   // 添加 / 重新显示
        private const int HideDurationMs = 180;   // 搜索不匹配时隐藏
        private const int RemoveDurationMs = 200; // 点击删除时的退出动画
        private const double SlideOffset = 16;    // 入场 / 退场的纵向位移

        private Storyboard? _storyboard;
        private bool _entrancePlayed; // 入场动画是否已经播过
        private bool _isDeleting;     // 删除动画进行中，避免重复触发

        /// <summary>搜索过滤用：false 时这一项会收起并隐藏。</summary>
        public static readonly DependencyProperty IsItemVisibleProperty =
            DependencyProperty.Register(nameof(IsItemVisible), typeof(bool),
                typeof(MediaItemControl), new PropertyMetadata(true, OnIsItemVisibleChanged));

        public bool IsItemVisible
        {
            get => (bool)GetValue(IsItemVisibleProperty);
            set => SetValue(IsItemVisibleProperty, value);
        }

        private static void OnIsItemVisibleChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            ((MediaItemControl)d).OnIsItemVisibleChanged((bool)e.NewValue);
        }

        private void OnIsItemVisibleChanged(bool isVisible)
        {
            if (!_entrancePlayed) return; // 还没进入可视树：初始状态交给 Loaded 决定
            if (isVisible)
            {
                PlayShowAnimation();
            }
            else
            {
                PlayHideAnimation();
            }
        }

        private bool _entrancePending; // 已经 Loaded，正在等下一帧真正出画后再启动入场动画

        private void MediaItemControl_Loaded(object sender, RoutedEventArgs e)
        {
            if (_entrancePlayed) return; // 只播一次入场动画
            _entrancePlayed = true;
            if (!IsItemVisible)
            {
                StopAnimation();
                Container.Visibility = Visibility.Collapsed;
                Container.Opacity = 0;
                return;
            }

            // 一次选 / 拖入多个文件时，很多条目会在同一轮里陆续 Loaded。这时候马上 Begin()，
            // 等这一大批条目量完、解码完、真正出帧时，两百多毫秒的动画早播完了，看起来就像“没播动画”。
            // 所以推迟到真正开始渲染下一帧（CompositionTarget.Rendering）时再启动，动画从看得见的那一刻起计时。
            _entrancePending = true;
            CompositionTarget.Rendering += CompositionTarget_Rendering;
            // 兜底：窗口不可见时不会出帧，Rendering 可能一直不来，用低优先级调度保证条目不会停在 Opacity=0
            DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, PlayPendingEntranceAnimation);
        }

        private void CompositionTarget_Rendering(object? sender, object e) => PlayPendingEntranceAnimation();

        /// <summary>启动还在排队的入场动画（已经播过 / 被隐藏 / 正在删除时什么都不做）。</summary>
        private void PlayPendingEntranceAnimation()
        {
            CompositionTarget.Rendering -= CompositionTarget_Rendering; // 只关心第一帧
            if (!_entrancePending) return;

            // 主窗口不在前台时先不播：比如刚关掉文件对话框，条目已经加进来了，
            // 但窗口还没重新激活——这时播了也没人看得见。等窗口重新激活后再播。
            if (!App.IsMainWindowActive)
            {
                App.MainWindow.Activated -= MainWindow_ActivatedForEntrance;
                App.MainWindow.Activated += MainWindow_ActivatedForEntrance;
                return;
            }

            _entrancePending = false;
            if (!IsItemVisible || _isDeleting) return;
            PlayShowAnimation();
        }

        private void MainWindow_ActivatedForEntrance(object sender, WindowActivatedEventArgs args)
        {
            if (args.WindowActivationState == WindowActivationState.Deactivated) return;
            App.MainWindow.Activated -= MainWindow_ActivatedForEntrance;
            PlayPendingEntranceAnimation();
        }

        /// <summary>入场 / 重新显示：淡入并向上滑入。</summary>
        private void PlayShowAnimation()
        {
            if (_isDeleting) return;
            _entrancePending = false;
            StopAnimation();
            Container.ClearValue(FrameworkElement.HeightProperty); // 恢复自动高度（隐藏时被固定过）
            Container.Visibility = Visibility.Visible;
            Container.Opacity = 0;
            SlideTransform.Y = SlideOffset;
            AnimateTo(1, 0, null, ShowDurationMs, null);
        }

        /// <summary>搜索不匹配时隐藏：淡出、上移，并把高度收拢到 0，不占列表空间。</summary>
        private void PlayHideAnimation()
        {
            if (_isDeleting) return;
            StopAnimation();
            PrepareVisibleBase(); // 基准值先设为“完全可见”，否则 Stop() 会还原成 XAML 的 Opacity=0，根本没得淡出
            double height = Container.ActualHeight;
            if (height > 0)
            {
                Container.Height = height; // 固定当前高度，才能把 Height 动画到 0
            }
            AnimateTo(0, -SlideOffset, 0, HideDurationMs, () =>
            {
                Container.Visibility = Visibility.Collapsed;
                Container.ClearValue(FrameworkElement.HeightProperty);
            });
        }

        /// <summary>
        /// 把 Opacity / 位移的本地基准值设成“完全可见”。
        /// 每次 Stop() 会把动画值还原到基准值，而 XAML 里初始 Opacity=0，
        /// 不先设回来的话隐藏 / 删除动画会一开始就瞬间消失，看不到过渡。
        /// </summary>
        private void PrepareVisibleBase()
        {
            Container.Opacity = 1;
            SlideTransform.Y = 0;
        }

        /// <summary>删除按钮：先播退出动画，动画结束后再执行 DeleteCommand 移除条目。</summary>
        private async void DeleteButton_Click(object sender, RoutedEventArgs e)
        {
            await PlayRemoveAnimationAsync();

            var command = DeleteCommand;
            if (command != null && command.CanExecute(null))
            {
                command.Execute(null);
            }
        }

        /// <summary>
        /// 播放退出动画（淡出 + 上移 + 高度收拢），动画播放完返回。
        /// 删除按钮和“清空列表”都用它。
        /// </summary>
        public Task PlayRemoveAnimationAsync()
        {
            if (_isDeleting)
            {
                return Task.CompletedTask; // 已经在退了，不重复播
            }

            _isDeleting = true;
            StopAnimation();
            PrepareVisibleBase();
            double height = Container.ActualHeight;
            if (height > 0)
            {
                Container.Height = height;
            }

            var tcs = new TaskCompletionSource();
            AnimateTo(0, -SlideOffset, 0, RemoveDurationMs, () => tcs.TrySetResult());
            return tcs.Task;
        }

        private void StopAnimation()
        {
            if (_storyboard == null) return;
            _storyboard.Stop();
            _storyboard = null;
        }

        /// <summary>统一构造并启动一个动画：透明度、纵向位移，可选的高度收拢。</summary>
        private void AnimateTo(double opacity, double slideY, double? height, int durationMs, Action? onCompleted)
        {
            var duration = new Duration(TimeSpan.FromMilliseconds(durationMs));
            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            var storyboard = new Storyboard();

            var opacityAnimation = new DoubleAnimation
            {
                To = opacity,
                Duration = duration,
                EasingFunction = ease,
            };
            Storyboard.SetTarget(opacityAnimation, Container);
            Storyboard.SetTargetProperty(opacityAnimation, "Opacity");
            storyboard.Children.Add(opacityAnimation);

            var slideAnimation = new DoubleAnimation
            {
                To = slideY,
                Duration = duration,
                EasingFunction = ease,
            };
            Storyboard.SetTarget(slideAnimation, SlideTransform);
            Storyboard.SetTargetProperty(slideAnimation, "Y");
            storyboard.Children.Add(slideAnimation);

            if (height.HasValue)
            {
                var heightAnimation = new DoubleAnimation
                {
                    To = height.Value,
                    Duration = duration,
                    EasingFunction = ease,
                    EnableDependentAnimation = true, // Height 影响布局，必须显式允许依赖动画
                };
                Storyboard.SetTarget(heightAnimation, Container);
                Storyboard.SetTargetProperty(heightAnimation, "Height");
                storyboard.Children.Add(heightAnimation);
            }

            if (onCompleted != null)
            {
                storyboard.Completed += (_, _) => onCompleted();
            }

            _storyboard = storyboard;
            storyboard.Begin();
        }
    }
}
