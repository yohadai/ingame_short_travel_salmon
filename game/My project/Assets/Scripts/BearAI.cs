using System.Collections;
using UnityEngine;

public class BearAI : MonoBehaviour
{
    [SerializeField] private LayerMask playerMask, blockMask;
    [SerializeField] private Transform eyePoint, pawPoint;
    [SerializeField] private float detectRange = 12f, detectAngle = 120f, detectInterval = .1f, loseTargetTime = 2f;
    [SerializeField] private float attackRange = 3f, turnSpeed = 180f, windupTime = .4f, swingActiveTime = .3f, recoverTime = .6f, attackCooldown = 2f;
    [SerializeField] private float pawRadius = .8f, knockbackHorizontal = 10f, knockbackUp = 5f;
    [SerializeField] private Animator animator;
    private SalmonStatus target;
    private float nextScan, lastSeen, nextAttack;
    private Quaternion initialRotation;
    private bool busy;
    private void Awake() { initialRotation = transform.rotation; }
    private void Update()
    {
        if (Time.time >= nextScan) { nextScan = Time.time + detectInterval; Scan(); }
        if (!target) { transform.rotation = Quaternion.RotateTowards(transform.rotation, initialRotation, turnSpeed * Time.deltaTime); return; }
        Vector3 flat = target.transform.position - transform.position; flat.y = 0;
        if (flat.sqrMagnitude > .01f) transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(flat), turnSpeed * Time.deltaTime);
        if (!busy && Time.time >= nextAttack && Vector3.Distance(transform.position, target.transform.position) <= attackRange) StartCoroutine(Attack());
    }
    private void Scan()
    {
        if (!eyePoint) return;
        Collider[] hits = Physics.OverlapSphere(eyePoint.position, detectRange, playerMask);
        foreach (Collider hit in hits)
        {
            Vector3 delta = hit.bounds.center - eyePoint.position;
            if (Vector3.Angle(transform.forward, delta) > detectAngle * .5f) continue;
            if (!Physics.Raycast(eyePoint.position, delta.normalized, out RaycastHit ray, detectRange, playerMask | blockMask)) continue;
            if (!ray.collider.CompareTag("Player")) continue;
            target = ray.collider.GetComponentInParent<SalmonStatus>(); if (target) lastSeen = Time.time;
            return;
        }
        if (Time.time - lastSeen > loseTargetTime) target = null;
    }
    private IEnumerator Attack()
    {
        busy = true; nextAttack = Time.time + attackCooldown;
        if (animator) animator.SetTrigger("Swing");
        yield return new WaitForSeconds(windupTime);
        float end = Time.time + swingActiveTime; bool hitPlayer = false;
        while (Time.time < end)
        {
            if (!hitPlayer && pawPoint)
                foreach (Collider hit in Physics.OverlapSphere(pawPoint.position, pawRadius, playerMask))
                { SalmonStatus s = hit.GetComponentInParent<SalmonStatus>(); if (s) { s.ApplyKnockback(s.transform.position - transform.position, knockbackHorizontal, knockbackUp); hitPlayer = true; break; } }
            yield return new WaitForFixedUpdate();
        }
        yield return new WaitForSeconds(recoverTime); busy = false;
    }
}
