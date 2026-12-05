using System;

// Offline synthesizer for the PINPALL soundtrack. Pure C# (no Unity API), so it runs on a worker thread.
// Renders one 16-bar loop as four synced stereo stems: Drums, Bass, Harmony (pad + arp/stabs), Lead.
// Each loop is pop-shaped: bars 0-7 are the verse (call-and-response hook), bar 7 builds (snare roll,
// riser, a one-beat drop gap), and bars 8-15 are the chorus "drop" (impact, chord stabs, sub + bounce
// bass, open hats, doubled vocal-chop lead).
// Songs: "Neon Ricochet" (A minor, 118) and "Chrome Horizon" (D minor, 126).
public static class Composer
{
    public const int SampleRate = 44100;
    public const int Stems = 4;           // 0 drums, 1 bass, 2 harmony, 3 lead
    const int Bars = 16, StepsPerBar = 16, ChorusBar = 8, BuildBar = 7;
    const double Swing = 0.09;            // late offbeat 16ths on the hats, as a fraction of a step

    // A song is pure data: tempo, a chord voicing + bass root per bar, and a lead melody.
    public class Song
    {
        public string name;
        public double bpm;
        public int[][] chords;   // MIDI voicing per bar (4 notes, low to high)
        public int[] roots;      // bass root per bar
        public int[][] melody;   // per bar: (startStep, lengthSteps, midi)*
        public int Length => (int)Math.Round(SampleRate * 60.0 / bpm / 4.0) * StepsPerBar * Bars;
    }

    // Voicings (close, voice-led around middle C). Declared before the songs: static fields initialize in order.
    static readonly int[] Am7 = { 57, 60, 64, 67 }, Fmaj7 = { 57, 60, 64, 65 }, Cadd9 = { 55, 60, 62, 64 },
        G6 = { 55, 59, 62, 64 }, E = { 56, 59, 64, 68 }, Dm7 = { 57, 60, 62, 65 }, Bbmaj7 = { 57, 58, 62, 65 },
        C = { 55, 60, 64, 67 }, A7 = { 57, 61, 64, 67 };

    // "Neon Ricochet": A minor, 118 BPM.
    // Verse  Am7 Fmaj7 Cadd9 G6 (x2): a syncopated 3-3-2 call, answered on the next bar.
    // Chorus F C G Am | F C G E: the hook climbs a sixth, and E pulls the loop back to Am.
    public static readonly Song NeonRicochet = new()
    {
        name = "NEON RICOCHET", bpm = 118.0,
        chords = new[]
        {
            Am7, Fmaj7, Cadd9, G6, Am7, Fmaj7, Cadd9, G6,
            Fmaj7, Cadd9, G6, Am7, Fmaj7, Cadd9, G6, E,
        },
        roots = new[] { 45, 41, 48, 43, 45, 41, 48, 43, 41, 48, 43, 45, 41, 48, 43, 40 },
        melody = new[]
        {
            new[] { 0, 2, 76, 3, 2, 76, 6, 2, 74, 8, 3, 72, 11, 2, 74, 14, 2, 76 },   // call
            new[] { 0, 3, 77, 3, 3, 76, 6, 2, 72, 8, 6, 69 },                        // answer
            new[] { 0, 2, 79, 3, 2, 79, 6, 2, 77, 8, 3, 76, 11, 2, 74, 14, 2, 72 },   // call, up
            new[] { 0, 3, 74, 3, 3, 71, 6, 2, 74, 8, 6, 79 },
            new[] { 0, 2, 76, 3, 2, 76, 6, 2, 74, 8, 3, 72, 11, 2, 74, 14, 2, 76 },
            new[] { 0, 3, 77, 3, 3, 76, 6, 2, 72, 8, 6, 69 },
            new[] { 0, 2, 79, 3, 2, 79, 6, 2, 77, 8, 3, 76, 11, 2, 74, 14, 2, 72 },
            new[] { 0, 3, 74, 3, 3, 71, 6, 2, 74, 8, 2, 76, 10, 2, 79 },             // pickup into the drop
            new[] { 0, 4, 81, 4, 2, 79, 6, 2, 77, 8, 4, 77, 12, 2, 76, 14, 2, 77 },   // chorus hook
            new[] { 0, 4, 79, 4, 2, 76, 6, 6, 72, 12, 4, 76 },
            new[] { 0, 4, 79, 4, 2, 81, 6, 2, 83, 8, 6, 86, 14, 2, 83 },
            new[] { 0, 6, 84, 6, 2, 83, 8, 8, 81 },
            new[] { 0, 4, 81, 4, 2, 79, 6, 2, 77, 8, 4, 77, 12, 2, 76, 14, 2, 77 },
            new[] { 0, 4, 79, 4, 2, 76, 6, 6, 72, 12, 4, 76 },
            new[] { 0, 4, 79, 4, 2, 81, 6, 2, 83, 8, 8, 86 },
            new[] { 0, 3, 83, 3, 3, 80, 6, 2, 76, 8, 8, 80 },                        // leading tone -> Am
        },
    };

    // "Chrome Horizon": D minor, 126 BPM.
    // Verse  Dm7 Bbmaj7 Fmaj7 C (x2): a running 2-2-3-3 figure. Chorus Bb F C Dm | Bb F C A7.
    public static readonly Song ChromeHorizon = new()
    {
        name = "CHROME HORIZON", bpm = 126.0,
        chords = new[]
        {
            Dm7, Bbmaj7, Fmaj7, C, Dm7, Bbmaj7, Fmaj7, C,
            Bbmaj7, Fmaj7, C, Dm7, Bbmaj7, Fmaj7, C, A7,
        },
        roots = new[] { 38, 46, 41, 48, 38, 46, 41, 48, 46, 41, 48, 38, 46, 41, 48, 45 },
        melody = new[]
        {
            new[] { 0, 2, 74, 2, 2, 77, 4, 3, 81, 7, 3, 79, 10, 2, 77, 12, 4, 74 },
            new[] { 0, 2, 74, 2, 2, 77, 4, 3, 82, 7, 3, 81, 10, 6, 77 },
            new[] { 0, 2, 72, 2, 2, 77, 4, 3, 81, 7, 3, 79, 10, 2, 77, 12, 4, 72 },
            new[] { 0, 4, 79, 4, 4, 76, 8, 4, 72, 12, 4, 76 },
            new[] { 0, 2, 74, 2, 2, 77, 4, 3, 81, 7, 3, 79, 10, 2, 77, 12, 4, 74 },
            new[] { 0, 2, 74, 2, 2, 77, 4, 3, 82, 7, 3, 81, 10, 6, 77 },
            new[] { 0, 2, 72, 2, 2, 77, 4, 3, 81, 7, 3, 79, 10, 2, 77, 12, 4, 72 },
            new[] { 0, 3, 79, 3, 3, 81, 6, 2, 82, 8, 4, 84 },                         // pickup into the drop
            new[] { 0, 6, 86, 6, 2, 84, 8, 4, 82, 12, 4, 81 },                        // chorus hook
            new[] { 0, 6, 84, 6, 2, 81, 8, 8, 77 },
            new[] { 0, 4, 79, 4, 2, 81, 6, 2, 82, 8, 4, 84, 12, 4, 88 },
            new[] { 0, 8, 86, 8, 4, 81, 12, 4, 77 },
            new[] { 0, 6, 86, 6, 2, 84, 8, 4, 82, 12, 4, 81 },
            new[] { 0, 6, 84, 6, 2, 81, 8, 8, 77 },
            new[] { 0, 4, 79, 4, 2, 81, 6, 2, 82, 8, 8, 84 },
            new[] { 0, 4, 85, 4, 4, 81, 8, 4, 76, 12, 4, 73 },                        // A7 -> Dm
        },
    };

    public static readonly Song[] Songs = { NeonRicochet, ChromeHorizon };

    // Per-render working set (renders run one at a time, on one worker thread).
    static int Sps, N, SamplesPerBeat, BarLen;
    static int[][] Chords, Melody;
    static int[] Roots;
    static readonly object renderLock = new();

    // Returns interleaved stereo float data for each stem.
    public static float[][] Render(Song song)
    {
        lock (renderLock) return RenderLocked(song);
    }

    static float[][] RenderLocked(Song song)
    {
        Sps = (int)Math.Round(SampleRate * 60.0 / song.bpm / 4.0);
        N = Sps * StepsPerBar * Bars;
        SamplesPerBeat = Sps * 4;
        BarLen = Sps * StepsPerBar;
        Chords = song.chords; Roots = song.roots; Melody = song.melody;

        var L = new float[Stems][];
        var R = new float[Stems][];
        for (int s = 0; s < Stems; s++) { L[s] = new float[N]; R[s] = new float[N]; }

        RenderDrums(L[0], R[0]);
        RenderBass(L[1], R[1]);
        RenderHarmony(L[2], R[2]);
        RenderLead(L[3], R[3]);

        // Balance: bring each stem to a target loudness (RMS, dBFS) so layers sit together...
        float[] targetDb = { -18f, -20f, -21f, -21f };
        for (int s = 0; s < Stems; s++)
        {
            double sum = 0;
            for (int i = 0; i < N; i++) sum += L[s][i] * L[s][i] + R[s][i] * R[s][i];
            float rms = (float)Math.Sqrt(sum / (2.0 * N)) + 1e-9f;
            float k = (float)Math.Pow(10, targetDb[s] / 20.0) / rms;
            for (int i = 0; i < N; i++) { L[s][i] *= k; R[s][i] *= k; }
        }

        // ...then normalize all stems together so the full mix peaks just under 0 dBFS.
        float peak = 1e-6f;
        for (int i = 0; i < N; i++)
        {
            float l = 0f, r = 0f;
            for (int s = 0; s < Stems; s++) { l += L[s][i]; r += R[s][i]; }
            peak = Math.Max(peak, Math.Max(Math.Abs(l), Math.Abs(r)));
        }
        // A little extra drive into the soft clipper: denser, more "finished" loudness.
        float g = 1.1f / peak;

        var outData = new float[Stems][];
        for (int s = 0; s < Stems; s++)
        {
            var d = new float[N * 2];
            for (int i = 0; i < N; i++) { d[2 * i] = SoftClip(L[s][i] * g); d[2 * i + 1] = SoftClip(R[s][i] * g); }
            outData[s] = d;
        }
        return outData;
    }

    static bool IsChorus(int bar) => bar >= ChorusBar;
    // The last beat of the build bar is silent for kick, bass, and stabs: the "breath" before the drop.
    static bool InDropGap(int bar, int step) => bar == BuildBar && step >= 12;

    // ---------------- drums ----------------

    static void RenderDrums(float[] L, float[] R)
    {
        var rng = new Random(11);
        var clapBus = new float[N];

        for (int bar = 0; bar < Bars; bar++)
        {
            int barStart = bar * BarLen;
            bool chorus = IsChorus(bar);

            for (int step = 0; step < StepsPerBar; step++)
            {
                int t0 = barStart + step * Sps;
                bool gap = InDropGap(bar, step);
                int swing = step % 2 == 1 ? (int)(Sps * Swing) : 0;

                if (step % 4 == 0 && !gap) AddKick(L, R, t0);

                if ((step == 4 || step == 12) && !gap) AddClap(L, R, clapBus, t0, rng, 1f);

                // Hats: 8ths with ghosted 16ths in the verse, full 16ths + open off-beats in the chorus.
                if (!(bar == BuildBar && step >= 8))
                {
                    float[] vel = chorus ? new[] { 0.5f, 0.25f, 0.7f, 0.3f } : new[] { 0.45f, 0.12f, 0.55f, 0.15f };
                    float v = vel[step % 4] * (0.85f + 0.3f * (float)rng.NextDouble());
                    if (chorus && step % 4 == 2) AddHat(L, R, t0 + swing, rng, 0.55f, 0.11f, -0.3f);
                    else AddHat(L, R, t0 + swing, rng, v, 0.028f, 0.3f);
                }

                // Hat roll (triplet 32nds) to turn each 4-bar phrase.
                if ((bar % 4 == 3) && bar != BuildBar && step >= 14)
                    for (int k = 0; k < 3; k++) AddHat(L, R, t0 + k * Sps / 3, rng, 0.25f + 0.1f * k, 0.02f, 0.5f);

                // Syncopated woodblock perc: the groove's "ear candy".
                if (step == 10 || (chorus && step == 3)) AddPerc(L, R, t0 + swing, chorus ? 0.5f : 0.35f, step == 3 ? -0.5f : 0.5f);

                // Snare roll: 16ths then 32nds, rising, through the second half of the build bar...
                if (bar == BuildBar && step >= 8)
                {
                    float rise = (step - 8) / 8f;
                    AddSnare(L, R, clapBus, t0, rng, 0.3f + 0.6f * rise, 1f + 0.5f * rise);
                    if (step >= 12) AddSnare(L, R, clapBus, t0 + Sps / 2, rng, 0.35f + 0.6f * rise, 1.1f + 0.5f * rise);
                }
                // ...and a short one to turn the loop back to the top.
                if (bar == Bars - 1 && step >= 13)
                    AddSnare(L, R, clapBus, t0, rng, 0.35f + 0.15f * (step - 13), 1.2f);
            }
        }

        // Riser into the drop, then the impact.
        AddRiser(L, R, (BuildBar - 1) * BarLen, 2 * BarLen, rng);
        AddCrash(L, R, ChorusBar * BarLen, rng, 1f);
        AddBoom(L, R, ChorusBar * BarLen);
        AddCrash(L, R, 0, rng, 0.6f);

        // Short bright plate on claps and snares (no 80s gate).
        Reverb(clapBus, clapBus, 0.8f, 0.35f, out var wl, out var wr);
        for (int i = 0; i < N; i++) { L[i] += wl[i] * 0.4f; R[i] += wr[i] * 0.4f; }
    }

    static void AddKick(float[] L, float[] R, int t0)
    {
        int len = (int)(0.32 * SampleRate);
        double phase = 0;
        for (int j = 0; j < len; j++)
        {
            int i = (t0 + j) % N;
            double t = j / (double)SampleRate;
            double f = 50 + 190 * Math.Exp(-t * 38);
            phase += f / SampleRate;
            double body = Math.Sin(2 * Math.PI * phase) * Math.Exp(-t * 8.5);
            double click = Math.Exp(-t * 1400) * 0.7;
            float v = (float)Math.Tanh((body + click) * 2.2) * 0.95f;
            L[i] += v; R[i] += v;
        }
    }

    static void AddClap(float[] L, float[] R, float[] bus, int t0, Random rng, float vel)
    {
        int len = (int)(0.3 * SampleRate);
        double[] offs = { 0.0, 0.008, 0.017, 0.027 };
        float lp1 = 0f, lp2 = 0f;
        for (int j = 0; j < len; j++)
        {
            int i = (t0 + j) % N;
            double t = j / (double)SampleRate;
            float n = (float)(rng.NextDouble() * 2 - 1);
            lp1 += (n - lp1) * 0.12f;
            float hp = n - lp1;
            lp2 += (hp - lp2) * 0.55f;            // band around ~1-2 kHz
            double env = 0;
            for (int o = 0; o < offs.Length; o++)
                if (t >= offs[o]) env += Math.Exp(-(t - offs[o]) * (o == offs.Length - 1 ? 18 : 140));
            double body = Math.Sin(2 * Math.PI * 205 * t) * Math.Exp(-t * 32) * 0.35;
            double v = (lp2 * env * 0.8 + body) * vel * 0.75;
            float spread = (float)(Math.Sin(t * 230) * 0.15);
            L[i] += (float)v * (1f + spread); R[i] += (float)v * (1f - spread);
            bus[i] += (float)v;
        }
    }

    static void AddSnare(float[] L, float[] R, float[] bus, int t0, Random rng, float vel, float pitch)
    {
        int len = (int)(0.16 * SampleRate);
        float lp = 0f;
        for (int j = 0; j < len; j++)
        {
            int i = (t0 + j) % N;
            double t = j / (double)SampleRate;
            float n = (float)(rng.NextDouble() * 2 - 1);
            lp += (n - lp) * 0.25f;
            float hp = n - lp;
            double tone = Math.Sin(2 * Math.PI * 190 * pitch * t) * Math.Exp(-t * 30) * 0.5;
            double v = (tone + hp * Math.Exp(-t * 24) * 0.7) * vel * 0.6;
            L[i] += (float)v; R[i] += (float)v;
            bus[i] += (float)v * 0.6f;
        }
    }

    static void AddHat(float[] L, float[] R, int t0, Random rng, float vel, float decay, float pan)
    {
        int len = (int)(decay * 5 * SampleRate);
        float lp = 0f;
        for (int j = 0; j < len; j++)
        {
            int i = (t0 + j) % N;
            double t = j / (double)SampleRate;
            float n = (float)(rng.NextDouble() * 2 - 1);
            lp += (n - lp) * 0.7f;
            float hp = n - lp;
            float v = hp * (float)Math.Exp(-t / decay) * vel * 0.24f;
            L[i] += v * (1f - Math.Max(0f, pan)); R[i] += v * (1f + Math.Min(0f, pan));
        }
    }

    static void AddPerc(float[] L, float[] R, int t0, float vel, float pan)
    {
        int len = (int)(0.12 * SampleRate);
        for (int j = 0; j < len; j++)
        {
            int i = (t0 + j) % N;
            double t = j / (double)SampleRate;
            double v = (Math.Sin(2 * Math.PI * 830 * t) + 0.5 * Math.Sin(2 * Math.PI * 1270 * t)) * Math.Exp(-t * 48) * vel * 0.35;
            L[i] += (float)v * (1f - Math.Max(0f, pan)); R[i] += (float)v * (1f + Math.Min(0f, pan));
        }
    }

    // Noise swept up through a resonant band-pass, swelling into the drop.
    static void AddRiser(float[] L, float[] R, int t0, int len, Random rng)
    {
        double lowL = 0, bandL = 0, lowR = 0, bandR = 0;
        for (int j = 0; j < len; j++)
        {
            int i = (t0 + j) % N;
            double k = j / (double)len;
            double fc = 250 * Math.Pow(5500 / 250.0, k);
            double f = 2 * Math.Sin(Math.PI * fc / SampleRate), q = 0.35;
            double nl = rng.NextDouble() * 2 - 1, nr = rng.NextDouble() * 2 - 1;
            lowL += f * bandL; bandL += f * (nl - lowL - q * bandL);
            lowR += f * bandR; bandR += f * (nr - lowR - q * bandR);
            double env = k * k * 0.22;
            L[i] += (float)(bandL * env); R[i] += (float)(bandR * env);
        }
    }

    static void AddBoom(float[] L, float[] R, int t0)
    {
        int len = (int)(1.4 * SampleRate);
        double phase = 0;
        for (int j = 0; j < len; j++)
        {
            int i = (t0 + j) % N;
            double t = j / (double)SampleRate;
            phase += (34 + 40 * Math.Exp(-t * 6)) / SampleRate;
            float v = (float)(Math.Tanh(Math.Sin(2 * Math.PI * phase) * 1.8) * Math.Exp(-t * 2.6) * 0.6);
            L[i] += v; R[i] += v;
        }
    }

    static void AddCrash(float[] L, float[] R, int t0, Random rng, float vel)
    {
        int len = (int)(2.2 * SampleRate);
        float lpl = 0f, lpr = 0f;
        for (int j = 0; j < len; j++)
        {
            int i = (t0 + j) % N;
            double t = j / (double)SampleRate;
            float nl = (float)(rng.NextDouble() * 2 - 1), nr = (float)(rng.NextDouble() * 2 - 1);
            lpl += (nl - lpl) * 0.5f; lpr += (nr - lpr) * 0.5f;
            float env = (float)(Math.Exp(-t * 2.2) * 0.22) * vel;
            L[i] += (nl - lpl) * env; R[i] += (nr - lpr) * env;
        }
    }

    // ---------------- bass ----------------

    // Verse: a syncopated 3-3-2 saw bass. Chorus: a held sub under bouncing octave stabs.
    static readonly int[] VerseBass = { 0, 3, 0, 3, 3, 0, 6, 2, 0, 8, 3, 0, 11, 3, 0, 14, 2, 12 };   // (step, len, +semis)*
    static readonly int[] ChorusBass = { 2, 2, 12, 6, 2, 12, 10, 2, 12, 14, 1, 12, 15, 1, 19 };

    static void RenderBass(float[] L, float[] R)
    {
        for (int bar = 0; bar < Bars; bar++)
        {
            int root = Roots[bar];
            bool chorus = IsChorus(bar);
            if (chorus) RenderSub(L, R, bar * BarLen, BarLen, Mtof(root));
            var pat = chorus ? ChorusBass : VerseBass;
            for (int k = 0; k < pat.Length; k += 3)
            {
                if (InDropGap(bar, pat[k])) continue;
                int t0 = (bar * StepsPerBar + pat[k]) * Sps;
                RenderBassNote(L, R, t0, (int)(Sps * (pat[k + 1] - 0.15)), Mtof(root + pat[k + 2]), chorus ? 0f : 0.5f, chorus ? 1.4f : 1f);
            }
        }
        ApplyPump(L, R, 0.7f);
    }

    static void RenderSub(float[] L, float[] R, int t0, int len, double f)
    {
        double ph = 0;
        for (int j = 0; j < len; j++)
        {
            int i = (t0 + j) % N;
            ph += f / SampleRate; if (ph >= 1) ph -= 1;
            double env = Math.Min(1, j / (0.005 * SampleRate)) * Math.Min(1, (len - j) / (0.01 * SampleRate));
            float v = (float)(Math.Tanh(Math.Sin(2 * Math.PI * ph) * 1.4) * env * 0.42);
            L[i] += v; R[i] += v;
        }
    }

    static void RenderBassNote(float[] L, float[] R, int t0, int len, double f, float subAmt, float bright)
    {
        double ph = 0, ph2 = 0.37, sub = 0;
        double lp1 = 0, lp2 = 0;
        for (int j = 0; j < len; j++)
        {
            int i = (t0 + j) % N;
            double t = j / (double)SampleRate;
            double dt = f / SampleRate, dt2 = f * 1.006 / SampleRate;
            ph += dt; if (ph >= 1) ph -= 1;
            ph2 += dt2; if (ph2 >= 1) ph2 -= 1;
            sub += dt * 0.5; if (sub >= 1) sub -= 1;
            double saw = (2 * ph - 1 - PolyBlep(ph, dt)) + (2 * ph2 - 1 - PolyBlep(ph2, dt2));
            double cutoff = 220 + 2600 * bright * Math.Exp(-t * 18);
            double a = 1 - Math.Exp(-2 * Math.PI * cutoff / SampleRate);
            lp1 += (saw * 0.5 - lp1) * a; lp2 += (lp1 - lp2) * a;
            double env = Math.Min(1, t / 0.003) * (0.75 + 0.25 * Math.Exp(-t * 12)) * Math.Min(1, (len - j) / (0.006 * SampleRate));
            float v = (float)((Math.Tanh(lp2 * 1.6) * 0.8 + Math.Sin(2 * Math.PI * sub) * subAmt) * env * 0.5);
            L[i] += v; R[i] += v;
        }
    }

    // ---------------- harmony: pad + arp (verse) / chord stabs (chorus) ----------------

    static readonly int[] StabSteps = { 0, 3, 6, 10, 12 };   // future-bass syncopation

    static void RenderHarmony(float[] L, float[] R)
    {
        var padL = new float[N]; var padR = new float[N];
        int overlap = (int)(0.2 * SampleRate);

        // Pad: wide supersaw chords, slow attack, slow filter LFO. Darker in the verse.
        for (int bar = 0; bar < Bars; bar++)
        {
            var c = Chords[bar];
            var notes = new[] { c[0] - 12, c[0], c[1], c[2], c[3] };
            float vol = IsChorus(bar) ? 1f : 0.8f;
            for (int k = 0; k < notes.Length; k++)
            {
                double f = Mtof(notes[k]);
                double[] detune = { -11, 0, 11 };
                float[] pan = { -0.85f, 0f, 0.85f };
                for (int v = 0; v < 3; v++)
                    RenderPadVoice(padL, padR, bar * BarLen, BarLen + overlap, f * Math.Pow(2, detune[v] / 1200.0), pan[v] * (k % 2 == 0 ? 1 : -1), bar * 31 + k * 7 + v, vol);
            }
        }

        // Verse arp: plucky 16ths over the chord. Chorus: syncopated chord stabs.
        var arpL = new float[N]; var arpR = new float[N];
        int[] pattern = { 0, 1, 2, 3, 4, 3, 2, 1, 0, 2, 4, 5, 4, 2, 3, 1 };
        for (int bar = 0; bar < Bars; bar++)
        {
            var c = Chords[bar];
            if (!IsChorus(bar))
            {
                int[] tones = { c[0] + 12, c[1] + 12, c[2] + 12, c[3] + 12, c[0] + 24, c[1] + 24 };
                for (int step = 0; step < StepsPerBar; step++)
                {
                    if (InDropGap(bar, step)) continue;
                    int t0 = (bar * StepsPerBar + step) * Sps;
                    float pan = step % 2 == 0 ? -0.45f : 0.45f;
                    float vel = step % 4 == 0 ? 1f : 0.65f;
                    RenderPluck(arpL, arpR, t0, (int)(Sps * 1.6), Mtof(tones[pattern[step]]), pan, vel);
                }
            }
            else
            {
                foreach (int step in StabSteps)
                {
                    int t0 = (bar * StepsPerBar + step) * Sps;
                    for (int k = 0; k < 4; k++)
                        RenderStab(arpL, arpR, t0, (int)(Sps * 2.2), Mtof(c[k] + 12), k, step == 0 ? 1f : 0.8f);
                }
            }
        }
        PingPong(arpL, arpR, Sps * 3, 0.38f, out var dl, out var dr);

        for (int i = 0; i < N; i++)
        {
            L[i] = padL[i] * 0.5f + arpL[i] * 0.4f + dl[i] * 0.2f;
            R[i] = padR[i] * 0.5f + arpR[i] * 0.4f + dr[i] * 0.2f;
        }
        Reverb(L, R, 0.86f, 0.3f, out var wl, out var wr);
        for (int i = 0; i < N; i++) { L[i] += wl[i] * 0.4f; R[i] += wr[i] * 0.4f; }
        ApplyPump(L, R, 0.5f);
    }

    static void RenderPadVoice(float[] L, float[] R, int t0, int len, double f, float pan, int seed, float vol)
    {
        double ph = new Random(seed).NextDouble();
        double lp1 = 0, lp2 = 0;
        float gl = 1f - Math.Max(0f, pan), gr = 1f + Math.Min(0f, pan);
        for (int j = 0; j < len; j++)
        {
            int i = (t0 + j) % N;
            double t = j / (double)SampleRate;
            double dt = f / SampleRate;
            ph += dt; if (ph >= 1) ph -= 1;
            double saw = 2 * ph - 1 - PolyBlep(ph, dt);
            double globalT = (t0 + j) / (double)SampleRate;
            double cutoff = (900 + 600 * Math.Sin(2 * Math.PI * globalT / 9.0)) * (0.7 + 0.3 * vol);
            double a = 1 - Math.Exp(-2 * Math.PI * cutoff / SampleRate);
            lp1 += (saw - lp1) * a; lp2 += (lp1 - lp2) * a;
            double attack = Math.Min(1, t / 0.35);
            double release = Math.Min(1, (len - j) / (0.25 * SampleRate));
            float v = (float)(lp2 * attack * release * 0.06 * vol);
            L[i] += v * gl; R[i] += v * gr;
        }
    }

    static void RenderPluck(float[] L, float[] R, int t0, int len, double f, float pan, float vel)
    {
        double ph = 0, lp = 0;
        float gl = 1f - Math.Max(0f, pan), gr = 1f + Math.Min(0f, pan);
        for (int j = 0; j < len; j++)
        {
            int i = (t0 + j) % N;
            double t = j / (double)SampleRate;
            ph += f / SampleRate; if (ph >= 1) ph -= 1;
            double pulse = ph < 0.3 ? 1 : -1;
            double cutoff = 600 + 4800 * Math.Exp(-t * 32);
            lp += (pulse - lp) * (1 - Math.Exp(-2 * Math.PI * cutoff / SampleRate));
            double env = Math.Min(1, t / 0.002) * Math.Exp(-t * 14);
            float v = (float)(lp * env * 0.11 * vel);
            L[i] += v * gl; R[i] += v * gr;
        }
    }

    // One chord tone of a future-bass stab: three detuned saws, a bright filter snap, a quick fall.
    static void RenderStab(float[] L, float[] R, int t0, int len, double f, int voice, float vel)
    {
        double[] detune = { -12, 0, 12 };
        var ph = new double[3];
        var rng = new Random(t0 + voice * 101);
        for (int v = 0; v < 3; v++) ph[v] = rng.NextDouble();
        double lpL = 0, lpL2 = 0, lpR = 0, lpR2 = 0;
        for (int j = 0; j < len; j++)
        {
            int i = (t0 + j) % N;
            double t = j / (double)SampleRate;
            double sl = 0, sr = 0;
            for (int v = 0; v < 3; v++)
            {
                double dt = f * Math.Pow(2, detune[v] / 1200.0) / SampleRate;
                ph[v] += dt; if (ph[v] >= 1) ph[v] -= 1;
                double saw = 2 * ph[v] - 1 - PolyBlep(ph[v], dt);
                sl += saw * (v == 2 ? 0.4 : 1); sr += saw * (v == 0 ? 0.4 : 1);
            }
            double cutoff = 900 + 6000 * Math.Exp(-t * 16);
            double a = 1 - Math.Exp(-2 * Math.PI * cutoff / SampleRate);
            lpL += (sl - lpL) * a; lpL2 += (lpL - lpL2) * a;
            lpR += (sr - lpR) * a; lpR2 += (lpR - lpR2) * a;
            double env = Math.Min(1, t / 0.003) * Math.Exp(-t * 7) * Math.Min(1, (len - j) / (0.01 * SampleRate));
            L[i] += (float)(lpL2 * env * 0.05 * vel);
            R[i] += (float)(lpR2 * env * 0.05 * vel);
        }
    }

    // ---------------- lead: vocal-chop synth ----------------

    // Formants (Hz) and gains for sung vowels; the lead cycles through them like chopped vocals.
    static readonly double[][] Vowels =
    {
        new double[] { 800, 1150, 2900 },   // "ah"
        new double[] { 450, 800, 2830 },    // "oh"
        new double[] { 350, 2000, 2800 },   // "ee"
        new double[] { 530, 1840, 2480 },   // "ay"
    };
    static readonly int[] VowelOrder = { 0, 1, 0, 3, 2, 0, 1, 3 };

    static void RenderLead(float[] L, float[] R)
    {
        var dryL = new float[N]; var dryR = new float[N];
        int noteIndex = 0;
        for (int bar = 0; bar < Bars; bar++)
        {
            var m = Melody[bar];
            for (int k = 0; k < m.Length; k += 3, noteIndex++)
            {
                int t0 = (bar * StepsPerBar + m[k]) * Sps;
                int len = m[k + 1] * Sps;
                double f = Mtof(m[k + 2]);
                RenderVoxNote(dryL, dryR, t0, len, f, Vowels[VowelOrder[noteIndex % VowelOrder.Length]]);
                // The chorus doubles the hook an octave up with a glassy pluck.
                if (IsChorus(bar)) RenderPluck(dryL, dryR, t0, Math.Min(len, Sps * 3), f * 2, 0f, 0.9f);
            }
        }
        PingPong(dryL, dryR, Sps * 3, 0.36f, out var dl, out var dr);
        for (int i = 0; i < N; i++) { L[i] = dryL[i] + dl[i] * 0.28f; R[i] = dryR[i] + dr[i] * 0.28f; }
        Reverb(L, R, 0.87f, 0.25f, out var wl, out var wr);
        for (int i = 0; i < N; i++) { L[i] += wl[i] * 0.38f; R[i] += wr[i] * 0.38f; }
        ApplyPump(L, R, 0.2f);
    }

    static void RenderVoxNote(float[] L, float[] R, int t0, int len, double f, double[] formants)
    {
        double[] detune = { -7, 0, 7 };
        float[] pan = { -0.35f, 0f, 0.35f };
        double[] fgain = { 1.0, 0.55, 0.25 };
        var ph = new double[3];
        var rng = new Random(t0);
        for (int v = 0; v < 3; v++) ph[v] = rng.NextDouble();
        var lowL = new double[3]; var bandL = new double[3];
        var lowR = new double[3]; var bandR = new double[3];
        var ff = new double[3];
        for (int k = 0; k < 3; k++) ff[k] = 2 * Math.Sin(Math.PI * formants[k] / SampleRate);
        const double q = 0.14;
        double toneL = 0, toneR = 0;
        int rel = (int)(0.07 * SampleRate);
        for (int j = 0; j < len + rel; j++)
        {
            int i = (t0 + j) % N;
            double t = j / (double)SampleRate;
            double scoop = -90 * Math.Exp(-t * 45);   // a sung slide up into the note (cents)
            double vib = t > 0.18 ? Math.Sin(2 * Math.PI * 5.5 * t) * 16 * Math.Min(1, (t - 0.18) / 0.2) : 0;
            double sl = 0, sr = 0;
            for (int v = 0; v < 3; v++)
            {
                double dt = f * Math.Pow(2, (detune[v] + scoop + vib) / 1200.0) / SampleRate;
                ph[v] += dt; if (ph[v] >= 1) ph[v] -= 1;
                double saw = 2 * ph[v] - 1 - PolyBlep(ph[v], dt);
                sl += saw * (1 - Math.Max(0, pan[v]));
                sr += saw * (1 + Math.Min(0, pan[v]));
            }
            double ol = 0, orr = 0;
            for (int k = 0; k < 3; k++)
            {
                lowL[k] += ff[k] * bandL[k]; bandL[k] += ff[k] * (sl - lowL[k] - q * bandL[k]);
                lowR[k] += ff[k] * bandR[k]; bandR[k] += ff[k] * (sr - lowR[k] - q * bandR[k]);
                ol += bandL[k] * fgain[k]; orr += bandR[k] * fgain[k];
            }
            // A little of the plain tone underneath keeps the pitch clear.
            double a = 1 - Math.Exp(-2 * Math.PI * 2200 / SampleRate);
            toneL += (sl - toneL) * a; toneR += (sr - toneR) * a;
            double env = Math.Min(1, t / 0.006) * (0.8 + 0.2 * Math.Exp(-t * 8));
            if (j > len) env *= Math.Exp(-(j - len) / (0.025 * SampleRate));
            L[i] += (float)((ol * 0.12 + toneL * 0.25) * env * 0.06);
            R[i] += (float)((orr * 0.12 + toneR * 0.25) * env * 0.06);
        }
    }

    // ---------------- effects ----------------

    // Sidechain-style pump: duck on every beat (as if keyed from the kick).
    static void ApplyPump(float[] L, float[] R, float depth)
    {
        for (int i = 0; i < N; i++)
        {
            double tb = (i % SamplesPerBeat) / (double)SampleRate;
            float g = 1f - depth * (float)Math.Exp(-tb * 9);
            L[i] *= g; R[i] *= g;
        }
    }

    // Ping-pong delay, run twice around the loop so the tails wrap seamlessly.
    static void PingPong(float[] inL, float[] inR, int delay, float fb, out float[] outL, out float[] outR)
    {
        outL = new float[N]; outR = new float[N];
        var bl = new float[delay]; var br = new float[delay];
        int idx = 0;
        for (int pass = 0; pass < 2; pass++)
            for (int i = 0; i < N; i++)
            {
                float dl = bl[idx], dr = br[idx];
                bl[idx] = (inL[i] + inR[i]) * 0.5f + dr * fb;
                br[idx] = dl * fb;
                idx = (idx + 1) % delay;
                if (pass == 1) { outL[i] = dl; outR[i] = dr; }
            }
    }

    // Freeverb-style stereo reverb (6 combs + 2 allpasses per side), two passes for seamless looping.
    static void Reverb(float[] inL, float[] inR, float roomFeedback, float damp, out float[] outL, out float[] outR)
    {
        int[] combs = { 1116, 1188, 1277, 1356, 1422, 1557 };
        int[] alls = { 556, 441 };
        const int spread = 23;
        outL = new float[N]; outR = new float[N];
        var cL = new float[combs.Length][]; var cR = new float[combs.Length][];
        var cIL = new int[combs.Length]; var cIR = new int[combs.Length];
        var fL = new float[combs.Length]; var fR = new float[combs.Length];
        for (int c = 0; c < combs.Length; c++) { cL[c] = new float[combs[c]]; cR[c] = new float[combs[c] + spread]; }
        var aL = new float[alls.Length][]; var aR = new float[alls.Length][];
        var aIL = new int[alls.Length]; var aIR = new int[alls.Length];
        for (int a = 0; a < alls.Length; a++) { aL[a] = new float[alls[a]]; aR[a] = new float[alls[a] + spread]; }

        for (int pass = 0; pass < 2; pass++)
            for (int i = 0; i < N; i++)
            {
                float input = (inL[i] + inR[i]) * 0.015f;
                float sl = 0f, sr = 0f;
                for (int c = 0; c < combs.Length; c++)
                {
                    float o = cL[c][cIL[c]];
                    fL[c] = o * (1 - damp) + fL[c] * damp;
                    cL[c][cIL[c]] = input + fL[c] * roomFeedback;
                    cIL[c] = (cIL[c] + 1) % cL[c].Length;
                    sl += o;

                    o = cR[c][cIR[c]];
                    fR[c] = o * (1 - damp) + fR[c] * damp;
                    cR[c][cIR[c]] = input + fR[c] * roomFeedback;
                    cIR[c] = (cIR[c] + 1) % cR[c].Length;
                    sr += o;
                }
                for (int a = 0; a < alls.Length; a++)
                {
                    float b = aL[a][aIL[a]];
                    float o = -sl + b;
                    aL[a][aIL[a]] = sl + b * 0.5f;
                    aIL[a] = (aIL[a] + 1) % aL[a].Length;
                    sl = o;

                    b = aR[a][aIR[a]];
                    o = -sr + b;
                    aR[a][aIR[a]] = sr + b * 0.5f;
                    aIR[a] = (aIR[a] + 1) % aR[a].Length;
                    sr = o;
                }
                if (pass == 1) { outL[i] = sl; outR[i] = sr; }
            }
    }

    // ---------------- helpers ----------------

    static double Mtof(int midi) => 440.0 * Math.Pow(2, (midi - 69) / 12.0);

    static double PolyBlep(double t, double dt)
    {
        if (t < dt) { t /= dt; return t + t - t * t - 1; }
        if (t > 1 - dt) { t = (t - 1) / dt; return t * t + t + t + 1; }
        return 0;
    }

    static float SoftClip(float x) => (float)Math.Tanh(x);
}
