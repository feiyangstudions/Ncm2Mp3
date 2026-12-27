namespace Ncm2Mp3GUI.Helpers
{
    /// <summary>字符串小工具。</summary>
    internal static class StringHelper
    {
        /// <summary>source 是否包含 value（忽略大小写）。</summary>
        public static bool ContainsIgnoreCase(string source, string value)
            => !string.IsNullOrEmpty(source) && source.Contains(value, StringComparison.OrdinalIgnoreCase);
    }
}
