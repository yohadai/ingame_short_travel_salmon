using System.Collections.Generic;
using UnityEngine;

/// 더블점프 시 연어알을 Rigidbody 오브젝트로 뿌린다. 중력으로 떨어져 바닥에 가라앉는다.
/// 오브젝트 풀을 쓰며, 상한(maxEggs)을 넘으면 가장 오래된 알을 재사용한다.
public class EggManager : MonoBehaviour
{
    [SerializeField] private SalmonController salmon;
    [Tooltip("맵에 동시에 존재할 수 있는 알 오브젝트 수(성능 상한). 넘으면 가장 오래된 알을 재사용")]
    [SerializeField] private int maxEggs = 200;
    [SerializeField] private float spawnRadius = .4f, eggSize = .1f, scatterSpeedMin = 2f, scatterSpeedMax = 4f;
    [Header("Physics")]
    [SerializeField] private float eggMass = .05f, angularDamping = 2f, despawnY = -50f;
    [SerializeField] private PhysicsMaterial eggPhysicsMaterial;
    [Tooltip("비워두면 렌더 파이프라인 기본 머티리얼 + 알마다 랜덤 주황색")]
    [SerializeField] private Material eggMaterial;

    private readonly Queue<Rigidbody> active = new Queue<Rigidbody>();
    private readonly Stack<Rigidbody> pool = new Stack<Rigidbody>();
    private Collider[] salmonColliders;
    private MaterialPropertyBlock block;
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor"), ColorId = Shader.PropertyToID("_Color");

    private void OnEnable() { if (!salmon) salmon = FindFirstObjectByType<SalmonController>(); if (salmon) salmon.OnDoubleJumped += SpawnEggs; }
    private void OnDisable() { if (salmon) salmon.OnDoubleJumped -= SpawnEggs; }
    private void Awake()
    {
        block = new MaterialPropertyBlock();
        if (!eggPhysicsMaterial)
            eggPhysicsMaterial = new PhysicsMaterial("Egg") { bounciness = 0f, dynamicFriction = .8f, staticFriction = .9f, bounceCombine = PhysicsMaterialCombine.Minimum, frictionCombine = PhysicsMaterialCombine.Maximum };
    }
    private void FixedUpdate()
    {
        // 맵 밖으로 떨어진 알 정리
        int n = active.Count;
        for (int i = 0; i < n; i++)
        {
            Rigidbody egg = active.Dequeue();
            if (egg.position.y < despawnY) Release(egg); else active.Enqueue(egg);
        }
    }
    private void SpawnEggs(Vector3 position, int count)
    {
        for (int i = 0; i < count; i++)
        {
            Rigidbody egg = active.Count >= maxEggs ? active.Dequeue() : Get();
            Vector3 p = position + Random.insideUnitSphere * spawnRadius; Quaternion q = Random.rotation;
            egg.transform.SetPositionAndRotation(p, q); egg.position = p; egg.rotation = q; // 재사용 시 보간 튐 방지
            egg.gameObject.SetActive(true);
            egg.linearVelocity = Random.onUnitSphere * Random.Range(scatterSpeedMin, scatterSpeedMax);
            egg.angularVelocity = Vector3.zero;
            egg.WakeUp();
            active.Enqueue(egg);
        }
    }
    private Rigidbody Get()
    {
        if (pool.Count > 0) return pool.Pop();
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        go.name = "Egg"; go.SetActive(false);
        go.layer = LayerMask.NameToLayer("Ignore Raycast"); // 적 시야 Raycast 를 가리지 않도록
        go.transform.SetParent(transform, false);
        go.transform.localScale = Vector3.one * eggSize;
        var col = go.GetComponent<SphereCollider>(); col.sharedMaterial = eggPhysicsMaterial;
        // 연어와는 충돌하지 않음 (알에 걸려 막히거나 밀리지 않게)
        if (salmonColliders == null && salmon) salmonColliders = salmon.GetComponentsInChildren<Collider>(true);
        if (salmonColliders != null) foreach (Collider c in salmonColliders) if (c) Physics.IgnoreCollision(col, c);
        var r = go.GetComponent<MeshRenderer>();
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        if (eggMaterial) r.sharedMaterial = eggMaterial;
        else { Color color = new Color(1f, Random.Range(.35f, .65f), .25f); block.SetColor(BaseColorId, color); block.SetColor(ColorId, color); r.SetPropertyBlock(block); }
        var rb = go.AddComponent<Rigidbody>();
        rb.mass = eggMass; rb.angularDamping = angularDamping;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative; // 작은 알이 바닥을 뚫지 않게
        return rb;
    }
    private void Release(Rigidbody egg) { egg.linearVelocity = Vector3.zero; egg.gameObject.SetActive(false); pool.Push(egg); }
    public void Clear() { while (active.Count > 0) Release(active.Dequeue()); }
}
