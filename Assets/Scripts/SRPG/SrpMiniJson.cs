using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

/// <summary>
/// 실험 설정 파일(srpg-settings.json)용 작은 JSON 읽기(순수 코드, 13차).
/// 맵·유닛 파일은 JsonUtility를 쓰지만, JsonUtility는 모르는 키와 빠진 키, 값의 형식이 틀린 것을 알려 주지 않고
/// .NET 로직 테스트에서는 Newtonsoft 스텁으로 대신 돌아 실제와 동작이 다르다. 설정 파일은 사람이 손으로 고치므로
/// 이런 실수를 경고해야 해서, 키와 값의 형식을 그대로 돌려주는 읽기를 따로 둔다. 쓰기(템플릿)는 설정 쪽에서 직접 만든다.
/// 값: <see cref="JsonObject"/>, List&lt;object&gt;, string, double, bool, null.
/// </summary>
public static class SrpMiniJson
{
    /// <summary>JSON 객체. 키 순서와 중복 키를 그대로 둔다(중복 경고는 읽는 쪽이 한다).</summary>
    public sealed class JsonObject
    {
        public readonly List<KeyValuePair<string, object>> members = new List<KeyValuePair<string, object>>();
    }

    const int MaxDepth = 32;

    /// <summary>JSON 문자열을 읽는다. 실패하면 false와 "N행: 이유" 형식의 오류를 돌려준다.</summary>
    public static bool TryParse(string text, out object root, out string error)
    {
        root = null;
        error = null;
        if (text == null)
        {
            error = "내용이 없습니다.";
            return false;
        }
        var reader = new Reader(text);
        try
        {
            root = reader.ParseRoot();
            return true;
        }
        catch (FormatException e)
        {
            error = e.Message;
            root = null;
            return false;
        }
    }

    sealed class Reader
    {
        readonly string _text;
        int _pos;

        public Reader(string text)
        {
            _text = text;
        }

        public object ParseRoot()
        {
            if (_pos < _text.Length && _text[_pos] == '﻿')
                _pos++;
            SkipWhitespace();
            if (_pos >= _text.Length)
                throw Error("내용이 비어 있습니다.");
            object value = ParseValue(0);
            SkipWhitespace();
            if (_pos < _text.Length)
                throw Error("값이 끝난 뒤에 글자가 더 있습니다.");
            return value;
        }

        object ParseValue(int depth)
        {
            if (depth > MaxDepth)
                throw Error("중첩이 너무 깊습니다.");
            SkipWhitespace();
            if (_pos >= _text.Length)
                throw Error("값이 와야 하는데 파일이 끝났습니다.");
            char c = _text[_pos];
            switch (c)
            {
                case '{':
                    return ParseObject(depth);
                case '[':
                    return ParseArray(depth);
                case '"':
                    return ParseString();
                case 't':
                    return ParseLiteral("true", true);
                case 'f':
                    return ParseLiteral("false", false);
                case 'n':
                    return ParseLiteral("null", null);
                case '\'':
                    throw Error("문자열은 큰따옴표(\")로 감싸야 합니다.");
            }
            if (c == '-' || (c >= '0' && c <= '9'))
                return ParseNumber();
            throw Error($"알 수 없는 글자 '{c}'입니다.");
        }

        JsonObject ParseObject(int depth)
        {
            _pos++; // '{'
            var obj = new JsonObject();
            SkipWhitespace();
            if (Peek() == '}')
            {
                _pos++;
                return obj;
            }
            while (true)
            {
                SkipWhitespace();
                char c = Peek();
                if (c == '}')
                    throw Error("마지막 값 뒤에 쉼표(,)가 있습니다.");
                if (c != '"')
                    throw Error("키는 큰따옴표(\")로 감싼 문자열이어야 합니다.");
                string key = ParseString();
                SkipWhitespace();
                if (Peek() != ':')
                    throw Error($"키 \"{key}\" 뒤에 콜론(:)이 필요합니다.");
                _pos++;
                object value = ParseValue(depth + 1);
                obj.members.Add(new KeyValuePair<string, object>(key, value));
                SkipWhitespace();
                c = Peek();
                if (c == ',')
                {
                    _pos++;
                    continue;
                }
                if (c == '}')
                {
                    _pos++;
                    return obj;
                }
                throw Error("값 뒤에 쉼표(,)나 닫는 중괄호(})가 필요합니다.");
            }
        }

        List<object> ParseArray(int depth)
        {
            _pos++; // '['
            var list = new List<object>();
            SkipWhitespace();
            if (Peek() == ']')
            {
                _pos++;
                return list;
            }
            while (true)
            {
                SkipWhitespace();
                if (Peek() == ']')
                    throw Error("마지막 값 뒤에 쉼표(,)가 있습니다.");
                list.Add(ParseValue(depth + 1));
                SkipWhitespace();
                char c = Peek();
                if (c == ',')
                {
                    _pos++;
                    continue;
                }
                if (c == ']')
                {
                    _pos++;
                    return list;
                }
                throw Error("값 뒤에 쉼표(,)나 닫는 대괄호(])가 필요합니다.");
            }
        }

        string ParseString()
        {
            int start = _pos;
            _pos++; // '"'
            var sb = new StringBuilder();
            while (true)
            {
                if (_pos >= _text.Length)
                {
                    _pos = start;
                    throw Error("문자열이 닫히지 않았습니다(큰따옴표가 빠졌습니다).");
                }
                char c = _text[_pos++];
                if (c == '"')
                    return sb.ToString();
                if (c == '\\')
                {
                    if (_pos >= _text.Length)
                        throw Error("문자열이 역슬래시(\\)로 끝났습니다.");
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
                            if (_pos + 4 > _text.Length
                                || !int.TryParse(_text.Substring(_pos, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int code))
                                throw Error("\\u 뒤에는 16진수 네 자리가 와야 합니다.");
                            sb.Append((char)code);
                            _pos += 4;
                            break;
                        default:
                            throw Error($"문자열 안의 \\{e}는 쓸 수 없는 이스케이프입니다(경로는 / 나 \\\\로 씁니다).");
                    }
                    continue;
                }
                if (c < ' ')
                {
                    _pos--;
                    throw Error("문자열 안에 줄바꿈이나 제어 문자가 있습니다.");
                }
                sb.Append(c);
            }
        }

        object ParseLiteral(string word, object value)
        {
            if (string.CompareOrdinal(_text, _pos, word, 0, word.Length) != 0)
                throw Error("알 수 없는 값입니다(true, false, null, 숫자, 문자열 중 하나여야 합니다).");
            _pos += word.Length;
            return value;
        }

        double ParseNumber()
        {
            int start = _pos;
            if (Peek() == '-')
                _pos++;
            // JSON은 앞자리 0 뒤에 숫자를 붙이지 않는다(01은 숫자가 아니다).
            int digits = Peek() == '0' ? SkipOne() : SkipDigits();
            if (digits == 0)
                throw Error("숫자 형식이 아닙니다.");
            if (Peek() == '.')
            {
                _pos++;
                if (SkipDigits() == 0)
                    throw Error("소수점 뒤에 숫자가 필요합니다.");
            }
            char c = Peek();
            if (c == 'e' || c == 'E')
            {
                _pos++;
                c = Peek();
                if (c == '+' || c == '-')
                    _pos++;
                if (SkipDigits() == 0)
                    throw Error("지수 뒤에 숫자가 필요합니다.");
            }
            string token = _text.Substring(start, _pos - start);
            if (!double.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out double value)
                || double.IsInfinity(value) || double.IsNaN(value))
            {
                _pos = start;
                throw Error($"숫자 {token}를 읽지 못했습니다.");
            }
            return value;
        }

        int SkipOne()
        {
            _pos++;
            return 1;
        }

        int SkipDigits()
        {
            int count = 0;
            while (_pos < _text.Length && _text[_pos] >= '0' && _text[_pos] <= '9')
            {
                _pos++;
                count++;
            }
            return count;
        }

        void SkipWhitespace()
        {
            while (_pos < _text.Length)
            {
                char c = _text[_pos];
                if (c == ' ' || c == '\t' || c == '\n' || c == '\r')
                {
                    _pos++;
                    continue;
                }
                if (c == '/')
                    throw Error("JSON에는 주석을 쓸 수 없습니다. 메모는 '_'로 시작하는 키에 적습니다.");
                break;
            }
        }

        char Peek()
        {
            return _pos < _text.Length ? _text[_pos] : '\0';
        }

        FormatException Error(string message)
        {
            int line = 1;
            int limit = Math.Min(_pos, _text.Length);
            for (int i = 0; i < limit; i++)
                if (_text[i] == '\n')
                    line++;
            return new FormatException($"{line}행: {message}");
        }
    }
}
