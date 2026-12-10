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

    [Header("Rock Push (F = ma)")]
    [Tooltip("Adds two lines: the sideways push on the selected rock (a = F / m) and how far it drifts at the distance below.")]
    [SerializeField] private bool showRockPush = true;
    [Tooltip("Distance (m) the drift number is worked out for.")]
    [SerializeField] private float driftDistance = 20f;
    [Tooltip("The pull (percent of the full pull) used for the drift number while the player is not pulling. While pulling, the real pull is used.")]
    [SerializeField] private float driftPullPercent = 70f;
    [Tooltip("Width of the auto-built panel when the rock lines are shown.")]
    [SerializeField] private float rockPushPanelWidth = 300f;

    [Header("Miss Hint")]
    [Tooltip("After a rock lands without hitting, a short line under the panel says how the wind changed the shot and what to do. The wind area decides when (Miss Hints).")]
    [SerializeField] private bool showMissHint = true;
    [SerializeField] private float missHintSeconds = 4f;
    [SerializeField] private float missHintFontSize = 22f;
    [SerializeField] private float missHintWidth = 460f;

    [Header("Visibility")]
    [Tooltip("Hide the indicator while the game is paused or a menu is open (Time.timeScale = 0).")]
    [SerializeField] private bool hideWhenPaused = true;
    [Tooltip("ON: only show while the camera is inside a wind zone's box. OFF: show whenever any wind zone is active.")]
    [SerializeField] private bool onlyWhenInsideZone = false;

    private TextMeshProUGUI hintLabel;
    private float hintUntil;
    private Camera cam;
    private PlayerShoot shooter;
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

    private void OnEnable()
    {
        WindZoneTirador.MissHint += OnMissHint;
    }

    private void OnDisable()
    {
        WindZoneTirador.MissHint -= OnMissHint;
        if (hintLabel != null) hintLabel.gameObject.SetActive(false);
    }

    private void OnMissHint(string message)
    {
        if (!showMissHint) return;
        if (hintLabel == null) BuildHintLabel();
        if (hintLabel == null) return;
        hintLabel.text = message;
        hintLabel.gameObject.SetActive(true);
        hintUntil = Time.unscaledTime + missHintSeconds;
    }

    private void BuildHintLabel()
    {
        Transform parent = visualRoot != null ? visualRoot.transform : (windLabel != null ? windLabel.transform.parent : null);
        if (parent == null) return;

        GameObject go = new GameObject("MissHint", typeof(RectTransform));
        go.transform.SetParent(parent, false);
        RectTransform rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = new Vector2(0f, -8f);
        rt.sizeDelta = new Vector2(missHintWidth, 64f);

        hintLabel = go.AddComponent<TextMeshProUGUI>();
        hintLabel.alignment = TextAlignmentOptions.Top;
        hintLabel.fontSize = missHintFontSize;
        hintLabel.enableWordWrapping = true;
        hintLabel.raycastTarget = false;
        hintLabel.color = gustColor;
        TMP_FontAsset f = labelFont != null ? labelFont : (windLabel != null ? windLabel.font : null);
        if (f != null) hintLabel.font = f;
        go.SetActive(false);
    }

    private void Update()
    {
        if (hintLabel != null && hintLabel.gameObject.activeSelf && Time.unscaledTime > hintUntil)
            hintLabel.gameObject.SetActive(false);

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
        bool turning = zone.TurningSoon;
        bool warning = !gusting && ((zone.GustsEnabled && zone.SecondsUntilGust <= gustWarningSeconds) || turning);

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
            else if (turning) line2 = "Wind turning!";
            else if (warning) line2 = "Gust incoming";
            else line2 = "Pushes " + pushWord;

            string text = line1 + "\n" + line2;
            if (showRockPush && hasSidewaysWind) text += RockPushLines(zone, wind);
            windLabel.text = text;
            windLabel.color = tint;
        }
    }

    // Two lines about the rock that will be fired: its mass with the sideways push (a = F / m), and the drift that gives
    private string RockPushLines(WindZoneTirador zone, Vector3 wind)
    {
        if (shooter == null) shooter = FindObjectOfType<PlayerShoot>();
        if (shooter == null || shooter.CurrentAmmo == null) return "\nPick up a rock";

        float mass = shooter.CurrentAmmo.mass;
        float accel = zone.AccelerationFor(mass);

        // Speed of the rock: the real pull while pulling, else the reference pull
        float speed = shooter.CurrentLaunchSpeed;
        if (speed < 0.1f) speed = shooter.LaunchSpeedAtPullPercent(driftPullPercent, mass);

        // Sideways part of the wind, seen from the player (positive = right)
        Vector3 fwd = Vector3.ProjectOnPlane(cam != null ? cam.transform.forward : Vector3.forward, Vector3.up);
        if (fwd.sqrMagnitude < 0.0001f) fwd = Vector3.forward;
        fwd.Normalize();
        float side = Vector3.Dot(wind, Vector3.Cross(Vector3.up, fwd));

        float t = driftDistance / Mathf.Max(1f, speed);
        float drift = 0.5f * accel * side * t * t;

        // Show real meters (the physics itself keeps using game units)
        float mpu = GameManagerTirador.Instance != null ? GameManagerTirador.Instance.MetersPerUnit : 1f;
        float shownDrift = drift * mpu;
        float shownDistance = driftDistance * mpu;

        string line3 = PhysicsText.Mass(mass) + " rock: pushed " + accel.ToString("0.0") + " m/s\u00B2";
        string line4 = Mathf.Abs(shownDrift) < 0.05f
            ? "No drift at " + shownDistance.ToString("0") + " m"
            : "Drifts " + Mathf.Abs(shownDrift).ToString("0.0") + " m " + (shownDrift > 0f ? "RIGHT" : "LEFT") + " at " + shownDistance.ToString("0") + " m";
        return "\n" + line3 + "\n" + line4;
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
        float extraHeight = showRockPush ? 54f : 0f;
        panelRect.sizeDelta = new Vector2(showRockPush ? Mathf.Max(panelWidth, rockPushPanelWidth) : panelWidth, arrowSize + 80f + extraHeight);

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
            labelRect.sizeDelta = new Vector2(0f, 62f + extraHeight);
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