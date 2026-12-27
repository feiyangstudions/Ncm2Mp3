using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Ncm2Mp3GUI.Helpers;

namespace Ncm2Mp3GUI
{
    // MainPage 的“搜索框”部分：建议内容的维护、按“歌名包含”过滤列表、查询按钮的处理。
    public sealed partial class MainPage
    {
        /// <summary>
        /// 刷新搜索框的建议内容：取列表里所有条目的歌名（去重），
        /// 并按搜索框当前文本做“包含”筛选。添加 / 删除 / 清空条目时调用。
        /// 直接改 _suggestions 这个集合（ItemsSource 只设一次），避免替换 ItemsSource 让下拉列表复位。
        /// </summary>
        private void UpdateSearchSuggestions()
        {
            string text = (SearchBox.Text ?? string.Empty).Trim();
            var titles = new List<string>();
            foreach (var item in MediaList.Items)
            {
                string title = item.Title;
                if (string.IsNullOrEmpty(title)) continue;
                if (text.Length > 0 && !StringHelper.ContainsIgnoreCase(title, text)) continue;
                if (!titles.Contains(title)) titles.Add(title);
            }

            if (_suggestions.SequenceEqual(titles)) return; // 没变化就不动，免得把已经展开的下拉刷新掉
            _suggestions.Clear();
            foreach (var title in titles)
            {
                _suggestions.Add(title);
            }
        }

        /// <summary>按关键字过滤列表：歌名包含关键字的保留，其余的隐藏；关键字为空则全部恢复显示。</summary>
        private void ApplySearchFilter(string? query)
        {
            _activeQuery = (query ?? string.Empty).Trim();
            foreach (var item in MediaList.Items)
            {
                item.IsVisible = _activeQuery.Length == 0 || StringHelper.ContainsIgnoreCase(item.Title, _activeQuery);
            }
        }

        /// <summary>提交一次搜索：按“歌名包含”过滤（不必是完整歌名），并收起建议列表。</summary>
        private void SubmitSearch(string? query)
        {
            ApplySearchFilter(query);
            SearchBox.IsSuggestionListOpen = false;
        }

        /// <summary>点进搜索框就展开建议列表（这时还没输入文字，列出全部歌名）。</summary>
        private void SearchBox_GotFocus(object sender, RoutedEventArgs e)
        {
            UpdateSearchSuggestions();
            if (_suggestions.Count == 0) return; // 列表还是空的，没有可建议的
            // 放到下一次 UI 调度再展开，避免被控件自己“刚拿到焦点”的逻辑盖掉
            DispatcherQueue.TryEnqueue(() =>
            {
                if (_suggestions.Count > 0)
                {
                    SearchBox.IsSuggestionListOpen = true;
                }
            });
        }

        /// <summary>等 AutoSuggestBox 应用模板后，找到模板里的查询按钮并挂上兜底处理。</summary>
        private void SearchBox_Loaded(object sender, RoutedEventArgs e)
        {
            if (_queryButtonHooked) return;
            var queryButton = SearchBox.FindDescendant<Button>("QueryButton");
            if (queryButton == null) return; // 没找到就只依赖 QuerySubmitted
            _queryButtonHooked = true;
            // Click：个别情况下点查询图标不会触发 QuerySubmitted，这里直接补一次搜索
            queryButton.Click += SearchBox_QueryButton_Click;
            // PointerPressed（handledEventsToo）：建议下拉展开时第一次点击可能只被用来关掉下拉被吞掉，
            // 这里连“被处理过的”按下事件也监听，保证按下查询按钮就能出结果
            queryButton.AddHandler(UIElement.PointerPressedEvent,
                new PointerEventHandler(SearchBox_QueryButton_PointerPressed), true);
        }

        private void SearchBox_QueryButton_Click(object sender, RoutedEventArgs e)
        {
            SubmitSearch(SearchBox.Text);
        }

        private void SearchBox_QueryButton_PointerPressed(object sender, PointerRoutedEventArgs e)
        {
            SubmitSearch(SearchBox.Text);
        }

        private void SearchBox_TextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args)
        {
            // 只响应用户输入，忽略程序设置文本（清空 / 选中建议）带来的变更
            if (args.Reason != AutoSuggestionBoxTextChangeReason.UserInput) return;
            string text = (sender.Text ?? string.Empty).Trim();
            if (text.Length == 0)
            {
                // 搜索框被清空：之前隐藏的条目全部恢复显示，建议也恢复为全部歌名
                ApplySearchFilter(string.Empty);
            }
            UpdateSearchSuggestions();
            // 边输入边搜索
            SubmitSearch(sender.Text);
        }

        private void SearchBox_QuerySubmitted(AutoSuggestBox sender, AutoSuggestBoxQuerySubmittedEventArgs args)
        {
            // 回车 / 点击查询图标 / 选中建议都会走到这里，统一按“歌名包含”过滤
            SubmitSearch(args.ChosenSuggestion as string ?? args.QueryText ?? sender.Text);
        }

        private void SearchBox_SuggestionChosen(AutoSuggestBox sender, AutoSuggestBoxSuggestionChosenEventArgs args)
        {
            string title = args.SelectedItem as string ?? string.Empty;
            sender.Text = title;   // 把选中的建议填回搜索框
            SubmitSearch(title);   // 并立即按它过滤
        }
    }
}
