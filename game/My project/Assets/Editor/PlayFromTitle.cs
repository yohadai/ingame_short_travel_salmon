using UnityEditor;
using UnityEditor.SceneManagement;

/// <summary>
/// 에디터에서 Play를 누르면 어떤 씬을 열어 두었든 타이틀(Title.unity)부터 시작한다 (12.30 요청).
/// 빌드는 Build Settings 0번이 Title이라 원래 타이틀부터 시작한다.
/// [Salmon > Play From Title] 로 켜고 끈다(기본 켜짐, 이 PC에만 저장). 끄면 열린 씬에서 바로 시작(게임 씬 테스트용)
/// </summary>
[InitializeOnLoad]
public static class PlayFromTitle
{
    private const string TitlePath = "Assets/Scenes/Title.unity";
    private const string PrefKey = "Salmon.PlayFromTitle";
    private const string Menu = "Salmon/Play From Title";

    static PlayFromTitle() => EditorApplication.delayCall += Apply;

    private static bool Enabled { get => EditorPrefs.GetBool(PrefKey, true); set => EditorPrefs.SetBool(PrefKey, value); }

    [MenuItem(Menu)]
    private static void Toggle() { Enabled = !Enabled; Apply(); }

    [MenuItem(Menu, true)]
    private static bool ToggleValidate() { UnityEditor.Menu.SetChecked(Menu, Enabled); return true; }

    private static void Apply() => EditorSceneManager.playModeStartScene = Enabled ? AssetDatabase.LoadAssetAtPath<SceneAsset>(TitlePath) : null;

}
