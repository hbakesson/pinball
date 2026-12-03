using UnityEditor;
using UnityEngine;

// Material templates in Resources keep the needed URP shader variants in player builds.
public static class MakeMaterials
{
    public static string Run()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets", "Resources");
        var def = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline.defaultMaterial;
        string made = "";
        if (!AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/PinpallLit.mat"))
        {
            var lit = new Material(def) { name = "PinpallLit" };
            lit.EnableKeyword("_EMISSION");
            lit.SetColor("_EmissionColor", Color.black);
            AssetDatabase.CreateAsset(lit, "Assets/Resources/PinpallLit.mat");
            made += "lit ";
        }
        if (!AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/PinpallLitNormal.mat"))
        {
            var n = new Material(def) { name = "PinpallLitNormal" };
            n.EnableKeyword("_EMISSION");
            n.EnableKeyword("_NORMALMAP");
            n.SetColor("_EmissionColor", Color.black);
            n.SetTexture("_BumpMap", Texture2D.normalTexture);
            AssetDatabase.CreateAsset(n, "Assets/Resources/PinpallLitNormal.mat");
            made += "litNormal ";
        }
        if (!AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/PinpallParticle.mat"))
        {
            AssetDatabase.CreateAsset(new Material(Shader.Find("Sprites/Default")) { name = "PinpallParticle" }, "Assets/Resources/PinpallParticle.mat");
            made += "particle ";
        }
        AssetDatabase.SaveAssets();
        return "created: " + (made == "" ? "nothing" : made);
    }
}
