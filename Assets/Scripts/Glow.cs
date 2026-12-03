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

    void Update()
    {
        if (!mat) return;
        level = Mathf.Lerp(level, idle, 1f - Mathf.Exp(-decay * Time.deltaTime));
        pop = Mathf.Lerp(pop, 0f, 1f - Mathf.Exp(-14f * Time.deltaTime));
        transform.localScale = new Vector3(baseScale.x * (1f + pop), baseScale.y, baseScale.z * (1f + pop));
        Apply();
    }

    void Apply()
    {
        mat.SetColor(EmissionId, color * level);
        if (lamp) lamp.intensity = level * lampScale;
    }
}
