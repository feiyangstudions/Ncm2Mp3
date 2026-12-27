using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;

namespace Ncm2Mp3GUI.Helpers
{
    /// <summary>视觉树相关的扩展方法。</summary>
    internal static class VisualTreeHelperExtensions
    {
        /// <summary>在视觉树里按 x:Name 找第一个 T 类型的后代元素，找不到返回 null。</summary>
        public static T? FindDescendant<T>(this DependencyObject root, string name) where T : FrameworkElement
        {
            int count = VisualTreeHelper.GetChildrenCount(root);
            for (int i = 0; i < count; i++)
            {
                var child = VisualTreeHelper.GetChild(root, i);
                if (child is T element && element.Name == name) return element;
                var result = child.FindDescendant<T>(name);
                if (result != null) return result;
            }
            return null;
        }
    }
}
