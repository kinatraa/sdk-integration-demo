using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace kinatraa.SdkInstaller.Editor
{
    /// <summary>A JSON object that keeps its key order, so a rewritten manifest.json only differs where it was edited.</summary>
    internal sealed class JsonObject
    {
        private readonly List<string> _keys = new List<string>();
        private readonly Dictionary<string, object> _values = new Dictionary<string, object>();

        public IReadOnlyList<string> Keys => _keys;

        public object this[string key]
        {
            get => _values.TryGetValue(key, out object value) ? value : null;
            set
            {
                if (!_values.ContainsKey(key))
                {
                    _keys.Add(key);
                }

                _values[key] = value;
            }
        }

        public bool Contains(string key) => _values.ContainsKey(key);

        /// <summary>The object at <paramref name="key"/>, added when missing.</summary>
        public JsonObject Object(string key)
        {
            if (!(this[key] is JsonObject child))
            {
                child = new JsonObject();
                this[key] = child;
            }

            return child;
        }

        /// <summary>The array at <paramref name="key"/>, added when missing.</summary>
        public List<object> Array(string key)
        {
            if (!(this[key] is List<object> child))
            {
                child = new List<object>();
                this[key] = child;
            }

            return child;
        }
    }

    /// <summary>A number kept as written, so values round-trip unchanged.</summary>
    internal sealed class JsonNumber
    {
        public readonly string Raw;
        public JsonNumber(string raw) { Raw = raw; }
    }

    /// <summary>Just enough JSON for Packages/manifest.json: objects, arrays, strings, numbers, true, false, null.
    /// Writes with two-space indentation like the Package Manager does.</summary>
    internal static class Json
    {
        public static object Parse(string text)
        {
            int i = 0;
            object value = ReadValue(text, ref i);
            SkipSpace(text, ref i);
            if (i != text.Length)
            {
                throw new FormatException($"Unexpected '{text[i]}' at {i}.");
            }

            return value;
        }

        public static string Write(object value)
        {
            StringBuilder sb = new StringBuilder();
            WriteValue(sb, value, 0);
            return sb.Append('\n').ToString();
        }

        private static object ReadValue(string s, ref int i)
        {
            SkipSpace(s, ref i);
            if (i >= s.Length)
            {
                throw new FormatException("Unexpected end of JSON.");
            }

            switch (s[i])
            {
                case '{':
                {
                    JsonObject obj = new JsonObject();
                    i++;
                    SkipSpace(s, ref i);
                    if (s[i] == '}') { i++; return obj; }
                    while (true)
                    {
                        SkipSpace(s, ref i);
                        string key = ReadString(s, ref i);
                        SkipSpace(s, ref i);
                        Expect(s, ref i, ':');
                        obj[key] = ReadValue(s, ref i);
                        SkipSpace(s, ref i);
                        if (s[i] == ',') { i++; continue; }
                        Expect(s, ref i, '}');
                        return obj;
                    }
                }
                case '[':
                {
                    List<object> list = new List<object>();
                    i++;
                    SkipSpace(s, ref i);
                    if (s[i] == ']') { i++; return list; }
                    while (true)
                    {
                        list.Add(ReadValue(s, ref i));
                        SkipSpace(s, ref i);
                        if (s[i] == ',') { i++; continue; }
                        Expect(s, ref i, ']');
                        return list;
                    }
                }
                case '"':
                    return ReadString(s, ref i);
                default:
                    if (Word(s, ref i, "true")) return true;
                    if (Word(s, ref i, "false")) return false;
                    if (Word(s, ref i, "null")) return null;
                    int start = i;
                    while (i < s.Length && "+-0123456789.eE".IndexOf(s[i]) >= 0) i++;
                    if (i == start)
                    {
                        throw new FormatException($"Unexpected '{s[i]}' at {i}.");
                    }

                    return new JsonNumber(s.Substring(start, i - start));
            }
        }

        private static string ReadString(string s, ref int i)
        {
            Expect(s, ref i, '"');
            StringBuilder sb = new StringBuilder();
            while (true)
            {
                if (i >= s.Length) throw new FormatException("Unterminated string.");
                char c = s[i++];
                if (c == '"') return sb.ToString();
                if (c != '\\') { sb.Append(c); continue; }
                char e = s[i++];
                switch (e)
                {
                    case 'n': sb.Append('\n'); break;
                    case 'r': sb.Append('\r'); break;
                    case 't': sb.Append('\t'); break;
                    case 'b': sb.Append('\b'); break;
                    case 'f': sb.Append('\f'); break;
                    case 'u': sb.Append((char)int.Parse(s.Substring(i, 4), NumberStyles.HexNumber)); i += 4; break;
                    default: sb.Append(e); break;
                }
            }
        }

        private static void WriteValue(StringBuilder sb, object value, int depth)
        {
            switch (value)
            {
                case null: sb.Append("null"); break;
                case bool b: sb.Append(b ? "true" : "false"); break;
                case JsonNumber n: sb.Append(n.Raw); break;
                case string str: WriteString(sb, str); break;
                case JsonObject obj:
                    if (obj.Keys.Count == 0) { sb.Append("{}"); break; }
                    sb.Append("{\n");
                    for (int k = 0; k < obj.Keys.Count; k++)
                    {
                        Indent(sb, depth + 1);
                        WriteString(sb, obj.Keys[k]);
                        sb.Append(": ");
                        WriteValue(sb, obj[obj.Keys[k]], depth + 1);
                        sb.Append(k < obj.Keys.Count - 1 ? ",\n" : "\n");
                    }

                    Indent(sb, depth);
                    sb.Append('}');
                    break;
                case List<object> list:
                    if (list.Count == 0) { sb.Append("[]"); break; }
                    sb.Append("[\n");
                    for (int k = 0; k < list.Count; k++)
                    {
                        Indent(sb, depth + 1);
                        WriteValue(sb, list[k], depth + 1);
                        sb.Append(k < list.Count - 1 ? ",\n" : "\n");
                    }

                    Indent(sb, depth);
                    sb.Append(']');
                    break;
                default:
                    throw new ArgumentException($"Cannot write {value.GetType()} as JSON.");
            }
        }

        private static void WriteString(StringBuilder sb, string s)
        {
            sb.Append('"');
            foreach (char c in s)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < ' ') sb.Append("\\u").Append(((int)c).ToString("x4"));
                        else sb.Append(c);
                        break;
                }
            }

            sb.Append('"');
        }

        private static void Indent(StringBuilder sb, int depth) => sb.Append(' ', depth * 2);

        private static void SkipSpace(string s, ref int i)
        {
            while (i < s.Length && char.IsWhiteSpace(s[i])) i++;
        }

        private static void Expect(string s, ref int i, char c)
        {
            if (i >= s.Length || s[i] != c)
            {
                throw new FormatException($"Expected '{c}' at {i}.");
            }

            i++;
        }

        private static bool Word(string s, ref int i, string word)
        {
            if (string.CompareOrdinal(s, i, word, 0, word.Length) != 0) return false;
            i += word.Length;
            return true;
        }
    }
}
