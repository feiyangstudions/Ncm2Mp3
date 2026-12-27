using System;

namespace Ncm2Mp3
{
    /// <summary>NCM 文件结构或密码学数据不合法时抛出。</summary>
    public class NcmFormatException : Exception
    {
        public NcmFormatException(string message) : base(message) { }
        public NcmFormatException(string message, Exception innerException) : base(message, innerException) { }
    }
}
