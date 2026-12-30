using UnityEngine;

/// <summary>
/// 낚시꾼 (document/기획서/Salmon2_낚시꾼_기획서 v1.1 기준).
/// 길 옆에 길과 직각으로 서서 길을 바라본다. 정면 detectAngle 원뿔, detectRange 안의 연어를 감지하면
/// 연어 쪽으로 돈 뒤(Aim) 포물선으로 몸을 날린다(Dive). 올라가는 동안은 연어를 향해 수평 방향을 맞추고(호밍),
/// 몸의 위쪽 축(머리)이 이동 방향을 따라 기울어 최고점에서 완전히 눕는다.
/// 바닥에 닿으면 멈췄다가(Recover) 원래 자리로 순간이동한다(Return).
/// 상태: Idle → Aim → Dive → Recover → Return → Idle. 쿨다운 없음.
/// 사망 처리는 낚시꾼이 아니라 SalmonStatus 쪽에서 한다(닿으면 상태와 관계없이 사망).
/// </summary>
[RequireComponent(typeof(Rigidbody), typeof(CapsuleCollider))]
public class FishermanAI : MonoBehaviour
{
    public enum FishermanState { Idle, Aim, Dive, Recover }

    [Header("감지")]
    [Tooltip("감지 대상 레이어. 연어 레이어(Player)로 지정 권장")]
    [SerializeField] private LayerMask playerMask = ~0;
    [Tooltip("시야를 가리는 레이어. 착지(바닥) 판정에도 쓰므로 바닥 레이어를 포함해야 한다")]
    [SerializeField] private LayerMask blockMask = ~0;
    [SerializeField] private float detectRange = 15f;
    [Tooltip("시야 원뿔 전체 각도(좌우 각 절반). 수평 각도만 비교")]
    [Range(0f, 360f)][SerializeField] private float detectAngle = 30f;
    [SerializeField] private float detectInterval = .1f;
    [Tooltip("감지 Ray 시작점. 비어 있으면 루트 위 1.2 m")]
    [SerializeField] private Transform eyePoint;

    [Header("도약")]
    [SerializeField] private float turnSpeed = 240f, aimTime = .1f;
    [Tooltip("도약 수평 속도")]
    [SerializeField] private float diveSpeed = 18f;
    [Tooltip("출발 높이 기준 최고점 높이")]
    [SerializeField] private float maxDiveHeight = 4f;
    [Tooltip("착지 후 멈춰 있는 시간")]
    [SerializeField] private float recoverTime = 2f;
    [Tooltip("맵 밖으로 벗어났을 때 복귀까지 시간")]
    [SerializeField] private float outOfMapRecoverTime = 4f;
    [Tooltip("출발 높이보다 이만큼 아래로 떨어지면 맵 밖으로 본다")]
    [SerializeField] private float outOfMapDrop = 10f;

    [SerializeField] private Animator animator;

    public FishermanState State { get; private set; } = FishermanState.Idle;
    public bool IsDiving => State == FishermanState.Dive;

    private Rigidbody rb;
    private SalmonStatus target;
    private Vector3 homePosition, diveDir, diveRight;
    private Quaternion homeRotation;
    private float nextScan, stateStart, recoverDuration, launchY;
    private bool rising;

    private const float DefaultEyeHeight = 1.2f;

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        rb.useGravity = true;
        rb.isKinematic = false;
        rb.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
        if (!animator) animator = GetComponentInChildren<Animator>();
        homePosition = transform.position;
        homeRotation = transform.rotation;
    }

    private void FixedUpdate()
    {
        float elapsed = Time.time - stateStart;
        switch (State)
        {
            case FishermanState.Idle:
                if (Time.time >= nextScan)
                {
                    nextScan = Time.time + detectInterval;
                    if (FindTarget(out target)) { Enter(FishermanState.Aim); Trigger("Aim"); }
                }
                break;

            case FishermanState.Aim:
                if (!target || target.State != SalmonStatus.SalmonState.Active) { target = null; Enter(FishermanState.Idle); break; }
                Vector3 flat = Flat(target.transform.position - rb.position);
                if (flat.sqrMagnitude > 1e-4f)
                    rb.MoveRotation(Quaternion.RotateTowards(rb.rotation, Quaternion.LookRotation(flat), turnSpeed * Time.fixedDeltaTime));
                if (elapsed >= aimTime) Launch();
                break;

            case FishermanState.Dive:
                Fly();
                break;

            case FishermanState.Recover:
                if (elapsed >= recoverDuration) Return();
                break;
        }
    }

    private void Enter(FishermanState s) { State = s; stateStart = Time.time; }
    private void Trigger(string name) { if (animator) animator.SetTrigger(name); }
    private static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }
    private float Gravity => Mathf.Abs(Physics.gravity.y);

    private Vector3 EyePosition => eyePoint ? eyePoint.position : transform.position + Vector3.up * DefaultEyeHeight;

    private bool FindTarget(out SalmonStatus found)
    {
        found = null; float best = float.MaxValue;
        Vector3 eye = EyePosition;
        foreach (Collider c in Physics.OverlapSphere(eye, detectRange, playerMask, QueryTriggerInteraction.Ignore))
        {
            SalmonStatus s = c.GetComponentInParent<SalmonStatus>();
            if (!s || s.State != SalmonStatus.SalmonState.Active) continue;
            // 루트 forward와 연어 방향의 수평 각도만 비교(높이 차이는 보지 않음)
            Vector3 flat = Flat(s.transform.position - transform.position);
            if (Vector3.Angle(Flat(transform.forward), flat) > detectAngle * .5f) continue;
            Vector3 delta = c.bounds.center - eye;
            float dist = delta.magnitude;
            if (dist < 1e-4f || dist >= best) continue;
            if (!Physics.Raycast(eye, delta / dist, out RaycastHit hit, detectRange, playerMask | blockMask, QueryTriggerInteraction.Ignore)) continue;
            if (hit.collider.GetComponentInParent<SalmonStatus>() != s) continue; // 가려짐
            found = s; best = dist;
        }
        return found;
    }

    private void Launch()
    {
        diveDir = Flat(transform.forward).normalized;
        if (target) { Vector3 f = Flat(target.transform.position - rb.position); if (f.sqrMagnitude > 1e-4f) diveDir = f.normalized; }
        // 비행 중 자세는 스크립트가 정한다(충돌로 굴러가지 않게 회전 전부 잠금)
        rb.constraints = RigidbodyConstraints.FreezeRotation;
        rb.linearVelocity = diveDir * diveSpeed + Vector3.up * Mathf.Sqrt(2f * Gravity * maxDiveHeight);
        launchY = rb.position.y;
        rising = true;
        Enter(FishermanState.Dive);
        Trigger("Dive");
        SoundManager.Play(SoundManager.Sfx.FishermanDive);
        ApplyFlightPose();
    }

    private void Fly()
    {
        Vector3 v = rb.linearVelocity;
        if (rising && v.y <= 0f) rising = false; // 최고점부터 호밍 끔
        if (rising && target && target.State == SalmonStatus.SalmonState.Active)
        {
            // 호밍: 수평 속도를 연어의 현재 위치 쪽으로 다시 맞춘다.
            // 연어 위를 이미 지나쳤으면(연어가 진행 방향 뒤쪽) 되돌아가지 않는다 — 연어 위에서 왕복하는 것 방지
            Vector3 f = Flat(target.transform.position - rb.position);
            if (f.sqrMagnitude > .25f && Vector3.Dot(f, diveDir) > 0f) { diveDir = f.normalized; rb.linearVelocity = diveDir * diveSpeed + Vector3.up * v.y; }
        }
        ApplyFlightPose();

        if (rb.position.y < launchY - outOfMapDrop) StartRecover(outOfMapRecoverTime); // 맵 밖
    }

    /// 몸의 위쪽 축(머리)을 이동 방향으로. 얼굴은 진행 평면 안에서 위쪽 축과 직각(최고점에서 아래를 봄)
    private void ApplyFlightPose()
    {
        Vector3 v = rb.linearVelocity;
        if (v.sqrMagnitude < 1e-4f) return;
        diveRight = Vector3.Cross(Vector3.up, diveDir).normalized;
        Vector3 up = v.normalized;
        Vector3 face = Vector3.Cross(diveRight, up);
        if (face.sqrMagnitude < 1e-6f) return;
        rb.MoveRotation(Quaternion.LookRotation(face, up));
    }

    private void OnCollisionEnter(Collision c) => CheckLanding(c);
    private void OnCollisionStay(Collision c) => CheckLanding(c);

    /// 내려오는 중 연어가 아닌 바닥(blockMask)에 윗면이 닿으면 착지
    private void CheckLanding(Collision c)
    {
        if (State != FishermanState.Dive || rising) return;
        if ((blockMask.value & (1 << c.gameObject.layer)) == 0) return;
        if (c.collider.GetComponentInParent<SalmonStatus>()) return;
        for (int i = 0; i < c.contactCount; i++)
            if (c.GetContact(i).normal.y > .5f) { StartRecover(recoverTime); return; }
    }

    private void StartRecover(float duration)
    {
        recoverDuration = duration;
        rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero;
        rb.isKinematic = true; // 기울어진 자세 그대로 그 자리에 멈춘다(몸은 계속 솔리드)
        Enter(FishermanState.Recover);
        Trigger("Recover");
    }

    /// 원래 위치·방향으로 순간이동하고 바로 Idle
    private void Return()
    {
        rb.isKinematic = false;
        rb.position = homePosition; rb.rotation = homeRotation;
        transform.SetPositionAndRotation(homePosition, homeRotation);
        rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero;
        rb.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
        target = null;
        Enter(FishermanState.Idle);
        nextScan = Time.time + detectInterval;
        Trigger("Return");
    }

    private void OnDrawGizmosSelected()
    {
        Vector3 eye = EyePosition;
        Gizmos.color = new Color(1f, .9f, .2f, .7f);
        Vector3 fwd = Flat(transform.forward).normalized;
        Vector3 l = Quaternion.Euler(0f, -detectAngle * .5f, 0f) * fwd * detectRange;
        Vector3 r = Quaternion.Euler(0f, detectAngle * .5f, 0f) * fwd * detectRange;
        Gizmos.DrawLine(eye, eye + l); Gizmos.DrawLine(eye, eye + r); Gizmos.DrawLine(eye + l, eye + r);
    }
}
