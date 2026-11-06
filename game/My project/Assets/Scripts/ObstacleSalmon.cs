using System.Collections.Generic;
using UnityEngine;

public class ObstacleSalmon : MonoBehaviour
{
    [SerializeField] private float pushSpeed = 3f, pushUp = 1f, pushCooldown = .3f;
    private readonly Dictionary<SalmonStatus, float> lastPush = new Dictionary<SalmonStatus, float>();
    private void OnCollisionEnter(Collision c)
    {
        SalmonStatus salmon = c.collider.GetComponentInParent<SalmonStatus>(); if (!salmon) return;
        if (lastPush.TryGetValue(salmon, out float t) && Time.time - t < pushCooldown) return;
        lastPush[salmon] = Time.time;
        salmon.ApplyPush(salmon.transform.position - transform.position, pushSpeed, pushUp);
    }
}
