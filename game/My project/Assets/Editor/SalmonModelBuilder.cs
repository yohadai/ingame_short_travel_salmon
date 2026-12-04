using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// 연어 프리팹(Assets/Prefabs/Salmon.prefab)에 salmon.obj 모델을 입힌다.
/// (document/유니티_가이드/salmon_prefab_guide.html 6장 절차를 자동화)
///
/// - 프리팹이 없으면 Main.unity 의 Salmon 에 모델을 입힌 뒤 프리팹으로 저장하고, 씬의 Salmon 을 그 인스턴스로 연결한다.
///   (씬 오브젝트를 가리키는 참조 — 예: SalmonStatus.respawnPoint — 는 프리팹이 아닌 씬 인스턴스 쪽에 남는다)
/// - 프리팹이 있으면 프리팹 에셋을 직접 수정한다. 씬의 연어에도 자동 반영된다.
///
/// 머티리얼은 두 가지 중 하나를 고른다. 다시 실행하면 언제든 바꿀 수 있다.
/// - [Salmon > Apply Salmon Model (Custom Materials)] : Assets/Materials/Salmon 의 부위별 머티리얼
///   (몸통 붉은 주황 / 지느러미·꼬리 어두운 색 / 눈 검정). 현재 사용 중
/// - [Salmon > Apply Salmon Model (Art MTL)] : 아트팀이 만든 salmon.mtl 을 그대로 사용.
///   (원본 obj 의 mtllib 오타 selmon.mtl → salmon.mtl 만 수정). MTL 색이 검정뿐이라 아트팀 확인 전까지 보류
///
/// - 모델(약 8.4m, 원점에서 떠 있음)을 연어 캡슐 콜라이더 길이에 맞춰 줄이고 캡슐 중심에 맞춘다. 머리는 +Z.
/// - 기존 임시 모양(Visual 캡슐, 머리 Sphere)은 MeshRenderer 만 끈다. 콜라이더 등 물리는 그대로 둔다.
///
/// 다시 실행하면 SalmonModel 자식만 지우고 재생성한다.
/// </summary>
public static class SalmonModelBuilder
{
    private const string ScenePath = "Assets/Scenes/Main.unity";
    private const string ModelPath = "Assets/Models/Salmon/salmon.obj";
    private const string MatDir = "Assets/Materials/Salmon";
    private const string PrefabDir = "Assets/Prefabs";
    private const string PrefabPath = PrefabDir + "/Salmon.prefab";
    private const string RootName = "SalmonModel";
    private static readonly string[] PlaceholderNames = { "Visual", "Sphere" };

    // 산란기 연어의 혼인색(붉은 주황) / 지느러미·꼬리는 한 톤 어둡게 / 눈은 검정에 반짝임
    private static readonly Color BodyColor = new Color(0.85f, 0.33f, 0.20f);
    private static readonly Color FinColor = new Color(0.55f, 0.18f, 0.12f);
    private static readonly Color EyeColor = new Color(0.03f, 0.03f, 0.03f);

    [MenuItem("Salmon/Apply Salmon Model (Custom Materials)")]
    public static void ApplyCustomMenu()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        ApplyCustomMaterials();
    }

    [MenuItem("Salmon/Apply Salmon Model (Art MTL)")]
    public static void ApplyMenu()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Apply();
    }

    /// batchmode: Unity -batchmode -quit -projectPath ... -executeMethod SalmonModelBuilder.ApplyCustomMaterials
    public static void ApplyCustomMaterials() => Build(useArtMtl: false);
    /// batchmode: ... -executeMethod SalmonModelBuilder.Apply
    public static void Apply() => Build(useArtMtl: true);

    private static void Build(bool useArtMtl)
    {
        ConfigureImporter(useArtMtl);
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        if (!model) { Debug.LogError($"[SalmonModel] 모델 없음: {ModelPath}"); return; }

        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        GameObject salmon = null;
        foreach (var go in scene.GetRootGameObjects()) if (go.name == "Salmon") salmon = go;
        if (!salmon) { Debug.LogError("[SalmonModel] 씬에 Salmon 없음"); return; }

        string mode = useArtMtl ? "Art MTL" : "Custom Materials";
        if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) && PrefabUtility.IsPartOfPrefabInstance(salmon))
        {
            // 프리팹 에셋을 직접 수정
            var contents = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                ApplyModel(contents, model, useArtMtl);
                PrefabUtility.SaveAsPrefabAsset(contents, PrefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(contents); }
            Debug.Log($"[SalmonModel] 프리팹 갱신({mode}): {PrefabPath}");
        }
        else
        {
            // 최초 1회: 씬의 Salmon 에 입힌 뒤 프리팹으로 저장하고 씬 오브젝트를 인스턴스로 연결
            ApplyModel(salmon, model, useArtMtl);
            if (!AssetDatabase.IsValidFolder(PrefabDir)) AssetDatabase.CreateFolder("Assets", "Prefabs");
            PrefabUtility.SaveAsPrefabAssetAndConnect(salmon, PrefabPath, InteractionMode.AutomatedAction);
            Debug.Log($"[SalmonModel] 프리팹 생성({mode}): {PrefabPath}");
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
    }

    private static void ApplyModel(GameObject salmon, GameObject model, bool useArtMtl)
    {
        var old = salmon.transform.Find(RootName);
        if (old) Object.DestroyImmediate(old.gameObject);

        // 임시 모양 숨기기 (지우지 않고 렌더러만 끔)
        foreach (var r in salmon.GetComponentsInChildren<MeshRenderer>(true))
            if (System.Array.IndexOf(PlaceholderNames, r.gameObject.name) >= 0) r.enabled = false;

        var root = new GameObject(RootName);
        root.layer = salmon.layer;
        root.transform.SetParent(salmon.transform, false);
        var inst = (GameObject)PrefabUtility.InstantiatePrefab(model, root.transform);
        inst.transform.localPosition = Vector3.zero; inst.transform.localRotation = Quaternion.identity; inst.transform.localScale = Vector3.one;

        Material body = null, fin = null, eye = null;
        if (!useArtMtl)
        {
            body = CreateMaterial("Salmon_Body", BodyColor, .3f);
            fin = CreateMaterial("Salmon_Fin", FinColor, .2f);
            eye = CreateMaterial("Salmon_Eye", EyeColor, .9f);
        }
        foreach (var r in inst.GetComponentsInChildren<MeshRenderer>(true))
        {
            r.gameObject.layer = salmon.layer;
            r.shadowCastingMode = ShadowCastingMode.On;
            if (useArtMtl) continue; // MTL 에서 가져온 머티리얼 그대로
            string n = r.gameObject.name.ToLowerInvariant();
            Material m = n.Contains("eye") ? eye : n.Contains("fin") || n.Contains("tail") ? fin : body;
            var mats = new Material[r.sharedMaterials.Length == 0 ? 1 : r.sharedMaterials.Length];
            for (int i = 0; i < mats.Length; i++) mats[i] = m;
            r.sharedMaterials = mats;
        }

        FitToCapsule(salmon, root.transform, inst.transform);
        Debug.Log($"[SalmonModel] 모델 적용: scale {root.transform.localScale.x:0.###}, offset {root.transform.localPosition}");
    }

    /// 모델의 메시 전체 범위(로컬)를 구해 캡슐 콜라이더 길이에 맞춰 축소하고, 중심을 캡슐 중심에 맞춘다
    private static void FitToCapsule(GameObject salmon, Transform root, Transform inst)
    {
        var capsule = salmon.GetComponent<CapsuleCollider>();
        float length = capsule ? capsule.height : 2f;
        Vector3 center = capsule ? capsule.center : Vector3.zero;

        bool has = false; Bounds b = default;
        foreach (var mf in inst.GetComponentsInChildren<MeshFilter>(true))
        {
            if (!mf.sharedMesh) continue;
            Bounds mb = mf.sharedMesh.bounds;
            Matrix4x4 m = inst.worldToLocalMatrix * mf.transform.localToWorldMatrix;
            for (int i = 0; i < 8; i++)
            {
                Vector3 c = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                Vector3 p = m.MultiplyPoint3x4(c);
                if (!has) { b = new Bounds(p, Vector3.zero); has = true; } else b.Encapsulate(p);
            }
        }
        if (!has) return;
        float s = length / b.size.z;
        root.localScale = Vector3.one * s;
        root.localPosition = center - b.center * s;
        root.localRotation = Quaternion.identity;
    }

    /// Art MTL 모드면 MTL 머티리얼을 가져오고(Unity 기본 방식), 백업 모드면 머티리얼을 가져오지 않는다
    private static void ConfigureImporter(bool useArtMtl)
    {
        var importer = (ModelImporter)AssetImporter.GetAtPath(ModelPath);
        if (!importer) return;
        bool dirty = false;
        var mode = useArtMtl ? ModelImporterMaterialImportMode.ImportViaMaterialDescription : ModelImporterMaterialImportMode.None;
        if (importer.materialImportMode != mode) { importer.materialImportMode = mode; dirty = true; }
        if (importer.importAnimation) { importer.importAnimation = false; dirty = true; }
        if (dirty) importer.SaveAndReimport();
    }

    private static Material CreateMaterial(string name, Color color, float smoothness)
    {
        if (!AssetDatabase.IsValidFolder("Assets/Materials")) AssetDatabase.CreateFolder("Assets", "Materials");
        if (!AssetDatabase.IsValidFolder(MatDir)) AssetDatabase.CreateFolder("Assets/Materials", "Salmon");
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
