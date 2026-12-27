using System.IO;

namespace Ncm2Mp3GUI.Helpers
{
    /// <summary>临时文件相关的小工具：避重名的路径、按文件头猜图片扩展名、安全删除临时文件。</summary>
    internal static class FileSystemHelper
    {
        /// <summary>目录下若已有同名文件，就在文件名后追加 (2)、(3)… 返回一个未被占用的路径。</summary>
        public static string GetUniqueTempPath(string directory, string fileName)
        {
            string path = Path.Combine(directory, fileName);
            if (!File.Exists(path)) return path;
            string name = Path.GetFileNameWithoutExtension(fileName);
            string extension = Path.GetExtension(fileName);
            int index = 2;
            do
            {
                path = Path.Combine(directory, $"{name} ({index}){extension}");
                index++;
            }
            while (File.Exists(path));
            return path;
        }

        /// <summary>按文件头猜图片扩展名（NCM 封面多为 JPEG，也可能有 PNG 等）。</summary>
        public static string GetImageExtension(byte[] data)
        {
            if (data.Length >= 8 && data[0] == 0x89 && data[1] == 0x50 && data[2] == 0x4E && data[3] == 0x47)
                return ".png";
            if (data.Length >= 3 && data[0] == 0xFF && data[1] == 0xD8 && data[2] == 0xFF)
                return ".jpg";
            if (data.Length >= 6 && data[0] == (byte)'G' && data[1] == (byte)'I' && data[2] == (byte)'F')
                return ".gif";
            if (data.Length >= 2 && data[0] == (byte)'B' && data[1] == (byte)'M')
                return ".bmp";
            if (data.Length >= 12 && data[0] == (byte)'R' && data[1] == (byte)'I' && data[2] == (byte)'F' && data[3] == (byte)'F'
                && data[8] == (byte)'W' && data[9] == (byte)'E' && data[10] == (byte)'B' && data[11] == (byte)'P')
                return ".webp";
            return ".img";
        }

        /// <summary>删除临时文件；文件不存在或仍被占用时忽略（退出时会整体清理临时目录）。</summary>
        public static void TryDeleteTempFile(string path)
        {
            if (string.IsNullOrEmpty(path)) return;
            try
            {
                if (File.Exists(path)) File.Delete(path);
            }
            catch (Exception)
            {
                // 文件仍被占用等情况：忽略，软件退出时会整体清理临时目录
            }
        }
    }
}
