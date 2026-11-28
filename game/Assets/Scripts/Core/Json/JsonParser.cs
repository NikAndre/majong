using System;
using System.Globalization;
using System.Text;

namespace TileMatch.Core.Json
{
    /// <summary>
    /// Небольшой строгий разборщик JSON (RFC 8259) для загрузки уровней и манифестов.
    /// Не горячий путь: вызывается один раз при загрузке. Пакеты (Newtonsoft и т.п.) не нужны.
    /// Дубликаты ключей в объекте — ошибка: уровень с ними неоднозначен.
    /// </summary>
    public static class JsonParser
    {
        private const int MaxDepth = 64;

        /// <summary>Разобрать текст. При ошибке возвращает false и сообщение с позицией.</summary>
        public static bool TryParse(string text, out JsonNode root, out string error)
        {
            root = null;
            error = null;
            if (text == null)
            {
                error = "пустой текст";
                return false;
            }

            var reader = new Reader(text);
            try
            {
                reader.SkipBom();
                reader.SkipWhitespace();
                root = reader.ReadValue(0);
                reader.SkipWhitespace();
                if (!reader.AtEnd) throw reader.Fail("лишние символы после JSON");
                return true;
            }
            catch (JsonParseException e)
            {
                root = null;
                error = e.Message;
                return false;
            }
        }

        private sealed class JsonParseException : Exception
        {
            public JsonParseException(string message) : base(message) { }
        }

        private sealed class Reader
        {
            private readonly string _text;
            private int _pos;
            private StringBuilder _sb;

            public Reader(string text)
            {
                _text = text;
                _pos = 0;
                _sb = null;
            }

            public bool AtEnd => _pos >= _text.Length;

            public JsonParseException Fail(string message)
            {
                int line = 1, col = 1;
                for (int i = 0; i < _pos && i < _text.Length; i++)
                {
                    if (_text[i] == '\n') { line++; col = 1; }
                    else col++;
                }
                return new JsonParseException($"JSON: {message} (строка {line}, столбец {col})");
            }

            public void SkipBom()
            {
                if (_pos < _text.Length && _text[_pos] == '﻿') _pos++;
            }

            public void SkipWhitespace()
            {
                while (_pos < _text.Length)
                {
                    char c = _text[_pos];
                    if (c == ' ' || c == '\t' || c == '\n' || c == '\r') _pos++;
                    else break;
                }
            }

            public JsonNode ReadValue(int depth)
            {
                if (depth > MaxDepth) throw Fail("слишком глубокая вложенность");
                if (AtEnd) throw Fail("неожиданный конец");
                char c = _text[_pos];
                switch (c)
                {
                    case '{': return ReadObject(depth);
                    case '[': return ReadArray(depth);
                    case '"': return JsonNode.CreateString(ReadString());
                    case 't': ExpectLiteral("true"); return JsonNode.CreateBool(true);
                    case 'f': ExpectLiteral("false"); return JsonNode.CreateBool(false);
                    case 'n': ExpectLiteral("null"); return JsonNode.CreateNull();
                    default:
                        if (c == '-' || (c >= '0' && c <= '9')) return JsonNode.CreateNumber(ReadNumber());
                        throw Fail($"неожиданный символ '{c}'");
                }
            }

            private void ExpectLiteral(string literal)
            {
                if (string.CompareOrdinal(_text, _pos, literal, 0, literal.Length) != 0) throw Fail("ожидалось " + literal);
                _pos += literal.Length;
            }

            private JsonNode ReadObject(int depth)
            {
                var node = JsonNode.CreateObject();
                _pos++; // {
                SkipWhitespace();
                if (!AtEnd && _text[_pos] == '}')
                {
                    _pos++;
                    return node;
                }
                while (true)
                {
                    SkipWhitespace();
                    if (AtEnd || _text[_pos] != '"') throw Fail("ожидалось имя поля");
                    string key = ReadString();
                    SkipWhitespace();
                    if (AtEnd || _text[_pos] != ':') throw Fail("ожидалось ':'");
                    _pos++;
                    SkipWhitespace();
                    var value = ReadValue(depth + 1);
                    if (!node.TryAddMember(key, value)) throw Fail($"повтор поля \"{key}\"");
                    SkipWhitespace();
                    if (AtEnd) throw Fail("незакрытый объект");
                    char c = _text[_pos++];
                    if (c == '}') return node;
                    if (c != ',') throw Fail("ожидалось ',' или '}'");
                }
            }

            private JsonNode ReadArray(int depth)
            {
                var node = JsonNode.CreateArray();
                _pos++; // [
                SkipWhitespace();
                if (!AtEnd && _text[_pos] == ']')
                {
                    _pos++;
                    return node;
                }
                while (true)
                {
                    SkipWhitespace();
                    node.AddItem(ReadValue(depth + 1));
                    SkipWhitespace();
                    if (AtEnd) throw Fail("незакрытый массив");
                    char c = _text[_pos++];
                    if (c == ']') return node;
                    if (c != ',') throw Fail("ожидалось ',' или ']'");
                }
            }

            private string ReadString()
            {
                _pos++; // "
                if (_sb == null) _sb = new StringBuilder(32);
                _sb.Clear();
                while (true)
                {
                    if (AtEnd) throw Fail("незакрытая строка");
                    char c = _text[_pos++];
                    if (c == '"') return _sb.ToString();
                    if (c < 0x20) throw Fail("управляющий символ в строке");
                    if (c != '\\')
                    {
                        _sb.Append(c);
                        continue;
                    }
                    if (AtEnd) throw Fail("незакрытая строка");
                    char e = _text[_pos++];
                    switch (e)
                    {
                        case '"': _sb.Append('"'); break;
                        case '\\': _sb.Append('\\'); break;
                        case '/': _sb.Append('/'); break;
                        case 'b': _sb.Append('\b'); break;
                        case 'f': _sb.Append('\f'); break;
                        case 'n': _sb.Append('\n'); break;
                        case 'r': _sb.Append('\r'); break;
                        case 't': _sb.Append('\t'); break;
                        case 'u':
                            if (_pos + 4 > _text.Length) throw Fail("обрезанный \\u");
                            int code = 0;
                            for (int i = 0; i < 4; i++)
                            {
                                int h = HexValue(_text[_pos++]);
                                if (h < 0) throw Fail("неверный \\u");
                                code = code * 16 + h;
                            }
                            _sb.Append((char)code);
                            break;
                        default:
                            throw Fail($"неверная escape-последовательность \\{e}");
                    }
                }
            }

            private static int HexValue(char c)
            {
                if (c >= '0' && c <= '9') return c - '0';
                if (c >= 'a' && c <= 'f') return c - 'a' + 10;
                if (c >= 'A' && c <= 'F') return c - 'A' + 10;
                return -1;
            }

            private double ReadNumber()
            {
                int start = _pos;
                if (_text[_pos] == '-') _pos++;
                if (AtEnd) throw Fail("обрезанное число");
                if (_text[_pos] == '0')
                {
                    _pos++;
                }
                else if (_text[_pos] >= '1' && _text[_pos] <= '9')
                {
                    while (!AtEnd && IsDigit(_text[_pos])) _pos++;
                }
                else
                {
                    throw Fail("неверное число");
                }
                if (!AtEnd && _text[_pos] == '.')
                {
                    _pos++;
                    if (AtEnd || !IsDigit(_text[_pos])) throw Fail("неверное число");
                    while (!AtEnd && IsDigit(_text[_pos])) _pos++;
                }
                if (!AtEnd && (_text[_pos] == 'e' || _text[_pos] == 'E'))
                {
                    _pos++;
                    if (!AtEnd && (_text[_pos] == '+' || _text[_pos] == '-')) _pos++;
                    if (AtEnd || !IsDigit(_text[_pos])) throw Fail("неверное число");
                    while (!AtEnd && IsDigit(_text[_pos])) _pos++;
                }
                string s = _text.Substring(start, _pos - start);
                if (!double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out double value))
                    throw Fail("неверное число");
                return value;
            }

            private static bool IsDigit(char c) => c >= '0' && c <= '9';
        }
    }
}
