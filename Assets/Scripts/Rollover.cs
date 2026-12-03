using UnityEngine;

public class Rollover : MonoBehaviour
{
    public int index;
    public bool lit;
    public Glow glow;

    public void SetLit(bool v)
    {
        lit = v;
        glow.SetIdle(v ? 3.5f : 0.25f);
    }

    void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag("Player")) return;
        glow.Flash(0f);
        PinballGame.I?.OnRollover(this);
    }
}
