using UnityEngine;

// Sisyphus-style chase camera: stays behind and above the salmon, looking up the river
// so the next obstacle (and the bear) is always in view.
public class FollowCamera : MonoBehaviour
{
    public Transform target;
    public bool overview = true;
    public Vector3 offset = new Vector3(0f, 3.4f, -7f);
    public Vector3 lookAhead = new Vector3(0f, 0.8f, 6f);
    public Vector3 overviewPos = new Vector3(0f, 22f, -15f);
    public Vector3 overviewLook = new Vector3(0f, 8f, 45f);

    Vector3 velocity;
    Vector3 lookPoint;

    void Start()
    {
        transform.position = overviewPos;
        lookPoint = overviewLook;
    }

    void LateUpdate()
    {
        Vector3 desiredPos, desiredLook;
        if (overview || target == null)
        {
            desiredPos = overviewPos;
            desiredLook = overviewLook;
        }
        else
        {
            var p = target.position;
            desiredPos = new Vector3(p.x * 0.5f, p.y, p.z) + offset;
            desiredLook = new Vector3(p.x * 0.8f, p.y, p.z) + lookAhead;
        }

        transform.position = Vector3.SmoothDamp(transform.position, desiredPos, ref velocity, overview ? 1.2f : 0.35f);
        lookPoint = Vector3.Lerp(lookPoint, desiredLook, 1f - Mathf.Exp(-5f * Time.deltaTime));
        transform.rotation = Quaternion.LookRotation(lookPoint - transform.position);
    }
}
