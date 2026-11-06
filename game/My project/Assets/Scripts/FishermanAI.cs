using System.Collections;
using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class FishermanAI : MonoBehaviour
{
    [SerializeField] private LayerMask playerMask, blockMask;
    [SerializeField] private Transform eyePoint;
    [SerializeField] private float detectRange = 15f, detectAngle = 120f, detectInterval = .1f;
    [SerializeField] private float diveRange = 6f, turnSpeed = 240f, aimTime = .6f, diveSpeed = 12f, diveUpSpeed = 3f, maxDiveTime = 1f, recoverTime = 2f, despawnDelay = 30f;
    [SerializeField] private bool alwaysLethal = true;
    [SerializeField] private Animator animator;
    private Rigidbody rb;
    private float nextScan;
    private bool launched;
    public bool IsDiving { get; private set; }
    private void Awake() { rb = GetComponent<Rigidbody>(); }
    private void Update()
    {
        if (launched || Time.time < nextScan) return;
        nextScan = Time.time + detectInterval;
        if (FindTarget(out SalmonStatus target) && Vector3.Distance(transform.position, target.transform.position) <= diveRange)
            StartCoroutine(DiveAt(target));
    }
    private bool FindTarget(out SalmonStatus found)
    {
        found = null; if (!eyePoint) return false;
        Collider[] hits = Physics.OverlapSphere(eyePoint.position, detectRange, playerMask);
        foreach (Collider c in hits)
        {
            Vector3 delta = c.bounds.center - eyePoint.position;
            if (Vector3.Angle(transform.forward, delta) > detectAngle * .5f) continue;
            if (Physics.Raycast(eyePoint.position, delta.normalized, out RaycastHit h, detectRange, playerMask | blockMask) && h.collider.CompareTag("Player"))
            { found = h.collider.GetComponentInParent<SalmonStatus>(); if (found) return true; }
        }
        return false;
    }
    private IEnumerator DiveAt(SalmonStatus target)
    {
        launched = true;
        float endAim = Time.time + aimTime;
        while (Time.time < endAim && target)
        {
            Vector3 dir = target.transform.position - transform.position; dir.y = 0;
            if (dir.sqrMagnitude > .01f) transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(dir), turnSpeed * Time.deltaTime);
            yield return null;
        }
        IsDiving = true; if (animator) animator.SetTrigger("Dive");
        Vector3 forward = transform.forward; rb.linearVelocity = forward * diveSpeed + Vector3.up * diveUpSpeed;
        float diveEnd = Time.time + maxDiveTime;
        while (Time.time < diveEnd && rb.linearVelocity.y > 0f) yield return new WaitForFixedUpdate();
        IsDiving = false;
        float recoveryEnd = Time.time + recoverTime;
        while (Time.time < recoveryEnd) { Vector3 v = rb.linearVelocity; v.x = Mathf.MoveTowards(v.x, 0, diveSpeed * Time.deltaTime / recoverTime); v.z = Mathf.MoveTowards(v.z, 0, diveSpeed * Time.deltaTime / recoverTime); rb.linearVelocity = v; yield return new WaitForFixedUpdate(); }
        yield return new WaitForSeconds(despawnDelay);
        gameObject.SetActive(false);
    }
    public bool AlwaysLethal => alwaysLethal;
}
