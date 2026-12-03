using System;

// Offline synthesizer for the PINPALL soundtrack. Pure C# (no Unity API), so it runs on a worker thread.
// Renders one 16-bar loop as four synced stereo stems: Drums, Bass, Harmony (pad + arp), Lead.
// Songs: "Neon Ricochet" (A minor, 112) and "Chrome Horizon" (D minor, 124).
public static class Composer
{
    public const int SampleRate = 44100;
    public const int Stems = 4;           // 0 drums, 1 bass, 2 harmony, 3 lead
    const int Bars = 16, StepsPerBar = 16;

    // A song is pure data: tempo, a chord voicing + bass root per bar, and a lead melody.
    public class Song
    {
        public string name;
        public double bpm;
        public int[][] chords;   // MIDI voicing per bar (3 notes)
        public int[] roots;      // bass root per bar
        public int[][] melody;   // per bar: (startStep, lengthSteps, midi)*
        public int Length => (int)Math.Round(SampleRate * 60.0 / bpm / 4.0) * StepsPerBar * Bars;
    }

    // "Neon Ricochet": A minor, 112 BPM.  Am F C G | Am F C E | F G Am Am | F G C E
    public static readonly Song NeonRicochet = new()
    {
        name = "NEON RICOCHET", bpm = 112.0,
        chords = new[]
        {
            new[] { 57, 60, 64 }, new[] { 53, 57, 60 }, new[] { 55, 60, 64 }, new[] { 55, 59, 62 },
            new[] { 57, 60, 64 }, new[] { 53, 57, 60 }, new[] { 55, 60, 64 }, new[] { 56, 59, 64 },
            new[] { 53, 57, 60 }, new[] { 55, 59, 62 }, new[] { 57, 60, 64 }, new[] { 57, 60, 64 },
            new[] { 53, 57, 60 }, new[] { 55, 59, 62 }, new[] { 55, 60, 64 }, new[] { 56, 59, 64 },
        },
        roots = new[] { 45, 41, 48, 43, 45, 41, 48, 40, 41, 43, 45, 45, 41, 43, 48, 40 },
        melody = new[]
        {
            new[] { 0, 6, 76, 6, 2, 74, 8, 4, 72, 12, 4, 69 },
            new[] { 0, 4, 72, 4, 4, 74, 8, 6, 76, 14, 2, 77 },
            new[] { 0, 6, 79, 6, 2, 76, 8, 4, 74, 12, 4, 72 },
            new[] { 0, 8, 74, 8, 4, 71, 12, 4, 74 },
            new[] { 0, 4, 76, 4, 4, 81, 8, 4, 79, 12, 4, 76 },
            new[] { 0, 6, 77, 6, 2, 76, 8, 8, 74 },
            new[] { 0, 4, 72, 4, 2, 74, 6, 2, 76, 8, 8, 79 },
            new[] { 0, 8, 80, 8, 4, 76, 12, 4, 71 },
            new[] { 0, 8, 81, 8, 4, 77, 12, 4, 81 },
            new[] { 0, 8, 83, 8, 4, 79, 12, 4, 74 },
            new[] { 0, 6, 84, 6, 2, 83, 8, 8, 81 },
            new[] { 0, 4, 76, 4, 4, 79, 8, 8, 81 },
            new[] { 0, 4, 77, 4, 4, 81, 8, 6, 84, 14, 2, 83 },
            new[] { 0, 6, 83, 6, 2, 81, 8, 8, 79 },
            new[] { 0, 4, 79, 4, 4, 76, 8, 4, 72, 12, 4, 76 },
            new[] { 0, 8, 80, 8, 4, 83, 12, 4, 80 },
        },
    };

    // "Chrome Horizon": D minor, 124 BPM.  Dm Bb F C | Dm Bb C A | Bb C Dm F | Gm Bb C A
    public static readonly Song ChromeHorizon = new()
    {
        name = "CHROME HORIZON", bpm = 124.0,
        chords = new[]
        {
            new[] { 53, 57, 62 }, new[] { 53, 58, 62 }, new[] { 53, 57, 60 }, new[] { 55, 60, 64 },
            new[] { 53, 57, 62 }, new[] { 53, 58, 62 }, new[] { 55, 60, 64 }, new[] { 57, 61, 64 },
            new[] { 53, 58, 62 }, new[] { 55, 60, 64 }, new[] { 53, 57, 62 }, new[] { 53, 57, 60 },
            new[] { 55, 58, 62 }, new[] { 53, 58, 62 }, new[] { 55, 60, 64 }, new[] { 57, 61, 64 },
        },
        roots = new[] { 38, 46, 41, 48, 38, 46, 48, 45, 46, 48, 38, 41, 43, 46, 48, 45 },
        melody = new[]
        {
            new[] { 0, 4, 74, 4, 4, 77, 8, 6, 81, 14, 2, 79 },
            new[] { 0, 6, 82, 6, 2, 81, 8, 8, 77 },
            new[] { 0, 4, 77, 4, 4, 79, 8, 4, 81, 12, 4, 84 },
            new[] { 0, 8, 79, 8, 4, 76, 12, 4, 72 },
            new[] { 0, 4, 74, 4, 2, 77, 6, 2, 81, 8, 8, 86 },
            new[] { 0, 6, 84, 6, 2, 82, 8, 8, 77 },
            new[] { 0, 4, 79, 4, 4, 76, 8, 4, 79, 12, 4, 84 },
            new[] { 0, 8, 81, 8, 4, 76, 12, 4, 73 },
            new[] { 0, 8, 82, 8, 4, 86, 12, 4, 82 },
            new[] { 0, 8, 84, 8, 4, 79, 12, 4, 76 },
            new[] { 0, 6, 81, 6, 2, 79, 8, 8, 77 },
            new[] { 0, 4, 77, 4, 4, 81, 8, 8, 84 },
            new[] { 0, 4, 79, 4, 4, 82, 8, 6, 86, 14, 2, 84 },
            new[] { 0, 6, 82, 6, 2, 81, 8, 8, 77 },
            new[] { 0, 4, 79, 4, 4, 84, 8, 4, 79, 12, 4, 76 },
            new[] { 0, 8, 73, 8, 4, 76, 12, 4, 81 },
        },
    };

    public static readonly Song[] Songs = { NeonRicochet, ChromeHorizon };

    // Per-render working set (renders run one at a time, on one worker thread).
    static int Sps, N, SamplesPerBeat;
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
        Chords = song.chords; Roots = song.roots; Melody = song.melody;

        var L = new float[Stems][];
        var R = new float[Stems][];
        for (int s = 0; s < Stems; s++) { L[s] = new float[N]; R[s] = new float[N]; }

        RenderDrums(L[0], R[0]);
        RenderBass(L[1], R[1]);
        RenderHarmony(L[2], R[2]);
        RenderLead(L[3], R[3]);

        // Balance: bring each stem to a target loudness (RMS, dBFS) so layers sit together...
        float[] targetDb = { -19f, -21f, -20f, -21.5f };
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
        float g = 0.92f / peak;

        var outData = new float[Stems][];
        for (int s = 0; s < Stems; s++)
        {
            var d = new float[N * 2];
            for (int i = 0; i < N; i++) { d[2 * i] = SoftClip(L[s][i] * g); d[2 * i + 1] = SoftClip(R[s][i] * g); }
            outData[s] = d;
        }
        return outData;
    }

    // ---------------- drums ----------------

    static void RenderDrums(float[] L, float[] R)
    {
        var rng = new Random(11);
        var snareBus = new float[N];
        var hitTimes = new System.Collections.Generic.List<int>();

        for (int bar = 0; bar < Bars; bar++)
        {
            int barStart = bar * StepsPerBar * Sps;
            bool fill = bar == 7 || bar == 15;

            for (int step = 0; step < StepsPerBar; step++)
            {
                int t0 = barStart + step * Sps;

                // Four-on-the-floor kick
                if (step % 4 == 0) AddKick(L, R, t0);

                // Backbeat snare + clap (beats 2 and 4)
                if (step == 4 || step == 12)
                {
                    AddSnare(L, R, snareBus, t0, rng, 1f);
                    hitTimes.Add(t0);
                }

                // Closed hats on 16ths with a groove accent; open hat on the off-beat 8th
                if (!(fill && step >= 12))
                {
                    float[] vel = { 0.55f, 0.22f, 0.75f, 0.28f };
                    AddHat(L, R, t0, rng, vel[step % 4], step % 4 == 2 ? 0.16f : 0.035f, step % 4 == 2 ? -0.35f : 0.3f);
                }

                // Tom fill at the end of each 8-bar phrase
                if (fill && step >= 12)
                {
                    int k = step - 12;
                    AddTom(L, R, t0, 210f - k * 32f, 0.6f - k * 0.35f);
                    if (step == 14) { AddSnare(L, R, snareBus, t0, rng, 0.7f); hitTimes.Add(t0); }
                }
            }

            if (bar == 0 || bar == 8) AddCrash(L, R, barStart, rng);
        }

        // Big 80s gated reverb on the snare: lush, then cut ~260 ms after each hit.
        Reverb(snareBus, snareBus, 0.88f, 0.25f, out var wl, out var wr);
        int gateLen = (int)(0.26 * SampleRate), last = -1_000_000, hi = 0;
        hitTimes.Sort();
        for (int i = 0; i < N; i++)
        {
            while (hi < hitTimes.Count && hitTimes[hi] <= i) last = hitTimes[hi++];
            int since = i - last;
            float gate = since < gateLen ? 1f : (float)Math.Exp(-(since - gateLen) / (0.015 * SampleRate));
            L[i] += wl[i] * 0.55f * gate;
            R[i] += wr[i] * 0.55f * gate;
        }
    }

    static void AddKick(float[] L, float[] R, int t0)
    {
        int len = (int)(0.38 * SampleRate);
        double phase = 0;
        for (int j = 0; j < len; j++)
        {
            int i = (t0 + j) % N;
            double t = j / (double)SampleRate;
            double f = 48 + 120 * Math.Exp(-t * 28);
            phase += f / SampleRate;
            double body = Math.Sin(2 * Math.PI * phase) * Math.Exp(-t * 7.5);
            double click = Math.Exp(-t * 900) * 0.6;
            float v = (float)Math.Tanh((body + click) * 1.6) * 0.95f;
            L[i] += v; R[i] += v;
        }
    }

    static void AddSnare(float[] L, float[] R, float[] bus, int t0, Random rng, float vel)
    {
        int len = (int)(0.25 * SampleRate);
        float lp = 0f;
        for (int j = 0; j < len; j++)
        {
            int i = (t0 + j) % N;
            double t = j / (double)SampleRate;
            float n = (float)(rng.NextDouble() * 2 - 1);
            lp += (n - lp) * 0.25f;
            float hp = n - lp;
            double tone = Math.Sin(2 * Math.PI * 185 * t) * Math.Exp(-t * 26) * 0.5;
            // clap: three quick bursts
            double clap = 0;
            foreach (var off in new[] { 0.0, 0.011, 0.022 })
                if (t >= off) clap += hp * Math.Exp(-(t - off) * 120) * 0.5;
            double v = (tone + hp * Math.Exp(-t * 16) * 0.65 + clap) * vel * 0.7;
            L[i] += (float)v; R[i] += (float)v;
            bus[i] += (float)v;
        }
    }

    static void AddHat(float[] L, float[] R, int t0, Random rng, float vel, float decay, float pan)
    {
        int len = (int)(decay * 4 * SampleRate);
        float lp = 0f;
        for (int j = 0; j < len; j++)
        {
            int i = (t0 + j) % N;
            double t = j / (double)SampleRate;
            float n = (float)(rng.NextDouble() * 2 - 1);
            lp += (n - lp) * 0.6f;
            float hp = n - lp;
            float v = hp * (float)Math.Exp(-t / decay) * vel * 0.22f;
            L[i] += v * (1f - Math.Max(0f, pan)); R[i] += v * (1f + Math.Min(0f, pan));
        }
    }

    static void AddTom(float[] L, float[] R, int t0, float freq, float pan)
    {
        int len = (int)(0.4 * SampleRate);
        double phase = 0;
        for (int j = 0; j < len; j++)
        {
            int i = (t0 + j) % N;
            double t = j / (double)SampleRate;
            phase += freq * (1 + 0.6 * Math.Exp(-t * 20)) / SampleRate;
            float v = (float)(Math.Sin(2 * Math.PI * phase) * Math.Exp(-t * 9) * 0.55);
            L[i] += v * (1f - Math.Max(0f, pan)); R[i] += v * (1f + Math.Min(0f, pan));
        }
    }

    static void AddCrash(float[] L, float[] R, int t0, Random rng)
    {
        int len = (int)(2.2 * SampleRate);
        float lpl = 0f, lpr = 0f;
        for (int j = 0; j < len; j++)
        {
            int i = (t0 + j) % N;
            double t = j / (double)SampleRate;
            float nl = (float)(rng.NextDouble() * 2 - 1), nr = (float)(rng.NextDouble() * 2 - 1);
            lpl += (nl - lpl) * 0.5f; lpr += (nr - lpr) * 0.5f;
            float env = (float)(Math.Exp(-t * 2.2) * 0.22);
            L[i] += (nl - lpl) * env; R[i] += (nr - lpr) * env;
        }
    }

    // ---------------- bass ----------------

    static void RenderBass(float[] L, float[] R)
    {
        for (int bar = 0; bar < Bars; bar++)
        {
            for (int e = 0; e < 8; e++)
            {
                int t0 = (bar * StepsPerBar + e * 2) * Sps;
                int midi = Roots[bar] + (e % 2 == 1 ? 12 : 0);   // octave pump
                RenderBassNote(L, R, t0, (int)(Sps * 1.85), Mtof(midi));
            }
        }
        ApplyPump(L, R, 0.55f);
    }

    static void RenderBassNote(float[] L, float[] R, int t0, int len, double f)
    {
        double ph = 0, sub = 0;
        double lp1 = 0, lp2 = 0;
        for (int j = 0; j < len; j++)
        {
            int i = (t0 + j) % N;
            double t = j / (double)SampleRate;
            double dt = f / SampleRate;
            ph += dt; if (ph >= 1) ph -= 1;
            sub += dt * 0.5; if (sub >= 1) sub -= 1;
            double saw = 2 * ph - 1 - PolyBlep(ph, dt);
            double cutoff = 260 + 2400 * Math.Exp(-t * 22);
            double a = 1 - Math.Exp(-2 * Math.PI * cutoff / SampleRate);
            lp1 += (saw - lp1) * a; lp2 += (lp1 - lp2) * a;
            double env = Math.Min(1, t / 0.003) * (0.75 + 0.25 * Math.Exp(-t * 12)) * Math.Min(1, (len - j) / (0.006 * SampleRate));
            float v = (float)((lp2 * 0.8 + Math.Sin(2 * Math.PI * sub) * 0.45) * env * 0.5);
            L[i] += v; R[i] += v;
        }
    }

    // ---------------- harmony: pad + arpeggio ----------------

    static void RenderHarmony(float[] L, float[] R)
    {
        var padL = new float[N]; var padR = new float[N];
        int barLen = StepsPerBar * Sps;
        int overlap = (int)(0.2 * SampleRate);

        // Pad: wide supersaw chords, slow attack, slow filter LFO.
        for (int bar = 0; bar < Bars; bar++)
        {
            var notes = new[] { Chords[bar][0] - 12, Chords[bar][0], Chords[bar][1], Chords[bar][2] };
            for (int k = 0; k < notes.Length; k++)
            {
                double f = Mtof(notes[k]);
                double[] detune = { -9, 0, 9 };
                float[] pan = { -0.8f, 0f, 0.8f };
                for (int v = 0; v < 3; v++)
                    RenderPadVoice(padL, padR, bar * barLen, barLen + overlap, f * Math.Pow(2, detune[v] / 1200.0), pan[v] * (k % 2 == 0 ? 1 : -1), bar * 31 + k * 7 + v);
            }
        }

        // Arp: plucky pulse on 16ths over the chord, ping-pong delayed.
        var arpL = new float[N]; var arpR = new float[N];
        int[] pattern = { 0, 1, 2, 3, 2, 1, 0, 1, 0, 1, 2, 4, 5, 4, 2, 1 };
        for (int bar = 0; bar < Bars; bar++)
        {
            var c = Chords[bar];
            int[] tones = { c[0] + 12, c[1] + 12, c[2] + 12, c[0] + 24, c[1] + 24, c[2] + 24 };
            for (int step = 0; step < StepsPerBar; step++)
            {
                int t0 = (bar * StepsPerBar + step) * Sps;
                float pan = step % 2 == 0 ? -0.45f : 0.45f;
                float vel = step % 4 == 0 ? 1f : 0.7f;
                RenderPluck(arpL, arpR, t0, (int)(Sps * 1.6), Mtof(tones[pattern[step]]), pan, vel);
            }
        }
        PingPong(arpL, arpR, Sps * 3, 0.42f, out var dl, out var dr);

        for (int i = 0; i < N; i++)
        {
            L[i] = padL[i] * 0.55f + arpL[i] * 0.32f + dl[i] * 0.22f;
            R[i] = padR[i] * 0.55f + arpR[i] * 0.32f + dr[i] * 0.22f;
        }
        Reverb(L, R, 0.86f, 0.3f, out var wl, out var wr);
        for (int i = 0; i < N; i++) { L[i] += wl[i] * 0.45f; R[i] += wr[i] * 0.45f; }
        ApplyPump(L, R, 0.35f);
    }

    static void RenderPadVoice(float[] L, float[] R, int t0, int len, double f, float pan, int seed)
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
            double cutoff = 1100 + 650 * Math.Sin(2 * Math.PI * globalT / 9.0);
            double a = 1 - Math.Exp(-2 * Math.PI * cutoff / SampleRate);
            lp1 += (saw - lp1) * a; lp2 += (lp1 - lp2) * a;
            double attack = Math.Min(1, t / 0.35);
            double release = Math.Min(1, (len - j) / (0.25 * SampleRate));
            float v = (float)(lp2 * attack * release * 0.07);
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
            double cutoff = 600 + 5200 * Math.Exp(-t * 30);
            lp += (pulse - lp) * (1 - Math.Exp(-2 * Math.PI * cutoff / SampleRate));
            double env = Math.Min(1, t / 0.002) * Math.Exp(-t * 13);
            float v = (float)(lp * env * 0.12 * vel);
            L[i] += v * gl; R[i] += v * gr;
        }
    }

    // ---------------- lead ----------------

    static void RenderLead(float[] L, float[] R)
    {
        var dryL = new float[N]; var dryR = new float[N];
        for (int bar = 0; bar < Bars; bar++)
        {
            var m = Melody[bar];
            for (int k = 0; k < m.Length; k += 3)
            {
                int t0 = (bar * StepsPerBar + m[k]) * Sps;
                int len = m[k + 1] * Sps;
                RenderLeadNote(dryL, dryR, t0, len, Mtof(m[k + 2]));
            }
        }
        PingPong(dryL, dryR, Sps * 3, 0.38f, out var dl, out var dr);
        for (int i = 0; i < N; i++) { L[i] = dryL[i] + dl[i] * 0.3f; R[i] = dryR[i] + dr[i] * 0.3f; }
        Reverb(L, R, 0.87f, 0.25f, out var wl, out var wr);
        for (int i = 0; i < N; i++) { L[i] += wl[i] * 0.4f; R[i] += wr[i] * 0.4f; }
    }

    static void RenderLeadNote(float[] L, float[] R, int t0, int len, double f)
    {
        double[] detune = { -14, -6, 0, 6, 14 };
        float[] pan = { -0.7f, -0.3f, 0f, 0.3f, 0.7f };
        var ph = new double[5];
        var rng = new Random(t0);
        for (int v = 0; v < 5; v++) ph[v] = rng.NextDouble();
        double lp1L = 0, lp2L = 0, lp1R = 0, lp2R = 0;
        int rel = (int)(0.12 * SampleRate);
        for (int j = 0; j < len + rel; j++)
        {
            int i = (t0 + j) % N;
            double t = j / (double)SampleRate;
            double vib = t > 0.22 ? Math.Sin(2 * Math.PI * 5.6 * t) * 14 * Math.Min(1, (t - 0.22) / 0.2) : 0;
            double sl = 0, sr = 0;
            for (int v = 0; v < 5; v++)
            {
                double fv = f * Math.Pow(2, (detune[v] + vib) / 1200.0);
                double dt = fv / SampleRate;
                ph[v] += dt; if (ph[v] >= 1) ph[v] -= 1;
                double saw = 2 * ph[v] - 1 - PolyBlep(ph[v], dt);
                sl += saw * (1 - Math.Max(0, pan[v]));
                sr += saw * (1 + Math.Min(0, pan[v]));
            }
            double cutoff = 1800 + 3800 * Math.Exp(-t * 6);
            double a = 1 - Math.Exp(-2 * Math.PI * cutoff / SampleRate);
            lp1L += (sl - lp1L) * a; lp2L += (lp1L - lp2L) * a;
            lp1R += (sr - lp1R) * a; lp2R += (lp1R - lp2R) * a;
            double env = Math.Min(1, t / 0.008) * (0.7 + 0.3 * Math.Exp(-t * 5));
            if (j > len) env *= Math.Exp(-(j - len) / (0.03 * SampleRate));
            L[i] += (float)(lp2L * env * 0.05);
            R[i] += (float)(lp2R * env * 0.05);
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
