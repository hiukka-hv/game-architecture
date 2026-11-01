using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace UnityAIWorkspace.Editor
{
    // Small strict JSON codec, avoiding a package install/assembly reload before setup can run.
    internal static class PlaytesterJson
    {
        public static object Parse(string text) { var parser = new Parser(text); var result = parser.Value(0); parser.Space(); if (!parser.End) throw new FormatException("Trailing JSON data."); return result; }
        public static string Stringify(object value) { var output = new StringBuilder(); Write(output, value); return output.ToString(); }
        public static Dictionary<string, object> Map(params object[] pairs)
        {
            var result = new Dictionary<string, object>();
            for (int i = 0; i < pairs.Length; i += 2) result.Add((string)pairs[i], pairs[i + 1]);
            return result;
        }
        private static void Write(StringBuilder output, object value)
        {
            if (value == null) { output.Append("null"); return; }
            var text = value as string;
            if (text != null)
            {
                output.Append('"');
                foreach (char c in text)
                {
                    if (c == '"' || c == '\\') output.Append('\\').Append(c);
                    else if (c < 32 || char.IsSurrogate(c)) output.Append("\\u").Append(((int)c).ToString("x4"));
                    else output.Append(c);
                }
                output.Append('"'); return;
            }
            if (value is bool) { output.Append((bool)value ? "true" : "false"); return; }
            var map = value as IDictionary<string, object>;
            if (map != null)
            {
                output.Append('{'); bool comma = false;
                foreach (var item in map) { if (comma) output.Append(','); comma = true; Write(output, item.Key); output.Append(':'); Write(output, item.Value); }
                output.Append('}'); return;
            }
            var sequence = value as IEnumerable;
            if (sequence != null)
            {
                output.Append('['); bool comma = false;
                foreach (var item in sequence) { if (comma) output.Append(','); comma = true; Write(output, item); }
                output.Append(']'); return;
            }
            if (value is int || value is long || value is double || value is float || value is decimal)
            {
                double numeric = Convert.ToDouble(value, CultureInfo.InvariantCulture);
                if (double.IsInfinity(numeric) || double.IsNaN(numeric)) throw new FormatException("Non-finite JSON number.");
                output.Append(Convert.ToString(value, CultureInfo.InvariantCulture)); return;
            }
            throw new FormatException("Unsupported JSON value.");
        }
        private sealed class Parser
        {
            private readonly string text; private int position;
            public bool End { get { return position >= text.Length; } }
            public Parser(string text) { this.text = text ?? ""; }
            public void Space() { while (!End && (text[position] == ' ' || text[position] == '\r' || text[position] == '\n' || text[position] == '\t')) position++; }
            private char Take() { if (End) throw new FormatException("Incomplete JSON."); return text[position++]; }
            private void Expect(char expected) { Space(); if (Take() != expected) throw new FormatException("Invalid JSON delimiter."); }
            public object Value(int depth)
            {
                if (depth > 64) throw new FormatException("JSON nesting limit.");
                Space(); if (End) throw new FormatException("Empty JSON."); char c = text[position];
                if (c == '"') return String();
                if (c == '{')
                {
                    position++; Space(); var map = new Dictionary<string, object>();
                    if (!End && text[position] == '}') { position++; return map; }
                    while (true)
                    {
                        Space(); string key = String(); Expect(':');
                        if (map.ContainsKey(key)) throw new FormatException("Duplicate JSON key.");
                        map.Add(key, Value(depth + 1)); Space(); c = Take(); if (c == '}') return map; if (c != ',') throw new FormatException("Invalid JSON object.");
                    }
                }
                if (c == '[')
                {
                    position++; Space(); var list = new List<object>();
                    if (!End && text[position] == ']') { position++; return list; }
                    while (true) { list.Add(Value(depth + 1)); Space(); c = Take(); if (c == ']') return list; if (c != ',') throw new FormatException("Invalid JSON array."); }
                }
                if (c == 't') { Literal("true"); return true; }
                if (c == 'f') { Literal("false"); return false; }
                if (c == 'n') { Literal("null"); return null; }
                int start = position;
                while (!End && "0123456789eE+-.".IndexOf(text[position]) >= 0) position++;
                string number = text.Substring(start, position - start);
                if (!Regex.IsMatch(number, @"\A-?(0|[1-9][0-9]*)(\.[0-9]+)?([eE][+-]?[0-9]+)?\z")) throw new FormatException("Invalid JSON number.");
                long integer; if (long.TryParse(number, NumberStyles.Integer, CultureInfo.InvariantCulture, out integer)) return integer;
                double real; if (!double.TryParse(number, NumberStyles.Float, CultureInfo.InvariantCulture, out real) || double.IsInfinity(real) || double.IsNaN(real)) throw new FormatException("JSON number out of range.");
                return real;
            }
            private void Literal(string expected) { foreach (char c in expected) if (Take() != c) throw new FormatException("Invalid JSON literal."); }
            private string String()
            {
                if (Take() != '"') throw new FormatException("JSON string required."); var output = new StringBuilder();
                while (true)
                {
                    char c = Take(); if (c == '"') return output.ToString();
                    if (c < 32) throw new FormatException("Unescaped JSON control character.");
                    if (c != '\\') { output.Append(c); continue; }
                    c = Take();
                    switch (c)
                    {
                        case '"': case '\\': case '/': output.Append(c); break;
                        case 'b': output.Append('\b'); break; case 'f': output.Append('\f'); break;
                        case 'n': output.Append('\n'); break; case 'r': output.Append('\r'); break; case 't': output.Append('\t'); break;
                        case 'u':
                            if (position + 4 > text.Length) throw new FormatException("Incomplete Unicode escape.");
                            ushort code; if (!ushort.TryParse(text.Substring(position, 4), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out code)) throw new FormatException("Invalid Unicode escape.");
                            position += 4; output.Append((char)code); break;
                        default: throw new FormatException("Invalid JSON escape.");
                    }
                }
            }
        }
    }
}
