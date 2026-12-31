// 본편 카메라를 바로 해 보기 · 검사 (에디터 Play 모드에서만, Life 씬):
//   unity command editor.playmode start --project-path .
//   unity command script run --file AgentScripts/TryCamera.cs --entry TryCamera.Go --args '["high","near"]' --project-path .
// 시기: baby kinder elementary middle high university, 시점: near far first second
// 원래 저장(save.json)은 건드리지 않는다: 이 판은 임시 폴더(Temp/life-camera-save)에 저장한다.
using System.IO;
using System.Threading.Tasks;
using LifeRpg.Core;
using UnityEngine;

public static class TryCamera
{
    public static async Task<string> Go(string stage = "high", string view = "near", string look = "male-a")
    {
        if (!Application.isPlaying) return "Play 모드에서 실행하세요: unity command editor.playmode start";
        var g = LifeGame.I;
        if (!g) return "본편(Life 씬)이 아니에요";
        UseTempSave(g);
        var save = SaveData.FreshRun("카메라 체험", look, null, new System.Random(7));
        int i = System.Array.FindIndex(new[] { "baby", "kinder", "elementary", "middle", "high", "university" }, s => s == stage);
        if (i < 0) return "없는 시기: " + stage;
        while ((int)Rules.StageOf(save.Character).Key < i && save.Character.Xp < 100000) save.Character.Xp += Rules.XpPerLevel;
        int v = System.Array.IndexOf(CameraPrefs.Ids, view);
        if (v < 0) return "없는 시점: " + view;
        save.Camera.View = (CameraView)v;
        g.Begin(save);
        await Task.Delay(700);
        while (g.CardsOpen) { g.NextCard(); await Task.Delay(100); }
        return $"준비됨: {g.Session.Stage.Name} Lv.{Rules.Level(g.Session.C)}, {CameraPrefs.Names[v]}. 저장: {g.Store.PathMain}";
    }

    public static void UseTempSave(LifeGame g)
    {
        string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Temp", "life-camera-save"));
        typeof(LifeGame).GetProperty(nameof(LifeGame.Store)).SetValue(g, new SaveStore(dir));
    }
}
