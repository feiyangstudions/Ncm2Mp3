namespace Ncm2Mp3
{
    /// <summary>NCM 文件的头部信息（不需要解密音频即可获得）。</summary>
    public sealed class NcmTrackInfo
    {
        internal NcmTrackInfo() { }

        /// <summary>源文件路径。</summary>
        public string SourcePath { get; internal set; }

        /// <summary>歌曲元数据；文件内没有元数据块时为 null。</summary>
        public NcmMetadata Metadata { get; internal set; }

        /// <summary>专辑封面图片字节；没有封面时为长度为 0 的数组。</summary>
        public byte[] Cover { get; internal set; }

        /// <summary>解密后音频的实际格式（由音频流头部判断）。</summary>
        public NcmAudioFormat Format { get; internal set; }

        /// <summary>音频数据在 .ncm 文件中的起始偏移。</summary>
        public long AudioOffset { get; internal set; }

        /// <summary>加密音频区的字节数（也就是解密后音频的字节数，解密不改变长度）。</summary>
        public long AudioLength { get; internal set; }
    }

    /// <summary>一次转换的结果。</summary>
    public sealed class NcmDecodeResult
    {
        internal NcmDecodeResult() { }

        /// <summary>输出文件完整路径。</summary>
        public string OutputPath { get; internal set; }

        /// <summary>输出文件的实际音频格式。</summary>
        public NcmAudioFormat Format { get; internal set; }

        /// <summary>写入的音频数据字节数。</summary>
        public long AudioBytes { get; internal set; }

        /// <summary>是否写入了 ID3v2.3 标签（标题/歌手/专辑/封面）。</summary>
        public bool TagsWritten { get; internal set; }

        /// <summary>源文件元数据（可能为 null）。</summary>
        public NcmMetadata Metadata { get; internal set; }
    }
}
