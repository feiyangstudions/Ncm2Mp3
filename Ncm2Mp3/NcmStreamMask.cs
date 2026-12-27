using System;

namespace Ncm2Mp3
{
    /// <summary>
    /// NCM 音频段的“RC4 风格”密钥流：先用密钥做一遍 RC4 KSA，再预生成 256 字节掩码，
    /// 音频每个字节与掩码循环异或。掩码每 256 字节重复一次。
    /// </summary>
    internal static class NcmStreamMask
    {
        public const int Period = 256;

        /// <summary>由真实流密钥（已去掉 "neteasecloudmusic" 前缀）生成 256 字节掩码。</summary>
        public static byte[] Create(byte[] key)
        {
            if (key == null) throw new ArgumentNullException("key");
            if (key.Length == 0) throw new NcmFormatException("流密钥为空。");

            byte[] box = new byte[Period];
            for (int i = 0; i < Period; i++) box[i] = (byte)i;

            byte j = 0;
            for (int i = 0; i < Period; i++)
            {
                j = (byte)(j + box[i] + key[i % key.Length]);
                byte tmp = box[i];
                box[i] = box[j];
                box[j] = tmp;
            }

            byte[] mask = new byte[Period];
            for (int i = 0; i < Period; i++)
            {
                int index = (i + 1) % Period;
                int a = box[index];
                mask[i] = box[(a + box[(a + index) % Period]) % Period];
            }
            return mask;
        }

        /// <summary>就地异或解密。offset 是这段数据在整个音频流中的起始偏移（按 256 取模使用）。</summary>
        public static void Transform(byte[] buffer, int count, byte[] mask, long offset)
        {
            int m = (int)(offset % Period);
            for (int i = 0; i < count; i++)
            {
                buffer[i] ^= mask[m];
                m++;
                if (m == Period) m = 0;
            }
        }
    }
}
