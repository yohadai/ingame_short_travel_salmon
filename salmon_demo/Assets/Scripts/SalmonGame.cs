using System.Collections.Generic;
using UnityEngine;

// Entry point for the demo. Press Play in any scene: this builds the river, the salmon,
// the bear and the camera from code, then runs the game loop and the IMGUI HUD.
public class SalmonGame : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (FindObjectOfType<SalmonGame>() == null) new GameObject("SalmonGame").AddComponent<SalmonGame>();
    }

    // ---- Course layout (bed-top heights along +Z) ----
    const float Depth = 0.6f;
    const float BankHeight = 3.2f;
    const float StartZ = -3f;
    const float GoalZ = 80f;

    struct Section { public float z0, y0, z1, y1, width; }
    readonly List<Section> sections = new List<Section>();

    static readonly Vector3 SpawnPos = new Vector3(0f, 0.45f, StartZ);

    enum Phase { Title, Playing, Won, Landed }
    Phase phase = Phase.Title;

    SalmonController salmon;
    BearAI bear;
    FollowCamera cam;
    Transform level;
    Texture2D titleTex;

    float playTime;
    int falls;
    float peakZ, bestZ;
    float recordZ = StartZ; // best across retries, so the game-over screen can rub it in
    string landLine;
    float nextFlop;

    string bigText, bigSub;
    float bigUntil;
    string toastText;
    float toastUntil;

    static readonly string[] FallLines =
    {
        "연어는 원래 이렇게 돌아가는 거야.",
        "상류는 저쪽이야. 반대쪽 말고.",
        "괜찮아. 바다에서 다시 시작하면 돼.",
        "그래도 아까보단 멀리 갔잖아?",
        "물살은 너를 미워하지 않아. 그냥 신경을 안 쓸 뿐.",
        "시시포스도 이 정도는 웃으면서 했대.",
        "채팅창이 지금 아주 신났어.",
    };

    static readonly string[] LandLines =
    {
        "연어는 육지에서 숨 못 쉬어. 상식이야.",
        "축하해! 강을 탈출한 최초의 연어야. 근데 그게 목표가 아니었어.",
        "날개 달린 줄 알았지?",
        "A, D 연타한 거 다 봤어.",
        "육지 생활 0.5초 만에 종료.",
        "이 정도면 연어가 아니라 날치야.",
        "곰이 이제 손도 안 대고 연어를 먹게 됐네.",
        "여기서 포기하면 채팅창이 제일 좋아할 거야.",
        "강은 바로 옆에 있었어. 1미터 옆에.",
        "연어 회귀 본능: 0점.",
    };

    static readonly string[] BearLines =
    {
        "곰: 아, 아깝다. 다음엔 먹는다.",
        "곰: 어딜 감히.",
        "곰: 연어 한 마리 반송입니다~",
        "곰: 응~ 못 지나가~",
    };

    // ------------------------------------------------------------------ setup

    void Start()
    {
#if !UNITY_EDITOR
        // Always start fullscreen at the monitor's resolution, whatever window size a previous run saved.
        var res = Screen.currentResolution;
        Screen.SetResolution(res.width, res.height, FullScreenMode.FullScreenWindow);
#endif
        titleTex = Art.Tex("title");
        SetupWorld();
        BuildLevel();
        salmon = BuildSalmon();
        salmon.inputEnabled = false;
        salmon.Feedback += msg => Toast(msg);
        salmon.Landed += OnLanded;
        bear = BuildBear(new Vector3(0f, 11.1f, 73.6f), 3f);
        bear.Hit += () => Big("퍽!", BearLines[Random.Range(0, BearLines.Length)]);
        SetupCamera();
        ResetRun();
    }

    void SetupWorld()
    {
        var sun = FindObjectOfType<Light>();
        if (sun == null || sun.type != LightType.Directional)
        {
            sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
        }
        sun.transform.rotation = Quaternion.Euler(48f, -35f, 0f);
        sun.intensity = 1.15f;
        sun.color = new Color(1f, 0.96f, 0.88f);
        sun.shadows = LightShadows.Soft;
        QualitySettings.shadowDistance = 90f;

        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = new Color(0.68f, 0.8f, 0.9f);
        RenderSettings.fogStartDistance = 40f;
        RenderSettings.fogEndDistance = 220f;
    }

    void SetupCamera()
    {
        var c = Camera.main;
        if (c == null)
        {
            c = new GameObject("Main Camera").AddComponent<Camera>();
            c.tag = "MainCamera";
        }
        c.fieldOfView = 60f;
        c.nearClipPlane = 0.1f;
        c.farClipPlane = 500f;
        if (!c.TryGetComponent(out cam)) cam = c.gameObject.AddComponent<FollowCamera>();
        cam.target = salmon.transform;
        cam.overview = true;
    }

    // ------------------------------------------------------------------ level

    void BuildLevel()
    {
        level = new GameObject("Level").transform;

        Art.Prim(PrimitiveType.Plane, "Ground", level, new Vector3(0f, -2f, 60f), new Vector3(60f, 1f, 60f),
            Art.Opaque(new Color(0.75f, 0.85f, 0.7f), "grass", new Vector2(120f, 120f)), true).AddComponent<Land>();

        River("StartPool", -17f, 0f, 6f, 0f, 11f, 0.6f);
        var lower = River("LowerRun", 6f, 0f, 38f, 4f, 11f, 2.2f);
        Ledge(38f, 4f, 1.4f, 9f);
        var upper = River("UpperRun", 38f, 5.4f, 70f, 9.4f, 9f, 2.6f);
        Ledge(70f, 9.4f, 1.7f, 9f);
        var pool = River("SpawningPool", 70f, 11.1f, 90f, 11.1f, 9f, 0.6f);

        // Behind the start: a rock wall so the fish can't swim back to sea.
        Art.Prim(PrimitiveType.Cube, "StartWall", level, new Vector3(0f, 1f, -17.5f), new Vector3(40f, 8f, 1f),
            Art.Opaque(Color.white, "rock", new Vector2(10f, 2f)), true).AddComponent<Land>();

        // The sketch's box obstacle: a big boulder on the right of the first run.
        var rockMat = Art.Opaque(new Color(0.85f, 0.85f, 0.85f), "rock", Vector2.one);
        Art.Prim(PrimitiveType.Cube, "Boulder", lower, new Vector3(3f, 0.9f, -4f), new Vector3(2.4f, 2.2f, 2.4f), rockMat, true,
            new Vector3(0f, 22f, 0f));
        Art.Prim(PrimitiveType.Cube, "Boulder2", upper, new Vector3(-2.2f, 0.7f, 4f), new Vector3(1.6f, 1.6f, 1.6f), rockMat, true,
            new Vector3(10f, 40f, 0f));
        Art.Prim(PrimitiveType.Sphere, "Boulder3", upper, new Vector3(2.6f, 0.3f, -9f), new Vector3(1.6f, 1.2f, 1.6f), rockMat, true);

        // The little "ㅅ" mark: a rapids patch on the left that shoves you back hard.
        Rapids(lower, new Vector3(-3f, 0f, -8f), new Vector2(4f, 6f), 9f);
        Rapids(upper, new Vector3(2f, 0f, 2f), new Vector2(3.5f, 5f), 8f);

        // Debris tumbling over the top waterfall and down the upper run.
        var spawner = new GameObject("DebrisSpawner").AddComponent<DebrisSpawner>();
        spawner.transform.SetParent(level);
        spawner.transform.position = new Vector3(0f, BedY(70.5f) + 1.2f, 70.5f);
        spawner.halfWidth = 3f;

        // Spawning ground: a patch of eggs at the far end of the pool.
        var eggMat = Art.Opaque(new Color(1f, 0.45f, 0.2f), null, null, 0.9f);
        var eggs = Art.Pivot("Eggs", pool, Vector3.zero);
        for (int i = 0; i < 60; i++)
        {
            var p = new Vector3(Random.Range(-3.5f, 3.5f), 0.08f, Random.Range(1f, 9f));
            Art.Prim(PrimitiveType.Sphere, "Egg", eggs, p, Vector3.one * Random.Range(0.12f, 0.2f), eggMat);
        }
        Art.Prim(PrimitiveType.Cube, "EndCliff", level, new Vector3(0f, 14f, 90.5f), new Vector3(60f, 14f, 1f),
            Art.Opaque(Color.white, "rock", new Vector2(10f, 3f)), true);

        Scenery();
    }

    // A straight (possibly sloped) river stretch from (z0,y0) to (z1,y1), bed-top heights.
    Transform River(string name, float z0, float y0, float z1, float y1, float width, float flow)
    {
        sections.Add(new Section { z0 = z0, y0 = y0, z1 = z1, y1 = y1, width = width });

        float dz = z1 - z0, dy = y1 - y0;
        float len = Mathf.Sqrt(dz * dz + dy * dy);
        float pitch = Mathf.Atan2(dy, dz) * Mathf.Rad2Deg;

        var root = new GameObject(name).transform;
        root.SetParent(level);
        root.position = new Vector3(0f, (y0 + y1) * 0.5f, (z0 + z1) * 0.5f);
        root.rotation = Quaternion.Euler(-pitch, 0f, 0f);

        const float bedThick = 8f;
        const float hillWidth = 40f;
        float half = width * 0.5f;

        Art.Prim(PrimitiveType.Cube, "Bed", root, new Vector3(0f, -bedThick * 0.5f, 0f), new Vector3(width + 2f, bedThick, len + 0.05f),
            Art.Opaque(Color.white, "riverbed", new Vector2(width / 3f, len / 3f)), true);

        var rock = Art.Opaque(new Color(0.9f, 0.9f, 0.9f), "rock", new Vector2(len / 4f, 1.5f));
        var grass = Art.Opaque(Color.white, "grass", new Vector2(hillWidth / 6f, len / 6f));
        for (int s = -1; s <= 1; s += 2)
        {
            Art.Prim(PrimitiveType.Cube, "Bank", root, new Vector3(s * (half + 0.5f), (BankHeight - 0.05f - 3f) * 0.5f, 0f),
                new Vector3(1f, BankHeight - 0.05f + 3f, len + 0.05f), rock, true).AddComponent<Land>();
            Art.Prim(PrimitiveType.Cube, "Hill", root, new Vector3(s * (half + 1f + hillWidth * 0.5f), (BankHeight - bedThick) * 0.5f, 0f),
                new Vector3(hillWidth, BankHeight + bedThick, len + 0.05f), grass, true).AddComponent<Land>();
        }

        var water = Art.Prim(PrimitiveType.Quad, "Water", root, new Vector3(0f, Depth, 0f), new Vector3(width, len, 1f),
            Art.Fade(new Color(1f, 1f, 1f, 0.6f), "water", new Vector2(width / 5f, len / 5f)), false, new Vector3(90f, 0f, 0f));
        water.AddComponent<TextureScroller>().speed = new Vector2(0f, flow * 0.12f);

        var zone = new GameObject("WaterZone").AddComponent<BoxCollider>();
        zone.transform.SetParent(root, false);
        zone.transform.localPosition = new Vector3(0f, Depth * 0.5f - 0.3f, 0f);
        zone.size = new Vector3(width, Depth + 0.6f, len);
        zone.gameObject.AddComponent<WaterZone>().flow = -root.forward * flow;

        return root;
    }

    // A waterfall step at z: the bed jumps from y up to y + rise.
    void Ledge(float z, float y, float rise, float upperWidth)
    {
        var root = Art.Pivot("Ledge", level, new Vector3(0f, y, z));
        Art.Prim(PrimitiveType.Cube, "Step", root, new Vector3(0f, (rise - 3f) * 0.5f, 1f), new Vector3(90f, rise + 3f, 2f),
            Art.Opaque(new Color(0.8f, 0.8f, 0.8f), "rock", new Vector2(30f, 1f)), true);

        float fallH = rise + Depth;
        var fall = Art.Prim(PrimitiveType.Quad, "Waterfall", root, new Vector3(0f, fallH * 0.5f, -0.04f), new Vector3(upperWidth, fallH, 1f),
            Art.Fade(new Color(0.85f, 0.95f, 1f, 0.85f), "foam", new Vector2(upperWidth / 3f, 1f)));
        fall.AddComponent<TextureScroller>().speed = new Vector2(0f, 1.6f);

        var lip = Art.Prim(PrimitiveType.Quad, "LipFoam", root, new Vector3(0f, Depth + 0.01f, -1.2f), new Vector3(upperWidth + 2f, 2.4f, 1f),
            Art.Fade(new Color(1f, 1f, 1f, 0.7f), "foam", new Vector2(3f, 1f)), false, new Vector3(90f, 0f, 0f));
        lip.AddComponent<TextureScroller>().speed = new Vector2(0.05f, 0.5f);

        // The falling sheet of water shoves anything inside it down and back.
        var push = new GameObject("WaterfallPush").AddComponent<BoxCollider>();
        push.transform.SetParent(root, false);
        push.transform.localPosition = new Vector3(0f, fallH * 0.5f + 0.4f, -0.6f);
        push.size = new Vector3(upperWidth, fallH + 0.8f, 1.2f);
        var wz = push.gameObject.AddComponent<WaterZone>();
        wz.isWater = false;
        wz.flow = new Vector3(0f, -2f, -4f);

        Splash(root, new Vector3(0f, Depth, -0.6f), upperWidth);
    }

    void Rapids(Transform section, Vector3 localPos, Vector2 size, float strength)
    {
        var foam = Art.Prim(PrimitiveType.Quad, "RapidsFoam", section, localPos + new Vector3(0f, Depth + 0.02f, 0f),
            new Vector3(size.x, size.y, 1f), Art.Fade(new Color(1f, 1f, 1f, 0.75f), "foam", new Vector2(2f, 1.5f)), false,
            new Vector3(90f, 0f, 0f));
        foam.AddComponent<TextureScroller>().speed = new Vector2(0.1f, 1.2f);

        var zone = new GameObject("Rapids").AddComponent<BoxCollider>();
        zone.transform.SetParent(section, false);
        zone.transform.localPosition = localPos + new Vector3(0f, Depth * 0.5f, 0f);
        zone.size = new Vector3(size.x, Depth + 0.4f, size.y);
        var wz = zone.gameObject.AddComponent<WaterZone>();
        wz.isWater = false;
        wz.flow = -section.forward * strength + Vector3.right * Random.Range(-2f, 2f);

        Splash(section, localPos + new Vector3(0f, Depth, 0f), size.x).transform.localScale = Vector3.one * 0.6f;
    }

    ParticleSystem Splash(Transform parent, Vector3 localPos, float width)
    {
        var go = new GameObject("Splash");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = Quaternion.Euler(-110f, 0f, 0f);
        var ps = go.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.startLifetime = 0.9f;
        main.startSpeed = new ParticleSystem.MinMaxCurve(2f, 4f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.3f, 0.8f);
        main.startColor = new Color(1f, 1f, 1f, 0.7f);
        main.gravityModifier = 0.8f;
        main.maxParticles = 300;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        var emission = ps.emission;
        emission.rateOverTime = width * 12f;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(width, 0.1f, 0.1f);
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var grad = new Gradient();
        grad.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0.8f, 0f), new GradientAlphaKey(0f, 1f) });
        col.color = grad;
        var shader = Shader.Find("Legacy Shaders/Particles/Alpha Blended");
        go.GetComponent<ParticleSystemRenderer>().sharedMaterial = shader != null
            ? new Material(shader) { mainTexture = Art.Tex("splash") }
            : Art.Fade(Color.white, "splash", Vector2.one, 0.2f);
        return ps;
    }

    void Scenery()
    {
        var trunk = Art.Opaque(new Color(0.45f, 0.3f, 0.2f), "wood", new Vector2(1f, 2f));
        var leaves = new[]
        {
            Art.Opaque(new Color(0.25f, 0.5f, 0.25f), "grass", Vector2.one),
            Art.Opaque(new Color(0.35f, 0.6f, 0.3f), "grass", Vector2.one),
            Art.Opaque(new Color(0.2f, 0.42f, 0.28f), "grass", Vector2.one),
        };
        var trees = Art.Pivot("Trees", level, Vector3.zero);
        foreach (var s in sections)
        {
            int count = Mathf.RoundToInt((s.z1 - s.z0) / 2.2f);
            for (int i = 0; i < count; i++)
            {
                float z = Random.Range(s.z0, s.z1);
                float side = Random.value < 0.5f ? -1f : 1f;
                float x = side * (s.width * 0.5f + Random.Range(2.5f, 16f));
                float y = BedY(z) + BankHeight;
                float h = Random.Range(2.5f, 5f);
                var t = Art.Pivot("Tree", trees, new Vector3(x, y, z));
                Art.Prim(PrimitiveType.Cylinder, "Trunk", t, new Vector3(0f, h * 0.5f, 0f), new Vector3(0.35f, h * 0.5f, 0.35f), trunk);
                var leaf = leaves[Random.Range(0, leaves.Length)];
                Art.Prim(PrimitiveType.Sphere, "Crown", t, new Vector3(0f, h, 0f), Vector3.one * Random.Range(2f, 3.2f), leaf);
                Art.Prim(PrimitiveType.Sphere, "Crown2", t, new Vector3(0.4f, h + 1.1f, 0.2f), Vector3.one * Random.Range(1.4f, 2.2f), leaf);
            }
        }

        var mountain = Art.Opaque(new Color(0.55f, 0.6f, 0.7f), "rock", new Vector2(4f, 4f));
        var snow = Art.Opaque(new Color(0.95f, 0.97f, 1f), null);
        var range = Art.Pivot("Mountains", level, Vector3.zero);
        for (int i = 0; i < 14; i++)
        {
            float x = Mathf.Lerp(-140f, 140f, i / 13f) + Random.Range(-10f, 10f);
            float z = Random.Range(150f, 230f) - Mathf.Abs(x) * 0.25f;
            float size = Random.Range(45f, 85f);
            var m = Art.Pivot("Peak", range, new Vector3(x, -size * 0.25f, z));
            m.rotation = Quaternion.Euler(-35.26f, Random.Range(0f, 90f), 45f); // cube corner pointing up
            Art.Prim(PrimitiveType.Cube, "Rock", m, Vector3.zero, Vector3.one * size, mountain);
            Art.Prim(PrimitiveType.Cube, "Snow", m, Vector3.one * size * 0.36f, Vector3.one * size * 0.3f, snow);
        }
    }

    float BedY(float z)
    {
        foreach (var s in sections)
            if (z >= s.z0 && z <= s.z1) return Mathf.Lerp(s.y0, s.y1, (z - s.z0) / (s.z1 - s.z0));
        return 0f;
    }

    // ------------------------------------------------------------------ characters

    SalmonController BuildSalmon()
    {
        var go = new GameObject("Salmon");
        go.transform.position = SpawnPos;
        var col = go.AddComponent<CapsuleCollider>();
        col.direction = 2;
        col.radius = 0.24f;
        col.height = 1.25f;
        col.material = new PhysicMaterial("Slippery")
        {
            dynamicFriction = 0.12f, staticFriction = 0.12f, bounciness = 0.25f,
            frictionCombine = PhysicMaterialCombine.Minimum,
        };
        go.AddComponent<Rigidbody>();
        var s = go.AddComponent<SalmonController>();

        var skin = Art.Opaque(Color.white, "salmon", Vector2.one, 0.55f);
        var fin = Art.Opaque(new Color(0.75f, 0.35f, 0.35f), null, null, 0.3f);
        var white = Art.Opaque(Color.white, null, null, 0.8f);
        var black = Art.Opaque(new Color(0.05f, 0.05f, 0.05f), null, null, 0.9f);

        var visual = Art.Pivot("Visual", go.transform, Vector3.zero);
        Art.Prim(PrimitiveType.Sphere, "Body", visual, new Vector3(0f, 0f, 0.05f), new Vector3(0.48f, 1.15f, 0.56f), skin, false,
            new Vector3(90f, 0f, 0f));
        Art.Prim(PrimitiveType.Cube, "Dorsal", visual, new Vector3(0f, 0.3f, 0.05f), new Vector3(0.04f, 0.2f, 0.3f), fin, false,
            new Vector3(-20f, 0f, 0f));
        for (int side = -1; side <= 1; side += 2)
        {
            Art.Prim(PrimitiveType.Sphere, "Eye", visual, new Vector3(side * 0.17f, 0.1f, 0.38f), Vector3.one * 0.17f, white);
            Art.Prim(PrimitiveType.Sphere, "Pupil", visual, new Vector3(side * 0.24f, 0.11f, 0.42f), Vector3.one * 0.08f, black);
            Art.Prim(PrimitiveType.Cube, "Pectoral", visual, new Vector3(side * 0.24f, -0.12f, 0.15f), new Vector3(0.03f, 0.08f, 0.2f), fin,
                false, new Vector3(0f, side * 25f, side * 40f));
        }
        var tail = Art.Pivot("TailPivot", visual, new Vector3(0f, 0f, -0.48f));
        Art.Prim(PrimitiveType.Cube, "Stalk", tail, new Vector3(0f, 0f, -0.08f), new Vector3(0.08f, 0.16f, 0.2f), fin);
        Art.Prim(PrimitiveType.Cube, "FinTop", tail, new Vector3(0f, 0.1f, -0.25f), new Vector3(0.03f, 0.28f, 0.2f), fin, false,
            new Vector3(35f, 0f, 0f));
        Art.Prim(PrimitiveType.Cube, "FinBottom", tail, new Vector3(0f, -0.1f, -0.25f), new Vector3(0.03f, 0.28f, 0.2f), fin, false,
            new Vector3(-35f, 0f, 0f));
        s.tail = tail;
        return s;
    }

    BearAI BuildBear(Vector3 pos, float halfRange)
    {
        var root = new GameObject("Bear");
        root.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, 180f, 0f));
        root.transform.localScale = Vector3.one * 1.3f;
        var col = root.AddComponent<CapsuleCollider>();
        col.center = new Vector3(0f, 1.3f, 0f);
        col.height = 2.8f;
        col.radius = 0.7f;
        root.AddComponent<Rigidbody>();

        var fur = Art.Opaque(Color.white, "fur", new Vector2(2f, 2f));
        var light = Art.Opaque(new Color(0.85f, 0.7f, 0.5f), "fur", Vector2.one);
        var black = Art.Opaque(new Color(0.05f, 0.05f, 0.05f), null, null, 0.9f);
        var claw = Art.Opaque(new Color(0.95f, 0.92f, 0.85f), null);
        var t = root.transform;

        for (int s = -1; s <= 1; s += 2)
            Art.Prim(PrimitiveType.Capsule, "Leg", t, new Vector3(s * 0.35f, 0.4f, 0f), new Vector3(0.45f, 0.4f, 0.45f), fur);
        var body = Art.Pivot("Body", t, new Vector3(0f, 0.6f, 0f));
        Art.Prim(PrimitiveType.Sphere, "Torso", body, new Vector3(0f, 0.65f, 0f), new Vector3(1.3f, 1.5f, 1f), fur);
        Art.Prim(PrimitiveType.Sphere, "Belly", body, new Vector3(0f, 0.55f, 0.28f), new Vector3(0.9f, 1.1f, 0.5f), light);

        var head = Art.Pivot("Head", body, new Vector3(0f, 1.55f, 0.1f));
        Art.Prim(PrimitiveType.Sphere, "Skull", head, Vector3.zero, Vector3.one * 0.95f, fur);
        Art.Prim(PrimitiveType.Sphere, "Snout", head, new Vector3(0f, -0.1f, 0.4f), new Vector3(0.45f, 0.35f, 0.4f), light);
        Art.Prim(PrimitiveType.Sphere, "Nose", head, new Vector3(0f, -0.02f, 0.6f), Vector3.one * 0.15f, black);
        Art.Prim(PrimitiveType.Cube, "Mouth", head, new Vector3(0f, -0.2f, 0.58f), new Vector3(0.22f, 0.04f, 0.04f), black);
        for (int s = -1; s <= 1; s += 2)
        {
            Art.Prim(PrimitiveType.Sphere, "Eye", head, new Vector3(s * 0.2f, 0.15f, 0.38f), Vector3.one * 0.11f, black);
            Art.Prim(PrimitiveType.Sphere, "Ear", head, new Vector3(s * 0.36f, 0.4f, 0f), new Vector3(0.3f, 0.3f, 0.15f), fur);
        }

        Transform Arm(int s)
        {
            var pivot = Art.Pivot(s < 0 ? "ArmL" : "ArmR", body, new Vector3(s * 0.62f, 1.1f, 0.1f));
            Art.Prim(PrimitiveType.Capsule, "Arm", pivot, new Vector3(0f, -0.45f, 0f), new Vector3(0.35f, 0.5f, 0.35f), fur);
            for (int c = -1; c <= 1; c++)
                Art.Prim(PrimitiveType.Cube, "Claw", pivot, new Vector3(c * 0.09f, -0.95f, 0.12f), new Vector3(0.04f, 0.16f, 0.04f), claw,
                    false, new Vector3(20f, 0f, 0f));
            return pivot;
        }

        var bearAI = root.AddComponent<BearAI>();
        bearAI.salmon = salmon;
        bearAI.armL = Arm(-1);
        bearAI.armR = Arm(1);
        bearAI.head = head;
        bearAI.body = body;
        bearAI.centerX = pos.x;
        bearAI.halfRange = halfRange;
        return bearAI;
    }

    // ------------------------------------------------------------------ game loop

    public void StartGame()
    {
        phase = Phase.Playing;
        salmon.inputEnabled = true;
        cam.overview = false;
        Big("거슬러 올라가라!", "산란장까지 " + (GoalZ - StartZ).ToString("0") + "m");
    }

    void ResetRun()
    {
        salmon.ResetTo(SpawnPos);
        playTime = 0f;
        falls = 0;
        peakZ = bestZ = StartZ;
    }

    void Update()
    {
        switch (phase)
        {
            case Phase.Title:
                if (Input.anyKeyDown) StartGame();
                return;
            case Phase.Won:
                if (Input.GetKeyDown(KeyCode.R)) Retry();
                return;
            case Phase.Landed:
                // Keep flopping helplessly on the grass while the player stares at the screen.
                if (Time.time > nextFlop)
                {
                    nextFlop = Time.time + Random.Range(0.4f, 0.9f);
                    salmon.Stroke(Random.value < 0.5f ? -1 : 1);
                }
                if (Input.GetKeyDown(KeyCode.R) || Input.GetKeyDown(KeyCode.Return)) Retry();
                return;
        }

        playTime += Time.deltaTime;
        var p = salmon.transform.position;

        if (Input.GetKeyDown(KeyCode.R))
        {
            ResetRun();
            Big("처음부터", "용기는 칭찬해.");
            return;
        }

        if (p.y < -8f || Mathf.Abs(p.x) > 60f)
        {
            OnLanded();
            return;
        }

        peakZ = Mathf.Max(peakZ, p.z);
        bestZ = Mathf.Max(bestZ, p.z);
        recordZ = Mathf.Max(recordZ, p.z);
        float drop = peakZ - p.z;
        if (drop > 4f && salmon.InWater && salmon.Body.velocity.magnitude < 1.5f)
        {
            falls++;
            Big("-" + drop.ToString("0.0") + "m", FallLines[Random.Range(0, FallLines.Length)]);
            peakZ = p.z;
            if (Vector3.Distance(p, bear.transform.position) < 30f) bear.Laugh();
        }

        if (p.z > GoalZ && p.y > 10.7f)
        {
            phase = Phase.Won;
            salmon.inputEnabled = false;
        }
    }

    void OnLanded()
    {
        if (phase != Phase.Playing) return;
        phase = Phase.Landed;
        salmon.inputEnabled = false;
        salmon.SetJumpHeld(false);
        landLine = LandLines[Random.Range(0, LandLines.Length)];
        nextFlop = Time.time + 0.5f;
        bear.Laugh();
    }

    void Retry()
    {
        ResetRun();
        StartGame();
    }

    void Big(string text, string sub)
    {
        bigText = text;
        bigSub = sub;
        bigUntil = Time.time + 3f;
    }

    void Toast(string text)
    {
        if (Time.time < toastUntil - 0.6f && text == toastText) return;
        toastText = text;
        toastUntil = Time.time + 1f;
    }

    // ------------------------------------------------------------------ HUD

    GUIStyle style;
    GUIStyle buttonStyle;

    GUIStyle Style(int size, TextAnchor anchor, Color color)
    {
        style ??= new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, wordWrap = false };
        style.fontSize = size;
        style.alignment = anchor;
        style.normal.textColor = color;
        return style;
    }

    void Label(Rect r, string text, int size, TextAnchor anchor, Color color)
    {
        var shadow = Style(size, anchor, new Color(0f, 0f, 0f, color.a * 0.75f));
        GUI.Label(new Rect(r.x + 2, r.y + 2, r.width, r.height), text, shadow);
        GUI.Label(r, text, Style(size, anchor, color));
    }

    void Bar(Rect r, float fill, Color color)
    {
        GUI.color = new Color(0f, 0f, 0f, 0.5f);
        GUI.DrawTexture(r, Texture2D.whiteTexture);
        GUI.color = color;
        GUI.DrawTexture(new Rect(r.x + 3, r.y + 3, (r.width - 6) * Mathf.Clamp01(fill), r.height - 6), Texture2D.whiteTexture);
        GUI.color = Color.white;
    }

    void OnGUI()
    {
        if (salmon == null) return;
        float scale = Screen.height / 1080f;
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
        float w = Screen.width / scale, h = 1080f;

        if (phase == Phase.Title)
        {
            GUI.color = new Color(0f, 0.05f, 0.15f, 0.45f);
            GUI.DrawTexture(new Rect(0, 0, w, h), Texture2D.whiteTexture);
            GUI.color = Color.white;
            if (titleTex != null)
                GUI.DrawTexture(new Rect(w * 0.5f - 512, 170, 1024, 320), titleTex, ScaleMode.ScaleToFit);
            if (Mathf.Repeat(Time.time, 1.2f) < 0.8f)
                Label(new Rect(0, 560, w, 60), "아무 키나 눌러 시작", 40, TextAnchor.MiddleCenter, Color.white);
            Label(new Rect(0, 660, w, 220),
                "A / D 번갈아 누르기 : 꼬리 치기 (리듬이 중요)\n←  /  → : 방향 틀기\nSpace 꾹 눌렀다 떼기 : 점프\nR : 처음부터",
                30, TextAnchor.UpperCenter, new Color(1f, 1f, 1f, 0.9f));
            return;
        }

        var p = salmon.transform.position;

        // Progress bar on the right, Sisyphus-style.
        float barX = w - 90, barTop = 140, barH = 700;
        GUI.color = new Color(0f, 0f, 0f, 0.45f);
        GUI.DrawTexture(new Rect(barX, barTop, 26, barH), Texture2D.whiteTexture);
        float Y(float z) => barTop + barH * (1f - Mathf.InverseLerp(StartZ, GoalZ, z));
        GUI.color = new Color(1f, 0.5f, 0.4f, 0.9f);
        float cy = Y(p.z);
        GUI.DrawTexture(new Rect(barX + 3, cy, 20, barTop + barH - cy), Texture2D.whiteTexture);
        GUI.color = Color.white;
        GUI.DrawTexture(new Rect(barX - 8, Y(bestZ) - 2, 42, 4), Texture2D.whiteTexture);
        Label(new Rect(barX - 130, Y(bestZ) - 18, 120, 36), "최고", 22, TextAnchor.MiddleRight, Color.white);
        Label(new Rect(barX - 130, Y(38f) - 18, 120, 36), "폭포", 22, TextAnchor.MiddleRight, new Color(0.7f, 0.9f, 1f));
        Label(new Rect(barX - 130, Y(70f) - 18, 120, 36), "곰", 22, TextAnchor.MiddleRight, new Color(1f, 0.75f, 0.5f));
        Label(new Rect(barX - 60, barTop - 50, 150, 40), "산란장", 24, TextAnchor.MiddleCenter, Color.white);

        float meters = Mathf.Max(0f, p.z - StartZ);
        Label(new Rect(40, 30, 700, 50), $"{meters:0.0} m  /  {GoalZ - StartZ:0} m", 40, TextAnchor.UpperLeft, Color.white);
        Label(new Rect(40, 85, 700, 40), $"시간 {FormatTime(playTime)}    떨어진 횟수 {falls}", 28, TextAnchor.UpperLeft,
            new Color(1f, 1f, 1f, 0.9f));
        if (!salmon.InWater)
            Label(new Rect(40, 130, 700, 40), "물 밖! 펄떡펄떡", 28, TextAnchor.UpperLeft, new Color(1f, 0.6f, 0.4f));

        if (salmon.Charging)
        {
            Bar(new Rect(w * 0.5f - 220, h - 150, 440, 34), salmon.Charge, Color.Lerp(new Color(1f, 0.9f, 0.3f), new Color(1f, 0.3f, 0.2f), salmon.Charge));
            Label(new Rect(0, h - 200, w, 40), "점프 힘", 26, TextAnchor.MiddleCenter, Color.white);
        }
        else if (salmon.StrokeStreak >= 3)
        {
            Label(new Rect(0, h - 170, w, 50), $"리듬 좋아! x{salmon.StrokeStreak}", 34, TextAnchor.MiddleCenter, new Color(0.6f, 1f, 0.7f));
        }

        if (Time.time < toastUntil)
            Label(new Rect(0, h - 260, w, 50), toastText, 30, TextAnchor.MiddleCenter, new Color(1f, 0.95f, 0.7f));

        if (Time.time < bigUntil && phase == Phase.Playing)
        {
            float a = Mathf.Clamp01((bigUntil - Time.time) / 0.6f);
            Label(new Rect(0, 230, w, 120), bigText, 96, TextAnchor.MiddleCenter, new Color(1f, 1f, 1f, a));
            Label(new Rect(0, 350, w, 60), bigSub, 36, TextAnchor.MiddleCenter, new Color(1f, 0.92f, 0.8f, a));
        }

        if (bear != null && bear.IsWindingUp)
        {
            var sp = Camera.main.WorldToScreenPoint(bear.transform.position + Vector3.up * 4.4f);
            if (sp.z > 0)
                Label(new Rect(sp.x / scale - 50, h - sp.y / scale - 60, 100, 100), "!", 90, TextAnchor.MiddleCenter, new Color(1f, 0.25f, 0.2f));
        }

        Label(new Rect(40, h - 60, w, 40), "A/D 번갈아: 헤엄   ←/→: 방향   Space: 점프   R: 처음부터", 22, TextAnchor.UpperLeft,
            new Color(1f, 1f, 1f, 0.7f));

        if (phase == Phase.Landed)
        {
            GUI.color = new Color(0.1f, 0f, 0f, 0.55f);
            GUI.DrawTexture(new Rect(0, 0, w, h), Texture2D.whiteTexture);
            GUI.color = Color.white;
            Label(new Rect(0, 220, w, 140), "육지 도착", 120, TextAnchor.MiddleCenter, new Color(1f, 0.45f, 0.35f));
            Label(new Rect(0, 380, w, 60), landLine, 42, TextAnchor.MiddleCenter, Color.white);
            Label(new Rect(0, 460, w, 50),
                $"이번 거리 {Mathf.Max(0f, bestZ - StartZ):0.0}m   ·   최고 기록 {Mathf.Max(0f, recordZ - StartZ):0.0}m   ·   시간 {FormatTime(playTime)}",
                30, TextAnchor.MiddleCenter, new Color(1f, 1f, 1f, 0.85f));

            buttonStyle ??= new GUIStyle(GUI.skin.button) { fontSize = 44, fontStyle = FontStyle.Bold };
            if (GUI.Button(new Rect(w * 0.5f - 220, 570, 440, 100), "다시 도전하기", buttonStyle)) Retry();
            Label(new Rect(0, 685, w, 40), "R / Enter", 24, TextAnchor.MiddleCenter, new Color(1f, 1f, 1f, 0.6f));
        }

        if (phase == Phase.Won)
        {
            GUI.color = new Color(0f, 0f, 0f, 0.5f);
            GUI.DrawTexture(new Rect(0, 0, w, h), Texture2D.whiteTexture);
            GUI.color = Color.white;
            Label(new Rect(0, 300, w, 140), "산란 성공!", 120, TextAnchor.MiddleCenter, new Color(1f, 0.6f, 0.45f));
            Label(new Rect(0, 470, w, 60), $"시간 {FormatTime(playTime)}   ·   떨어진 횟수 {falls}", 44, TextAnchor.MiddleCenter, Color.white);
            Label(new Rect(0, 560, w, 60), "R : 한 번 더 고통받기", 36, TextAnchor.MiddleCenter, new Color(1f, 1f, 1f, 0.85f));
        }
    }

    static string FormatTime(float t) => $"{(int)(t / 60f):00}:{t % 60f:00.0}";
}
