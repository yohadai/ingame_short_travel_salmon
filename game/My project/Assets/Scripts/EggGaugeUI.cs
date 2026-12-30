using UnityEngine;
using UnityEngine.UI;

/// 화면 왼쪽에 남은 연어알 수를 세로 게이지로 표시하고, 위에 남은 더블점프 가능 횟수를 숫자로 보여준다.
/// 아무 오브젝트에나 붙이면 실행 시 자체 Canvas 와 게이지를 만든다. (씬에 UI 를 따로 만들 필요 없음)
/// GoalPool 의 성공 기준(남은 더블점프 minEggsForSuccess회 = 알 minEggsForSuccess × 1회 소모량) 위치에 기준선을 그린다.
public class EggGaugeUI : MonoBehaviour
{
    [SerializeField] private SalmonController salmon;
    [Tooltip("기준선(성공에 필요한 남은 횟수)을 가져올 골. 비워두면 씬에서 자동 검색")]
    [SerializeField] private GoalPool goal;
    [Header("Layout (기준 해상도 1920x1080)")]
    [SerializeField] private Vector2 size = new Vector2(36f, 420f);
    [SerializeField] private float leftMargin = 48f;
    [Header("Look")]
    [SerializeField] private Color fillColor = new Color(1f, .55f, .25f), belowRequiredColor = new Color(1f, .3f, .3f);
    [SerializeField] private Color backColor = new Color(0f, 0f, 0f, .45f), drainColor = new Color(1f, 1f, 1f, .6f), lineColor = Color.white;
    [Tooltip("감소분(흰색)이 따라 줄어드는 속도, 초당 비율")]
    [SerializeField] private float drainSpeed = .6f;
    [Tooltip("숫자 폰트. 비우면 Unity 기본 폰트 (Salmon > Apply UI Font가 넣음)")]
    [SerializeField] private Font font;

    private RectTransform fill, drain, line;
    private Image fillImage;
    private Text label;
    private float target = 1f, drained = 1f;

    private void Awake()
    {
        if (!salmon) salmon = FindFirstObjectByType<SalmonController>();
        if (!goal) goal = FindFirstObjectByType<GoalPool>();
        Build();
    }
    private void OnEnable() { if (salmon) { salmon.OnEggCountChanged += UpdateCount; UpdateCount(salmon.CurrentEggs, salmon.MaxEggs); drained = target; Apply(); } }
    private void OnDisable() { if (salmon) salmon.OnEggCountChanged -= UpdateCount; }
    private void Update()
    {
        // 감소분은 잠깐 남았다가 천천히 따라 내려옴 / 회복(부활)은 즉시
        drained = drained > target ? Mathf.MoveTowards(drained, target, drainSpeed * Time.unscaledDeltaTime) : target;
        Apply();
    }
    private void UpdateCount(int current, int max)
    {
        target = max > 0 ? (float)current / max : 0f;
        // 숫자는 남은 더블점프 가능 횟수 (알 수 ÷ 1회 소모량)
        if (label) label.text = (salmon ? current / Mathf.Max(1, salmon.EggsPerDoubleJump) : current).ToString();
        int required = goal ? goal.MinEggsForSuccess * (salmon ? Mathf.Max(1, salmon.EggsPerDoubleJump) : 1) : 0;
        if (fillImage) fillImage.color = required > 0 && current < required ? belowRequiredColor : fillColor;
        if (line)
        {
            bool show = goal && required > 0 && max > 0;
            line.gameObject.SetActive(show);
            if (show) { float y = Mathf.Clamp01((float)required / max); line.anchorMin = new Vector2(0f, y); line.anchorMax = new Vector2(1f, y); }
        }
    }
    private void Apply()
    {
        if (fill) fill.anchorMax = new Vector2(1f, target);
        if (drain) drain.anchorMax = new Vector2(1f, drained);
    }

    // ───────── UI 생성 ─────────
    private void Build()
    {
        var canvasGo = new GameObject("EggGaugeCanvas", typeof(Canvas), typeof(CanvasScaler));
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 10;
        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920f, 1080f); scaler.matchWidthOrHeight = 1f;

        // 바탕 (왼쪽 가운데)
        RectTransform back = NewRect("EggGauge", canvasGo.transform, backColor, out _);
        back.anchorMin = back.anchorMax = new Vector2(0f, .5f); back.pivot = new Vector2(0f, .5f);
        back.sizeDelta = size; back.anchoredPosition = new Vector2(leftMargin, 0f);
        var outline = back.gameObject.AddComponent<Outline>(); outline.effectColor = new Color(1f, 1f, 1f, .8f); outline.effectDistance = new Vector2(2f, -2f);

        // 안쪽 여백 영역. 감소분 → 실제 채움 → 기준선 순으로 겹침 (채움 높이 = 비율)
        var inner = new GameObject("Inner", typeof(RectTransform)).GetComponent<RectTransform>();
        inner.SetParent(back, false); inner.anchorMin = Vector2.zero; inner.anchorMax = Vector2.one; inner.offsetMin = new Vector2(3f, 3f); inner.offsetMax = new Vector2(-3f, -3f);
        drain = NewRect("Drain", inner, drainColor, out _); Stretch(drain);
        fill = NewRect("Fill", inner, fillColor, out fillImage); Stretch(fill);
        line = NewRect("RequiredLine", inner, lineColor, out _);
        line.anchorMin = new Vector2(0f, .5f); line.anchorMax = new Vector2(1f, .5f); line.anchoredPosition = Vector2.zero; line.sizeDelta = new Vector2(16f, 3f); // 양옆으로 8px 튀어나옴

        // 숫자 (게이지 위)
        var textGo = new GameObject("Count", typeof(RectTransform), typeof(Text));
        textGo.transform.SetParent(back, false);
        var tr = (RectTransform)textGo.transform;
        tr.anchorMin = tr.anchorMax = new Vector2(.5f, 1f); tr.pivot = new Vector2(.5f, 0f);
        tr.anchoredPosition = new Vector2(0f, 10f); tr.sizeDelta = new Vector2(160f, 40f);
        label = textGo.GetComponent<Text>();
        label.font = font ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        label.fontSize = 30; label.fontStyle = FontStyle.Bold; label.alignment = TextAnchor.LowerCenter; label.color = Color.white;
        textGo.AddComponent<Shadow>().effectDistance = new Vector2(2f, -2f);
    }
    private static RectTransform NewRect(string name, Transform parent, Color color, out Image image)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        image = go.GetComponent<Image>(); image.color = color; image.raycastTarget = false;
        return (RectTransform)go.transform;
    }
    private static void Stretch(RectTransform r) { r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero; }
}
