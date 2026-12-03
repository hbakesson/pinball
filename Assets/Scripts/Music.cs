using System.Threading.Tasks;
using UnityEngine;

// Adaptive soundtrack: four sample-locked stems (drums, bass, harmony, lead) whose levels follow the
// game state, plus a low-pass filter for pause and ball-lost moments. Rendered off the main thread.
public class Music : MonoBehaviour
{
    public enum Mood { Title, Play, Multiball, Paused, Ended, Overdrive }

    public static Music I { get; private set; }
    public bool Ready { get; private set; }
    public long RenderMs { get; private set; }
    public Mood Current { get; private set; } = Mood.Title;

    //                               drums bass  harm  lead
    static readonly float[] TitleMix = { 0f,   0.35f, 1f,   0f };
    static readonly float[] PlayMix  = { 1f,   1f,    0.85f, 0.45f };
    static readonly float[] MultiMix = { 1f,   1f,    1f,   1f };
    static readonly float[] EndMix   = { 0f,   0f,    0.9f, 0.6f };

    readonly AudioSource[] stems = new AudioSource[Composer.Stems];
    readonly float[] level = new float[Composer.Stems];
    float[] targetMix = TitleMix;
    AudioLowPassFilter lowpass;
    float cutoffTarget = 22000f, dipUntil = -1f, pitchTarget = 1f;
    readonly Task<float[][]>[] renders = new Task<float[][]>[Composer.Songs.Length];
    readonly AudioClip[][] clips = new AudioClip[Composer.Songs.Length][];
    int songIndex = -1, wantSong;
    float songFade = 1f;   // dips to 0 while swapping tracks
    public int SongIndex => songIndex;
    public string SongName => songIndex >= 0 ? Composer.Songs[songIndex].name : "";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => I = null;

    void Awake()
    {
        I = this;
        var go = new GameObject("MusicStems");
        go.transform.SetParent(transform, false);
        for (int s = 0; s < stems.Length; s++)
        {
            var a = go.AddComponent<AudioSource>();
            a.playOnAwake = false;
            a.loop = true;
            a.spatialBlend = 0f;
            a.volume = 0f;
            a.priority = 0;
            stems[s] = a;
        }
        lowpass = go.AddComponent<AudioLowPassFilter>();
        lowpass.cutoffFrequency = 22000f;
        lowpass.lowpassResonanceQ = 1.2f;

        // Render the wanted song first, then the rest, one after another on a worker thread.
        wantSong = Mathf.Clamp(Progress.Themes[Progress.ThemeIndex].song, 0, Composer.Songs.Length - 1);
        Task prev = null;
        for (int k = 0; k < Composer.Songs.Length; k++)
        {
            int idx = (wantSong + k) % Composer.Songs.Length;
            var song = Composer.Songs[idx];
            System.Func<float[][]> job = () =>
            {
                var sw = System.Diagnostics.Stopwatch.StartNew();
                var r = Composer.Render(song);
                if (idx == wantSong) RenderMs = sw.ElapsedMilliseconds;
                return r;
            };
            renders[idx] = prev == null ? Task.Run(job) : prev.ContinueWith(_ => job(), TaskScheduler.Default);
            prev = renders[idx];
        }
    }

    void Update()
    {
        for (int ri = 0; ri < renders.Length; ri++)
        {
            var t = renders[ri];
            if (t == null || !t.IsCompleted) continue;
            renders[ri] = null;
            if (t.IsFaulted) { Debug.LogException(t.Exception); continue; }
            clips[ri] = MakeClips(ri, t.Result);
        }

        // Track swap: fade out, switch clips in sync, fade back in.
        if (songIndex != wantSong && clips[wantSong] != null)
        {
            songFade = songIndex < 0 ? 0f : Mathf.MoveTowards(songFade, 0f, Time.unscaledDeltaTime / 0.35f);
            if (songFade <= 0f) StartStems(wantSong);
        }
        else songFade = Mathf.MoveTowards(songFade, 1f, Time.unscaledDeltaTime / 0.6f);
        if (!Ready) return;

        // Smoothly move each stem toward its target level (unscaled: works while paused).
        float gain = Sfx.MusicGain;
        float k = 1f - Mathf.Exp(-3.5f * Time.unscaledDeltaTime);
        for (int s = 0; s < stems.Length; s++)
        {
            level[s] = Mathf.Lerp(level[s], targetMix[s], k);
            stems[s].volume = level[s] * gain * 0.9f * songFade;
        }

        // Overdrive lifts the whole track (all stems together, so they stay locked).
        float p = Mathf.MoveTowards(stems[0].pitch, pitchTarget, 0.25f * Time.unscaledDeltaTime);
        foreach (var st in stems) st.pitch = p;

        float want = Time.unscaledTime < dipUntil ? 500f : cutoffTarget;
        // interpolate in log-frequency so sweeps sound even
        float cur = Mathf.Log(lowpass.cutoffFrequency), tgt = Mathf.Log(want);
        lowpass.cutoffFrequency = Mathf.Exp(Mathf.Lerp(cur, tgt, 1f - Mathf.Exp(-6f * Time.unscaledDeltaTime)));
    }

    AudioClip[] MakeClips(int song, float[][] data)
    {
        string[] names = { "drums", "bass", "harmony", "lead" };
        var result = new AudioClip[Composer.Stems];
        int len = Composer.Songs[song].Length;
        for (int s = 0; s < result.Length; s++)
        {
            result[s] = AudioClip.Create($"music{song}_{names[s]}", len, 2, Composer.SampleRate, false);
            result[s].SetData(data[s], 0);
        }
        return result;
    }

    void StartStems(int song)
    {
        double start = AudioSettings.dspTime + 0.12;
        for (int s = 0; s < stems.Length; s++)
        {
            stems[s].Stop();
            stems[s].clip = clips[song][s];
            stems[s].PlayScheduled(start);   // same dsp start time -> sample-locked layers
        }
        songIndex = song;
        Ready = true;
    }

    // Pick the track (each table theme has one).
    public void SetSong(int song) => wantSong = Mathf.Clamp(song, 0, Composer.Songs.Length - 1);

    public void SetMood(Mood m)
    {
        Current = m;
        if (m != Mood.Paused) pitchTarget = m == Mood.Overdrive ? 1.06f : 1f;
        switch (m)
        {
            case Mood.Title: targetMix = TitleMix; cutoffTarget = 22000f; break;
            case Mood.Play: targetMix = PlayMix; cutoffTarget = 22000f; break;
            case Mood.Multiball: targetMix = MultiMix; cutoffTarget = 22000f; break;
            case Mood.Paused: cutoffTarget = 700f; break;          // keep the mix, muffle it
            case Mood.Overdrive: targetMix = MultiMix; cutoffTarget = 22000f; break;
            case Mood.Ended: targetMix = EndMix; cutoffTarget = 22000f; break;
        }
    }

    // Ball lost: sweep the filter down and back up.
    public void Dip(float seconds = 1.1f) => dipUntil = Time.unscaledTime + seconds;

    public bool StemsInSync()
    {
        if (!Ready) return false;
        int t0 = stems[0].timeSamples;
        foreach (var s in stems) if (Mathf.Abs(s.timeSamples - t0) > 1024) return false;
        return true;
    }

    public string Describe()
    {
        var sb = new System.Text.StringBuilder($"renderMs={RenderMs} ready={Ready} mood={Current} cutoff={lowpass.cutoffFrequency:F0} sync={StemsInSync()} song={SongName} levels=");
        for (int s = 0; s < stems.Length; s++) sb.Append($"{stems[s].volume:F2}{(stems[s].isPlaying ? "" : "(stopped)")} ");
        return sb.ToString();
    }
}
