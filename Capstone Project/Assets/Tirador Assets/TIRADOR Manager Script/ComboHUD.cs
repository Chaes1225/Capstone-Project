using UnityEngine;
using UnityEngine.UI;
using TMPro;
#if UNITY_EDITOR
using UnityEditor;
#endif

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

    // ==================== SETTINGS ====================
    // Defaults, until GameManagerTirador.Configure() pushes the Inspector values
    // (GameManagerTirador -> "Combo / Points HUD" section) every frame.
    // The group builds itself at runtime, so - unlike scene UI - these cannot be scene fields here.

    /// <summary>Where the group sits, in pixels from the CENTER of the screen (x = right, y = up. 1920x1080 reference).</summary>
    private static Vector2 position = new Vector2(0f, -150f);
    private static Vector2 groupSize = new Vector2(700f, 130f);
    private static float pointsFontSize = 34f;
    private static Vector2 pointsOffset = new Vector2(0f, 22f);
    private static Color pointsColor = new Color(1f, 0.85f, 0.25f, 1f);
    private static float comboFontSize = 46f;
    private static Vector2 comboOffset = new Vector2(0f, -34f);
    private static Color comboColor = new Color(1f, 0.55f, 0.15f, 1f);
    /// <summary>Seconds after the last hit (or broken streak) before the text fades away. 0 = never fade.</summary>
    private static float hideAfterSeconds = 3f;
    /// <summary>How long the fade-out itself takes, in seconds. 0 = vanish instantly.</summary>
    private static float fadeSeconds = 0.4f;
    // =================================================

    /// <summary>Called by GameManagerTirador with the Inspector values. If the HUD is already on screen,
    /// position, size, fonts and colors update immediately - so you can lay it out live in the Inspector.</summary>
    public static void Configure(Vector2 newPosition, Vector2 newSize,
        float newPointsSize, Vector2 newPointsOffset, Color newPointsColor,
        float newComboSize, Vector2 newComboOffset, Color newComboColor,
        float newHideAfter, float newFade)
    {
        bool changed = position != newPosition || groupSize != newSize
            || pointsFontSize != newPointsSize || pointsOffset != newPointsOffset || pointsColor != newPointsColor
            || comboFontSize != newComboSize || comboOffset != newComboOffset || comboColor != newComboColor
            || hideAfterSeconds != newHideAfter || fadeSeconds != newFade;

        position = newPosition;
        groupSize = newSize;
        pointsFontSize = newPointsSize;
        pointsOffset = newPointsOffset;
        pointsColor = newPointsColor;
        comboFontSize = newComboSize;
        comboOffset = newComboOffset;
        comboColor = newComboColor;
        hideAfterSeconds = newHideAfter;
        fadeSeconds = newFade;

        if (changed) Relayout();
    }

    /// <summary>Applies changed settings to an already-built HUD (no rebuild needed).</summary>
    private static void Relayout()
    {
        if (pointsText == null) return;   // not built yet: Build() uses the current values

        pointsText.fontSize = pointsFontSize;
        pointsText.rectTransform.anchoredPosition = pointsOffset;
        pointsText.color = pointsColor;

        comboText.fontSize = comboFontSize;
        comboText.rectTransform.anchoredPosition = comboOffset;
        comboText.color = comboColor;

        RectTransform g = pointsText.transform.parent.GetComponent<RectTransform>();
        g.anchoredPosition = position;
        g.sizeDelta = groupSize;

        if (pulse != null) pulse.RefreshColors(pointsColor, comboColor);   // the fade uses these as its base
    }

    /// <summary>Seconds of no hits before the text fades (from the GameManager Inspector). 0 = never fade.</summary>
    public static float HideAfterSeconds => hideAfterSeconds;
    /// <summary>Length of the fade-out itself, in seconds. 0 = vanish instantly.</summary>
    public static float FadeSeconds => fadeSeconds;

    /// <summary>Updates the display. combo 2+ shows the streak line; combo 1 shows only the points.</summary>
    public static void Show(int points, int combo)
    {
        if (root == null) Build();
        if (root == null) return;

        if (!root.activeSelf) root.SetActive(true);
        if (pulse != null && !pulse.gameObject.activeSelf) pulse.gameObject.SetActive(true);   // hidden by the auto-hide fade

        pointsText.text = "POINTS  " + points;
        comboText.gameObject.SetActive(combo >= 2);
        if (combo >= 2) comboText.text = "COMBO  x" + combo;

        if (pulse != null) pulse.Refresh();   // pop again and restart the auto-hide countdown
    }

    /// <summary>The streak ended: keep the points on screen, drop the combo line.</summary>
    public static void Break(int points)
    {
        if (root == null) return;
        pointsText.text = "POINTS  " + points;
        comboText.gameObject.SetActive(false);
        if (pulse != null) pulse.Refresh();   // the final points get their full fade delay too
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
        g.anchoredPosition = position;
        g.sizeDelta = groupSize;

        pointsText = CreateLine("Points", group.transform, pointsOffset, pointsFontSize, pointsColor);
        comboText = CreateLine("Combo", group.transform, comboOffset, comboFontSize, comboColor);
        comboText.gameObject.SetActive(false);

        pulse = group.AddComponent<ComboPulse>();

#if UNITY_EDITOR
        group.AddComponent<ComboHUDGizmo>();   // Scene-view outline + drag handles (editor only, stripped from builds)
#endif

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

/// <summary>Pops the combo group a little whenever points are added, then fades the whole group away
/// after ComboHUD.HideAfterSeconds of no hits. Unscaled time, so it works while time is slowed.</summary>
public class ComboPulse : MonoBehaviour
{
    private const float Duration = 0.25f;

    private RectTransform rect;
    private TextMeshProUGUI[] labels;
    private Color[] baseColors;
    private float age = Duration;
    private float idle;          // real seconds since the last hit; counts up to HideAfterSeconds
    private bool fading;

    private void Awake()
    {
        rect = GetComponent<RectTransform>();
        labels = GetComponentsInChildren<TextMeshProUGUI>(true);
        baseColors = new Color[labels.Length];
        for (int i = 0; i < labels.Length; i++) baseColors[i] = labels[i].color;
    }

    /// <summary>Pop again and restart the auto-hide countdown, with full opacity.</summary>
    public void Refresh()
    {
        age = 0f;
        idle = 0f;
        fading = false;
        for (int i = 0; i < labels.Length; i++) labels[i].color = baseColors[i];
    }

    /// <summary>Adopts new base colors (the Inspector was changed while this was fading).</summary>
    public void RefreshColors(Color points, Color combo)
    {
        if (labels.Length > 0) baseColors[0] = points;
        if (labels.Length > 1) baseColors[1] = combo;
        if (!fading) for (int i = 0; i < labels.Length; i++) labels[i].color = baseColors[i];
    }

    private void Update()
    {
        // --- pop scale ---
        age += Time.unscaledDeltaTime;
        float p = Mathf.Clamp01(age / Duration);
        float pop = Mathf.SmoothStep(0f, 1f, Mathf.Min(1f, p * 3f));
        rect.localScale = Vector3.one * Mathf.Lerp(1.15f, 1f, pop);
        if (p >= 1f) rect.localScale = Vector3.one;

        // --- auto-hide: sit for HideAfterSeconds, then fade out over FadeSeconds ---
        if (ComboHUD.HideAfterSeconds <= 0f) return;   // 0 = stay on screen forever

        idle += Time.unscaledDeltaTime;
        if (idle < ComboHUD.HideAfterSeconds) return;

        if (!fading)
        {
            fading = true;
            if (ComboHUD.FadeSeconds <= 0f) { HideNow(); return; }
        }

        float t = (idle - ComboHUD.HideAfterSeconds) / ComboHUD.FadeSeconds;
        if (t >= 1f) { HideNow(); return; }

        for (int i = 0; i < labels.Length; i++)
        {
            Color c = baseColors[i];
            c.a = Mathf.Lerp(c.a, 0f, t);
            labels[i].color = c;
        }
    }

    private void HideNow()
    {
        gameObject.SetActive(false);   // the whole group; Show() reactivates it on the next hit
        idle = 0f;
        fading = false;
    }
}

#if UNITY_EDITOR
/// <summary>
/// Editor-only helper on the runtime-built combo/points panel: draws its outline in the Scene view
/// and gives drag handles so the layout can be arranged by hand while playing.
///
///   pink outline        = the panel bounds
///   center dot          = Combo Hud Position   (drags the whole group)
///   upper dot           = Points Offset        (drags the POINTS line)
///   lower dot           = Combo Offset         (drags the COMBO line)
///
/// Every drag writes straight into the GameManagerTirador "Combo / Points HUD" Inspector fields,
/// so the per-frame Configure() does not snap the panel back. Stripped from builds.
/// </summary>
public class ComboHUDGizmo : MonoBehaviour
{
    private static readonly Color OutlineColor = new Color(1f, 0.45f, 0.95f, 0.9f);
    private static readonly Color HandleColor = new Color(0.35f, 1f, 0.6f, 1f);

    private RectTransform rect;

    private RectTransform Rect
    {
        get
        {
            if (rect == null) rect = GetComponent<RectTransform>();
            return rect;
        }
    }

    private void OnDrawGizmos()
    {
        DrawOutline();
    }

    private void OnDrawGizmosSelected()
    {
        DrawOutline();
        DrawHandles();
    }

    private void DrawOutline()
    {
        RectTransform r = Rect;
        if (r == null) return;

        Vector3[] corners = new Vector3[4];
        r.GetWorldCorners(corners);

        Gizmos.color = OutlineColor;
        for (int i = 0; i < 4; i++)
            Gizmos.DrawLine(corners[i], corners[(i + 1) % 4]);
    }

    private void DrawHandles()
    {
        RectTransform r = Rect;
        if (r == null || !Application.isPlaying) return;   // the panel only exists while playing

        GameManagerTirador gm = GameManagerTirador.Instance;
        Handles.color = HandleColor;

        Drag(r, r, "comboHudPosition", gm, "panel");
        Drag(FindLine(r, "Points"), r, "comboHudPointsOffset", gm, "points");
        Drag(FindLine(r, "Combo"), r, "comboHudComboOffset", gm, "combo");
    }

    private static RectTransform FindLine(RectTransform panel, string childName)
    {
        return panel.Find(childName) as RectTransform;   // null if the line is hidden/missing: handle is skipped
    }

    /// <summary>A dot on 'target' that can be dragged in the Scene view; the movement is written
    /// back to the matching GameManagerTirador Inspector field so it sticks.</summary>
    private static void Drag(RectTransform target, RectTransform panel, string field, GameManagerTirador gm, string label)
    {
        if (target == null) return;

        Vector3 world = target.position;
        float size = HandleUtility.GetHandleSize(world) * 0.13f;

        Vector3 moved = Handles.FreeMoveHandle(world, size, Vector3.zero, Handles.DotHandleCap);
        Handles.Label(world + Vector3.up * size * 2f, label);

        if (moved == world) return;   // not dragged this frame

        // World delta -> the local space the anchoredPosition lives in (the target's parent)
        Vector3 localDelta = target.parent.InverseTransformVector(moved - world);
        Vector2 value = target.anchoredPosition + (Vector2)localDelta;

        target.anchoredPosition = value;                     // move now, so it feels instant
        WriteField(gm, field, value);                        // and tell the GameManager, so Configure() agrees
    }

    private static void WriteField(GameManagerTirador gm, string field, Vector2 value)
    {
        if (gm == null) return;

        SerializedObject so = new SerializedObject(gm);
        SerializedProperty p = so.FindProperty(field);
        if (p == null) return;

        p.vector2Value = value;
        so.ApplyModifiedProperties();
    }
}
#endif
