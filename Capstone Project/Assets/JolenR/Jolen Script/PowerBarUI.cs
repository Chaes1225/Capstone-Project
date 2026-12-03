using UnityEngine;
using UnityEngine.UI;
using TMPro;

[RequireComponent(typeof(Slider))]
public class JolenPowerBarUI : MonoBehaviour
{
    [Header("Right-Side Screen Positioning")]
    [SerializeField] private bool autoConfigureLayout = true;
    [Tooltip("X = offset from the right edge of the screen (negative moves left). Y = vertical offset from screen center.")]
    [SerializeField] private Vector2 screenAnchoredPosition = new Vector2(-36f, 0f);
    [SerializeField] private Vector2 barSize = new Vector2(44f, 340f);

    [Header("Theme Colors (Matches Inventory & Briefing UI)")]
    [SerializeField] private Color outerBorderColor = new Color(0.12f, 0.09f, 0.06f, 1f);
    [SerializeField] private Color bezelFrameColor = new Color(0.84f, 0.73f, 0.57f, 0.96f);
    [SerializeField] private Color innerTrackColor = new Color(0.09f, 0.07f, 0.06f, 0.94f);
    [SerializeField] private Color tickMarkColor = new Color(0.06f, 0.05f, 0.04f, 0.65f);

    [Header("3-Stop Power Gradient")]
    [SerializeField] private Color lowPowerColor = new Color(0.18f, 0.88f, 0.34f, 1f);
    [SerializeField] private Color midPowerColor = new Color(1.00f, 0.82f, 0.16f, 1f);
    [SerializeField] private Color highPowerColor = new Color(1.00f, 0.24f, 0.12f, 1f);

    [Header("Typography & Feel")]
    [SerializeField] private TMP_FontAsset labelFont;
    [SerializeField] private bool showHeaderLabel = true;
    [SerializeField] private bool showPercentageLabel = true;
    [SerializeField] private float fillSmoothSpeed = 24f;
    [SerializeField] private float maxPowerPulseThreshold = 0.90f;

    private Slider targetSlider;
    private RectTransform rootRect;
    private RectTransform rootCanvasRect;
    private RectTransform innerTrackRect;
    private RectTransform fillBarRect;
    private Image fillBarImage;
    private RectTransform tipMarkerRect;
    private TextMeshProUGUI headerText;
    private TextMeshProUGUI percentText;

    private bool isBuilt = false;
    private float displayedNormalized = 0f;
    private float targetNormalized = 0f;

    private void Awake()
    {
        EnsureUpgradedVisuals();
    }

    private void Start()
    {
        PositionOnRightSideOfScreen();
    }

    private void OnEnable()
    {
        EnsureUpgradedVisuals();
        PositionOnRightSideOfScreen();

        if (targetSlider != null)
        {
            displayedNormalized = targetSlider.normalizedValue;
            targetNormalized = displayedNormalized;
            ApplyVisualState(displayedNormalized);
        }
    }

    private void Update()
    {
        if (!isBuilt || targetSlider == null) return;

        targetNormalized = targetSlider.normalizedValue;
        displayedNormalized = Mathf.Lerp(displayedNormalized, targetNormalized, fillSmoothSpeed * Time.deltaTime);

        if (Mathf.Abs(displayedNormalized - targetNormalized) < 0.001f)
        {
            displayedNormalized = targetNormalized;
        }

        ApplyVisualState(displayedNormalized);
    }

    private void LateUpdate()
    {
        PositionOnRightSideOfScreen();
    }

    public void UpdatePower(float currentForce, float maxForce)
    {
        EnsureUpgradedVisuals();

        if (targetSlider != null)
        {
            targetSlider.minValue = 0f;
            targetSlider.maxValue = Mathf.Max(0.01f, maxForce);
            targetSlider.value = Mathf.Clamp(currentForce, 0f, targetSlider.maxValue);
            targetNormalized = targetSlider.normalizedValue;
        }
        else
        {
            targetNormalized = Mathf.Clamp01(currentForce / Mathf.Max(0.01f, maxForce));
        }
    }

    public void PositionOnRightSideOfScreen()
    {
        if (!autoConfigureLayout || rootRect == null) return;

        if (rootCanvasRect == null)
        {
            Canvas parentCanvas = GetComponentInParent<Canvas>(true);
            if (parentCanvas != null && parentCanvas.rootCanvas != null)
            {
                rootCanvasRect = parentCanvas.rootCanvas.GetComponent<RectTransform>();
            }
        }

        rootRect.localRotation = Quaternion.identity;
        rootRect.anchorMin = new Vector2(1f, 0.5f);
        rootRect.anchorMax = new Vector2(1f, 0.5f);
        rootRect.pivot = new Vector2(1f, 0.5f);
        rootRect.sizeDelta = barSize;

        if (rootCanvasRect != null)
        {
            float rightMargin = Mathf.Abs(screenAnchoredPosition.x);
            Vector3 canvasLocalRightEdge = new Vector3(
                rootCanvasRect.rect.xMax - rightMargin,
                rootCanvasRect.rect.center.y + screenAnchoredPosition.y,
                0f);

            rootRect.position = rootCanvasRect.TransformPoint(canvasLocalRightEdge);
        }
        else
        {
            rootRect.anchoredPosition = screenAnchoredPosition;
        }
    }

    public void EnsureUpgradedVisuals()
    {
        if (isBuilt) return;

        targetSlider = GetComponent<Slider>();
        rootRect = GetComponent<RectTransform>();
        AutoDetectFont();
        PositionOnRightSideOfScreen();

        // Disable legacy Unity Slider children (Background, Fill Area, Handle Slide Area)
        for (int i = 0; i < transform.childCount; i++)
        {
            Transform child = transform.GetChild(i);
            if (child != null && child.name != "UpgradedPowerBarRoot")
            {
                child.gameObject.SetActive(false);
            }
        }

        // Clean any old upgraded root if re-initializing
        Transform existingRoot = transform.Find("UpgradedPowerBarRoot");
        if (existingRoot != null)
        {
            Destroy(existingRoot.gameObject);
        }

        // Build clean visual hierarchy
        GameObject visualRoot = new GameObject("UpgradedPowerBarRoot", typeof(RectTransform));
        visualRoot.transform.SetParent(transform, false);
        RectTransform visualRootRt = visualRoot.GetComponent<RectTransform>();
        StretchFull(visualRootRt, Vector2.zero, Vector2.zero);

        // 1. Outer Dark Border
        GameObject borderObj = new GameObject("OuterBorder", typeof(RectTransform), typeof(Image));
        borderObj.transform.SetParent(visualRoot.transform, false);
        StretchFull(borderObj.GetComponent<RectTransform>(), Vector2.zero, Vector2.zero);
        Image borderImg = borderObj.GetComponent<Image>();
        borderImg.color = outerBorderColor;
        borderImg.raycastTarget = false;

        // 2. Warm Parchment Bezel Frame
        GameObject bezelObj = new GameObject("BezelFrame", typeof(RectTransform), typeof(Image));
        bezelObj.transform.SetParent(borderObj.transform, false);
        StretchFull(bezelObj.GetComponent<RectTransform>(), new Vector2(3f, 3f), new Vector2(-3f, -3f));
        Image bezelImg = bezelObj.GetComponent<Image>();
        bezelImg.color = bezelFrameColor;
        bezelImg.raycastTarget = false;

        // 3. Recessed Inner Track
        GameObject trackObj = new GameObject("InnerTrack", typeof(RectTransform), typeof(Image));
        trackObj.transform.SetParent(bezelObj.transform, false);
        innerTrackRect = trackObj.GetComponent<RectTransform>();
        StretchFull(innerTrackRect, new Vector2(5f, 5f), new Vector2(-5f, -5f));
        Image trackImg = trackObj.GetComponent<Image>();
        trackImg.color = innerTrackColor;
        trackImg.raycastTarget = false;

        // 4. Fill Bar (Driven Bottom-To-Top)
        GameObject fillObj = new GameObject("PowerFillBar", typeof(RectTransform), typeof(Image));
        fillObj.transform.SetParent(innerTrackRect, false);
        fillBarRect = fillObj.GetComponent<RectTransform>();
        fillBarRect.anchorMin = Vector2.zero;
        fillBarRect.anchorMax = new Vector2(1f, 0f);
        fillBarRect.pivot = new Vector2(0.5f, 0f);
        fillBarRect.offsetMin = Vector2.zero;
        fillBarRect.offsetMax = Vector2.zero;

        fillBarImage = fillObj.GetComponent<Image>();
        fillBarImage.color = lowPowerColor;
        fillBarImage.raycastTarget = false;

        // 5. Left Glossy Highlight Strip inside the Fill Bar
        GameObject glossObj = new GameObject("FillGlossHighlight", typeof(RectTransform), typeof(Image));
        glossObj.transform.SetParent(fillBarRect, false);
        RectTransform glossRt = glossObj.GetComponent<RectTransform>();
        glossRt.anchorMin = new Vector2(0.14f, 0f);
        glossRt.anchorMax = new Vector2(0.34f, 1f);
        glossRt.offsetMin = Vector2.zero;
        glossRt.offsetMax = Vector2.zero;
        Image glossImg = glossObj.GetComponent<Image>();
        glossImg.color = new Color(1f, 1f, 1f, 0.24f);
        glossImg.raycastTarget = false;

        // 6. Graduation Tick Marks (25%, 50%, 75%)
        CreateTickMark(innerTrackRect, 0.25f, 2f);
        CreateTickMark(innerTrackRect, 0.50f, 3f);
        CreateTickMark(innerTrackRect, 0.75f, 2f);

        // 7. Bright Leading-Edge Marker Line
        GameObject tipObj = new GameObject("TipMarkerLine", typeof(RectTransform), typeof(Image));
        tipObj.transform.SetParent(innerTrackRect, false);
        tipMarkerRect = tipObj.GetComponent<RectTransform>();
        tipMarkerRect.anchorMin = new Vector2(0f, 0f);
        tipMarkerRect.anchorMax = new Vector2(1f, 0f);
        tipMarkerRect.pivot = new Vector2(0.5f, 0.5f);
        tipMarkerRect.sizeDelta = new Vector2(4f, 4f);
        tipMarkerRect.anchoredPosition = Vector2.zero;
        Image tipImg = tipObj.GetComponent<Image>();
        tipImg.color = new Color(1f, 0.98f, 0.90f, 0.95f);
        tipImg.raycastTarget = false;

        // 8. Top "POWER" Header Label
        if (showHeaderLabel)
        {
            headerText = CreateOverlayLabel(
                "PowerHeaderLabel", visualRootRt,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0f),
                new Vector2(0f, 8f), new Vector2(130f, 28f),
                17f, "POWER");
        }

        // 9. Bottom Live Percentage Label
        if (showPercentageLabel)
        {
            percentText = CreateOverlayLabel(
                "PowerPercentLabel", visualRootRt,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 1f),
                new Vector2(0f, -8f), new Vector2(130f, 32f),
                22f, "0%");
        }

        // Configure Unity Slider cleanly so it never overrides layout or shows a handle
        if (targetSlider != null)
        {
            targetSlider.interactable = false;
            targetSlider.transition = Selectable.Transition.None;
            targetSlider.direction = Slider.Direction.BottomToTop;
            targetSlider.targetGraphic = null;
            targetSlider.handleRect = null;
            targetSlider.fillRect = fillBarRect;
        }

        isBuilt = true;
    }

    private void ApplyVisualState(float normalized)
    {
        float clamped = Mathf.Clamp01(normalized);

        Color activeColor = EvaluatePowerGradient(clamped);

        if (fillBarRect != null)
        {
            fillBarRect.anchorMin = Vector2.zero;
            fillBarRect.anchorMax = new Vector2(1f, clamped);
            fillBarRect.offsetMin = Vector2.zero;
            fillBarRect.offsetMax = Vector2.zero;
        }

        if (fillBarImage != null)
        {
            fillBarImage.color = activeColor;
        }

        if (tipMarkerRect != null)
        {
            tipMarkerRect.gameObject.SetActive(clamped > 0.01f);
            tipMarkerRect.anchorMin = new Vector2(0f, clamped);
            tipMarkerRect.anchorMax = new Vector2(1f, clamped);
            tipMarkerRect.anchoredPosition = Vector2.zero;
        }

        if (percentText != null)
        {
            int pct = Mathf.RoundToInt(clamped * 100f);
            percentText.text = $"{pct}%";
            percentText.color = Color.Lerp(activeColor, Color.white, 0.25f);
        }

        if (rootRect != null && autoConfigureLayout)
        {
            if (clamped >= maxPowerPulseThreshold)
            {
                float pulse = 1f + Mathf.Sin(Time.unscaledTime * 18f) * 0.035f;
                rootRect.localScale = new Vector3(pulse, pulse, 1f);
            }
            else
            {
                rootRect.localScale = Vector3.one;
            }
        }
    }

    private Color EvaluatePowerGradient(float t)
    {
        if (t <= 0.5f)
        {
            return Color.Lerp(lowPowerColor, midPowerColor, t * 2f);
        }
        return Color.Lerp(midPowerColor, highPowerColor, (t - 0.5f) * 2f);
    }

    private void CreateTickMark(RectTransform parent, float normalizedY, float thickness)
    {
        GameObject tickObj = new GameObject($"Tick_{Mathf.RoundToInt(normalizedY * 100)}", typeof(RectTransform), typeof(Image));
        tickObj.transform.SetParent(parent, false);

        RectTransform rt = tickObj.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0f, normalizedY);
        rt.anchorMax = new Vector2(1f, normalizedY);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(0f, thickness);
        rt.anchoredPosition = Vector2.zero;

        Image img = tickObj.GetComponent<Image>();
        img.color = tickMarkColor;
        img.raycastTarget = false;
    }

    private TextMeshProUGUI CreateOverlayLabel(
        string objName, Transform parent,
        Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot,
        Vector2 anchoredPos, Vector2 size,
        float fontSize, string initialText)
    {
        GameObject obj = new GameObject(objName, typeof(RectTransform));
        obj.transform.SetParent(parent, false);

        RectTransform rt = obj.GetComponent<RectTransform>();
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.pivot = pivot;
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta = size;

        TextMeshProUGUI tmp = obj.AddComponent<TextMeshProUGUI>();
        if (labelFont != null) tmp.font = labelFont;
        tmp.fontSize = fontSize;
        tmp.fontStyle = FontStyles.Bold;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = Color.white;
        tmp.outlineWidth = 0.30f;
        tmp.outlineColor = Color.black;
        tmp.raycastTarget = false;
        tmp.text = initialText;
        return tmp;
    }

    private void StretchFull(RectTransform rt, Vector2 offsetMin, Vector2 offsetMax)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = offsetMin;
        rt.offsetMax = offsetMax;
    }

    private void AutoDetectFont()
    {
        if (labelFont != null) return;

        TextMeshProUGUI[] allTexts = FindObjectsByType<TextMeshProUGUI>(FindObjectsSortMode.None);
        foreach (var t in allTexts)
        {
            if (t != null && t.font != null &&
                (t.text.Contains("Ground:") || t.text.Contains("Wind") || t.text.Contains("Jolens in circle:")))
            {
                labelFont = t.font;
                break;
            }
        }
    }
}