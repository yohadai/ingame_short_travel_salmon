using UnityEngine;

/// <summary>
/// 3인칭 추적 카메라: 연어의 뒤쪽 위에서 연어를 바라보며 따라간다.
/// 연어가 방향을 틀면 카메라도 부드럽게 같이 돈다.
/// </summary>
public class CameraFollow : MonoBehaviour
{
    [SerializeField] private Transform target;     // 따라갈 대상 (연어)
    [SerializeField] private float distance = 8f;  // 연어 뒤쪽으로 떨어진 거리
    [SerializeField] private float height = 4f;    // 연어보다 위로 올라간 높이
    [SerializeField] private float lookHeight = 1f;// 연어 몸보다 얼마나 위를 바라볼지
    [SerializeField] private float positionSmooth = 0.15f; // 클수록 느리게 따라옴
    [SerializeField] private float rotationSmooth = 5f;    // 클수록 빠르게 회전

    private Vector3 velocity;

    // 대상이 움직인 뒤에 카메라를 움직여야 떨림이 없으므로 LateUpdate 사용
    private void LateUpdate()
    {
        if (target == null) return;

        // 연어의 '좌우 방향(Yaw)'만 사용 -> 연어가 기울어도 카메라는 수평 유지
        Quaternion yawOnly = Quaternion.Euler(0f, target.eulerAngles.y, 0f);

        // 연어 뒤쪽 + 위쪽 위치 계산
        Vector3 desired = target.position + yawOnly * new Vector3(0f, height, -distance);
        transform.position = Vector3.SmoothDamp(transform.position, desired, ref velocity, positionSmooth);

        // 연어를 바라보는 회전 (부드럽게 보간)
        Vector3 lookPoint = target.position + Vector3.up * lookHeight;
        Quaternion lookRot = Quaternion.LookRotation(lookPoint - transform.position);
        transform.rotation = Quaternion.Slerp(transform.rotation, lookRot, rotationSmooth * Time.deltaTime);
    }
}
