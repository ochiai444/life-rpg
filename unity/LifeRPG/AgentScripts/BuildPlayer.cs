// Windows 실행 파일 빌드: unity command script run --file AgentScripts/BuildPlayer.cs --entry BuildPlayer.Win --timeout 900
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class BuildPlayer
{
    // 더블클릭하면 그 이야기부터 바로 시작하는 파일들
    static readonly (string file, string id)[] Stories =
    {
        ("1 아기 - 비 오는 밤의 다섯 소리", "baby-main"), ("2 유치원 - 무너진 블록 성", "kinder-main"), ("3 초등 - 끊어진 밴드", "elementary-main"),
        ("4 중학 - 멈춘 노래", "middle-main"), ("5 고등 - 결승 전날", "high-main"), ("6 대학 - 벤치에서 묻다", "university-main"), ("7 에필로그 - 이번에는 내가 불을 켠다", "epilogue"),
    };

    static void StoryShortcuts()
    {
        string dir = System.IO.Directory.CreateDirectory("Build/Windows/이야기 바로 보기").FullName;
        foreach (var (file, id) in Stories)
            System.IO.File.WriteAllText($"{dir}/{file}.bat", $"@echo off\r\nstart \"\" \"%~dp0..\\LifeRPG.exe\" -story {id}\r\n", System.Text.Encoding.ASCII);
    }

    public static string Win()
    {
        PlayerSettings.companyName = "LifeRPG";
        PlayerSettings.productName = "LIFE RPG Night League";
        PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
        PlayerSettings.defaultScreenWidth = 1600;
        PlayerSettings.defaultScreenHeight = 900;
        PlayerSettings.resizableWindow = true;
        PlayerSettings.runInBackground = true;
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { "Assets/Scenes/Life.unity", "Assets/Scenes/Town.unity" }, // 본편이 첫 씬, 시즌 모드는 메뉴에서
            locationPathName = "Build/Windows/LifeRPG.exe",
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None,
        });
        var s = report.summary;
        if (s.result == BuildResult.Succeeded) StoryShortcuts();
        return $"{s.result} errors={s.totalErrors} size={s.totalSize / (1024 * 1024)}MB time={s.totalTime.TotalSeconds:0}s";
    }
}
