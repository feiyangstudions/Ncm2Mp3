using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace Ncm2Mp3
{
    /// <summary>
    /// 打开一个 .ncm 文件并解密其中的音频。
    /// <para>
    /// NCM 结构（小端）：
    /// "CTENFDAM" | 2 字节填充 | 密钥长度(4) | 加密密钥 | 元数据长度(4) | 加密元数据 | 5 字节 | 封面帧长(4) | 封面长度(4) | 封面 | 加密音频。
    /// </para>
    /// <para>
    /// 解密用到的 AES 密钥和前缀来自 <see cref="NcmConverter"/> 的 public static 字段，
    /// 每次 <see cref="Open"/> 时读取一次并快照，因此运行时修改这些字段会立即生效。
    /// </para>
    /// </summary>
    public sealed class NcmFile : IDisposable
    {
        private const string Magic = "CTENFDAM";
        private const int ReadChunk = 0x140000;          // 与官方解密实现一致的块大小（256 的倍数）

        private readonly FileStream _stream;
        private readonly byte[] _mask;

        private NcmFile(FileStream stream, string path, byte[] mask, NcmTrackInfo track)
        {
            _stream = stream;
            _mask = mask;
            FilePath = path;
            Track = track;
        }

        /// <summary>源文件路径。</summary>
        public string FilePath { get; private set; }

        /// <summary>解析出的头部信息。</summary>
        public NcmTrackInfo Track { get; private set; }

        /// <summary>歌曲元数据（可能为 null）。</summary>
        public NcmMetadata Metadata { get { return Track.Metadata; } }

        /// <summary>专辑封面（没有时为空数组）。</summary>
        public byte[] Cover { get { return Track.Cover; } }

        /// <summary>音频载荷的实际格式。</summary>
        public NcmAudioFormat Format { get { return Track.Format; } }

        /// <summary>打开 NCM 文件并解析头部（不解密音频）。</summary>
        /// <exception cref="NcmFormatException">文件不是合法 NCM，或关键字段损坏。</exception>
        /// <exception cref="FileNotFoundException">文件不存在。</exception>
        public static NcmFile Open(string path)
        {
            if (path == null) throw new ArgumentNullException("path");
            if (!File.Exists(path)) throw new FileNotFoundException("Cannot found the NCM file." + path, path);

            // 读取并校验当前生效的解密参数（快照，避免多线程下被中途改动）
            byte[] coreKey = SnapshotKey(NcmConverter.CoreKey, "CoreKey");
            byte[] modifyKey = SnapshotKey(NcmConverter.ModifyKey, "ModifyKey");
            string streamKeyPrefix = SnapshotPrefix(NcmConverter.StreamKeyPrefix, "StreamKeyPrefix");
            string metadataKeyPrefix = SnapshotPrefix(NcmConverter.MetadataKeyPrefix, "MetadataKeyPrefix");
            string metadataPrefix = SnapshotPrefix(NcmConverter.MetadataPrefix, "MetadataPrefix");

            var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 16, FileOptions.SequentialScan);
            try
            {
                if (fs.Length < 64) throw new NcmFormatException("The file is too small to be a valid NCM file.");

                byte[] magic = ReadExactly(fs, 8);
                if (Encoding.ASCII.GetString(magic) != Magic)
                    throw new NcmFormatException($"The file header is not {Magic}, this is not a valid NCM file.");

                Skip(fs, 2); // 填充

                uint keyLength = ReadUInt32(fs);
                if (keyLength == 0 || keyLength > 4 * 1024 * 1024)
                    throw new NcmFormatException($"The key area length is invalid: {keyLength}");
                byte[] keyData = ReadExactly(fs, (int)keyLength);
                byte[] mask = BuildMask(keyData, coreKey, streamKeyPrefix);

                uint metaLength = ReadUInt32(fs);
                if (metaLength > 16 * 1024 * 1024)
                    throw new NcmFormatException($"The metadata area length is invalid: {metaLength}");

                NcmMetadata metadata = null;
                if (metaLength > 0)
                    metadata = DecodeMetadata(ReadExactly(fs, (int)metaLength), modifyKey, metadataKeyPrefix, metadataPrefix);

                Skip(fs, 5); // 校验与保留字节
                uint coverFrameLength = ReadUInt32(fs);
                uint coverLength = ReadUInt32(fs);
                if (coverLength > coverFrameLength)
                    throw new NcmFormatException("The cover length is greater than the cover frame length, the file is corrupted.");
                long remainingAfterCoverFields = fs.Length - fs.Position;
                if (coverFrameLength > remainingAfterCoverFields)
                    throw new NcmFormatException("The file is truncated: the cover area is incomplete.");

                byte[] cover = new byte[coverLength];
                if (coverLength > 0) ReadExactly(fs, cover, (int)coverLength);
                if (coverFrameLength > coverLength) Skip(fs, coverFrameLength - coverLength);

                long audioOffset = fs.Position;
                long audioLength = fs.Length - audioOffset;
                if (audioLength < 4) throw new NcmFormatException("There is no decryptable audio data.");

                byte[] head = ReadExactly(fs, 4);
                NcmStreamMask.Transform(head, head.Length, mask, 0);
                NcmAudioFormat format = DetectFormat(head);
                if (format == NcmAudioFormat.Unknown)
                    throw new NcmFormatException(
                        "Unable to identify the audio payload (neither FLAC nor MP3 after decryption): the key parameters do not match, or the file is corrupted.");

                var track = new NcmTrackInfo();
                track.SourcePath = path;
                track.Metadata = metadata;
                track.Cover = cover;
                track.Format = format;
                track.AudioOffset = audioOffset;
                track.AudioLength = audioLength;

                fs.Position = audioOffset;
                return new NcmFile(fs, path, mask, track);
            }
            catch
            {
                fs.Dispose();
                throw;
            }
        }

        /// <summary>只读头部信息，不解密音频。</summary>
        public static NcmTrackInfo ReadTrackInfo(string path)
        {
            using (NcmFile file = Open(path)) return file.Track;
        }

        /// <summary>
        /// 解密音频并写入 output。解密不改变数据长度，也不会重新编码。
        /// </summary>
        public void DecryptAudioTo(Stream output, bool stripLeadingId3Tag)
        {
            if (output == null) throw new ArgumentNullException("output");

            _stream.Position = Track.AudioOffset;

            byte[] buffer = new byte[ReadChunk];
            long pendingSkip = 0;
            bool first = true;
            long remaining = Track.AudioLength;
            long consumed = 0;

            while (remaining > 0)
            {
                int want = (int)Math.Min(buffer.Length, remaining);
                int read = ReadUpTo(_stream, buffer, want);
                if (read == 0) throw new NcmFormatException("The file is truncated: the audio area is incomplete.");

                NcmStreamMask.Transform(buffer, read, _mask, consumed);

                int offset = 0;
                if (first)
                {
                    first = false;
                    if (stripLeadingId3Tag)
                    {
                        int tagLength = Id3v2TagBuilder.MeasureExistingTag(buffer, read);
                        if (tagLength > 0) pendingSkip = tagLength;
                    }
                }

                if (pendingSkip > 0)
                {
                    int drop = (int)Math.Min(pendingSkip, read);
                    pendingSkip -= drop;
                    offset = drop;
                }

                if (read > offset) output.Write(buffer, offset, read - offset);

                consumed += read;
                remaining -= read;
            }
        }

        /// <summary>
        /// 解密并输出为标准音频文件。
        /// </summary>
        /// <param name="outputPath">输出路径；null 表示放在源文件同目录、按实际格式取扩展名。</param>
        /// <param name="overwrite">输出文件已存在时是否覆盖。</param>
        /// <param name="writeTags">MP3 是否写入 ID3v2.3 标签（标题/歌手/专辑/封面）。</param>
        public NcmDecodeResult ConvertTo(string outputPath, bool overwrite = false, bool writeTags = true)
        {
            string target = outputPath ?? Path.ChangeExtension(FilePath, Format.ToFileExtension());
            string extension = Path.GetExtension(target).ToLowerInvariant();

            if (Format == NcmAudioFormat.Flac && extension == ".mp3")
                throw new NcmFormatException(
                    "This NCM contains FLAC lossless audio, decrypting produces a .flac byte stream, and cannot be directly written as .mp3. Please use the .flac extension (the library does not perform lossy transcoding).");
            if (Format == NcmAudioFormat.Mp3 && extension == ".flac")
                throw new NcmFormatException(
                    "This NCM contains MP3 audio, please use the .mp3 extension.");

            if (File.Exists(target) && !overwrite)
                throw new IOException("Output file already exists: " + target + " (set overwrite = true to overwrite).");

            string directory = Path.GetDirectoryName(Path.GetFullPath(target));
            if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
                Directory.CreateDirectory(directory);

            string temp = target + ".tmp-" + Guid.NewGuid().ToString("N");
            bool tagsWritten = false;
            long audioBytes = 0;

            try
            {
                using (var fs = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1 << 16))
                {
                    if (Format == NcmAudioFormat.Mp3 && writeTags)
                    {
                        byte[] tag = Id3v2TagBuilder.Build(Metadata, Cover);
                        if (tag.Length > 0)
                        {
                            fs.Write(tag, 0, tag.Length);
                            tagsWritten = true;
                        }
                    }

                    long start = fs.Position;
                    DecryptAudioTo(fs, tagsWritten);       // 写入新标签后，丢掉音频里原有的旧标签，避免重复
                    audioBytes = fs.Position - start;
                    fs.Flush();
                }

                if (File.Exists(target)) File.Delete(target);
                File.Move(temp, target, true);
            }
            catch
            {
                try { if (File.Exists(temp)) File.Delete(temp); } catch { /* 清理失败不覆盖原始异常 */ }
                throw;
            }

            var result = new NcmDecodeResult();
            result.OutputPath = target;
            result.Format = Format;
            result.AudioBytes = audioBytes;
            result.TagsWritten = tagsWritten;
            result.Metadata = Metadata;
            return result;
        }

        public void Dispose()
        {
            _stream.Dispose();
        }

        // ---------------------------------------------------------------- 解密参数校验

        private static byte[] SnapshotKey(byte[] key, string fieldName)
        {
            if (key == null)
                throw new NcmFormatException("NcmConverter." + fieldName + " cannot be null.");
            if (key.Length != 16)
                throw new NcmFormatException("NcmConverter." + fieldName + " must be a 16-byte AES-128 key, current length is " + key.Length + " bytes.");
            byte[] copy = new byte[16];
            Buffer.BlockCopy(key, 0, copy, 0, 16);
            return copy;
        }

        private static string SnapshotPrefix(string prefix, string fieldName)
        {
            if (prefix == null)
                throw new NcmFormatException("NcmConverter." + fieldName + " cannot be null (if there is no prefix, it can be set to an empty string).");
            return prefix;
        }

        // ---------------------------------------------------------------- 密码学与解析

        private static NcmAudioFormat DetectFormat(byte[] head)
        {
            if (head[0] == (byte)'f' && head[1] == (byte)'L' && head[2] == (byte)'a' && head[3] == (byte)'C')
                return NcmAudioFormat.Flac;
            if (head[0] == (byte)'I' && head[1] == (byte)'D' && head[2] == (byte)'3')
                return NcmAudioFormat.Mp3;
            if (head[0] == 0xFF && (head[1] & 0xE0) == 0xE0)
                return NcmAudioFormat.Mp3;
            return NcmAudioFormat.Unknown;
        }

        private static byte[] BuildMask(byte[] keyData, byte[] coreKey, string streamKeyPrefix)
        {
            byte[] scrambled = new byte[keyData.Length];
            for (int i = 0; i < keyData.Length; i++) scrambled[i] = (byte)(keyData[i] ^ 0x64);

            byte[] plain = AesEcbDecrypt(coreKey, scrambled);
            int prefixLength = streamKeyPrefix.Length;
            if (plain.Length <= prefixLength)
                throw new NcmFormatException("The stream key length is insufficient (stream key prefix length " + prefixLength + ").");
            if (Encoding.ASCII.GetString(plain, 0, prefixLength) != streamKeyPrefix)
                throw new NcmFormatException(
                    "The stream key prefix verification failed: CoreKey or StreamKeyPrefix does not match the current file (the file may be corrupted).");

            byte[] key = new byte[plain.Length - prefixLength];
            Buffer.BlockCopy(plain, prefixLength, key, 0, key.Length);
            return NcmStreamMask.Create(key);
        }

        private static NcmMetadata DecodeMetadata(byte[] raw, byte[] modifyKey, string metadataKeyPrefix, string metadataPrefix)
        {
            for (int i = 0; i < raw.Length; i++) raw[i] ^= 0x63;
            int prefixLength = metadataKeyPrefix.Length;
            if (raw.Length <= prefixLength)
                throw new NcmFormatException("The metadata block length is insufficient (metadata prefix length " + prefixLength + ").");

            string base64 = Encoding.ASCII.GetString(raw, prefixLength, raw.Length - prefixLength);
            byte[] cipher;
            try
            {
                cipher = Convert.FromBase64String(base64);
            }
            catch (FormatException ex)
            {
                throw new NcmFormatException("The metadata Base64 decoding failed (MetadataKeyPrefix may not match).", ex);
            }

            byte[] plain = AesEcbDecrypt(modifyKey, cipher);
            string text = Encoding.UTF8.GetString(plain);
            if (!text.StartsWith(metadataPrefix, StringComparison.Ordinal))
                throw new NcmFormatException("The metadata prefix verification failed: ModifyKey or MetadataPrefix does not match the current file.");

            return NcmMetadata.Parse(text.Substring(metadataPrefix.Length));
        }

        private static byte[] AesEcbDecrypt(byte[] key, byte[] data)
        {
            if (data.Length == 0 || data.Length % 16 != 0)
                throw new NcmFormatException("The AES ciphertext length is not a multiple of 16.");

            using (Aes aes = Aes.Create())
            {
                aes.Key = key;
                aes.Mode = CipherMode.ECB;
                aes.Padding = PaddingMode.None;

                byte[] plain;
                using (ICryptoTransform decryptor = aes.CreateDecryptor())
                    plain = decryptor.TransformFinalBlock(data, 0, data.Length);

                int pad = plain[plain.Length - 1];
                if (pad < 1 || pad > 16)
                    throw new NcmFormatException("AES padding removal failed (key mismatch or data corruption).");
                for (int i = plain.Length - pad; i < plain.Length; i++)
                    if (plain[i] != pad)
                        throw new NcmFormatException("AES padding bytes are inconsistent.");

                byte[] result = new byte[plain.Length - pad];
                Buffer.BlockCopy(plain, 0, result, 0, result.Length);
                return result;
            }
        }

        // ---------------------------------------------------------------- 流读取工具

        private static uint ReadUInt32(FileStream fs)
        {
            byte[] b = ReadExactly(fs, 4);
            return (uint)(b[0] | (b[1] << 8) | (b[2] << 16) | (b[3] << 24));
        }

        private static byte[] ReadExactly(FileStream fs, int count)
        {
            byte[] buffer = new byte[count];
            int read = ReadUpTo(fs, buffer, count);
            if (read != count) throw new NcmFormatException("File is truncated: expected to read " + count + " bytes, but only " + read + " bytes available.");
            return buffer;
        }

        private static void ReadExactly(FileStream fs, byte[] buffer, int count)
        {
            int read = ReadUpTo(fs, buffer, count);
            if (read != count) throw new NcmFormatException("File is truncated: expected to read " + count + " bytes, but only " + read + " bytes available.");
        }

        private static int ReadUpTo(Stream stream, byte[] buffer, int count)
        {
            int total = 0;
            while (total < count)
            {
                int n = stream.Read(buffer, total, count - total);
                if (n <= 0) break;
                total += n;
            }
            return total;
        }

        private static void Skip(FileStream fs, long count)
        {
            if (count < 0) throw new NcmFormatException("Offset calculation error.");
            if (fs.Position + count > fs.Length)
                throw new NcmFormatException("File is truncated: unable to skip " + count + " bytes.");
            fs.Seek(count, SeekOrigin.Current);
        }
    }
}
