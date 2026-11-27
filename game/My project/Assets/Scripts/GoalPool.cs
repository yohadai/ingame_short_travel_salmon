using System.Collections;
using UnityEngine;

public class GoalPool : MonoBehaviour
{
    [SerializeField] private Transform spawnPoint;
    [SerializeField] private float enterMoveTime = .6f, spawnSequenceTime = 3f, victoryUIDelay = .5f;
    [SerializeField] private int burstEggCount = 150;
    [SerializeField] private ParticleSystem eggBurst;
    [SerializeField] private GameManager gameManager;
    [Tooltip("클리어에 필요한 최소 알 수. 현재는 게이지 기준선 표시에만 사용(판정은 미구현)")]
    [SerializeField] private int requiredEggs = 250;
    public int RequiredEggs => requiredEggs;
    private bool triggered;
    private void OnTriggerEnter(Collider other)
    {
        if (triggered || !other.CompareTag("Player")) return;
        SalmonStatus status = other.GetComponentInParent<SalmonStatus>();
        if (!status || status.State != SalmonStatus.SalmonState.Active || (gameManager && gameManager.State != GameManager.GameState.Playing)) return;
        triggered = true; status.Win(); StartCoroutine(Sequence(status));
    }
    private IEnumerator Sequence(SalmonStatus status)
    {
        Rigidbody body = status.GetComponent<Rigidbody>(); Vector3 from = status.transform.position;
        Vector3 to = spawnPoint ? spawnPoint.position : transform.position;
        float elapsed = 0f;
        while (elapsed < enterMoveTime) { elapsed += Time.deltaTime; status.transform.position = Vector3.Lerp(from, to, Mathf.Clamp01(elapsed / enterMoveTime)); yield return null; }
        if (body) body.position = to;
        Animator animator = status.GetComponent<Animator>(); if (animator) animator.SetTrigger("Spawn");
        if (eggBurst) eggBurst.Emit(burstEggCount);
        yield return new WaitForSeconds(spawnSequenceTime);
        yield return new WaitForSeconds(victoryUIDelay);
        if (gameManager) gameManager.ShowVictory();
    }
}
