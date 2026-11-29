using System;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class JolenAimHUD : MonoBehaviour
{
    public static JolenAimHUD Instance { get; private set; }

    public enum ScreenCorner
    {
        BottomLeft,
        BottomRight,
        MiddleLeft,
        MiddleRight,
        TopLeft,
        TopRight
    }

    [Header("Custom Font")]
    [Tooltip("Assign any TextMeshPro Font Asset (.asset) here. If left empty, auto-detects your HUD font.")]
    [SerializeField] private TMP_FontAsset customFont;

    [Header("Panel Placement & Sizing")]
    [SerializeField] private ScreenCorner panelCorner = ScreenCorner.BottomLeft;
    [SerializeField] private Vector2 panelMargin = new Vector2(36f, 36f);
    [SerializeField] private Vector2 panelSize = new Vector2(430f, 246f);

    [Header("Aiming Visibility Trigger")]
    [Tooltip("Primary key held to enter aiming mode")]
    [SerializeField] private KeyCode aimKey = KeyCode.Space;
    [SerializeField] private bool showWhileHoldingAimKey = true;
    [SerializeField] private bool showWhileHoldingLeftMouse = false;
    [SerializeField] private bool autoReadFromShoot = true;
    [SerializeField] private float fadeSpeed = 16f;
    [Tooltip("Keep unchecked during gameplay; only enable temporarily to preview layout")]
    [SerializeField] private bool alwaysVisiblePreview = false;

    [Header("Range Calibration")]
    [SerializeField] private float minDisplayAngle = 0f;
    [SerializeField] private float maxDisplayAngle = 60f;
    [Tooltip("Used if Shoot.cs exposes curve in degrees/units instead of -1..1")]
    [SerializeField] private float maxCurveMagnitude = 1f;

    [Header("Card & Gauge Colors")]
    [SerializeField] private Color panelBgColor = new Color(0.93f, 0.87f, 0.77f, 0.96f);
    [SerializeField] private Color panelBorderColor = new Color(0.14f, 0.10f, 0.06f, 1f);
    [SerializeField] private Color headerTextColor = new Color(0.14f, 0.09f, 0.05f, 1f);
    [SerializeField] private Color labelTextColor = new Color(0.24f, 0.18f, 0.12f, 1f);
    [SerializeField] private Color valueHighlightColor = new Color(0.72f, 0.29f, 0.00f, 1f);
    [SerializeField] private Color trackBgColor = new Color(0.22f, 0.16f, 0.10f, 0.20f);
    [SerializeField] private Color angleBarColor = new Color(0.18f, 0.56f, 0.78f, 1f);
    [SerializeField] private Color curveBarColor = new Color(0.82f, 0.42f, 0.05f, 1f);
    [SerializeField] private Color powerLowColor = new Color(0.21f, 0.73f, 0.18f, 1f);
    [SerializeField] private Color powerMidColor = new Color(0.95f, 0.72f, 0.10f, 1f);
    [SerializeField] private Color powerHighColor = new Color(0.86f, 0.22f, 0.08f, 1f);

    // Built-in UI References
    private GameObject hudCanvasObj;
    private GameObject panelObj;
    private CanvasGroup panelCanvasGroup;
    private RectTransform panelRect;
    private RectTransform angleRowRect;
    private RectTransform curveRowRect;
    private RectTransform powerRowRect;

    private Image topAccentBar;
    private TextMeshProUGUI headerTitleText;
    private TextMeshProUGUI statusBadgeText;
    private TextMeshProUGUI angleLabelText;
    private TextMeshProUGUI curveLabelText;
    private TextMeshProUGUI powerLabelText;
    private TextMeshProUGUI angleValueText;
    private TextMeshProUGUI curveValueText;
    private TextMeshProUGUI powerValueText;

    private RectTransform angleFillRect;
    private Image angleFillImage;
    private RectTransform curveLeftFillRect;
    private RectTransform curveRightFillRect;
    private RectTransform curveMarkerRect;
    private RectTransform powerFillRect;
    private Image powerFillImage;

    // Live Telemetry State
    private float currentAngleDeg = 15f;
    private float currentCurveNormalized = 0f; // -1 (Left) to +1 (Right)
    private float currentPowerNormalized = 0f; // 0 to 1
    private bool isAiming = false;
    private bool isShooting = false;
    private bool hasExternalData = false;

    // Auto-Sync References
    private Shoot cachedShoot;
    private Rigidbody cachedJolenRb;
    private Slider cachedPowerSlider;
    private Transform cachedAimTransform;
    private bool reflectionInitialized = false;

    private MemberInfo angleMember;
    private MemberInfo minAngleMember;
    private MemberInfo maxAngleMember;
    private MemberInfo curveMember;
    private MemberInfo maxCurveMember;
    private MemberInfo powerMember;
    private MemberInfo minPowerMember;
    private MemberInfo maxPowerMember;
    private MemberInfo aimingBoolMember;
    private MemberInfo shootingBoolMember;

    public RectTransform PanelRect => panelRect;
    public RectTransform AngleRowRect => angleRowRect;
    public RectTransform CurveRowRect => curveRowRect;
    public RectTransform PowerRowRect => powerRowRect;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        AutoDetectHUDFont();
        BuildAimHUD();
        ApplyCustomFont();

        panelCanvasGroup.alpha = alwaysVisiblePreview ? 1f : 0f;
        panelObj.SetActive(alwaysVisiblePreview);
    }

    private void Start()
    {
        CacheSceneReferences();
    }

    private void OnValidate()
    {
        if (panelRect != null)
        {
            ApplyCornerAnchor(panelRect);
            panelRect.sizeDelta = panelSize;
        }
        ApplyCustomFont();
    }

    private void Update()
    {
        if (Time.timeScale <= 0f)
        {
            panelCanvasGroup.alpha = 0f;
            if (panelObj.activeSelf) panelObj.SetActive(false);
            return;
        }

        if (!hasExternalData && autoReadFromShoot)
        {
            PollShootState();
        }

        hasExternalData = false;

        // Visible ONLY while actively aiming (never while idle or in flight)
        bool strictlyAiming = isAiming && !isShooting;
        bool shouldShow = alwaysVisiblePreview || strictlyAiming;
        float targetAlpha = shouldShow ? 1f : 0f;

        if (shouldShow && !panelObj.activeSelf)
        {
            panelObj.SetActive(true);
        }

        panelCanvasGroup.alpha = Mathf.MoveTowards(panelCanvasGroup.alpha, targetAlpha, Time.unscaledDeltaTime * fadeSpeed);

        if (panelCanvasGroup.alpha <= 0.005f && !shouldShow)
        {
            if (panelObj.activeSelf) panelObj.SetActive(false);
            return;
        }

        RefreshVisuals();
    }

    private void OnDestroy()
    {
        if (hudCanvasObj != null)
        {
            Destroy(hudCanvasObj);
        }
    }

    public void SetCustomFont(TMP_FontAsset fontAsset)
    {
        customFont = fontAsset;
        ApplyCustomFont();
    }

    /// <summary>
    /// Call this from Shoot.cs during Update() to feed exact telemetry and aiming state.
    /// </summary>
    public void SetAimData(float angleDegrees, float curveNormalized, float powerNormalized, bool aiming, bool shooting = false)
    {
        currentAngleDeg = angleDegrees;
        currentCurveNormalized = Mathf.Clamp(curveNormalized, -1f, 1f);
        currentPowerNormalized = Mathf.Clamp01(powerNormalized);
        isAiming = aiming;
        isShooting = shooting;
        hasExternalData = true;
    }

    public void ShowAimPanel(bool show)
    {
        isAiming = show;
        if (!show) isShooting = false;
    }

    // ---------------------------------------------------------------
    //  STRICT AIMING & TELEMETRY SYNC
    // ---------------------------------------------------------------
    private void CacheSceneReferences()
    {
        if (reflectionInitialized) return;
        reflectionInitialized = true;

        if (cachedPowerSlider == null)
        {
            cachedPowerSlider = FindFirstObjectByType<Slider>();
        }

        cachedShoot = FindFirstObjectByType<Shoot>();
        if (cachedShoot == null) return;

        cachedJolenRb = cachedShoot.GetComponentInChildren<Rigidbody>();
        Type t = cachedShoot.GetType();
        BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        // Angle & Bounds
        angleMember = FindNumericMember(t, flags,
            new[] { "currentangle", "launchangle", "verticalangle", "aimangle", "shootangle", "elevationangle", "angle", "pitch", "elevation", "tilt" },
            new[] { "min", "max", "speed", "rate", "step", "sensitiv", "default", "start", "initial", "offset" });
        minAngleMember = FindNumericMember(t, flags, new[] { "minangle", "minverticalangle", "minpitch", "minelevation" }, null);
        maxAngleMember = FindNumericMember(t, flags, new[] { "maxangle", "maxverticalangle", "maxpitch", "maxelevation" }, null);

        // Curve & Bounds
        curveMember = FindNumericMember(t, flags,
            new[] { "curveamount", "currentcurve", "horizontalcurve", "curveforce", "curve", "spin", "bend", "swerve", "curl", "sideforce" },
            new[] { "min", "max", "speed", "rate", "step", "sensitiv", "multiplier" });
        maxCurveMember = FindNumericMember(t, flags, new[] { "maxcurve", "maxcurveamount", "maxspin", "maxbend" }, null);

        // Power / Force & Bounds
        powerMember = FindNumericMember(t, flags,
            new[] { "currentpower", "chargepower", "shotpower", "shootpower", "currentforce", "shootforce", "launchforce", "power", "force", "charge", "strength" },
            new[] { "min", "max", "speed", "rate", "step", "sensitiv", "multiplier", "upward", "curve", "side", "wind", "gravity", "drag" });
        minPowerMember = FindNumericMember(t, flags, new[] { "minpower", "minforce", "minshootforce", "mincharge" }, null);
        maxPowerMember = FindNumericMember(t, flags, new[] { "maxpower", "maxshotpower", "maxforce", "maxshootforce", "maxcharge" }, null);

        // Strict Runtime State Booleans (excludes config flags like enableAiming / canAim)
        aimingBoolMember = FindBoolMember(t, flags,
            new[] { "ischarging", "isaiming", "isholding", "isdragging", "charging", "aiming" },
            new[] { "enable", "allow", "can", "use", "show", "has", "mode", "ui", "line", "dot" });

        shootingBoolMember = FindBoolMember(t, flags,
            new[] { "isshooting", "isflying", "hasshot", "shotinprogress", "launched", "ismoving" },
            new[] { "enable", "allow", "can", "use", "show", "mode", "ui" });

        // Aim / Fire Transform fallback for pitch angle
        MemberInfo aimTfMember = FindTransformMember(t, flags, new[] { "firepoint", "shootpoint", "aimpoint", "launchpoint", "arrow", "aim", "pivot", "muzzle" });
        if (aimTfMember != null)
        {
            object raw = (aimTfMember is FieldInfo f) ? f.GetValue(cachedShoot) : ((PropertyInfo)aimTfMember).GetValue(cachedShoot);
            if (raw is Transform tf) cachedAimTransform = tf;
            else if (raw is GameObject go) cachedAimTransform = go.transform;
        }
    }

    private void PollShootState()
    {
        if (cachedShoot == null && cachedPowerSlider == null)
        {
            CacheSceneReferences();
        }

        // 1. Check whether the jolen is currently moving/in flight
        if (cachedShoot != null && TryReadBool(cachedShoot, shootingBoolMember, out bool shootFlag))
        {
            isShooting = shootFlag;
        }
        else if (cachedJolenRb != null)
        {
#if UNITY_6000_0_OR_NEWER
            float speedSq = cachedJolenRb.linearVelocity.sqrMagnitude;
#else
            float speedSq = cachedJolenRb.velocity.sqrMagnitude;
#endif
            isShooting = speedSq > 0.15f;
        }
        else
        {
            isShooting = false;
        }

        // 2. Check whether the player is actively aiming right now
        bool keyHeld = (showWhileHoldingAimKey && Input.GetKey(aimKey)) ||
                       (showWhileHoldingLeftMouse && Input.GetMouseButton(0));

        if (cachedShoot != null && TryReadBool(cachedShoot, aimingBoolMember, out bool scriptAiming))
        {
            isAiming = scriptAiming && !isShooting;
        }
        else
        {
            isAiming = keyHeld && !isShooting;
        }

        if (!isAiming)
        {
            currentCurveNormalized = 0f;
            currentPowerNormalized = 0f;
            return;
        }

        // 3. Read Angle while aiming
        bool gotAngle = false;
        if (cachedShoot != null && TryReadFloat(cachedShoot, angleMember, out float ang))
        {
            currentAngleDeg = ang;
            gotAngle = true;

            if (TryReadFloat(cachedShoot, minAngleMember, out float minA)) minDisplayAngle = minA;
            if (TryReadFloat(cachedShoot, maxAngleMember, out float maxA) && maxA > minDisplayAngle) maxDisplayAngle = maxA;
        }
        else if (cachedAimTransform != null)
        {
            float rawPitch = cachedAimTransform.localEulerAngles.x;
            if (rawPitch > 180f) rawPitch -= 360f;
            currentAngleDeg = Mathf.Abs(rawPitch);
            gotAngle = true;
        }

        if (!gotAngle)
        {
            if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow))
                currentAngleDeg = Mathf.Clamp(currentAngleDeg + 35f * Time.deltaTime, minDisplayAngle, maxDisplayAngle);
            if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow))
                currentAngleDeg = Mathf.Clamp(currentAngleDeg - 35f * Time.deltaTime, minDisplayAngle, maxDisplayAngle);
        }

        // 4. Read Curve while aiming
        bool gotCurve = false;
        if (cachedShoot != null && TryReadFloat(cachedShoot, curveMember, out float crv))
        {
            float denom = maxCurveMagnitude;
            if (TryReadFloat(cachedShoot, maxCurveMember, out float maxC) && maxC > 0.001f)
            {
                denom = maxC;
            }
            currentCurveNormalized = Mathf.Clamp(crv / Mathf.Max(0.001f, denom), -1f, 1f);
            gotCurve = true;
        }

        if (!gotCurve)
        {
            float h = Input.GetAxisRaw("Horizontal");
            currentCurveNormalized = Mathf.MoveTowards(currentCurveNormalized, h, Time.deltaTime * 2.5f);
        }

        // 5. Read Power while aiming
        bool gotPower = false;
        if (cachedShoot != null && TryReadFloat(cachedShoot, powerMember, out float pwr))
        {
            float minP = 0f;
            TryReadFloat(cachedShoot, minPowerMember, out minP);

            if (TryReadFloat(cachedShoot, maxPowerMember, out float maxP) && maxP > minP + 0.001f)
            {
                currentPowerNormalized = Mathf.Clamp01(Mathf.InverseLerp(minP, maxP, pwr));
                gotPower = true;
            }
            else if (pwr >= 0f && pwr <= 1.001f)
            {
                currentPowerNormalized = Mathf.Clamp01(pwr);
                gotPower = true;
            }
        }

        if (!gotPower && cachedPowerSlider != null)
        {
            currentPowerNormalized = Mathf.Clamp01(cachedPowerSlider.normalizedValue);
        }
    }

    private MemberInfo FindNumericMember(Type type, BindingFlags flags, string[] includeTokens, string[] excludeTokens)
    {
        MemberInfo bestMatch = null;
        int bestPriority = int.MaxValue;

        foreach (FieldInfo f in type.GetFields(flags))
        {
            if (f.FieldType != typeof(float) && f.FieldType != typeof(int) && f.FieldType != typeof(double)) continue;
            int priority = ScoreMemberName(f.Name.ToLowerInvariant(), includeTokens, excludeTokens);
            if (priority < bestPriority)
            {
                bestPriority = priority;
                bestMatch = f;
            }
        }

        foreach (PropertyInfo p in type.GetProperties(flags))
        {
            if (!p.CanRead) continue;
            if (p.PropertyType != typeof(float) && p.PropertyType != typeof(int) && p.PropertyType != typeof(double)) continue;
            int priority = ScoreMemberName(p.Name.ToLowerInvariant(), includeTokens, excludeTokens);
            if (priority < bestPriority)
            {
                bestPriority = priority;
                bestMatch = p;
            }
        }

        return bestMatch;
    }

    private int ScoreMemberName(string lowerName, string[] includeTokens, string[] excludeTokens)
    {
        if (excludeTokens != null)
        {
            for (int i = 0; i < excludeTokens.Length; i++)
            {
                if (lowerName.Contains(excludeTokens[i])) return int.MaxValue;
            }
        }

        for (int i = 0; i < includeTokens.Length; i++)
        {
            if (lowerName == includeTokens[i]) return i;
            if (lowerName.Contains(includeTokens[i])) return i + 50;
        }

        return int.MaxValue;
    }

    private MemberInfo FindBoolMember(Type type, BindingFlags flags, string[] includeTokens, string[] excludeTokens)
    {
        MemberInfo bestMatch = null;
        int bestPriority = int.MaxValue;

        foreach (FieldInfo f in type.GetFields(flags))
        {
            if (f.FieldType != typeof(bool)) continue;
            int priority = ScoreMemberName(f.Name.ToLowerInvariant(), includeTokens, excludeTokens);
            if (priority < bestPriority)
            {
                bestPriority = priority;
                bestMatch = f;
            }
        }

        foreach (PropertyInfo p in type.GetProperties(flags))
        {
            if (!p.CanRead || p.PropertyType != typeof(bool)) continue;
            int priority = ScoreMemberName(p.Name.ToLowerInvariant(), includeTokens, excludeTokens);
            if (priority < bestPriority)
            {
                bestPriority = priority;
                bestMatch = p;
            }
        }

        return bestMatch;
    }

    private MemberInfo FindTransformMember(Type type, BindingFlags flags, string[] includeTokens)
    {
        foreach (FieldInfo f in type.GetFields(flags))
        {
            if (f.FieldType != typeof(Transform) && f.FieldType != typeof(GameObject)) continue;
            string n = f.Name.ToLowerInvariant();
            for (int i = 0; i < includeTokens.Length; i++)
                if (n.Contains(includeTokens[i])) return f;
        }
        return null;
    }

    private bool TryReadFloat(object target, MemberInfo member, out float value)
    {
        value = 0f;
        if (member == null || target == null) return false;
        try
        {
            object raw = (member is FieldInfo f) ? f.GetValue(target) : ((PropertyInfo)member).GetValue(target);
            if (raw is float fl) { value = fl; return true; }
            if (raw is double db) { value = (float)db; return true; }
            if (raw is int i) { value = i; return true; }
        }
        catch { }
        return false;
    }

    private bool TryReadBool(object target, MemberInfo member, out bool value)
    {
        value = false;
        if (member == null || target == null) return false;
        try
        {
            object raw = (member is FieldInfo f) ? f.GetValue(target) : ((PropertyInfo)member).GetValue(target);
            if (raw is bool b) { value = b; return true; }
        }
        catch { }
        return false;
    }

    // ---------------------------------------------------------------
    //  UPDATE GAUGES & NUMERIC READOUTS
    // ---------------------------------------------------------------
    private void RefreshVisuals()
    {
        if (statusBadgeText != null)
        {
            statusBadgeText.text = "AIMING";
            statusBadgeText.color = valueHighlightColor;
        }

        // 1. Angle
        float angleNorm = Mathf.Clamp01(Mathf.InverseLerp(minDisplayAngle, maxDisplayAngle, currentAngleDeg));
        if (angleValueText != null)
        {
            angleValueText.text = $"{currentAngleDeg:0.0}°";
        }
        if (angleFillRect != null)
        {
            angleFillRect.anchorMin = Vector2.zero;
            angleFillRect.anchorMax = new Vector2(angleNorm, 1f);
            angleFillRect.offsetMin = Vector2.zero;
            angleFillRect.offsetMax = Vector2.zero;
        }

        // 2. Curve (Bidirectional Center-Zero Gauge)
        float c = Mathf.Clamp(currentCurveNormalized, -1f, 1f);
        if (curveValueText != null)
        {
            if (Mathf.Abs(c) < 0.03f)
            {
                curveValueText.text = "0%  STRAIGHT";
            }
            else if (c < 0f)
            {
                curveValueText.text = $"◀ {Mathf.RoundToInt(Mathf.Abs(c) * 100f)}% L";
            }
            else
            {
                curveValueText.text = $"{Mathf.RoundToInt(c * 100f)}% R ▶";
            }
        }

        if (curveLeftFillRect != null && curveRightFillRect != null && curveMarkerRect != null)
        {
            float leftMin = c < 0f ? 0.5f + (c * 0.5f) : 0.5f;
            curveLeftFillRect.anchorMin = new Vector2(leftMin, 0f);
            curveLeftFillRect.anchorMax = new Vector2(0.5f, 1f);
            curveLeftFillRect.offsetMin = Vector2.zero;
            curveLeftFillRect.offsetMax = Vector2.zero;

            float rightMax = c > 0f ? 0.5f + (c * 0.5f) : 0.5f;
            curveRightFillRect.anchorMin = new Vector2(0.5f, 0f);
            curveRightFillRect.anchorMax = new Vector2(rightMax, 1f);
            curveRightFillRect.offsetMin = Vector2.zero;
            curveRightFillRect.offsetMax = Vector2.zero;

            float markerX = 0.5f + (c * 0.5f);
            curveMarkerRect.anchorMin = new Vector2(markerX, 0f);
            curveMarkerRect.anchorMax = new Vector2(markerX, 1f);
            curveMarkerRect.anchoredPosition = Vector2.zero;
        }

        // 3. Power
        float p = Mathf.Clamp01(currentPowerNormalized);
        Color pColor = p < 0.5f
            ? Color.Lerp(powerLowColor, powerMidColor, p * 2f)
            : Color.Lerp(powerMidColor, powerHighColor, (p - 0.5f) * 2f);

        if (powerValueText != null)
        {
            powerValueText.text = $"{Mathf.RoundToInt(p * 100f)}%";
            powerValueText.color = p > 0.85f ? powerHighColor : valueHighlightColor;
        }

        if (powerFillRect != null && powerFillImage != null)
        {
            powerFillRect.anchorMin = Vector2.zero;
            powerFillRect.anchorMax = new Vector2(p, 1f);
            powerFillRect.offsetMin = Vector2.zero;
            powerFillRect.offsetMax = Vector2.zero;
            powerFillImage.color = pColor;
        }

        if (topAccentBar != null)
        {
            topAccentBar.color = pColor;
        }
    }

    // ---------------------------------------------------------------
    //  FONT & SELF-CONTAINED PANEL BUILDER
    // ---------------------------------------------------------------
    private void AutoDetectHUDFont()
    {
        if (customFont != null) return;

        TextMeshProUGUI[] texts = FindObjectsByType<TextMeshProUGUI>(FindObjectsSortMode.None);
        foreach (var t in texts)
        {
            if (t != null && t.font != null &&
                (t.text.Contains("Ground:") || t.text.Contains("Wind") || t.text.Contains("TUTORIAL") || t.text.Contains("Jolens")))
            {
                customFont = t.font;
                break;
            }
        }
    }

    private void ApplyCustomFont()
    {
        if (customFont == null) return;
        if (headerTitleText != null) headerTitleText.font = customFont;
        if (statusBadgeText != null) statusBadgeText.font = customFont;
        if (angleLabelText != null) angleLabelText.font = customFont;
        if (curveLabelText != null) curveLabelText.font = customFont;
        if (powerLabelText != null) powerLabelText.font = customFont;
        if (angleValueText != null) angleValueText.font = customFont;
        if (curveValueText != null) curveValueText.font = customFont;
        if (powerValueText != null) powerValueText.font = customFont;
    }

    private void BuildAimHUD()
    {
        if (hudCanvasObj != null) return;

        hudCanvasObj = new GameObject("JolenAimHUDCanvas");
        hudCanvasObj.transform.SetParent(transform, false);

        Canvas canvas = hudCanvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 25;

        CanvasScaler scaler = hudCanvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        // Root Card
        panelObj = new GameObject("AimTelemetryPanel", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
        panelObj.transform.SetParent(hudCanvasObj.transform, false);

        panelCanvasGroup = panelObj.GetComponent<CanvasGroup>();
        panelCanvasGroup.blocksRaycasts = false;
        panelCanvasGroup.interactable = false;

        panelRect = panelObj.GetComponent<RectTransform>();
        ApplyCornerAnchor(panelRect);
        panelRect.sizeDelta = panelSize;

        Image cardBg = panelObj.GetComponent<Image>();
        cardBg.color = panelBgColor;
        cardBg.raycastTarget = false;

        Outline cardBorder = panelObj.AddComponent<Outline>();
        cardBorder.effectColor = panelBorderColor;
        cardBorder.effectDistance = new Vector2(3f, -3f);

        // Top Color Accent Bar
        GameObject accentObj = new GameObject("TopAccentBar", typeof(RectTransform), typeof(Image));
        accentObj.transform.SetParent(panelObj.transform, false);
        RectTransform accentRt = accentObj.GetComponent<RectTransform>();
        accentRt.anchorMin = new Vector2(0f, 1f);
        accentRt.anchorMax = new Vector2(1f, 1f);
        accentRt.pivot = new Vector2(0.5f, 1f);
        accentRt.anchoredPosition = Vector2.zero;
        accentRt.sizeDelta = new Vector2(0f, 10f);
        topAccentBar = accentObj.GetComponent<Image>();
        topAccentBar.color = powerLowColor;
        topAccentBar.raycastTarget = false;

        // Header Row
        headerTitleText = CreateText("HeaderTitle", panelObj.transform,
            new Vector2(20f, -18f), new Vector2(-140f, -46f),
            18f, FontStyles.Bold, TextAlignmentOptions.Left, headerTextColor);
        headerTitleText.text = "SHOT CONTROLS";

        statusBadgeText = CreateText("StatusBadge", panelObj.transform,
            new Vector2(220f, -18f), new Vector2(-20f, -46f),
            16f, FontStyles.Bold, TextAlignmentOptions.Right, valueHighlightColor);
        statusBadgeText.text = "AIMING";

        CreateDivider(panelObj.transform, -50f);

        // Row 1: ANGLE
        angleRowRect = CreateStandardGaugeRow(
            "AngleRow", panelObj.transform, -60f,
            "ANGLE [W/S]", "15.0°", angleBarColor,
            out angleLabelText, out angleValueText, out angleFillRect, out angleFillImage);

        // Row 2: CURVE
        curveRowRect = CreateCurveGaugeRow(
            "CurveRow", panelObj.transform, -120f,
            "CURVE [A/D]", "0%  STRAIGHT",
            out curveLabelText, out curveValueText, out curveLeftFillRect, out curveRightFillRect, out curveMarkerRect);

        // Row 3: POWER
        powerRowRect = CreateStandardGaugeRow(
            "PowerRow", panelObj.transform, -180f,
            "POWER [SPACE]", "0%", powerLowColor,
            out powerLabelText, out powerValueText, out powerFillRect, out powerFillImage);
    }

    private void ApplyCornerAnchor(RectTransform rt)
    {
        switch (panelCorner)
        {
            case ScreenCorner.BottomLeft:
                rt.anchorMin = new Vector2(0f, 0f);
                rt.anchorMax = new Vector2(0f, 0f);
                rt.pivot = new Vector2(0f, 0f);
                rt.anchoredPosition = new Vector2(panelMargin.x, panelMargin.y);
                break;

            case ScreenCorner.BottomRight:
                rt.anchorMin = new Vector2(1f, 0f);
                rt.anchorMax = new Vector2(1f, 0f);
                rt.pivot = new Vector2(1f, 0f);
                rt.anchoredPosition = new Vector2(-panelMargin.x, panelMargin.y);
                break;

            case ScreenCorner.MiddleLeft:
                rt.anchorMin = new Vector2(0f, 0.5f);
                rt.anchorMax = new Vector2(0f, 0.5f);
                rt.pivot = new Vector2(0f, 0.5f);
                rt.anchoredPosition = new Vector2(panelMargin.x, 0f);
                break;

            case ScreenCorner.MiddleRight:
                rt.anchorMin = new Vector2(1f, 0.5f);
                rt.anchorMax = new Vector2(1f, 0.5f);
                rt.pivot = new Vector2(1f, 0.5f);
                rt.anchoredPosition = new Vector2(-panelMargin.x, 0f);
                break;

            case ScreenCorner.TopLeft:
                rt.anchorMin = new Vector2(0f, 1f);
                rt.anchorMax = new Vector2(0f, 1f);
                rt.pivot = new Vector2(0f, 1f);
                rt.anchoredPosition = new Vector2(panelMargin.x, -panelMargin.y);
                break;

            case ScreenCorner.TopRight:
                rt.anchorMin = new Vector2(1f, 1f);
                rt.anchorMax = new Vector2(1f, 1f);
                rt.pivot = new Vector2(1f, 1f);
                rt.anchoredPosition = new Vector2(-panelMargin.x, -panelMargin.y);
                break;
        }
    }

    private RectTransform CreateStandardGaugeRow(
        string rowName, Transform parent, float topY,
        string label, string defaultVal, Color fillColor,
        out TextMeshProUGUI labelTmp, out TextMeshProUGUI valueTmp,
        out RectTransform fillRt, out Image fillImg)
    {
        GameObject rowObj = new GameObject(rowName, typeof(RectTransform));
        rowObj.transform.SetParent(parent, false);

        RectTransform rowRt = rowObj.GetComponent<RectTransform>();
        rowRt.anchorMin = new Vector2(0f, 1f);
        rowRt.anchorMax = new Vector2(1f, 1f);
        rowRt.pivot = new Vector2(0.5f, 1f);
        rowRt.offsetMin = new Vector2(20f, topY - 50f);
        rowRt.offsetMax = new Vector2(-20f, topY);

        labelTmp = CreateText("Label", rowRt,
            new Vector2(0f, 0f), new Vector2(-150f, -24f),
            16f, FontStyles.Bold, TextAlignmentOptions.Left, labelTextColor);
        labelTmp.text = label;

        valueTmp = CreateText("Value", rowRt,
            new Vector2(160f, 0f), new Vector2(0f, -24f),
            17f, FontStyles.Bold, TextAlignmentOptions.Right, valueHighlightColor);
        valueTmp.text = defaultVal;

        // Track
        GameObject trackObj = new GameObject("Track", typeof(RectTransform), typeof(Image));
        trackObj.transform.SetParent(rowRt, false);
        RectTransform trackRt = trackObj.GetComponent<RectTransform>();
        trackRt.anchorMin = new Vector2(0f, 1f);
        trackRt.anchorMax = new Vector2(1f, 1f);
        trackRt.pivot = new Vector2(0.5f, 1f);
        trackRt.offsetMin = new Vector2(0f, -44f);
        trackRt.offsetMax = new Vector2(0f, -28f);

        Image trackImg = trackObj.GetComponent<Image>();
        trackImg.color = trackBgColor;
        trackImg.raycastTarget = false;

        Outline trackBorder = trackObj.AddComponent<Outline>();
        trackBorder.effectColor = new Color(0.18f, 0.13f, 0.08f, 0.45f);
        trackBorder.effectDistance = new Vector2(1.5f, -1.5f);

        // Anchor-Scaled Fill
        GameObject fillObj = new GameObject("Fill", typeof(RectTransform), typeof(Image));
        fillObj.transform.SetParent(trackRt, false);
        fillRt = fillObj.GetComponent<RectTransform>();
        fillRt.anchorMin = Vector2.zero;
        fillRt.anchorMax = new Vector2(0.25f, 1f);
        fillRt.offsetMin = Vector2.zero;
        fillRt.offsetMax = Vector2.zero;

        fillImg = fillObj.GetComponent<Image>();
        fillImg.color = fillColor;
        fillImg.raycastTarget = false;

        return rowRt;
    }

    private RectTransform CreateCurveGaugeRow(
        string rowName, Transform parent, float topY,
        string label, string defaultVal,
        out TextMeshProUGUI labelTmp, out TextMeshProUGUI valueTmp,
        out RectTransform leftFill, out RectTransform rightFill, out RectTransform markerPip)
    {
        GameObject rowObj = new GameObject(rowName, typeof(RectTransform));
        rowObj.transform.SetParent(parent, false);

        RectTransform rowRt = rowObj.GetComponent<RectTransform>();
        rowRt.anchorMin = new Vector2(0f, 1f);
        rowRt.anchorMax = new Vector2(1f, 1f);
        rowRt.pivot = new Vector2(0.5f, 1f);
        rowRt.offsetMin = new Vector2(20f, topY - 50f);
        rowRt.offsetMax = new Vector2(-20f, topY);

        labelTmp = CreateText("Label", rowRt,
            new Vector2(0f, 0f), new Vector2(-170f, -24f),
            16f, FontStyles.Bold, TextAlignmentOptions.Left, labelTextColor);
        labelTmp.text = label;

        valueTmp = CreateText("Value", rowRt,
            new Vector2(150f, 0f), new Vector2(0f, -24f),
            17f, FontStyles.Bold, TextAlignmentOptions.Right, valueHighlightColor);
        valueTmp.text = defaultVal;

        // Track
        GameObject trackObj = new GameObject("CurveTrack", typeof(RectTransform), typeof(Image));
        trackObj.transform.SetParent(rowRt, false);
        RectTransform trackRt = trackObj.GetComponent<RectTransform>();
        trackRt.anchorMin = new Vector2(0f, 1f);
        trackRt.anchorMax = new Vector2(1f, 1f);
        trackRt.pivot = new Vector2(0.5f, 1f);
        trackRt.offsetMin = new Vector2(0f, -44f);
        trackRt.offsetMax = new Vector2(0f, -28f);

        Image trackImg = trackObj.GetComponent<Image>();
        trackImg.color = trackBgColor;
        trackImg.raycastTarget = false;

        Outline trackBorder = trackObj.AddComponent<Outline>();
        trackBorder.effectColor = new Color(0.18f, 0.13f, 0.08f, 0.45f);
        trackBorder.effectDistance = new Vector2(1.5f, -1.5f);

        // Left Curve Fill
        GameObject leftObj = new GameObject("LeftFill", typeof(RectTransform), typeof(Image));
        leftObj.transform.SetParent(trackRt, false);
        leftFill = leftObj.GetComponent<RectTransform>();
        Image leftImg = leftObj.GetComponent<Image>();
        leftImg.color = curveBarColor;
        leftImg.raycastTarget = false;

        // Right Curve Fill
        GameObject rightObj = new GameObject("RightFill", typeof(RectTransform), typeof(Image));
        rightObj.transform.SetParent(trackRt, false);
        rightFill = rightObj.GetComponent<RectTransform>();
        Image rightImg = rightObj.GetComponent<Image>();
        rightImg.color = curveBarColor;
        rightImg.raycastTarget = false;

        // Center Reference Tick
        GameObject centerTick = new GameObject("CenterTick", typeof(RectTransform), typeof(Image));
        centerTick.transform.SetParent(trackRt, false);
        RectTransform tickRt = centerTick.GetComponent<RectTransform>();
        tickRt.anchorMin = new Vector2(0.5f, 0f);
        tickRt.anchorMax = new Vector2(0.5f, 1f);
        tickRt.pivot = new Vector2(0.5f, 0.5f);
        tickRt.sizeDelta = new Vector2(3f, 6f);
        Image tickImg = centerTick.GetComponent<Image>();
        tickImg.color = panelBorderColor;
        tickImg.raycastTarget = false;

        // Moving Marker Pip
        GameObject pipObj = new GameObject("CurvePip", typeof(RectTransform), typeof(Image));
        pipObj.transform.SetParent(trackRt, false);
        markerPip = pipObj.GetComponent<RectTransform>();
        markerPip.anchorMin = new Vector2(0.5f, 0f);
        markerPip.anchorMax = new Vector2(0.5f, 1f);
        markerPip.pivot = new Vector2(0.5f, 0.5f);
        markerPip.sizeDelta = new Vector2(8f, 8f);
        Image pipImg = pipObj.GetComponent<Image>();
        pipImg.color = headerTextColor;
        pipImg.raycastTarget = false;

        return rowRt;
    }

    private void CreateDivider(Transform parent, float topY)
    {
        GameObject div = new GameObject("HeaderDivider", typeof(RectTransform), typeof(Image));
        div.transform.SetParent(parent, false);
        RectTransform rt = div.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.offsetMin = new Vector2(20f, topY - 2f);
        rt.offsetMax = new Vector2(-20f, topY);
        Image img = div.GetComponent<Image>();
        img.color = new Color(0.25f, 0.18f, 0.12f, 0.25f);
        img.raycastTarget = false;
    }

    private TextMeshProUGUI CreateText(string objName, Transform parent, Vector2 topLeft, Vector2 bottomRight, float size, FontStyles style, TextAlignmentOptions align, Color color)
    {
        GameObject obj = new GameObject(objName, typeof(RectTransform));
        obj.transform.SetParent(parent, false);

        RectTransform rt = obj.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.offsetMin = new Vector2(topLeft.x, bottomRight.y);
        rt.offsetMax = new Vector2(bottomRight.x, topLeft.y);

        TextMeshProUGUI tmp = obj.AddComponent<TextMeshProUGUI>();
        if (customFont != null) tmp.font = customFont;
        tmp.fontSize = size;
        tmp.fontStyle = style;
        tmp.alignment = align;
        tmp.color = color;
        tmp.enableWordWrapping = false;
        tmp.raycastTarget = false;
        return tmp;
    }
}