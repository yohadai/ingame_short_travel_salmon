using System.Collections.Generic;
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
///   ├ SpawnPoint    : 수면 가운데(수면 판 범위 중심, 윗면 높이). 물가에 닿았을 때 연어가 점프해 가는 곳 (12.23 요청)
///   └ EggBurst      : 산란 연출 ParticleSystem. 꼬리 쪽 배 아래에서 좁은 원뿔로 아래·뒤로 천천히 흘러나와
///                     수면 위에 쌓인다(충돌 ON, 다시 시작 전까지 유지). 알 모양은 더블점프 알과 같은 구·EggMaterial
///
/// [Salmon > Place Goal Pool In Main] : Main.unity에 물웅덩이·GameManager·결과 UI(상단 문구 + 버튼 3개)를 놓고 서로 연결한다.
///   위치는 12.9 회의대로 맵 중앙(z 170)의 강바닥 중심선. 기획서 최종 위치는 맵 끝(z 335, 이미 평평하게 만들어 둠)이다.
///   지면에 묻는다(12.23 요청: 단차 거의 없게) — FitToGround
///     · 기울기: 강바닥이 상류로 완만한 오르막(1 m에 1.2 cm)이라, 바깥 테두리 아래 지면에 맞춘 평면만큼 살짝 기울인다(약 0.7°)
///     · 루트 높이: 둘레 바깥 테두리(윗면이 끝나는 선) 높이 − 지면 높이의 중앙값이 0이 되도록 내린다 → 모델 아래쪽 치마는 땅에 묻힘.
///       파낸 뒤 실제 지면 메쉬로 다시 재서 중앙값이 0에 가까워질 때까지 몇 번 맞춘다
///     · 강바닥 파기: 웅덩이 윗면(둘레·수면)이 보이도록, 그 아래 강바닥 정점을 윗면보다 조금 낮게 내린다(Assets/Map/RiverbedMesh.asset).
///       매번 원래 높이로 되돌린 뒤 파므로 다시 실행해도 같다. Build Map을 다시 돌리면 그 안에서 다시 맞춘다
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
    public const float PlaceZ = 170f;       // 맵(z −15 ~ 355) 중앙. SalmonMapBuilder가 이 주변 강바닥 요철을 평평하게 한다
    private const int OutlineRays = 180;     // 바깥 테두리 높이를 재는 방향 수(2°마다)
    private const float CarveMargin = .05f;  // 판 강바닥이 웅덩이 윗면보다 낮은 정도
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
            Transform spawn = CreateSpawnPoint(root.transform, out Collider waterCol);
            var burst = CreateEggBurst(root.transform);

            var pool = root.AddComponent<GoalPool>();
            var so = new SerializedObject(pool);
            so.FindProperty("eggBurst").objectReferenceValue = burst;
            so.FindProperty("spawnPoint").objectReferenceValue = spawn;
            so.FindProperty("waterSurface").objectReferenceValue = waterCol;
            so.ApplyModifiedPropertiesWithoutUndo();

            if (!AssetDatabase.IsValidFolder(PrefabDir)) AssetDatabase.CreateFolder("Assets", "Prefabs");
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        }
        finally { Object.DestroyImmediate(root); }

        AssetDatabase.SaveAssets();
        Debug.Log($"[GoalPool] 프리팹 생성: {PrefabPath}");
    }

    /// 수면 판 범위의 가운데, 윗면 높이에 SpawnPoint를 만든다. 그 자리 위에서 내려다본 가장 위 면이 수면이 아니면 경고
    private static Transform CreateSpawnPoint(Transform root, out Collider water)
    {
        water = null;
        foreach (var c in root.GetComponentsInChildren<Collider>())
            if (c.name.ToLowerInvariant().Contains("water")) { water = c; break; }
        var t = new GameObject("SpawnPoint").transform;
        t.SetParent(root, false);
        if (!water) { Debug.LogWarning("[GoalPool] 수면(water) 콜라이더 없음: SpawnPoint를 루트에 둡니다"); return t; }
        Physics.SyncTransforms();
        Bounds b = water.bounds;   // 루트가 원점·회전 없음이라 월드 = 로컬
        Vector3 p = new Vector3(b.center.x, b.max.y, b.center.z);
        if (water.Raycast(new Ray(p + Vector3.up * 10f, Vector3.down), out RaycastHit hit, 20f)) p.y = hit.point.y;
        else Debug.LogWarning("[GoalPool] 수면 범위 가운데가 수면 위가 아닙니다. SpawnPoint 위치를 확인하세요");
        foreach (var c in root.GetComponentsInChildren<Collider>())
            if (c != water && c.Raycast(new Ray(p + Vector3.up * 10f, Vector3.down), out RaycastHit other, 20f) && other.point.y > p.y + .01f)
                Debug.LogWarning($"[GoalPool] SpawnPoint 위에 {c.name}가 있습니다. 위치를 확인하세요");
        t.localPosition = p;
        return t;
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

    /// 기존 GoalPool을 지우고 맵 중앙의 강바닥 중심선에 다시 놓은 뒤(지면에 묻기) GameManager·카메라를 연결한다
    private static Vector3 PlacePool(UnityEngine.SceneManagement.Scene scene, GameManager gm)
    {
        foreach (var go in scene.GetRootGameObjects()) if (go.name == "GoalPool") Object.DestroyImmediate(go);
        var poolGo = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath), scene);
        poolGo.name = "GoalPool";
        poolGo.transform.SetPositionAndRotation(new Vector3(SalmonMapBuilder.CenterX(PlaceZ), 0f, PlaceZ), Quaternion.identity);
        FitToGround(poolGo);
        Vector3 pos = poolGo.transform.position;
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
    /// 물웅덩이를 지면에 묻는다. 루트 높이를 정한 뒤 그 아래 강바닥을 판다. SalmonMapBuilder.Build 도 지형을 만든 뒤 부른다
    public static void FitToGround(GameObject pool)
    {
        var rim = new List<Collider>(); var surface = new List<Collider>();
        foreach (var c in pool.GetComponentsInChildren<MeshCollider>())
        {
            string n = c.name.ToLowerInvariant();
            if (n.Contains("rock")) continue;            // 바위는 둘레 위에 얹힌 것. 높이·파기 기준에서 뺀다
            surface.Add(c);
            if (!n.Contains("water")) rim.Add(c);
        }
        if (rim.Count == 0) { Debug.LogError("[GoalPool] 둘레(terrain) 콜라이더 없음"); return; }

        Transform t = pool.transform;
        Vector3 pos = t.position; pos.y = 0f; t.SetPositionAndRotation(pos, Quaternion.identity);
        Physics.SyncTransforms();
        Bounds b = Bounds(surface);
        float reach = Mathf.Max(b.extents.x, b.extents.z) + 1f;

        // 1) 기울기: 바깥 테두리 점 아래 원래 지면에 평면 y = a + bx·dx + bz·dz 를 맞춘다
        var edge = Outline(rim, pos, reach);
        if (edge.Count < 3) { Debug.LogError("[GoalPool] 둘레 윗면을 찾지 못함"); return; }
        FitPlane(edge, pos, out float gx, out float gz);
        t.rotation = Quaternion.FromToRotation(Vector3.up, new Vector3(-gx, 1f, -gz).normalized);
        Physics.SyncTransforms();

        // 2) 높이: 바깥 테두리 − 원래 지면의 중앙값이 0이 되게
        pos.y = -MedianStep(Outline(rim, pos, reach), SalmonMapBuilder.GroundHeight);
        t.position = pos; Physics.SyncTransforms();

        // 3) 파기 → 파낸 실제 지면으로 다시 재서 맞춘다(정점 사이 보간 때문에 테두리 바로 앞 지면이 조금 낮아짐)
        var terrainCol = GameObject.Find("World/Terrain")?.GetComponent<MeshCollider>();
        System.Func<float, float, float> meshGround = (x, z) =>
            terrainCol.Raycast(new Ray(new Vector3(x, 500f, z), Vector3.down), out RaycastHit h, 1000f) ? h.point.y : SalmonMapBuilder.GroundHeight(x, z);
        float m = 0f;
        for (int i = 0; i < 5; i++)
        {
            CarveGround(surface, Bounds(surface));
            if (!terrainCol) break;
            m = MedianStep(Outline(rim, pos, reach), meshGround);
            if (Mathf.Abs(m) < .01f || i == 4) break;
            pos.y -= m; t.position = pos; Physics.SyncTransforms();
        }
        Debug.Log($"[GoalPool] 지면에 묻기: 루트 y {pos.y:0.00}, 기울기 {Vector3.Angle(Vector3.up, t.up):0.00}°, 바깥 테두리 − 지면 중앙값 {m:0.00} m");
    }

    /// 중심에서 바깥으로 OutlineRays 방향마다 둘레 윗면이 끝나는 점(바깥 테두리)
    private static List<Vector3> Outline(List<Collider> rim, Vector3 center, float reach)
    {
        var pts = new List<Vector3>();
        for (int k = 0; k < OutlineRays; k++)
        {
            float a = k * 2f * Mathf.PI / OutlineRays; bool found = false; Vector3 last = Vector3.zero;
            Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            for (float d = 0f; d < reach; d += .05f)
            {
                Vector3 p = center + dir * d;
                if (TopSurface(rim, p.x, p.z, out float y)) { last = new Vector3(p.x, y, p.z); found = true; }
            }
            if (found) pts.Add(last);
        }
        return pts;
    }

    private static float MedianStep(List<Vector3> edge, System.Func<float, float, float> ground)
    {
        var rel = new List<float>();
        foreach (var p in edge) rel.Add(p.y - ground(p.x, p.z));
        rel.Sort();
        return rel.Count > 0 ? rel[rel.Count / 2] : 0f;
    }

    /// 점들 아래 원래 지면 높이에 평면 y = a + gx·(x−cx) + gz·(z−cz) 를 최소제곱으로 맞춘 기울기
    private static void FitPlane(List<Vector3> pts, Vector3 c, out float gx, out float gz)
    {
        double sxx = 0, sxz = 0, szz = 0, sxy = 0, szy = 0, sx = 0, sz = 0, sy = 0; int n = pts.Count;
        foreach (var p in pts)
        {
            double x = p.x - c.x, z = p.z - c.z, y = SalmonMapBuilder.GroundHeight(p.x, p.z);
            sx += x; sz += z; sy += y; sxx += x * x; sxz += x * z; szz += z * z; sxy += x * y; szy += z * y;
        }
        // 평균을 빼서 a를 없앤 2×2 정규방정식
        double mx = sx / n, mz = sz / n, my = sy / n;
        double cxx = sxx - n * mx * mx, cxz = sxz - n * mx * mz, czz = szz - n * mz * mz, cxy = sxy - n * mx * my, czy = szy - n * mz * my;
        double det = cxx * czz - cxz * cxz;
        if (System.Math.Abs(det) < 1e-9) { gx = gz = 0f; return; }
        gx = (float)((cxy * czz - czy * cxz) / det); gz = (float)((czy * cxx - cxy * cxz) / det);
    }

    /// 강바닥 정점을 원래 높이로 되돌린 뒤, 웅덩이 윗면(위를 향한 면) 바로 아래에 있는 정점만 윗면보다 CarveMargin 낮게 내린다.
    /// 깊이는 정점 사이(0.75 × 1 m)에서 지면이 윗면을 뚫지 않도록 주변 ±0.5 m 윗면 중 가장 낮은 높이 기준.
    /// 테두리 바깥(치마 위) 정점은 건드리지 않는다 — 테두리 바로 바깥 땅이 꺼지면 단차가 다시 생긴다.
    /// 단, 둘레가 물까지 파인 홈처럼 주변 ±0.5 m에 수면이 보이는 정점은 판다(땅이 수면을 덮지 않게)
    private static void CarveGround(List<Collider> surface, Bounds b)
    {
        var terrain = GameObject.Find("World/Terrain");
        var mf = terrain ? terrain.GetComponent<MeshFilter>() : null;
        if (!mf || !mf.sharedMesh) { Debug.LogWarning("[GoalPool] World/Terrain 없음: 강바닥을 파지 않습니다. Salmon > Build Map 먼저 실행 필요"); return; }
        Mesh mesh = mf.sharedMesh; Transform t = terrain.transform;
        Vector3[] verts = mesh.vertices; int carved = 0;
        for (int i = 0; i < verts.Length; i++)
        {
            Vector3 w = t.TransformPoint(verts[i]);
            w.y = SalmonMapBuilder.GroundHeight(w.x, w.z);   // 원래 높이(다시 실행해도 같은 결과)
            if (w.x > b.min.x - .5f && w.x < b.max.x + .5f && w.z > b.min.z - .5f && w.z < b.max.z + .5f)
            {
                bool under = TopSurface(surface, w.x, w.z, out _, out _), nearWater = false;
                float lowest = float.MaxValue;
                for (float dx = -.5f; dx <= .5f; dx += .25f)
                    for (float dz = -.5f; dz <= .5f; dz += .25f)
                        if (TopSurface(surface, w.x + dx, w.z + dz, out float y, out Collider top))
                        {
                            lowest = Mathf.Min(lowest, y);
                            if (top.name.ToLowerInvariant().Contains("water")) nearWater = true;
                        }
                if ((under || nearWater) && lowest < float.MaxValue && w.y > lowest - CarveMargin) { w.y = lowest - CarveMargin; carved++; }
            }
            verts[i] = t.InverseTransformPoint(w);
        }
        mesh.vertices = verts; mesh.RecalculateNormals(); mesh.RecalculateBounds();
        var mc = terrain.GetComponent<MeshCollider>();
        if (mc) { mc.sharedMesh = null; mc.sharedMesh = mesh; }
        EditorUtility.SetDirty(mesh); AssetDatabase.SaveAssets();
        Physics.SyncTransforms();
        Debug.Log($"[GoalPool] 강바닥 파기: 정점 {carved}개");
    }

    /// (x, z)에서 위에서 내려다본 가장 위의 면이 위를 향한 면(경사 60° 미만)이면 그 높이. 옆면(치마)이나 빈 곳이면 false
    private static bool TopSurface(List<Collider> cols, float x, float z, out float y) => TopSurface(cols, x, z, out y, out _);

    private static bool TopSurface(List<Collider> cols, float x, float z, out float y, out Collider top)
    {
        y = 0f; top = null; Vector3 normal = Vector3.zero;
        var ray = new Ray(new Vector3(x, 500f, z), Vector3.down);
        foreach (var c in cols)
            if (c.Raycast(ray, out RaycastHit hit, 1000f) && (!top || hit.point.y > y)) { y = hit.point.y; normal = hit.normal; top = c; }
        return top && normal.y > .5f;
    }

    private static Bounds Bounds(List<Collider> cols)
    {
        Bounds b = cols[0].bounds;
        foreach (var c in cols) b.Encapsulate(c.bounds);
        return b;
    }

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
        titleButton = NewButton("TitleButton", row.transform, font, "메인화면", gm.GoToTitle);   // 기획서 "바탕화면" → 12.23 요청으로 "메인화면"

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
