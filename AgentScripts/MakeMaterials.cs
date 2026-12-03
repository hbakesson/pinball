using UnityEditor;
using UnityEngine;

public static class MakeMaterials
{
    public static string Run()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets", "Resources");
        var lit = new Material(UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline.defaultMaterial) { name = "PinpallLit" };
        lit.EnableKeyword("_EMISSION");
        lit.SetColor("_EmissionColor", Color.black);
        lit.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        AssetDatabase.CreateAsset(lit, "Assets/Resources/PinpallLit.mat");
        var part = new Material(Shader.Find("Sprites/Default")) { name = "PinpallParticle" };
        AssetDatabase.CreateAsset(part, "Assets/Resources/PinpallParticle.mat");
        AssetDatabase.SaveAssets();
        return $"lit shader={lit.shader.name} emission={lit.IsKeywordEnabled("_EMISSION")} particle shader={part.shader.name}";
    }
}
