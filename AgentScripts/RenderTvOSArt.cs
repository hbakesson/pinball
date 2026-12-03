// Play mode: renders the tvOS app icon layers and Top Shelf images from the live table into Assets/AppIcons/.
// Back layer = the lit table; front layer = transparent neon "PINPALL" title (parallax on Apple TV).
// Then run AssignTvOSArt.cs in Edit mode to import and assign them.
await Wait.Until(() => EditorApplication.isPlaying && PinballGame.I != null && Time.frameCount > 60, timeoutMs: 30000);
await Task.Delay(1500);   // let reflections and glows settle
const int TextLayer = 31;
var dir = System.IO.Path.Combine(Application.dataPath, "AppIcons");
System.IO.Directory.CreateDirectory(dir);

var camGo = new GameObject("ArtCam");
var cam = camGo.AddComponent<Camera>();
cam.enabled = false;
cam.cullingMask = ~(1 << TextLayer);
cam.clearFlags = CameraClearFlags.SolidColor;
cam.backgroundColor = Palette.Shadow;
var data = camGo.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
data.renderPostProcessing = true;
data.antialiasing = UnityEngine.Rendering.Universal.AntialiasingMode.SubpixelMorphologicalAntiAliasing;

var textCamGo = new GameObject("ArtTextCam");
var tcam = textCamGo.AddComponent<Camera>();
tcam.enabled = false;
tcam.cullingMask = 1 << TextLayer;
tcam.clearFlags = CameraClearFlags.SolidColor;
tcam.backgroundColor = new Color(0f, 0f, 0f, 0f);
tcam.orthographic = true;
tcam.transform.position = new Vector3(500f, 0f, -10f);
textCamGo.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>().renderPostProcessing = false;

var textGo = new GameObject("ArtTitle") { layer = TextLayer };
textGo.transform.position = new Vector3(500f, 0f, 0f);
var tmp = textGo.AddComponent<TMPro.TextMeshPro>();
tmp.text = "PINPALL";
tmp.fontStyle = TMPro.FontStyles.Bold | TMPro.FontStyles.Italic;
tmp.alignment = TMPro.TextAlignmentOptions.Center;
tmp.characterSpacing = 6f;
tmp.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
tmp.color = Color.white;
tmp.enableVertexGradient = true;
tmp.colorGradient = new TMPro.VertexGradient(Palette.Accent, Palette.Accent, Palette.Secondary, Palette.Secondary);
var fm = tmp.fontMaterial;   // instance: dark outline so the title reads over the table
fm.EnableKeyword("OUTLINE_ON");
fm.SetColor(TMPro.ShaderUtilities.ID_OutlineColor, Palette.Shadow);
fm.SetFloat(TMPro.ShaderUtilities.ID_OutlineWidth, 0.25f);
tmp.fontMaterial = fm;

Texture2D Render(Camera c, int w, int h, bool alpha)
{
    var rt = RenderTexture.GetTemporary(w, h, 24, alpha ? RenderTextureFormat.ARGB32 : RenderTextureFormat.DefaultHDR);
    c.targetTexture = rt;
    c.aspect = (float)w / h;
    c.Render();
    c.targetTexture = null;
    RenderTexture ldr = rt;
    if (!alpha)
    {
        ldr = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        Graphics.Blit(rt, ldr);
    }
    var prev = RenderTexture.active;
    RenderTexture.active = ldr;
    var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
    tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
    tex.Apply();
    RenderTexture.active = prev;
    if (ldr != rt) RenderTexture.ReleaseTemporary(ldr);
    RenderTexture.ReleaseTemporary(rt);
    if (!alpha) { var px = tex.GetPixels32(); for (int i = 0; i < px.Length; i++) px[i].a = 255; tex.SetPixels32(px); tex.Apply(); }
    return tex;
}

void Pose(Vector3 pos, Vector3 look, float fov) { cam.transform.position = pos; cam.transform.LookAt(look); cam.fieldOfView = fov; }

Texture2D Title(int w, int h, float heightFrac)
{
    tcam.orthographicSize = 5f;
    float worldH = 10f, worldW = worldH * w / h;
    tmp.fontSize = 10f;
    tmp.rectTransform.sizeDelta = new Vector2(worldW * 2f, worldH);
    tmp.ForceMeshUpdate();
    var b = tmp.textBounds.size;
    float k = Mathf.Min(worldH * heightFrac / Mathf.Max(b.y, 0.01f), worldW * 0.86f / Mathf.Max(b.x, 0.01f));
    tmp.fontSize = 10f * k;
    tmp.ForceMeshUpdate();
    return Render(tcam, w, h, true);
}

static Texture2D Over(Texture2D back, Texture2D front)
{
    var a = back.GetPixels(); var f = front.GetPixels();
    for (int i = 0; i < a.Length; i++) { var c = f[i]; a[i] = Color.Lerp(a[i], new Color(c.r, c.g, c.b, 1f), c.a); }
    var t = new Texture2D(back.width, back.height, TextureFormat.RGBA32, false);
    t.SetPixels(a); t.Apply(); return t;
}

void Save(Texture2D t, string name) => System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir, name + ".png"), t.EncodeToPNG());

var log = new System.Text.StringBuilder();
// App icon (5:3): low, close look up the playfield at the bumpers.
foreach (var (w, h) in new[] { (1280, 768), (800, 480), (400, 240) })
{
    Pose(new Vector3(0f, 9.5f, -4.5f), new Vector3(0f, 0f, 3.6f), 40f);
    Save(Render(cam, w, h, false), $"tvos_icon_back_{w}x{h}");
    Save(Title(w, h, 0.34f), $"tvos_icon_front_{w}x{h}");
    log.AppendLine($"icon {w}x{h}");
}
// Top Shelf (wide): whole table from the side, title composited on.
foreach (var (w, h) in new[] { (1920, 720), (3840, 1440), (2320, 720), (4640, 1440) })
{
    Pose(new Vector3(-13f, 9f, -2f), new Vector3(0.5f, 0f, 0.5f), 48f);
    var back = Render(cam, w, h, false);
    Save(Over(back, Title(w, h, 0.3f)), $"tvos_topshelf_{w}x{h}");
    log.AppendLine($"topshelf {w}x{h}");
}
Object.Destroy(camGo); Object.Destroy(textCamGo); Object.Destroy(textGo);
return log.ToString();
