namespace Ncm2Mp3
{
    /// <summary>
    /// 最常用操作的静态入口，同时集中存放解密所需的“可调参数”（密钥与前缀）。
    /// <para>
    /// 下面的 public static 字段默认值来自对网易云音乐客户端的逆向分析。如果以后官方更换了密钥或前缀，
    /// 只要在调用任何解密方法之前修改这些字段即可，不需要改动类库其它代码；调用
    /// <see cref="ResetDefaults"/> 可以恢复为内置默认值。
    /// </para>
    /// </summary>
    public static class NcmConverter
    {
        /// <summary>
        /// 核心 AES-128 密钥（16 字节）。用途：文件的“加密密钥块”逐字节 XOR 0x64 之后，
        /// 用它做 AES-ECB 解密，解出的明文以 <see cref="StreamKeyPrefix"/> 开头，去掉前缀后得到 RC4 密钥。
        /// </summary>
        public static byte[] CoreKey =
        {
            0x68, 0x7A, 0x48, 0x52, 0x41, 0x6D, 0x73, 0x6F,
            0x35, 0x6B, 0x49, 0x6E, 0x62, 0x61, 0x78, 0x57
        };

        /// <summary>
        /// 元数据 AES-128 密钥（16 字节）。用途：元数据块逐字节 XOR 0x63、跳过 <see cref="MetadataKeyPrefix"/>、
        /// Base64 解码之后，用它做 AES-ECB 解密。
        /// </summary>
        public static byte[] ModifyKey =
        {
            0x23, 0x31, 0x34, 0x6C, 0x6A, 0x6B, 0x5F, 0x21,
            0x5C, 0x5D, 0x26, 0x30, 0x55, 0x3C, 0x27, 0x28
        };

        /// <summary>
        /// 流密钥明文前缀（默认 "neteasecloudmusic"）：AES 解出的明文必须以此开头，
        /// 去掉它之后剩余的字节才是 RC4 密钥。修改后前缀长度也随之变化，无需另外配置长度。
        /// </summary>
        public static string StreamKeyPrefix = "neteasecloudmusic";

        /// <summary>
        /// 元数据密文前缀（默认 "163 key(Don't modify):"，XOR 0x63 之后看到的形式）。
        /// Base64 解码前要跳过它的 ASCII 字节数（默认 22 字节）。
        /// </summary>
        public static string MetadataKeyPrefix = "163 key(Don't modify):";

        /// <summary>
        /// 元数据明文前缀（默认 "music:"）：AES 解密并去填充后的明文必须以此开头，后面的内容才是 JSON。
        /// </summary>
        public static string MetadataPrefix = "music:";

        private static readonly byte[] DefaultCoreKey =
        {
            0x68, 0x7A, 0x48, 0x52, 0x41, 0x6D, 0x73, 0x6F,
            0x35, 0x6B, 0x49, 0x6E, 0x62, 0x61, 0x78, 0x57
        };

        private static readonly byte[] DefaultModifyKey =
        {
            0x23, 0x31, 0x34, 0x6C, 0x6A, 0x6B, 0x5F, 0x21,
            0x5C, 0x5D, 0x26, 0x30, 0x55, 0x3C, 0x27, 0x28
        };

        private const string DefaultStreamKeyPrefix = "neteasecloudmusic";
        private const string DefaultMetadataKeyPrefix = "163 key(Don't modify):";
        private const string DefaultMetadataPrefix = "music:";

        /// <summary>把所有密钥与前缀恢复为内置默认值。</summary>
        public static void ResetDefaults()
        {
            CoreKey = (byte[])DefaultCoreKey.Clone();
            ModifyKey = (byte[])DefaultModifyKey.Clone();
            StreamKeyPrefix = DefaultStreamKeyPrefix;
            MetadataKeyPrefix = DefaultMetadataKeyPrefix;
            MetadataPrefix = DefaultMetadataPrefix;
        }

        /// <summary>
        /// 把单个 .ncm 解密为标准音频文件。
        /// </summary>
        /// <param name="ncmPath">输入 .ncm 路径。</param>
        /// <param name="outputPath">输出路径；null = 源文件同目录、按实际格式自动命名（.mp3 或 .flac）。</param>
        /// <param name="overwrite">输出已存在时是否覆盖。</param>
        /// <param name="writeTags">MP3 是否写入 ID3v2.3 标签。</param>
        public static NcmDecodeResult Convert(string ncmPath, string outputPath = null, bool overwrite = false, bool writeTags = true)
        {
            using (NcmFile file = NcmFile.Open(ncmPath))
                return file.ConvertTo(outputPath, overwrite, writeTags);
        }

        /// <summary>只读取歌曲信息与封面，不解密音频。</summary>
        public static NcmTrackInfo ReadTrackInfo(string ncmPath)
        {
            using (NcmFile file = NcmFile.Open(ncmPath))
                return file.Track;
        }

        /// <summary>
        /// 批量转换目录下所有 .ncm（不递归）。返回每个文件的结果或异常信息。
        /// </summary>
        public static NcmBatchResult ConvertDirectory(string directory, bool overwrite = false, bool writeTags = true)
        {
            if (!Directory.Exists(directory)) throw new DirectoryNotFoundException("目录不存在：" + directory);

            var batch = new NcmBatchResult();
            string[] files = Directory.GetFiles(directory, "*.ncm");
            Array.Sort(files, StringComparer.OrdinalIgnoreCase);

            foreach (string file in files)
            {
                try
                {
                    batch.Succeeded.Add(Convert(file, null, overwrite, writeTags));
                }
                catch (Exception ex)
                {
                    batch.Failed.Add(new NcmBatchFailure { SourcePath = file, Error = ex.Message });
                }
            }
            return batch;
        }
    }

    /// <summary>批量转换结果。</summary>
    public sealed class NcmBatchResult
    {
        /// <summary>成功的结果。</summary>
        public List<NcmDecodeResult> Succeeded { get; } = new List<NcmDecodeResult>();

        /// <summary>失败的文件与原因。</summary>
        public List<NcmBatchFailure> Failed { get; } = new List<NcmBatchFailure>();
    }

    /// <summary>批处理中的单条失败记录。</summary>
    public sealed class NcmBatchFailure
    {
        /// <summary>源文件路径。</summary>
        public string SourcePath { get; internal set; }

        /// <summary>失败原因。</summary>
        public string Error { get; internal set; }
    }
}
