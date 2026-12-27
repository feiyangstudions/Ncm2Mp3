using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Text;
using System.Windows.Input;

namespace Ncm2Mp3GUI.Models
{
    public sealed class MediaItem : INotifyPropertyChanged
    {
        public string ImagePath { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string Subtitle { get; set; } = string.Empty;

        /// <summary>转换后的音频文件路径（位于临时目录 Output 下），播放 / 另存为都基于它。</summary>
        public string OutputPath { get; set; } = string.Empty;

        /// <summary>复制到临时目录的原始 .ncm 文件路径，删除条目时一并清理。</summary>
        public string TempSourcePath { get; set; } = string.Empty;

        private bool _isVisible = true;

        /// <summary>搜索过滤用：false 时列表里的这一项会播放隐藏动画并收起。</summary>
        public bool IsVisible
        {
            get => _isVisible;
            set
            {
                if (_isVisible == value) return;
                _isVisible = value;
                OnPropertyChanged();
            }
        }

        public ICommand? PlayCommand { get; set; }
        public ICommand? SaveAsCommand { get; set; }
        public ICommand? DeleteCommand { get; set; }

        public event PropertyChangedEventHandler? PropertyChanged;

        private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
            => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}