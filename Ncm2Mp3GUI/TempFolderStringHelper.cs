using System.Security.Cryptography;
using System.Text;

namespace Ncm2Mp3GUI
{
    internal static class TempFolderStringHelper
    {
        public static string Generate(string prefix = "",int length = 8)
        {
            const string chars =
                "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789";

            StringBuilder sb = new StringBuilder();
            sb.Append(prefix);
            sb.Append(Enumerable.Range(0, length)
                    .Select(_ => chars[RandomNumberGenerator.GetInt32(chars.Length)])
                    .ToArray());
            sb.Append(".tmp");

            return sb.ToString();
        }
    }
}
