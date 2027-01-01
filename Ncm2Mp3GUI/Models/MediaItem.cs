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

        /// <summary>转换文件并获取路径，播放 / 另存为都基于它。</summary>
        //public string OutputPath { get; set; } = string.Empty;
        public Func<string> GetTempOutputFile { get; set; } = () => string.Empty;

        /// <summary>删除临时转换的文件，应该在 播放 执行完毕后执行</summary>
        public Action DeleteTempOutputFile { get; set; } = () => { };

        /// <summary>转换文件到指定位置</summary>
        public Action<string> ConvertTo { get; set; } = _ => { };

        /// <summary>输出文件位置（理论值）</summary>
        public string OutputPath { get; set; } = string.Empty;

        /// <summary>原始 .ncm 文件路径</summary>
        public string SourcePath { get; set; } = string.Empty;

        /// <summary>保存后设置这个路径: 下次播放时使用这个音频</summary>
        public string SavedPath { get; set; } = string.Empty;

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