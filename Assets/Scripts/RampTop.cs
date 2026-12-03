using UnityEngine;

// Trigger at the top of the ramp: hands the ball to the habitrail ride back to the left inlane.
public class RampTop : MonoBehaviour
{
    void OnTriggerEnter(Collider other)
    {
        var rb = other.attachedRigidbody;
        if (rb && rb.CompareTag("Player") && !rb.isKinematic) PinballGame.I?.OnRampMade(rb);
    }
}
