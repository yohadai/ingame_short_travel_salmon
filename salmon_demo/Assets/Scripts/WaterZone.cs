using UnityEngine;

// Trigger volume that pushes rigidbodies downstream. Water zones also add buoyancy and drag;
// flow-only zones (rapids, waterfalls) just add their push on top of the water they overlap.
[RequireComponent(typeof(BoxCollider))]
public class WaterZone : MonoBehaviour
{
    public Vector3 flow;            // world-space acceleration
    public bool isWater = true;
    public float buoyancy = 0.93f;  // fraction of gravity cancelled
    public float drag = 1.6f;

    void Awake() => GetComponent<BoxCollider>().isTrigger = true;

    void OnTriggerStay(Collider other)
    {
        var rb = other.attachedRigidbody;
        if (rb == null || rb.isKinematic) return;
        rb.TryGetComponent(out SalmonController salmon);
        if (salmon != null && salmon.Leaping) return; // let a jump actually leave the water

        rb.AddForce(flow, ForceMode.Acceleration);
        if (!isWater) return;

        rb.AddForce(-Physics.gravity * (salmon != null ? salmon.buoyancy : buoyancy), ForceMode.Acceleration);
        rb.AddForce(-rb.velocity * drag, ForceMode.Acceleration);
        rb.AddTorque(-rb.angularVelocity * 2f, ForceMode.Acceleration);
        if (salmon != null) salmon.MarkInWater();
    }
}
