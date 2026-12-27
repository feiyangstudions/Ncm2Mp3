using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Ncm2Mp3GUI.Helpers
{
    /// <summary>简单的消息提示框。</summary>
    internal static class DialogHelper
    {
        /// <summary>在页面所在的窗口里弹出一个只有“确定”按钮的提示框。</summary>
        public static async Task ShowMessageAsync(XamlRoot xamlRoot, string message)
        {
            var dialog = new ContentDialog
            {
                XamlRoot = xamlRoot,
                Content = message,
                CloseButtonText = App.GetLocalizedString("Common/OKButtonText"),
            };
            await dialog.ShowAsync();
        }
    }
}
