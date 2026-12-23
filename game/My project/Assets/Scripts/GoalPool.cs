using System.Collections;
using UnityEngine;

/// <summary>
/// 물웅덩이 (document/기획서/Salmon2_물웅덩이_기획서 v1.0, 12.13 변경 반영).
/// 연어가 웅덩이 모델(솔리드 콜라이더)에 닿으면 그 자리에서 한 번만 승리 판정한다. 공중 판정 볼륨은 없다.
/// 둘레 옆면처럼 공중에서 닿아도 떠 있지 않도록, 수평 이동 없이 아래로만 떨어져 받쳐 주는 면 위에 멈춘 뒤 알을 낳는다.
/// 바위 옆면에 걸리거나 머리만 바위에 얹혀 몸 아래가 떠 있으면, 걸린 곳에서 떨어지는 쪽으로 살짝 밀려 내려온다.
/// 접촉 감지는 연어 쪽(SalmonStatus.OnCollisionEnter)에서 하고 Reach를 호출한다. 모델 계층 어디에 콜라이더가 있어도 된다.
/// 진입한 순간 남은 더블점프 횟수(= 남은 알 ÷ 1회 소모량)로 성공·실패를 확정해 낳는 알 개수만 달리하고,
/// 입력 잠금·Kinematic 전환, 카메라 회전, 결과 UI(상단 문구 + 버튼 3개)를 한꺼번에 시작한다.
/// </summary>
public class GoalPool : MonoBehaviour
{
    [Header("결과 판정")]
    [Tooltip("남은 더블점프 횟수(남은 알 ÷ 1회 소모량)가 이 값 이상이면 성공, 미만이면 실패")]
    [SerializeField] private int minEggsForSuccess = 30;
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

    [Header("참조 (비어 있으면 자동)")]
    [Tooltip("산란 연출용 파티클(원뿔 축 = 로컬 +Z). 재생 시 연어 꼬리 쪽 배 아래로 옮겨 아래·뒤로 흘려 낸다")]
    [SerializeField] private ParticleSystem eggBurst;
    [SerializeField] private GameManager gameManager;
    [SerializeField] private CameraFollow cameraFollow;

    public int MinEggsForSuccess => minEggsForSuccess;
    private bool triggered;

    private void Awake()
    {
        if (!eggBurst) eggBurst = GetComponentInChildren<ParticleSystem>(true);
        if (!gameManager) gameManager = FindFirstObjectByType<GameManager>();
        if (!cameraFollow) cameraFollow = FindFirstObjectByType<CameraFollow>();
    }

    /// 연어가 웅덩이 모델에 닿았을 때 SalmonStatus가 호출한다
    public void Reach(SalmonStatus status)
    {
        if (triggered || !status) return;
        if (status.State == SalmonStatus.SalmonState.Dead || status.State == SalmonStatus.SalmonState.Victory) return;
        if (gameManager && gameManager.State != GameManager.GameState.Playing) return;
        triggered = true;

        // 닿은 순간의 남은 횟수로 결과 확정 (이후 값이 바뀌어도 결과는 그대로)
        SalmonController controller = status.GetComponent<SalmonController>();
        int remaining = controller ? controller.CurrentEggs / Mathf.Max(1, controller.EggsPerDoubleJump) : 0;
        bool success = remaining >= minEggsForSuccess;

        // 입력 잠금. 수평 이동은 멈추고, 아래로만 떨어져 받쳐 주는 면에 닿으면 정지(Kinematic)
        status.Win();
        Animator animator = status.GetComponentInChildren<Animator>();
        if (animator && animator.runtimeAnimatorController) animator.SetTrigger("Spawn");
        StartCoroutine(SettleAndSpawn(status, controller, success ? successBurstCount : failBurstCount));
        if (cameraFollow) cameraFollow.StartOrbit(status.transform);
        if (gameManager) gameManager.ShowVictory(success, success ? successMessage : failMessage);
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
