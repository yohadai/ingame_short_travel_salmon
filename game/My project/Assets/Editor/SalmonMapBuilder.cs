using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// 메뉴 [Salmon > Build Map] : 기획서(3.7 월드/맵, 2.1 밸런스 메모) 기준으로 Main.unity 에 지형(땅)만 생성한다.
///
/// 메마른 강바닥 트랙(+Z 방향 약 370m): 강바닥(폭 14m) + 양옆 둑(경사 약 31°, 기획서 35° 이하) + 바깥 절벽(맵 이탈 방지).
/// 시작 구간(태초마을)과 산란지 자리 주변은 평평하고, 상류로 갈수록 완만하게 오르막이다.
/// 길이 370m 는 2.1절 메모(더블점프 100회 ≈ 186m 가 맵의 약 1/2)를 따른다.
///
/// 다시 실행하면 World 루트(와 기존 평면 Ground)만 지우고 재생성한다.
/// 머티리얼은 현재 활성 렌더 파이프라인에 맞는 셰이더(URP Lit / Standard)를 사용한다.
/// </summary>
public static class SalmonMapBuilder
{
    private const string ScenePath = "Assets/Scenes/Main.unity";
    private const string AssetDir = "Assets/Map";
    private static readonly string[] GeneratedRoots = { "World", "Ground" };

    // ── 트랙 형태 ──
    private const float StartZ = -15f, Length = 370f;           // z: -15 ~ 355
    private const float FloorHalf = 7f;                          // 강바닥 반폭
    private const float BankWidth = 5f, BankHeight = 3f;         // 둑
    private const float CliffWidth = 3f, CliffHeight = 5f;       // 바깥 절벽
    private const float SafeEnd = 25f;                           // 태초마을: 평평한 시작 구간
    private const int Seed = 2026;
    private static float GoalZ => StartZ + Length - 20f;         // 335, 산란지(GoalPool) 자리 — 주변을 평평하게

    private const int LGround = 6;

    [MenuItem("Salmon/Build Map")]
    public static void BuildMenu()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Build();
    }

    /// batchmode: Unity -batchmode -quit -projectPath ... -executeMethod SalmonMapBuilder.Build
    public static void Build()
    {
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        foreach (var go in scene.GetRootGameObjects())
            if (System.Array.IndexOf(GeneratedRoots, go.name) >= 0) Object.DestroyImmediate(go);

        if (!AssetDatabase.IsValidFolder(AssetDir)) AssetDatabase.CreateFolder("Assets", "Map");
        var world = new GameObject("World").transform;
        BuildTerrain(world, CreateDirtMaterial());

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log($"[SalmonMap] 생성 완료: 길이 {Length}m");
    }

    // ───────────────────────── 지형 ─────────────────────────

    /// 트랙 중심선 x (시작 구간은 직선, 이후 완만하게 구불구불. 카메라가 +Z 고정이므로 진폭은 작게)
    private static float CenterX(float z)
    {
        float t = Mathf.Clamp01((z - SafeEnd) / 25f);
        return t * (Mathf.Sin(z * 0.022f) * 5f + Mathf.Sin(z * 0.057f + 1.3f) * 2f);
    }

    /// 강바닥 높이: 작은 요철 + 끝으로 갈수록 완만한 오르막(상류로 거슬러 오름, 335m 에서 약 +3.8m)
    private static float FloorY(float x, float z)
    {
        float t = Mathf.Clamp01((z - SafeEnd) / 10f);
        float n = Mathf.PerlinNoise(x * 0.15f + 100f, z * 0.08f + 100f) - 0.5f;
        n *= Mathf.Clamp01((Mathf.Abs(z - GoalZ) - 6f) / 8f);   // 산란지 자리 주변은 평평하게
        float slope = Mathf.Max(0f, z - SafeEnd) * 0.012f;
        return t * (n * 0.4f + slope);
    }

    /// 둑·절벽까지 포함한 지형 높이
    private static float HeightAt(float x, float z)
    {
        float local = Mathf.Abs(x - CenterX(z));
        float y = FloorY(x, z);
        float bankT = Mathf.InverseLerp(FloorHalf, FloorHalf + BankWidth, local);
        if (bankT > 0f) y += Mathf.SmoothStep(0f, 1f, bankT) * (BankHeight + Mathf.PerlinNoise(x * 0.2f, z * 0.2f) * 0.8f);
        float cliffT = Mathf.InverseLerp(FloorHalf + BankWidth, FloorHalf + BankWidth + CliffWidth, local);
        if (cliffT > 0f) y += cliffT * CliffHeight;
        return y;
    }

    private static void BuildTerrain(Transform world, Material mat)
    {
        const int across = 41;
        int along = Mathf.CeilToInt(Length) + 1;  // 1m 간격
        float half = FloorHalf + BankWidth + CliffWidth;

        var verts = new Vector3[across * along];
        var uvs = new Vector2[verts.Length];
        for (int j = 0; j < along; j++)
        {
            float z = StartZ + j * (Length / (along - 1));
            float cx = CenterX(z);
            for (int i = 0; i < across; i++)
            {
                float local = Mathf.Lerp(-half, half, i / (float)(across - 1));
                float x = cx + local;
                verts[j * across + i] = new Vector3(x, HeightAt(x, z), z);
                uvs[j * across + i] = new Vector2(local / 4f, z / 4f);
            }
        }
        var tris = new int[(across - 1) * (along - 1) * 6];
        int k = 0;
        for (int j = 0; j < along - 1; j++)
            for (int i = 0; i < across - 1; i++)
            {
                int a = j * across + i, b = a + 1, c = a + across, d = c + 1;
                tris[k++] = a; tris[k++] = c; tris[k++] = b;
                tris[k++] = b; tris[k++] = c; tris[k++] = d;
            }
        var mesh = new Mesh { name = "RiverbedMesh", indexFormat = IndexFormat.UInt32, vertices = verts, uv = uvs, triangles = tris };
        mesh.RecalculateNormals(); mesh.RecalculateBounds();
        string path = $"{AssetDir}/RiverbedMesh.asset";
        AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(mesh, path);

        var go = new GameObject("Terrain");
        go.layer = LGround; go.isStatic = true;
        go.transform.SetParent(world, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        go.AddComponent<MeshCollider>().sharedMesh = mesh;
    }

    // ───────────────────────── 머티리얼 ─────────────────────────

    /// 현재 파이프라인에 맞는 셰이더로 흙 머티리얼 생성 (파이프라인과 맞지 않는 셰이더는 분홍색이 됨)
    private static Material CreateDirtMaterial()
    {
        string path = $"{AssetDir}/Riverbed.mat";
        var tex = CreateNoiseTexture("RiverbedNoise", new Color(0.55f, 0.42f, 0.29f), new Color(0.40f, 0.30f, 0.20f));
        var shader = GraphicsSettings.currentRenderPipeline != null ? Shader.Find("Universal Render Pipeline/Lit") : Shader.Find("Standard");
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!mat) { mat = new Material(shader); AssetDatabase.CreateAsset(mat, path); }
        else if (mat.shader != shader) mat.shader = shader;
        mat.SetColor("_BaseColor", Color.white); mat.SetColor("_Color", Color.white);
        mat.SetFloat("_Smoothness", 0.05f); mat.SetFloat("_Glossiness", 0.05f);
        mat.SetTexture("_BaseMap", tex); mat.SetTexture("_MainTex", tex);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    /// 이음매 없이 타일링되는 흙 노이즈 텍스처
    private static Texture2D CreateNoiseTexture(string name, Color a, Color b)
    {
        string path = $"{AssetDir}/{name}.png";
        const int size = 256;
        var r = new System.Random(Seed);
        int[] periods = { 8, 16, 32, 64 };
        float[] weights = { 0.45f, 0.25f, 0.15f, 0.15f };
        var grids = new float[periods.Length][];
        for (int o = 0; o < periods.Length; o++)
        {
            grids[o] = new float[periods[o] * periods[o]];
            for (int i = 0; i < grids[o].Length; i++) grids[o][i] = (float)r.NextDouble();
        }
        var tex = new Texture2D(size, size, TextureFormat.RGB24, false);
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float n = 0f;
                for (int o = 0; o < periods.Length; o++)
                {
                    int p = periods[o];
                    float gx = x * p / (float)size, gy = y * p / (float)size;
                    int x0 = (int)gx, y0 = (int)gy, x1 = (x0 + 1) % p, y1 = (y0 + 1) % p;
                    float tx = Mathf.SmoothStep(0f, 1f, gx - x0), ty = Mathf.SmoothStep(0f, 1f, gy - y0);
                    float[] g = grids[o];
                    n += Mathf.Lerp(Mathf.Lerp(g[y0 * p + x0], g[y0 * p + x1], tx), Mathf.Lerp(g[y1 * p + x0], g[y1 * p + x1], tx), ty) * weights[o];
                }
                n = Mathf.Clamp01(n + (float)(r.NextDouble() - 0.5) * 0.2f);
                tex.SetPixel(x, y, Color.Lerp(a, b, n));
            }
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.wrapMode = TextureWrapMode.Repeat;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }
}
