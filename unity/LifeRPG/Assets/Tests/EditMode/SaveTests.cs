// 저장: 웹판 저장 테스트 + 원자적 쓰기 · 백업 · 손상 · 버전 테스트
using System;
using System.IO;
using LifeRpg.Core;
using NUnit.Framework;

namespace LifeRpg.Tests
{
    public class SaveTests
    {
        string folder;
        SaveStore store;

        [SetUp] public void SetUp()
        {
            TestData.Load();
            folder = Path.Combine(Path.GetTempPath(), "liferpg-save-test-" + Guid.NewGuid().ToString("N"));
            store = new SaveStore(folder);
        }

        [TearDown] public void TearDown()
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
        }

        [Test] public void 저장하고_다시_읽는다()
        {
            var data = SaveData.FreshRun("하늘", "male-a");
            data.Coins = 42;
            data.Hearts["mom"] = 4;
            data.Courses.Add(new Course { Id = 1, Name = "미적분", Credits = 3, Assessments = { new Assessment { Id = 2, Name = "중간", Score = 45, MaxScore = 50, Weight = 30, XpGiven = true } } });
            data.Quests.List = Extras.QuestsForDay(2, StageKey.Kinder, data.Seed);
            store.Save(data);
            var r = store.Load();
            Assert.AreEqual(LoadStatus.Ok, r.Status);
            Assert.AreEqual(42, r.Data.Coins);
            Assert.AreEqual("하늘", r.Data.Character.Name);
            Assert.AreEqual(4, r.Data.Hearts["mom"]);
            Assert.AreEqual(45, r.Data.Courses[0].Assessments[0].Score);
            Assert.AreEqual(data.Seed, r.Data.Seed);
            Assert.AreEqual(MiniJson.Serialize(data.Quests.List.ConvertAll(SaveData.QuestToObject)), MiniJson.Serialize(r.Data.Quests.List.ConvertAll(SaveData.QuestToObject)));
            Assert.AreEqual(SaveData.CurrentVersion, r.Data.Version);
            StringAssert.Contains("\"version\": 2", File.ReadAllText(store.PathMain));
        }

        [Test] public void 두번째_저장부터_이전_저장이_백업으로_남는다()
        {
            var a = SaveData.FreshRun("하늘");
            a.Coins = 7;
            store.Save(a);
            a.Coins = 4;
            store.Save(a);
            Assert.IsTrue(File.Exists(store.PathBak));
            Assert.IsFalse(File.Exists(store.PathTmp));
            Assert.AreEqual(4, store.Load().Data.Coins);
            Assert.AreEqual(7, SaveData.FromJson(File.ReadAllText(store.PathBak)).Coins);
        }

        [Test] public void 쓰다가_꺼지면_tmp만_남고_기존_저장은_그대로()
        {
            var a = SaveData.FreshRun("하늘");
            a.Coins = 7;
            store.Save(a);
            File.WriteAllText(store.PathTmp, "{\"version\": 2, \"coi"); // 쓰다가 꺼진 흔적
            var r = store.Load();
            Assert.AreEqual(LoadStatus.Ok, r.Status);
            Assert.AreEqual(7, r.Data.Coins);
            a.Coins = 9;
            store.Save(a); // 남은 tmp 는 덮어쓴다
            Assert.AreEqual(9, store.Load().Data.Coins);
        }

        [Test] public void 본_파일이_깨지면_백업에서_읽는다()
        {
            var a = SaveData.FreshRun("하늘");
            a.Coins = 7;
            store.Save(a);
            a.Coins = 4;
            store.Save(a);
            File.WriteAllText(store.PathMain, "{\"version\": 2, \"pla");
            var r = store.Load();
            Assert.AreEqual(LoadStatus.FromBackup, r.Status);
            Assert.AreEqual(7, r.Data.Coins);
            Assert.IsNotEmpty(r.Message);
        }

        [Test] public void 둘_다_깨지면_빈_저장으로_시작하고_깨진_파일은_옮겨_둔다()
        {
            Directory.CreateDirectory(folder);
            File.WriteAllText(store.PathMain, "{oops");
            var r = store.Load();
            Assert.AreEqual(LoadStatus.Corrupt, r.Status);
            Assert.IsNull(r.Data.Character);
            Assert.IsFalse(File.Exists(store.PathMain));
            Assert.AreEqual(1, Directory.GetFiles(folder, "save.json.broken-*").Length);
        }

        [Test] public void 저장이_없으면_빈_저장()
        {
            var r = store.Load();
            Assert.AreEqual(LoadStatus.NoSave, r.Status);
            Assert.IsNull(r.Data.Character);
        }

        [Test] public void 더_새_버전의_저장은_거절하고_덮어쓰지_않는다()
        {
            Directory.CreateDirectory(folder);
            File.WriteAllText(store.PathMain, "{\"version\": 99, \"coins\": 5}");
            var r = store.Load();
            Assert.AreEqual(LoadStatus.TooNew, r.Status);
            Assert.IsFalse(r.CanWrite);
            StringAssert.Contains("version\": 99", File.ReadAllText(store.PathMain));
        }

        [Test] public void 웹판_v1_저장은_v2로_옮겨_읽는다()
        {
            var web = "{\"version\":1,\"seed\":\"k3j9f0aa\",\"character\":{\"name\":\"하늘\",\"xp\":240,\"stats\":{\"intel\":15,\"strength\":6,\"sense\":12,\"social\":5},\"fatigue\":30,\"turn\":12,\"university\":null,\"major\":null,\"ending\":null},\"look\":\"female-b\",\"coins\":55,\"hearts\":{\"mom\":3},\"achievements\":{\"first_step\":\"2026-01-01\"}}";
            var d = SaveData.FromJson(web);
            Assert.AreEqual(2, d.Version);
            Assert.AreEqual("web", d.Meta.Source);
            Assert.AreEqual(240, d.Character.Xp);
            Assert.AreEqual(15, d.Character[StatKey.Intel]);
            Assert.AreEqual("female-b", d.Look);
            Assert.AreEqual(55, d.Coins);
            Assert.AreEqual("2026-01-01", d.Achievements["first_step"]);
            // version 이 없으면 1 로 본다
            Assert.AreEqual("web", SaveData.FromJson("{\"coins\": 3}").Meta.Source);
        }

        [Test] public void 이상한_값은_고쳐서_읽는다()
        {
            var d = SaveData.FromJson("{\"character\":{\"name\":\"a\",\"xp\":10.7,\"stats\":{\"intel\":-5,\"strength\":\"x\"},\"fatigue\":500},\"coins\":\"many\"}");
            Assert.AreEqual(10, d.Character.Xp);
            Assert.AreEqual(0, d.Character[StatKey.Intel]);
            Assert.AreEqual(0, d.Character[StatKey.Strength]);
            Assert.AreEqual(100, d.Character.Fatigue);
            Assert.AreEqual(0, d.Coins);
        }

        [Test] public void 깨진_JSON_은_예외()
        {
            Assert.Throws<MiniJson.JsonException>(() => SaveData.FromJson("{oops"));
        }

        [Test] public void 새_게임을_해도_업적과_엔딩은_남는다()
        {
            var old = SaveData.FreshRun();
            old.Achievements["first_step"] = "2026-01-01";
            old.Endings["ordinary"] = "2026-01-01";
            old.Coins = 99;
            var run = SaveData.FreshRun("새", "female-b", old);
            Assert.IsTrue(run.Achievements.ContainsKey("first_step"));
            Assert.IsTrue(run.Endings.ContainsKey("ordinary"));
            Assert.AreEqual(0, run.Coins);
        }

        [Test] public void 카메라_시점과_마우스_설정을_저장하고_다시_읽는다()
        {
            var a = SaveData.FreshRun("하늘");
            a.Camera.View = CameraView.First;
            a.Camera.ZoomFar = 1.3;
            a.Camera.InvertY = true;
            a.Camera.StepSensitivity(1);
            store.Save(a);
            var c = store.Load().Data.Camera;
            Assert.AreEqual(CameraView.First, c.View);
            Assert.AreEqual(1.3, c.ZoomFar, 1e-9);
            Assert.AreEqual(1.2, c.Sensitivity, 1e-9);
            Assert.IsTrue(c.InvertY);
            // 새 게임을 해도 설정은 남고, 서로 다른 객체다
            var b = SaveData.FreshRun("새", "male-a", a);
            Assert.AreEqual(CameraView.First, b.Camera.View);
            Assert.AreNotSame(a.Camera, b.Camera);
        }

        [Test] public void 카메라_설정이_없는_예전_저장과_이상한_값은_기본값으로()
        {
            var old = SaveData.FreshRun("하늘");
            var o = old.ToObject();
            o["settings"] = new System.Collections.Generic.Dictionary<string, object> { ["volume"] = 0.4, ["muted"] = true };
            var d = SaveData.FromJson(MiniJson.Serialize(o));
            Assert.AreEqual("하늘", d.Character.Name);
            Assert.AreEqual(0.4, d.Volume, 1e-9);
            Assert.AreEqual(CameraView.Near, d.Camera.View);
            Assert.AreEqual(1, d.Camera.Sensitivity);
            Assert.IsFalse(d.Camera.InvertY);
            var bad = SaveData.FromJson("{\"settings\":{\"camera\":{\"view\":\"drone\",\"sensitivity\":999,\"zoomNear\":\"x\"}}}").Camera;
            Assert.AreEqual(CameraView.Near, bad.View);
            Assert.AreEqual(CameraPrefs.MaxSensitivity, bad.Sensitivity);
            Assert.AreEqual(1, bad.ZoomNear);
        }

        [Test] public void 없어진_2인칭으로_저장한_파일은_3인칭_가까이로_열린다()
        {
            var c = SaveData.FromJson("{\"settings\":{\"camera\":{\"view\":\"second\",\"zoomFar\":1.3,\"sensitivity\":1.4,\"invertY\":true}}}").Camera;
            Assert.AreEqual(CameraView.Near, c.View);
            Assert.AreEqual(1.3, c.ZoomFar, 1e-9);
            Assert.AreEqual(1.4, c.Sensitivity, 1e-9);
            Assert.IsTrue(c.InvertY);
            Assert.AreEqual("near", c.ToObject()["view"]);
        }

        [Test] public void 시점은_세_가지를_돌아_처음으로_온다()
        {
            var v = CameraView.Near;
            var seen = new System.Collections.Generic.List<CameraView>();
            for (int i = 0; i < 3; i++) { v = CameraPrefs.Next(v); seen.Add(v); }
            CollectionAssert.AreEqual(new[] { CameraView.Far, CameraView.First, CameraView.Near }, seen);
        }

        [Test] public void 학점은_1에서_30_정수()
        {
            Assert.AreEqual(3, SaveData.ParseCredits("3"));
            foreach (var bad in new[] { "0", "31", "2.5", "abc", "99999999999999999999" })
                Assert.Throws<ArgumentException>(() => SaveData.ParseCredits(bad), bad);
        }

        [Test] public void 숫자_입력()
        {
            Assert.AreEqual(45.5, SaveData.ParseNumber(" 45.5 ", "점수"));
            Assert.IsNull(SaveData.ParseNumber("", "점수", true));
            Assert.Throws<ArgumentException>(() => SaveData.ParseNumber("", "점수"));
            Assert.Throws<ArgumentException>(() => SaveData.ParseNumber("abc", "점수"));
        }

        [Test] public void 저장_JSON_은_한글과_특수문자를_그대로_되살린다()
        {
            var a = SaveData.FreshRun("하늘 \"별\" \\ 🌟\n");
            store.Save(a);
            Assert.AreEqual(a.Character.Name, store.Load().Data.Character.Name);
        }
    }
}
