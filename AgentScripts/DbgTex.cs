var m = GameObject.Find("PlayfieldArt").GetComponent<Renderer>().sharedMaterial;
string Sample(Texture t)
{
    var rt = RenderTexture.GetTemporary(64, 128, 0, RenderTextureFormat.ARGB32);
    Graphics.Blit(t, rt);
    var prev = RenderTexture.active; RenderTexture.active = rt;
    var tex = new Texture2D(64, 128, TextureFormat.RGBA32, false);
    tex.ReadPixels(new Rect(0, 0, 64, 128), 0, 0); tex.Apply();
    RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt);
    Color sum = Color.black; foreach (var c in tex.GetPixels()) sum += c;
    return (sum / (64 * 128)).ToString();
}
var a = Sample(m.GetTexture("_BaseMap"));
var e = Sample(m.GetTexture("_EmissionMap"));
m.SetColor("_EmissionColor", Color.black);
return $"albedo avg={a} glow avg={e}";
