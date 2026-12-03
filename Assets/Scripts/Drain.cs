using UnityEngine;

public class Drain : MonoBehaviour
{
    void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Player")) PinballGame.I?.OnDrain();
    }
}
