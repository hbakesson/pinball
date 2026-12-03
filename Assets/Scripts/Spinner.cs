using UnityEngine;

// Flat gate in a lane: the ball passing through spins it in proportion to its speed;
// every half turn scores.
public class Spinner : MonoBehaviour
{
    public Transform plate;
    public int pointsPerHalfTurn = 50;
    public float spinPerSpeed = 160f, friction = 1.6f;
    float angularSpeed, angle, nextScoreAngle = 180f;

    void OnTriggerEnter(Collider other)
    {
        var rb = other.attachedRigidbody;
        if (!rb || !rb.CompareTag("Player")) return;
        float speed = Mathf.Abs(rb.linearVelocity.z);
        angularSpeed = Mathf.Max(angularSpeed, speed * spinPerSpeed) * Mathf.Sign(rb.linearVelocity.z == 0 ? 1 : rb.linearVelocity.z);
        PinballGame.I?.Effects.Burst(rb.position, Palette.Primary, 6, 2f);
        if (rb.linearVelocity.z > 6f) PinballGame.I?.OnOrbitShot(rb.position);   // a real shot up the orbit
    }

    void Update()
    {
        if (Mathf.Abs(angularSpeed) < 1f) { angularSpeed = 0f; return; }
        float step = angularSpeed * Time.deltaTime;
        angle += Mathf.Abs(step);
        angularSpeed = Mathf.Lerp(angularSpeed, 0f, 1f - Mathf.Exp(-friction * Time.deltaTime));
        if (plate) plate.Rotate(Vector3.right, step, Space.Self);
        while (angle >= nextScoreAngle)
        {
            nextScoreAngle += 180f;
            Sfx.I?.Play(Sfx.I.Spin, 0.45f, 0.03f, 1f + Mathf.Clamp01(Mathf.Abs(angularSpeed) / 3000f) * 0.4f);
            PinballGame.I?.ScoreQuiet(pointsPerHalfTurn);
            if (PinballGame.I && PinballGame.I.State == GameState.Playing) Progress.Add(Stat.Spins);
        }
    }
}
