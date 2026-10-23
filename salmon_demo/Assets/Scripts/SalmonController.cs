using System;
using UnityEngine;

// Physics-driven salmon. Alternate A/D tail strokes to swim, hold Space to charge a leap.
// Out of water the fish can only flop around, which is where most of the pain comes from.
[RequireComponent(typeof(Rigidbody))]
public class SalmonController : MonoBehaviour
{
    public float strokeImpulse = 1.7f;
    public float flopImpulse = 2.6f;
    public float minJump = 3f;
    public float maxJump = 11f;
    public float buoyancy = 0.97f;
    public float chargeTime = 0.8f;
    public float steerAccel = 5f;
    public bool inputEnabled = true;
    public Transform tail;

    public bool InWater => Time.time - lastWaterTime < 0.1f;
    public bool Leaping => Time.time < leapUntil;
    public bool Charging { get; private set; }
    public float Charge { get; private set; }
    public int StrokeStreak { get; private set; }
    public Rigidbody Body => rb;

    public event Action<string> Feedback;
    public event Action Jumped;
    public event Action Landed;

    Rigidbody rb;
    float lastWaterTime = -10f;
    float lastStrokeTime = -10f;
    int lastSide;
    float steer;
    float tailAngle, tailTarget;
    float jumpReadyTime;
    float leapUntil;

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        rb.mass = 1f;
        rb.drag = 0.05f;
        rb.angularDrag = 0.3f;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        rb.maxAngularVelocity = 20f;
        rb.sleepThreshold = 0f;
    }

    public void MarkInWater() => lastWaterTime = Time.time;

    void Update()
    {
        if (inputEnabled)
        {
            if (Input.GetKeyDown(KeyCode.A)) Stroke(-1);
            if (Input.GetKeyDown(KeyCode.D)) Stroke(1);
            Steer((Input.GetKey(KeyCode.RightArrow) ? 1f : 0f) - (Input.GetKey(KeyCode.LeftArrow) ? 1f : 0f));
            SetJumpHeld(Input.GetKey(KeyCode.Space));
        }

        // Tail: snap toward the last stroke, then relax with a lazy idle wiggle.
        tailTarget = Mathf.MoveTowards(tailTarget, 0f, 160f * Time.deltaTime);
        float idle = Mathf.Sin(Time.time * (InWater ? 6f : 18f)) * (InWater ? 8f : 25f);
        tailAngle = Mathf.Lerp(tailAngle, tailTarget + idle, 1f - Mathf.Exp(-20f * Time.deltaTime));
        if (tail != null) tail.localRotation = Quaternion.Euler(0f, tailAngle, 0f);
    }

    public void Steer(float amount) => steer = Mathf.Clamp(amount, -1f, 1f);

    public void Stroke(int side)
    {
        float dt = Time.time - lastStrokeTime;
        lastStrokeTime = Time.time;
        tailTarget = side * 45f;

        if (!InWater)
        {
            rb.AddForce(Vector3.up * flopImpulse + UnityEngine.Random.insideUnitSphere * 0.8f, ForceMode.Impulse);
            rb.AddTorque(UnityEngine.Random.insideUnitSphere * 1.5f, ForceMode.Impulse);
            StrokeStreak = 0;
            lastSide = side;
            return;
        }

        float power;
        if (side == lastSide)
        {
            power = 0.25f;
            StrokeStreak = 0;
            rb.AddTorque(Vector3.up * side * 0.6f, ForceMode.Impulse);
            Feedback?.Invoke("한쪽만 치면 빙글빙글!");
        }
        else if (dt < 0.17f)
        {
            power = 0.4f;
            StrokeStreak = 0;
            Feedback?.Invoke("너무 급해!");
        }
        else if (dt > 0.6f)
        {
            power = 0.6f;
            StrokeStreak = 1;
        }
        else
        {
            power = 1f;
            StrokeStreak++;
        }
        lastSide = side;

        var dir = transform.forward;
        dir.y = Mathf.Min(dir.y, 0.15f); // swimming shouldn't launch you out of the water; jumping does that
        rb.AddForce(dir.normalized * strokeImpulse * power, ForceMode.Impulse);
        rb.AddTorque(Vector3.up * side * 0.12f, ForceMode.Impulse);
    }

    public void SetJumpHeld(bool held)
    {
        if (held)
        {
            if (!Charging && Time.time >= jumpReadyTime)
            {
                Charging = true;
                Charge = 0f;
            }
            if (Charging) Charge = Mathf.Min(1f, Charge + Time.deltaTime / chargeTime);
        }
        else if (Charging)
        {
            Charging = false;
            Jump(Charge);
        }
    }

    void Jump(float charge)
    {
        jumpReadyTime = Time.time + 0.5f;
        if (Time.time - lastWaterTime > 0.25f)
        {
            Stroke(lastSide == 1 ? -1 : 1);
            Feedback?.Invoke("물 밖에선 점프 못 해!");
            return;
        }

        var flat = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
        flat = flat.sqrMagnitude < 0.01f ? Vector3.forward : flat.normalized;
        var dir = (flat + Vector3.up).normalized; // 45 degrees
        var v = rb.velocity;
        v.y = Mathf.Max(v.y, 0f);
        rb.velocity = v * 0.5f;
        rb.AddForce(dir * Mathf.Lerp(minJump, maxJump, charge), ForceMode.VelocityChange);
        leapUntil = Time.time + 0.3f;
        Jumped?.Invoke();
    }

    void OnCollisionEnter(Collision c) => CheckLanding(c);
    void OnCollisionStay(Collision c) => CheckLanding(c);

    // Touching the top of a bank, a hill or the ground outside the river = beached.
    void CheckLanding(Collision c)
    {
        if (!c.collider.TryGetComponent(out Land _)) return;
        for (int i = 0; i < c.contactCount; i++)
        {
            if (c.GetContact(i).normal.y > 0.6f)
            {
                Landed?.Invoke();
                return;
            }
        }
    }

    public void KnockBack()
    {
        Charging = false;
        rb.velocity = new Vector3(UnityEngine.Random.Range(-2f, 2f), 6.5f, -9f);
        rb.angularVelocity = UnityEngine.Random.onUnitSphere * 12f;
    }

    public void ResetTo(Vector3 pos)
    {
        rb.velocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
        rb.position = pos;
        rb.rotation = Quaternion.identity;
        transform.SetPositionAndRotation(pos, Quaternion.identity);
        Charging = false;
        StrokeStreak = 0;
    }

    void FixedUpdate()
    {
        if (!InWater) return;

        // Keep the fish upright and nose slightly up-river while swimming; yaw stays the player's problem.
        var flat = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
        if (flat.sqrMagnitude < 0.01f) flat = Vector3.ProjectOnPlane(transform.up, Vector3.up);
        if (flat.sqrMagnitude > 0.0001f)
        {
            flat.Normalize();
            var right = Vector3.Cross(Vector3.up, flat);
            var target = Quaternion.LookRotation(Quaternion.AngleAxis(-4f, right) * flat, Vector3.up);
            (target * Quaternion.Inverse(rb.rotation)).ToAngleAxis(out float angle, out Vector3 axis);
            if (angle > 180f) angle -= 360f;
            if (Mathf.Abs(angle) > 0.01f && !float.IsNaN(axis.x))
                rb.AddTorque(axis * (angle * Mathf.Deg2Rad * 12f) - rb.angularVelocity * 3f, ForceMode.Acceleration);
        }

        rb.AddTorque(Vector3.up * steer * steerAccel, ForceMode.Acceleration);
    }
}
