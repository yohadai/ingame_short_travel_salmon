using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 게임 상태와 종료 화면 (물웅덩이 기획서 v1.0 7·8장).
/// 승리 판정 때 결과 UI(상단 문구 + 버튼 3개)를 띄우고 HUD를 숨긴다. 별도의 패배 화면은 없다.
/// </summary>
public class GameManager : MonoBehaviour
{
    public enum GameState { Playing, Victory }

    [Tooltip("결과 UI 루트. 승리 판정 때 활성화")]
    [FormerlySerializedAs("victoryUI")]
    [SerializeField] private GameObject resultUI;
    [Tooltip("상단 문구")]
    [SerializeField] private Text messageText;
    [Tooltip("성공 문구 색(밝은 색) / 실패 문구 색(흐린 색)")]
    [SerializeField] private Color successColor = new Color(1f, .95f, .8f), failColor = new Color(.6f, .6f, .6f);
    [Tooltip("결과 UI가 뜰 때 숨길 HUD (더블점프 카운터 UI)")]
    [SerializeField] private GameObject hudRoot;
    [Tooltip("메인화면 버튼(기획서의 바탕화면 버튼)으로 이동할 타이틀 씬 이름. Build Settings에 없으면 이 버튼을 비활성화한다")]
    [SerializeField] private string titleSceneName = "Title";
    [SerializeField] private Button titleButton;

    public GameState State { get; private set; } = GameState.Playing;
    private bool HasTitleScene => !string.IsNullOrEmpty(titleSceneName) && Application.CanStreamedLevelBeLoaded(titleSceneName);

    private void Awake() { if (resultUI) resultUI.SetActive(false); }

    /// 상태를 Victory로 바꾸고 문구를 넣어 결과 UI를 띄운다. HUD를 숨기고 커서를 보이게 한다
    public void ShowVictory(bool success, string message)
    {
        if (State == GameState.Victory) return;
        State = GameState.Victory;
        if (messageText) { messageText.text = message; messageText.color = success ? successColor : failColor; }
        if (hudRoot) hudRoot.SetActive(false);
        if (titleButton) titleButton.interactable = HasTitleScene;
        if (resultUI) resultUI.SetActive(true);
        Cursor.visible = true; Cursor.lockState = CursorLockMode.None;
    }

    public void Restart() { Time.timeScale = 1f; SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex); }

    public void QuitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    public void GoToTitle()
    {
        if (!HasTitleScene) { Debug.LogWarning($"[GameManager] 타이틀 씬 '{titleSceneName}'이 Build Settings에 없습니다."); return; }
        Time.timeScale = 1f; SceneManager.LoadScene(titleSceneName);
    }
}
