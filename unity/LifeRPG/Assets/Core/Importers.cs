// 다른 판의 기록 가져오기 (원본 파일은 읽기만 한다):
//   데스크톱판 life_rpg.db (SQLite)  → 캐릭터 · 과목 · 평가 항목(성적) · 일기 · 업적 · 엔딩 도감
//   웹판 저장 JSON                     → SaveData 그대로 (localStorage 를 통째로 내보낸 {"life-rpg-save-v1": "..."} 도 받는다)
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace LifeRpg.Core
{
    public sealed class ImportResult
    {
        public SaveData Data;
        /// <summary>desktop · web</summary>
        public string Source;
        public string Summary = "";
        public List<string> Warnings = new();
    }

    public static class Importers
    {
        /// <summary>데스크톱판이 저장하는 곳 (Windows: %LOCALAPPDATA%\LIFE RPG\life_rpg.db). 저장소 안 data/life_rpg.db 는 따로 고른다</summary>
        public static IEnumerable<string> DesktopCandidates(string repoRoot = null)
        {
            var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (!string.IsNullOrEmpty(local)) yield return Path.Combine(local, "LIFE RPG", "life_rpg.db");
            if (!string.IsNullOrEmpty(repoRoot)) yield return Path.Combine(repoRoot, "data", "life_rpg.db");
        }

        /// <summary>파일 내용을 보고 데스크톱 DB 인지 웹 JSON 인지 골라 읽는다</summary>
        public static ImportResult FromFile(string path)
        {
            if (!File.Exists(path)) throw new FileNotFoundException("파일이 없어요.", path);
            var head = new byte[16];
            using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                fs.Read(head, 0, head.Length);
            if (System.Text.Encoding.ASCII.GetString(head, 0, 15) == "SQLite format 3") return FromDesktopDb(path);
            string text;
            using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var r = new StreamReader(fs, new System.Text.UTF8Encoding(false), true))
                text = r.ReadToEnd();
            return FromWebJson(text);
        }

        // ---------------- 웹판 ----------------
        public static ImportResult FromWebJson(string text)
        {
            object raw;
            try { raw = MiniJson.Parse(text); }
            catch (MiniJson.JsonException e) { throw new FormatException("웹판 저장 파일(JSON)을 읽지 못했어요: " + e.Message); }
            // localStorage 를 통째로 내보낸 모양: {"life-rpg-save-v1": "{...}"}
            if (J.Get(raw, SaveData.WebSaveKey) is string inner)
            {
                try { raw = MiniJson.Parse(inner); }
                catch (MiniJson.JsonException e) { throw new FormatException("웹판 저장 값이 깨져 있어요: " + e.Message); }
            }
            if (!(raw is Dictionary<string, object> d) || !(J.Has(d, "character") || J.Has(d, "courses")))
                throw new FormatException("LIFE RPG 웹판 저장 파일이 아니에요.");
            var data = SaveData.FromObject(raw);
            if (data.Character == null) throw new FormatException("저장 파일에 캐릭터가 없어요.");
            if (data.Meta.Source == "unity") data.Meta.Source = "web";
            return new ImportResult { Data = data, Source = "web", Summary = Describe(data, "웹판") };
        }

        // ---------------- 데스크톱판 ----------------
        public static ImportResult FromDesktopDb(string path)
        {
            var db = SqliteReader.Open(path);
            var result = new ImportResult { Source = "desktop" };
            if (db.HasWal) result.Warnings.Add("데스크톱판이 켜져 있으면 최근 기록이 빠질 수 있어요. 데스크톱판을 끄고 다시 가져오세요.");
            if (!db.HasTable("character")) throw new FormatException("LIFE RPG 데스크톱판 데이터베이스가 아니에요 (character 표 없음).");
            var row = db.Rows("character").OrderBy(r => Long(r, "id")).FirstOrDefault();
            if (row == null) throw new FormatException("데스크톱판 데이터베이스에 캐릭터가 없어요.");

            var data = SaveData.FreshRun(Str(row, "name") ?? "모험가", LookOf(Str(row, "look")));
            data.Meta.Source = "desktop";
            var c = data.Character;
            c.Xp = (int)Math.Max(0, Long(row, "xp"));
            c[StatKey.Intel] = (int)Math.Max(0, Long(row, "intel"));
            c[StatKey.Strength] = (int)Math.Max(0, Long(row, "strength"));
            c[StatKey.Sense] = (int)Math.Max(0, Long(row, "sense"));
            c[StatKey.Social] = (int)Math.Max(0, Long(row, "social"));
            c.Fatigue = Math.Min(Rules.FatigueMax, Math.Max(0, Num(row, "fatigue")));
            c.Turn = (int)Math.Max(0, Long(row, "turn"));
            c.University = Str(row, "university");
            c.Major = Str(row, "major");
            c.Ending = Str(row, "ending");
            // 대학 레벨인데 입시 결과가 없으면(아주 옛 저장) 지금 스탯으로 정한다
            if (Rules.StageOf(c).Key == StageKey.University && c.University == null)
            {
                (c.University, c.Major) = Rules.Admission(c.Stats);
                c.Ending = Rules.EndingFor(c.Stats).Key;
            }

            int nextId = 1;
            if (db.HasTable("courses"))
            {
                var assessments = db.HasTable("assessments") ? db.Rows("assessments") : new List<Dictionary<string, object>>();
                foreach (var cr in db.Rows("courses").OrderBy(r => Long(r, "id")))
                {
                    var course = new Course
                    {
                        Id = (int)Long(cr, "id"),
                        Name = CourseName(Str(cr, "name") ?? "", Str(cr, "semester")),
                        Credits = (int)Math.Max(1, Math.Min(SaveData.MaxCredits, Long(cr, "credits", 3))),
                    };
                    foreach (var ar in assessments.Where(a => Long(a, "course_id") == course.Id).OrderBy(a => Long(a, "id")))
                    {
                        course.Assessments.Add(new Assessment
                        {
                            Id = (int)Long(ar, "id"),
                            Name = Str(ar, "name") ?? "",
                            Weight = Num(ar, "weight"),
                            MaxScore = Num(ar, "max_score", 100),
                            Score = ar.TryGetValue("score", out var s) && s != null ? Num(ar, "score") : (double?)null,
                            XpGiven = Long(ar, "xp_awarded") == 1,
                        });
                    }
                    data.Courses.Add(course);
                }
                // 웹판처럼 과목과 평가 항목이 한 번호 공간을 쓰도록, 겹치면 새 번호를 준다
                var used = new HashSet<int>();
                foreach (var course in data.Courses)
                {
                    if (!used.Add(course.Id)) course.Id = 0;
                    foreach (var a in course.Assessments) if (!used.Add(a.Id)) a.Id = 0;
                }
                nextId = used.DefaultIfEmpty(0).Max() + 1;
                foreach (var course in data.Courses)
                {
                    if (course.Id == 0) course.Id = nextId++;
                    foreach (var a in course.Assessments) if (a.Id == 0) a.Id = nextId++;
                }
            }
            data.NextId = nextId;

            if (db.HasTable("diary"))
                foreach (var dr in db.Rows("diary").OrderBy(r => Long(r, "id")))
                {
                    int turn = (int)Math.Max(0, Long(dr, "turn"));
                    data.Diary.Add(new DiaryEntry { Day = turn / Rules.Slots.Length + 1, Slot = Rules.Slots[turn % Rules.Slots.Length], Text = Str(dr, "text") ?? "" });
                }
            if (db.HasTable("achievements"))
                foreach (var ar in db.Rows("achievements"))
                    if (Str(ar, "key") is string k && Rules.AchievementByKey(k) != null) data.Achievements[k] = DateOnly(Str(ar, "unlocked_at"));
            if (db.HasTable("endings"))
                foreach (var er in db.Rows("endings"))
                    if (Str(er, "key") is string k && Rules.EndingByKey(k) != null) data.Endings[k] = DateOnly(Str(er, "unlocked_at"));

            result.Data = data;
            result.Summary = Describe(data, "데스크톱판");
            return result;
        }

        /// <summary>가져온 판으로 새로 시작하되, 지금 저장의 업적·엔딩 도감과 설정은 합친다</summary>
        public static SaveData MergeInto(SaveData current, SaveData imported)
        {
            var next = imported;
            if (current == null) return next;
            foreach (var kv in current.Achievements) if (!next.Achievements.ContainsKey(kv.Key)) next.Achievements[kv.Key] = kv.Value;
            foreach (var kv in current.Endings) if (!next.Endings.ContainsKey(kv.Key)) next.Endings[kv.Key] = kv.Value;
            next.Volume = current.Volume;
            next.Muted = current.Muted;
            next.Camera = current.Camera.Copy();
            if (string.IsNullOrEmpty(next.Seed)) next.Seed = JsRandom.NewSeed();
            return next;
        }

        public static string Describe(SaveData d, string from)
        {
            var c = d.Character;
            int items = d.Courses.Sum(x => x.Assessments.Count);
            int scored = d.Courses.Sum(x => x.Assessments.Count(a => a.Score != null));
            return $"{from}: {c.Name} · Lv.{Rules.Level(c)} {Rules.StageTitle(c)} · 스탯 {string.Join("/", c.Stats)} · 과목 {d.Courses.Count}개 · 평가 {items}개(점수 {scored}개)";
        }

        static string CourseName(string name, string semester) => string.IsNullOrWhiteSpace(semester) ? name : $"{name} ({semester})";

        static string LookOf(string look)
        {
            var ok = new[] { "male-a", "male-b", "male-c", "male-d", "male-e", "male-f", "female-a", "female-b", "female-c", "female-d", "female-e", "female-f" };
            return look != null && ok.Contains(look) ? look : "female-b";
        }

        static string DateOnly(string s) => string.IsNullOrEmpty(s) ? DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : s.Length >= 10 ? s.Substring(0, 10) : s;

        static string Str(Dictionary<string, object> r, string k) => r.TryGetValue(k, out var v) ? v switch { null => null, string s => s, long l => l.ToString(CultureInfo.InvariantCulture), double d => d.ToString(CultureInfo.InvariantCulture), _ => null } : null;

        static long Long(Dictionary<string, object> r, string k, long fallback = 0) =>
            r.TryGetValue(k, out var v) ? v switch { long l => l, double d when J.IsFinite(d) => (long)Math.Floor(d), string s when long.TryParse(s, out long p) => p, _ => fallback } : fallback;

        static double Num(Dictionary<string, object> r, string k, double fallback = 0) =>
            r.TryGetValue(k, out var v) ? v switch { long l => l, double d when J.IsFinite(d) => d, string s when double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out double p) => p, _ => fallback } : fallback;
    }
}
