using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Live points and combo streak for the Tirador range.
/// Builds itself the first time a target is counted - no scene or prefab setup needed (same pattern as MissionRangeHUD).
///
/// GameManagerTirador drives it:
///   Show()     after every counted hit   (points go up, streak grows, the group pops)
///   Break()    when the streak ends      (points stay, the COMBO line disappears)
///   ResetAll() on level load             (everything hides, points restart at 0)
///
/// Sorting order 300: above the normal HUD (0), below the lesson/tutorial layers (400-500) so the
/// tutorial cards can cover it, below the hit marker (550) and the pause menu (600).
/// </summary>
public static class ComboHUD
{
    private const int CanvasOrder = 300;

    private static GameObject root;
    private static TextMeshProUGUI pointsText;
    private static TextMeshProUGUI comboText;
    private static ComboPulse pulse;

    /// <summary>Updates the display. combo 2+ shows the streak line; combo 1 shows only the points.</summary>
    public static void Show(int points, int combo)
    {
        if (root == null) Build();
        if (root == null) return;

        if (!root.activeSelf) root.SetActive(true);

        pointsText.text = "POINTS  " + points;
        comboText.gameObject.SetActive(combo >= 2);
        if (combo >= 2) comboText.text = "COMBO  x" + combo;

        if (pulse != null) pulse.Play();
    }

    /// <summary>The streak ended: keep the points on screen, drop the combo line.</summary>
    public static void Break(int points)
    {
        if (root == null) return;
        pointsText.text = "POINTS  " + points;
        comboText.gameObject.SetActive(false);
    }

    /// <summary>Hides everything (a new level starts with 0 points).</summary>
    public static void ResetAll()
    {
        if (root != null) root.SetActive(false);
    }

    private static void Build()
    {
        root = new GameObject("ComboHUD", typeof(Canvas), typeof(CanvasScaler));
        root.layer = 5;   // UI layer, like every other HUD object

        Canvas canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = CanvasOrder;

        CanvasScaler scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        // Under the crosshair, clear of the timer (top-center), the power bar (bottom-left)
        // and the ammo panel (right edge)
        GameObject group = new GameObject("Group", typeof(RectTransform));
        group.layer = root.layer;
        group.transform.SetParent(root.transform, false);

        RectTransform g = group.GetComponent<RectTransform>();
        g.anchorMin = g.anchorMax = new Vector2(0.5f, 0.5f);
        g.pivot = new Vector2(0.5f, 0.5f);
        g.anchoredPosition = new Vector2(0f, -150f);
        g.sizeDelta = new Vector2(700f, 130f);

        pointsText = CreateLine("Points", group.transform, new Vector2(0f, 22f), 34f, new Color(1f, 0.85f, 0.25f, 1f));
        comboText = CreateLine("Combo", group.transform, new Vector2(0f, -34f), 46f, new Color(1f, 0.55f, 0.15f, 1f));
        comboText.gameObject.SetActive(false);

        pulse = group.AddComponent<ComboPulse>();

        root.SetActive(false);   // hidden until the first counted hit
    }

    private static TextMeshProUGUI CreateLine(string name, Transform parent, Vector2 position, float size, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.layer = parent.gameObject.layer;
        go.transform.SetParent(parent, false);

        TextMeshProUGUI t = go.AddComponent<TextMeshProUGUI>();

        // The same Chalk font the rest of the game uses (empty if it is not loaded)
        TMP_FontAsset font = LessonUI.FindChalkFont();
        if (font != null) t.font = font;

        t.fontSize = size;
        t.fontStyle = FontStyles.Bold;
        t.alignment = TextAlignmentOptions.Center;
        t.enableWordWrapping = false;
        t.color = color;
        t.outlineWidth = 0.22f;
        t.outlineColor = new Color(0f, 0f, 0f, 0.85f);
        t.raycastTarget = false;

        RectTransform r = t.rectTransform;
        r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
        r.pivot = new Vector2(0.5f, 0.5f);
        r.anchoredPosition = position;
        r.sizeDelta = new Vector2(700f, 70f);
        return t;
    }
}

/// <summary>Pops the combo group a little whenever points are added. Unscaled time, so it works while time is slowed.</summary>
public class ComboPulse : MonoBehaviour
{
    private const float Duration = 0.25f;

    private RectTransform rect;
    private float age = Duration;

    private void Awake()
    {
        rect = GetComponent<RectTransform>();
    }

    public void Play()
    {
        age = 0f;
    }

    private void Update()
    {
        age += Time.unscaledDeltaTime;
        float p = Mathf.Clamp01(age / Duration);

        // Snaps in large, settles back to normal size
        float pop = Mathf.SmoothStep(0f, 1f, Mathf.Min(1f, p * 3f));
        rect.localScale = Vector3.one * Mathf.Lerp(1.15f, 1f, pop);

        if (p >= 1f) rect.localScale = Vector3.one;
    }
}
