using UnityEngine;

public class Slingshot : MonoBehaviour
{
    public Vector3 kickDir;
    public float kick = 11f;
    public int points = 10;
    Glow glow;

    void Awake() => glow = GetComponentInChildren<Glow>();

    void OnCollisionEnter(Collision c)
    {
        if (!c.rigidbody || !c.rigidbody.CompareTag("Player")) return;
        // Only the inner face kicks.
        var n = c.GetContact(0).normal;
        if (Vector3.Dot(-n, kickDir) < 0.6f) return;
        var v = c.rigidbody.linearVelocity;
        var along = Mathf.Max(kick, Vector3.Dot(v, kickDir));
        c.rigidbody.linearVelocity = kickDir * along + (v - Vector3.Dot(v, kickDir) * kickDir) * 0.6f;
        if (glow) glow.Flash(0.08f);
        Spectacle.I?.Ring(c.GetContact(0).point, Palette.Secondary, 1.5f, 0.3f);
        Sfx.I?.Play(Sfx.I.Sling, 0.8f);
        PinballGame.I?.Score(points, c.rigidbody.position, Palette.Secondary, 0.03f);
    }
}
