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
    [SerializeField] private float jumpHeight = 1f;
    [SerializeField] private float gravityMultiplier = 2f;
    [SerializeField] private float forwardSpeed = 6f;
    [SerializeField] private float dashMultiplier = 2f;
    [SerializeField] private float doubleJumpHeightRatio = .5f;
    [SerializeField] private float jumpInputDelay = .2f;
    [SerializeField] private float groundDeceleration = 60f;
    [Header("Air jumps / ground check")]
    [SerializeField] private int maxDoubleJumps = 100;
    [SerializeField] private LayerMask groundMask = ~0;
    [SerializeField] private float groundCheckRadius = .3f;
    [SerializeField] private float groundCheckDistance = .2f;
    [SerializeField] private float groundIgnoreTime = .1f;
    [SerializeField] private float coyoteTime = .1f;
    [SerializeField] private SalmonStatus status;
    [SerializeField] private Transform groundCheck;
    [SerializeField] private Transform eggSpawnPoint;

    public event Action<int,int> OnDoubleJumpCountChanged;
    public event Action<Vector3> OnDoubleJumped;
    public event Action OnJumped;
    public event Action OnLanded;
    public int CurrentDoubleJumps { get; private set; }
    public int MaxDoubleJumps => maxDoubleJumps;
    public Rigidbody Body => rb;
    public bool IsGrounded => grounded;

    private Rigidbody rb;
    private bool grounded, doubleJumpUsed, jumpQueued, dashHeld;
    private float jumpAt, ignoreGroundUntil, lastGroundedAt = float.NegativeInfinity, turnInput, baseYaw, yawOffset;
    private static readonly Vector3 DefaultEggSpawnLocal = new Vector3(0f, .1f, -.6f);
    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        rb.constraints |= RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
        if (!status) status = GetComponent<SalmonStatus>();
        SetDoubleJumps(maxDoubleJumps);
        ResetFacing();
    }
    private void Update()
    {
        turnInput = (Input.GetKey(keyTurnRight) ? 1f : 0f) - (Input.GetKey(keyTurnLeft) ? 1f : 0f);
        dashHeld = Input.GetKey(keyDash);
        if (Input.GetKeyDown(keyJump) && !jumpQueued && (status == null || !status.IsLocked))
        { jumpQueued = true; jumpAt = Time.time + jumpInputDelay; }
    }
    private void FixedUpdate()
    {
        rb.AddForce(Physics.gravity * (gravityMultiplier - 1f), ForceMode.Acceleration);
        bool wasGrounded = grounded;
        if (Time.fixedTime >= ignoreGroundUntil) grounded = CheckGround();
        if (grounded) lastGroundedAt = Time.fixedTime;
        if (grounded && !wasGrounded) { doubleJumpUsed = false; OnLanded?.Invoke(); }

        if (status != null && status.IsLocked) { jumpQueued = false; return; }
        if (turnInput != 0f && (grounded || allowAirTurn))
        {
            // 기준 전방 대비 ±maxYawOffset 안으로만 회전 → 뒤로 돌거나 후진 불가
            yawOffset = Mathf.Clamp(yawOffset + turnInput * turnSpeed * Time.fixedDeltaTime, -maxYawOffset, maxYawOffset);
            rb.MoveRotation(Quaternion.Euler(0f, baseYaw + yawOffset, 0f));
        }
        if (jumpQueued && Time.time >= jumpAt) { jumpQueued = false; TryJump(); }

        Vector3 v = rb.linearVelocity;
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
        return Physics.SphereCast(origin + Vector3.up * .05f, groundCheckRadius, Vector3.down,
            out _, groundCheckDistance + .05f, groundMask, QueryTriggerInteraction.Ignore);
    }
    private void TryJump()
    {
        if (grounded || Time.fixedTime - lastGroundedAt <= coyoteTime)
        {
            SetVerticalSpeed(Mathf.Sqrt(2f * Mathf.Abs(Physics.gravity.y) * gravityMultiplier * jumpHeight));
            grounded = false; ignoreGroundUntil = Time.fixedTime + groundIgnoreTime; OnJumped?.Invoke();
        }
        else if (!doubleJumpUsed && CurrentDoubleJumps > 0)
        {
            doubleJumpUsed = true;
            SetVerticalSpeed(Mathf.Sqrt(2f * Mathf.Abs(Physics.gravity.y) * gravityMultiplier * jumpHeight * doubleJumpHeightRatio));
            SetDoubleJumps(CurrentDoubleJumps - 1); OnDoubleJumped?.Invoke(EggSpawnPosition);
        }
    }
    private Vector3 EggSpawnPosition => eggSpawnPoint ? eggSpawnPoint.position : transform.TransformPoint(DefaultEggSpawnLocal);
    public void ResetFacing() { baseYaw = transform.eulerAngles.y; yawOffset = 0f; }
    private void SetVerticalSpeed(float y) { Vector3 v = rb.linearVelocity; v.y = y; rb.linearVelocity = v; }
    public void SetDoubleJumps(int amount) { CurrentDoubleJumps = Mathf.Clamp(amount, 0, maxDoubleJumps); OnDoubleJumpCountChanged?.Invoke(CurrentDoubleJumps, maxDoubleJumps); }
}
