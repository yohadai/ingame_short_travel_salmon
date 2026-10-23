using UnityEngine;

// Small helpers for building primitive-based visuals and materials at runtime.
public static class Art
{
    static Material opaqueTemplate;
    static Material fadeTemplate;

    public static Texture2D Tex(string name) => Resources.Load<Texture2D>("Textures/" + name);

    static Material Template(bool fade)
    {
        if (fade)
        {
            if (fadeTemplate == null) fadeTemplate = Resources.Load<Material>("Materials/Fade");
            if (fadeTemplate == null) fadeTemplate = MakeFadeFallback();
            return fadeTemplate;
        }
        if (opaqueTemplate == null) opaqueTemplate = Resources.Load<Material>("Materials/Opaque");
        if (opaqueTemplate == null) opaqueTemplate = new Material(Shader.Find("Standard"));
        return opaqueTemplate;
    }

    static Material MakeFadeFallback()
    {
        var m = new Material(Shader.Find("Standard"));
        m.SetFloat("_Mode", 2);
        m.SetOverrideTag("RenderType", "Transparent");
        m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        m.SetInt("_ZWrite", 0);
        m.EnableKeyword("_ALPHABLEND_ON");
        m.renderQueue = 3000;
        return m;
    }

    public static Material Opaque(Color color, string tex = null, Vector2? tiling = null, float gloss = 0.15f)
    {
        var m = new Material(Template(false)) { color = color };
        if (tex != null) m.mainTexture = Tex(tex);
        m.mainTextureScale = tiling ?? Vector2.one;
        m.SetFloat("_Glossiness", gloss);
        return m;
    }

    public static Material Fade(Color color, string tex, Vector2 tiling, float gloss = 0.85f)
    {
        var m = new Material(Template(true)) { color = color };
        m.mainTexture = Tex(tex);
        m.mainTextureScale = tiling;
        m.SetFloat("_Glossiness", gloss);
        return m;
    }

    public static GameObject Prim(PrimitiveType type, string name, Transform parent, Vector3 localPos,
        Vector3 localScale, Material mat, bool collider = false, Vector3? localEuler = null)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = Quaternion.Euler(localEuler ?? Vector3.zero);
        go.transform.localScale = localScale;
        if (mat != null) go.GetComponent<Renderer>().sharedMaterial = mat;
        if (!collider) Object.Destroy(go.GetComponent<Collider>());
        return go;
    }

    public static Transform Pivot(string name, Transform parent, Vector3 localPos)
    {
        var t = new GameObject(name).transform;
        t.SetParent(parent, false);
        t.localPosition = localPos;
        return t;
    }
}
