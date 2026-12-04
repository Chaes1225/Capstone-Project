using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class JolenEnvironmentIntroManager : MonoBehaviour
{
    public static JolenEnvironmentIntroManager Instance { get; private set; }

    [Header("Activation Settings")]
    [SerializeField] private bool enablePreLevel1Intro = true;
    [Tooltip("OFF = shows every time Level 1 starts. ON = shows only once per game session.")]
    [SerializeField] private bool showOnlyOncePerSession = false;
    [SerializeField] private bool allowSkipWithTab = true;
    [SerializeField] private KeyCode skipKey = KeyCode.Tab;

    [Header("Card Layout & Styling (Matches Tutorial Theme)")]
    [SerializeField] private TMP_FontAsset introFont;
    [SerializeField] private Vector2 cardAnchoredPosition = new Vector2(0f, -20f);
    [SerializeField] private Vector2 cardSize = new Vector2(1500f, 660f);
    [SerializeField] private Color backdropDimColor = new Color(0.04f, 0.05f, 0.08f, 0.40f);
    [SerializeField] private Color cardBackgroundColor = new Color(0.93f, 0.87f, 0.77f, 0.98f);
    [SerializeField] private Color cardBorderColor = new Color(0.14f, 0.10f, 0.06f, 1f);
    [SerializeField] private Color accentBarColor = new Color(0.85f, 0.45f, 0.08f, 1f);
    [SerializeField] private Color titleTextColor = new Color(0.14f, 0.09f, 0.05f, 1f);
    [SerializeField] private Color bodyTextColor = new Color(0.14f, 0.10f, 0.07f, 1f);
    [SerializeField] private Color highlightFooterColor = new Color(0.66f, 0.27f, 0.02f, 1f);

    [Header("Typography Sizes")]
    [SerializeField] private float headerFontSize = 28f;
    [SerializeField] private float titleFontSize = 42f;
    [SerializeField] private float bodyFontSize = 32f;
    [SerializeField] private float liveStatusFontSize = 29f;
    [SerializeField] private float buttonFontSize = 27f;

    [Header("Highlight Outline Styling")]
    [SerializeField] private Color outlineColor = new Color(1f, 0.84f, 0.16f, 1f);
    [SerializeField] private Color outlineShadowColor = new Color(0.12f, 0.08f, 0.03f, 0.95f);
    [SerializeField] private float outlineThickness = 4.5f;
    [SerializeField] private Vector2 highlightPadding = new Vector2(24f, 18f);
    [SerializeField] private float pulseSpeed = 4.5f;
    [SerializeField] private float pulseScaleAmount = 0.07f;

    [Header("Optional Custom Highlight Overrides (Auto-Detected if Empty)")]
    [SerializeField] private RectTransform customFrictionHighlightTarget;
    [SerializeField] private RectTransform customWindHighlightTarget;

    private const int TotalPages = 2;

    private int currentPage = 0;
    private bool isIntroActive = false;
    private bool hasShownThisSession = false;
    private float inputCooldownTimer = 0f;

    // Built-in Canvas & Card UI
    private GameObject introCanvasObj;
    private RectTransform canvasRect;
    private GameObject cardRoot;
    private RectTransform cardRt;
    private RectTransform footerDividerRt;
    private Image topAccentImage;

    private TextMeshProUGUI headerBadgeText;
    private TextMeshProUGUI titleText;
    private TextMeshProUGUI descriptionText;
    private TextMeshProUGUI liveStatusText;
    private TextMeshProUGUI nextButtonLabel;
    private TextMeshProUGUI skipLabelText;

    private Button backButton;
    private Button nextButton;
    private Button skipButton;

    // Hollow 4-Edge Highlight Outline & Pointer Arrow
    private RectTransform highlightBoxRect;
    private readonly Image[] outlineEdges = new Image[4];
    private RectTransform pointerArrowRect;
    private TextMeshProUGUI pointerArrowText;

    public bool IsIntroActive => isIntroActive;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        AutoDetectFont();
        EnsureBuiltInUI();
        SetIntroVisible(false);
    }

    private void Update()
    {
        if (!isIntroActive) return;

        // Never stay open while the Tutorial is running
        if (JolenTutorialManager.Instance != null && JolenTutorialManager.Instance.IsTutorialActive)
        {
            CloseIntroPanel();
            return;
        }

        if (inputCooldownTimer > 0f)
        {
            inputCooldownTimer -= Time.unscaledDeltaTime;
        }

        if (inputCooldownTimer <= 0f)
        {
            if (allowSkipWithTab && Input.GetKeyDown(skipKey))
            {
                CompleteIntro();
                return;
            }

            if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.RightArrow))
            {
                OnNextClicked();
                return;
            }

            if (currentPage > 0 && (Input.GetKeyDown(KeyCode.Backspace) || Input.GetKeyDown(KeyCode.LeftArrow)))
            {
                OnBackClicked();
                return;
            }
        }

        UpdateHighlightVisuals();
    }

    private void OnDestroy()
    {
        if (introCanvasObj != null)
        {
            Destroy(introCanvasObj);
        }
    }

    public bool ShouldShowForLevel(int levelNumber, JolenLevelData levelData)
    {
        if (!enablePreLevel1Intro) return false;
        if (showOnlyOncePerSession && hasShownThisSession) return false;

        // Slot 1 is always the Tutorial level — never show Environment Intro there
        if (levelNumber <= 1) return false;
        if (JolenTutorialManager.Instance != null && JolenTutorialManager.Instance.IsTutorialActive) return false;

        if (levelData != null && !string.IsNullOrEmpty(levelData.levelName))
        {
            return IsLevel1Name(levelData.levelName);
        }

        // Slot 2 in Level Select corresponds to Level 1
        return levelNumber == 2;
    }

    private bool IsLevel1Name(string rawName)
    {
        if (string.IsNullOrWhiteSpace(rawName)) return false;

        string trimmed = rawName.Trim();
        if (trimmed.IndexOf("tutorial", System.StringComparison.OrdinalIgnoreCase) >= 0)
        {
            return false;
        }

        if (trimmed.Equals("1", System.StringComparison.OrdinalIgnoreCase) ||
            trimmed.Equals("Level 1", System.StringComparison.OrdinalIgnoreCase) ||
            trimmed.Equals("Level 01", System.StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (trimmed.StartsWith("Level 1", System.StringComparison.OrdinalIgnoreCase) && trimmed.Length > 7)
        {
            return !char.IsDigit(trimmed[7]);
        }

        return false;
    }

    public void OpenIntroPanel()
    {
        if (JolenTutorialManager.Instance != null && JolenTutorialManager.Instance.IsTutorialActive)
        {
            CloseIntroPanel();
            return;
        }

        AutoDetectFont();
        EnsureBuiltInUI();
        ApplyFontToAllTexts();

        currentPage = 0;
        isIntroActive = true;
        hasShownThisSession = true;
        inputCooldownTimer = 0.25f;

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        SetIntroVisible(true);
        RefreshPageUI();
        UpdateHighlightVisuals();
    }

    public void CloseIntroPanel()
    {
        isIntroActive = false;
        SetIntroVisible(false);
    }

    public void OnNextClicked()
    {
        if (!isIntroActive) return;

        if (SoundManager.Instance != null)
        {
            SoundManager.Instance.PlayButtonClickSound();
        }

        if (currentPage < TotalPages - 1)
        {
            currentPage++;
            inputCooldownTimer = 0.18f;
            RefreshPageUI();
        }
        else
        {
            CompleteIntro();
        }
    }

    public void OnBackClicked()
    {
        if (!isIntroActive || currentPage <= 0) return;

        if (SoundManager.Instance != null)
        {
            SoundManager.Instance.PlayButtonClickSound();
        }

        currentPage--;
        inputCooldownTimer = 0.18f;
        RefreshPageUI();
    }

    public void CompleteIntro()
    {
        isIntroActive = false;
        SetIntroVisible(false);

        if (SoundManager.Instance != null)
        {
            SoundManager.Instance.PlayShiftOverviewSound();
        }

        Shoot shooter = FindFirstObjectByType<Shoot>();
        if (shooter != null)
        {
            shooter.TriggerRoundOverview();
        }
    }

    // ---------------------------------------------------------------
    //  PAGE CONTENT & DYNAMIC LIVE TELEMETRY READOUTS
    // ---------------------------------------------------------------
    private void RefreshPageUI()
    {
        if (headerBadgeText != null)
        {
            headerBadgeText.text = $"LEVEL 1 FIELD BRIEFING  •  {currentPage + 1} OF {TotalPages}";
        }

        if (backButton != null)
        {
            backButton.gameObject.SetActive(currentPage > 0);
        }

        if (currentPage == 0)
        {
            if (topAccentImage != null && JolenGroundFriction.Instance != null)
            {
                topAccentImage.color = JolenGroundFriction.Instance.ActiveGroundColor;
            }

            string highHex = (JolenGroundFriction.Instance != null)
                ? JolenGroundFriction.Instance.GetHexForMode(JolenFrictionMode.HighFriction, true)
                : "B84A00";
            string lowHex = (JolenGroundFriction.Instance != null)
                ? JolenGroundFriction.Instance.GetHexForMode(JolenFrictionMode.LowFriction, true)
                : "0E6E8A";
            string normHex = (JolenGroundFriction.Instance != null)
                ? JolenGroundFriction.Instance.GetHexForMode(JolenFrictionMode.Normal, true)
                : "1D7A2E";

            titleText.text = "1. GROUND FRICTION (SURFACE GRIP)";
            descriptionText.text =
                "Every round changes the ground surface—check the <b><color=#B84A00>Top-Left Ground Badge</color></b> before shooting:\n" +
                $"• <b><color=#{highHex}>HIGH FRICTION:</color></b> Rough soil slows your jolen quickly and can trap weak shots. Use <b>more power</b> to reach the ring.\n" +
                $"• <b><color=#{lowHex}>LOW FRICTION:</color></b> Slick ground lets your jolen roll much farther. Use <b>less power</b> so you don't overshoot.\n" +
                $"• <b><color=#{normHex}>NORMAL:</color></b> Balanced, standard rolling resistance.";

            liveStatusText.text = BuildLiveFrictionSummary();

            if (nextButtonLabel != null) nextButtonLabel.text = "NEXT: WIND  >";
        }
        else
        {
            if (topAccentImage != null) topAccentImage.color = new Color(0.12f, 0.62f, 0.78f, 1f);

            titleText.text = "2. WIND DIRECTION & STRENGTH";
            descriptionText.text =
                "Wind pushes your jolen sideways during a shot—watch the <b><color=#0E6E8A>Top-Center Wind Arrow</color></b>:\n" +
                "• <b><color=#B84A00>ARROW DIRECTION:</color></b> Points to <b>where the wind blows FROM</b> (e.g., <i>Wind from Left</i> pushes your jolen to the <b>Right</b>).\n" +
                "• <b><color=#B84A00>WIND STRENGTH:</color></b> Higher numbers push harder, especially while your jolen is airborne.\n" +
                "• <b><color=#1D7A2E>HOW TO COUNTER:</color></b> Aim slightly into the wind or bend your shot using <b>Curve [A] / [D]</b>.";

            liveStatusText.text = BuildLiveWindSummary();

            if (nextButtonLabel != null) nextButtonLabel.text = "START LEVEL 1  >";
        }

        UpdateCardLayout();
    }

    private string BuildLiveFrictionSummary()
    {
        if (JolenGroundFriction.Instance == null)
        {
            return "Highlighted: Top-Left Ground Indicator — Check surface grip before every shot!";
        }

        JolenFrictionMode mode = JolenGroundFriction.Instance.CurrentMode;
        string hex = JolenGroundFriction.Instance.GetHexForMode(mode, true);

        switch (mode)
        {
            case JolenFrictionMode.HighFriction:
                return $"Highlighted: Ground Badge  •  Active Now: <color=#{hex}>HIGH FRICTION</color> (Pull extra power!)";
            case JolenFrictionMode.LowFriction:
                return $"Highlighted: Ground Badge  •  Active Now: <color=#{hex}>LOW FRICTION</color> (Use a lighter touch!)";
            default:
                return $"Highlighted: Ground Badge  •  Active Now: <color=#{hex}>NORMAL</color> (Standard grip)";
        }
    }

    private string BuildLiveWindSummary()
    {
        if (JolenWind.Instance == null || !JolenWind.Instance.IsActive)
        {
            return "Highlighted: Wind Arrow  •  Active Now: <color=#1D7A2E>CALM (0.0)</color> — Watch this arrow when wind picks up!";
        }

        float strength = JolenWind.Instance.CurrentStrength;
        Vector3 sourceDir = JolenWind.Instance.WindSourceDirection;
        string fromSide = (sourceDir.x < 0f) ? "Left" : "Right";
        string pushSide = (sourceDir.x < 0f) ? "Right" : "Left";

        return $"Highlighted: Wind Arrow  •  Active Now: <color=#B84A00>Wind from {fromSide} ({strength:0.0})</color> — Pushes {pushSide}!";
    }

    // ---------------------------------------------------------------
    //  AUTO-FIT CARD HEIGHT
    // ---------------------------------------------------------------
    private void UpdateCardLayout()
    {
        if (cardRt == null || titleText == null || descriptionText == null || liveStatusText == null) return;

        float width = Mathf.Max(cardSize.x, 1460f);
        float sidePadding = 48f;
        float contentWidth = width - (sidePadding * 2f);

        cardRt.anchoredPosition = cardAnchoredPosition;

        float cursorY = -108f;
        SetTopAnchoredRect(titleText.rectTransform, sidePadding, -sidePadding, cursorY, cursorY - 54f);
        cursorY -= 68f;

        float descHeight = Mathf.Max(210f, descriptionText.GetPreferredValues(descriptionText.text, contentWidth, 0f).y + 18f);
        SetTopAnchoredRect(descriptionText.rectTransform, sidePadding, -sidePadding, cursorY, cursorY - descHeight);
        cursorY -= (descHeight + 24f);

        if (footerDividerRt != null)
        {
            SetTopAnchoredRect(footerDividerRt, sidePadding, -sidePadding, cursorY, cursorY - 2f);
            cursorY -= 20f;
        }

        float statusHeight = Mathf.Max(44f, liveStatusText.GetPreferredValues(liveStatusText.text, contentWidth, 0f).y + 12f);
        SetTopAnchoredRect(liveStatusText.rectTransform, sidePadding, -sidePadding, cursorY, cursorY - statusHeight);
        cursorY -= (statusHeight + 112f);

        float finalHeight = Mathf.Max(cardSize.y, Mathf.Abs(cursorY));
        cardRt.sizeDelta = new Vector2(width, finalHeight);
    }

    private void SetTopAnchoredRect(RectTransform rt, float left, float right, float top, float bottom)
    {
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.offsetMin = new Vector2(left, bottom);
        rt.offsetMax = new Vector2(right, top);
    }

    // ---------------------------------------------------------------
    //  HOLLOW OUTLINE FRAME & BOUNCING POINTER ARROW
    // ---------------------------------------------------------------
    private void UpdateHighlightVisuals()
    {
        if (highlightBoxRect == null || canvasRect == null) return;

        float pulse = 1f + Mathf.Sin(Time.unscaledTime * pulseSpeed) * pulseScaleAmount;
        float alphaPulse = 0.78f + 0.22f * Mathf.Sin(Time.unscaledTime * pulseSpeed);

        Color pulsedOutline = outlineColor;
        pulsedOutline.a = outlineColor.a * alphaPulse;

        for (int i = 0; i < outlineEdges.Length; i++)
        {
            if (outlineEdges[i] != null)
            {
                outlineEdges[i].color = pulsedOutline;
            }
        }

        if (pointerArrowText != null)
        {
            pointerArrowText.color = pulsedOutline;
        }

        RectTransform targetUI = GetCurrentHighlightTarget();
        if (targetUI != null && targetUI.gameObject.activeInHierarchy)
        {
            PositionHighlightAroundUI(targetUI, pulse);
        }
        else
        {
            highlightBoxRect.gameObject.SetActive(false);
        }
    }

    private RectTransform GetCurrentHighlightTarget()
    {
        if (currentPage == 0)
        {
            if (customFrictionHighlightTarget != null) return customFrictionHighlightTarget;
            if (JolenGroundFriction.Instance != null) return JolenGroundFriction.Instance.BadgeRect;
            return null;
        }
        else
        {
            if (customWindHighlightTarget != null) return customWindHighlightTarget;
            if (JolenWind.Instance != null) return JolenWind.Instance.IndicatorRect;
            return null;
        }
    }

    private void PositionHighlightAroundUI(RectTransform target, float pulseScale)
    {
        Canvas targetCanvas = target.GetComponentInParent<Canvas>();
        Camera uiCam = (targetCanvas != null && targetCanvas.renderMode != RenderMode.ScreenSpaceOverlay)
            ? targetCanvas.worldCamera
            : null;

        Vector3[] worldCorners = new Vector3[4];
        target.GetWorldCorners(worldCorners);

        Vector2 min = new Vector2(float.MaxValue, float.MaxValue);
        Vector2 max = new Vector2(float.MinValue, float.MinValue);

        for (int i = 0; i < 4; i++)
        {
            Vector2 screenPt = RectTransformUtility.WorldToScreenPoint(uiCam, worldCorners[i]);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screenPt, null, out Vector2 localPt);
            min = Vector2.Min(min, localPt);
            max = Vector2.Max(max, localPt);
        }

        Vector2 center = (min + max) * 0.5f;
        Vector2 size = (max - min) + highlightPadding;
        size.x = Mathf.Max(size.x, 140f);
        size.y = Mathf.Max(size.y, 56f);

        highlightBoxRect.gameObject.SetActive(true);
        highlightBoxRect.anchoredPosition = center;
        highlightBoxRect.sizeDelta = size;
        highlightBoxRect.localScale = new Vector3(pulseScale, pulseScale, 1f);

        UpdatePointerArrow(center, size);
    }

    private void UpdatePointerArrow(Vector2 boxCenter, Vector2 boxSize)
    {
        if (pointerArrowRect == null) return;

        float bounce = Mathf.Sin(Time.unscaledTime * pulseSpeed * 1.3f) * 8f;
        bool placeBelow = boxCenter.y > 140f;

        if (placeBelow)
        {
            pointerArrowRect.anchoredPosition = new Vector2(0f, -(boxSize.y * 0.5f + 26f + bounce));
            if (pointerArrowText != null) pointerArrowText.text = "▲";
        }
        else
        {
            pointerArrowRect.anchoredPosition = new Vector2(0f, (boxSize.y * 0.5f + 26f + bounce));
            if (pointerArrowText != null) pointerArrowText.text = "▼";
        }
    }

    private void SetIntroVisible(bool visible)
    {
        if (introCanvasObj != null)
        {
            introCanvasObj.SetActive(visible);
        }
    }

    private void AutoDetectFont()
    {
        if (introFont != null) return;

        TextMeshProUGUI[] allTexts = FindObjectsByType<TextMeshProUGUI>(FindObjectsSortMode.None);
        foreach (var t in allTexts)
        {
            if (t != null && t.font != null &&
                (t.text.Contains("Ground:") || t.text.Contains("Wind") || t.text.Contains("Jolens in circle:")))
            {
                introFont = t.font;
                break;
            }
        }
    }

    private void ApplyFontToAllTexts()
    {
        if (introFont == null) return;
        if (headerBadgeText != null) headerBadgeText.font = introFont;
        if (titleText != null) titleText.font = introFont;
        if (descriptionText != null) descriptionText.font = introFont;
        if (liveStatusText != null) liveStatusText.font = introFont;
        if (nextButtonLabel != null) nextButtonLabel.font = introFont;
        if (skipLabelText != null) skipLabelText.font = introFont;
        if (backButton != null)
        {
            TextMeshProUGUI backTmp = backButton.GetComponentInChildren<TextMeshProUGUI>();
            if (backTmp != null) backTmp.font = introFont;
        }
    }

    // ---------------------------------------------------------------
    //  BUILT-IN SELF-CONTAINED UI BUILDER
    // ---------------------------------------------------------------
    private void EnsureBuiltInUI()
    {
        if (introCanvasObj != null) return;

        introCanvasObj = new GameObject("JolenEnvironmentIntroCanvas");
        introCanvasObj.transform.SetParent(transform, false);

        Canvas canvas = introCanvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 32;

        CanvasScaler scaler = introCanvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        introCanvasObj.AddComponent<GraphicRaycaster>();
        canvasRect = introCanvasObj.GetComponent<RectTransform>();

        // 0. Subtle Full-Screen Dimmer
        GameObject dimObj = new GameObject("BackdropDimmer", typeof(RectTransform), typeof(Image));
        dimObj.transform.SetParent(introCanvasObj.transform, false);
        RectTransform dimRt = dimObj.GetComponent<RectTransform>();
        dimRt.anchorMin = Vector2.zero;
        dimRt.anchorMax = Vector2.one;
        dimRt.offsetMin = Vector2.zero;
        dimRt.offsetMax = Vector2.zero;
        Image dimImg = dimObj.GetComponent<Image>();
        dimImg.color = backdropDimColor;
        dimImg.raycastTarget = true;

        // 1. Hollow 4-Edge Highlight Frame + Pointer Arrow
        GameObject hlObj = new GameObject("IntroHighlightOutline", typeof(RectTransform));
        hlObj.transform.SetParent(introCanvasObj.transform, false);

        highlightBoxRect = hlObj.GetComponent<RectTransform>();
        highlightBoxRect.anchorMin = new Vector2(0.5f, 0.5f);
        highlightBoxRect.anchorMax = new Vector2(0.5f, 0.5f);
        highlightBoxRect.pivot = new Vector2(0.5f, 0.5f);
        highlightBoxRect.sizeDelta = new Vector2(360f, 64f);

        float thickness = Mathf.Max(2f, outlineThickness);
        outlineEdges[0] = CreateOutlineEdge("TopEdge", highlightBoxRect, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, thickness));
        outlineEdges[1] = CreateOutlineEdge("BottomEdge", highlightBoxRect, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, thickness));
        outlineEdges[2] = CreateOutlineEdge("LeftEdge", highlightBoxRect, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(thickness, 0f));
        outlineEdges[3] = CreateOutlineEdge("RightEdge", highlightBoxRect, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), new Vector2(thickness, 0f));

        GameObject arrowObj = new GameObject("HighlightPointerArrow", typeof(RectTransform));
        arrowObj.transform.SetParent(hlObj.transform, false);

        pointerArrowRect = arrowObj.GetComponent<RectTransform>();
        pointerArrowRect.anchorMin = new Vector2(0.5f, 0.5f);
        pointerArrowRect.anchorMax = new Vector2(0.5f, 0.5f);
        pointerArrowRect.pivot = new Vector2(0.5f, 0.5f);
        pointerArrowRect.sizeDelta = new Vector2(60f, 44f);

        pointerArrowText = arrowObj.AddComponent<TextMeshProUGUI>();
        pointerArrowText.text = "▲";
        pointerArrowText.fontSize = 36f;
        pointerArrowText.fontStyle = FontStyles.Bold;
        pointerArrowText.alignment = TextAlignmentOptions.Center;
        pointerArrowText.color = outlineColor;
        pointerArrowText.outlineWidth = 0.35f;
        pointerArrowText.outlineColor = outlineShadowColor;
        pointerArrowText.raycastTarget = false;

        // 2. Center Briefing Card
        cardRoot = new GameObject("EnvironmentIntroCard", typeof(RectTransform), typeof(Image));
        cardRoot.transform.SetParent(introCanvasObj.transform, false);

        cardRt = cardRoot.GetComponent<RectTransform>();
        cardRt.anchorMin = new Vector2(0.5f, 0.5f);
        cardRt.anchorMax = new Vector2(0.5f, 0.5f);
        cardRt.pivot = new Vector2(0.5f, 0.5f);
        cardRt.anchoredPosition = cardAnchoredPosition;
        cardRt.sizeDelta = cardSize;

        Image cardBg = cardRoot.GetComponent<Image>();
        cardBg.color = cardBackgroundColor;
        cardBg.raycastTarget = true;

        Outline cardBorder = cardRoot.AddComponent<Outline>();
        cardBorder.effectColor = cardBorderColor;
        cardBorder.effectDistance = new Vector2(4.5f, -4.5f);

        // Top Accent Bar
        GameObject accentObj = new GameObject("TopAccentBar", typeof(RectTransform), typeof(Image));
        accentObj.transform.SetParent(cardRoot.transform, false);
        RectTransform accentRt = accentObj.GetComponent<RectTransform>();
        accentRt.anchorMin = new Vector2(0f, 1f);
        accentRt.anchorMax = new Vector2(1f, 1f);
        accentRt.pivot = new Vector2(0.5f, 1f);
        accentRt.anchoredPosition = Vector2.zero;
        accentRt.sizeDelta = new Vector2(0f, 22f);
        topAccentImage = accentObj.GetComponent<Image>();
        topAccentImage.color = accentBarColor;
        topAccentImage.raycastTarget = false;

        // Header Step Counter
        headerBadgeText = CreateCardText("HeaderBadge", cardRoot.transform,
            new Vector2(48f, -38f), new Vector2(-300f, -84f),
            headerFontSize, FontStyles.Bold, TextAlignmentOptions.Left, new Color(0.36f, 0.27f, 0.18f, 1f));

        // Title
        titleText = CreateCardText("IntroTitle", cardRoot.transform,
            new Vector2(48f, -108f), new Vector2(-48f, -162f),
            titleFontSize, FontStyles.Bold, TextAlignmentOptions.Left, titleTextColor);

        // Description
        descriptionText = CreateCardText("IntroDescription", cardRoot.transform,
            new Vector2(48f, -176f), new Vector2(-48f, -386f),
            bodyFontSize, FontStyles.Normal, TextAlignmentOptions.TopLeft, bodyTextColor);
        descriptionText.lineSpacing = 12f;

        // Divider Line
        GameObject divObj = new GameObject("FooterDivider", typeof(RectTransform), typeof(Image));
        divObj.transform.SetParent(cardRoot.transform, false);
        footerDividerRt = divObj.GetComponent<RectTransform>();
        Image divImg = divObj.GetComponent<Image>();
        divImg.color = new Color(0.25f, 0.18f, 0.12f, 0.28f);
        divImg.raycastTarget = false;

        // Live Highlight Status Line
        liveStatusText = CreateCardText("LiveStatusText", cardRoot.transform,
            new Vector2(48f, -410f), new Vector2(-48f, -460f),
            liveStatusFontSize, FontStyles.Bold, TextAlignmentOptions.Left, highlightFooterColor);

        // Skip Button (Top-Right)
        if (allowSkipWithTab)
        {
            skipButton = CreateActionButton(
                "SkipIntroButton", cardRoot.transform,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-38f, -34f), new Vector2(240f, 60f),
                new Color(0.26f, 0.23f, 0.20f, 0.96f), "SKIP [TAB]", 24f,
                out skipLabelText);
            skipButton.onClick.AddListener(CompleteIntro);
        }

        // Back Button (Bottom-Left)
        backButton = CreateActionButton(
            "BackButton", cardRoot.transform,
            new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
            new Vector2(48f, 28f), new Vector2(250f, 68f),
            new Color(0.34f, 0.28f, 0.22f, 0.96f), "<  BACK", buttonFontSize,
            out _);
        backButton.onClick.AddListener(OnBackClicked);

        // Next / Start Button (Bottom-Right)
        nextButton = CreateActionButton(
            "NextButton", cardRoot.transform,
            new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
            new Vector2(-48f, 28f), new Vector2(360f, 68f),
            new Color(0.18f, 0.56f, 0.20f, 1f), "NEXT: WIND  >", buttonFontSize,
            out nextButtonLabel);
        nextButton.onClick.AddListener(OnNextClicked);
    }

    private Button CreateActionButton(
        string objName, Transform parent,
        Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot,
        Vector2 anchoredPos, Vector2 size,
        Color bgColor, string label, float fontSize,
        out TextMeshProUGUI labelTmp)
    {
        GameObject btnObj = new GameObject(objName, typeof(RectTransform), typeof(Image), typeof(Button));
        btnObj.transform.SetParent(parent, false);

        RectTransform rt = btnObj.GetComponent<RectTransform>();
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.pivot = pivot;
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta = size;

        Image img = btnObj.GetComponent<Image>();
        img.color = bgColor;

        Outline border = btnObj.AddComponent<Outline>();
        border.effectColor = new Color(0.12f, 0.09f, 0.06f, 1f);
        border.effectDistance = new Vector2(2.5f, -2.5f);

        GameObject txtObj = new GameObject("Label", typeof(RectTransform));
        txtObj.transform.SetParent(btnObj.transform, false);

        RectTransform txtRt = txtObj.GetComponent<RectTransform>();
        txtRt.anchorMin = Vector2.zero;
        txtRt.anchorMax = Vector2.one;
        txtRt.offsetMin = Vector2.zero;
        txtRt.offsetMax = Vector2.zero;

        labelTmp = txtObj.AddComponent<TextMeshProUGUI>();
        if (introFont != null) labelTmp.font = introFont;
        labelTmp.fontSize = fontSize;
        labelTmp.fontStyle = FontStyles.Bold;
        labelTmp.alignment = TextAlignmentOptions.Center;
        labelTmp.color = Color.white;
        labelTmp.raycastTarget = false;
        labelTmp.text = label;

        return btnObj.GetComponent<Button>();
    }

    private Image CreateOutlineEdge(string edgeName, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 sizeDelta)
    {
        GameObject edgeObj = new GameObject(edgeName, typeof(RectTransform), typeof(Image));
        edgeObj.transform.SetParent(parent, false);

        RectTransform rt = edgeObj.GetComponent<RectTransform>();
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.pivot = pivot;
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = sizeDelta;

        Image img = edgeObj.GetComponent<Image>();
        img.color = outlineColor;
        img.raycastTarget = false;

        Outline contrastRim = edgeObj.AddComponent<Outline>();
        contrastRim.effectColor = outlineShadowColor;
        contrastRim.effectDistance = new Vector2(1.5f, -1.5f);

        return img;
    }

    private TextMeshProUGUI CreateCardText(string objName, Transform parent, Vector2 offsetMinFromTopLeft, Vector2 offsetMaxFromTopRight, float size, FontStyles style, TextAlignmentOptions align, Color color)
    {
        GameObject obj = new GameObject(objName, typeof(RectTransform));
        obj.transform.SetParent(parent, false);

        RectTransform rt = obj.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.offsetMin = new Vector2(offsetMinFromTopLeft.x, offsetMaxFromTopRight.y);
        rt.offsetMax = new Vector2(offsetMaxFromTopRight.x, offsetMinFromTopLeft.y);

        TextMeshProUGUI tmp = obj.AddComponent<TextMeshProUGUI>();
        if (introFont != null) tmp.font = introFont;
        tmp.fontSize = size;
        tmp.fontStyle = style;
        tmp.alignment = align;
        tmp.color = color;
        tmp.enableWordWrapping = true;
        tmp.raycastTarget = false;
        return tmp;
    }
}