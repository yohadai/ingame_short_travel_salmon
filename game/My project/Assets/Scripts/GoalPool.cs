using System.Collections;
using UnityEngine;

/// <summary>
/// 물웅덩이 (document/기획서/Salmon2_물웅덩이_기획서 v1.0, 12.13 변경 반영).
/// 연어가 웅덩이 모델(솔리드 콜라이더)에 닿으면 그 자리에서 한 번만 승리 판정한다. 공중 판정 볼륨은 없다.
/// 둘레 옆면처럼 공중에서 닿아도 떠 있지 않도록, 수평 이동 없이 아래로만 떨어져 받쳐 주는 면 위에 멈춘 뒤 알을 낳는다.
/// 바위 옆면에 걸리거나 머리만 바위에 얹혀 몸 아래가 떠 있으면, 걸린 곳에서 떨어지는 쪽으로 살짝 밀려 내려온다.
/// 접촉 감지는 연어 쪽(SalmonStatus.OnCollisionEnter)에서 하고 Reach를 호출한다. 모델 계층 어디에 콜라이더가 있어도 된다.
/// 진입한 순간 남은 더블점프 횟수(= 남은 알 ÷ 1회 소모량)로 성공·실패를 확정해 낳는 알 개수만 달리한다.
/// 수면에 닿으면 그 자리에서 입력 잠금·정지, 카메라 회전, 결과 UI(상단 문구 + 버튼 3개)를 한꺼번에 시작한다.
/// 물가(흙 둘레·바위)에 닿으면 입력을 잠그고 수면 가운데(SpawnPoint)로 한 번 점프한 뒤, 착지하면 위 연출을 시작한다
/// (12.23 요청. 기획서는 "닿은 자리에서 멈춤, 같은 순간에 결과 UI" — 가이드라인 6장).
/// </summary>
public class GoalPool : MonoBehaviour
{
    [Header("결과 판정")]
    [Tooltip("남은 더블점프 횟수(남은 알 ÷ 1회 소모량)가 이 값 이상이면 성공, 미만이면 실패. 12.30 결정: 최대 10회 중 3회 (기존 100회 중 30회와 같은 비율)")]
    [SerializeField] private int minEggsForSuccess = 3;
    [Tooltip("성공 시 EggBurst 방출 개수")]
    [SerializeField] private int successBurstCount = 150;
    [Tooltip("실패 시 EggBurst 방출 개수 (0 = 방출 없음)")]
    [SerializeField] private int failBurstCount = 0;
    [Tooltip("성공 문구")]
    [TextArea][SerializeField] private string successMessage = "당신은 마지막 생존자가 아닙니다. 연어 가문의 미래를 당신이 바꾸었습니다.";
    [Tooltip("실패 문구")]
    [TextArea][SerializeField] private string failMessage = "물웅덩이에 도착했지만 남은 알이 없어 대를 잇지 못하였습니다.";

    [Header("산란 연출")]
    [Tooltip("알을 다 낳는 데 걸리는 시간(s). 이 시간에 걸쳐 조금씩 나온다")]
    [SerializeField] private float spawnDuration = 1.5f;
    [Tooltip("알이 흘러나오는 방향: 아래 기준으로 뒤쪽(꼬리 방향)으로 기울이는 정도. 0 = 수직 아래")]
    [SerializeField] private float spawnBackTilt = .6f;
    [Tooltip("닿은 뒤 아래로 떨어져 멈출 때까지 기다리는 최대 시간(s). 이 시간이 지나면 그 자리에서 멈춘다")]
    [SerializeField] private float settleTimeout = 1.5f;
    [Tooltip("바위 옆면에 걸리거나 머리만 바위에 얹혀 몸 아래가 떠 있을 때, 걸린 곳에서 떨어지도록 미는 속도(m/s)")]
    [SerializeField] private float slideOffSpeed = 1f;
    [Tooltip("몸통(캡슐) 아래와 그 바로 밑 면 사이가 이보다 벌어져 있으면 떠 있는 것으로 본다(m). 평지에서는 머리 공 충돌체 때문에 약 0.1 m")]
    [SerializeField] private float perchGap = .2f;

    [Header("물가 점프 (12.23 요청)")]
    [Tooltip("물가에 닿았을 때 수면 가운데까지 점프하는 시간(s)")]
    [SerializeField] private float edgeJumpTime = .8f;
    [Tooltip("점프 꼭대기 높이: 출발·도착 중 높은 쪽에서 위로(m)")]
    [SerializeField] private float edgeJumpHeight = 1.5f;
    [Tooltip("점프 도착점: SpawnPoint(수면)에서 위로 이만큼(m). 도착 뒤 수면까지 아래로 떨어져 멈춘다")]
    [SerializeField] private float edgeJumpLandHeight = .55f;

    [Header("참조 (비어 있으면 자동)")]
    [Tooltip("수면 콜라이더. 여기에 닿으면 그 자리에서, 그 외(흙 둘레·바위)에 닿으면 SpawnPoint로 점프한 뒤 연출. 비면 자식 중 이름에 water가 든 콜라이더")]
    [SerializeField] private Collider waterSurface;
    [Tooltip("수면 가운데(산란 위치). 물가에 닿았을 때 점프 목표. 비면 자식 SpawnPoint")]
    [SerializeField] private Transform spawnPoint;
    [Tooltip("산란 연출용 파티클(원뿔 축 = 로컬 +Z). 재생 시 연어 꼬리 쪽 배 아래로 옮겨 아래·뒤로 흘려 낸다")]
    [SerializeField] private ParticleSystem eggBurst;
    [SerializeField] private GameManager gameManager;
    [SerializeField] private CameraFollow cameraFollow;

    public int MinEggsForSuccess => minEggsForSuccess;
    private bool triggered;

    private void Awake()
    {
        if (!eggBurst) eggBurst = GetComponentInChildren<ParticleSystem>(true);
        if (!spawnPoint) spawnPoint = transform.Find("SpawnPoint");
        if (!waterSurface)
            foreach (var c in GetComponentsInChildren<Collider>(true))
                if (c.name.ToLowerInvariant().Contains("water")) { waterSurface = c; break; }
        if (!gameManager) gameManager = FindFirstObjectByType<GameManager>();
        if (!cameraFollow) cameraFollow = FindFirstObjectByType<CameraFollow>();
    }

    /// 연어가 웅덩이 모델에 닿았을 때 SalmonStatus가 호출한다. touched = 닿은 콜라이더
    public void Reach(SalmonStatus status, Collider touched = null)
    {
        if (triggered || !status) return;
        if (status.State == SalmonStatus.SalmonState.Dead || status.State == SalmonStatus.SalmonState.Victory) return;
        if (gameManager && gameManager.State != GameManager.GameState.Playing) return;
        triggered = true;

        // 닿은 순간의 남은 횟수로 결과 확정 (이후 값이 바뀌어도 결과는 그대로)
        SalmonController controller = status.GetComponent<SalmonController>();
        int remaining = controller ? controller.CurrentEggs / Mathf.Max(1, controller.EggsPerDoubleJump) : 0;
        bool success = remaining >= minEggsForSuccess;

        // 입력 잠금. 수면이면 바로 연출, 물가면 수면 가운데로 점프한 뒤 연출
        status.Win();
        bool jump = spawnPoint && waterSurface && touched && touched != waterSurface;
        if (!jump) BeginPresentation(status, success);
        StartCoroutine(Sequence(status, controller, success, jump));
    }

    /// Spawn 애니메이션, 카메라 회전, 결과 UI 시작
    private void BeginPresentation(SalmonStatus status, bool success)
    {
        Animator animator = status.GetComponentInChildren<Animator>();
        if (animator && animator.runtimeAnimatorController) animator.SetTrigger("Spawn");
        if (cameraFollow) cameraFollow.StartOrbit(status.transform);
        if (gameManager) gameManager.ShowVictory(success, success ? successMessage : failMessage);
        if (success) SoundManager.Play(SoundManager.Sfx.Win); // 실패(알 부족)일 때는 승리음 없음
    }

    private IEnumerator Sequence(SalmonStatus status, SalmonController controller, bool success, bool jump)
    {
        if (jump)
        {
            yield return JumpToCenter(status);
            BeginPresentation(status, success);
        }
        yield return SettleAndSpawn(status, controller, success ? successBurstCount : failBurstCount);
    }

    /// 물가에서 수면 가운데 위(SpawnPoint + edgeJumpLandHeight)까지 포물선으로 한 번 점프한다.
    /// 그동안은 Kinematic이라 바위·둘레를 지나가며 부딪히지 않는다. 처음 25% 동안 점프 방향으로 몸을 돌린다
    private IEnumerator JumpToCenter(SalmonStatus status)
    {
        Rigidbody body = status.GetComponent<Rigidbody>();
        if (!body) yield break;
        body.isKinematic = true;
        Vector3 start = body.position, end = spawnPoint.position + Vector3.up * edgeJumpLandHeight;
        // 2차 베지어: 가운데 조절점 높이를 2·꼭대기 − 양끝 평균으로 두면 s = 0.5에서 꼭대기 높이가 된다
        float apex = Mathf.Max(start.y, end.y) + edgeJumpHeight;
        Vector3 mid = (start + end) * .5f; mid.y = 2f * apex - (start.y + end.y) * .5f;
        Quaternion fromRot = body.rotation, toRot = fromRot;
        Vector3 flat = end - start; flat.y = 0f;
        if (flat.sqrMagnitude > .09f) toRot = Quaternion.LookRotation(flat.normalized, Vector3.up);
        float t0 = Time.time;
        while (true)
        {
            yield return new WaitForFixedUpdate();
            float s = edgeJumpTime > 0f ? Mathf.Clamp01((Time.time - t0) / edgeJumpTime) : 1f;
            float u = 1f - s;
            body.MovePosition(u * u * start + 2f * u * s * mid + s * s * end);
            body.MoveRotation(Quaternion.Slerp(fromRot, toRot, Mathf.SmoothStep(0f, 1f, s / .25f)));
            if (s >= 1f) break;
        }
        yield return new WaitForFixedUpdate();
        status.TakeVictoryContact(out _);   // 점프 전 접촉 기록은 버린다
        body.isKinematic = false;
        body.linearVelocity = Vector3.zero;
    }

    /// 아래로만 떨어지다가, 배 아래가 완만한 면(경사 약 45° 이하)에 닿아 있고 몸 중심 아래도 비어 있지 않은(perchGap 이하)
    /// 상태에서 세로 속도가 거의 0인 채 3 물리 스텝 이어지면 멈추고 산란을 시작한다.
    /// 바위 옆면에만 걸렸거나 머리만 바위에 얹혀 몸 아래가 떠 있으면 걸린 곳에서 떨어지는 쪽으로 살짝 밀어 내려오게 한다
    private IEnumerator SettleAndSpawn(SalmonStatus status, SalmonController controller, int burst)
    {
        Rigidbody body = status.GetComponent<Rigidbody>();
        CapsuleCollider capsule = status.GetComponent<CapsuleCollider>();
        float bodyRadius = capsule ? capsule.radius : .4f;
        if (body)
        {
            body.angularVelocity = Vector3.zero;
            float until = Time.time + settleTimeout; int still = 0;
            while (Time.time < until && still < 3)
            {
                yield return new WaitForFixedUpdate();
                Vector3 v = body.linearVelocity;
                bool supported = status.TakeVictoryContact(out Vector3 away)    // 이번 물리 스텝의 접촉
                                 && !Perched(body, status, bodyRadius);
                Vector3 push = supported ? Vector3.zero : away * slideOffSpeed;
                body.linearVelocity = new Vector3(push.x, Mathf.Min(v.y, 0f), push.z);
                still = supported && v.y > -.05f ? still + 1 : 0;
            }
            body.linearVelocity = Vector3.zero; body.isKinematic = true;
        }
        if (eggBurst && burst > 0)
        {
            Vector3 point = controller ? controller.EggSpawnPosition : status.transform.position;
            Vector3 dir = (Vector3.down - status.transform.forward * spawnBackTilt).normalized;
            eggBurst.transform.SetPositionAndRotation(point, Quaternion.LookRotation(dir));
            yield return LayEggs(burst);
        }
    }

    /// 산란: 한 번에 터뜨리지 않고 spawnDuration에 걸쳐 정확히 count개를 나눠 낳는다
    /// 몸 중심 바로 아래 면이 몸통 아래쪽에서 perchGap보다 멀면 true (머리만 바위 등에 얹힌 상태)
    private bool Perched(Rigidbody body, SalmonStatus status, float bodyRadius)
    {
        int mask = ~(1 << status.gameObject.layer | 1 << LayerMask.NameToLayer("Ignore Raycast"));
        if (!Physics.Raycast(body.position, Vector3.down, out RaycastHit hit, 5f, mask, QueryTriggerInteraction.Ignore)) return true;
        return hit.distance - bodyRadius > perchGap;
    }

    private IEnumerator LayEggs(int count)
    {
        const float interval = .05f;
        int steps = Mathf.Max(1, Mathf.RoundToInt(spawnDuration / interval)), emitted = 0;
        for (int i = 1; i <= steps; i++)
        {
            int target = Mathf.RoundToInt((float)count * i / steps);
            if (target > emitted) { eggBurst.Emit(target - emitted); emitted = target; }
            yield return new WaitForSeconds(interval);
        }
    }
}
