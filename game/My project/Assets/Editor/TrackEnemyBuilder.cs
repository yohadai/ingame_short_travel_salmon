using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// [Salmon > Place Track Enemies] : Main.unity 트랙에 곰·낚시꾼을 배치 목록(TrackEnemyLayout.asset)대로 놓는다 (12.17 회의 B).
///   · 위치 : (z, 중심선에서 좌우 거리). 그 자리 강 중심선의 진행 방향 기준으로 + 오른쪽 / − 왼쪽. 높이는 강바닥(Ground)에 맞춘다
///   · 방향 : 곰은 그 자리 강 진행 방향(연어에게 등을 보임, 곰 기획서),
///            낚시꾼은 길과 직각으로 강 안쪽을 본다(낚시꾼 기획서). 오른쪽(+)에 있으면 왼쪽을, 왼쪽(−)에 있으면 오른쪽을 본다
///   · 크기 : 목록의 scale (x·y·z 같게, 12.28 회의 기본 2). 0 이하면 1
///   · 씬   : TrackEnemies 루트 아래에 프리팹 인스턴스로 놓는다. 다시 실행하면 TrackEnemies를 지우고 새로 놓는다.
///            테스트용 Bear_Test·Fisherman_Test도 지운다
/// [Salmon > Edit Track Enemy Layout] : 배치 목록 에셋을 선택한다(인스펙터에서 숫자 수정 → Place Track Enemies).
/// 목록이 없으면 가이드라인 추천 초안(곰 6, 낚시꾼 3)으로 만든다. Build Map으로 지형을 다시 만들었으면 이 메뉴도 다시 실행.
/// batchmode: ... -executeMethod TrackEnemyBuilder.Place
/// </summary>
public static class TrackEnemyBuilder
{
    private const string ScenePath = "Assets/Scenes/Main.unity";
    private const string LayoutPath = "Assets/Map/TrackEnemyLayout.asset";
    private const string BearPrefabPath = "Assets/Prefabs/Bear.prefab";
    private const string FishermanPrefabPath = "Assets/Prefabs/Fisherman.prefab";
    private const string RootName = "TrackEnemies";
    private static readonly string[] TestNames = { "Bear_Test", "Fisherman_Test" };

    [MenuItem("Salmon/Place Track Enemies")]
    public static void PlaceMenu()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Place();
    }

    [MenuItem("Salmon/Edit Track Enemy Layout")]
    public static void EditLayoutMenu()
    {
        Selection.activeObject = LoadOrCreateLayout();
        EditorGUIUtility.PingObject(Selection.activeObject);
    }

    public static void Place()
    {
        var layout = LoadOrCreateLayout();
        var bear = AssetDatabase.LoadAssetAtPath<GameObject>(BearPrefabPath);
        var fisherman = AssetDatabase.LoadAssetAtPath<GameObject>(FishermanPrefabPath);
        if (!bear || !fisherman) { Debug.LogError("[TrackEnemies] Bear/Fisherman 프리팹이 없습니다. Build Bear Prefab, Build Fisherman Prefab 먼저 실행"); return; }

        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        foreach (var go in scene.GetRootGameObjects())
            if (go.name == RootName || System.Array.IndexOf(TestNames, go.name) >= 0) Object.DestroyImmediate(go);

        var root = new GameObject(RootName).transform;
        Physics.SyncTransforms();
        foreach (var e in layout.entries)
        {
            Vector3 forward = Forward(e.z), right = Vector3.Cross(Vector3.up, forward);
            Vector3 pos = new Vector3(RiverPath.CenterX(e.z), 0f, e.z) + right * e.side;
            pos.y = GroundY(pos);
            Quaternion rot = e.kind == TrackEnemyLayout.Kind.Bear
                ? Quaternion.LookRotation(forward)
                : Quaternion.LookRotation(e.side >= 0f ? -right : right);

            var go = (GameObject)PrefabUtility.InstantiatePrefab(e.kind == TrackEnemyLayout.Kind.Bear ? bear : fisherman, scene);
            go.name = string.IsNullOrEmpty(e.name) ? e.kind.ToString() : e.name;
            go.transform.SetParent(root, false);
            go.transform.SetPositionAndRotation(pos, rot);
            go.transform.localScale = Vector3.one * (e.scale > 0f ? e.scale : 1f);
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log($"[TrackEnemies] {layout.entries.Count}개 배치 (목록: {LayoutPath})");
    }

    /// 그 자리 강 중심선의 진행 방향(수평)
    public static Vector3 Forward(float z)
    {
        const float h = .5f;
        return new Vector3(RiverPath.CenterX(z + h) - RiverPath.CenterX(z - h), 0f, 2f * h).normalized;
    }

    private static float GroundY(Vector3 p)
    {
        if (Physics.Raycast(p + Vector3.up * 50f, Vector3.down, out RaycastHit hit, 100f, LayerMask.GetMask("Ground"), QueryTriggerInteraction.Ignore))
            return hit.point.y;
        return SalmonMapBuilder.GroundHeight(p.x, p.z);
    }

    private static TrackEnemyLayout LoadOrCreateLayout()
    {
        var layout = AssetDatabase.LoadAssetAtPath<TrackEnemyLayout>(LayoutPath);
        if (layout) return layout;
        layout = ScriptableObject.CreateInstance<TrackEnemyLayout>();
        layout.entries = TrackEnemyLayout.Draft();
        AssetDatabase.CreateAsset(layout, LayoutPath);
        AssetDatabase.SaveAssets();
        Debug.Log($"[TrackEnemies] 배치 목록 생성(가이드라인 추천 초안): {LayoutPath}");
        return layout;
    }
}
