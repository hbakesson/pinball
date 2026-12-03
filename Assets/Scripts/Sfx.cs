using System.Collections.Generic;
using UnityEngine;

// Synthesized placeholder audio + a static gain layer (Music / SFX) that the pause-menu settings bind to.
// Headless floor: no AudioMixer asset yet — every source multiplies through these gains.
public class Sfx : MonoBehaviour
{
    public static Sfx I { get; private set; }

    public static float MusicGain
    {
        get => PlayerPrefs.GetFloat("MusicVol", 0.7f);
        set { PlayerPrefs.SetFloat("MusicVol", Mathf.Clamp01(value)); if (I) I.ApplyMusic(); }
    }

    public static float SfxGain
    {
        get => PlayerPrefs.GetFloat("SFXVol", 0.8f);
        set => PlayerPrefs.SetFloat("SFXVol", Mathf.Clamp01(value));
    }

    const int Rate = 44100;
    public AudioClip Bumper, Sling, Flipper, Rollover, Launch, Drain, Sting, Click, Saved, Bed;

    readonly List<AudioSource> pool = new();
    AudioSource music;
    int next;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => I = null;

    void Awake()
    {
        I = this;
        Bumper   = Make("bumper",   0.22f, BumperWave);
        Sling    = Make("sling",    0.12f, SlingWave);
        Flipper  = Make("flipper",  0.05f, FlipperWave);
        Rollover = Make("rollover", 0.09f, t => Blip(t, 0.09f, 880f, 1320f));
        Launch   = Make("launch",   0.35f, LaunchWave);
        Drain    = Make("drain",    0.6f,  DrainWave);
        Sting    = Make("sting",    0.42f, StingWave);
        Saved    = Make("saved",    0.3f,  t => Blip(t, 0.3f, 660f, 990f) * 0.7f + Blip(t, 0.3f, 990f, 1320f) * 0.3f);
        Click    = Make("click",    0.02f, t => Noise() * (1f - t / 0.02f) * 0.5f);
        Bed      = MakeBed(8f);

        for (int i = 0; i < 12; i++)
        {
            var s = gameObject.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.spatialBlend = 0f;
            pool.Add(s);
        }

        music = gameObject.AddComponent<AudioSource>();
        music.clip = Bed;
        music.loop = true;
        music.spatialBlend = 0f;
        ApplyMusic();
        music.Play();
    }

    void ApplyMusic() { if (music) music.volume = 0.35f * MusicGain; }

    public void Play(AudioClip clip, float volume = 1f, float pitchJitter = 0.08f, float pitch = 1f)
    {
        if (!clip) return;
        var s = pool[next];
        next = (next + 1) % pool.Count;
        s.clip = clip;
        s.volume = volume * SfxGain;
        s.pitch = pitch * (1f + Random.Range(-pitchJitter, pitchJitter));
        s.Play();
    }

    // ---------- synthesis ----------
    static readonly System.Random rng = new(1234);
    static float Noise() => (float)(rng.NextDouble() * 2.0 - 1.0);

    delegate float Wave(float t);

    static AudioClip Make(string name, float seconds, Wave wave)
    {
        int n = Mathf.CeilToInt(seconds * Rate);
        var data = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate;
            data[i] = Mathf.Clamp(wave(t) * Fade(t, seconds), -1f, 1f);
        }
        var clip = AudioClip.Create(name, n, 1, Rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    static float Fade(float t, float len) => Mathf.Clamp01(t / 0.005f) * Mathf.Clamp01((len - t) / 0.005f);

    static float Blip(float t, float len, float f0, float f1)
    {
        float k = t / len;
        float phase = 2f * Mathf.PI * (f0 * t + (f1 - f0) * t * k * 0.5f);
        return Mathf.Sin(phase) * Mathf.Exp(-k * 4f) * 0.6f;
    }

    static float BumperWave(float t)
    {
        float k = t / 0.22f;
        float f = Mathf.Lerp(420f, 140f, Ease.OutCubic(k));
        float body = Mathf.Sin(2f * Mathf.PI * f * t) * Mathf.Exp(-k * 6f);
        float click = Noise() * Mathf.Exp(-t * 300f) * 0.6f;
        return (body * 0.8f + click) * 0.8f;
    }

    static float SlingWave(float t)
    {
        float k = t / 0.12f;
        return (Noise() * 0.5f + Mathf.Sign(Mathf.Sin(2f * Mathf.PI * 180f * t)) * 0.3f) * Mathf.Exp(-k * 7f);
    }

    static float FlipperWave(float t) => (Noise() * 0.7f + Mathf.Sin(2f * Mathf.PI * 90f * t) * 0.5f) * Mathf.Exp(-t * 90f);

    static float lpState;
    static float LaunchWave(float t)
    {
        float k = t / 0.35f;
        float a = Mathf.Lerp(0.05f, 0.5f, k);
        lpState += (Noise() - lpState) * a;
        return lpState * Mathf.Sin(Mathf.PI * k) * 0.9f;
    }

    static float DrainWave(float t)
    {
        float k = t / 0.6f;
        float f = Mathf.Lerp(330f, 70f, k);
        float sq = Mathf.Sin(2f * Mathf.PI * f * t);
        return Mathf.Sign(sq) * Mathf.Pow(Mathf.Abs(sq), 0.4f) * (1f - k) * 0.35f;
    }

    static float StingWave(float t)
    {
        float s = 0f;
        float[] notes = { 523.25f, 659.25f, 783.99f };
        for (int i = 0; i < 3; i++)
        {
            float start = i * 0.1f, local = t - start;
            if (local < 0f || local > 0.32f) continue;
            float env = Mathf.Clamp01(local / 0.01f) * Mathf.Exp(-local * 7f);
            float ph = 2f * Mathf.PI * notes[i] * local;
            s += (Mathf.Sin(ph) * 0.7f + Mathf.Sin(ph * 2f) * 0.2f) * env;
        }
        return s * 0.5f;
    }

    // Ambient bed: brown noise room tone + a slow minor-chord pad swell. Seamless-ish loop via crossfade.
    static AudioClip MakeBed(float seconds)
    {
        int n = Mathf.CeilToInt(seconds * Rate);
        var data = new float[n];
        float brown = 0f;
        float[] pad = { 110f, 130.81f, 164.81f };
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate;
            brown = Mathf.Clamp(brown + Noise() * 0.02f, -1f, 1f) * 0.998f;
            float swell = 0.5f - 0.5f * Mathf.Cos(2f * Mathf.PI * t / seconds);
            float p = 0f;
            foreach (var f in pad) p += Mathf.Sin(2f * Mathf.PI * f * t);
            data[i] = brown * 0.5f + p / pad.Length * 0.18f * (0.4f + 0.6f * swell);
        }
        // crossfade the last 0.5 s into the start so the loop doesn't click
        int xf = Rate / 2;
        for (int i = 0; i < xf; i++)
        {
            float a = i / (float)xf;
            data[n - xf + i] = Mathf.Lerp(data[n - xf + i], data[i], a);
        }
        var clip = AudioClip.Create("bed", n, 1, Rate, false);
        clip.SetData(data, 0);
        return clip;
    }
}
