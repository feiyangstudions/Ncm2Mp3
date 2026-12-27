using System;
using System.IO;
using System.Text;

namespace Ncm2Mp3
{
    /// <summary>
    /// 生成 ID3v2.3 标签头（TIT2 / TPE1 / TALB / APIC），文本统一用 UTF-16 + BOM 编码，
    /// 这样中文歌名在任何播放器里都不会乱码。
    /// </summary>
    internal static class Id3v2TagBuilder
    {
        private const int HeaderSize = 10;

        /// <summary>判断封面是 PNG 还是 JPEG，返回 MIME 类型。</summary>
        public static string DetectMime(byte[] image)
        {
            if (image != null && image.Length >= 4 &&
                image[0] == 0x89 && image[1] == 0x50 && image[2] == 0x4E && image[3] == 0x47)
                return "image/png";
            return "image/jpeg";
        }

        /// <summary>构造完整的 ID3v2.3 标签（含 10 字节标签头）。没有任何可写字段时返回空数组。</summary>
        public static byte[] Build(NcmMetadata metadata, byte[] cover)
        {
            var frames = new MemoryStream();

            if (metadata != null)
            {
                if (!string.IsNullOrEmpty(metadata.Title)) WriteTextFrame(frames, "TIT2", metadata.Title);
                if (!string.IsNullOrEmpty(metadata.Artist)) WriteTextFrame(frames, "TPE1", metadata.Artist);
                if (!string.IsNullOrEmpty(metadata.Album)) WriteTextFrame(frames, "TALB", metadata.Album);
            }

            if (cover != null && cover.Length > 0) WritePictureFrame(frames, cover);

            if (frames.Length == 0) return new byte[0];

            byte[] frameBytes = frames.ToArray();
            byte[] tag = new byte[HeaderSize + frameBytes.Length];
            tag[0] = (byte)'I';
            tag[1] = (byte)'D';
            tag[2] = (byte)'3';
            tag[3] = 3;                                    // ID3v2.3
            tag[4] = 0;                                    // minor revision
            tag[5] = 0;                                    // flags
            WriteSyncSafe(tag, 6, frameBytes.Length);      // 标签体长度（syncsafe）
            Buffer.BlockCopy(frameBytes, 0, tag, HeaderSize, frameBytes.Length);
            return tag;
        }

        /// <summary>若缓冲开头是 ID3v2 标签，返回整个标签的字节数；否则返回 0。</summary>
        public static int MeasureExistingTag(byte[] buffer, int count)
        {
            if (count < HeaderSize) return 0;
            if (buffer[0] != (byte)'I' || buffer[1] != (byte)'D' || buffer[2] != (byte)'3') return 0;
            if (buffer[3] == 0xFF || buffer[4] == 0xFF) return 0;

            int size = ((buffer[6] & 0x7F) << 21) | ((buffer[7] & 0x7F) << 14) | ((buffer[8] & 0x7F) << 7) | (buffer[9] & 0x7F);
            int total = HeaderSize + size;
            // v2.4 的 footer 标志位是 0x10
            if (buffer[3] == 4 && (buffer[5] & 0x10) != 0) total += HeaderSize;
            return total;
        }

        private static void WriteTextFrame(Stream frames, string frameId, string text)
        {
            // 编码字节 0x01 = UTF-16（带 BOM），后跟 BOM(FF FE) + UTF-16LE 文本 + 结束符
            byte[] textBytes = Encoding.Unicode.GetBytes(text);
            byte[] payload = new byte[1 + 2 + textBytes.Length + 2];
            payload[0] = 0x01;
            payload[1] = 0xFF;
            payload[2] = 0xFE;
            Buffer.BlockCopy(textBytes, 0, payload, 3, textBytes.Length);
            WriteFrame(frames, frameId, payload);
        }

        private static void WritePictureFrame(Stream frames, byte[] cover)
        {
            string mime = DetectMime(cover);
            byte[] mimeBytes = Encoding.ASCII.GetBytes(mime);

            // 编码(0x00) + MIME\0 + 图片类型(0x03 正面封面) + 空描述\0 + 图片数据
            byte[] payload = new byte[1 + mimeBytes.Length + 1 + 1 + 1 + cover.Length];
            int pos = 0;
            payload[pos++] = 0x00;                       // ISO-8859-1
            Buffer.BlockCopy(mimeBytes, 0, payload, pos, mimeBytes.Length);
            pos += mimeBytes.Length;
            payload[pos++] = 0x00;                       // MIME 结束
            payload[pos++] = 0x03;                       // 图片类型：Cover (front)
            payload[pos++] = 0x00;                       // 空描述结束
            Buffer.BlockCopy(cover, 0, payload, pos, cover.Length);
            WriteFrame(frames, "APIC", payload);
        }

        private static void WriteFrame(Stream frames, string frameId, byte[] payload)
        {
            byte[] header = new byte[4];
            for (int i = 0; i < 4; i++) header[i] = (byte)frameId[i];
            frames.Write(header, 0, 4);
            // v2.3 帧长度是普通的 32 位大端整数（v2.4 才是 syncsafe）
            byte[] size = new byte[4];
            size[0] = (byte)(payload.Length >> 24);
            size[1] = (byte)(payload.Length >> 16);
            size[2] = (byte)(payload.Length >> 8);
            size[3] = (byte)payload.Length;
            frames.Write(size, 0, 4);
            frames.Write(new byte[] { 0, 0 }, 0, 2);    // 标志位
            frames.Write(payload, 0, payload.Length);
        }

        private static void WriteSyncSafe(byte[] target, int offset, int value)
        {
            target[offset] = (byte)((value >> 21) & 0x7F);
            target[offset + 1] = (byte)((value >> 14) & 0x7F);
            target[offset + 2] = (byte)((value >> 7) & 0x7F);
            target[offset + 3] = (byte)(value & 0x7F);
        }
    }
}
