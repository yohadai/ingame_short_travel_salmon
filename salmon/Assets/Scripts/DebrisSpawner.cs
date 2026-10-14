using UnityEngine;

// Drops crates and logs into the river so the current carries them into the salmon.
public class DebrisSpawner : MonoBehaviour
{
    public float halfWidth = 3f;
    public float interval = 4f;

    float nextTime;
    Material wood;

    void Start()
    {
        wood = Art.Opaque(Color.white, "wood", Vector2.one);
        nextTime = Time.time + 1f;
    }

    void Update()
    {
        if (Time.time < nextTime) return;
        nextTime = Time.time + Random.Range(interval * 0.7f, interval * 1.3f);
        Spawn();
    }

    void Spawn()
    {
        var pos = transform.position + new Vector3(Random.Range(-halfWidth, halfWidth), 0f, 0f);
        GameObject go;
        if (Random.value < 0.5f)
        {
            go = Art.Prim(PrimitiveType.Cube, "Crate", null, pos, Vector3.one * 0.9f, wood, true,
                new Vector3(0f, Random.Range(0f, 90f), 0f));
        }
        else
        {
            go = Art.Prim(PrimitiveType.Capsule, "Log", null, pos, new Vector3(0.45f, 1.4f, 0.45f), wood, true,
                new Vector3(0f, Random.Range(-30f, 30f), 90f));
        }
        var rb = go.AddComponent<Rigidbody>();
        rb.mass = 2f;
        rb.sleepThreshold = 0f;
        go.AddComponent<Debris>();
    }
}

public class Debris : MonoBehaviour
{
    float bornAt;

    void Start() => bornAt = Time.time;

    void Update()
    {
        if (transform.position.y < -10f || transform.position.z < -6f || Time.time - bornAt > 45f) Destroy(gameObject);
    }
}
