using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class SetupScene
{
    public static string Run()
    {
        const string path = "Assets/Scenes/Pinball.unity";
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var go = new GameObject("PinballGame");
        go.AddComponent<PinballGame>();
        EditorSceneManager.SaveScene(scene, path);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(path, true) };

        // Desktop quality tier, HDR on for bloom.
        var names = QualitySettings.names;
        int pc = System.Array.FindIndex(names, n => n.ToLower().Contains("pc") || n.ToLower().Contains("high"));
        if (pc >= 0) QualitySettings.SetQualityLevel(pc, true);
        var urp = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
        return $"scene={path} quality={string.Join(",", names)} active={QualitySettings.names[QualitySettings.GetQualityLevel()]} urp={urp?.name} hdr={urp?.supportsHDR}";
    }
}
