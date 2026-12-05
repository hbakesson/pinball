using System.Collections;
using System.Collections.Generic;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// The "wow" layer, one manager so effects never fight: hit-stop + slow-motion, post-FX punch
// (bloom / chromatic / lens), camera zoom kick, shockwave rings, table-wide light waves, and
// speed-reactive ball trails. Big moments call Moment(); small hits call Ring().
public class Spectacle : MonoBehaviour
{
    public static Spectacle I { get; private set; }

    [Header("Hit-stop / slow-mo")]
    // Kept short and reserved for big moments: time effects slow the flippers too, and pinball lives
    // on responsiveness. Any flipper press cancels them (PlayerActed).
    public float freezeScale = 0.05f;
    public float freezeMinTier = 0.75f;                         // only jackpot-class moments freeze
    public float freezeBase = 0.02f, freezePerTier = 0.03f;     // unscaled seconds
    public float slowMinTier = 0.9f;
    public float slowScale = 0.5f;
    public float slowPerTier = 0.5f;                            // unscaled seconds of slow-mo at tier 1
    [Header("Post punch")]
    public float bloomPunch = 2.2f, chromaPunch = 0.65f, lensPunch = -0.32f, pulseDecay = 5f;
    [Header("Camera")]
    public float fovKick = 7f, fovDecay = 4f;
    [Header("Light wave")]
    public float waveSpeed = 22f;
    [Header("Ball trails")]
    public float trailSlow = 0.12f, trailFast = 0.32f;

    Bloom bloom; ChromaticAberration chroma; LensDistortion lens;
    float baseBloom, baseChroma;
    CinemachineCamera cam;
    float baseFov, kick, pulse;
    ParticleSystem rings;
    Glow[] lamps;
    readonly List<(Vector3 origin, float radius, HashSet<Glow> hit)> waves = new();
    readonly Dictionary<Rigidbody, (TrailRenderer trail, Light light)> ballParts = new();
    Coroutine timeCo;

    public bool InSlowMo => timeCo != null;
    public int RingCount => rings ? rings.particleCount : 0;
    public int WaveCount => waves.Count;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => I = null;

    public void Init(VolumeProfile profile, CinemachineCamera gameplayCam, Transform tableRoot)
    {
        I = this;
        cam = gameplayCam;
        baseFov = cam.Lens.FieldOfView;
        profile.TryGet(out bloom);
        profile.TryGet(out chroma);
        if (!profile.TryGet(out lens)) lens = profile.Add<LensDistortion>(true);
        lens.intensity.Override(0f);
        lens.scale.Override(1f);
        baseBloom = bloom ? bloom.intensity.value : 0f;
        baseChroma = chroma ? chroma.intensity.value : 0f;
        lamps = tableRoot.GetComponentsInChildren<Glow>(true);
        BuildRings();
    }

    void BuildRings()
    {
        var go = new GameObject("Shockwaves");
        go.transform.SetParent(transform, false);
        rings = go.AddComponent<ParticleSystem>();
        rings.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = rings.main;
        main.playOnAwake = false;
        main.loop = false;
        main.useUnscaledTime = true;          // rings keep expanding through the freeze frame
        main.startLifetime = 0.45f;
        main.startSpeed = 0f;
        main.gravityModifier = 0f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 64;
        var em = rings.emission;
        em.rateOverTime = 0f;
        var shape = rings.shape;
        shape.enabled = false;
        var sol = rings.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0f, 0.15f, 0f, 4f), new Keyframe(0.35f, 0.8f, 1.2f, 1.2f), new Keyframe(1f, 1f, 0.1f, 0f)));
        var col = rings.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.7f, 0.4f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.HorizontalBillboard;   // lies flat on the playfield
        var m = TableBuilder.NewParticleMaterial();
        m.mainTexture = ProceduralTextures.ShockRing;
        r.sharedMaterial = m;
    }

    // ---------------- public API ----------------

    // Small hit: one flat shockwave ring.
    public void Ring(Vector3 at, Color c, float size = 1.6f, float life = 0.35f)
    {
        if (!rings) return;
        rings.Emit(new ParticleSystem.EmitParams
        {
            position = new Vector3(at.x, 0.06f, at.z),
            startColor = Color.Lerp(c, Palette.Light, 0.2f),
            startSize = size,
            startLifetime = life,
        }, 1);
    }

    // Big moment, tier ~0.3 (lane/bank) .. 1 (overdrive). Everything scales with tier.
    public void Moment(Vector3 at, Color c, float tier)
    {
        tier = Mathf.Clamp01(tier);
        pulse = Mathf.Max(pulse, tier);
        kick = Mathf.Max(kick, fovKick * tier);
        Ring(at, c, 4f + 9f * tier, 0.55f + 0.3f * tier);
        Ring(at, Palette.Light, 2f + 5f * tier, 0.4f);
        if (tier >= 0.3f) LightWave(at);
        if (tier >= 0.75f) StartCoroutine(DelayedRing(at, c, 3f + 10f * tier, 0.12f));
        LampShow.I?.Burst(c, 0.4f + 0.6f * tier);

        var game = PinballGame.I;
        if (game && game.State == GameState.Playing)
        {
            if (timeCo != null) StopCoroutine(timeCo);
            timeCo = StartCoroutine(TimeRoutine(tier));
        }
    }

    // A ripple of lamp flashes spreading across the table from a point.
    public void LightWave(Vector3 origin)
    {
        if (lamps == null || waves.Count > 3) return;
        origin.y = 0f;
        waves.Add((origin, 0f, new HashSet<Glow>()));
    }

    IEnumerator DelayedRing(Vector3 at, Color c, float size, float delay)
    {
        yield return new WaitForSecondsRealtime(delay);
        Ring(at, c, size, 0.7f);
    }

    // ---------------- time ----------------

    IEnumerator TimeRoutine(float tier)
    {
        var game = PinballGame.I;
        float freeze = tier >= freezeMinTier ? freezeBase + freezePerTier * tier : 0f;
        float slow = tier >= slowMinTier ? slowPerTier * tier : 0f;
        if (freeze <= 0f && slow <= 0f) { timeCo = null; yield break; }

        Time.timeScale = freezeScale;
        for (float t = 0f; t < freeze; t += Time.unscaledDeltaTime)
        {
            if (game.State != GameState.Playing) { Abort(); yield break; }
            yield return null;
        }
        for (float t = 0f; t < slow; t += Time.unscaledDeltaTime)
        {
            if (game.State != GameState.Playing) { Abort(); yield break; }
            float k = t / slow;
            // Hold the slow-mo, then ease back to full speed over the last 60%.
            Time.timeScale = Mathf.Lerp(slowScale, 1f, Ease.OutCubic(Mathf.InverseLerp(0.4f, 1f, k)));
            yield return null;
        }
        Time.timeScale = 1f;
        timeCo = null;
    }

    // The game took over time (pause / game over): pause owns timeScale; anything else gets 1.
    void Abort()
    {
        if (PinballGame.I.State != GameState.Paused) Time.timeScale = 1f;
        timeCo = null;
    }

    public void CancelTime()
    {
        if (timeCo != null) StopCoroutine(timeCo);
        timeCo = null;
    }

    // The player flipped: snap back to full speed so the flippers answer at once.
    public void PlayerActed()
    {
        if (timeCo == null) return;
        CancelTime();
        if (PinballGame.I.State == GameState.Playing) Time.timeScale = 1f;
    }

    // ---------------- per frame ----------------

    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        if (PinballGame.I && PinballGame.I.State == GameState.Paused) dt = 0f;

        pulse = Mathf.Lerp(pulse, 0f, 1f - Mathf.Exp(-pulseDecay * dt));
        kick = Mathf.Lerp(kick, 0f, 1f - Mathf.Exp(-fovDecay * dt));
        if (bloom) bloom.intensity.value = baseBloom + bloomPunch * pulse;
        if (chroma) chroma.intensity.value = Mathf.Clamp01(baseChroma + chromaPunch * pulse);
        if (lens) lens.intensity.value = lensPunch * pulse;
        if (cam) cam.Lens.FieldOfView = baseFov - kick;

        for (int w = waves.Count - 1; w >= 0; w--)
        {
            var (origin, radius, hit) = waves[w];
            radius += waveSpeed * dt;
            foreach (var g in lamps)
            {
                if (!g || !g.isActiveAndEnabled || hit.Contains(g)) continue;
                var p = g.transform.position; p.y = 0f;
                if ((p - origin).sqrMagnitude <= radius * radius) { g.Flash(0.12f); hit.Add(g); }
            }
            if (radius > 30f) waves.RemoveAt(w);
            else waves[w] = (origin, radius, hit);
        }

        UpdateBalls();
    }

    // Faster ball = longer, wider trail and a brighter halo.
    void UpdateBalls()
    {
        var game = PinballGame.I;
        if (!game) return;
        foreach (var b in game.ActiveBallList)
        {
            if (!b) continue;
            if (!ballParts.TryGetValue(b, out var parts))
            {
                parts = (b.GetComponent<TrailRenderer>(), b.GetComponentInChildren<Light>());
                ballParts[b] = parts;
            }
            float s = b.isKinematic ? 0.5f : Mathf.InverseLerp(4f, 30f, b.linearVelocity.magnitude);
            if (parts.trail)
            {
                parts.trail.time = Mathf.Lerp(trailSlow, trailFast, s);
                parts.trail.widthMultiplier = Mathf.Lerp(0.7f, 1.5f, s);
            }
            if (parts.light) parts.light.intensity = Mathf.Lerp(2f, 4.5f, s);
        }
    }
}
