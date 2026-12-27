using System;
using System.Collections.Generic;
using System.Globalization;

namespace Ncm2Mp3
{
    /// <summary>NCM 内嵌的歌曲元数据。</summary>
    public sealed class NcmMetadata
    {
        /// <summary>歌名。</summary>
        public string Title { get; internal set; }

        /// <summary>歌手，多个用 "/" 连接（与 ID3v2.3 惯例一致）。</summary>
        public string Artist { get; internal set; }

        /// <summary>专辑名。</summary>
        public string Album { get; internal set; }

        /// <summary>元数据声明的原始格式（通常是 "mp3" 或 "flac"）。</summary>
        public string DeclaredFormat { get; internal set; }

        /// <summary>码率（bps，声明值）。</summary>
        public int Bitrate { get; internal set; }

        /// <summary>时长（毫秒，声明值）。</summary>
        public long DurationMs { get; internal set; }

        /// <summary>专辑封面地址（可能为空）。</summary>
        public string AlbumPictureUrl { get; internal set; }

        /// <summary>解密后的原始 JSON 文本。</summary>
        public string RawJson { get; internal set; }

        /// <summary>从 "music:{...}" 之后的 JSON 文本构造元数据。</summary>
        public static NcmMetadata Parse(string json)
        {
            if (json == null) throw new ArgumentNullException("json");
            object root;
            try
            {
                root = MiniJson.Parse(json);
            }
            catch (FormatException ex)
            {
                throw new NcmFormatException("元数据 JSON 解析失败：" + ex.Message, ex);
            }

            var obj = root as Dictionary<string, object>;
            if (obj == null) throw new NcmFormatException("元数据 JSON 不是对象。");

            var meta = new NcmMetadata();
            meta.RawJson = json;
            meta.Title = GetString(obj, "musicName");
            meta.Album = GetString(obj, "album");
            meta.DeclaredFormat = GetString(obj, "format");
            meta.AlbumPictureUrl = GetString(obj, "albumPic");
            meta.Bitrate = (int)GetNumber(obj, "bitrate");
            meta.DurationMs = (long)GetNumber(obj, "duration");
            meta.Artist = JoinArtists(obj);
            return meta;
        }

        private static string JoinArtists(Dictionary<string, object> obj)
        {
            object value;
            if (!obj.TryGetValue("artist", out value)) return string.Empty;
            var list = value as List<object>;
            if (list == null) throw new NcmFormatException("元数据 artist 字段不是数组。");

            var names = new List<string>();
            foreach (object entry in list)
            {
                var pair = entry as List<object>;
                if (pair == null || pair.Count == 0) continue;
                string name = pair[0] as string;
                if (!string.IsNullOrEmpty(name)) names.Add(name);
            }
            return string.Join("/", names.ToArray());
        }

        private static string GetString(Dictionary<string, object> obj, string key)
        {
            object value;
            if (!obj.TryGetValue(key, out value) || value == null) return string.Empty;
            return value as string ?? Convert.ToString(value, CultureInfo.InvariantCulture);
        }

        private static double GetNumber(Dictionary<string, object> obj, string key)
        {
            object value;
            if (!obj.TryGetValue(key, out value) || value == null) return 0;
            if (value is double) return (double)value;
            double parsed;
            return double.TryParse(Convert.ToString(value, CultureInfo.InvariantCulture), NumberStyles.Float,
                CultureInfo.InvariantCulture, out parsed) ? parsed : 0;
        }

        public override string ToString()
        {
            return Artist + " - " + Title + " (" + Album + ")";
        }
    }
}
