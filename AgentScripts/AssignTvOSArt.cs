// Edit mode: import Assets/AppIcons/*.png (from RenderTvOSArt.cs) and assign them as the tvOS
// layered app icon (back = table, front = title). No Top Shelf images (they added ~20 MB).
using UnityEditor.Build;
var tvos = NamedBuildTarget.tvOS;
AssetDatabase.Refresh();
Texture2D Load(string name, bool alpha)
{
    var path = $"Assets/AppIcons/{name}.png";
    var imp = (TextureImporter)AssetImporter.GetAtPath(path);
    if (imp == null) throw new System.Exception("missing " + path);
    imp.textureType = TextureImporterType.Default;
    imp.npotScale = TextureImporterNPOTScale.None;
    imp.mipmapEnabled = false;
    imp.alphaIsTransparency = alpha;
    imp.textureCompression = TextureImporterCompression.Uncompressed;
    imp.maxTextureSize = 8192;
    imp.SaveAndReimport();
    return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
}

var log = new System.Text.StringBuilder();
foreach (var kind in PlayerSettings.GetSupportedIconKinds(tvos))
{
    var icons = PlayerSettings.GetPlatformIcons(tvos, kind);
    foreach (var icon in icons)
    {
        string size = $"{icon.width}x{icon.height}";
        if (icon.maxLayerCount > 1)
            // Layer order is front-to-back; Apple requires the last (back) layer to be fully opaque.
            icon.SetTextures(Load($"tvos_icon_front_{size}", true), Load($"tvos_icon_back_{size}", false));
        else
            icon.SetTexture(null);   // Top Shelf: left empty to keep the app small
        log.AppendLine($"{kind} {size} layers={icon.layerCount}");
    }
    PlayerSettings.SetPlatformIcons(tvos, kind, icons);
}
AssetDatabase.SaveAssets();
return log.ToString();
