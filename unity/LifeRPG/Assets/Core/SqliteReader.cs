// 의존성 없는 작은 SQLite 읽기 전용 리더 (데스크톱판 life_rpg.db 가져오기용).
// 파일 형식: https://www.sqlite.org/fileformat2.html — 표(table b-tree)만 읽는다. 쓰기·잠금은 하지 않는다.
// 파일은 FileShare.ReadWrite 로 열어 한 번에 메모리로 읽고 바로 닫는다 (원본은 바뀌지 않는다).
// 주의: WAL 모드 DB 에서 -wal 파일에만 있는 최근 변경은 보이지 않는다 (데스크톱판은 journal_mode=delete).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace LifeRpg.Core
{
    public sealed class SqliteException : Exception
    {
        public SqliteException(string message) : base(message) { }
    }

    public sealed class SqliteReader
    {
        readonly byte[] db;
        readonly int pageSize, usable;
        readonly Encoding text;
        readonly Dictionary<string, (int root, string sql)> tables = new(StringComparer.OrdinalIgnoreCase);
        public bool HasWal { get; private set; }

        public IEnumerable<string> TableNames => tables.Keys;
        public bool HasTable(string name) => tables.ContainsKey(name);

        public static SqliteReader Open(string path)
        {
            byte[] bytes;
            using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                bytes = new byte[fs.Length];
                int read = 0;
                while (read < bytes.Length)
                {
                    int n = fs.Read(bytes, read, bytes.Length - read);
                    if (n <= 0) break;
                    read += n;
                }
            }
            var r = new SqliteReader(bytes);
            var wal = path + "-wal";
            r.HasWal = File.Exists(wal) && new FileInfo(wal).Length > 0;
            return r;
        }

        public SqliteReader(byte[] bytes)
        {
            db = bytes;
            if (db.Length < 100 || Encoding.ASCII.GetString(db, 0, 15) != "SQLite format 3") throw new SqliteException("SQLite 데이터베이스 파일이 아니에요.");
            int ps = (db[16] << 8) | db[17];
            pageSize = ps == 1 ? 65536 : ps;
            if (pageSize < 512 || (pageSize & (pageSize - 1)) != 0) throw new SqliteException("페이지 크기가 이상해요.");
            usable = pageSize - db[20];
            int enc = (int)U32(56);
            text = enc == 2 ? Encoding.Unicode : enc == 3 ? Encoding.BigEndianUnicode : new UTF8Encoding(false);
            foreach (var row in ReadTree(1, 0))
            {
                var v = row.values;
                if (v.Length >= 5 && v[0] as string == "table" && v[1] is string name && v[3] is long root)
                    tables[name] = ((int)root, v[4] as string ?? "");
            }
        }

        uint U32(int o) => (uint)((db[o] << 24) | (db[o + 1] << 16) | (db[o + 2] << 8) | db[o + 3]);
        int U16(int o) => (db[o] << 8) | db[o + 1];
        int PageStart(int page) => (page - 1) * pageSize;

        long Varint(ref int o)
        {
            long v = 0;
            for (int i = 0; i < 8; i++)
            {
                byte b = db[o++];
                v = (v << 7) | (uint)(b & 0x7f);
                if ((b & 0x80) == 0) return v;
            }
            return (v << 8) | db[o++];
        }

        static long VarintIn(byte[] p, ref int o)
        {
            long v = 0;
            for (int i = 0; i < 8; i++)
            {
                byte b = p[o++];
                v = (v << 7) | (uint)(b & 0x7f);
                if ((b & 0x80) == 0) return v;
            }
            return (v << 8) | p[o++];
        }

        /// <summary>표 b-tree 를 왼쪽부터 끝까지 읽는다 (rowid 순)</summary>
        IEnumerable<(long rowid, object[] values)> ReadTree(int page, int depth)
        {
            if (depth > 64 || page < 1 || PageStart(page) >= db.Length) throw new SqliteException("데이터베이스 구조가 망가졌어요.");
            int start = PageStart(page);
            int h = page == 1 ? 100 : 0;
            byte type = db[start + h];
            int cells = U16(start + h + 3);
            if (type == 0x0D)
            {
                for (int i = 0; i < cells; i++)
                {
                    int o = start + U16(start + h + 8 + i * 2);
                    long size = Varint(ref o);
                    long rowid = Varint(ref o);
                    yield return (rowid, Record(Payload(o, size)));
                }
            }
            else if (type == 0x05)
            {
                for (int i = 0; i < cells; i++)
                {
                    int o = start + U16(start + h + 12 + i * 2);
                    int child = (int)U32(o);
                    foreach (var r in ReadTree(child, depth + 1)) yield return r;
                }
                foreach (var r in ReadTree((int)U32(start + h + 8), depth + 1)) yield return r;
            }
            else throw new SqliteException($"표 페이지가 아니에요 (type {type}).");
        }

        /// <summary>셀의 payload 전체 (넘치는 부분은 overflow 페이지를 따라가며 붙인다)</summary>
        byte[] Payload(int o, long size)
        {
            if (size < 0 || size > 1 << 28) throw new SqliteException("레코드 크기가 이상해요.");
            int p = (int)size;
            int x = usable - 35;
            int local;
            if (p <= x) local = p;
            else
            {
                int m = (usable - 12) * 32 / 255 - 23;
                int k = m + (p - m) % (usable - 4);
                local = k <= x ? k : m;
            }
            var buf = new byte[p];
            Array.Copy(db, o, buf, 0, local);
            int got = local;
            if (got < p)
            {
                int next = (int)U32(o + local);
                int guard = 0;
                while (got < p && next != 0)
                {
                    if (++guard > 1 << 20) throw new SqliteException("overflow 페이지가 끝나지 않아요.");
                    int s = PageStart(next);
                    int n = Math.Min(usable - 4, p - got);
                    Array.Copy(db, s + 4, buf, got, n);
                    got += n;
                    next = (int)U32(s);
                }
                if (got < p) throw new SqliteException("레코드가 중간에 끊겼어요.");
            }
            return buf;
        }

        object[] Record(byte[] p)
        {
            int o = 0;
            long headerSize = VarintIn(p, ref o);
            var types = new List<long>();
            while (o < headerSize) types.Add(VarintIn(p, ref o));
            int body = (int)headerSize;
            var values = new object[types.Count];
            for (int i = 0; i < types.Count; i++)
            {
                long t = types[i];
                switch (t)
                {
                    case 0: values[i] = null; break;
                    case 1: values[i] = (long)(sbyte)p[body]; body += 1; break;
                    case 2: values[i] = (long)(short)((p[body] << 8) | p[body + 1]); body += 2; break;
                    case 3: values[i] = SignedBE(p, body, 3); body += 3; break;
                    case 4: values[i] = SignedBE(p, body, 4); body += 4; break;
                    case 5: values[i] = SignedBE(p, body, 6); body += 6; break;
                    case 6: values[i] = SignedBE(p, body, 8); body += 8; break;
                    case 7:
                        values[i] = BitConverter.Int64BitsToDouble(SignedBE(p, body, 8));
                        body += 8;
                        break;
                    case 8: values[i] = 0L; break;
                    case 9: values[i] = 1L; break;
                    default:
                        if (t >= 12)
                        {
                            int n = (int)((t - (t % 2 == 0 ? 12 : 13)) / 2);
                            if (t % 2 == 0) values[i] = p.Skip(body).Take(n).ToArray();
                            else values[i] = text.GetString(p, body, n);
                            body += n;
                        }
                        break;
                }
            }
            return values;
        }

        static long SignedBE(byte[] p, int o, int n)
        {
            long v = (sbyte)p[o];
            for (int i = 1; i < n; i++) v = (v << 8) | p[o + i];
            return v;
        }

        // ---------------- 표 → 행 (열 이름 → 값) ----------------
        sealed class Column
        {
            public string Name;
            public bool RowIdAlias;
            public object Default;
        }

        /// <summary>표의 모든 행. 값: long · double · string · byte[] · null. 뒤에 ALTER 로 붙은 열이 없는 옛 행은 DEFAULT 값</summary>
        public List<Dictionary<string, object>> Rows(string table)
        {
            if (!tables.TryGetValue(table, out var t)) throw new SqliteException($"'{table}' 표가 없어요.");
            var cols = ParseColumns(t.sql);
            var rows = new List<Dictionary<string, object>>();
            foreach (var (rowid, values) in ReadTree(t.root, 0))
            {
                var row = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < cols.Count; i++)
                {
                    var c = cols[i];
                    object v = i < values.Length ? values[i] : c.Default;
                    if (c.RowIdAlias && v == null) v = rowid;
                    row[c.Name] = v;
                }
                rows.Add(row);
            }
            return rows;
        }

        static List<Column> ParseColumns(string sql)
        {
            sql = StripComments(sql);
            int a = sql.IndexOf('('), b = sql.LastIndexOf(')');
            if (a < 0 || b <= a) throw new SqliteException("표 정의를 읽지 못했어요.");
            var cols = new List<Column>();
            foreach (var part in SplitTop(sql.Substring(a + 1, b - a - 1)))
            {
                var def = part.Trim();
                if (def.Length == 0) continue;
                var first = FirstToken(def, out int after);
                var upper = first.ToUpperInvariant();
                if (upper == "PRIMARY" || upper == "UNIQUE" || upper == "CHECK" || upper == "FOREIGN" || upper == "CONSTRAINT") continue;
                var rest = def.Substring(after);
                var restUpper = rest.ToUpperInvariant();
                cols.Add(new Column
                {
                    Name = Unquote(first),
                    RowIdAlias = System.Text.RegularExpressions.Regex.IsMatch(restUpper, @"^\s*INTEGER\s+PRIMARY\s+KEY\b"),
                    Default = DefaultOf(rest),
                });
            }
            return cols;
        }

        static string StripComments(string s)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < s.Length; i++)
            {
                if (s[i] == '\'' || s[i] == '"')
                {
                    char q = s[i];
                    int j = i + 1;
                    while (j < s.Length && !(s[j] == q && (j + 1 >= s.Length || s[j + 1] != q))) j += s[j] == q ? 2 : 1;
                    sb.Append(s, i, Math.Min(s.Length, j + 1) - i);
                    i = j;
                }
                else if (s[i] == '-' && i + 1 < s.Length && s[i + 1] == '-')
                {
                    while (i < s.Length && s[i] != '\n') i++;
                    sb.Append('\n');
                }
                else if (s[i] == '/' && i + 1 < s.Length && s[i + 1] == '*')
                {
                    int end = s.IndexOf("*/", i + 2, StringComparison.Ordinal);
                    i = end < 0 ? s.Length : end + 1;
                    sb.Append(' ');
                }
                else sb.Append(s[i]);
            }
            return sb.ToString();
        }

        static IEnumerable<string> SplitTop(string s)
        {
            int depth = 0, start = 0;
            char quote = '\0';
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (quote != '\0') { if (c == quote) quote = '\0'; continue; }
                if (c == '\'' || c == '"' || c == '`') quote = c;
                else if (c == '[') quote = ']';
                else if (c == '(') depth++;
                else if (c == ')') depth--;
                else if (c == ',' && depth == 0)
                {
                    yield return s.Substring(start, i - start);
                    start = i + 1;
                }
            }
            yield return s.Substring(start);
        }

        static string FirstToken(string def, out int after)
        {
            char c = def[0];
            char close = c == '"' ? '"' : c == '`' ? '`' : c == '[' ? ']' : c == '\'' ? '\'' : '\0';
            if (close != '\0')
            {
                int end = def.IndexOf(close, 1);
                after = end < 0 ? def.Length : end + 1;
                return def.Substring(0, after);
            }
            int i = 0;
            while (i < def.Length && !char.IsWhiteSpace(def[i]) && def[i] != '(') i++;
            after = i;
            return def.Substring(0, i);
        }

        static string Unquote(string s) =>
            s.Length >= 2 && (s[0] == '"' || s[0] == '`' || s[0] == '[' || s[0] == '\'') ? s.Substring(1, s.Length - 2) : s;

        /// <summary>DEFAULT 뒤의 간단한 값 (숫자 · '문자열' · NULL). 식이면 null</summary>
        static object DefaultOf(string rest)
        {
            var m = System.Text.RegularExpressions.Regex.Match(rest, @"\bDEFAULT\s+('(?:[^']|'')*'|[-+]?\d+(?:\.\d+)?|NULL)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            if (!m.Success) return null;
            var v = m.Groups[1].Value;
            if (v.StartsWith("'")) return v.Substring(1, v.Length - 2).Replace("''", "'");
            if (v.Equals("NULL", StringComparison.OrdinalIgnoreCase)) return null;
            if (long.TryParse(v, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out long l)) return l;
            return double.Parse(v, System.Globalization.CultureInfo.InvariantCulture);
        }
    }
}
