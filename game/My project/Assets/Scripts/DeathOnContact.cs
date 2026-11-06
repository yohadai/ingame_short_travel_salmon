using UnityEngine;

public class DeathOnContact : MonoBehaviour
{
    [SerializeField] private FishermanAI fisherman;
    private void OnCollisionEnter(Collision c) => TryKill(c.collider);
    private void OnTriggerEnter(Collider c) => TryKill(c);
    private void TryKill(Collider other)
    {
        if (!other.CompareTag("Player")) return;
        if (fisherman && !fisherman.AlwaysLethal && !fisherman.IsDiving) return;
        SalmonStatus status = other.GetComponentInParent<SalmonStatus>(); if (status) status.Die();
    }
}
