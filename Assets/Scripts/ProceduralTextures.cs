using UnityEngine;

// All textures are painted in code at startup (no image assets): playfield art + its glow layer,
// brushed metal and carbon fiber with normal maps, a soft particle sprite and a bloom lens-dirt map.
public static class ProceduralTextures
{
    // Table space covered by the playfield art (matches the playfield quad).
    public const float MinX = -5.2f, MaxX = 5.2f, MinZ = -10.45f, MaxZ = 10.15f;

    static Texture2D playfieldAlbedo, playfieldGlow, brushedAlbedo, brushedNormal, carbonAlbedo, carbonNormal, soft, dirt, ring;

    public static Texture2D PlayfieldAlbedo { get { if (!playfieldAlbedo) PaintPlayfield(); return playfieldAlbedo; } }
    public static Texture2D PlayfieldGlow { get { if (!playfieldGlow) PaintPlayfield(); return playfieldGlow; } }
    public static Texture2D BrushedAlbedo { get { if (!brushedAlbedo) PaintBrushed(); return brushedAlbedo; } }
    public static Texture2D BrushedNormal { get { if (!brushedNormal) PaintBrushed(); return brushedNormal; } }
    public static Texture2D CarbonAlbedo { get { if (!carbonAlbedo) PaintCarbon(); return carbonAlbedo; } }
    public static Texture2D CarbonNormal { get { if (!carbonNormal) PaintCarbon(); return carbonNormal; } }
    public static Texture2D SoftDot { get { if (!soft) PaintSoft(); return soft; } }
    public static Texture2D ShockRing { get { if (!ring) PaintRing(); return ring; } }
    public static Texture2D LensDirt { get { if (!dirt) PaintDirt(); return dirt; } }

    // ---------------- playfield ----------------

    static void PaintPlayfield()
    {
        const int w = 1024, h = 2048;
        var albedo = new Color[w * h];
        var glow = new Color[w * h];
        var rng = new System.Random(2026);

        Vector2 bumperCenter = new(-0.1f, 4.0f);
        Vector2 flipperCenter = new(0f, -7.5f);

        for (int y = 0; y < h; y++)
        {
            float z = Mathf.Lerp(MinZ, MaxZ, (y + 0.5f) / h);
            for (int x = 0; x < w; x++)
            {
                float wx = Mathf.Lerp(MinX, MaxX, (x + 0.5f) / w);
                var p = new Vector2(wx, z);

                // Base: deep ink with a subtle vertical gradient
                float vt = Mathf.InverseLerp(MinZ, MaxZ, z);
                Color c = Color.Lerp(Palette.Shadow, Palette.Playfield, 0.55f + 0.45f * vt);

                // Nebula clouds: two FBM layers tinted violet and cyan
                float n1 = Fbm(wx * 0.22f + 11f, z * 0.22f + 3f, 5);
                float n2 = Fbm(wx * 0.35f - 7f, z * 0.35f + 19f, 4);
                c = Color.Lerp(c, Palette.Props * 0.55f, SS(0.45f, 0.85f, n1) * 0.45f);
                c = Color.Lerp(c, Palette.Primary * 0.35f, SS(0.55f, 0.9f, n2) * 0.3f);
                c = Color.Lerp(c, Palette.Secondary * 0.3f, SS(0.6f, 0.95f, n1 * n2 * 1.6f) * 0.25f);

                // Fine perspective grid on the lower half (synthwave floor)
                Color g = Color.clear;
                float gridFade = Mathf.InverseLerp(-1f, -10f, z);
                float gl = Mathf.Max(Line(wx, 0.5f, 0.012f), Line(z, 0.5f, 0.012f));
                g += Palette.Props * (gl * 0.22f * gridFade);

                // Radar rings around the bumper cluster
                float rb = Vector2.Distance(p, bumperCenter);
                foreach (var r in new[] { 2.35f, 2.9f, 3.6f })
                    g += Palette.Primary * (Ring(rb, r, 0.025f) * 0.55f);
                // Tick marks on the outer ring
                float ang = Mathf.Atan2(p.y - bumperCenter.y, p.x - bumperCenter.x);
                float tick = Mathf.Abs(Mathf.Sin(ang * 24f)) > 0.97f ? Ring(rb, 3.85f, 0.12f) : 0f;
                g += Palette.Primary * (tick * 0.4f);

                // Sunburst fan behind the flippers
                float rf = Vector2.Distance(p, flipperCenter);
                float fanAng = Mathf.Atan2(p.y - flipperCenter.y, p.x - flipperCenter.x);
                if (p.y > flipperCenter.y && rf > 1.4f && rf < 6.5f)
                {
                    float ray = Mathf.Pow(Mathf.Abs(Mathf.Cos(fanAng * 9f)), 40f);
                    g += Palette.Secondary * (ray * 0.22f * Mathf.InverseLerp(6.5f, 1.4f, rf));
                }
                // Arc lines over the flippers
                g += Palette.Secondary * (Ring(rf, 2.2f, 0.02f) * 0.5f + Ring(rf, 2.45f, 0.012f) * 0.35f) * (p.y > flipperCenter.y ? 1f : 0f);

                // Orbit lane stripe (left) and ramp guide stripe
                if (wx < -3.75f && wx > -4.95f && z > -3f && z < 5f) g += Palette.Primary * (Line(wx + 4.35f, 100f, 0.02f) * 0.35f);
                if (Mathf.Abs(wx + 2.97f) < 0.7f && z > -3.2f && z < -0.6f)
                {
                    float dash = (Mathf.Repeat(z * 2.5f, 1f) < 0.5f) ? 1f : 0f;
                    g += Palette.Accent * (Line(wx + 2.97f, 100f, 0.02f) * dash * 0.5f);
                }

                // Edge darkening towards the rails
                float edge = Mathf.Min(wx - MinX, MaxX - wx, z - MinZ, MaxZ - z);
                c *= Mathf.Lerp(0.6f, 1f, SS(0f, 0.9f, edge));

                albedo[y * w + x] = c + g * 0.35f;
                glow[y * w + x] = g;
            }
        }

        // Star specks
        for (int i = 0; i < 2600; i++)
        {
            int x = rng.Next(w), y = rng.Next(h);
            float b = (float)rng.NextDouble();
            var col = Color.Lerp(Palette.Light, Palette.Primary, (float)rng.NextDouble() * 0.5f) * (0.3f + b * 0.7f);
            albedo[y * w + x] += col * 0.5f;
            if (b > 0.85f) glow[y * w + x] += col * 0.6f;
        }

        playfieldAlbedo = Make(w, h, albedo, false, TextureWrapMode.Clamp);
        playfieldGlow = Make(w, h, glow, false, TextureWrapMode.Clamp);
    }

    // ---------------- brushed metal ----------------

    static void PaintBrushed()
    {
        const int s = 256;
        var hgt = new float[s * s];
        var rng = new System.Random(5);
        // streaks along X: per-row random offset + low-frequency waviness
        var rowNoise = new float[s];
        for (int y = 0; y < s; y++) rowNoise[y] = (float)rng.NextDouble();
        for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float streak = rowNoise[y] * 0.6f + rowNoise[(y + 1) % s] * 0.4f;
                float fine = Mathf.PerlinNoise(x * 0.02f, y * 0.9f);
                hgt[y * s + x] = streak * 0.7f + fine * 0.3f;
            }
        var albedo = new Color[s * s];
        for (int i = 0; i < albedo.Length; i++)
        {
            float v = 0.8f + hgt[i] * 0.2f;
            albedo[i] = new Color(v, v, v, 1f);
        }
        brushedAlbedo = Make(s, s, albedo, false, TextureWrapMode.Repeat);
        brushedNormal = NormalFromHeight(s, hgt, 1.2f);
    }

    // ---------------- carbon fiber ----------------

    static void PaintCarbon()
    {
        const int s = 256, cell = 16;
        var hgt = new float[s * s];
        var albedo = new Color[s * s];
        for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                int cx = x / cell, cy = y / cell;
                bool horiz = ((cx + cy) & 1) == 0;  // 2x2 twill checker
                float u = (x % cell) / (float)cell, v = (y % cell) / (float)cell;
                float across = horiz ? v : u;
                float along = horiz ? u : v;
                float tow = Mathf.Sin(across * Mathf.PI);          // rounded fibre bundle
                float fibres = 0.85f + 0.15f * Mathf.Sin(along * Mathf.PI * 2f * 6f + across * 3f);
                float hgtV = tow * fibres;
                hgt[y * s + x] = hgtV;
                float lum = 0.35f + 0.65f * hgtV * (horiz ? 1f : 0.75f);
                albedo[y * s + x] = new Color(lum, lum, lum, 1f);
            }
        carbonAlbedo = Make(s, s, albedo, false, TextureWrapMode.Repeat);
        carbonNormal = NormalFromHeight(s, hgt, 2.5f);
    }

    // ---------------- small utility textures ----------------

    static void PaintSoft()
    {
        const int s = 64;
        var px = new Color[s * s];
        for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(s / 2f, s / 2f)) / (s / 2f);
                float a = Mathf.Clamp01(1f - d);
                a = a * a * (3f - 2f * a);
                px[y * s + x] = new Color(1f, 1f, 1f, a);
            }
        soft = Make(s, s, px, false, TextureWrapMode.Clamp);
    }

    // Shockwave: a bright thin rim with a soft inner falloff.
    static void PaintRing()
    {
        const int s = 128;
        var px = new Color[s * s];
        for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(s / 2f, s / 2f)) / (s / 2f);
                float rim = Mathf.Exp(-Mathf.Pow((d - 0.9f) / 0.045f, 2f));
                float inner = d < 0.9f ? Mathf.Pow(d / 0.9f, 4f) * 0.25f : 0f;
                px[y * s + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(rim + inner) * (d < 1f ? 1f : 0f));
            }
        ring = Make(s, s, px, false, TextureWrapMode.Clamp);
    }

    static void PaintDirt()
    {
        const int s = 512;
        var px = new Color[s * s];
        var rng = new System.Random(9);
        for (int i = 0; i < px.Length; i++) px[i] = Color.black;
        for (int b = 0; b < 70; b++)
        {
            float cx = (float)rng.NextDouble() * s, cy = (float)rng.NextDouble() * s;
            float r = 8f + (float)rng.NextDouble() * 40f;
            float k = 0.05f + (float)rng.NextDouble() * 0.2f;
            int x0 = Mathf.Max(0, (int)(cx - r)), x1 = Mathf.Min(s - 1, (int)(cx + r));
            int y0 = Mathf.Max(0, (int)(cy - r)), y1 = Mathf.Min(s - 1, (int)(cy + r));
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    float d = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) / r;
                    if (d < 1f) px[y * s + x] += Color.white * (k * (1f - d * d));
                }
        }
        for (int i = 0; i < px.Length; i++)
        {
            float n = Mathf.PerlinNoise((i % s) * 0.02f, (i / s) * 0.02f);
            px[i] = (px[i] + Color.white * n * 0.08f);
            px[i].a = 1f;
        }
        dirt = Make(s, s, px, false, TextureWrapMode.Clamp);
    }

    // ---------------- helpers ----------------

    // GLSL-style smoothstep(edge0, edge1, x). (Unity's Mathf.SmoothStep is an interpolator, not this.)
    static float SS(float e0, float e1, float x)
    {
        float t = Mathf.Clamp01((x - e0) / (e1 - e0));
        return t * t * (3f - 2f * t);
    }

    static float Fbm(float x, float y, int octaves)
    {
        float sum = 0f, amp = 0.5f, freq = 1f, norm = 0f;
        for (int i = 0; i < octaves; i++)
        {
            sum += Mathf.PerlinNoise(x * freq, y * freq) * amp;
            norm += amp;
            amp *= 0.5f;
            freq *= 2.03f;
        }
        return sum / norm;
    }

    // Anti-aliased repeating line of given spacing and half-width (world units).
    static float Line(float v, float spacing, float halfWidth)
    {
        float d = Mathf.Abs(Mathf.Repeat(v + spacing * 0.5f, spacing) - spacing * 0.5f);
        return 1f - SS(halfWidth * 0.5f, halfWidth * 1.5f, d);
    }

    static float Ring(float dist, float radius, float halfWidth)
    {
        float d = Mathf.Abs(dist - radius);
        return 1f - SS(halfWidth * 0.5f, halfWidth * 1.5f, d);
    }

    static Texture2D NormalFromHeight(int s, float[] hgt, float strength)
    {
        var px = new Color[s * s];
        for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float l = hgt[y * s + (x - 1 + s) % s], r = hgt[y * s + (x + 1) % s];
                float d = hgt[((y - 1 + s) % s) * s + x], u = hgt[((y + 1) % s) * s + x];
                var n = new Vector3((l - r) * strength, (d - u) * strength, 1f).normalized;
                px[y * s + x] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
            }
        return Make(s, s, px, true, TextureWrapMode.Repeat);
    }

    static Texture2D Make(int w, int h, Color[] px, bool linear, TextureWrapMode wrap)
    {
        var t = new Texture2D(w, h, TextureFormat.RGBA32, true, linear)
        {
            wrapMode = wrap,
            filterMode = FilterMode.Trilinear,
            anisoLevel = 8,
        };
        t.SetPixels(px);
        t.Apply(true, true);
        return t;
    }
}
