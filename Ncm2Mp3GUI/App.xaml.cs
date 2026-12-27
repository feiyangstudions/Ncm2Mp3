using Microsoft.UI.Xaml;
using Microsoft.Windows.ApplicationModel.Resources;
using WinRT.Ncm2Mp3GUIVtableClasses;

namespace Ncm2Mp3GUI
{
    public partial class App : Application
    {
        private Window? _window;

        public static MainWindow MainWindow { get; private set; } = null!;

        /// <summary>主窗口当前是否处于活动状态（被文件对话框或其他窗口盖住时为 false）。</summary>
        public static bool IsMainWindowActive { get; private set; } = true;

        private static ResourceLoader LocalResources { get; } = new ResourceLoader();

        public App()
        {
            InitializeComponent();
        }

        protected override void OnLaunched(LaunchActivatedEventArgs args)
        {
            _window = new MainWindow();
            MainWindow = (MainWindow)_window;
            _window.Activated += (_, args) =>
                IsMainWindowActive = args.WindowActivationState != WindowActivationState.Deactivated;
            _window.Activate();
        }

        internal static string GetLocalizedString(string resourceKey)
        {
            try
            {
                return LocalResources.GetString(resourceKey);
            }
            catch (Exception ex)
            {
                return resourceKey;
            }
        }
    }
}
