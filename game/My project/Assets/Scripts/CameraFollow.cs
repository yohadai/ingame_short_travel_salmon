using UnityEngine;

public class CameraFollow : MonoBehaviour
{
    [SerializeField] private Transform target;
    [SerializeField] private float pitch = 30f, yaw, distance = 8f;
    [SerializeField] private Vector3 lookOffset = new Vector3(0, .5f, 0);
    [SerializeField] private float followSmoothTime = .2f, fieldOfView = 60f;
    [SerializeField] private bool followHeadingYaw;
    private Vector3 velocity;
    private Camera cam;
    private void Awake() { cam = GetComponent<Camera>(); if (cam) cam.fieldOfView = fieldOfView; }
    private void LateUpdate()
    {
        if (!target) return;
        SalmonStatus status = target.GetComponent<SalmonStatus>();
        if (status && status.State == SalmonStatus.SalmonState.Victory) return;
        float cameraYaw = followHeadingYaw ? target.eulerAngles.y + yaw : yaw;
        Quaternion rotation = Quaternion.Euler(pitch, cameraYaw, 0f);
        Vector3 focus = target.position + lookOffset;
        Vector3 desired = focus + rotation * (Vector3.back * distance);
        transform.position = Vector3.SmoothDamp(transform.position, desired, ref velocity, followSmoothTime);
        transform.rotation = rotation;
    }
}
