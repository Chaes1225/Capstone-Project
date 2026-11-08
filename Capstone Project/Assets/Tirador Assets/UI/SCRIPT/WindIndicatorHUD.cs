using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Live wind indicator. Shows an arrow that points the way the wind pushes, relative to where the player
/// is looking (arrow up = pushes away from you, arrow right = pushes to your right), plus the strength,
/// gust warnings and which way the shot will drift.
///
/// It is only visible while a WindZoneTirador is active and enabled in the hierarchy.
///
/// SETUP: right-click your Canvas -> Create Empty -> name it "WindIndicator" -> Add Component -> WindIndicatorHUD.
/// That's it. The UI is built automatically. (Do NOT add this object to UIManagerTirador's HUD panel list;
/// it already hides itself while paused / in menus.)
/// </summary>
public class WindIndicatorHUD : MonoBehaviour
{
    [Header("Optional: Use Your Own UI (leave empty to auto-build one)")]
    [SerializeField] private RectTransform arrowRect;
    [SerializeField] private TextMeshProUGUI windLabel;
    [Tooltip("Object that is shown/hidden as a whole. Needed only if you assign your own arrow/label.")]
    [SerializeField] private GameObject visualRoot;

    [Header("Auto-Built UI Layout")]
    [Tooltip("Screen anchor of the indicator. (0.5, 1) = top center.")]
    [SerializeField] private Vector2 anchor = new Vector2(0.5f, 1f);
    [Tooltip("Offset from the anchor in pixels. Negative Y moves it down from the top edge.")]
    [SerializeField] private Vector2 anchoredPosition = new Vector2(0f, -110f);
    [SerializeField] private float panelWidth = 200f;
    [SerializeField] private float arrowSize = 70f;
    [SerializeField] private float labelFontSize = 22f;
    [SerializeField] private Color panelColor = new Color(0f, 0f, 0f, 0.35f);
    [Tooltip("Optional. Assign the same font your other HUD text uses.")]
    [SerializeField] private TMP_FontAsset labelFont;

    [Header("Look & Feel")]
    [SerializeField] private Color calmColor = new Color(0.75f, 0.9f, 1f, 1f);
    [SerializeField] private Color gustColor = new Color(1f, 0.55f, 0.15f, 1f);
    [SerializeField] private float minArrowScale = 0.7f;
    [SerializeField] private float maxArrowScale = 1.25f;
    [Tooltip("Show a 'Gust incoming' warning this many seconds before a gust starts.")]
    [SerializeField] private float gustWarningSeconds = 1.5f;
    [Tooltip("How quickly the arrow turns as you move the camera. Higher = snappier.")]
    [SerializeField] private float turnSmoothing = 14f;

    [Header("Visibility")]
    [Tooltip("Hide the indicator while the game is paused or a menu is open (Time.timeScale = 0).")]
    [SerializeField] private bool hideWhenPaused = true;
    [Tooltip("ON: only show while the camera is inside a wind zone's box. OFF: show whenever any wind zone is active.")]
    [SerializeField] private bool onlyWhenInsideZone = false;

    private Camera cam;
    private Graphic arrowGraphic;
    private bool visible = true;
    private float currentAngle = 0f;
    private bool angleInitialised = false;

    private void Awake()
    {
        if (arrowRect == null)
        {
            BuildDefaultUI();
        }

        if (arrowRect != null) arrowGraphic = arrowRect.GetComponent<Graphic>();

        // Start hidden until a wind zone is found
        SetVisible(false);
        visible = false;
    }

    private void Update()
    {
        WindZoneTirador zone = PickZone();
        bool show = zone != null && (!hideWhenPaused || Time.timeScale > 0f);

        SetVisible(show);
        if (!show) return;

        UpdateIndicator(zone);
    }

    // ==========================================
    // CHOOSING WHICH ZONE TO SHOW
    // ==========================================

    private WindZoneTirador PickZone()
    {
        var zones = WindZoneTirador.ActiveZones;
        if (zones.Count == 0) return null;

        if (cam == null) cam = Camera.main;

        if (cam != null)
        {
            Vector3 camPos = cam.transform.position;
            for (int i = 0; i < zones.Count; i++)
            {
                if (zones[i] != null && zones[i].Contains(camPos)) return zones[i];
            }
        }

        if (onlyWhenInsideZone) return null;
        return zones[0];
    }

    // ==========================================
    // UPDATING THE ARROW & TEXT
    // ==========================================

    private void UpdateIndicator(WindZoneTirador zone)
    {
        if (cam == null) cam = Camera.main;

        Vector3 wind = zone.WindDirectionNormalized;
        wind.y = 0f;
        bool hasSidewaysWind = wind.sqrMagnitude > 0.0001f;
        if (hasSidewaysWind) wind.Normalize();

        float targetAngle = 0f;
        string pushWord = "";

        if (cam != null && hasSidewaysWind)
        {
            Vector3 fwd = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up);
            if (fwd.sqrMagnitude < 0.0001f)
            {
                // Looking straight up/down: fall back to the camera's up direction
                fwd = Vector3.ProjectOnPlane(cam.transform.up, Vector3.up);
            }
            fwd.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, fwd);

            // Positive angle = wind points to the right of where you are looking
            targetAngle = Vector3.SignedAngle(fwd, wind, Vector3.up);

            float side = Vector3.Dot(wind, right);
            float along = Vector3.Dot(wind, fwd);
            if (Mathf.Abs(side) >= Mathf.Abs(along)) pushWord = side > 0f ? "RIGHT" : "LEFT";
            else pushWord = along > 0f ? "AWAY" : "TOWARD YOU";
        }

        // Smoothly turn the arrow (UI rotation is counter-clockwise, so negate)
        if (!angleInitialised)
        {
            currentAngle = targetAngle;
            angleInitialised = true;
        }
        else
        {
            float t = 1f - Mathf.Exp(-turnSmoothing * Time.unscaledDeltaTime);
            currentAngle = Mathf.LerpAngle(currentAngle, targetAngle, t);
        }

        bool gusting = zone.IsGusting;
        bool warning = !gusting && zone.SecondsUntilGust <= gustWarningSeconds;

        if (arrowRect != null)
        {
            arrowRect.localRotation = Quaternion.Euler(0f, 0f, -currentAngle);

            float strengthT = Mathf.Clamp01(zone.CurrentStrength / Mathf.Max(0.01f, zone.PeakStrength));
            float scale = Mathf.Lerp(minArrowScale, maxArrowScale, strengthT);
            if (gusting || warning) scale *= 1f + 0.08f * Mathf.Sin(Time.unscaledTime * 12f);
            arrowRect.localScale = new Vector3(scale, scale, 1f);
        }

        Color tint = (gusting || warning) ? gustColor : calmColor;
        if (arrowGraphic != null) arrowGraphic.color = tint;

        if (windLabel != null)
        {
            string line1 = "WIND " + zone.CurrentStrength.ToString("0.#");
            string line2;

            if (!hasSidewaysWind) line2 = "No sideways push";
            else if (gusting) line2 = "GUST! Pushes " + pushWord;
            else if (warning) line2 = "Gust incoming";
            else line2 = "Pushes " + pushWord;

            windLabel.text = line1 + "\n" + line2;
            windLabel.color = tint;
        }
    }

    private void SetVisible(bool show)
    {
        if (show == visible) return;
        visible = show;

        if (visualRoot != null)
        {
            visualRoot.SetActive(show);
            return;
        }

        if (arrowRect != null) arrowRect.gameObject.SetActive(show);
        if (windLabel != null) windLabel.gameObject.SetActive(show);
    }

    // ==========================================
    // AUTO-BUILT UI
    // ==========================================

    private void BuildDefaultUI()
    {
        // If this object is not already under a Canvas, make a small overlay canvas for the indicator.
        Transform parent = transform;
        if (!(transform is RectTransform) || GetComponentInParent<Canvas>() == null)
        {
            GameObject canvasGO = new GameObject("WindIndicatorCanvas", typeof(Canvas), typeof(CanvasScaler));
            canvasGO.transform.SetParent(transform, false);

            Canvas canvas = canvasGO.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 20;

            CanvasScaler scaler = canvasGO.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            parent = canvasGO.transform;
        }
        else
        {
            // The indicator is positioned using screen anchors, so this object must cover the whole
            // parent canvas. Stretch it automatically so it works even if it was left at 100x100.
            RectTransform selfRect = (RectTransform)transform;
            selfRect.anchorMin = Vector2.zero;
            selfRect.anchorMax = Vector2.one;
            selfRect.offsetMin = Vector2.zero;
            selfRect.offsetMax = Vector2.zero;
            selfRect.localScale = Vector3.one;
        }

        // Background panel
        GameObject panel = new GameObject("WindIndicator_Panel", typeof(RectTransform));
        panel.transform.SetParent(parent, false);

        RectTransform panelRect = panel.GetComponent<RectTransform>();
        panelRect.anchorMin = anchor;
        panelRect.anchorMax = anchor;
        panelRect.pivot = new Vector2(0.5f, 0.5f);
        panelRect.anchoredPosition = anchoredPosition;
        panelRect.sizeDelta = new Vector2(panelWidth, arrowSize + 80f);

        Image panelImage = panel.AddComponent<Image>();
        panelImage.color = panelColor;
        panelImage.raycastTarget = false;

        // Arrow
        GameObject arrowGO = new GameObject("Arrow", typeof(RectTransform));
        arrowGO.transform.SetParent(panel.transform, false);

        arrowRect = arrowGO.GetComponent<RectTransform>();
        arrowRect.anchorMin = new Vector2(0.5f, 1f);
        arrowRect.anchorMax = new Vector2(0.5f, 1f);
        arrowRect.pivot = new Vector2(0.5f, 0.5f);
        arrowRect.sizeDelta = new Vector2(arrowSize, arrowSize);
        arrowRect.anchoredPosition = new Vector2(0f, -(arrowSize * 0.5f + 8f));

        Image arrowImage = arrowGO.AddComponent<Image>();
        arrowImage.sprite = CreateArrowSprite();
        arrowImage.color = calmColor;
        arrowImage.raycastTarget = false;

        // Label
        if (windLabel == null)
        {
            GameObject labelGO = new GameObject("Label", typeof(RectTransform));
            labelGO.transform.SetParent(panel.transform, false);

            RectTransform labelRect = labelGO.GetComponent<RectTransform>();
            labelRect.anchorMin = new Vector2(0f, 0f);
            labelRect.anchorMax = new Vector2(1f, 0f);
            labelRect.pivot = new Vector2(0.5f, 0f);
            labelRect.sizeDelta = new Vector2(0f, 62f);
            labelRect.anchoredPosition = new Vector2(0f, 6f);

            windLabel = labelGO.AddComponent<TextMeshProUGUI>();
            windLabel.alignment = TextAlignmentOptions.Center;
            windLabel.fontSize = labelFontSize;
            windLabel.enableWordWrapping = false;
            windLabel.raycastTarget = false;
            windLabel.color = calmColor;
            if (labelFont != null) windLabel.font = labelFont;
            windLabel.text = "WIND";
        }

        visualRoot = panel;
    }

    // Draws a simple upward-pointing arrow so no art asset is needed.
    private static Sprite CreateArrowSprite()
    {
        const int size = 64;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;

        Color32[] pixels = new Color32[size * size];
        Color32 clear = new Color32(255, 255, 255, 0);
        Color32 solid = new Color32(255, 255, 255, 255);

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float nx = (x + 0.5f) / size;
                float ny = (y + 0.5f) / size; // 0 = bottom, 1 = top
                bool inside = false;

                if (ny >= 0.5f && ny <= 0.97f)
                {
                    // Arrow head: a triangle that narrows toward the tip
                    float halfWidth = Mathf.Lerp(0.32f, 0f, (ny - 0.5f) / 0.47f);
                    inside = Mathf.Abs(nx - 0.5f) <= halfWidth;
                }
                else if (ny >= 0.05f && ny < 0.5f)
                {
                    // Arrow stem
                    inside = Mathf.Abs(nx - 0.5f) <= 0.09f;
                }

                pixels[y * size + x] = inside ? solid : clear;
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply();

        return Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
    }
}