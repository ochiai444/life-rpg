// 가져오기: 데스크톱판 life_rpg.db (SQLite) 와 웹판 저장 JSON. 원본은 읽기만 하는지도 확인한다.
using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using LifeRpg.Core;
using NUnit.Framework;

namespace LifeRpg.Tests
{
    public class ImportTests
    {
        string sample;
        object expected;

        [SetUp] public void SetUp()
        {
            TestData.Load();
            sample = Path.Combine(TestData.FixtureFolder, "desktop_sample.db");
            expected = MiniJson.Parse(File.ReadAllText(Path.Combine(TestData.FixtureFolder, "desktop_expected.json")));
        }

        static string Hash(string path)
        {
            using var sha = SHA256.Create();
            using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            return Convert.ToBase64String(sha.ComputeHash(fs));
        }

        [Test] public void SQLite_리더는_sqlite3_와_같은_값을_읽는다()
        {
            var db = SqliteReader.Open(sample);
            var ch = db.Rows("character").Single();
            var e = J.Get(expected, "character");
            foreach (var kv in (System.Collections.Generic.Dictionary<string, object>)e)
            {
                var mine = ch[kv.Key];
                if (kv.Value is double d) Assert.AreEqual(d, Convert.ToDouble(mine), kv.Key);
                else Assert.AreEqual(kv.Value, mine, kv.Key);
            }
            var a = db.Rows("assessments");
            var ea = J.Arr(J.Get(expected, "assessments"));
            Assert.AreEqual(ea.Count, a.Count);
            for (int i = 0; i < ea.Count; i++)
            {
                Assert.AreEqual(J.Str(ea[i], "name"), a[i]["name"]);
                var sc = J.Get(ea[i], "score");
                if (sc == null) Assert.IsNull(a[i]["score"]);
                else Assert.AreEqual((double)sc, Convert.ToDouble(a[i]["score"]));
                Assert.AreEqual(J.Num(ea[i], "weight"), Convert.ToDouble(a[i]["weight"]));
            }
            var diary = db.Rows("diary");
            Assert.AreEqual(J.Num(expected, "diaryCount"), diary.Count); // interior 페이지를 따라간다
            Assert.AreEqual(J.Str(J.Get(expected, "diaryLast"), "text"), diary.Last()["text"]); // overflow 페이지를 붙인다
            Assert.AreEqual(J.Str(J.Get(expected, "diary7"), "text"), diary[6]["text"]);
        }

        [Test] public void SQLite_옛_행은_ALTER_로_붙은_열의_DEFAULT_값()
        {
            var rows = SqliteReader.Open(sample).Rows("legacy");
            var e = J.Arr(J.Get(expected, "legacy"));
            Assert.AreEqual(2, rows.Count);
            for (int i = 0; i < 2; i++)
            {
                Assert.AreEqual((long)J.Num(e[i], "id"), rows[i]["id"]);
                Assert.AreEqual(J.Str(e[i], "a"), rows[i]["a"]);
                Assert.AreEqual(J.Num(e[i], "b"), Convert.ToDouble(rows[i]["b"]));
                Assert.AreEqual(J.Str(e[i], "c"), rows[i]["c"]);
                Assert.AreEqual(J.Num(e[i], "d"), Convert.ToDouble(rows[i]["d"]));
            }
        }

        [Test] public void 데스크톱판에서_캐릭터와_성적을_가져온다()
        {
            string before = Hash(sample);
            var time = File.GetLastWriteTimeUtc(sample);
            var r = Importers.FromFile(sample);
            Assert.AreEqual("desktop", r.Source);
            var c = r.Data.Character;
            Assert.AreEqual("잼 \"별\" '빛'", c.Name);
            Assert.AreEqual(1460, c.Xp);
            CollectionAssert.AreEqual(new[] { 95, 60, 7, 70 }, c.Stats);
            Assert.AreEqual(35, c.Fatigue);
            Assert.AreEqual(73, c.Turn);
            Assert.AreEqual("[S] 한빛대학교", c.University);
            Assert.AreEqual("male-c", r.Data.Look);
            Assert.AreEqual(3, r.Data.Courses.Count);
            Assert.AreEqual("미적분학 (2026-1)", r.Data.Courses[0].Name);
            Assert.AreEqual("자료구조", r.Data.Courses[1].Name);
            Assert.AreEqual(2, r.Data.Courses[2].Credits);
            var mid = r.Data.Courses[0].Assessments[0];
            Assert.AreEqual(45.5, mid.Score);
            Assert.AreEqual(50, mid.MaxScore);
            Assert.AreEqual(30, mid.Weight);
            Assert.IsTrue(mid.XpGiven);
            Assert.IsNull(r.Data.Courses[0].Assessments[1].Score);
            Assert.AreEqual(88.25, r.Data.Courses[1].Assessments[1].Score);
            // 과목·평가 번호가 겹치지 않고 nextId 는 그 뒤
            var ids = r.Data.Courses.Select(x => x.Id).Concat(r.Data.Courses.SelectMany(x => x.Assessments.Select(a => a.Id))).ToList();
            Assert.AreEqual(ids.Count, ids.Distinct().Count());
            Assert.Greater(r.Data.NextId, ids.Max());
            Assert.AreEqual(401, r.Data.Diary.Count);
            Assert.AreEqual("2026-12-01", r.Data.Achievements["first_step"]);
            Assert.IsFalse(r.Data.Achievements.ContainsKey("unknown_key"));
            Assert.IsTrue(r.Data.Endings.ContainsKey("allrounder"));
            StringAssert.Contains("과목 3개", r.Summary);
            // 과목 총점이 웹판 규칙으로 계산된다
            var total = Rules.CourseTotal(r.Data.Courses[0].Assessments.Select(a => (a.Score, a.MaxScore, a.Weight)));
            Assert.AreEqual((45.5 / 50 * 30 + 20.0 / 20 * 30) / 60 * 100, total.Value, 1e-9);
            // 원본은 그대로
            Assert.AreEqual(before, Hash(sample));
            Assert.AreEqual(time, File.GetLastWriteTimeUtc(sample));
        }

        [Test] public void 가져온_판을_저장했다_다시_읽어도_같다()
        {
            var r = Importers.FromDesktopDb(sample);
            var folder = Path.Combine(Path.GetTempPath(), "liferpg-import-" + Guid.NewGuid().ToString("N"));
            try
            {
                var store = new SaveStore(folder);
                store.Save(r.Data);
                var back = store.Load().Data;
                Assert.AreEqual(r.Data.ToJson().Replace(r.Data.Meta.SavedAt, ""), back.ToJson().Replace(back.Meta.SavedAt, ""));
                Assert.AreEqual("desktop", back.Meta.Source);
            }
            finally { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
        }

        const string WebSave = "{\"version\":1,\"seed\":\"k3j9f0aa\",\"character\":{\"name\":\"하늘\",\"xp\":1320,\"stats\":{\"intel\":80,\"strength\":50,\"sense\":60,\"social\":55},\"fatigue\":0,\"turn\":66,\"university\":\"[A] 푸른숲대학교\",\"major\":\"컴퓨터공학과\",\"ending\":\"allrounder\"},\"look\":\"male-b\",\"coins\":120,\"courses\":[{\"id\":1,\"name\":\"선형대수\",\"credits\":3,\"assessments\":[{\"id\":2,\"name\":\"중간\",\"score\":88,\"maxScore\":100,\"weight\":40,\"xpGiven\":true}]}],\"nextId\":3,\"achievements\":{\"freshman\":\"2026-12-29\"}}";

        [Test] public void 웹판_저장_JSON_을_가져온다()
        {
            var r = Importers.FromWebJson(WebSave);
            Assert.AreEqual("web", r.Source);
            Assert.AreEqual("하늘", r.Data.Character.Name);
            Assert.AreEqual(1320, r.Data.Character.Xp);
            Assert.AreEqual("[A] 푸른숲대학교", r.Data.Character.University);
            Assert.AreEqual(88, r.Data.Courses[0].Assessments[0].Score);
            Assert.AreEqual(3, r.Data.NextId);
            Assert.AreEqual("web", r.Data.Meta.Source);
            Assert.AreEqual(2, r.Data.Version);
        }

        [Test] public void 웹판_localStorage_통째_내보내기도_받는다()
        {
            var wrapped = MiniJson.Serialize(new System.Collections.Generic.Dictionary<string, object> { [SaveData.WebSaveKey] = WebSave, ["other"] = "x" });
            var r = Importers.FromWebJson(wrapped);
            Assert.AreEqual("하늘", r.Data.Character.Name);
        }

        [Test] public void 파일에서_웹판_JSON_을_읽고_원본은_그대로()
        {
            var path = Path.Combine(Path.GetTempPath(), "liferpg-web-" + Guid.NewGuid().ToString("N") + ".json");
            File.WriteAllText(path, WebSave);
            try
            {
                string before = Hash(path);
                var r = Importers.FromFile(path);
                Assert.AreEqual("web", r.Source);
                Assert.AreEqual(before, Hash(path));
            }
            finally { File.Delete(path); }
        }

        [Test] public void 이상한_파일은_알아듣게_거절한다()
        {
            Assert.Throws<FormatException>(() => Importers.FromWebJson("{oops"));
            Assert.Throws<FormatException>(() => Importers.FromWebJson("{\"hello\": 1}"));
            Assert.Throws<SqliteException>(() => new SqliteReader(new byte[200]));
        }

        [Test] public void 가져오면_지금_저장의_업적_도감은_합친다()
        {
            var current = SaveData.FreshRun("지금");
            current.Achievements["rich"] = "2026-12-01";
            current.Volume = 0.3;
            var merged = Importers.MergeInto(current, Importers.FromWebJson(WebSave).Data);
            Assert.AreEqual("하늘", merged.Character.Name);
            Assert.IsTrue(merged.Achievements.ContainsKey("rich"));
            Assert.IsTrue(merged.Achievements.ContainsKey("freshman"));
            Assert.AreEqual(0.3, merged.Volume);
        }

        [Test] public void 이_컴퓨터의_데스크톱판_저장이_있으면_읽기만_해_본다()
        {
            var path = Importers.DesktopCandidates().First();
            if (!File.Exists(path)) Assert.Ignore("데스크톱판 저장이 없음: " + path);
            string before = Hash(path);
            var r = Importers.FromDesktopDb(path);
            Assert.IsNotNull(r.Data.Character);
            Assert.AreEqual(before, Hash(path));
        }
    }
}
