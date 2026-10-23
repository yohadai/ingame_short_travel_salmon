using UnityEngine;

/// <summary>
/// 연어 키보드 조작 스크립트 (Rigidbody 기반, 3D 공간)
///
///  D      : 오른쪽으로 방향 전환 (Y축 +회전)
///  F      : 왼쪽으로 방향 전환   (Y축 -회전)
///  J      : 점프 (연어가 바라보는 앞쪽 + 위쪽). 공중에서 누르면 더블 점프 (횟수 제한)
///  K      : 누르고 있는 동안 연어가 바라보는 방향으로 가속
///  R      : 리스폰
///  ESC    : 종료(메뉴) UI 열기/닫기
///
/// 연어 오브젝트의 로컬 +Z축이 '머리 방향'이어야 한다.
/// </summary>
[RequireComponent(typeof(Rigidbody))]
public class SalmonController : MonoBehaviour
{
    // ───────────────────────── Inspector 설정값 ─────────────────────────

    [Header("키 설정")]
    [SerializeField] private KeyCode turnRightKey = KeyCode.D;
    [SerializeField] private KeyCode turnLeftKey  = KeyCode.F;
    [SerializeField] private KeyCode jumpKey      = KeyCode.J;
    [SerializeField] private KeyCode boostKey     = KeyCode.K;
    [SerializeField] private KeyCode respawnKey   = KeyCode.R;
    [SerializeField] private KeyCode menuKey      = KeyCode.Escape;

    [Header("방향 전환 (D / F)")]
    [Tooltip("키를 누르고 있을 때 초당 회전 속도 (도/초)")]
    [SerializeField] private float turnSpeed = 150f;

    [Header("점프 (J)")]
    [Tooltip("점프 시 위(+Y)로 향하는 속도")]
    [SerializeField] private float jumpUpSpeed = 7f;
    [Tooltip("점프 시 연어가 바라보는 앞쪽으로 더해지는 속도")]
    [SerializeField] private float jumpForwardSpeed = 3f;
    [Tooltip("공중에서 추가로 할 수 있는 점프 횟수 (1 = 더블 점프)")]
    [SerializeField] private int maxAirJumps = 1;

    [Header("가속 (K)")]
    [Tooltip("K를 누르는 동안 바라보는 방향으로 가해지는 가속도")]
    [SerializeField] private float boostAcceleration = 15f;
    [Tooltip("수평(앞뒤좌우) 최대 속력. 낙하 속도는 제한하지 않음")]
    [SerializeField] private float maxHorizontalSpeed = 15f;

    [Header("바닥 판정")]
    [Tooltip("접촉면의 법선 y값이 이 값 이상이면 '바닥'으로 인정 (0.5 ≈ 60도 이하 경사)")]
    [SerializeField, Range(0f, 1f)] private float groundNormalMinY = 0.5f;

    [Header("리스폰 (R)")]
    [Tooltip("비워두면 게임 시작 시 위치에서 부활")]
    [SerializeField] private Transform respawnPoint;

    [Header("UI (선택)")]
    [Tooltip("ESC로 열고 닫을 종료 UI 패널. 없어도 동작함")]
    [SerializeField] private GameObject menuPanel;

    [Header("디버그")]
    [SerializeField] private bool showDebugInfo = true;

    // ───────────────────────── 내부 변수 ─────────────────────────

    private Rigidbody rb;

    // Update에서 읽은 입력을 FixedUpdate로 전달하기 위한 변수들
    private float turnInput;         // -1(F, 왼쪽) ~ 0 ~ +1(D, 오른쪽)
    private bool jumpRequested;      // J를 '눌렀던 순간' 기록
    private bool boostHeld;          // K를 누르고 있는지
    private bool respawnRequested;   // R을 눌렀는지

    // 상태
    private bool isGrounded;
    private bool touchedGroundThisStep;
    private int airJumpsLeft;
    private float ignoreGroundUntil; // 점프 직후 잠깐 바닥 판정 무시

    private Vector3 startPosition;
    private Quaternion startRotation;

    // ───────────────────────── 유니티 생명주기 ─────────────────────────

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();

        // X/Z축 회전 금지 -> 연어가 눕거나 뒤집히지 않고, 오직 Y축 회전(방향 전환)만 허용
        rb.constraints = RigidbodyConstraints.FreezeRotationX
                       | RigidbodyConstraints.FreezeRotationZ;

        startPosition = transform.position;
        startRotation = transform.rotation;
        airJumpsLeft = maxAirJumps;
    }

    // 입력은 매 프레임 확인 (Update)
    private void Update()
    {
        // ESC는 일시정지 중에도 동작해야 하므로 가장 먼저 처리
        if (Input.GetKeyDown(menuKey))
        {
            ToggleMenu();
        }

        // 일시정지(timeScale = 0) 중에는 게임 입력 무시
        if (Time.timeScale == 0f) return;

        turnInput = 0f;
        if (Input.GetKey(turnRightKey)) turnInput += 1f;
        if (Input.GetKey(turnLeftKey))  turnInput -= 1f;

        // GetKeyDown은 '눌린 프레임'에만 true -> 놓치지 않도록 플래그에 저장
        if (Input.GetKeyDown(jumpKey))    jumpRequested = true;
        if (Input.GetKeyDown(respawnKey)) respawnRequested = true;

        boostHeld = Input.GetKey(boostKey);
    }

    // 물리 처리는 FixedUpdate에서
    private void FixedUpdate()
    {
        UpdateGroundedState();

        if (respawnRequested)
        {
            respawnRequested = false;
            jumpRequested = false;
            Respawn();
            return;
        }

        ApplyTurn();

        if (jumpRequested)
        {
            jumpRequested = false;
            TryJump();
        }

        ApplyBoost();
        LimitHorizontalSpeed();
    }

    // ───────────────────────── 바닥 판정 ─────────────────────────

    private void OnCollisionEnter(Collision collision) => CheckGround(collision);
    private void OnCollisionStay(Collision collision)  => CheckGround(collision);

    // 접촉면 중 '위쪽을 향하는 면'이 하나라도 있으면 바닥에 닿은 것으로 판단
    private void CheckGround(Collision collision)
    {
        for (int i = 0; i < collision.contactCount; i++)
        {
            if (collision.GetContact(i).normal.y >= groundNormalMinY)
            {
                touchedGroundThisStep = true;
                return;
            }
        }
    }

    private void UpdateGroundedState()
    {
        // 직전 물리 스텝에서 충돌 콜백이 기록한 결과를 확정
        isGrounded = touchedGroundThisStep;
        touchedGroundThisStep = false;

        // 점프 직후엔 아직 바닥 접촉이 남아 있을 수 있어서 잠깐 무시
        if (Time.fixedTime < ignoreGroundUntil) isGrounded = false;

        if (isGrounded) airJumpsLeft = maxAirJumps;
    }

    // ───────────────────────── 동작 구현 ─────────────────────────

    // D / F : 좌우 방향 전환 (Y축 회전)
    private void ApplyTurn()
    {
        if (turnInput == 0f) return; // 입력이 없으면 물리엔진(각속도 감쇠, 충돌)에 맡김

        // Unity에서 Y축 +회전 = 위에서 봤을 때 시계 방향 = 오른쪽으로 회전
        float radPerSec = turnInput * turnSpeed * Mathf.Deg2Rad;
        rb.angularVelocity = new Vector3(0f, radPerSec, 0f);
    }

    // J : 점프 / 더블 점프
    private void TryJump()
    {
        if (isGrounded)
        {
            DoJump();
        }
        else if (airJumpsLeft > 0)
        {
            airJumpsLeft--;
            DoJump();
        }
    }

    private void DoJump()
    {
        Vector3 v = rb.linearVelocity;   // Unity 2022 이하: rb.velocity
        v.y = jumpUpSpeed;               // 위쪽 속도는 '덮어쓰기' -> 매번 같은 높이
        v += transform.forward * jumpForwardSpeed; // 앞쪽(바라보는 방향)은 '더하기' -> 기존 속도 유지
        rb.linearVelocity = v;

        ignoreGroundUntil = Time.fixedTime + 0.1f;
        isGrounded = false;
    }

    // K : 가속
    private void ApplyBoost()
    {
        if (!boostHeld) return;

        // transform.forward = 연어 머리가 향한 방향
        rb.AddForce(transform.forward * boostAcceleration, ForceMode.Acceleration);
    }

    // 수평 속력만 제한 (낙하 속도까지 막으면 중력이 부자연스러워짐)
    private void LimitHorizontalSpeed()
    {
        Vector3 v = rb.linearVelocity;
        Vector3 horizontal = new Vector3(v.x, 0f, v.z);

        if (horizontal.magnitude > maxHorizontalSpeed)
        {
            horizontal = horizontal.normalized * maxHorizontalSpeed;
            rb.linearVelocity = new Vector3(horizontal.x, v.y, horizontal.z);
        }
    }

    // R : 리스폰 (나중에 방해요소 충돌 시 다른 스크립트에서 호출 가능)
    public void Respawn()
    {
        Vector3 pos = respawnPoint != null ? respawnPoint.position : startPosition;
        Quaternion rot = respawnPoint != null ? respawnPoint.rotation : startRotation;

        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
        transform.SetPositionAndRotation(pos, rot);

        airJumpsLeft = maxAirJumps;
    }

    // ESC : 종료 UI 토글
    private void ToggleMenu()
    {
        if (menuPanel == null)
        {
            Debug.Log("ESC 입력됨 (menuPanel이 연결되지 않았습니다)");
            return;
        }

        bool open = !menuPanel.activeSelf;
        menuPanel.SetActive(open);
        Time.timeScale = open ? 0f : 1f; // 열려 있는 동안 게임 정지
    }

    // ───────────────────────── 디버그 표시 ─────────────────────────

    private void OnGUI()
    {
        if (!showDebugInfo || rb == null) return;

        Vector3 v = rb.linearVelocity;
        float horizontalSpeed = new Vector3(v.x, 0f, v.z).magnitude;

        GUI.Label(new Rect(10, 10, 400, 100),
            $"Grounded : {isGrounded}\n" +
            $"Air Jumps: {airJumpsLeft} / {maxAirJumps}\n" +
            $"Speed(XZ): {horizontalSpeed:F1}");
    }
}
