using UnityEngine;
using UnityEngine.UI;

public class DoubleJumpCounterUI : MonoBehaviour
{
    [SerializeField] private SalmonController salmon;
    [SerializeField] private Text countText;
    [SerializeField] private float punchScale = 1.3f, punchDuration = .2f;
    [SerializeField] private int lowThreshold = 10;
    [SerializeField] private Color normalColor = Color.white, lowColor = new Color(1f, .3f, .3f), emptyColor = new Color(.6f, .6f, .6f);
    private Vector3 baseScale;
    private float punchAt = -10f;
    private int previous = -1;
    private void Awake() { baseScale = transform.localScale; }
    private void OnEnable() { if (salmon) { salmon.OnDoubleJumpCountChanged += UpdateCount; UpdateCount(salmon.CurrentDoubleJumps, salmon.MaxDoubleJumps); } }
    private void OnDisable() { if (salmon) salmon.OnDoubleJumpCountChanged -= UpdateCount; }
    private void Update()
    {
        if (!countText) return;
        float t = Mathf.Clamp01((Time.unscaledTime - punchAt) / punchDuration);
        float bump = previous >= 0 && t < 1f ? Mathf.Lerp(punchScale, 1f, t) : 1f;
        transform.localScale = baseScale * bump;
    }
    private void UpdateCount(int current, int max)
    {
        if (!countText) return;
        countText.text = current.ToString();
        countText.color = current == 0 ? emptyColor : current <= lowThreshold ? lowColor : normalColor;
        if (previous >= 0 && current < previous) punchAt = Time.unscaledTime;
        previous = current;
    }
}
