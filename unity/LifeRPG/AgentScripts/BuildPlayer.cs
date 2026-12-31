// Windows 실행 파일 빌드: unity command script run --file AgentScripts/BuildPlayer.cs --entry BuildPlayer.Win --timeout 900
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class BuildPlayer
{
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
        return $"{s.result} errors={s.totalErrors} size={s.totalSize / (1024 * 1024)}MB time={s.totalTime.TotalSeconds:0}s";
    }
}
