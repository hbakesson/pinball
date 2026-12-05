using UnityEngine;

// Emissive glow that can flash on hit and decays back to its idle level.
public class Glow : MonoBehaviour
{
    public Color color;
    public float idle = 1.2f, flashPeak = 6f, decay = 8f;
    public Light lamp;           // optional real light that follows the glow level
    public float lampScale = 0.5f;
    Material mat;
    float level;
    Vector3 baseScale;
    float pop;
    // Colour layers on top of the theme colour (brightness is kept): a steady tint the lamp show
    // drives, and a flash tint that fades out on its own (rainbow bumpers).
    [System.NonSerialized] public Color tint;
    [System.NonSerialized] public float tintAmount;
    Color flashTint;
    float flashTintAmount;

    static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

    public void Init(Material m, Color c, float idleIntensity)
    {
        mat = m; color = c; idle = idleIntensity; level = idle;
        baseScale = transform.localScale;
        Apply();
    }

    public void Flash(float popAmount = 0.15f)
    {
        level = flashPeak;
        pop = popAmount;
    }

    public void SetIdle(float v) { idle = v; }

    public void FlashTint(Color c, float popAmount = 0.15f)
    {
        flashTint = c;
        flashTintAmount = 1f;
        Flash(popAmount);
    }

    void Update()
    {
        if (!mat) return;
        level = Mathf.Lerp(level, idle, 1f - Mathf.Exp(-decay * Time.deltaTime));
        pop = Mathf.Lerp(pop, 0f, 1f - Mathf.Exp(-14f * Time.deltaTime));
        flashTintAmount = Mathf.MoveTowards(flashTintAmount, 0f, Time.deltaTime * 1.4f);
        transform.localScale = new Vector3(baseScale.x * (1f + pop), baseScale.y, baseScale.z * (1f + pop));
        Apply();
    }

    void Apply()
    {
        var c = color;
        if (tintAmount > 0.001f || flashTintAmount > 0.001f)
        {
            float m = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
            c = Color.Lerp(c, tint * m, tintAmount);
            c = Color.Lerp(c, flashTint * m, flashTintAmount);
        }
        mat.SetColor(EmissionId, c * level);
        if (lamp) lamp.intensity = level * lampScale;
    }
}
