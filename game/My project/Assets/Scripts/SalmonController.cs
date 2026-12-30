using System;
using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class SalmonController : MonoBehaviour
{
    [Header("Input")]
    [SerializeField] private KeyCode keyTurnLeft = KeyCode.D;
    [SerializeField] private KeyCode keyTurnRight = KeyCode.F;
    [SerializeField] private KeyCode keyJump = KeyCode.J;
    [SerializeField] private KeyCode keyDash = KeyCode.K;
    [Header("Movement")]
    [SerializeField] private float turnSpeed = 120f;
    [SerializeField] private bool allowAirTurn = true;
    [SerializeField] private float maxYawOffset = 90f;
    [SerializeField] private float jumpHeight = 2f;
    [SerializeField] private float gravityMultiplier = 3f;
    [SerializeField] private float forwardSpeed = 6f;
    [SerializeField] private float dashMultiplier = 2f;
    [SerializeField] private float doubleJumpHeightRatio = 1f;
    [SerializeField] private float jumpInputDelay = .2f;
    [SerializeField] private float groundDeceleration = 60f;
    [Header("Eggs (더블점프 자원)")]
    [Tooltip("시작 시 품고 있는 알 수")]
    [SerializeField] private int maxEggs = 500;
    [Tooltip("더블점프 1회에 뿌리는(소모하는) 알 수. 남은 알이 이보다 적으면 더블점프 불가. 12.28 회의 더블점프 최대 10회 → 500 ÷ 50 (12.30)")]
    [SerializeField] private int eggsPerDoubleJump = 50;
    [Header("Ground check")]
    [SerializeField] private LayerMask groundMask = ~0;
    [SerializeField] private float groundCheckRadius = .3f;
    [SerializeField] private float groundCheckDistance = .2f;
    [SerializeField] private float groundIgnoreTime = .1f;
    [SerializeField] private float coyoteTime = .1f;
    [Header("Slope slide")]
    [Tooltip("이 각도(°)보다 가파른 Ground 면은 지면이 아니라 경사로 판정한다. 경사에 닿으면 평지까지 미끄러진다. 강바닥 요철(약 7° 이하)보다 크게, 둑 가장자리보다 작게")]
    [SerializeField] private float maxGroundSlope = 12f;
    [Tooltip("경사를 미끄러질 때의 최소 속도(m/s). 중력으로 이보다 빨라질 수 있다")]
    [SerializeField] private float slideMinSpeed = 3f;
    [Tooltip("머리 판정: 연어 로컬 z가 이 값 이상인 접촉점만 머리로 본다 (캡슐 앞끝 z = 0.6)")]
    [SerializeField] private float headContactZ = .3f;
    [Tooltip("머리가 경사에 닿았을 때 정면을 본 채 그 자리에 붙어 멈춰 있는 시간(s)")]
    [SerializeField] private float wallStickTime = .1f;
    [Tooltip("멈춘 뒤 미끄러지는 속도가 slideMinSpeed까지 서서히 붙는 시간(s)")]
    [SerializeField] private float slideEaseTime = .15f;
    [Tooltip("머리로 박아 입력이 잠긴 동안(멈춤 + 미끄럼) 모델이 세로 축(Y)으로 제자리에서 도는 속도(°/s). 바나나 밟은 카트처럼. 0이면 연출 없음")]
    [SerializeField] private float slideSpinSpeed = 720f;
    [Tooltip("잠금이 풀리면 가까운 쪽으로 돌아 정자세(0°)로 돌아오는 속도(°/s). 1440이면 최대 0.125 s")]
    [SerializeField] private float spinReturnSpeed = 1440f;
    [Tooltip("도는 모델. 비우면 자식 SalmonModel. 회전 중심은 캡슐 콜라이더 중심")]
    [SerializeField] private Transform spinModel;
    [SerializeField] private SalmonStatus status;
    [SerializeField] private Transform groundCheck;
    [SerializeField] private Transform eggSpawnPoint;

    /// (현재 알, 최대 알)
    public event Action<int,int> OnEggCountChanged;
    /// (알 생성 위치, 뿌린 알 수)
    public event Action<Vector3,int> OnDoubleJumped;
    public event Action OnJumped;
    public event Action OnLanded;
    public int CurrentEggs { get; private set; }
    public int MaxEggs => maxEggs;
    public int EggsPerDoubleJump => eggsPerDoubleJump;
    public Rigidbody Body => rb;
    public bool IsGrounded => grounded;
    public bool IsSliding => sliding;

    private Rigidbody rb;
    private bool grounded, doubleJumpUsed, jumpQueued, dashHeld, sliding, touchingSlope, touchingHead;
    private readonly RaycastHit[] groundHits = new RaycastHit[8];
    private Vector3 slopeNormal;
    private float stickUntil = float.NegativeInfinity;
    private bool Stuck => sliding && Time.fixedTime < stickUntil;
    private float MinGroundNormalY => Mathf.Cos(maxGroundSlope * Mathf.Deg2Rad);
    private float jumpAt, ignoreGroundUntil, lastGroundedAt = float.NegativeInfinity, turnInput, baseYaw, yawOffset;
    private static readonly Vector3 DefaultEggSpawnLocal = new Vector3(0f, .1f, -.6f);
    private Vector3 spinPivot, modelRestPos;
    private Quaternion modelRestRot;
    private float spinAngle;
    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        rb.constraints |= RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
        if (!status) status = GetComponent<SalmonStatus>();
        if (!spinModel) spinModel = transform.Find("SalmonModel");
        if (spinModel)
        {
            var capsule = GetComponent<CapsuleCollider>();
            spinPivot = capsule ? capsule.center : Vector3.zero;
            modelRestPos = spinModel.localPosition; modelRestRot = spinModel.localRotation;
        }
        SetEggs(maxEggs);
        ResetFacing();
    }
    private void Update()
    {
        turnInput = (Input.GetKey(keyTurnRight) ? 1f : 0f) - (Input.GetKey(keyTurnLeft) ? 1f : 0f);
        dashHeld = Input.GetKey(keyDash);
        if (Input.GetKeyDown(keyJump) && !jumpQueued && (status == null || !status.IsLocked))
        { jumpQueued = true; jumpAt = Time.time + jumpInputDelay; }
        UpdateSpin();
    }
    /// 머리로 박아 입력이 잠긴 동안 모델만 세로 축(Y)으로 제자리에서 빙글빙글 돌려(바나나 밟은 카트처럼) 조작 불가 상태를 보여 준다.
    /// 물리(루트)는 정면으로 고정된 채 그대로 두고 보이는 모델만 돌린다. 잠금이 풀리면 가까운 쪽으로 빠르게 돌아 0°에서 멈춘다
    private void UpdateSpin()
    {
        if (!spinModel) return;
        if (sliding && slideSpinSpeed > 0f) spinAngle = Mathf.Repeat(spinAngle + slideSpinSpeed * Time.deltaTime, 360f);
        else if (spinAngle != 0f) spinAngle = Mathf.Repeat(Mathf.MoveTowardsAngle(spinAngle, 0f, spinReturnSpeed * Time.deltaTime), 360f);
        else return;
        ApplySpin();
    }
    private void ApplySpin()
    {
        Quaternion r = Quaternion.AngleAxis(spinAngle, Vector3.up);
        spinModel.localRotation = r * modelRestRot;
        spinModel.localPosition = spinPivot + r * (modelRestPos - spinPivot);
    }
    /// 모델이 세로 축으로 돌아간 각도(°, 0~360). 0이면 정면
    public float SpinAngle => spinAngle;
    private void FixedUpdate()
    {
        bool wasGrounded = grounded;
        if (Time.fixedTime >= ignoreGroundUntil) grounded = CheckGround();
        if (grounded) lastGroundedAt = Time.fixedTime;
        if (grounded && !wasGrounded) { doubleJumpUsed = false; OnLanded?.Invoke(); }
        // 충돌 콜백은 물리 스텝 뒤에 오므로 직전 스텝의 경사 접촉 결과를 읽고 비운다
        bool onSlope = touchingSlope, hitHead = touchingHead; touchingSlope = touchingHead = false;
        if (grounded) sliding = false;
        else if (hitHead && !sliding)
        {
            // 멈춤(굳음) 판정은 머리로 박았을 때만: 정면을 본 채 잠깐 붙어 있다가 미끄러진다
            sliding = true; stickUntil = Time.fixedTime + wallStickTime;
        }
        // 몸통만 경사에 닿은 경우(예: 멈춘 뒤 벽 반대로 머리를 돌려 꼬리가 벽에 닿음)는 굳지 않는다.
        // 입력·점프는 그대로 받고, 공중 전진 대신 경사를 따라 평지 쪽으로 미끄러진다
        bool bodyOnSlope = onSlope && !grounded && !sliding && Time.fixedTime >= ignoreGroundUntil;
        // 붙어 있는 동안은 기본 중력까지 상쇄해 공중에 멈추고, 그 외에는 추가 중력 적용
        if (Stuck) rb.AddForce(-Physics.gravity, ForceMode.Acceleration);
        else rb.AddForce(Physics.gravity * (gravityMultiplier - 1f), ForceMode.Acceleration);

        if (status != null && status.IsLocked) { jumpQueued = false; sliding = false; return; }
        if (sliding) { jumpQueued = false; HeadSlide(onSlope); return; }
        if (turnInput != 0f && (grounded || bodyOnSlope || allowAirTurn))
        {
            // 기준 전방 대비 ±maxYawOffset 안으로만 회전 → 뒤로 돌거나 후진 불가
            yawOffset = Mathf.Clamp(yawOffset + turnInput * turnSpeed * Time.fixedDeltaTime, -maxYawOffset, maxYawOffset);
            rb.MoveRotation(Quaternion.Euler(0f, baseYaw + yawOffset, 0f));
        }
        if (jumpQueued && Time.time >= jumpAt) { jumpQueued = false; TryJump(bodyOnSlope); }
        if (bodyOnSlope && Time.fixedTime < ignoreGroundUntil) bodyOnSlope = false; // 방금 점프함

        Vector3 v = rb.linearVelocity;
        if (bodyOnSlope) { rb.linearVelocity = SlideVelocity(v, slideMinSpeed); return; }
        Vector3 horizontal = new Vector3(v.x, 0f, v.z);
        if (!grounded)
        {
            float speed = forwardSpeed * (dashHeld ? dashMultiplier : 1f);
            horizontal = Quaternion.Euler(0f, baseYaw + yawOffset, 0f) * Vector3.forward * speed;
        }
        else horizontal = Vector3.MoveTowards(horizontal, Vector3.zero, groundDeceleration * Time.fixedDeltaTime);
        rb.linearVelocity = new Vector3(horizontal.x, v.y, horizontal.z);
    }
    private bool CheckGround()
    {
        Vector3 origin = groundCheck ? groundCheck.position : transform.position;
        int count = Physics.SphereCastNonAlloc(origin + Vector3.up * .05f, groundCheckRadius, Vector3.down,
            groundHits, groundCheckDistance + .05f, groundMask, QueryTriggerInteraction.Ignore);
        // 평지 면이 하나라도 걸리면 지면. 둑 기슭처럼 평지와 경사가 같이 걸려도 경사 때문에 공중 판정되지 않게 한다
        float minY = MinGroundNormalY;
        for (int i = 0; i < count; i++) if (groundHits[i].normal.y >= minY) return true;
        return false;
    }
    /// 머리로 경사(완만한 둑~절벽)를 박으면 정면(기준 전방)을 바라본 채 굳어 wallStickTime 동안 붙어 있다가,
    /// slideEaseTime에 걸쳐 속도가 붙으며 입력 없이 평지까지 미끄러진다. 평지에 닿으면 해제
    private void HeadSlide(bool onSlope)
    {
        rb.angularVelocity = Vector3.zero;
        yawOffset = 0f; rb.MoveRotation(Quaternion.Euler(0f, baseYaw, 0f));
        if (Stuck) { rb.linearVelocity = Vector3.zero; return; }
        float ease = slideEaseTime > 0f ? Mathf.Clamp01((Time.fixedTime - stickUntil) / slideEaseTime) : 1f;
        Vector3 v = rb.linearVelocity;
        if (onSlope) rb.linearVelocity = SlideVelocity(v, slideMinSpeed * ease);
        else rb.linearVelocity = new Vector3(0f, Mathf.Min(v.y, 0f), 0f); // 경사에서 떨어지면 수직 낙하
    }
    /// 경사면을 따라 내려가는 속도 (위로 향하는 성분은 버림)
    private Vector3 SlideVelocity(Vector3 v, float minSpeed)
    {
        Vector3 slideDir = Vector3.ProjectOnPlane(Vector3.down, slopeNormal).normalized;
        return slideDir * Mathf.Max(Vector3.Dot(v, slideDir), minSpeed);
    }
    private void OnCollisionEnter(Collision c) => DetectSlope(c);
    private void OnCollisionStay(Collision c) => DetectSlope(c);
    private void DetectSlope(Collision c)
    {
        if ((groundMask.value & (1 << c.gameObject.layer)) == 0) return;
        float minY = MinGroundNormalY;
        for (int i = 0; i < c.contactCount; i++)
        {
            ContactPoint p = c.GetContact(i);
            Vector3 n = p.normal;
            if (n.y >= minY || n.y <= -.5f) continue;
            touchingSlope = true; slopeNormal = n;
            // 머리(앞쪽) 접촉이면 그 면의 법선으로 미끄러지도록 바로 확정
            if (transform.InverseTransformPoint(p.point).z >= headContactZ) { touchingHead = true; return; }
        }
    }
    private void TryJump(bool bodyOnSlope)
    {
        if (grounded || bodyOnSlope || Time.fixedTime - lastGroundedAt <= coyoteTime)
        {
            SetVerticalSpeed(Mathf.Sqrt(2f * Mathf.Abs(Physics.gravity.y) * gravityMultiplier * jumpHeight));
            grounded = false; ignoreGroundUntil = Time.fixedTime + groundIgnoreTime; OnJumped?.Invoke(); SoundManager.Play(SoundManager.Sfx.Jump);
        }
        else if (!doubleJumpUsed && CurrentEggs >= eggsPerDoubleJump)
        {
            doubleJumpUsed = true;
            SetVerticalSpeed(Mathf.Sqrt(2f * Mathf.Abs(Physics.gravity.y) * gravityMultiplier * jumpHeight * doubleJumpHeightRatio));
            SetEggs(CurrentEggs - eggsPerDoubleJump); OnDoubleJumped?.Invoke(EggSpawnPosition, eggsPerDoubleJump); SoundManager.Play(SoundManager.Sfx.Jump);
        }
    }
    /// 알이 나오는 위치 (꼬리 쪽 배 아래). 더블점프 알과 물웅덩이 산란 연출이 같이 쓴다
    public Vector3 EggSpawnPosition => eggSpawnPoint ? eggSpawnPoint.position : transform.TransformPoint(DefaultEggSpawnLocal);
    public void ResetFacing()
    {
        baseYaw = transform.eulerAngles.y; yawOffset = 0f; sliding = false;
        spinAngle = 0f; if (spinModel) ApplySpin();
    }
    private void SetVerticalSpeed(float y) { Vector3 v = rb.linearVelocity; v.y = y; rb.linearVelocity = v; }
    public void SetEggs(int amount) { CurrentEggs = Mathf.Clamp(amount, 0, maxEggs); OnEggCountChanged?.Invoke(CurrentEggs, maxEggs); }
    /// 기준 전방(머리를 돌리지 않은 정면) 회전
    public Quaternion FrontRotation => Quaternion.Euler(0f, baseYaw, 0f);
    /// 순간이동(끼임 복구) 뒤: 정면을 보게 하고, 이전 자리의 경사 접촉·미끄럼·점프 예약을 지운다.
    /// 지우지 않으면 다음 물리 스텝이 이전 자리의 머리 접촉을 읽어 복귀하자마자 다시 잠길 수 있다
    public void ResetAfterTeleport()
    {
        ResetFacing();
        touchingSlope = touchingHead = false; jumpQueued = false;
    }
}
