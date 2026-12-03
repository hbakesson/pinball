using UnityEngine;

public class Drain : MonoBehaviour
{
    void OnTriggerEnter(Collider other)
    {
        var rb = other.attachedRigidbody;
        if (rb && rb.CompareTag("Player")) PinballGame.I?.OnDrain(rb);
    }
}
