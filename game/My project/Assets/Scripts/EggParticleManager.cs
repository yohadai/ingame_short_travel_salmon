using System.Collections.Generic;
using UnityEngine;

public class EggParticleManager : MonoBehaviour
{
    [SerializeField] private ParticleSystem eggParticleSystem;
    [SerializeField] private SalmonController salmon;
    [SerializeField] private int eggsPerDoubleJump = 5, maxEggs = 200;
    [SerializeField] private float spawnRadius = .4f, eggSize = .1f, scatterSpeedMin = 2f, scatterSpeedMax = 4f;
    private ParticleSystem.Particle[] particles;
    private void OnEnable() { if (!salmon) salmon = FindFirstObjectByType<SalmonController>(); if (salmon) salmon.OnDoubleJumped += SpawnEggs; }
    private void OnDisable() { if (salmon) salmon.OnDoubleJumped -= SpawnEggs; }
    private void Start() { if (eggParticleSystem) particles = new ParticleSystem.Particle[eggParticleSystem.main.maxParticles]; }
    private void SpawnEggs(Vector3 position)
    {
        if (!eggParticleSystem) return;
        for (int i = 0; i < eggsPerDoubleJump; i++)
        {
            var emit = new ParticleSystem.EmitParams { position = position + Random.insideUnitSphere * spawnRadius, velocity = Random.onUnitSphere * Random.Range(scatterSpeedMin, scatterSpeedMax), startSize = eggSize, startLifetime = 9999f, startColor = new Color(1f, Random.Range(.35f, .65f), .25f) };
            eggParticleSystem.Emit(emit, 1);
        }
        Trim();
    }
    private void Trim()
    {
        int count = eggParticleSystem.particleCount;
        if (count <= maxEggs) return;
        if (particles == null || particles.Length < count) particles = new ParticleSystem.Particle[Mathf.Max(count, maxEggs)];
        count = eggParticleSystem.GetParticles(particles);
        System.Array.Sort(particles, 0, count, Comparer<ParticleSystem.Particle>.Create((a,b) => a.remainingLifetime.CompareTo(b.remainingLifetime)));
        int remove = count - maxEggs;
        for (int i = 0; i < remove; i++) particles[i].remainingLifetime = 0f;
        eggParticleSystem.SetParticles(particles, count);
    }
    public void Clear() { if (eggParticleSystem) eggParticleSystem.Clear(); }
}
