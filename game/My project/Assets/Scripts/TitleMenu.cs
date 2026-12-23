using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 타이틀 화면 (12.17 회의: 게임 시작 / 방법 보기 / 나가기. 12.23 시안 A, 제목 "연어게임").
/// 화면 구성은 TitleBuilder(Salmon > Build Title Scene)가 만든다.
/// 아트팀 폰트, 기획팀 간판·배경 이미지는 아래 칸에 넣기만 하면 바뀐다(씬을 다시 만들 필요 없음).
/// </summary>
public class TitleMenu : MonoBehaviour
{
    [Tooltip("게임 시작으로 불러올 씬 (Build Settings에 있어야 함)")]
    [SerializeField] private string gameSceneName = "Main";

    [Header("나중에 받을 것 (비어 있으면 지금 모습 그대로)")]
    [Tooltip("아트팀 폰트. 넣으면 타이틀 화면의 모든 글자에 적용")]
    [SerializeField] private Font uiFont;
    [Tooltip("기획팀 간판 이미지. 넣으면 제목 글자 대신 이 이미지를 보여 준다")]
    [SerializeField] private Sprite titleImage;
    [Tooltip("배경 이미지. 넣으면 3D 배경 대신 화면 가득 이 그림을 보여 준다")]
    [SerializeField] private Texture backgroundImage;

    [Header("참조 (TitleBuilder가 연결)")]
    [SerializeField] private Text titleText;
    [SerializeField] private Image titleImageSlot;
    [SerializeField] private RawImage backgroundSlot;
    [SerializeField] private GameObject howToPanel;
    [SerializeField] private Button startButton, howToButton, howToCloseButton;

    private void Awake()
    {
        Time.timeScale = 1f;
        Cursor.visible = true; Cursor.lockState = CursorLockMode.None;
        if (howToPanel) howToPanel.SetActive(false);
        if (uiFont) foreach (var t in GetComponentsInChildren<Text>(true)) t.font = uiFont;
        if (titleImageSlot)
        {
            titleImageSlot.sprite = titleImage;
            titleImageSlot.preserveAspect = true;
            titleImageSlot.gameObject.SetActive(titleImage);
        }
        if (titleText) titleText.gameObject.SetActive(!titleImage);
        if (backgroundSlot)
        {
            backgroundSlot.texture = backgroundImage;
            backgroundSlot.gameObject.SetActive(backgroundImage);
        }
    }

    private void Start() => Select(startButton);

    private void Update()
    {
        if (howToPanel && howToPanel.activeSelf && Input.GetKeyDown(KeyCode.Escape)) HideHowTo();
    }

    public void StartGame() => SceneManager.LoadScene(gameSceneName);

    public void ShowHowTo()
    {
        if (!howToPanel) return;
        howToPanel.SetActive(true);
        Select(howToCloseButton);
    }

    public void HideHowTo()
    {
        if (!howToPanel) return;
        howToPanel.SetActive(false);
        Select(howToButton);
    }

    public void Quit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    /// 키보드(방향키·Enter)로도 고를 수 있게 버튼 하나를 선택해 둔다
    private static void Select(Button button)
    {
        if (button && EventSystem.current) EventSystem.current.SetSelectedGameObject(button.gameObject);
    }
}
