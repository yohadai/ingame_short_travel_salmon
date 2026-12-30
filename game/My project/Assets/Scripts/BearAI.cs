using UnityEngine;

/// <summary>
/// 곰 (document/기획서/Salmon2_곰_기획서_v1.1 기준).
/// 제자리에서 이동하지 않고, 몸체(Body)·오른팔(RightArm)·왼팔(LeftArm)로 구성된다. 팔 피벗은 어깨(모델) 또는 중심(큐브).
/// 몸체 중심 높이에서 detectRange 안의 연어를 전방위로 찾고(가림이 없을 때만), attackRange 안에 들어오면
/// 반대쪽 팔을 펼친 뒤(Windup) 몸체를 360° 돌려 휘두른다(Swing). 휘두르는 팔의 타격 박스에 맞으면 넉백(비치명).
/// 상태: Idle → Alert → Windup → Swing → Recover → (Alert 또는 Idle)
/// </summary>
[RequireComponent(typeof(Rigidbody))]
public class BearAI : MonoBehaviour
{
    public enum BearState { Idle, Alert, Windup, Swing, Recover }

    private const float SwingAngle = 360f; // 기획서 4장·5장: 몸체를 360° 돌린다(인스펙터 비노출)

    [Header("감지")]
    [Tooltip("OverlapSphere·Raycast·타격 판정 대상. 연어 레이어(Player)로 한정 권장")]
    [SerializeField] private LayerMask playerMask = ~0;
    [Tooltip("시야를 가리는 장애물 레이어. Ray가 이 레이어를 먼저 맞추면 감지 실패")]
    [SerializeField] private LayerMask blockMask = 0;
    [SerializeField] private float detectRange = 8f, detectInterval = .1f, loseTargetTime = 1.5f;

    [Header("공격")]
    [SerializeField] private float attackRange = 5f;
    [Tooltip("Idle에서 초기 방향으로 돌아갈 때 사용(×0.25)")]
    [SerializeField] private float turnSpeed = 720f;
    [Range(0f, 90f)][SerializeField] private float armUnfoldAngle = 60f; // 기획서 45°. 모델 곰은 팔을 더 높이 든다 (90° 초과면 타격 박스가 지면에서 뜸)
    [SerializeField] private float windupTime = .4f, swingActiveTime = .18f, recoverTime = .6f, attackCooldown = 2f;

    [Header("타격 / 넉백")]
    [Tooltip("타격 박스에 더하는 여유 두께(박스 y·z 반길이 기준)")]
    [SerializeField] private float pawRadius = 1f;
    [Tooltip("박스 x 반길이 = pawRadius × 이 값")]
    [Min(1f)][SerializeField] private float pawWidthMultiplier = 1.25f;
    [SerializeField] private float knockbackHorizontal = 10f, knockbackUp = 5f;

    [Header("참조 (비어 있으면 자동)")]
    [Tooltip("감지 Ray 시작 위치의 x, z 기준. 비어 있으면 루트. y는 항상 Body 중심 높이")]
    [SerializeField] private Transform eyePoint;
    [Tooltip("비어 있으면 자식 \"RightArm\" / \"LeftArm\" / \"Body\"를 이름으로 찾는다")]
    [SerializeField] private Transform rightArm, leftArm, body;
    [SerializeField] private Animator animator;

    public BearState State { get; private set; } = BearState.Idle;

    private Rigidbody rb;
    private SalmonStatus target;
    private float nextScan, lastSeen, nextAttack, stateStart;
    private Quaternion initialRotation, rightArmRest, leftArmRest;
    private Transform swingArm;
    private float swingSign;   // 몸체 Y축 회전 부호(−1: 왼쪽으로, +1: 오른쪽으로)
    private bool hitThisSwing;
    private SalmonStatus hitTarget;      // 이번 공격에서 넉백을 준 연어 (Recover 끝까지 물리 충돌 끔)
    private Collider[] bearColliders;

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        rb.isKinematic = true; rb.useGravity = false;
        rb.interpolation = RigidbodyInterpolation.Interpolate;

        if (!rightArm) rightArm = FindChild("RightArm");
        if (!leftArm) leftArm = FindChild("LeftArm");
        if (!body) body = FindChild("Body");
        if (!eyePoint) eyePoint = transform;
        if (!animator) animator = GetComponentInChildren<Animator>();
        if (rightArm) rightArmRest = rightArm.localRotation;
        if (leftArm) leftArmRest = leftArm.localRotation;
        initialRotation = transform.rotation;

        // 마찰 0: 연어가 곰에 달라붙지 않게
        var frictionless = new PhysicsMaterial("BearFrictionless")
        {
            dynamicFriction = 0f, staticFriction = 0f,
            frictionCombine = PhysicsMaterialCombine.Minimum,
        };
        bearColliders = GetComponentsInChildren<Collider>(true);
        foreach (var c in bearColliders) c.sharedMaterial = frictionless;
    }

    private Transform FindChild(string childName)
    {
        foreach (var t in GetComponentsInChildren<Transform>(true)) if (t.name == childName) return t;
        return null;
    }

    private void FixedUpdate()
    {
        float elapsed = Time.time - stateStart;
        switch (State)
        {
            case BearState.Idle:
            case BearState.Alert:
                if (Time.time >= nextScan) { nextScan = Time.time + detectInterval; Scan(); }
                if (State == BearState.Idle)
                {
                    // 초기 방향(연어에게 등을 보임)에서 벗어나 있으면 천천히 돌아온다
                    rb.MoveRotation(Quaternion.RotateTowards(rb.rotation, initialRotation, turnSpeed * .25f * Time.fixedDeltaTime));
                }
                else if (target && Time.time >= nextAttack && Vector3.Distance(transform.position, target.transform.position) <= attackRange)
                {
                    StartWindup();
                }
                break;

            case BearState.Windup:
                SetArmUnfold(Mathf.Clamp01(elapsed / windupTime));
                if (elapsed >= windupTime) Enter(BearState.Swing);
                break;

            case BearState.Swing:
            {
                float t = Mathf.Clamp01(elapsed / swingActiveTime);
                rb.MoveRotation(initialRotation * Quaternion.Euler(0f, swingSign * SwingAngle * t, 0f));
                CheckPawHit();
                if (elapsed >= swingActiveTime)
                {
                    Enter(BearState.Recover);
                    nextAttack = Time.time + attackCooldown; // 쿨다운은 Recover 시작 시점부터
                }
                break;
            }

            case BearState.Recover:
            {
                float t = Mathf.Clamp01(elapsed / recoverTime);
                SetArmUnfold(1f - t);
                rb.MoveRotation(Quaternion.Slerp(rb.rotation, initialRotation, t));
                if (elapsed >= recoverTime)
                {
                    SetArmUnfold(0f);
                    rb.MoveRotation(initialRotation);
                    swingArm = null;
                    IgnoreTarget(hitTarget, false); hitTarget = null;
                    // 끝나면 곧바로 한 번 감지: 보이면 Alert, 아니면 Idle
                    Enter(BearState.Idle);
                    nextScan = Time.time + detectInterval;
                    Scan(true);
                }
                break;
            }
        }
    }

    private void Enter(BearState s) { State = s; stateStart = Time.time; }

    /// 감지 시작점: 루트(또는 eyePoint)의 x, z + Body 중심 높이
    private Vector3 EyeOrigin()
    {
        Vector3 p = eyePoint.position;
        p.y = body ? body.position.y : transform.position.y;
        return p;
    }

    /// <param name="forceResult">true면 보이지 않을 때 loseTargetTime을 기다리지 않고 바로 Idle</param>
    private void Scan(bool forceResult = false)
    {
        Vector3 origin = EyeOrigin();
        SalmonStatus best = null; float bestDist = float.MaxValue;
        foreach (Collider c in Physics.OverlapSphere(origin, detectRange, playerMask, QueryTriggerInteraction.Ignore))
        {
            SalmonStatus s = c.GetComponentInParent<SalmonStatus>();
            if (!s || s.State != SalmonStatus.SalmonState.Active) continue;
            Vector3 delta = c.bounds.center - origin;
            float dist = delta.magnitude;
            if (dist >= bestDist || dist < 1e-4f) continue;
            if (!Physics.Raycast(origin, delta / dist, out RaycastHit hit, detectRange, playerMask | blockMask, QueryTriggerInteraction.Ignore)) continue;
            if (hit.collider.GetComponentInParent<SalmonStatus>() != s) continue; // 다른 것에 가려짐
            best = s; bestDist = dist;
        }

        if (best)
        {
            target = best; lastSeen = Time.time;
            if (State == BearState.Idle) Enter(BearState.Alert);
        }
        else if (forceResult || Time.time - lastSeen > loseTargetTime)
        {
            target = null;
            if (State == BearState.Alert) Enter(BearState.Idle);
        }
    }

    private void StartWindup()
    {
        // 연어 위치를 곰 로컬로: x < 0(왼쪽) → 오른팔·반시계(−), x ≥ 0(오른쪽) → 왼팔·시계(+)
        float localX = transform.InverseTransformPoint(target.transform.position).x;
        if (localX < 0f) { swingArm = rightArm; swingSign = -1f; }
        else { swingArm = leftArm; swingSign = 1f; }
        hitThisSwing = false;
        SoundManager.Play(SoundManager.Sfx.BearSwing);
        if (animator) animator.SetTrigger("Swing");
        Enter(BearState.Windup);
    }

    /// 0: 접힘 ~ 1: armUnfoldAngle만큼 펼침. 오른팔은 Z +, 왼팔은 Z −
    private void SetArmUnfold(float t)
    {
        if (!swingArm) return;
        bool right = swingArm == rightArm;
        Quaternion rest = right ? rightArmRest : leftArmRest;
        swingArm.localRotation = rest * Quaternion.Euler(0f, 0f, (right ? 1f : -1f) * armUnfoldAngle * t);
    }

    private void CheckPawHit()
    {
        if (hitThisSwing || !swingArm) return;
        PawBox(swingArm, out Vector3 center, out Vector3 half);
        foreach (Collider c in Physics.OverlapBox(center, half, swingArm.rotation, playerMask, QueryTriggerInteraction.Ignore))
        {
            SalmonStatus s = c.GetComponentInParent<SalmonStatus>();
            if (!s) continue;
            Vector3 dir = s.transform.position - transform.position; dir.y = 0f; // 정규화는 ApplyKnockback에서
            s.ApplyKnockback(dir, knockbackHorizontal, knockbackUp);
            hitThisSwing = true; // 한 번의 Swing에 한 번만
            hitTarget = s; IgnoreTarget(s, true);
            return;
        }
    }

    /// 타격 박스. 회전 = 팔, 중심 = 팔 콜라이더 중심, 반길이: x = pawRadius × pawWidthMultiplier, y = 팔 길이의 절반 + pawRadius, z = pawRadius.
    /// 팔 길이는 팔 콜라이더 길이(스케일 반영): 모델 팔은 어깨 피벗 아래 캡슐(어깨→앞발), 큐브 팔은 자기 Box Collider(피벗 = 중심)
    private void PawBox(Transform arm, out Vector3 center, out Vector3 half)
    {
        float length = arm.lossyScale.y; center = arm.position;
        Collider col = arm.GetComponentInChildren<Collider>();
        if (col is CapsuleCollider cap) { length = cap.height * cap.transform.lossyScale.y; center = cap.transform.TransformPoint(cap.center); }
        else if (col is BoxCollider box) { length = box.size.y * box.transform.lossyScale.y; center = box.transform.TransformPoint(box.center); }
        half = new Vector3(pawRadius * pawWidthMultiplier, length * .5f + pawRadius, pawRadius);
    }

    /// 넉백을 준 연어와 곰 콜라이더의 물리 충돌을 이번 공격이 끝날 때까지 끈다.
    /// 끄지 않으면 빠르게 도는 팔·몸이 날아가는 연어를 한 번 더 쳐서 넉백 속도가 크게 늘어난다
    private void IgnoreTarget(SalmonStatus s, bool ignore)
    {
        if (!s) return;
        foreach (Collider mine in bearColliders)
            foreach (Collider theirs in s.GetComponentsInChildren<Collider>())
                if (mine && theirs) Physics.IgnoreCollision(mine, theirs, ignore);
    }

    private void OnDrawGizmosSelected()
    {
        Vector3 origin = eyePoint ? eyePoint.position : transform.position;
        Transform b = body ? body : transform.Find("Body");
        if (b) origin.y = b.position.y;
        Gizmos.color = new Color(1f, .9f, .2f, .6f); Gizmos.DrawWireSphere(origin, detectRange);
        Gizmos.color = new Color(1f, .4f, .1f, .6f); Gizmos.DrawWireSphere(transform.position, attackRange);
        Transform arm = swingArm ? swingArm : (rightArm ? rightArm : transform.Find("RightArm"));
        if (!arm) return;
        Gizmos.color = new Color(1f, 0f, 0f, .5f);
        PawBox(arm, out Vector3 center, out Vector3 half);
        Gizmos.matrix = Matrix4x4.TRS(center, arm.rotation, Vector3.one);
        Gizmos.DrawWireCube(Vector3.zero, half * 2f);
    }
}
