using Microsoft.UI.Xaml;

namespace Ncm2Mp3GUI
{
    public sealed partial class MainWindow : Window
    {
        public MainWindow()
        {
            InitializeComponent();

            ExtendsContentIntoTitleBar = true;
            SetTitleBar(AppTitleBar);
            AppWindow.SetIcon("Assets/AppIcon.ico");
            AppWindow.SetTaskbarIcon("Assets/AppIcon.ico");

            RootFrame.Navigate(typeof(MainPage));
        }
    }
}
