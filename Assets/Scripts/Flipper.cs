using UnityEngine;

public class Flipper : MonoBehaviour
{
    public bool isLeft;
    public float restAngle = -30f, activeAngle = 30f, speed = 3200f;
    Rigidbody rb;
    float angle;
    bool wasActive;
    Quaternion baseRot;

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        baseRot = transform.rotation;
        angle = restAngle;
        Apply(true);
    }

    void FixedUpdate()
    {
        bool active = PinballGame.I && PinballGame.I.State == GameState.Playing && (isLeft ? PinballInput.Left : PinballInput.Right);
        if (active && !wasActive)
        {
            Spectacle.I?.PlayerActed();
            Sfx.I?.Play(Sfx.I.Flipper, 0.6f);
            PinballGame.I.OnFlipperPressed(isLeft);
        }
        wasActive = active;
        float target = active ? activeAngle : restAngle;
        angle = Mathf.MoveTowards(angle, target, speed * Time.fixedDeltaTime);
        Apply(false);
    }

    void Apply(bool teleport)
    {
        // Left flipper points +X from its pivot; right flipper is mirrored (points -X).
        float yaw = isLeft ? -angle : 180f + angle;
        var rot = baseRot * Quaternion.Euler(0f, yaw, 0f);
        if (teleport) transform.rotation = rot; else rb.MoveRotation(rot);
    }
}
