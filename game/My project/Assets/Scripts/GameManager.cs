using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.SceneManagement;

/// <summary>
/// 게임 상태와 종료 화면 (물웅덩이 기획서 v1.0 7·8장, 12.13 변경: 문구 없이 다시 시작 버튼만).
/// 승리 판정 때 결과 UI를 띄우고 HUD를 숨긴다. 별도의 패배 화면은 없다.
/// </summary>
public class GameManager : MonoBehaviour
{
    public enum GameState { Playing, Victory }

    [Tooltip("결과 UI 루트(다시 시작 버튼). 승리 판정 때 활성화")]
    [FormerlySerializedAs("victoryUI")]
    [SerializeField] private GameObject resultUI;
    [Tooltip("결과 UI가 뜰 때 숨길 HUD (더블점프 카운터 UI)")]
    [SerializeField] private GameObject hudRoot;

    public GameState State { get; private set; } = GameState.Playing;

    private void Awake() { if (resultUI) resultUI.SetActive(false); }

    public void ShowVictory()
    {
        if (State == GameState.Victory) return;
        State = GameState.Victory;
        if (hudRoot) hudRoot.SetActive(false);
        if (resultUI) resultUI.SetActive(true);
        Cursor.visible = true; Cursor.lockState = CursorLockMode.None;
    }

    public void Restart() { Time.timeScale = 1f; SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex); }
}
