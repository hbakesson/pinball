// Exports the Apple TV Xcode project to atv_build (open Unity-iPhone.xcodeproj, pick your team, Run).
// Switches the Editor to tvOS for the build and back to macOS afterwards.
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;

const string scenePath = "Assets/Scenes/Pinball.unity";
const string bundleId = "com.hbakesson.pinpall";
if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.tvOS, BuildTarget.tvOS))
    return "tvOS Build Support not installed";

// Scene-level fog so URP keeps the fog shader variants (the game enables fog at runtime).
var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
RenderSettings.fog = true;
RenderSettings.fogMode = FogMode.Exponential;
RenderSettings.fogDensity = 0.012f;
RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
EditorSceneManager.MarkSceneDirty(scene);
EditorSceneManager.SaveScene(scene);

PlayerSettings.productName = "Pinpall";
PlayerSettings.companyName = "Pinpall";
PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.tvOS, bundleId);
PlayerSettings.tvOS.sdkVersion = tvOSSdkVersion.Device;
PlayerSettings.tvOS.requireExtendedGameController = false;   // the Siri Remote alone can play
PlayerSettings.iOS.appleEnableAutomaticSigning = true;        // Xcode signs once a team is picked
PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.tvOS, ManagedStrippingLevel.High); // smaller app
PlayerSettings.stripEngineCode = true;
AssetDatabase.SaveAssets();

var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
{
    scenes = new[] { scenePath },
    locationPathName = "atv_build",
    target = BuildTarget.tvOS,
    targetGroup = BuildTargetGroup.tvOS,
    options = BuildOptions.None,
});
var s = report.summary;
string result = $"result={s.result} time={s.totalTime.TotalSeconds:F0}s errors={s.totalErrors} warnings={s.totalWarnings} path={s.outputPath}";
if (s.result != BuildResult.Succeeded)
    foreach (var step in report.steps)
        foreach (var m in step.messages)
            if (m.type == LogType.Error || m.type == LogType.Exception) result += "\n" + m.content;

EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Standalone, BuildTarget.StandaloneOSX);
return result;
