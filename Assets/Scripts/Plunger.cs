using UnityEngine;

public class Plunger : MonoBehaviour
{
    // minSpeed clears the lane against the -8 Z tilt (needs ~18+), so even a tap reaches the playfield.
    public float minSpeed = 24f, maxSpeed = 30f, chargeTime = 0.6f;
    public Transform rod;
    public float Charge { get; private set; }
    Vector3 rodRest;
    bool charging, blocked = true;

    void Awake() { if (rod) rodRest = rod.localPosition; }

    void Update()
    {
        var g = PinballGame.I;
        bool playing = g && g.State == GameState.Playing;
        bool raw = PinballInput.Plunger;
        // The Space press that starts a game must be released before it can charge the plunger.
        if (!playing) blocked = true;
        if (blocked && !raw) blocked = false;
        bool held = playing && !blocked && raw;

        if (held)
        {
            charging = true;
            Charge = Mathf.Min(1f, Charge + Time.deltaTime / chargeTime);
        }
        else if (charging)
        {
            charging = false;
            if (playing) g.Launch(Mathf.Lerp(minSpeed, maxSpeed, Charge));
            Charge = 0f;
        }
        else
        {
            Charge = 0f;
        }

        if (rod) rod.localPosition = rodRest + Vector3.back * (Charge * 0.6f);
    }
}
