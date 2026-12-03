using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class BuildMac
{
    public static string Run()
    {
        if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone, BuildTarget.StandaloneOSX))
            return "macOS build support not installed";

        // Scene-level fog so URP keeps fog shader variants in the build (the game enables it at runtime).
        const string scenePath = "Assets/Scenes/Pinball.unity";
        var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Exponential;
        RenderSettings.fogDensity = 0.012f;
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);

        PlayerSettings.productName = "Pinpall";
        PlayerSettings.companyName = "Pinpall";
        PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
        PlayerSettings.defaultScreenWidth = 1600;
        PlayerSettings.defaultScreenHeight = 900;
        PlayerSettings.resizableWindow = true;
        PlayerSettings.runInBackground = true;
        AssetDatabase.SaveAssets();

        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { scenePath },
            locationPathName = "Builds/Pinpall.app",
            target = BuildTarget.StandaloneOSX,
            options = BuildOptions.None,
        });
        var s = report.summary;
        return $"result={s.result} size={s.totalSize / (1024 * 1024)}MB time={s.totalTime.TotalSeconds:F0}s errors={s.totalErrors} warnings={s.totalWarnings} path={s.outputPath}";
    }
}
