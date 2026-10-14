using System;
using UnityEngine;

// The bear guarding the top waterfall. It shadows the salmon sideways, raises its paws
// (the telegraph), then swats anything in front of the lip back down the river.
[RequireComponent(typeof(Rigidbody))]
public class BearAI : MonoBehaviour
{
    public SalmonController salmon;
    public Transform armL, armR, head, body;
    public float centerX;
    public float halfRange = 3f;
    public float moveSpeed = 1.6f;
    public float aggroRange = 14f;

    public event Action Hit;

    enum State { Idle, Windup, Swipe, Recover, Laugh }
    State state;
    float stateTime, stateDuration;
    bool swatted;
    Rigidbody rb;
    Vector3 bodyBaseScale;

    public bool IsWindingUp => state == State.Windup;

    void Start()
    {
        rb = GetComponent<Rigidbody>();
        rb.isKinematic = true;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        bodyBaseScale = body.localScale;
        Enter(State.Idle);
    }

    void Enter(State s)
    {
        state = s;
        stateTime = 0f;
        swatted = false;
        stateDuration = s switch
        {
            State.Idle => UnityEngine.Random.Range(0.9f, 2.0f),
            State.Windup => 0.6f,
            State.Swipe => 0.22f,
            State.Recover => 0.7f,
            _ => 1.8f,
        };
    }

    public void Laugh()
    {
        if (state == State.Idle || state == State.Recover) Enter(State.Laugh);
    }

    void Update()
    {
        stateTime += Time.deltaTime;
        bool done = stateTime >= stateDuration;
        float dist = salmon ? Vector3.Distance(salmon.transform.position, transform.position) : float.MaxValue;

        Vector3 armPose;
        float armSpeed = 8f;
        body.localScale = bodyBaseScale;
        head.localRotation = Quaternion.identity;

        switch (state)
        {
            case State.Idle:
                armPose = new Vector3(0f, 0f, 12f);
                if (done && dist < aggroRange) Enter(State.Windup);
                else if (done) Enter(State.Idle);
                break;
            case State.Windup:
                armPose = new Vector3(Mathf.Sin(stateTime * 50f) * 6f, 0f, 150f);
                if (done) Enter(State.Swipe);
                break;
            case State.Swipe:
                armPose = new Vector3(-60f, 0f, 15f);
                armSpeed = 30f;
                if (!swatted && stateTime > stateDuration * 0.4f)
                {
                    swatted = true;
                    TrySwat();
                }
                if (done) Enter(State.Recover);
                break;
            case State.Recover:
                armPose = new Vector3(-30f, 0f, 20f);
                if (done) Enter(State.Idle);
                break;
            default: // Laugh
                armPose = new Vector3(-20f + Mathf.Sin(stateTime * 25f) * 25f, 0f, 60f);
                float bounce = Mathf.Abs(Mathf.Sin(stateTime * 18f)) * 0.08f;
                body.localScale = bodyBaseScale + new Vector3(bounce, -bounce, bounce);
                head.localRotation = Quaternion.Euler(-15f + Mathf.Sin(stateTime * 18f) * 10f, 0f, 0f);
                if (done) Enter(State.Idle);
                break;
        }

        float k = 1f - Mathf.Exp(-armSpeed * Time.deltaTime);
        armL.localRotation = Quaternion.Slerp(armL.localRotation, Quaternion.Euler(armPose.x, armPose.y, -armPose.z), k);
        armR.localRotation = Quaternion.Slerp(armR.localRotation, Quaternion.Euler(armPose.x, armPose.y, armPose.z), k);
    }

    void FixedUpdate()
    {
        if (salmon == null || state == State.Swipe || state == State.Windup) return;
        // Only shadow the fish while it is still below the lip; once it's up, it has to get past.
        if (salmon.transform.position.z > transform.position.z - 3.5f) return;
        float targetX = Mathf.Clamp(salmon.transform.position.x, centerX - halfRange, centerX + halfRange);
        var p = rb.position;
        p.x = Mathf.MoveTowards(p.x, targetX, moveSpeed * Time.fixedDeltaTime);
        rb.MovePosition(p);
    }

    void TrySwat()
    {
        // Reaches forward over the waterfall lip.
        var center = transform.position + transform.forward * 2.4f + Vector3.up * 1.4f;
        foreach (var c in Physics.OverlapBox(center, new Vector3(2.2f, 1.8f, 1.7f), transform.rotation))
        {
            if (c.attachedRigidbody != null && c.attachedRigidbody.TryGetComponent(out SalmonController s))
            {
                s.KnockBack();
                Hit?.Invoke();
                return;
            }
        }
    }
}
