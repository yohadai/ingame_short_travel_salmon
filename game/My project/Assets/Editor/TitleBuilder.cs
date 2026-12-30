using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Events;
using UnityEngine.Rendering;
using UnityEngine.UI;

/// <summary>
/// [Salmon > Build Title Scene] : Assets/Scenes/Title.unity 생성 (12.17 회의 C, 12.23 시안 A, 제목 "연어게임").
///   배경    : 실제 맵(강바닥 메쉬) + 물웅덩이 모델 + 연어 모델. 물웅덩이 앞 강바닥에서 상류(+Z)를 바라본다.
///             Main.unity의 지형·물웅덩이 위치를 그대로 읽어 오므로 Build Map / Update Goal Pool 뒤에 다시 실행하면 맞춰진다
///   Canvas  : 제목(연어게임) + 버튼 3개(게임 시작 / 방법 보기 / 나가기) 세로 가운데, 방법 보기 패널.
///             TitleMenu가 버튼 동작과, 나중에 받을 폰트·간판 이미지·배경 이미지 칸을 맡는다
///   Build Settings : Title 0번, Main 1번 (결과 화면의 타이틀 버튼이 자동으로 켜진다)
/// 다시 실행하면 Title.unity를 새로 만든다.
/// </summary>
public static class TitleBuilder
{
    private const string TitlePath = "Assets/Scenes/Title.unity";
    private const string MainPath = "Assets/Scenes/Main.unity";
    private const string PoolPrefabPath = "Assets/Prefabs/GoalPool.prefab";
    private const string SalmonPrefabPath = "Assets/Prefabs/Salmon.prefab";
    private const string TitleWord = "연어게임";

    // 시안 A 색
    private static readonly Color Orange = Hex("F06A3C"), Dark = Hex("3B2416"), Darker = Hex("1E120A"), Cream = Hex("FFF6E6"),
                                  Accent = Hex("B5441C"), Brown = Hex("6B4F35"), Dim = new Color(30 / 255f, 18 / 255f, 10 / 255f, .62f);

    private static Font font;
    private static Sprite rounded;

    [MenuItem("Salmon/Build Title Scene")]
    public static void BuildMenu()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Build();
    }

    /// batchmode: ... -executeMethod TitleBuilder.Build
    public static void Build()
    {
        font = UiFontBuilder.Load(); // 배민 주아체 (12.28 회의). 가운뎃점(·) 글리프가 비어 있고 굵게는 가짜 굵게라 작은 글씨에서 뭉개지므로 쓰지 않는다
        rounded = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");

        // Main.unity에서 지형·물웅덩이·조명 값을 읽는다
        var main = EditorSceneManager.OpenScene(MainPath, OpenSceneMode.Single);
        var terrain = GameObject.Find("World/Terrain");
        var poolGo = GameObject.Find("GoalPool");
        var mainLight = Object.FindFirstObjectByType<Light>();
        if (!terrain || !poolGo) { Debug.LogError("[Title] Main.unity에 World/Terrain 또는 GoalPool이 없습니다. Build Map, Place Goal Pool 먼저 실행"); return; }
        Mesh riverMesh = terrain.GetComponent<MeshFilter>().sharedMesh;
        Material riverMat = terrain.GetComponent<MeshRenderer>().sharedMaterial;
        Vector3 poolPos = poolGo.transform.position; Quaternion poolRot = poolGo.transform.rotation;
        Quaternion lightRot = mainLight ? mainLight.transform.rotation : Quaternion.Euler(50f, -30f, 0f);
        Color lightColor = mainLight ? mainLight.color : Color.white; float lightIntensity = mainLight ? mainLight.intensity : 1f;

        var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        var light = Object.FindFirstObjectByType<Light>();
        if (light) { light.transform.rotation = lightRot; light.color = lightColor; light.intensity = lightIntensity; }

        Camera cam = BuildBackdrop(riverMesh, riverMat, poolPos, poolRot);
        BuildCanvas();
        new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));

        EditorSceneManager.SaveScene(scene, TitlePath);
        SetBuildOrder();
        Debug.Log($"[Title] 타이틀 씬 생성: {TitlePath}, 카메라 {cam.transform.position}");
    }

    // ───────── 배경 (3D) ─────────

    /// 물웅덩이 앞 강바닥에서 상류를 바라보는 카메라 + 지형·물웅덩이·연어 모델(보기 전용, 콜라이더·스크립트 없음)
    private static Camera BuildBackdrop(Mesh riverMesh, Material riverMat, Vector3 poolPos, Quaternion poolRot)
    {
        var root = new GameObject("Backdrop").transform;

        var river = new GameObject("Riverbed", typeof(MeshFilter), typeof(MeshRenderer));
        river.transform.SetParent(root, false);
        river.GetComponent<MeshFilter>().sharedMesh = riverMesh;
        river.GetComponent<MeshRenderer>().sharedMaterial = riverMat;

        var poolPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PoolPrefabPath);
        var poolModel = poolPrefab ? poolPrefab.transform.Find("Model") : null;
        if (poolModel)
        {
            var copy = Object.Instantiate(poolModel.gameObject, root);
            copy.name = "GoalPoolModel";
            copy.transform.SetPositionAndRotation(poolPos + poolRot * poolModel.localPosition, poolRot * poolModel.localRotation);
            copy.transform.localScale = poolModel.localScale;
            foreach (var c in copy.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
        }

        // 카메라: 물웅덩이 34 m 앞 강 중심선, 지면 위 2.6 m에서 웅덩이를 바라본다
        float camZ = poolPos.z - 34f, camX = RiverPath.CenterX(camZ);
        Vector3 camPos = new Vector3(camX, SalmonMapBuilder.GroundHeight(camX, camZ) + 2.6f, camZ);
        var cam = Camera.main;
        cam.transform.position = camPos;
        cam.transform.LookAt(poolPos + Vector3.up * 2.2f);
        cam.fieldOfView = 60f;

        // 연어: 화면 왼쪽 아래(카메라 앞 6 m)에서 옆모습으로 오른쪽 위(웅덩이 쪽)를 향해 뛰어오르는 모습
        var salmonPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(SalmonPrefabPath);
        var salmonModel = salmonPrefab ? salmonPrefab.transform.Find("SalmonModel") : null;
        if (salmonModel)
        {
            var holder = new GameObject("Salmon").transform;
            holder.SetParent(root, false);
            Vector3 flatFwd = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized;
            Vector3 flatRight = Vector3.Cross(Vector3.up, flatFwd);
            holder.position = cam.ViewportToWorldPoint(new Vector3(.24f, .2f, 6f));
            Vector3 heading = (flatRight * Mathf.Cos(30f * Mathf.Deg2Rad) + flatFwd * Mathf.Sin(30f * Mathf.Deg2Rad)).normalized;
            holder.rotation = Quaternion.LookRotation(heading) * Quaternion.Euler(-16f, 0f, 0f);
            var model = Object.Instantiate(salmonModel.gameObject, holder);
            model.name = "SalmonModel";
            model.transform.localPosition = salmonModel.localPosition; model.transform.localRotation = salmonModel.localRotation; model.transform.localScale = salmonModel.localScale;
            foreach (var c in model.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
            foreach (var a in model.GetComponentsInChildren<Animator>()) Object.DestroyImmediate(a);
        }
        return cam;
    }

    // ───────── 화면 UI ─────────

    private static void BuildCanvas()
    {
        var root = new GameObject("TitleCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        root.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1280f, 720f); scaler.matchWidthOrHeight = .5f;
        var menu = root.AddComponent<TitleMenu>();
        Transform t = root.transform;

        // 배경 이미지 칸(기획팀 이미지가 오면 TitleMenu에 넣는다. 비어 있으면 꺼짐 → 3D 배경)
        var bg = new GameObject("BackgroundImage", typeof(RectTransform), typeof(RawImage));
        bg.transform.SetParent(t, false); Stretch((RectTransform)bg.transform, 0f);
        bg.GetComponent<RawImage>().raycastTarget = false;

        // 제목 (시안 A: 주황 글자 + 진한 갈색 테두리·아래 그림자)
        var title = NewText("Title", t, TitleWord, 150, Orange, TextAnchor.MiddleCenter);
        title.fontStyle = FontStyle.Bold;
        Place((RectTransform)title.transform, new Vector2(.5f, 1f), new Vector2(0f, -56f), new Vector2(1100f, 200f));
        title.gameObject.AddComponent<Outline>().effectColor = Dark; title.GetComponent<Outline>().effectDistance = new Vector2(6f, 6f);
        var o2 = title.gameObject.AddComponent<Outline>(); o2.effectColor = Dark; o2.effectDistance = new Vector2(8f, 0f);
        var sh = title.gameObject.AddComponent<Shadow>(); sh.effectColor = Dark; sh.effectDistance = new Vector2(0f, -10f);
        var titleImg = new GameObject("TitleImage", typeof(RectTransform), typeof(Image));
        titleImg.transform.SetParent(t, false);
        Place((RectTransform)titleImg.transform, new Vector2(.5f, 1f), new Vector2(0f, -56f), new Vector2(1100f, 200f));
        titleImg.GetComponent<Image>().raycastTarget = false;

        // 버튼 3개 세로 (게임 시작이 조금 더 크고 주황)
        var nav = new GameObject("Menu", typeof(RectTransform), typeof(VerticalLayoutGroup));
        nav.transform.SetParent(t, false);
        Place((RectTransform)nav.transform, new Vector2(.5f, 1f), new Vector2(0f, -286f), new Vector2(340f, 236f));
        var layout = nav.GetComponent<VerticalLayoutGroup>();
        layout.spacing = 18f; layout.childAlignment = TextAnchor.UpperCenter;
        layout.childControlWidth = layout.childControlHeight = true; layout.childForceExpandWidth = true; layout.childForceExpandHeight = false;
        var start = NewButton("StartButton", nav.transform, "게임 시작", 34, Orange, menu.StartGame, 72f);
        var howTo = NewButton("HowToButton", nav.transform, "방법 보기", 30, Cream, menu.ShowHowTo, 64f);
        NewButton("QuitButton", nav.transform, "나가기", 30, Cream, menu.Quit, 64f);

        var panel = BuildHowTo(t, menu, out Button close);

        var so = new SerializedObject(menu);
        so.FindProperty("titleText").objectReferenceValue = title;
        so.FindProperty("titleImageSlot").objectReferenceValue = titleImg.GetComponent<Image>();
        so.FindProperty("backgroundSlot").objectReferenceValue = bg.GetComponent<RawImage>();
        so.FindProperty("howToPanel").objectReferenceValue = panel;
        so.FindProperty("startButton").objectReferenceValue = start;
        so.FindProperty("howToButton").objectReferenceValue = howTo;
        so.FindProperty("howToCloseButton").objectReferenceValue = close;
        so.ApplyModifiedPropertiesWithoutUndo();
        titleImg.SetActive(false); bg.SetActive(false); panel.SetActive(false);
    }

    /// 방법 보기 패널: 화면을 어둡게 덮고 가운데에 조작·목표 (시안의 방법 보기 패널)
    private static GameObject BuildHowTo(Transform parent, TitleMenu menu, out Button close)
    {
        var dim = new GameObject("HowToPanel", typeof(RectTransform), typeof(Image));
        dim.transform.SetParent(parent, false); Stretch((RectTransform)dim.transform, 0f);
        dim.GetComponent<Image>().color = Dim;   // 뒤 버튼이 눌리지 않게 막는다

        var box = Frame("Panel", dim.transform, Cream, 6f, 0f);
        Place((RectTransform)box.transform, new Vector2(.5f, .5f), new Vector2(0f, 0f), new Vector2(900f, 540f));
        ((RectTransform)box.transform).pivot = new Vector2(.5f, .5f);
        Transform p = box.transform;

        var heading = NewText("Title", p, "방법 보기", 48, Dark, TextAnchor.UpperLeft); heading.fontStyle = FontStyle.Bold;
        TopLeft(heading, 48f, 36f, 500f, 64f);

        // 조작
        TopLeft(NewText("ControlsHeading", p, "조작", 30, Accent, TextAnchor.UpperLeft), 48f, 124f, 380f, 40f);
        Key(p, "D", 48f, 176f); Key(p, "F", 108f, 176f);
        TopLeft(NewText("TurnText", p, "머리를 왼쪽 / 오른쪽으로", 20, Dark, TextAnchor.MiddleLeft), 172f, 176f, 260f, 48f);
        Key(p, "J", 48f, 248f);
        TopLeft(NewText("JumpText", p, $"점프 / 공중에서 한 번 더\n<size=16><color=#{ColorUtility.ToHtmlStringRGB(Brown)}>더블점프는 알 50개를 써요</color></size>", 20, Dark, TextAnchor.MiddleLeft), 112f, 244f, 320f, 56f);
        Key(p, "K", 48f, 324f);
        TopLeft(NewText("DashText", p, "누르고 있으면 대시", 20, Dark, TextAnchor.MiddleLeft), 112f, 324f, 320f, 48f);

        // 목표 (수치: 연어 알 500개, 더블점프 1회 50개 = 최대 10회, 성공 기준 남은 더블점프 3회 = 알 150개. 12.28 회의·12.30 결정). 조작 줄과 높이를 맞춘다
        TopLeft(NewText("GoalHeading", p, "목표", 30, Accent, TextAnchor.UpperLeft), 456f, 124f, 390f, 40f);
        string[] goals = {
            "말라 버린 계곡을 점프로 거슬러 올라\n물웅덩이에 닿으세요.",
            "알 500개로 시작해요. 도착할 때\n<color=#B5441C>150개 이상</color> 남아 있으면 성공이에요.",
            "곰에게 맞으면 날아가고, 낚시꾼에게\n닿으면 처음부터 다시 시작해요." };
        for (int i = 0; i < goals.Length; i++)
        {
            float y = 176f + i * 74f;
            TopLeft(NewText($"Goal{i + 1}Number", p, $"{i + 1}.", 20, Accent, TextAnchor.UpperLeft), 456f, y, 24f, 56f);
            var line = NewText($"Goal{i + 1}", p, goals[i], 20, Dark, TextAnchor.UpperLeft);
            line.lineSpacing = 1.2f;
            TopLeft(line, 482f, y, 370f, 56f);
        }

        close = NewButton("CloseButton", p, "닫기", 28, Orange, menu.HideHowTo, 60f);
        var cr = (RectTransform)close.transform;
        cr.anchorMin = cr.anchorMax = new Vector2(.5f, 0f); cr.pivot = new Vector2(.5f, 0f);
        cr.anchoredPosition = new Vector2(0f, 40f); cr.sizeDelta = new Vector2(240f, 60f);
        return dim;
    }

    // ───────── 부품 ─────────

    /// 시안 A 버튼: 진한 갈색 테두리(둥근 모서리) + 아래 그림자, 안쪽 채움색, 가운데 글자. 마우스를 올리면 채움색이 조금 어두워진다
    private static Button NewButton(string name, Transform parent, string label, int size, Color fill, UnityAction action, float height)
    {
        var frame = Frame(name, parent, fill, 4f, 6f);
        frame.AddComponent<LayoutElement>().preferredHeight = height;
        var button = frame.AddComponent<Button>();
        button.targetGraphic = frame.transform.Find("Fill").GetComponent<Image>();
        var colors = button.colors;
        colors.normalColor = Color.white; colors.highlightedColor = colors.selectedColor = new Color(1f, .9f, .78f);
        colors.pressedColor = new Color(.88f, .76f, .64f);
        button.colors = colors;
        UnityEventTools.AddPersistentListener(button.onClick, action);
        var text = NewText("Label", frame.transform, label, size, Darker, TextAnchor.MiddleCenter);
        Stretch((RectTransform)text.transform, 0f);
        return button;
    }

    /// 둥근 테두리 상자: 바깥 = 진한 갈색, 안쪽 Fill = fill (border 두께만큼 안으로). shadow > 0 이면 아래로 그림자
    private static GameObject Frame(string name, Transform parent, Color fill, float border, float shadow)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var outer = go.GetComponent<Image>(); Rounded(outer, Dark);
        if (shadow > 0f) { var s = go.AddComponent<Shadow>(); s.effectColor = Dark; s.effectDistance = new Vector2(0f, -shadow); }
        var inner = new GameObject("Fill", typeof(RectTransform), typeof(Image));
        inner.transform.SetParent(go.transform, false);
        Stretch((RectTransform)inner.transform, border);
        Rounded(inner.GetComponent<Image>(), fill);
        return go;
    }

    private static void Key(Transform parent, string letter, float x, float y)
    {
        var key = Frame("Key" + letter, parent, Color.white, 3f, 4f);
        TopLeft((RectTransform)key.transform, x, y, 48f, 48f);
        var text = NewText("Letter", key.transform, letter, 26, Darker, TextAnchor.MiddleCenter);
        text.fontStyle = FontStyle.Bold;
        Stretch((RectTransform)text.transform, 0f);
    }

    private static void Rounded(Image image, Color color)
    {
        image.sprite = rounded; image.type = Image.Type.Sliced; image.pixelsPerUnitMultiplier = .5f; image.color = color;
    }

    private static Text NewText(string name, Transform parent, string content, int size, Color color, TextAnchor align)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Text));
        go.transform.SetParent(parent, false);
        var text = go.GetComponent<Text>();
        text.font = font; text.fontSize = size; text.text = content; text.color = color; text.alignment = align;
        text.supportRichText = true; text.horizontalOverflow = HorizontalWrapMode.Wrap; text.verticalOverflow = VerticalWrapMode.Overflow;
        text.raycastTarget = false;
        return text;
    }

    private static void Place(RectTransform r, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        r.anchorMin = r.anchorMax = anchor; r.pivot = new Vector2(.5f, 1f); r.anchoredPosition = pos; r.sizeDelta = size;
    }

    /// 부모 왼쪽 위 기준 (x, y는 아래로 양수)
    private static void TopLeft(Component c, float x, float y, float w, float h)
    {
        var r = (RectTransform)c.transform;
        r.anchorMin = r.anchorMax = r.pivot = new Vector2(0f, 1f); r.anchoredPosition = new Vector2(x, -y); r.sizeDelta = new Vector2(w, h);
    }

    private static void Stretch(RectTransform r, float inset)
    {
        r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = new Vector2(inset, inset); r.offsetMax = new Vector2(-inset, -inset);
    }

    /// Build Settings: Title 0번, Main 1번, 나머지는 그 뒤 그대로
    private static void SetBuildOrder()
    {
        var list = new System.Collections.Generic.List<EditorBuildSettingsScene> { new EditorBuildSettingsScene(TitlePath, true), new EditorBuildSettingsScene(MainPath, true) };
        foreach (var s in EditorBuildSettings.scenes) if (s.path != TitlePath && s.path != MainPath) list.Add(s);
        EditorBuildSettings.scenes = list.ToArray();
    }

    private static Color Hex(string hex) { ColorUtility.TryParseHtmlString("#" + hex, out Color c); return c; }
}
