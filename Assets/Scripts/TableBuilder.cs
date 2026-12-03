using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

// Builds the whole pinball table from code. Table space: playfield surface at y = 0,
// x in [-5, 5] (plunger lane x in [4.2, 5]), z in [-10.3, 10] (player end at -Z).
public class TableBuilder
{
    public const float WallHeight = 0.7f;
    public static readonly Vector3 BallSpawn = new(4.64f, 0.26f, -9.6f);

    public Transform Root;
    public Plunger Plunger;
    public readonly List<Rollover> Rollovers = new();
    public readonly List<Glow> AmbientGlows = new();
    public readonly List<DropTarget> DropTargets = new();
    public Glow RampLamp;
    public readonly List<Glow> TargetLamps = new();
    public Vector3[] HabitrailPath;

    PhysicsMaterial wallPhys, flipperPhys, floorPhys;
    readonly Dictionary<string, Material> mats = new();
    static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

    // Templates live in Resources so player builds keep the shader variants (emission, particles).
    static Material litTemplate, litNormalTemplate, particleTemplate;
    static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
    static readonly int BumpMapId = Shader.PropertyToID("_BumpMap");
    static readonly int EmissionMapId = Shader.PropertyToID("_EmissionMap");

    // Lit material with textures. Uses the normal-mapped template so builds keep that variant.
    public static Material NewTextured(Color baseColor, float smoothness, float metallic, Texture baseMap, Texture normal,
        Vector2 tiling, float normalScale = 1f, Texture emissionMap = null, Color? emission = null)
    {
        if (!litNormalTemplate) litNormalTemplate = Resources.Load<Material>("PinpallLitNormal");
        var m = NewLit(baseColor, smoothness, metallic, emission ?? Color.black);
        if (normal && litNormalTemplate) m.CopyPropertiesFromMaterial(litNormalTemplate);
        m.SetColor(BaseColorId, baseColor);
        m.SetFloat("_Smoothness", smoothness);
        m.SetFloat("_Metallic", metallic);
        m.EnableKeyword("_EMISSION");
        m.SetColor(EmissionId, emission ?? Color.black);
        if (baseMap) { m.SetTexture(BaseMapId, baseMap); m.SetTextureScale(BaseMapId, tiling); }
        if (normal)
        {
            m.EnableKeyword("_NORMALMAP");
            m.SetTexture(BumpMapId, normal);
            m.SetFloat("_BumpScale", normalScale);
        }
        if (emissionMap) m.SetTexture(EmissionMapId, emissionMap);
        return m;
    }

    public static Material NewParticleMaterial()
    {
        if (!particleTemplate) particleTemplate = Resources.Load<Material>("PinpallParticle");
        var m = particleTemplate ? new Material(particleTemplate) : new Material(Shader.Find("Sprites/Default"));
        m.mainTexture = ProceduralTextures.SoftDot;   // round, soft particles instead of squares
        return m;
    }

    public static Material NewLit(Color baseColor, float smoothness = 0.5f, float metallic = 0f, Color? emission = null)
    {
        if (!litTemplate) litTemplate = Resources.Load<Material>("PinpallLit");
        var src = litTemplate ? litTemplate : GraphicsSettings.currentRenderPipeline ? GraphicsSettings.currentRenderPipeline.defaultMaterial : null;
        var m = src ? new Material(src) : new Material(Shader.Find("Universal Render Pipeline/Lit"));
        m.SetColor(BaseColorId, baseColor);
        m.SetFloat("_Smoothness", smoothness);
        m.SetFloat("_Metallic", metallic);
        if (emission.HasValue)
        {
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            m.SetColor(EmissionId, emission.Value);
        }
        else
        {
            m.DisableKeyword("_EMISSION");
            m.SetColor(EmissionId, Color.black);
        }
        return m;
    }

    Material Mat(string key, Color c, float smooth = 0.5f, float metal = 0f, Color? emission = null)
    {
        if (mats.TryGetValue(key, out var m)) return m;
        switch (key)
        {
            // Structural pieces: anodized brushed metal in the rail color.
            case "wall": case "post": case "joint": case "slingBack": case "bumperBody":
                m = NewTextured(Palette.Rails * 1.35f, 0.78f, 0.85f, ProceduralTextures.BrushedAlbedo, ProceduralTextures.BrushedNormal, new Vector2(1f, 6f), 0.6f);
                break;
            // Cabinet body: dark carbon fibre with a clear-coat sheen.
            case "cabinet":
                m = NewTextured(Palette.Rails * 0.9f, 0.82f, 0.35f, ProceduralTextures.CarbonAlbedo, ProceduralTextures.CarbonNormal, new Vector2(10f, 10f), 0.8f);
                break;
            default:
                m = NewLit(c, smooth, metal, emission);
                break;
        }
        mats[key] = m;
        return m;
    }

    public void Build(Transform parent)
    {
        Root = new GameObject("Table").transform;
        Root.SetParent(parent, false);

        wallPhys = new PhysicsMaterial("Wall") { bounciness = 0.45f, dynamicFriction = 0.05f, staticFriction = 0.05f, bounceCombine = PhysicsMaterialCombine.Maximum, frictionCombine = PhysicsMaterialCombine.Minimum };
        floorPhys = new PhysicsMaterial("Floor") { bounciness = 0f, dynamicFriction = 0.02f, staticFriction = 0.02f, bounceCombine = PhysicsMaterialCombine.Minimum, frictionCombine = PhysicsMaterialCombine.Minimum };
        flipperPhys = new PhysicsMaterial("Flipper") { bounciness = 0.15f, dynamicFriction = 0.25f, staticFriction = 0.25f, bounceCombine = PhysicsMaterialCombine.Average, frictionCombine = PhysicsMaterialCombine.Average };

        BuildCabinet();
        BuildPlayfieldArt();
        BuildWalls();
        BuildSlingshots();
        BuildBumpers();
        BuildTopLanes();
        BuildFlippers();
        BuildPlungerAndDrain();
        BuildCenterPost();
        BuildRamp();
        BuildSpinner();
        BuildDropTargets();
        BuildGlass();
    }

    // ---------------- structure ----------------

    void BuildCabinet()
    {
        // Playfield surface
        var floor = Box("Playfield", new Vector3(0f, -0.1f, -0.15f), new Vector3(10.4f, 0.2f, 20.6f), Mat("cabinet", Palette.Rails));
        floor.GetComponent<Collider>().sharedMaterial = floorPhys;
        BuildPlayfieldSurface();

        // Cabinet body + side rails framing the table
        var body = Mat("cabinet", Palette.Rails, 0.35f, 0.2f);
        Destroy(Box("CabinetBase", new Vector3(0f, -0.9f, -0.15f), new Vector3(11.6f, 1.4f, 21.8f), body));
        Destroy(Box("RailL", new Vector3(-5.6f, 0.25f, -0.15f), new Vector3(0.8f, 1.2f, 21.8f), body));
        Destroy(Box("RailR", new Vector3(5.6f, 0.25f, -0.15f), new Vector3(0.8f, 1.2f, 21.8f), body));
        Destroy(Box("RailBottom", new Vector3(0f, 0.25f, -10.85f), new Vector3(12f, 1.2f, 0.7f), body));

        // Rail glow strips along the cabinet edges
        var glowMat = NewLit(Palette.Shadow, 0.5f, 0f, Palette.Primary);
        foreach (var x in new[] { -5.6f, 5.6f })
        {
            var strip = Tube("RailGlow", new Vector3(x, 0.88f, -11f), new Vector3(x, 0.88f, 10.6f), 0.07f, glowMat);
            AddGlow(strip, glowMat, Palette.Primary, 1.6f, ambient: true);
        }

        // Chrome lockdown bar across the front and chrome side trims
        var chrome = NewLit(Palette.Light, 0.96f, 1f);
        Tube("LockdownBar", new Vector3(-6f, 0.92f, -10.85f), new Vector3(6f, 0.92f, -10.85f), 0.28f, chrome);
        foreach (var x in new[] { -6.02f, 6.02f })
            Tube("SideTrim", new Vector3(x, 0.55f, -11.05f), new Vector3(x, 0.55f, 10.75f), 0.08f, chrome);

        // Cabinet side art: two gradient neon stripes per side
        foreach (var x in new[] { -6.01f, 6.01f })
        {
            var s1 = NewLit(Palette.Shadow, 0.6f, 0f, Palette.Secondary * 0.9f);
            var s2 = NewLit(Palette.Shadow, 0.6f, 0f, Palette.Primary * 0.7f);
            Destroy(Box("SideArtA", new Vector3(x, -0.35f, -0.15f), new Vector3(0.02f, 0.12f, 21.4f), s1));
            Destroy(Box("SideArtB", new Vector3(x, -0.6f, -0.15f), new Vector3(0.02f, 0.05f, 21.4f), s2));
        }

        BuildArcadeRoom();

        // Backbox with the marquee
        Destroy(Box("Backbox", new Vector3(0f, 2.2f, 11.3f), new Vector3(11.6f, 4.6f, 1.2f), body));
        var marqueeMat = NewLit(Palette.Shadow, 0.9f, 0f, Palette.Props * 0.4f);
        Destroy(Box("MarqueePanel", new Vector3(0f, 2.6f, 10.68f), new Vector3(10.4f, 3.2f, 0.05f), marqueeMat));

        var title = new GameObject("MarqueeText").AddComponent<TextMeshPro>();
        title.transform.SetParent(Root, false);
        title.transform.localPosition = new Vector3(0f, 2.75f, 10.6f);
        title.transform.localRotation = Quaternion.Euler(0f, 0f, 0f);
        title.text = "PINPALL";
        title.fontSize = 16f;
        title.fontStyle = FontStyles.Bold | FontStyles.Italic;
        title.characterSpacing = 6f;
        title.alignment = TextAlignmentOptions.Center;
        title.rectTransform.sizeDelta = new Vector2(10f, 3f);
        title.color = Palette.Accent;
        title.outlineWidth = 0.2f;
        title.outlineColor = Palette.Secondary;

        // Floor under the cabinet
        var groundMat = NewTextured(Palette.Shadow * 1.4f, 0.7f, 0.2f, ProceduralTextures.CarbonAlbedo, ProceduralTextures.CarbonNormal, new Vector2(60f, 60f), 0.4f);
        Destroy(Box("Ground", new Vector3(0f, -1.7f, 0f), new Vector3(80f, 0.2f, 80f), groundMat));
    }

    // The painted playfield: a quad carrying the procedural art, with its line work as an emission map.
    void BuildPlayfieldSurface()
    {
        var go = new GameObject("PlayfieldArt");
        go.transform.SetParent(Root, false);
        var m = new Mesh();
        float x0 = ProceduralTextures.MinX, x1 = ProceduralTextures.MaxX, z0 = ProceduralTextures.MinZ, z1 = ProceduralTextures.MaxZ;
        m.vertices = new[] { new Vector3(x0, 0.0008f, z0), new Vector3(x1, 0.0008f, z0), new Vector3(x1, 0.0008f, z1), new Vector3(x0, 0.0008f, z1) };
        m.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
        m.triangles = new[] { 0, 2, 1, 0, 3, 2 };
        m.RecalculateNormals();
        m.RecalculateTangents();
        m.RecalculateBounds();
        go.AddComponent<MeshFilter>().sharedMesh = m;
        var mat = NewTextured(Color.white, 0.93f, 0.05f, ProceduralTextures.PlayfieldAlbedo, null, Vector2.one,
            emissionMap: ProceduralTextures.PlayfieldGlow, emission: Color.white * 1.15f);
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;

        // Flat logo printed on the playfield
        var logo = new GameObject("PlayfieldLogo").AddComponent<TextMeshPro>();
        logo.transform.SetParent(Root, false);
        logo.transform.localPosition = new Vector3(-0.15f, 0.004f, 0.6f);
        logo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        logo.text = "PINPALL";
        logo.fontSize = 9f;
        logo.fontStyle = FontStyles.Bold | FontStyles.Italic;
        logo.characterSpacing = 8f;
        logo.alignment = TextAlignmentOptions.Center;
        logo.rectTransform.sizeDelta = new Vector2(6f, 1.6f);
        logo.color = Palette.WithAlpha(Palette.Secondary, 0.55f);
        logo.outlineWidth = 0.25f;
        logo.outlineColor = Palette.WithAlpha(Palette.Accent, 0.5f);
    }

    // A dim arcade around the cabinet: back wall with neon tubes and neighbouring cabinet silhouettes,
    // all fogged and soft-focused so the table stays the hero.
    void BuildArcadeRoom()
    {
        var wallMat = NewTextured(Palette.Shadow * 1.6f, 0.4f, 0.1f, ProceduralTextures.CarbonAlbedo, ProceduralTextures.CarbonNormal, new Vector2(30f, 8f), 0.3f);
        Destroy(Box("BackWall", new Vector3(0f, 6f, 26f), new Vector3(80f, 16f, 0.5f), wallMat));
        Destroy(Box("SideWallL", new Vector3(-24f, 6f, 0f), new Vector3(0.5f, 16f, 60f), wallMat));
        Destroy(Box("SideWallR", new Vector3(24f, 6f, 0f), new Vector3(0.5f, 16f, 60f), wallMat));

        var colors = new[] { Palette.Primary, Palette.Secondary, Palette.Props, Palette.Accent };
        for (int i = 0; i < 7; i++)
        {
            float x = -18f + i * 6f;
            var c = colors[i % colors.Length];
            var tm = NewLit(Palette.Shadow, 0.5f, 0f, c * 2.2f);
            Tube("NeonTube", new Vector3(x, 1.5f, 25.6f), new Vector3(x, 10f, 25.6f), 0.18f, tm);
        }
        var bar = NewLit(Palette.Shadow, 0.5f, 0f, Palette.Secondary * 1.6f);
        Tube("NeonBar", new Vector3(-22f, 11f, 25.6f), new Vector3(22f, 11f, 25.6f), 0.14f, bar);
    }

    Light PointLight(Transform parent, Vector3 worldPos, Color c, float range)
    {
        var go = new GameObject("Lamp");
        go.transform.SetParent(parent, true);
        go.transform.position = Root.TransformPoint(worldPos);
        var l = go.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = c;
        l.range = range;
        l.intensity = 0.6f;
        l.shadows = LightShadows.None;
        return l;
    }

    // Cylinder from a to b (visual only).
    GameObject Tube(string name, Vector3 a, Vector3 b, float diameter, Material m)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        go.name = name;
        go.transform.SetParent(Root, false);
        var d = b - a;
        go.transform.localPosition = (a + b) * 0.5f;
        go.transform.localRotation = Quaternion.FromToRotation(Vector3.up, d.normalized);
        go.transform.localScale = new Vector3(diameter, d.magnitude * 0.5f, diameter);
        go.GetComponent<Renderer>().sharedMaterial = m;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        return go;
    }

    void BuildPlayfieldArt()
    {
        // Inlay rings under bumpers and chevrons pointing up-table: low emissive violet.
        var inlay = NewLit(Palette.Playfield, 0.9f, 0f, Palette.Props);
        foreach (var p in new[] { new Vector2(-1.5f, 3.3f), new Vector2(1.3f, 3.3f), new Vector2(-0.1f, 5.2f) })
        {
            var ring = Cyl("Inlay", new Vector3(p.x, 0.002f, p.y), 1.5f, 0.004f, inlay);
            Destroy(ring);
            AddGlow(ring, inlay, Palette.Props, 0.45f, ambient: true);
        }

        var chev = NewLit(Palette.Playfield, 0.9f, 0f, Palette.Secondary);
        for (int i = 0; i < 4; i++)
        {
            float z = -5.6f + i * 1.25f;
            foreach (var side in new[] { -1f, 1f })
            {
                var c = Box("Chevron", new Vector3(side * 0.28f - 0.1f, 0.003f, z), new Vector3(0.7f, 0.004f, 0.14f), chev);
                c.transform.localRotation = Quaternion.Euler(0f, side * 35f, 0f); // arms form a "^" pointing up-table
                Destroy(c);
                var g = AddGlow(c, chev, Palette.Secondary, 0.35f + i * 0.12f, ambient: true);
                g.decay = 4f;
            }
        }

        // Center "shoot again" lamp between the flippers
        var lamp = NewLit(Palette.Playfield, 0.9f, 0f, Palette.Accent);
        var l = Cyl("ShootAgainLamp", new Vector3(0f, 0.003f, -8.9f), 0.45f, 0.004f, lamp);
        Destroy(l);
        AddGlow(l, lamp, Palette.Accent, 0.3f, ambient: false).name = "ShootAgainLamp";
    }

    void BuildWalls()
    {
        var wall = Mat("wall", Palette.Rails, 0.6f, 0.3f);
        var cap = NewLit(Palette.Shadow, 0.5f, 0f, Palette.Primary);

        var outer = new List<Vector2> { new(-5.1f, -10.3f), new(-5.1f, 5f) };
        const int arcSegs = 22;
        for (int i = 1; i < arcSegs; i++)
        {
            float a = Mathf.PI - Mathf.PI * i / arcSegs;
            outer.Add(new Vector2(Mathf.Cos(a) * 5.1f, 5f + Mathf.Sin(a) * 5.1f));
        }
        outer.Add(new Vector2(5.1f, 5f));
        outer.Add(new Vector2(5.1f, -10.3f));
        Polyline("Outer", outer, 0.2f, wall, cap, Palette.Primary);

        Polyline("Bottom", new List<Vector2> { new(-5.1f, -10.3f), new(5.1f, -10.3f) }, 0.2f, wall, null, default);
        Polyline("LaneWall", new List<Vector2> { new(4.2f, -10.3f), new(4.2f, 4.3f) }, 0.15f, wall, cap, Palette.Primary);

        var guide = Mat("wall", Palette.Rails);
        var guideCap = NewLit(Palette.Shadow, 0.5f, 0f, Palette.Props);
        Polyline("GuideL", new List<Vector2> { new(-5.0f, -4.8f), new(-2.2f, -7.25f) }, 0.2f, guide, guideCap, Palette.Props);
        Polyline("GuideR", new List<Vector2> { new(4.2f, -4.8f), new(2.2f, -7.25f) }, 0.2f, guide, guideCap, Palette.Props);
    }

    void BuildSlingshots()
    {
        // Lower edges run parallel to the guides, leaving a ball-wide inlane that feeds the flippers.
        Sling("SlingL", new Vector2(-3.67f, -3.2f), new Vector2(-3.67f, -4.9f), new Vector2(-2.37f, -6.04f));
        Sling("SlingR", new Vector2(3.08f, -3.3f), new Vector2(3.08f, -4.9f), new Vector2(2.18f, -6.01f));
    }

    void Sling(string name, Vector2 a, Vector2 b, Vector2 c)
    {
        var back = Mat("slingBack", Palette.Rails, 0.6f, 0.3f);
        Polyline(name + "Back", new List<Vector2> { a, b, c }, 0.18f, back, null, default);

        // Kicker face a -> c
        var face = NewLit(Palette.Shadow, 0.6f, 0f, Palette.Secondary);
        var seg = Segment(name + "Kicker", a, c, 0.2f, WallHeight * 0.85f, face);
        seg.GetComponent<Collider>().sharedMaterial = wallPhys;
        var slingGlow = AddGlow(seg, face, Palette.Secondary, 1.4f, ambient: false);
        var mid = (a + c) * 0.5f;
        var dirN = new Vector2(-(c - a).normalized.y, (c - a).normalized.x);
        slingGlow.lamp = PointLight(Root, new Vector3(mid.x, 0.6f, mid.y), Palette.Secondary, 2.2f);
        slingGlow.lampScale = 0.4f;

        var dir = (c - a).normalized;
        var n = new Vector2(-dir.y, dir.x);
        var center = (a + b + c) / 3f;
        if (Vector2.Dot(n, (a + c) * 0.5f - center) < 0f) n = -n; // point away from the triangle
        var s = seg.AddComponent<Slingshot>();
        s.kickDir = new Vector3(n.x, 0f, n.y);

        // Triangle cap so it reads as a solid piece
        var capMat = Mat("slingCap", Palette.Rails, 0.7f, 0.2f);
        var capGo = new GameObject(name + "Cap");
        capGo.transform.SetParent(Root, false);
        capGo.AddComponent<MeshFilter>().sharedMesh = Prism(new[] { a, b, c }, WallHeight * 0.8f, WallHeight * 0.85f);
        capGo.AddComponent<MeshRenderer>().sharedMaterial = capMat;
    }

    void BuildBumpers()
    {
        var bodyMat = Mat("bumperBody", Palette.Rails, 0.7f, 0.5f);
        var positions = new[] { new Vector2(-1.5f, 3.3f), new Vector2(1.3f, 3.3f), new Vector2(-0.1f, 5.2f) };
        foreach (var p in positions)
        {
            var root = Cyl("PopBumper", new Vector3(p.x, 0.3f, p.y), 1.0f, 0.3f, bodyMat);
            root.GetComponent<Collider>().sharedMaterial = wallPhys;
            var capMat = NewLit(Palette.Shadow, 0.8f, 0f, Palette.Primary);
            var capGo = Cyl("Cap", Vector3.zero, 0.85f, 0.08f, capMat);
            capGo.transform.SetParent(root.transform, false);
            capGo.transform.localPosition = new Vector3(0f, 1.15f, 0f);
            capGo.transform.localScale = new Vector3(0.85f, 0.2f, 0.85f);
            Destroy(capGo);
            var capGlow = AddGlow(capGo, capMat, Palette.Primary, 1.8f, ambient: false);
            capGlow.lamp = PointLight(root.transform, new Vector3(p.x, 0.9f, p.y), Palette.Primary, 2.6f);
            capGlow.lampScale = 0.55f;

            var skirt = NewLit(Palette.Shadow, 0.8f, 0f, Palette.Secondary);
            var skirtGo = Cyl("Skirt", Vector3.zero, 1.15f, 0.02f, skirt);
            skirtGo.transform.SetParent(root.transform, false);
            skirtGo.transform.localPosition = new Vector3(0f, -0.9f, 0f);
            skirtGo.transform.localScale = new Vector3(1.15f, 0.05f, 1.15f);
            Destroy(skirtGo);
            AddGlow(skirtGo, skirt, Palette.Secondary, 0.9f, ambient: true);

            root.AddComponent<PopBumper>();
        }
    }

    void BuildTopLanes()
    {
        var post = Mat("post", Palette.Rails, 0.6f, 0.3f);
        var postCap = NewLit(Palette.Shadow, 0.5f, 0f, Palette.Props);
        foreach (var x in new[] { -1.8f, -0.6f, 0.6f, 1.8f })
            Polyline("LanePost", new List<Vector2> { new(x, 7.3f), new(x, 8.4f) }, 0.12f, post, postCap, Palette.Props);

        int i = 0;
        foreach (var x in new[] { -1.2f, 0f, 1.2f })
        {
            var lampMat = NewLit(Palette.Playfield, 0.9f, 0f, Palette.Accent);
            var lamp = Cyl("LaneLamp", new Vector3(x, 0.003f, 7.85f), 0.42f, 0.004f, lampMat);
            Destroy(lamp);
            var glow = AddGlow(lamp, lampMat, Palette.Accent, 0.25f, ambient: false);

            var trig = new GameObject("Rollover" + i);
            trig.transform.SetParent(Root, false);
            trig.transform.localPosition = new Vector3(x, 0.3f, 7.85f);
            var bc = trig.AddComponent<BoxCollider>();
            bc.isTrigger = true;
            bc.size = new Vector3(0.6f, 0.6f, 0.5f);
            var r = trig.AddComponent<Rollover>();
            r.index = i++;
            r.glow = glow;
            r.SetLit(false);
            Rollovers.Add(r);
        }
    }

    void BuildFlippers()
    {
        var mesh = FlipperMesh(1.8f, 0.26f, 0.12f, 0.04f, 0.42f);
        var mat = NewLit(Palette.Light, 0.85f, 0.2f, Palette.Secondary);
        foreach (var left in new[] { true, false })
        {
            var go = new GameObject(left ? "FlipperL" : "FlipperR");
            go.transform.SetParent(Root, false);
            go.transform.localPosition = new Vector3(left ? -1.95f : 1.95f, 0f, -7.45f);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            var mc = go.AddComponent<MeshCollider>();
            mc.sharedMesh = mesh;
            mc.convex = true;
            mc.sharedMaterial = flipperPhys;
            var rb = go.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            var f = go.AddComponent<Flipper>();
            f.isLeft = left;

            // Pivot cap
            var pivot = Cyl("Pivot", go.transform.position + Vector3.up * 0.44f, 0.22f, 0.03f, Mat("post", Palette.Rails));
            Destroy(pivot);
        }
    }

    // Easy-mode centre post: blocks straight-down-the-middle drains while the flippers rest.
    void BuildCenterPost()
    {
        var post = Cyl("CenterPost", new Vector3(0f, 0.3f, -8.55f), 0.28f, 0.3f, Mat("post", Palette.Rails));
        post.GetComponent<Collider>().sharedMaterial = wallPhys;
        var capMat = NewLit(Palette.Shadow, 0.6f, 0f, Palette.Accent);
        var cap = Cyl("CenterPostCap", new Vector3(0f, 0.62f, -8.55f), 0.3f, 0.03f, capMat);
        Destroy(cap);
        AddGlow(cap, capMat, Palette.Accent, 1.4f, ambient: true);
    }

    void BuildPlungerAndDrain()
    {
        var plungerGo = new GameObject("Plunger");
        plungerGo.transform.SetParent(Root, false);
        var rodMat = NewLit(Palette.Light, 0.9f, 0.6f, Palette.Secondary * 0.6f);
        var rod = Box("Rod", new Vector3(4.64f, 0.25f, -10.1f), new Vector3(0.3f, 0.3f, 0.2f), rodMat);
        rod.transform.SetParent(plungerGo.transform, true);
        rod.GetComponent<Collider>().sharedMaterial = wallPhys;
        Plunger = plungerGo.AddComponent<Plunger>();
        Plunger.rod = rod.transform;

        var drain = new GameObject("Drain");
        drain.transform.SetParent(Root, false);
        drain.transform.localPosition = new Vector3(-0.4f, 0.3f, -9.75f);
        var bc = drain.AddComponent<BoxCollider>();
        bc.isTrigger = true;
        bc.size = new Vector3(9.2f, 1f, 0.9f);
        drain.AddComponent<Drain>();
    }

    void BuildGlass()
    {
        var glass = new GameObject("Glass");
        glass.transform.SetParent(Root, false);
        glass.transform.localPosition = new Vector3(0f, 1.65f, 0f);
        var bc = glass.AddComponent<BoxCollider>();
        bc.size = new Vector3(10.4f, 0.1f, 21f);
    }

    // ---------------- ramp, spinner, drop targets ----------------

    // Raised ramp on the left: entrance at z = -0.5 facing the flippers, climbs to y = 1.0 at z = 4.6.
    // A trigger at the top hands the ball to a wire habitrail that drops it into the left inlane.
    void BuildRamp()
    {
        const float x0 = -3.6f, x1 = -2.35f, zStart = -0.5f, zEnd = 4.6f, top = 1.0f;
        var surfaceMat = NewLit(Palette.Rails, 0.85f, 0.3f, Palette.Primary * 0.15f);

        // Surface: a thin sloped mesh that starts just below the playfield so the ball rolls on smoothly.
        var surf = new GameObject("RampSurface");
        surf.transform.SetParent(Root, false);
        var m = new Mesh();
        m.vertices = new[]
        {
            new Vector3(x0, -0.02f, zStart - 0.15f), new Vector3(x1, -0.02f, zStart - 0.15f),
            new Vector3(x1, top, zEnd), new Vector3(x0, top, zEnd),
        };
        m.triangles = new[] { 0, 2, 1, 0, 3, 2 };
        m.RecalculateNormals();
        m.RecalculateBounds();
        surf.AddComponent<MeshFilter>().sharedMesh = m;
        surf.AddComponent<MeshRenderer>().sharedMaterial = surfaceMat;
        var mc = surf.AddComponent<MeshCollider>();
        mc.sharedMesh = m;
        mc.sharedMaterial = floorPhys;
        // underside so it reads solid from the title orbit
        var under = Box("RampSkirt", new Vector3((x0 + x1) * 0.5f, top * 0.5f - 0.02f, zEnd - 0.05f), new Vector3(x1 - x0, top, 0.1f), Mat("cabinet", Palette.Rails));
        Destroy(under);

        // Side rails (sloped walls) with glow caps
        var railMat = Mat("wall", Palette.Rails, 0.6f, 0.3f);
        var capMat = NewLit(Palette.Shadow, 0.5f, 0f, Palette.Primary);
        foreach (var x in new[] { x0 - 0.06f, x1 + 0.06f })
        {
            var a = new Vector3(x, 0f, zStart); var b = new Vector3(x, top, zEnd);
            var rail = SlopedBox("RampRail", a, b, 0.12f, 0.45f, railMat);
            rail.GetComponent<Collider>().sharedMaterial = wallPhys;
            var cap = SlopedBox("RampRailGlow", a + Vector3.up * 0.45f, b + Vector3.up * 0.45f, 0.06f, 0.04f, capMat);
            Destroy(cap);
        }
        var g = AddGlowShared(capMat, Palette.Primary);
        if (g) AmbientGlows.Add(g);

        // Glowing arrows printed on the ramp surface, pointing up the ramp
        var arrowMat = NewLit(Palette.Shadow, 0.8f, 0f, Palette.Accent);
        for (int i = 0; i < 3; i++)
        {
            float t = 0.25f + i * 0.22f;
            float z = Mathf.Lerp(zStart, zEnd, t), y = Mathf.Lerp(0f, top, t) + 0.012f;
            foreach (var side in new[] { -1f, 1f })
            {
                var arm = Box("RampArrow", new Vector3((x0 + x1) * 0.5f + side * 0.17f, y, z), new Vector3(0.45f, 0.01f, 0.08f), arrowMat);
                arm.transform.localRotation = Quaternion.Euler(-11.1f, 0f, 0f) * Quaternion.Euler(0f, side * 35f, 0f);
                Destroy(arm);
            }
        }
        var ag = AddGlow(new GameObject("RampArrowDriver"), arrowMat, Palette.Accent, 1.2f, ambient: true);
        ag.transform.SetParent(Root, false);

        // Back stop at the top so a too-hot shot can't fly off
        var stop = Box("RampStop", new Vector3((x0 + x1) * 0.5f, top + 0.25f, zEnd + 0.08f), new Vector3(x1 - x0 + 0.24f, 0.5f, 0.12f), railMat);
        stop.GetComponent<Collider>().sharedMaterial = wallPhys;

        var trig = new GameObject("RampTop");
        trig.transform.SetParent(Root, false);
        trig.transform.localPosition = new Vector3((x0 + x1) * 0.5f, top + 0.3f, zEnd - 0.5f);
        var bc = trig.AddComponent<BoxCollider>();
        bc.isTrigger = true;
        bc.size = new Vector3(x1 - x0, 0.6f, 0.5f);
        trig.AddComponent<RampTop>();

        // Entrance arrow lamp (lights when the ramp is lit for multiball / jackpot)
        var lampMat = NewLit(Palette.Playfield, 0.9f, 0f, Palette.Accent);
        var lamp = Box("RampLamp", new Vector3((x0 + x1) * 0.5f, 0.003f, zStart - 0.9f), new Vector3(0.5f, 0.004f, 0.5f), lampMat);
        lamp.transform.localRotation = Quaternion.Euler(0f, 45f, 0f);
        Destroy(lamp);
        RampLamp = AddGlow(lamp, lampMat, Palette.Accent, 0.25f, ambient: false);

        // Habitrail: from the ramp top, swing left over the orbit lane and down the left side, then drop
        // into the left inlane above the guide.
        HabitrailPath = new[]
        {
            new Vector3(-2.97f, top + 0.26f, zEnd - 0.45f),
            new Vector3(-3.3f, top + 0.35f, zEnd + 0.15f),
            new Vector3(-4.2f, top + 0.35f, zEnd + 0.1f),
            new Vector3(-4.62f, top + 0.3f, zEnd - 0.6f),
            new Vector3(-4.62f, 0.95f, 0f),
            new Vector3(-4.62f, 0.75f, -3.6f),
            new Vector3(-4.45f, 0.26f, -4.75f),
        };
        var wire = NewLit(Palette.Light, 0.95f, 0.9f, Palette.Primary * 0.25f);
        for (int i = 0; i < HabitrailPath.Length - 2; i++)
        {
            var a = HabitrailPath[i]; var b = HabitrailPath[i + 1];
            var side = Vector3.Cross(Vector3.up, (b - a).normalized).normalized * 0.22f;
            foreach (var o in new[] { side, -side, Vector3.down * 0.24f })
            {
                var w = SlopedBox("Wire", a + o, b + o, 0.04f, 0.04f, wire);
                w.transform.localPosition -= Vector3.up * 0.02f;
                Destroy(w);
            }
        }
    }

    void BuildSpinner()
    {
        // In the left orbit lane, between the side wall and the ramp's left rail.
        const float z = 1.2f, xL = -5.0f, xR = -3.72f;
        var post = Mat("post", Palette.Rails, 0.6f, 0.3f);
        foreach (var x in new[] { xL + 0.05f, xR - 0.05f })
            Destroy(Box("SpinnerPost", new Vector3(x, 0.55f, z), new Vector3(0.08f, 1.1f, 0.08f), post));
        Destroy(Box("SpinnerBar", new Vector3((xL + xR) * 0.5f, 1.08f, z), new Vector3(xR - xL, 0.06f, 0.08f), post));

        var spinner = new GameObject("Spinner");
        spinner.transform.SetParent(Root, false);
        spinner.transform.localPosition = new Vector3((xL + xR) * 0.5f, 0.3f, z);
        var bc = spinner.AddComponent<BoxCollider>();
        bc.isTrigger = true;
        bc.size = new Vector3(xR - xL, 0.6f, 0.3f);

        var pivot = new GameObject("Plate").transform;
        pivot.SetParent(spinner.transform, false);
        pivot.localPosition = new Vector3(0f, 0.75f, 0f);
        var plateMat = NewLit(Palette.Light, 0.95f, 0.8f, Palette.Primary * 0.6f);
        var plate = Box("PlateMesh", Vector3.zero, new Vector3(xR - xL - 0.2f, 0.4f, 0.03f), plateMat);
        plate.transform.SetParent(pivot, false);
        plate.transform.localPosition = new Vector3(0f, -0.22f, 0f);
        Destroy(plate);
        var sp = spinner.AddComponent<Spinner>();
        sp.plate = pivot;
    }

    void BuildDropTargets()
    {
        // Bank of three on the right, facing the playfield centre, with a backstop wall behind.
        var backMat = Mat("wall", Palette.Rails, 0.6f, 0.3f);
        var backCap = NewLit(Palette.Shadow, 0.5f, 0f, Palette.Props);
        Polyline("TargetBack", new List<Vector2> { new(3.95f, -1.0f), new(3.95f, 1.8f) }, 0.15f, backMat, backCap, Palette.Props);

        foreach (var z in new[] { -0.45f, 0.4f, 1.25f })
        {
            var mat = NewLit(Palette.Light, 0.8f, 0.2f, Palette.Secondary);
            var t = Box("DropTarget", new Vector3(3.68f, 0.3f, z), new Vector3(0.14f, 0.6f, 0.62f), mat);
            t.GetComponent<Collider>().sharedMaterial = wallPhys;
            AddGlow(t, mat, Palette.Secondary, 1.6f, ambient: false);
            var rb = t.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            DropTargets.Add(t.AddComponent<DropTarget>());

            // Insert lamp in front of each target: lit while the target is still standing (the goal).
            var lampMat = NewLit(Palette.Playfield, 0.9f, 0f, Palette.Secondary);
            var lamp = Box("TargetLamp", new Vector3(3.2f, 0.003f, z), new Vector3(0.32f, 0.004f, 0.32f), lampMat);
            lamp.transform.localRotation = Quaternion.Euler(0f, 45f, 0f);
            Destroy(lamp);
            TargetLamps.Add(AddGlow(lamp, lampMat, Palette.Secondary, 1.2f, ambient: false));
        }
    }

    GameObject SlopedBox(string name, Vector3 a, Vector3 b, float thickness, float height, Material m)
    {
        var d = b - a;
        var go = Box(name, (a + b) * 0.5f + Vector3.up * (height * 0.5f), new Vector3(thickness, height, d.magnitude), m);
        go.transform.localRotation = Quaternion.LookRotation(d, Vector3.up);
        return go;
    }

    // ---------------- helpers ----------------

    Glow AddGlow(GameObject go, Material m, Color c, float idle, bool ambient)
    {
        var g = go.AddComponent<Glow>();
        g.Init(m, c, idle);
        if (ambient) AmbientGlows.Add(g);
        return g;
    }

    static void Destroy(GameObject go)
    {
        // Purely visual pieces: drop the primitive's collider.
        var c = go.GetComponent<Collider>();
        if (c) Object.Destroy(c);
    }

    GameObject Box(string name, Vector3 pos, Vector3 size, Material m)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(Root, false);
        go.transform.localPosition = pos;
        go.transform.localScale = size;
        go.GetComponent<Renderer>().sharedMaterial = m;
        return go;
    }

    GameObject Cyl(string name, Vector3 pos, float diameter, float halfHeight, Material m)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        go.name = name;
        go.transform.SetParent(Root, false);
        go.transform.localPosition = pos;
        go.transform.localScale = new Vector3(diameter, halfHeight, diameter);
        go.GetComponent<Renderer>().sharedMaterial = m;
        // Cylinder primitive ships a capsule collider; swap for an accurate mesh collider.
        var cap = go.GetComponent<CapsuleCollider>();
        if (cap)
        {
            Object.DestroyImmediate(cap);
            var mc = go.AddComponent<MeshCollider>();
            mc.sharedMesh = go.GetComponent<MeshFilter>().sharedMesh;
            mc.convex = true;
        }
        return go;
    }

    GameObject Segment(string name, Vector2 a, Vector2 b, float thickness, float height, Material m)
    {
        var mid = (a + b) * 0.5f;
        var d = b - a;
        var go = Box(name, new Vector3(mid.x, height * 0.5f, mid.y), new Vector3(thickness, height, d.magnitude), m);
        go.transform.localRotation = Quaternion.LookRotation(new Vector3(d.x, 0f, d.y), Vector3.up);
        return go;
    }

    void Polyline(string name, List<Vector2> pts, float thickness, Material wall, Material cap, Color capColor)
    {
        for (int i = 0; i < pts.Count - 1; i++)
        {
            var seg = Segment(name, pts[i], pts[i + 1], thickness, WallHeight, wall);
            seg.GetComponent<Collider>().sharedMaterial = wallPhys;
            if (cap)
            {
                var a3 = new Vector3(pts[i].x, WallHeight + 0.03f, pts[i].y);
                var b3 = new Vector3(pts[i + 1].x, WallHeight + 0.03f, pts[i + 1].y);
                Tube(name + "Glow", a3, b3, thickness * 0.5f, cap);
            }
        }
        // Rounded joints so the ball never catches on a seam
        var joint = Mat("joint", Palette.Rails, 0.6f, 0.3f);
        foreach (var p in pts)
        {
            var j = Cyl(name + "Joint", new Vector3(p.x, WallHeight * 0.5f, p.y), thickness, WallHeight * 0.5f, joint);
            j.GetComponent<Collider>().sharedMaterial = wallPhys;
        }
        if (cap) { var g = AddGlowShared(cap, capColor); if (g) AmbientGlows.Add(g); }
    }

    readonly HashSet<Material> glowShared = new();
    Glow AddGlowShared(Material cap, Color c)
    {
        // One Glow driver per shared cap material, so rail pulses stay cheap.
        if (glowShared.Contains(cap)) return null;
        glowShared.Add(cap);
        var go = new GameObject("RailGlowDriver");
        go.transform.SetParent(Root, false);
        var g = go.AddComponent<Glow>();
        g.Init(cap, c, 1.5f);
        return g;
    }

    static Mesh FlipperMesh(float length, float r0, float r1, float y0, float y1)
    {
        var outline = new List<Vector2>();
        const int n = 12;
        for (int i = 0; i <= n; i++) // back arc around the pivot (90..270 deg)
        {
            float a = Mathf.PI * 0.5f + Mathf.PI * i / n;
            outline.Add(new Vector2(Mathf.Cos(a) * r0, Mathf.Sin(a) * r0));
        }
        for (int i = 0; i <= n; i++) // tip arc (-90..90 deg)
        {
            float a = -Mathf.PI * 0.5f + Mathf.PI * i / n;
            outline.Add(new Vector2(length + Mathf.Cos(a) * r1, Mathf.Sin(a) * r1));
        }
        // Outline is CCW in (x, y) where y maps to world z.
        return Prism(outline.ToArray(), y0, y1);
    }

    // Extrude a convex 2D outline (x, z) between heights y0..y1 with flat normals.
    static Mesh Prism(Vector2[] outline, float y0, float y1)
    {
        var verts = new List<Vector3>();
        var tris = new List<int>();
        int n = outline.Length;

        // ensure CCW when viewed from above (+Y looking down: x right, z up)
        float area = 0f;
        for (int i = 0; i < n; i++) { var p = outline[i]; var q = outline[(i + 1) % n]; area += p.x * q.y - q.x * p.y; }
        if (area < 0f) System.Array.Reverse(outline);

        // top
        int top = verts.Count;
        foreach (var p in outline) verts.Add(new Vector3(p.x, y1, p.y));
        for (int i = 1; i < n - 1; i++) { tris.Add(top); tris.Add(top + i + 1); tris.Add(top + i); }
        // bottom
        int bot = verts.Count;
        foreach (var p in outline) verts.Add(new Vector3(p.x, y0, p.y));
        for (int i = 1; i < n - 1; i++) { tris.Add(bot); tris.Add(bot + i); tris.Add(bot + i + 1); }
        // sides
        for (int i = 0; i < n; i++)
        {
            var p = outline[i]; var q = outline[(i + 1) % n];
            int s = verts.Count;
            verts.Add(new Vector3(p.x, y0, p.y)); verts.Add(new Vector3(q.x, y0, q.y));
            verts.Add(new Vector3(q.x, y1, q.y)); verts.Add(new Vector3(p.x, y1, p.y));
            tris.Add(s); tris.Add(s + 2); tris.Add(s + 1);
            tris.Add(s); tris.Add(s + 3); tris.Add(s + 2);
        }

        var mesh = new Mesh();
        mesh.SetVertices(verts);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }
}
