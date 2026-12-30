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
    [Header("끼임 복구 (12.9 회의)")]
    [Tooltip("지면에 닿지 않은 상태가 이 시간(s) 이어지면 그 지점 강 중심선 위 지면으로 되돌린다. 일반 점프 약 0.8 s, 더블점프 포함 약 1.5 s. 0이면 끔")]
    [SerializeField] private float stuckAirTime = 3f;
    [Tooltip("복귀 위치: 몸통 중심을 지면 위 이 높이(m)에 놓는다 (캡슐 반지름 0.4)")]
    [SerializeField] private float recoverHeight = .5f;
    [Tooltip("복귀 자리에 곰·물웅덩이 등이 있으면 이 거리(m)씩 시작점 쪽(−Z)으로 물러나 다시 찾는다")]
    [SerializeField] private float recoverBackStep = 1.5f;
    public SalmonState State { get; private set; } = SalmonState.Active;
    public bool IsLocked => State != SalmonState.Active;
    public event System.Action OnDied;
    private Rigidbody rb;
    private SalmonController controller;
    private float knockbackAt;
    private Vector3 startPosition;
    private Quaternion startRotation;
    private CapsuleCollider body;
    private float airSince;
    private void Awake() { rb = GetComponent<Rigidbody>(); controller = GetComponent<SalmonController>(); body = GetComponent<CapsuleCollider>(); startPosition = transform.position; startRotation = transform.rotation; }
    private void FixedUpdate()
    {
        if (transform.position.y < killPlaneY) Die();
        if (State == SalmonState.Knockback && Time.time >= knockbackAt && controller && controller.IsGrounded) State = SalmonState.Active;
        CheckStuck();
    }

    /// 잘못 착지하거나 곰에게 맞아 날아가 맵에 끼면 지면 판정이 안 나 넉백·미끄럼 잠금이 풀리지 않는다.
    /// 공중(지면 아님) 상태가 stuckAirTime 이어지면 끼었다고 보고 강 중심선으로 되돌린다
    private void CheckStuck()
    {
        if (stuckAirTime <= 0f || !controller) return;
        if (State == SalmonState.Dead || State == SalmonState.Victory || controller.IsGrounded) { airSince = Time.fixedTime; return; }
        if (Time.fixedTime - airSince >= stuckAirTime) RecoverToCenter();
    }

    /// 지금 z는 그대로, x는 그 z의 강 중심선, y는 그 지점 지면 위로 옮기고 정면을 보게 한다. 알은 그대로.
    /// 넉백 중이었으면 조작 가능 상태로 되돌린다. 갈 자리를 못 찾으면 부활 지점으로
    public void RecoverToCenter()
    {
        airSince = Time.fixedTime;
        Quaternion front = controller ? controller.FrontRotation : transform.rotation;
        if (!FindRecoverPoint(transform.position.z, front, out Vector3 target)) { Respawn(); return; }
        transform.SetPositionAndRotation(target, front);
        rb.position = target; rb.rotation = front;
        rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero;
        if (State == SalmonState.Knockback) State = SalmonState.Active;
        if (controller) controller.ResetAfterTeleport();
    }

    private bool FindRecoverPoint(float z, Quaternion front, out Vector3 target)
    {
        int ground = LayerMask.GetMask("Ground");
        int blocking = Physics.DefaultRaycastLayers & ~(1 << gameObject.layer); // 연어 자신·알(Ignore Raycast) 제외
        for (int i = 0; i < 6; i++, z -= recoverBackStep)
        {
            float x = RiverPath.CenterX(z);
            // 위에서 내려다봐 맨 위가 지면이어야 한다 (곰·물웅덩이·낚시꾼 위로 떨어뜨리지 않기)
            if (!Physics.Raycast(new Vector3(x, 200f, z), Vector3.down, out RaycastHit hit, 400f, blocking, QueryTriggerInteraction.Ignore)) continue;
            if ((ground & (1 << hit.collider.gameObject.layer)) == 0) continue;
            target = hit.point + Vector3.up * recoverHeight;
            if (!Overlaps(target, front, blocking & ~ground)) return true;
        }
        target = default; return false;
    }

    private bool Overlaps(Vector3 pos, Quaternion rot, int mask)
    {
        if (!body) return Physics.CheckSphere(pos, .4f, mask, QueryTriggerInteraction.Ignore);
        Vector3 axis = rot * (body.direction == 0 ? Vector3.right : body.direction == 1 ? Vector3.up : Vector3.forward);
        Vector3 c = pos + rot * body.center; float half = Mathf.Max(0f, body.height * .5f - body.radius);
        return Physics.CheckCapsule(c - axis * half, c + axis * half, body.radius, mask, QueryTriggerInteraction.Ignore);
    }
    // 낚시꾼 몸에 닿으면 상태와 관계없이 사망 (낚시꾼 기획서 v1.1 6장: 사망 처리는 연어 쪽에서)
    // 물웅덩이 모델에 닿으면 승리 판정 (판정 자체는 GoalPool.Reach)
    private void OnCollisionEnter(Collision c)
    {
        if (State == SalmonState.Victory) { RecordVictoryContact(c); return; }
        if (c.collider.GetComponentInParent<FishermanAI>()) { Die(); return; }
        GoalPool pool = c.collider.GetComponentInParent<GoalPool>();
        if (pool) pool.Reach(this, c.collider);
    }
    private void OnCollisionStay(Collision c) { if (State == SalmonState.Victory) RecordVictoryContact(c); }

    // 물웅덩이 도착 뒤 받침 판정(GoalPool). 마지막으로 읽은 뒤 생긴 접촉을 모은다.
    // 받침 = 배 바로 아래(좌우 BellyHalfWidth 안)에 닿은 완만한 면(경사 약 45° 이하).
    // 모든 접촉은 접촉점에서 몸 쪽으로 미는 수평 방향으로도 모은다(걸린 곳에서 떨어뜨릴 때 쓴다)
    private const float BellyHalfWidth = .25f;   // 화면상 몸통 반폭(충돌 캡슐 반지름 0.4보다 가늘다)
    private bool victorySupported; private Vector3 victoryAway;
    private void RecordVictoryContact(Collision c)
    {
        for (int i = 0; i < c.contactCount; i++)
        {
            ContactPoint p = c.GetContact(i);
            if (p.normal.y >= .7f && Mathf.Abs(transform.InverseTransformPoint(p.point).x) <= BellyHalfWidth) victorySupported = true;
            Vector3 away = transform.position - p.point; away.y = 0f; victoryAway += away;
        }
    }
    /// 받쳐 주는 면이 있으면 true. away = 닿은 곳들에서 떨어지는 수평 방향(정규화), 아무 접촉도 없으면 0
    public bool TakeVictoryContact(out Vector3 away)
    {
        bool supported = victorySupported;
        away = victoryAway.sqrMagnitude > 1e-6f ? victoryAway.normalized : Vector3.zero;
        victorySupported = false; victoryAway = Vector3.zero;
        return supported;
    }
    public void ApplyKnockback(Vector3 dir, float horizontalSpeed, float upSpeed)
    { if (State != SalmonState.Active) return; State = SalmonState.Knockback; knockbackAt = Time.time + knockbackMinTime; SoundManager.Play(SoundManager.Sfx.SalmonHit); rb.linearVelocity = Vector3.ProjectOnPlane(dir, Vector3.up).normalized * horizontalSpeed + Vector3.up * upSpeed; }
    public void ApplyPush(Vector3 dir, float speed, float up)
    { if (State == SalmonState.Active) rb.AddForce(Vector3.ProjectOnPlane(dir, Vector3.up).normalized * speed + Vector3.up * up, ForceMode.VelocityChange); }
    public void Die()
    { if (State == SalmonState.Dead || State == SalmonState.Victory) return; State = SalmonState.Dead; rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; if (animator) animator.SetTrigger("Die"); OnDied?.Invoke(); SoundManager.Play(SoundManager.Sfx.SalmonDie); StartCoroutine(RespawnAfterDelay()); }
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
