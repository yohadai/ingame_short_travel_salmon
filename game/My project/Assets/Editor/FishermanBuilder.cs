using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// 메뉴 [Salmon > Build Fisherman Prefab] : 낚시꾼 기획서 v1.1 2장 구성대로 Assets/Prefabs/Fisherman.prefab 을 만들고
/// 아트팀 FishMan.obj 모델을 입힌다.
///
/// Fisherman (루트, 원점은 지면) : Rigidbody(Mass 70), CapsuleCollider(r 0.4, h 1.8, center (0, 0.9, 0)), FishermanAI. Layer Enemy
/// └ FishermanModel : FishMan.obj (작살 제외 키를 캡슐 높이 1.8 m에 맞춰 축소, 발밑을 원점에). 정면 +Z
///   (EyePoint 는 두지 않는다 → 기획서대로 루트 위 1.2 m)
///
/// FishMan.mtl 의 색이 전부 검정(Kd 0)이라, 연어처럼 부위별 임시 머티리얼(Assets/Materials/Fisherman)을 입힌다.
/// FishermanAI 마스크는 기획서 7장 권장대로 playerMask = Player, blockMask = Ground | Obstacle.
///
/// [Salmon > Place Test Fisherman In Main] : Main.unity 강바닥 옆(z 40)에 길을 바라보게 임시 배치(Fisherman_Test).
/// </summary>
public static class FishermanBuilder
{
    private const string ModelPath = "Assets/Models/FishMan/FishMan.obj";
    private const string PrefabDir = "Assets/Prefabs";
    private const string PrefabPath = PrefabDir + "/Fisherman.prefab";
    private const string MatDir = "Assets/Materials/Fisherman";
    private const string ModelRootName = "FishermanModel";
    private const string HarpoonPart = "pCube11"; // 왼손에 든 긴 막대(작살). 키 계산에서 뺀다

    private const float CapsuleRadius = .4f, CapsuleHeight = 1.8f;

    // 부위(OBJ 그룹) → 임시 색 / smoothness
    private static readonly Dictionary<string, (string mat, Color color, float smooth)> Parts = new Dictionary<string, (string, Color, float)>
    {
        { "pCube1",     ("Fisherman_Skin",  new Color(0.93f, 0.75f, 0.60f), .2f) },  // 머리
        { "pCube4",     ("Fisherman_Skin",  new Color(0.93f, 0.75f, 0.60f), .2f) },  // 발목(MTL에서 머리와 같은 재질)
        { "pCube7",     ("Fisherman_Skin",  new Color(0.93f, 0.75f, 0.60f), .2f) },
        { "pCube9",     ("Fisherman_Skin",  new Color(0.93f, 0.75f, 0.60f), .2f) },  // 팔
        { "pCube10",    ("Fisherman_Skin",  new Color(0.93f, 0.75f, 0.60f), .2f) },
        { "pCone1",     ("Fisherman_Nose",  new Color(0.85f, 0.58f, 0.48f), .2f) },  // 코
        { "pCone2",     ("Fisherman_Beard", new Color(0.30f, 0.20f, 0.14f), .1f) },  // 입·수염
        { "pCylinder2", ("Fisherman_Eye",   new Color(0.03f, 0.03f, 0.03f), .9f) },  // 눈
        { "pCylinder3", ("Fisherman_Eye",   new Color(0.03f, 0.03f, 0.03f), .9f) },
        { "pCylinder1", ("Fisherman_Hat",   new Color(0.42f, 0.45f, 0.26f), .1f) },  // 챙 넓은 모자
        { "pCube2",     ("Fisherman_Shirt", new Color(0.28f, 0.42f, 0.62f), .1f) },  // 셔츠
        { "pCube8",     ("Fisherman_Vest",  new Color(0.58f, 0.52f, 0.32f), .1f) },  // 낚시 조끼
        { "pCube3",     ("Fisherman_Pants", new Color(0.20f, 0.24f, 0.38f), .1f) },  // 바지·다리
        { "pCube5",     ("Fisherman_Pants", new Color(0.20f, 0.24f, 0.38f), .1f) },
        { "pCube6",     ("Fisherman_Pants", new Color(0.20f, 0.24f, 0.38f), .1f) },
        { HarpoonPart,  ("Fisherman_Harpoon", new Color(0.45f, 0.30f, 0.16f), .3f) }, // 작살 자루
    };

    [MenuItem("Salmon/Build Fisherman Prefab")]
    public static void BuildMenu() => Build();

    /// batchmode: Unity -batchmode -quit -projectPath ... -executeMethod FishermanBuilder.Build
    public static void Build()
    {
        ConfigureImporter();
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        if (!model) { Debug.LogError($"[Fisherman] 모델 없음: {ModelPath}"); return; }

        var root = new GameObject("Fisherman");
        try
        {
            root.layer = LayerMask.NameToLayer("Enemy");
            var rb = root.AddComponent<Rigidbody>();
            rb.mass = 70f; rb.linearDamping = 0f; rb.useGravity = true;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            rb.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;

            var cap = root.AddComponent<CapsuleCollider>();
            cap.direction = 1; cap.radius = CapsuleRadius; cap.height = CapsuleHeight;
            cap.center = new Vector3(0f, CapsuleHeight * .5f, 0f);

            var ai = root.AddComponent<FishermanAI>();
            var so = new SerializedObject(ai);
            so.FindProperty("playerMask").intValue = LayerMask.GetMask("Player");
            so.FindProperty("blockMask").intValue = LayerMask.GetMask("Ground", "Obstacle");
            so.ApplyModifiedPropertiesWithoutUndo();

            ApplyModel(root, model);

            if (!AssetDatabase.IsValidFolder(PrefabDir)) AssetDatabase.CreateFolder("Assets", "Prefabs");
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        }
        finally { Object.DestroyImmediate(root); }

        AssetDatabase.SaveAssets();
        Debug.Log($"[Fisherman] 프리팹 생성: {PrefabPath}");
    }

    private static void ApplyModel(GameObject root, GameObject model)
    {
        var holder = new GameObject(ModelRootName);
        holder.layer = root.layer;
        holder.transform.SetParent(root.transform, false);
        var inst = (GameObject)PrefabUtility.InstantiatePrefab(model, holder.transform);
        inst.transform.localPosition = Vector3.zero; inst.transform.localRotation = Quaternion.identity; inst.transform.localScale = Vector3.one;

        var mats = new Dictionary<string, Material>();
        foreach (var r in inst.GetComponentsInChildren<MeshRenderer>(true))
        {
            r.gameObject.layer = root.layer;
            r.shadowCastingMode = ShadowCastingMode.On;
            if (!Parts.TryGetValue(r.gameObject.name, out var p)) { Debug.LogWarning($"[Fisherman] 색 미지정 부위: {r.gameObject.name}"); continue; }
            if (!mats.TryGetValue(p.mat, out var m)) mats[p.mat] = m = CreateMaterial(p.mat, p.color, p.smooth);
            var arr = new Material[Mathf.Max(1, r.sharedMaterials.Length)];
            for (int i = 0; i < arr.Length; i++) arr[i] = m;
            r.sharedMaterials = arr;
        }

        // 작살을 뺀 몸 전체 범위로 키를 캡슐 높이에 맞추고, 발밑을 원점·몸 중심을 x,z 0 에 둔다
        bool has = false; Bounds b = default;
        foreach (var mf in inst.GetComponentsInChildren<MeshFilter>(true))
        {
            if (!mf.sharedMesh || mf.gameObject.name == HarpoonPart) continue;
            Bounds mb = mf.sharedMesh.bounds;
            Matrix4x4 m = inst.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix;
            for (int i = 0; i < 8; i++)
            {
                Vector3 c = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                Vector3 p = m.MultiplyPoint3x4(c);
                if (!has) { b = new Bounds(p, Vector3.zero); has = true; } else b.Encapsulate(p);
            }
        }
        if (!has) return;
        float s = CapsuleHeight / b.size.y;
        holder.transform.localScale = Vector3.one * s;
        holder.transform.localPosition = new Vector3(-b.center.x * s, -b.min.y * s, -b.center.z * s);
        Debug.Log($"[Fisherman] 모델 적용: scale {s:0.###}, offset {holder.transform.localPosition}");
    }

    /// MTL 색이 검정뿐이라 머티리얼은 가져오지 않고 임시 머티리얼을 쓴다. 애니메이션 없음
    private static void ConfigureImporter()
    {
        var importer = (ModelImporter)AssetImporter.GetAtPath(ModelPath);
        if (!importer) return;
        bool dirty = false;
        if (importer.materialImportMode != ModelImporterMaterialImportMode.None) { importer.materialImportMode = ModelImporterMaterialImportMode.None; dirty = true; }
        if (importer.importAnimation) { importer.importAnimation = false; dirty = true; }
        if (dirty) importer.SaveAndReimport();
    }

    private static Material CreateMaterial(string name, Color color, float smoothness)
    {
        if (!AssetDatabase.IsValidFolder("Assets/Materials")) AssetDatabase.CreateFolder("Assets", "Materials");
        if (!AssetDatabase.IsValidFolder(MatDir)) AssetDatabase.CreateFolder("Assets/Materials", "Fisherman");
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

    // ── 테스트용 임시 배치 (기획서에 배치 위치가 정해지면 교체) ──
    private const string ScenePath = "Assets/Scenes/Main.unity";
    private const string TestName = "Fisherman_Test";
    // z 40 부근 강바닥 중심선은 x ≈ 1.8 (SalmonMapBuilder.CenterX). 그 오른쪽 5.5 m(강바닥 안쪽)에서 길(−X)을 바라본다
    private static readonly Vector3 TestXZ = new Vector3(7.3f, 0f, 40f);
    private static readonly Quaternion TestRotation = Quaternion.Euler(0f, -90f, 0f);

    [MenuItem("Salmon/Place Test Fisherman In Main")]
    public static void PlaceTestMenu()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        PlaceTestFisherman();
    }

    /// batchmode: ... -executeMethod FishermanBuilder.PlaceTestFisherman
    public static void PlaceTestFisherman()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (!prefab) { Build(); prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath); }

        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        foreach (var go in scene.GetRootGameObjects()) if (go.name == TestName) Object.DestroyImmediate(go);

        Vector3 pos = TestXZ;
        Physics.SyncTransforms();
        if (Physics.Raycast(pos + Vector3.up * 50f, Vector3.down, out RaycastHit hit, 100f, LayerMask.GetMask("Ground"), QueryTriggerInteraction.Ignore))
            pos.y = hit.point.y;

        var f = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
        f.name = TestName;
        f.transform.SetPositionAndRotation(pos, TestRotation);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log($"[Fisherman] 테스트 낚시꾼 배치: {pos}");
    }
}
