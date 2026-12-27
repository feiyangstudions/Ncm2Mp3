using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Data;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Navigation;
using Ncm2Mp3GUI.Models;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Runtime.InteropServices.WindowsRuntime;
using Windows.Foundation;
using Windows.Foundation.Collections;

// To learn more about WinUI, the WinUI project structure,
// and more about our project templates, see: http://aka.ms/winui-project-info.

namespace Ncm2Mp3GUI.Controls
{
    public sealed partial class MediaListControl : UserControl
    {
        public MediaListControl()
        {
            InitializeComponent();
        }

        public ObservableCollection<MediaItem> Items { get; } = new();

        public void AddItem(MediaItem item) => Items.Add(item);

        public void RemoveItem(MediaItem item) => Items.Remove(item);

        public void ClearItems() => Items.Clear();

        /// <summary>
        /// 让列表里所有条目同时播退出动画，全部播完后返回。
        /// 调用方 await 它之后再 ClearItems()，这样“清空列表”也有收起动画。
        /// </summary>
        public async Task PlayRemoveAllAnimationAsync()
        {
            var tasks = new List<Task>();
            CollectRemoveAnimations(ItemsView, tasks);
            if (tasks.Count > 0)
            {
                await Task.WhenAll(tasks);
            }
        }

        private static void CollectRemoveAnimations(DependencyObject root, List<Task> tasks)
        {
            int count = VisualTreeHelper.GetChildrenCount(root);
            for (int i = 0; i < count; i++)
            {
                var child = VisualTreeHelper.GetChild(root, i);
                if (child is MediaItemControl control)
                {
                    tasks.Add(control.PlayRemoveAnimationAsync());
                }
                CollectRemoveAnimations(child, tasks);
            }
        }
    }
}
