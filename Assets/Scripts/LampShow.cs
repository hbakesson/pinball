using UnityEngine;

// Colour life for the decorative lamps (TableBuilder.AmbientGlows: rails, inlays, chevrons, skirts,
// caps). Gameplay lamps (lanes, targets, ramp) are never touched, so guidance stays readable.
//   Title:      a slow neon sweep up the table (attract mode).
//   Play:       a gentle drift whose strength follows "heat" (recent scoring) and the multiplier.
//   Multiball:  a fast full-strength neon chase.
//   Overdrive:  off, so the all-gold look from ApplyLook shows.
//   Burst():    big moments flood every lamp with their colour, then fade back.
public class LampShow : MonoBehaviour
{
    public static LampShow I { get; private set; }

    [Header("Strength (0 = theme colour, 1 = full neon)")]
    public float titleAmount = 0.7f, playBase = 0.12f, perMultiplier = 0.07f, heatAmount = 0.45f, multiballAmount = 0.9f;
    [Header("Motion")]
    public float titleSpeed = 0.05f, playSpeed = 0.08f, multiballSpeed = 0.5f, spread = 0.035f;
    [Header("Heat")]
    public float heatPerScore = 0.05f, heatDecay = 0.1f;

    public float Heat { get; private set; }
    public float CurrentAmount { get; private set; }

    Glow[] glows;
    float[] phase;
    Color burstColor;
    float burst, burstDecay = 1f, cycle;
    int bumperStep;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => I = null;

    public void Init(TableBuilder table)
    {
        I = this;
        glows = table.AmbientGlows.ToArray();
        phase = new float[glows.Length];
        for (int i = 0; i < glows.Length; i++)
        {
            // Position along the table sets each lamp's place in the chase (bottom to top, a little diagonal).
            var p = glows[i].transform.position;
            phase[i] = p.z * spread + p.x * spread * 0.4f;
        }
    }

    public void AddHeat(float scale = 1f) => Heat = Mathf.Min(1f, Heat + heatPerScore * scale);

    // Flood the table with a colour, fading over `seconds`.
    public void Burst(Color c, float seconds = 0.6f)
    {
        burstColor = c;
        burst = 1f;
        burstDecay = 1f / Mathf.Max(0.05f, seconds);
    }

    // The next colour of the rainbow-bumper cycle.
    public Color NextBumperColor()
    {
        bumperStep = (bumperStep + 1) % Palette.Neon.Length;
        return Palette.Neon[bumperStep];
    }

    void Update()
    {
        if (glows == null) return;
        var g = PinballGame.I;
        bool playing = g && (g.State == GameState.Playing || g.State == GameState.Paused);
        float amount, speed;
        if (!playing) { amount = titleAmount; speed = titleSpeed; }
        else if (g.Overdrive) { amount = 0f; speed = 0f; }
        else if (g.Multiball) { amount = multiballAmount; speed = multiballSpeed; }
        else
        {
            amount = Mathf.Min(0.85f, playBase + perMultiplier * (g.Multiplier - 1) + heatAmount * Heat);
            speed = playSpeed * (1f + 2f * Heat);
        }

        float dt = Time.unscaledDeltaTime;
        if (g == null || g.State != GameState.Paused)
        {
            cycle += speed * dt;
            Heat = Mathf.Max(0f, Heat - heatDecay * dt);
        }
        CurrentAmount = Mathf.Lerp(CurrentAmount, amount, 1f - Mathf.Exp(-3f * dt));
        burst = Mathf.Max(0f, burst - burstDecay * dt);
        float b = burst * burst;

        for (int i = 0; i < glows.Length; i++)
        {
            var gl = glows[i];
            if (!gl) continue;
            var c = Palette.NeonAt(phase[i] - cycle);
            gl.tint = b > 0f ? Color.Lerp(c, burstColor, b) : c;
            gl.tintAmount = Mathf.Max(CurrentAmount, b);
        }
    }
}
