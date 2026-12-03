using System.Collections;
using UnityEngine;

// Stand-up target that sinks into the playfield when hit; the bank resets once all are down.
public class DropTarget : MonoBehaviour
{
    public int points = 750;
    public bool Down { get; private set; }
    Collider col;
    Glow glow;
    Vector3 upPos;

    void Awake()
    {
        col = GetComponent<Collider>();
        glow = GetComponentInChildren<Glow>();
        upPos = transform.localPosition;
    }

    void OnCollisionEnter(Collision c)
    {
        if (Down || !c.rigidbody || !c.rigidbody.CompareTag("Player")) return;
        Drop();
        Sfx.I?.Play(Sfx.I.Target, 0.9f);
        PinballGame.I?.OnDropTarget(this, c.rigidbody.position);
    }

    void Drop()
    {
        Down = true;
        col.enabled = false;
        StopAllCoroutines();
        StartCoroutine(Move(upPos + Vector3.down * 0.62f, 0.08f));
    }

    public void Raise()
    {
        Down = false;
        StopAllCoroutines();
        StartCoroutine(RaiseRoutine());
    }

    IEnumerator RaiseRoutine()
    {
        yield return Move(upPos, 0.15f);
        col.enabled = true;
        if (glow) glow.Flash(0f);
    }

    IEnumerator Move(Vector3 to, float d)
    {
        var from = transform.localPosition;
        yield return Ease.Tween(d, t => transform.localPosition = Vector3.LerpUnclamped(from, to, t), Ease.OutCubic, unscaled: false);
    }
}
