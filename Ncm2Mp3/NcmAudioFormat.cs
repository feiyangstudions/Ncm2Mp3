namespace Ncm2Mp3
{
    /// <summary>NCM 容器内部实际封装的音频编码。</summary>
    public enum NcmAudioFormat
    {
        /// <summary>无法识别（文件损坏或非 NCM 格式）。</summary>
        Unknown = 0,

        /// <summary>MPEG 音频（MP3），解密后直接是 .mp3 字节流。</summary>
        Mp3 = 1,

        /// <summary>FLAC 无损音频，解密后直接是 .flac 字节流。</summary>
        Flac = 2
    }

    internal static class NcmAudioFormatExtensions
    {
        public static string ToFileExtension(this NcmAudioFormat format)
        {
            switch (format)
            {
                case NcmAudioFormat.Flac: return ".flac";
                case NcmAudioFormat.Mp3: return ".mp3";
                default: return ".bin";
            }
        }
    }
}
