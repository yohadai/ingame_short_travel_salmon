using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// 메뉴 [Salmon > Build Bear Prefab] : 곰 기획서(document/기획서/Salmon2_곰_기획서_v1.1) 2장 구성(몸체 + 양팔)에
/// 아트팀 Bear.obj 모델을 입혀 Assets/Prefabs/Bear.prefab 을 만든다 (12.9 회의: 곰 프리팹 적용).
///
/// Bear (루트, 원점은 지면 y=0, 몸통 중심 x·z) : Rigidbody(Is Kinematic), BearAI. Tag Untagged, Layer Default
/// ├ Body      : 몸통 중심. 세로 Capsule Collider 2개(아랫몸 r 0.8 m / 머리·목 r 0.53 m). 감지 높이 기준(BearAI)
/// │ ├ RayPoint  : 뒤통수 기준점. 컴포넌트 없음(BearAI 미사용, 기획서 7장)
/// │ └ BodyModel : 몸통·주둥이·눈·코·귀·꼬리 메쉬
/// ├ RightArm  : 오른쪽(+x) 어깨 위치의 회전 중심. 로컬 Z축으로 펼친다
/// │ ├ ArmCollider : 어깨→앞발 축을 따르는 Capsule Collider. BearAI 타격 박스의 팔 길이·중심 기준
/// │ └ ArmModel
/// └ LeftArm   : 왼쪽(−x) 어깨. 구성 동일
///
/// - 모델은 앉아 있는 곰, 정면 +Z(연어 진행 방향 = 연어에게 등을 보임). 키를 큐브 곰과 같은 2.1 m에 맞춘다.
/// - 모델의 모든 부위 피벗이 원점이라, 팔은 메쉬 윗부분(어깨)에 회전 중심을 새로 만든다 → 어깨 기준으로 옆으로 펼쳐진다.
/// - Unity가 OBJ를 가져올 때 x축이 뒤집혀 arm_l 이 +x(곰 기준 오른쪽)에 온다. 이름이 아니라 위치로 RightArm/LeftArm 을 정한다.
/// - 양쪽 눈: 12.9 회의 값 Scale (1.2, 1, 1.2), Position z −0.5 (원본 OBJ 좌표·피벗 원점 기준).
/// - MTL 색이 전부 검정이라 머티리얼은 가져오지 않고 임시 색을 쓴다(털 갈색, 팔 한 톤 어둡게, 주둥이 밝게, 눈·코 검정).
///
/// BearAI 마스크는 기획서 7장 권장대로 playerMask = Player, blockMask = Ground | Obstacle 로 지정한다.
/// 다시 실행하면 프리팹을 통째로 재생성한다(씬에 놓인 인스턴스의 오버라이드는 유지).
/// </summary>
public static class BearBuilder
{
    private const string PrefabDir = "Assets/Prefabs";
    private const string PrefabPath = PrefabDir + "/Bear.prefab";
    private const string MatDir = "Assets/Materials/Bear";
    private const string ModelPath = "Assets/Models/Bear/Bear.obj";
    private const float ModelHeight = 2.1f;     // 큐브 곰(Body 높이 2.1 m)과 같은 키
    private const float EndBand = .4f;          // 팔 메쉬 맨 위/아래에서 이 높이(모델 단위) 안의 정점 평균 = 어깨/앞발
    // 몸통 콜라이더 = 세로 캡슐 2개(m, 곰 높이 2.1 m 기준). 아랫몸(엉덩이·다리, 실루엣 반지름 0.8~1.15) / 머리·목(0.4~0.55)
    private const float LowerRadius = .8f, LowerTop = 1.6f, HeadRadius = .53f, HeadBottom = 1f;

    private static readonly Color FurColor = new Color(0.36f, 0.22f, 0.13f);    // 불곰 갈색
    private static readonly Color ArmColor = new Color(0.27f, 0.16f, 0.09f);    // 팔은 한 톤 어둡게
    private static readonly Color MuzzleColor = new Color(0.62f, 0.47f, 0.33f); // 주둥이는 밝게
    private static readonly Color EyeColor = new Color(0.03f, 0.03f, 0.03f);

    // Unity가 가져온 OBJ 자식 이름
    private const string BodyPart = "body_body";                  // 서브메쉬 0 = 털, 1 = 주둥이
    private static readonly string[] EyeParts = { "body_pSphere1", "body_pSphere2" };
    private const string NosePart = "body_pSphere3";
    private static readonly string[] FurParts = { "body_pTorus1", "body_pTorus2", "pSphere4_body" }; // 귀, 꼬리
    private static readonly string[] ArmParts = { "arm_l", "arm_r" };
    private static readonly Vector3 EyeScale = new Vector3(1.2f, 1f, 1.2f);
    private static readonly Vector3 EyeOffset = new Vector3(0f, 0f, -.5f);

    [MenuItem("Salmon/Build Bear Prefab")]
    public static void BuildMenu() => Build();

    /// batchmode: Unity -batchmode -quit -projectPath ... -executeMethod BearBuilder.Build
    public static void Build()
    {
        ConfigureImporter();
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        if (!model) { Debug.LogError($"[Bear] 모델 없음: {ModelPath}"); return; }
        var meshes = new Dictionary<string, Mesh>();
        foreach (var mf in model.GetComponentsInChildren<MeshFilter>(true)) meshes[mf.gameObject.name] = mf.sharedMesh;
        foreach (var name in new[] { BodyPart, NosePart }) if (!meshes.ContainsKey(name)) { Debug.LogError($"[Bear] 부위 없음: {name}"); return; }

        var fur = CreateMaterial("Bear_Fur", FurColor, .15f);
        var armMat = CreateMaterial("Bear_Arm", ArmColor, .15f);
        var muzzle = CreateMaterial("Bear_Muzzle", MuzzleColor, .15f);
        var eye = CreateMaterial("Bear_Eye", EyeColor, .9f);

        // 모델 좌표 → 루트 좌표: 몸통 중심 x·z, 맨 아래를 원점으로 두고 키를 ModelHeight에 맞춘다
        Bounds all = meshes[BodyPart].bounds;
        foreach (var m in meshes.Values) all.Encapsulate(m.bounds);
        Bounds bodyB = meshes[BodyPart].bounds;
        float s = ModelHeight / all.size.y;
        Vector3 origin = new Vector3(bodyB.center.x, all.min.y, bodyB.center.z);
        Vector3 ToRoot(Vector3 p) => (p - origin) * s;

        var root = new GameObject("Bear");
        try
        {
            var rb = root.AddComponent<Rigidbody>();
            rb.isKinematic = true; rb.useGravity = false;
            rb.interpolation = RigidbodyInterpolation.Interpolate;

            // Body
            var body = new GameObject("Body").transform;
            body.SetParent(root.transform, false);
            body.localPosition = ToRoot(bodyB.center);
            // 세로 캡슐(회전축 위): 곰이 제자리에서 돌아도 표면이 바깥으로 쓸고 나가지 않아 옆의 연어를 물리적으로 쳐내지 않는다
            float bodyTop = bodyB.size.y * s, bodyY = body.localPosition.y;
            var lower = AddVerticalCapsule(body.gameObject, 0f, LowerTop, LowerRadius, bodyY);
            var head = AddVerticalCapsule(body.gameObject, HeadBottom, bodyTop, HeadRadius, bodyY);
            var rayPoint = new GameObject("RayPoint").transform;
            rayPoint.SetParent(body, false);
            rayPoint.localPosition = new Vector3(0f, bodyB.extents.y * s * .6f, -bodyB.extents.z * s * .5f);
            var bodyModel = Holder("BodyModel", body, ToRoot(Vector3.zero) - body.localPosition, s);
            Part(bodyModel, BodyPart, meshes, fur, muzzle);
            Part(bodyModel, NosePart, meshes, eye);
            foreach (var p in FurParts) Part(bodyModel, p, meshes, fur);
            foreach (var p in EyeParts)
            {
                var e = Part(bodyModel, p, meshes, eye);
                if (e) { e.localScale = EyeScale; e.localPosition = EyeOffset; }
            }

            // 양팔: 어깨에 회전 중심. +x 쪽 팔이 RightArm
            Transform rightArm = null, leftArm = null;
            foreach (var p in ArmParts)
            {
                if (!meshes.TryGetValue(p, out var mesh)) { Debug.LogError($"[Bear] 부위 없음: {p}"); continue; }
                bool right = mesh.bounds.center.x > 0f;
                Vector3 shoulder = EndAverage(mesh, true), paw = EndAverage(mesh, false);
                var arm = new GameObject(right ? "RightArm" : "LeftArm").transform;
                arm.SetParent(root.transform, false);
                arm.localPosition = ToRoot(shoulder);
                // 콜라이더: 어깨→앞발 축을 따르는 캡슐 (팔이 비스듬해서 축 정렬 박스는 빈 공간까지 덮는다)
                var colT = new GameObject("ArmCollider").transform;
                colT.SetParent(arm, false);
                Vector3 axis = (paw - shoulder) * s;
                colT.localPosition = axis * .5f;
                colT.localRotation = Quaternion.FromToRotation(Vector3.up, axis);
                var cap = colT.gameObject.AddComponent<CapsuleCollider>();
                cap.direction = 1; cap.radius = mesh.bounds.extents.x * s; cap.height = axis.magnitude + cap.radius * 2f;
                var armModel = Holder("ArmModel", arm, -shoulder * s, s);
                Part(armModel, p, meshes, armMat);
                if (right) rightArm = arm; else leftArm = arm;
            }

            root.AddComponent<BearAI>();
            var so = new SerializedObject(root.GetComponent<BearAI>());
            so.FindProperty("playerMask").intValue = LayerMask.GetMask("Player");
            so.FindProperty("blockMask").intValue = LayerMask.GetMask("Ground", "Obstacle");
            so.FindProperty("rightArm").objectReferenceValue = rightArm;
            so.FindProperty("leftArm").objectReferenceValue = leftArm;
            so.FindProperty("body").objectReferenceValue = body;
            so.ApplyModifiedPropertiesWithoutUndo();

            if (!AssetDatabase.IsValidFolder(PrefabDir)) AssetDatabase.CreateFolder("Assets", "Prefabs");
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Debug.Log($"[Bear] 모델 적용: scale {s:0.###}, 크기 {all.size * s}, Body {body.localPosition} 아랫몸 r{lower.radius} h{lower.height:0.00} 머리 r{head.radius} h{head.height:0.00}, " +
                      $"RightArm {(rightArm ? rightArm.localPosition.ToString() : "-")}, LeftArm {(leftArm ? leftArm.localPosition.ToString() : "-")}");
        }
        finally { Object.DestroyImmediate(root); }

        AssetDatabase.SaveAssets();
        Debug.Log($"[Bear] 프리팹 생성: {PrefabPath}");
    }

    /// 루트 높이 y0~y1(m)을 덮는 세로 캡슐. 캡슐 높이는 지름보다 작을 수 없다
    private static CapsuleCollider AddVerticalCapsule(GameObject go, float y0, float y1, float radius, float ownY)
    {
        var c = go.AddComponent<CapsuleCollider>();
        c.direction = 1; c.radius = radius; c.height = Mathf.Max(y1 - y0, radius * 2f);
        c.center = new Vector3(0f, (y0 + y1) * .5f - ownY, 0f);
        return c;
    }

    private static Transform Holder(string name, Transform parent, Vector3 localPos, float scale)
    {
        var t = new GameObject(name).transform;
        t.SetParent(parent, false);
        t.localPosition = localPos; t.localScale = Vector3.one * scale;
        return t;
    }

    /// 모델 메쉬 하나를 holder 아래에 놓는다 (OBJ 자식처럼 피벗 원점, 모델 단위). 서브메쉬 순서대로 머티리얼을 쓴다
    private static Transform Part(Transform holder, string name, Dictionary<string, Mesh> meshes, params Material[] mats)
    {
        if (!meshes.TryGetValue(name, out var mesh)) { Debug.LogWarning($"[Bear] 부위 없음: {name}"); return null; }
        var go = new GameObject(name);
        go.transform.SetParent(holder, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.AddComponent<MeshRenderer>();
        var arr = new Material[Mathf.Max(1, mesh.subMeshCount)];
        for (int i = 0; i < arr.Length; i++) arr[i] = mats[Mathf.Min(i, mats.Length - 1)];
        r.sharedMaterials = arr; r.shadowCastingMode = ShadowCastingMode.On;
        return go.transform;
    }

    /// 팔 메쉬 맨 윗부분(어깨) 또는 맨 아랫부분(앞발) 정점들의 평균 (모델 좌표)
    private static Vector3 EndAverage(Mesh mesh, bool top)
    {
        Vector3 sum = Vector3.zero; int n = 0;
        foreach (var v in mesh.vertices)
            if (top ? v.y >= mesh.bounds.max.y - EndBand : v.y <= mesh.bounds.min.y + EndBand) { sum += v; n++; }
        return n > 0 ? sum / n : new Vector3(mesh.bounds.center.x, top ? mesh.bounds.max.y : mesh.bounds.min.y, mesh.bounds.center.z);
    }

    /// MTL 색이 검정뿐이라 머티리얼은 가져오지 않는다. 애니메이션 없음
    private static void ConfigureImporter()
    {
        var importer = (ModelImporter)AssetImporter.GetAtPath(ModelPath);
        if (!importer) return;
        bool dirty = false;
        if (importer.materialImportMode != ModelImporterMaterialImportMode.None) { importer.materialImportMode = ModelImporterMaterialImportMode.None; dirty = true; }
        if (importer.importAnimation) { importer.importAnimation = false; dirty = true; }
        if (dirty) importer.SaveAndReimport();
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

    private static Material CreateMaterial(string name, Color color, float smoothness)
    {
        if (!AssetDatabase.IsValidFolder("Assets/Materials")) AssetDatabase.CreateFolder("Assets", "Materials");
        if (!AssetDatabase.IsValidFolder(MatDir)) AssetDatabase.CreateFolder("Assets/Materials", "Bear");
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
}
