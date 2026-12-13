using System.Collections;
using UnityEngine;
using UnityEngine.Serialization;

[RequireComponent(typeof(Rigidbody))]
public class SalmonStatus : MonoBehaviour
{
    public enum SalmonState { Active, Knockback, Dead, Victory }
    [SerializeField] private Transform respawnPoint;
    [SerializeField] private float respawnDelay = 1f, knockbackMinTime = .2f, killPlaneY = -50f;
    [FormerlySerializedAs("resetDoubleJumpsOnRespawn")]
    [SerializeField] private bool resetEggsOnRespawn = true;
    [SerializeField] private bool clearEggsOnRespawn = true;
    [SerializeField] private Animator animator;
    public SalmonState State { get; private set; } = SalmonState.Active;
    public bool IsLocked => State != SalmonState.Active;
    public event System.Action OnDied;
    private Rigidbody rb;
    private SalmonController controller;
    private float knockbackAt;
    private Vector3 startPosition;
    private Quaternion startRotation;
    private void Awake() { rb = GetComponent<Rigidbody>(); controller = GetComponent<SalmonController>(); startPosition = transform.position; startRotation = transform.rotation; }
    private void FixedUpdate()
    {
        if (transform.position.y < killPlaneY) Die();
        if (State == SalmonState.Knockback && Time.time >= knockbackAt && controller && controller.IsGrounded) State = SalmonState.Active;
    }
    // 낚시꾼 몸에 닿으면 상태와 관계없이 사망 (낚시꾼 기획서 v1.1 6장: 사망 처리는 연어 쪽에서)
    // 물웅덩이 모델에 닿으면 승리 판정 (판정 자체는 GoalPool.Reach)
    private void OnCollisionEnter(Collision c)
    {
        if (c.collider.GetComponentInParent<FishermanAI>()) { Die(); return; }
        GoalPool pool = c.collider.GetComponentInParent<GoalPool>();
        if (pool) pool.Reach(this);
    }
    public void ApplyKnockback(Vector3 dir, float horizontalSpeed, float upSpeed)
    { if (State != SalmonState.Active) return; State = SalmonState.Knockback; knockbackAt = Time.time + knockbackMinTime; rb.linearVelocity = Vector3.ProjectOnPlane(dir, Vector3.up).normalized * horizontalSpeed + Vector3.up * upSpeed; }
    public void ApplyPush(Vector3 dir, float speed, float up)
    { if (State == SalmonState.Active) rb.AddForce(Vector3.ProjectOnPlane(dir, Vector3.up).normalized * speed + Vector3.up * up, ForceMode.VelocityChange); }
    public void Die()
    { if (State == SalmonState.Dead || State == SalmonState.Victory) return; State = SalmonState.Dead; rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; if (animator) animator.SetTrigger("Die"); OnDied?.Invoke(); StartCoroutine(RespawnAfterDelay()); }
    private IEnumerator RespawnAfterDelay() { yield return new WaitForSeconds(respawnDelay); Respawn(); }
    public void Respawn()
    {
        Transform point = respawnPoint;
        if (!point) transform.SetPositionAndRotation(startPosition, startRotation);
        else transform.SetPositionAndRotation(point.position, point.rotation);
        rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; State = SalmonState.Active;
        if (controller) controller.ResetFacing();
        if (controller && resetEggsOnRespawn) controller.SetEggs(controller.MaxEggs);
        if (clearEggsOnRespawn) { EggManager manager = FindFirstObjectByType<EggManager>(); if (manager) manager.Clear(); }
        if (animator) animator.SetTrigger("Spawn");
    }
    public void Win() { if (State == SalmonState.Dead || State == SalmonState.Victory) return; State = SalmonState.Victory; rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
}
