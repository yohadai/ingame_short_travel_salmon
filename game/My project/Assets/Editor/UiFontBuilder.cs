using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// [Salmon > Apply UI Font] : 게임 UI 글자 폰트를 아트팀 폰트(배민 주아체, 12.28 회의)로 바꾼다.
///   · Title.unity : 제목·버튼·방법 보기 글자 전부 + TitleMenu 폰트 칸
///   · Main.unity  : 결과 화면(성공/실패 문구, 다시 시작·끄기·타이틀 버튼) + 알 게이지 숫자(EggGaugeUI 폰트 칸)
/// Build Title Scene, Place Goal Pool In Main도 이 폰트로 만든다(Load). 폰트 파일이 없으면 Unity 기본 폰트.
/// 폰트를 바꾸려면 FontPath의 파일을 바꾸고 이 메뉴를 다시 실행.
/// batchmode: ... -executeMethod UiFontBuilder.Apply
/// </summary>
public static class UiFontBuilder
{
    public const string FontPath = "Assets/Fonts/BMJUA.ttf";
    private static readonly string[] ScenePaths = { "Assets/Scenes/Title.unity", "Assets/Scenes/Main.unity" };

    /// 게임 UI 폰트. 파일이 없으면 Unity 기본 폰트
    public static Font Load()
    {
        var font = AssetDatabase.LoadAssetAtPath<Font>(FontPath);
        return font ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
    }

    [MenuItem("Salmon/Apply UI Font")]
    public static void ApplyMenu()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Apply();
    }

    public static void Apply()
    {
        var font = AssetDatabase.LoadAssetAtPath<Font>(FontPath);
        if (!font) { Debug.LogError($"[UiFont] 폰트가 없습니다: {FontPath}"); return; }
        foreach (var path in ScenePaths)
        {
            var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            int count = 0;
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var text in root.GetComponentsInChildren<Text>(true)) { Undo.RecordObject(text, "UI Font"); text.font = font; EditorUtility.SetDirty(text); count++; }
                foreach (var menu in root.GetComponentsInChildren<TitleMenu>(true)) SetFont(menu, "uiFont", font);
                foreach (var gauge in root.GetComponentsInChildren<EggGaugeUI>(true)) SetFont(gauge, "font", font);
            }
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[UiFont] {path}: 글자 {count}개에 {font.name} 적용");
        }
    }

    private static void SetFont(Object target, string field, Font font)
    {
        var so = new SerializedObject(target);
        var prop = so.FindProperty(field);
        if (prop == null) { Debug.LogWarning($"[UiFont] {target.GetType().Name}.{field} 칸이 없습니다"); return; }
        prop.objectReferenceValue = font;
        so.ApplyModifiedPropertiesWithoutUndo();
    }
}
