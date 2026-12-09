using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// 메뉴 [Salmon > Build Bear Prefab] : 곰 기획서(document/기획서/Salmon2_곰_기획서_v1.1) 2장 구성대로
/// Assets/Prefabs/Bear.prefab 을 만든다. 모델이 나오기 전까지 Cube 로 된 임시 모양이다.
///
/// Bear (루트, 원점은 지면 y=0) : Rigidbody(Is Kinematic), BearAI. Tag Untagged, Layer Default
/// ├ Body     : Cube, Box Collider. Position (0, 1.05, 0), Scale (1.4, 2.1, 1)
/// │ └ RayPoint : Position (0, 1.5, −0.5). 컴포넌트 없음(BearAI 미사용, 기획서 7장)
/// ├ RightArm : Cube, Box Collider. Position (0.92, 0.85, 0), Scale (0.7, 1.5, 0.5)
/// └ LeftArm  : Cube, Box Collider. Position (−0.92, 0.85, 0), Scale (0.7, 1.5, 0.5)
///
/// BearAI 마스크는 기획서 7장 권장대로 playerMask = Player, blockMask = Ground | Obstacle 로 지정한다.
/// 다시 실행하면 프리팹을 통째로 재생성한다(씬에 놓인 인스턴스의 오버라이드는 유지).
/// </summary>
public static class BearBuilder
{
    private const string PrefabDir = "Assets/Prefabs";
    private const string PrefabPath = PrefabDir + "/Bear.prefab";
    private const string MatDir = "Assets/Materials/Bear";

    private static readonly Color FurColor = new Color(0.36f, 0.22f, 0.13f);  // 불곰 갈색
    private static readonly Color ArmColor = new Color(0.27f, 0.16f, 0.09f);  // 팔은 한 톤 어둡게

    [MenuItem("Salmon/Build Bear Prefab")]
    public static void BuildMenu() => Build();

    /// batchmode: Unity -batchmode -quit -projectPath ... -executeMethod BearBuilder.Build
    public static void Build()
    {
        var fur = CreateMaterial("Bear_Fur", FurColor);
        var armMat = CreateMaterial("Bear_Arm", ArmColor);

        var root = new GameObject("Bear");
        try
        {
            var rb = root.AddComponent<Rigidbody>();
            rb.isKinematic = true; rb.useGravity = false;
            rb.interpolation = RigidbodyInterpolation.Interpolate;

            var bodyT = CreateCube("Body", root.transform, new Vector3(0f, 1.05f, 0f), new Vector3(1.4f, 2.1f, 1f), fur);
            var rayPoint = new GameObject("RayPoint").transform;
            rayPoint.SetParent(bodyT, false);
            rayPoint.localPosition = new Vector3(0f, 1.5f, -0.5f);
            CreateCube("RightArm", root.transform, new Vector3(0.92f, 0.85f, 0f), new Vector3(0.7f, 1.5f, 0.5f), armMat);
            CreateCube("LeftArm", root.transform, new Vector3(-0.92f, 0.85f, 0f), new Vector3(0.7f, 1.5f, 0.5f), armMat);

            root.AddComponent<BearAI>();
            var so = new SerializedObject(root.GetComponent<BearAI>());
            so.FindProperty("playerMask").intValue = LayerMask.GetMask("Player");
            so.FindProperty("blockMask").intValue = LayerMask.GetMask("Ground", "Obstacle");
            so.FindProperty("rightArm").objectReferenceValue = root.transform.Find("RightArm");
            so.FindProperty("leftArm").objectReferenceValue = root.transform.Find("LeftArm");
            so.FindProperty("body").objectReferenceValue = bodyT;
            so.ApplyModifiedPropertiesWithoutUndo();

            if (!AssetDatabase.IsValidFolder(PrefabDir)) AssetDatabase.CreateFolder("Assets", "Prefabs");
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        }
        finally { Object.DestroyImmediate(root); }

        AssetDatabase.SaveAssets();
        Debug.Log($"[Bear] 프리팹 생성: {PrefabPath}");
    }

    // ── 테스트용 임시 배치 (기획서에 곰 배치 위치가 정해지면 교체) ──
    private const string ScenePath = "Assets/Scenes/Main.unity";
    private const string TestBearName = "Bear_Test";
    private static readonly Vector3 TestBearXZ = new Vector3(0f, 0f, 12f); // 시작점(z≈0)에서 12m 앞, 평평한 시작 구간(z<25)

    [MenuItem("Salmon/Place Test Bear In Main")]
    public static void PlaceTestBearMenu()
    {
        if (!UnityEditor.SceneManagement.EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        PlaceTestBear();
    }

    /// Main.unity 에 Bear 프리팹 인스턴스를 하나 놓는다. 곰은 +Z(연어 진행 방향)를 보고 있어 연어에게 등을 보인다.
    /// 다시 실행하면 기존 Bear_Test 를 지우고 다시 놓는다.
    /// batchmode: ... -executeMethod BearBuilder.PlaceTestBear
    public static void PlaceTestBear()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (!prefab) { Build(); prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath); }

        var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(ScenePath, UnityEditor.SceneManagement.OpenSceneMode.Single);
        foreach (var go in scene.GetRootGameObjects()) if (go.name == TestBearName) Object.DestroyImmediate(go);

        // 지면 높이에 맞춰 원점(발밑)을 놓는다
        Vector3 pos = TestBearXZ;
        Physics.SyncTransforms();
        if (Physics.Raycast(pos + Vector3.up * 50f, Vector3.down, out RaycastHit hit, 100f, LayerMask.GetMask("Ground"), QueryTriggerInteraction.Ignore))
            pos.y = hit.point.y;

        var bear = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
        bear.name = TestBearName;
        bear.transform.SetPositionAndRotation(pos, Quaternion.identity);

        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
        UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
        Debug.Log($"[Bear] 테스트 곰 배치: {pos}");
    }

    private static Transform CreateCube(string name, Transform parent, Vector3 pos, Vector3 scale, Material mat)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube); // MeshFilter + MeshRenderer + BoxCollider(1×1×1, 솔리드)
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = scale;
        var r = go.GetComponent<MeshRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = ShadowCastingMode.On;
        return go.transform;
    }

    private static Material CreateMaterial(string name, Color color)
    {
        if (!AssetDatabase.IsValidFolder("Assets/Materials")) AssetDatabase.CreateFolder("Assets", "Materials");
        if (!AssetDatabase.IsValidFolder(MatDir)) AssetDatabase.CreateFolder("Assets/Materials", "Bear");
        string path = $"{MatDir}/{name}.mat";
        var shader = GraphicsSettings.currentRenderPipeline != null ? Shader.Find("Universal Render Pipeline/Lit") : Shader.Find("Standard");
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!mat) { mat = new Material(shader); AssetDatabase.CreateAsset(mat, path); }
        else if (mat.shader != shader) mat.shader = shader;
        mat.SetColor("_BaseColor", color); mat.SetColor("_Color", color);
        mat.SetFloat("_Smoothness", .15f); mat.SetFloat("_Glossiness", .15f);
        EditorUtility.SetDirty(mat);
        return mat;
    }
}
