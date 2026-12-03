using UnityEngine;

public class PopBumper : MonoBehaviour
{
    public float kick = 13f;
    public int points = 100;
    Glow glow;

    void Awake() => glow = GetComponentInChildren<Glow>();

    void OnCollisionEnter(Collision c)
    {
        if (!c.rigidbody || !c.rigidbody.CompareTag("Player")) return;
        var dir = c.rigidbody.position - transform.position;
        dir.y = 0f;
        dir.Normalize();
        var v = c.rigidbody.linearVelocity;
        float along = Mathf.Max(kick, Vector3.Dot(v, dir));
        c.rigidbody.linearVelocity = dir * along + (v - Vector3.Dot(v, dir) * dir) * 0.5f;
        if (glow) glow.Flash(0.18f);
        Spectacle.I?.Ring(transform.position, Palette.Primary, 2.4f);
        Sfx.I?.Play(Sfx.I.Bumper, 0.9f);
        PinballGame.I?.Score(points, c.rigidbody.position, Palette.Primary, 0.06f);
        if (PinballGame.I && PinballGame.I.State == GameState.Playing) Progress.Add(Stat.Bumpers);
    }
}
