using UnityEngine;

public class TextureScroller : MonoBehaviour
{
    public Vector2 speed;
    Material mat;

    void Start() => mat = GetComponent<Renderer>().material;

    void Update()
    {
        var o = mat.mainTextureOffset + speed * Time.deltaTime;
        mat.mainTextureOffset = new Vector2(Mathf.Repeat(o.x, 1f), Mathf.Repeat(o.y, 1f));
    }
}
