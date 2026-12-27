using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Ncm2Mp3
{
    /// <summary>
    /// 极简 JSON 解析器（只做解析，不做序列化），避免类库引入第三方依赖。
    /// 解析结果：对象 = Dictionary&lt;string, object&gt;，数组 = List&lt;object&gt;，
    /// 字符串 = string，数字 = double，true/false = bool，null = null。
    /// </summary>
    internal sealed class MiniJson
    {
        private readonly string _text;
        private int _pos;

        private MiniJson(string text) { _text = text; }

        public static object Parse(string json)
        {
            if (json == null) throw new ArgumentNullException("json");
            var parser = new MiniJson(json);
            parser.SkipWhitespace();
            object value = parser.ParseValue();
            parser.SkipWhitespace();
            if (parser._pos != json.Length) throw new FormatException("JSON 末尾有多余字符。");
            return value;
        }

        private void SkipWhitespace()
        {
            while (_pos < _text.Length)
            {
                char c = _text[_pos];
                if (c == ' ' || c == '\t' || c == '\r' || c == '\n') _pos++;
                else break;
            }
        }

        private object ParseValue()
        {
            if (_pos >= _text.Length) throw new FormatException("JSON 意外结束。");
            char c = _text[_pos];
            switch (c)
            {
                case '{': return ParseObject();
                case '[': return ParseArray();
                case '"': return ParseString();
                case 't': Expect("true"); return true;
                case 'f': Expect("false"); return false;
                case 'n': Expect("null"); return null;
                default:
                    if (c == '-' || (c >= '0' && c <= '9')) return ParseNumber();
                    throw new FormatException("JSON 非法字符 '" + c + "'（位置 " + _pos + "）。");
            }
        }

        private void Expect(string literal)
        {
            if (_pos + literal.Length > _text.Length ||
                string.CompareOrdinal(_text, _pos, literal, 0, literal.Length) != 0)
                throw new FormatException("JSON 缺少字面量 " + literal + "。");
            _pos += literal.Length;
        }

        private Dictionary<string, object> ParseObject()
        {
            var result = new Dictionary<string, object>(StringComparer.Ordinal);
            _pos++; // '{'
            SkipWhitespace();
            if (_pos < _text.Length && _text[_pos] == '}') { _pos++; return result; }
            while (true)
            {
                SkipWhitespace();
                if (_pos >= _text.Length || _text[_pos] != '"') throw new FormatException("JSON 对象的键必须是字符串。");
                string key = ParseString();
                SkipWhitespace();
                if (_pos >= _text.Length || _text[_pos] != ':') throw new FormatException("JSON 对象缺少 ':'。");
                _pos++;
                SkipWhitespace();
                result[key] = ParseValue();
                SkipWhitespace();
                if (_pos >= _text.Length) throw new FormatException("JSON 对象未闭合。");
                char c = _text[_pos++];
                if (c == '}') return result;
                if (c != ',') throw new FormatException("JSON 对象缺少 ',' 或 '}'。");
            }
        }

        private List<object> ParseArray()
        {
            var result = new List<object>();
            _pos++; // '['
            SkipWhitespace();
            if (_pos < _text.Length && _text[_pos] == ']') { _pos++; return result; }
            while (true)
            {
                SkipWhitespace();
                result.Add(ParseValue());
                SkipWhitespace();
                if (_pos >= _text.Length) throw new FormatException("JSON 数组未闭合。");
                char c = _text[_pos++];
                if (c == ']') return result;
                if (c != ',') throw new FormatException("JSON 数组缺少 ',' 或 ']'。");
            }
        }

        private string ParseString()
        {
            var sb = new StringBuilder();
            _pos++; // '"'
            while (true)
            {
                if (_pos >= _text.Length) throw new FormatException("JSON 字符串未闭合。");
                char c = _text[_pos++];
                if (c == '"') return sb.ToString();
                if (c != '\\') { sb.Append(c); continue; }

                if (_pos >= _text.Length) throw new FormatException("JSON 转义不完整。");
                char e = _text[_pos++];
                switch (e)
                {
                    case '"': sb.Append('"'); break;
                    case '\\': sb.Append('\\'); break;
                    case '/': sb.Append('/'); break;
                    case 'b': sb.Append('\b'); break;
                    case 'f': sb.Append('\f'); break;
                    case 'n': sb.Append('\n'); break;
                    case 'r': sb.Append('\r'); break;
                    case 't': sb.Append('\t'); break;
                    case 'u':
                        if (_pos + 4 > _text.Length) throw new FormatException("JSON \\u 转义不完整。");
                        sb.Append((char)int.Parse(_text.Substring(_pos, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                        _pos += 4;
                        break;
                    default: throw new FormatException("JSON 未知转义 \\" + e + "。");
                }
            }
        }

        private double ParseNumber()
        {
            int start = _pos;
            while (_pos < _text.Length)
            {
                char c = _text[_pos];
                if ((c >= '0' && c <= '9') || c == '-' || c == '+' || c == '.' || c == 'e' || c == 'E') _pos++;
                else break;
            }
            double value;
            if (!double.TryParse(_text.Substring(start, _pos - start), NumberStyles.Float, CultureInfo.InvariantCulture, out value))
                throw new FormatException("JSON 数字非法。");
            return value;
        }
    }
}
