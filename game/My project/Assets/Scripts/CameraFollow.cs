using UnityEngine;

public class CameraFollow : MonoBehaviour
{
    [SerializeField] private Transform target;
    [SerializeField] private float pitch = 30f, yaw, distance = 8f;
    [SerializeField] private Vector3 lookOffset = new Vector3(0, .5f, 0);
    [SerializeField] private float followSmoothTime = .2f, fieldOfView = 60f;
    [SerializeField] private bool followHeadingYaw;
    [Header("승리 회전 (물웅덩이 기획서 6장)")]
    [Tooltip("연어 주위를 도는 속도(°/s)")]
    [SerializeField] private float orbitSpeed = 45f;
    [Tooltip("회전 중 카메라 각도(°)")]
    [SerializeField] private float orbitPitch = 10f;
    [Tooltip("회전 중 연어와 카메라 사이 거리(m)")]
    [SerializeField] private float orbitDistance = 3f;
    [Tooltip("추적 위치에서 회전 위치로 부드럽게 옮기는 시간(s)")]
    [SerializeField] private float orbitBlendTime = 1f;
    private Vector3 velocity;
    private Camera cam;
    private bool orbiting;
    private float orbitYaw, orbitStart;
    private Vector3 blendFromPosition;
    private Quaternion blendFromRotation;
    private void Awake() { cam = GetComponent<Camera>(); if (cam) cam.fieldOfView = fieldOfView; }
    /// 추적을 끄고 pivot(연어) + lookOffset을 중심으로 yaw만 회전한다. 버튼을 누를 때까지 계속된다
    public void StartOrbit(Transform pivot)
    {
        if (pivot) target = pivot;
        orbiting = true; orbitStart = Time.time;
        orbitYaw = transform.eulerAngles.y;
        blendFromPosition = transform.position; blendFromRotation = transform.rotation;
    }
    private void LateUpdate()
    {
        if (!target) return;
        if (orbiting) { Orbit(); return; }
        SalmonStatus status = target.GetComponent<SalmonStatus>();
        if (status && status.State == SalmonStatus.SalmonState.Victory) return;
        float cameraYaw = followHeadingYaw ? target.eulerAngles.y + yaw : yaw;
        Quaternion rotation = Quaternion.Euler(pitch, cameraYaw, 0f);
        Vector3 focus = target.position + lookOffset;
        Vector3 desired = focus + rotation * (Vector3.back * distance);
        transform.position = Vector3.SmoothDamp(transform.position, desired, ref velocity, followSmoothTime);
        transform.rotation = rotation;
    }
    private void Orbit()
    {
        orbitYaw += orbitSpeed * Time.deltaTime;
        Quaternion rotation = Quaternion.Euler(orbitPitch, orbitYaw, 0f);
        Vector3 desired = target.position + lookOffset + rotation * (Vector3.back * orbitDistance);
        float t = orbitBlendTime > 0f ? Mathf.SmoothStep(0f, 1f, (Time.time - orbitStart) / orbitBlendTime) : 1f;
        transform.position = Vector3.Lerp(blendFromPosition, desired, t);
        transform.rotation = Quaternion.Slerp(blendFromRotation, rotation, t);
    }
}
