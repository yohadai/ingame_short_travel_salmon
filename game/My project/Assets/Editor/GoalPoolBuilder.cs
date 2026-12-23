using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Events;
using UnityEngine.Rendering;
using UnityEngine.UI;

/// <summary>
/// 물웅덩이 (document/기획서/Salmon2_물웅덩이_기획서 v1.0, 12.13 변경 반영).
///
/// [Salmon > Build Goal Pool Prefab] : Assets/Prefabs/GoalPool.prefab 생성. 아트팀 모델 Assets/Models/Puddle_Terrain/Puddle_Terrain.obj 사용.
///   GoalPool (루트) : GoalPool.cs. Layer Default. 트리거 없음. 루트 = 지형 높이
///   ├ Model         : 아트 모델. 12.17 회의 값 Scale (1.5, 1, 1.5), Position y −0.2 (모델 1단위 = 1 m → 약 14.5 × 16 m, 강폭과 비슷)
///   │ ├ terrain     : 둘레 흙(움푹한 그릇)  ┐
///   │ ├ water       : 수면(얇은 판)          ├ 각각 솔리드 MeshCollider — 연어가 어디에 닿아도(바위 포함) 승리 판정
///   │ └ rock1~3     : 가장자리 바위          ┘ MTL이 전부 검정이라 개발팀 색(흙 갈색·물 파랑·바위 회색)을 쓴다
///   └ EggBurst      : 산란 연출 ParticleSystem. 꼬리 쪽 배 아래에서 좁은 원뿔로 아래·뒤로 천천히 흘러나와
///                     수면 위에 쌓인다(충돌 ON, 다시 시작 전까지 유지). 알 모양은 더블점프 알과 같은 구·EggMaterial
///
/// [Salmon > Place Goal Pool In Main] : Main.unity에 물웅덩이·GameManager·결과 UI(상단 문구 + 버튼 3개)를 놓고 서로 연결한다.
///   위치는 12.9 회의대로 맵 중앙(z 170)의 강바닥 중심선. 기획서 최종 위치는 맵 끝(z 335, 이미 평평하게 만들어 둠)이다.
///   루트 높이는 강바닥(중심 반경 5 m) 안 가장 높은 지면. 모델 아래쪽 치마(−1.65 m)가 지형 요철 틈을 가린다.
///   Main.unity를 Build Settings에 등록한다(다시 시작 버튼이 buildIndex로 씬을 다시 불러오므로 필요).
///   다시 실행하면 GoalPool·ResultUI를 지우고 다시 만든다.
///
/// [Salmon > Update Goal Pool In Main] : 프리팹을 다시 만들고 Main.unity의 물웅덩이만 바꿔 놓는다(결과 UI·GameManager는 그대로).
/// </summary>
public static class GoalPoolBuilder
{
    private const string PrefabDir = "Assets/Prefabs";
    private const string PrefabPath = PrefabDir + "/GoalPool.prefab";
    private const string MatDir = "Assets/Materials/GoalPool";
    private const string ScenePath = "Assets/Scenes/Main.unity";
    private const string UrpParticleMatPath = "Packages/com.unity.render-pipelines.universal/Runtime/Materials/ParticlesUnlit.mat";
    private const float PlaceZ = 170f;      // 맵(z −15 ~ 355) 중앙
    private const float GroundSampleRadius = 5f;  // 루트 높이를 찾는 범위(강바닥 반폭 7 m 안). 모델은 강폭만 해서 더 넓게 재면 둑 높이가 잡힌다
    private const string ModelPath = "Assets/Models/Puddle_Terrain/Puddle_Terrain.obj";
    private static readonly Vector3 ModelScale = new Vector3(1.5f, 1f, 1.5f);   // 12.17 회의
    private static readonly Vector3 ModelOffset = new Vector3(0f, -.2f, 0f);    // 12.17 회의

    private static readonly Color MudColor = new Color(0.30f, 0.22f, 0.15f);
    private static readonly Color WaterColor = new Color(0.20f, 0.45f, 0.70f);
    private static readonly Color RockColor = new Color(0.42f, 0.41f, 0.40f);
    private const string EggMaterialPath = "Assets/Materials/EggMaterial.mat"; // 더블점프 알과 같은 재질

    [MenuItem("Salmon/Build Goal Pool Prefab")]
    public static void BuildMenu() => Build();

    /// batchmode: ... -executeMethod GoalPoolBuilder.Build
    public static void Build()
    {
        ConfigureImporter();
        var modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        if (!modelAsset) { Debug.LogError($"[GoalPool] 모델 없음: {ModelPath}"); return; }
        var mud = CreateMaterial("GoalPool_Mud", MudColor, .1f);
        var water = CreateMaterial("GoalPool_Water", WaterColor, .9f);
        var rock = CreateMaterial("GoalPool_Rock", RockColor, .2f);

        var root = new GameObject("GoalPool");
        try
        {
            var model = new GameObject("Model").transform;
            model.SetParent(root.transform, false);
            model.localPosition = ModelOffset; model.localScale = ModelScale;
            int parts = 0;
            foreach (var mf in modelAsset.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!mf.sharedMesh) continue;
                string n = mf.gameObject.name.ToLowerInvariant();
                Material mat = n.Contains("water") ? water : n.Contains("rock") ? rock : mud;
                var go = new GameObject(mf.gameObject.name);
                go.transform.SetParent(model, false);
                go.transform.localPosition = mf.transform.localPosition; go.transform.localRotation = mf.transform.localRotation; go.transform.localScale = mf.transform.localScale;
                go.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
                var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = mat;
                r.shadowCastingMode = n.Contains("water") ? ShadowCastingMode.Off : ShadowCastingMode.On;
                go.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;   // 솔리드: 연어가 닿으면 승리 판정
                parts++;
            }
            if (parts == 0) { Debug.LogError($"[GoalPool] 모델에 메쉬 없음: {ModelPath}"); return; }
            var burst = CreateEggBurst(root.transform);

            var pool = root.AddComponent<GoalPool>();
            var so = new SerializedObject(pool);
            so.FindProperty("eggBurst").objectReferenceValue = burst;
            so.ApplyModifiedPropertiesWithoutUndo();

            if (!AssetDatabase.IsValidFolder(PrefabDir)) AssetDatabase.CreateFolder("Assets", "Prefabs");
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        }
        finally { Object.DestroyImmediate(root); }

        AssetDatabase.SaveAssets();
        Debug.Log($"[GoalPool] 프리팹 생성: {PrefabPath}");
    }

    /// OBJ 가져오기: MTL 머티리얼(전부 검정)은 쓰지 않고, MeshCollider(비균일 스케일)용으로 읽기 허용
    private static void ConfigureImporter()
    {
        var importer = (ModelImporter)AssetImporter.GetAtPath(ModelPath);
        if (!importer) return;
        bool dirty = false;
        if (importer.materialImportMode != ModelImporterMaterialImportMode.None) { importer.materialImportMode = ModelImporterMaterialImportMode.None; dirty = true; }
        if (importer.importAnimation) { importer.importAnimation = false; dirty = true; }
        if (!importer.isReadable) { importer.isReadable = true; dirty = true; }
        if (dirty) importer.SaveAndReimport();
    }

    [MenuItem("Salmon/Update Goal Pool In Main")]
    public static void UpdateInMainMenu()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        UpdateInMain();
    }

    /// batchmode: ... -executeMethod GoalPoolBuilder.UpdateInMain
    /// 프리팹을 다시 만들고 Main.unity의 물웅덩이만 다시 놓는다. 결과 UI·GameManager는 건드리지 않는다
    public static void UpdateInMain()
    {
        Build();
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var gm = Object.FindFirstObjectByType<GameManager>();
        if (!gm) { Debug.LogError("[GoalPool] GameManager 없음: Place Goal Pool In Main 먼저 실행"); return; }
        Vector3 pos = PlacePool(scene, gm);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log($"[GoalPool] Main 물웅덩이 갱신: {pos}");
    }

    /// 기존 GoalPool을 지우고 맵 중앙의 강바닥 중심선에 다시 놓은 뒤 GameManager·카메라를 연결한다
    private static Vector3 PlacePool(UnityEngine.SceneManagement.Scene scene, GameManager gm)
    {
        foreach (var go in scene.GetRootGameObjects()) if (go.name == "GoalPool") Object.DestroyImmediate(go);
        Vector3 pos = new Vector3(SalmonMapBuilder.CenterX(PlaceZ), 0f, PlaceZ);
        Physics.SyncTransforms();
        if (!HighestGround(pos, GroundSampleRadius, out pos.y))
            Debug.LogWarning("[GoalPool] 지면을 찾지 못해 y=0에 놓습니다. Salmon > Build Map 먼저 실행 필요");
        var poolGo = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath), scene);
        poolGo.name = "GoalPool";
        poolGo.transform.SetPositionAndRotation(pos, Quaternion.identity);
        var poolSo = new SerializedObject(poolGo.GetComponent<GoalPool>());
        poolSo.FindProperty("gameManager").objectReferenceValue = gm;
        poolSo.FindProperty("cameraFollow").objectReferenceValue = Object.FindFirstObjectByType<CameraFollow>();
        poolSo.ApplyModifiedPropertiesWithoutUndo();
        return pos;
    }

    [MenuItem("Salmon/Place Goal Pool In Main")]
    public static void PlaceInMainMenu()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        PlaceInMain();
    }

    /// batchmode: ... -executeMethod GoalPoolBuilder.PlaceInMain
    public static void PlaceInMain()
    {
        Build();
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        foreach (var go in scene.GetRootGameObjects())
            if (go.name == "ResultUI") Object.DestroyImmediate(go);

        // GameManager: _Managers 에 붙인다
        GameObject managers = null;
        foreach (var go in scene.GetRootGameObjects()) if (go.name == "_Managers") managers = go;
        if (!managers) managers = new GameObject("_Managers");
        var gm = managers.GetComponent<GameManager>();
        if (!gm) gm = managers.AddComponent<GameManager>();

        var resultUI = BuildResultUI(gm, out Text message, out Button titleButton);
        var gauge = Object.FindFirstObjectByType<EggGaugeUI>(); // _Managers 자식
        GameObject hud = gauge ? gauge.gameObject : null;

        var gmSo = new SerializedObject(gm);
        gmSo.FindProperty("resultUI").objectReferenceValue = resultUI;
        gmSo.FindProperty("messageText").objectReferenceValue = message;
        gmSo.FindProperty("hudRoot").objectReferenceValue = hud;
        gmSo.FindProperty("titleButton").objectReferenceValue = titleButton;
        gmSo.ApplyModifiedPropertiesWithoutUndo();

        // 물웅덩이: 맵 중앙의 강바닥 중심선
        Vector3 pos = PlacePool(scene, gm);

        if (!Object.FindFirstObjectByType<EventSystem>())
            new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AddSceneToBuildSettings(ScenePath);
        Debug.Log($"[GoalPool] Main 배치: {pos}, HUD {(hud ? hud.name : "없음")}");
    }

    /// center 주변 반지름 radius 원 안의 지면(Ground) 최고 높이
    private static bool HighestGround(Vector3 center, float radius, out float y)
    {
        y = 0f; bool found = false; int mask = LayerMask.GetMask("Ground");
        for (float dx = -radius; dx <= radius; dx += .5f)
            for (float dz = -radius; dz <= radius; dz += .5f)
            {
                if (dx * dx + dz * dz > radius * radius) continue;
                Vector3 p = center + new Vector3(dx, 50f, dz);
                if (!Physics.Raycast(p, Vector3.down, out RaycastHit hit, 100f, mask, QueryTriggerInteraction.Ignore)) continue;
                if (!found || hit.point.y > y) { y = hit.point.y; found = true; }
            }
        return found;
    }

    // ───────── 결과 UI (기획서 7장): 상단 문구 / 가운데 비움(회전하는 연어) / 연어 아래 버튼 3개 ─────────

    private static GameObject BuildResultUI(GameManager gm, out Text message, out Button titleButton)
    {
        var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        var root = new GameObject("ResultUI", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        var canvas = root.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 20;
        var scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920f, 1080f); scaler.matchWidthOrHeight = .5f;

        // 상단 문구 (중앙 정렬). 글자 색은 GameManager가 성공(밝은 색)/실패(흐린 색)로 넣는다
        message = NewText("Message", root.transform, font, 44, "");
        var mr = (RectTransform)message.transform;
        mr.anchorMin = new Vector2(0f, 1f); mr.anchorMax = new Vector2(1f, 1f); mr.pivot = new Vector2(.5f, 1f);
        mr.anchoredPosition = new Vector2(0f, -80f); mr.sizeDelta = new Vector2(-240f, 160f);
        message.fontStyle = FontStyle.Bold;
        message.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, .8f);

        // 연어 아래 버튼 3개 가로 나열
        var row = new GameObject("Buttons", typeof(RectTransform), typeof(HorizontalLayoutGroup));
        row.transform.SetParent(root.transform, false);
        var rr = (RectTransform)row.transform;
        rr.anchorMin = rr.anchorMax = new Vector2(.5f, .2f); rr.pivot = new Vector2(.5f, .5f);
        rr.sizeDelta = new Vector2(900f, 90f);
        var layout = row.GetComponent<HorizontalLayoutGroup>();
        layout.spacing = 40f; layout.childAlignment = TextAnchor.MiddleCenter;
        layout.childControlWidth = layout.childControlHeight = true;
        layout.childForceExpandWidth = layout.childForceExpandHeight = true;

        NewButton("RestartButton", row.transform, font, "다시 시작", gm.Restart);
        NewButton("QuitButton", row.transform, font, "끄기", gm.QuitGame);
        titleButton = NewButton("TitleButton", row.transform, font, "바탕화면", gm.GoToTitle);

        root.SetActive(false);
        return root;
    }

    private static Button NewButton(string name, Transform parent, Font font, string label, UnityAction action)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);
        go.GetComponent<Image>().color = new Color(0f, 0f, 0f, .6f);
        var button = go.GetComponent<Button>();
        var colors = button.colors;
        colors.highlightedColor = new Color(1f, .75f, .55f); colors.pressedColor = new Color(.8f, .5f, .3f);
        colors.disabledColor = new Color(.5f, .5f, .5f, .4f);
        button.colors = colors;
        UnityEventTools.AddPersistentListener(button.onClick, action);
        var text = NewText("Label", go.transform, font, 34, label);
        var tr = (RectTransform)text.transform; tr.anchorMin = Vector2.zero; tr.anchorMax = Vector2.one; tr.offsetMin = tr.offsetMax = Vector2.zero;
        return button;
    }

    private static Text NewText(string name, Transform parent, Font font, int size, string content)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Text));
        go.transform.SetParent(parent, false);
        var text = go.GetComponent<Text>();
        text.font = font; text.fontSize = size; text.text = content; text.color = Color.white;
        text.alignment = TextAnchor.MiddleCenter; text.horizontalOverflow = HorizontalWrapMode.Wrap; text.raycastTarget = false;
        return text;
    }

    // ───────── 프리팹 부품 ─────────

    private static ParticleSystem CreateEggBurst(Transform parent)
    {
        var go = new GameObject("EggBurst");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = new Vector3(0f, .5f, 0f);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        // 산란: 꼬리 쪽 배 아래에서 아래·뒤로 천천히 흘러나와 물 위에 쌓인다 (방향·위치는 GoalPool이 재생 때 맞춤)
        var main = ps.main;
        main.playOnAwake = false; main.loop = false; main.duration = 1f;
        main.startLifetime = 600f;                                  // 다시 시작 전까지 물 위에 남는다
        main.startSpeed = new ParticleSystem.MinMaxCurve(.4f, 1.2f);
        main.startSize = new ParticleSystem.MinMaxCurve(.09f, .11f); // 더블점프 알(EggManager eggSize 0.1)과 같은 크기
        main.startColor = Color.white;                              // 색은 EggMaterial
        main.gravityModifier = 1f;
        main.simulationSpace = ParticleSystemSimulationSpace.World; main.maxParticles = 300;
        var emission = ps.emission; emission.rateOverTime = 0f;     // GoalPool이 Emit()으로 나눠 방출
        var shape = ps.shape; shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Cone; shape.angle = 20f; shape.radius = .05f; // 원뿔 축 = 로컬 +Z

        var collision = ps.collision; collision.enabled = true;
        collision.type = ParticleSystemCollisionType.World; collision.mode = ParticleSystemCollisionMode.Collision3D;
        collision.dampen = .8f; collision.bounce = .1f; collision.lifetimeLoss = 0f; collision.minKillSpeed = 0f;
        collision.collidesWith = ~LayerMask.GetMask("Player");    // 연어 몸에는 걸리지 않게
        collision.quality = ParticleSystemCollisionQuality.High; collision.radiusScale = .5f;

        var renderer = go.GetComponent<ParticleSystemRenderer>();
        var sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        renderer.renderMode = ParticleSystemRenderMode.Mesh;
        renderer.mesh = sphere.GetComponent<MeshFilter>().sharedMesh;
        Object.DestroyImmediate(sphere);
        var mat = AssetDatabase.LoadAssetAtPath<Material>(EggMaterialPath);
        if (!mat) mat = AssetDatabase.LoadAssetAtPath<Material>(UrpParticleMatPath);
        renderer.sharedMaterial = mat;
        renderer.shadowCastingMode = ShadowCastingMode.On;
        return ps;
    }

    private static Material CreateMaterial(string name, Color color, float smoothness)
    {
        if (!AssetDatabase.IsValidFolder("Assets/Materials")) AssetDatabase.CreateFolder("Assets", "Materials");
        if (!AssetDatabase.IsValidFolder(MatDir)) AssetDatabase.CreateFolder("Assets/Materials", "GoalPool");
        string path = $"{MatDir}/{name}.mat";
        var shader = GraphicsSettings.currentRenderPipeline != null ? Shader.Find("Universal Render Pipeline/Lit") : Shader.Find("Standard");
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!mat) { mat = new Material(shader); AssetDatabase.CreateAsset(mat, path); }
        else if (mat.shader != shader) mat.shader = shader;
        mat.SetColor("_BaseColor", color); mat.SetColor("_Color", color);
        mat.SetFloat("_Smoothness", smoothness); mat.SetFloat("_Glossiness", smoothness);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static void AddSceneToBuildSettings(string path)
    {
        var scenes = EditorBuildSettings.scenes;
        foreach (var s in scenes) if (s.path == path) return;
        var list = new System.Collections.Generic.List<EditorBuildSettingsScene>(scenes) { new EditorBuildSettingsScene(path, true) };
        EditorBuildSettings.scenes = list.ToArray();
        Debug.Log($"[GoalPool] Build Settings에 씬 추가: {path}");
    }
}
