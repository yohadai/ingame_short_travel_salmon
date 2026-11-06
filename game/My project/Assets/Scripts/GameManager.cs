using UnityEngine;
using UnityEngine.SceneManagement;

public class GameManager : MonoBehaviour
{
    public enum GameState { Playing, Victory }
    [SerializeField] private SalmonStatus salmon;
    [SerializeField] private GameObject victoryUI;
    public GameState State { get; private set; } = GameState.Playing;
    private void Awake() { if (victoryUI) victoryUI.SetActive(false); }
    public void ShowVictory() { if (State == GameState.Victory) return; State = GameState.Victory; if (victoryUI) victoryUI.SetActive(true); }
    public void Restart() { Time.timeScale = 1f; SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex); }
}
