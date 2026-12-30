// 의존성 없는 작은 JSON 읽기·쓰기 (UnityEngine 없이 돌아가야 해서 JsonUtility 를 쓰지 않는다).
// 읽기 결과: Dictionary<string, object> · List<object> · string · double · bool · null
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace LifeRpg.Core
{
    public static class MiniJson
    {
        public class JsonException : Exception
        {
            public JsonException(string message) : base(message) { }
        }

        // ---------------- 읽기 ----------------
        public static object Parse(string text)
        {
            if (text == null) throw new JsonException("JSON 이 비어 있어요.");
            var p = new Parser(text);
            p.SkipWs();
            var v = p.Value();
            p.SkipWs();
            if (!p.End) throw new JsonException($"JSON 뒤에 쓸데없는 글자가 있어요 ({p.Pos}).");
            return v;
        }

        /// <summary>읽기에 실패하면 null</summary>
        public static object TryParse(string text)
        {
            try { return Parse(text); }
            catch (JsonException) { return null; }
        }

        class Parser
        {
            readonly string s;
            int i;
            public Parser(string s) { this.s = s; }
            public bool End => i >= s.Length;
            public int Pos => i;

            public void SkipWs()
            {
                while (i < s.Length && (s[i] == ' ' || s[i] == '\t' || s[i] == '\n' || s[i] == '\r' || s[i] == '\uFEFF')) i++;
            }

            char Peek => i < s.Length ? s[i] : '\0';

            public object Value()
            {
                SkipWs();
                if (End) throw new JsonException("JSON 이 중간에 끝났어요.");
                char c = s[i];
                switch (c)
                {
                    case '{': return Obj();
                    case '[': return Arr();
                    case '"': return Str();
                    case 't': Word("true"); return true;
                    case 'f': Word("false"); return false;
                    case 'n': Word("null"); return null;
                    default:
                        if (c == '-' || (c >= '0' && c <= '9')) return Num();
                        throw new JsonException($"알 수 없는 글자 '{c}' ({i}).");
                }
            }

            void Word(string w)
            {
                if (string.CompareOrdinal(s, i, w, 0, w.Length) != 0) throw new JsonException($"'{w}' 가 와야 해요 ({i}).");
                i += w.Length;
            }

            Dictionary<string, object> Obj()
            {
                var d = new Dictionary<string, object>();
                i++;
                SkipWs();
                if (Peek == '}') { i++; return d; }
                while (true)
                {
                    SkipWs();
                    if (Peek != '"') throw new JsonException($"키는 따옴표로 시작해야 해요 ({i}).");
                    string k = Str();
                    SkipWs();
                    if (Peek != ':') throw new JsonException($"':' 가 와야 해요 ({i}).");
                    i++;
                    d[k] = Value();
                    SkipWs();
                    if (Peek == ',') { i++; continue; }
                    if (Peek == '}') { i++; return d; }
                    throw new JsonException($"',' 나 '}}' 가 와야 해요 ({i}).");
                }
            }

            List<object> Arr()
            {
                var l = new List<object>();
                i++;
                SkipWs();
                if (Peek == ']') { i++; return l; }
                while (true)
                {
                    l.Add(Value());
                    SkipWs();
                    if (Peek == ',') { i++; continue; }
                    if (Peek == ']') { i++; return l; }
                    throw new JsonException($"',' 나 ']' 가 와야 해요 ({i}).");
                }
            }

            string Str()
            {
                i++; // "
                var sb = new StringBuilder();
                while (true)
                {
                    if (End) throw new JsonException("문자열이 닫히지 않았어요.");
                    char c = s[i++];
                    if (c == '"') return sb.ToString();
                    if (c != '\\') { sb.Append(c); continue; }
                    if (End) throw new JsonException("문자열이 닫히지 않았어요.");
                    char e = s[i++];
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
                            if (i + 4 > s.Length) throw new JsonException("\\u 뒤에 16진수 4자리가 와야 해요.");
                            sb.Append((char)int.Parse(s.Substring(i, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                            i += 4;
                            break;
                        default: throw new JsonException($"알 수 없는 이스케이프 \\{e}.");
                    }
                }
            }

            double Num()
            {
                int start = i;
                if (Peek == '-') i++;
                while (i < s.Length && "0123456789.eE+-".IndexOf(s[i]) >= 0) i++;
                string t = s.Substring(start, i - start);
                if (!double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out double v)) throw new JsonException($"숫자가 아니에요: {t}");
                return v;
            }
        }

        // ---------------- 쓰기 ----------------
        public static string Serialize(object value, bool pretty = false)
        {
            var sb = new StringBuilder();
            Write(sb, value, pretty, 0);
            return sb.ToString();
        }

        static void Write(StringBuilder sb, object v, bool pretty, int depth)
        {
            switch (v)
            {
                case null: sb.Append("null"); break;
                case string str: WriteString(sb, str); break;
                case bool b: sb.Append(b ? "true" : "false"); break;
                case double d: sb.Append(Number(d)); break;
                case float f: sb.Append(Number(f)); break;
                case int n: sb.Append(n.ToString(CultureInfo.InvariantCulture)); break;
                case long n: sb.Append(n.ToString(CultureInfo.InvariantCulture)); break;
                case uint n: sb.Append(n.ToString(CultureInfo.InvariantCulture)); break;
                case IDictionary dict:
                {
                    sb.Append('{');
                    bool first = true;
                    foreach (DictionaryEntry e in dict)
                    {
                        if (!first) sb.Append(',');
                        first = false;
                        Indent(sb, pretty, depth + 1);
                        WriteString(sb, Convert.ToString(e.Key, CultureInfo.InvariantCulture));
                        sb.Append(pretty ? ": " : ":");
                        Write(sb, e.Value, pretty, depth + 1);
                    }
                    if (!first) Indent(sb, pretty, depth);
                    sb.Append('}');
                    break;
                }
                case IEnumerable list:
                {
                    sb.Append('[');
                    bool first = true;
                    foreach (var item in list)
                    {
                        if (!first) sb.Append(',');
                        first = false;
                        Indent(sb, pretty, depth + 1);
                        Write(sb, item, pretty, depth + 1);
                    }
                    if (!first) Indent(sb, pretty, depth);
                    sb.Append(']');
                    break;
                }
                default:
                    if (v is IConvertible c) sb.Append(Number(c.ToDouble(CultureInfo.InvariantCulture)));
                    else WriteString(sb, v.ToString());
                    break;
            }
        }

        static void Indent(StringBuilder sb, bool pretty, int depth)
        {
            if (!pretty) return;
            sb.Append('\n');
            sb.Append(' ', depth * 2);
        }

        /// <summary>JS 의 JSON.stringify 처럼: 정수는 소수점 없이, NaN·무한대는 null</summary>
        public static string Number(double d)
        {
            if (double.IsNaN(d) || double.IsInfinity(d)) return "null";
            if (d == Math.Floor(d) && Math.Abs(d) < 1e15) return ((long)d).ToString(CultureInfo.InvariantCulture);
            return d.ToString("R", CultureInfo.InvariantCulture);
        }

        static void WriteString(StringBuilder sb, string s)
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
                    case '\b': sb.Append("\\b"); break;
                    case '\f': sb.Append("\\f"); break;
                    default:
                        if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4"));
                        else sb.Append(c);
                        break;
                }
            }
            sb.Append('"');
        }
    }

    /// <summary>MiniJson 결과를 편하게 꺼내 쓰는 도우미 (없거나 이상한 값이면 기본값)</summary>
    public static class J
    {
        public static Dictionary<string, object> Obj(object o) => o as Dictionary<string, object>;
        public static List<object> Arr(object o) => o as List<object>;

        public static object Get(object o, string key) =>
            o is Dictionary<string, object> d && d.TryGetValue(key, out var v) ? v : null;

        public static bool Has(object o, string key) => o is Dictionary<string, object> d && d.ContainsKey(key);

        public static string Str(object o, string key, string fallback = null) => Get(o, key) is string s ? s : fallback;

        /// <summary>JS 의 Number(x): 숫자 · 숫자 모양 문자열 · bool 을 숫자로. 아니면 NaN</summary>
        public static double ToNumber(object v)
        {
            switch (v)
            {
                case double d: return d;
                case bool b: return b ? 1 : 0;
                case null: return 0;
                case string s:
                    s = s.Trim();
                    if (s.Length == 0) return 0;
                    return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out double r) ? r : double.NaN;
                default: return double.NaN;
            }
        }

        public static double Num(object o, string key, double fallback = 0) => Get(o, key) is double d ? d : fallback;

        public static int Int(object o, string key, int fallback = 0) => Get(o, key) is double d && IsFinite(d) ? (int)d : fallback;

        public static bool Bool(object o, string key, bool fallback = false) => Get(o, key) is bool b ? b : fallback;

        public static bool IsFinite(double d) => !double.IsNaN(d) && !double.IsInfinity(d);

        public static List<string> Strings(object o)
        {
            var r = new List<string>();
            if (o is List<object> l) foreach (var x in l) if (x is string s) r.Add(s);
            return r;
        }
    }
}
