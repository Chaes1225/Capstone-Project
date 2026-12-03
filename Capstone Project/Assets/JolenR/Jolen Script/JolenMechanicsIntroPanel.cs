using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class JolenMechanicsIntroPanel : MonoBehaviour
{
    public static JolenMechanicsIntroPanel Instance { get; private set; }

    private const string LowFrictionSeenKey = "Jolen_LowFrictionIntroSeen";
    private const string HighFrictionSeenKey = "Jolen_HighFrictionIntroSeen";
    private const string WindSeenKey = "Jolen_WindIntroSeen";

    public enum FrictionCondition
    {
        Normal,
        Low,
        High
    }

    private struct IntroSlide
    {
        public string category;
        public string title;
        public string body;
        public Color accentColor;
        public RectTransform spotlightTarget;
        public string calloutLabel;
    }

    [Header("Trigger Settings (Low & High Friction)")]
    [Tooltip("Automatically opens when a level has Low Friction or High Friction.")]
    [SerializeField] private bool triggerOnLowAndHighFriction = true;
    [Tooltip("OFF = shows once the first time Low Friction appears, and once the first time High Friction appears. ON = shows every time a Low or High Friction level starts.")]
    [SerializeField] private bool showEveryTime = false;
    [Tooltip("Also include the Wind highlight step whenever wind is active on a Low/High Friction level.")]
    [SerializeField] private bool includeWindStepWhenActive = true;

    [Header("Left-Side Panel Placement")]
    [Tooltip("Distance in pixels from the left edge of the screen")]
    [SerializeField] private float leftMargin = 36f;
    [Tooltip("Vertical offset from the middle-left of the screen (negative moves slightly down, clear of top HUD)")]
    [SerializeField] private float verticalOffset = -25f;
    [Tooltip("Width and height of the left-side guide card")]
    [SerializeField] private Vector2 cardSize = new Vector2(620f, 430f);

    [Header("Text & Font Settings")]
    [Tooltip("Assign your TextMeshPro Font Asset here (auto-detects your HUD font if left empty).")]
    [SerializeField] private TMP_FontAsset customFont;
    [SerializeField] private float titleFontSize = 32f;
    [SerializeField] private float bodyFontSize = 24f;
    [SerializeField] private float buttonFontSize = 20f;

    [Header("HUD Highlight Targets (Auto-Detected if Empty)")]
    [SerializeField] private RectTransform frictionHudTarget;
    [SerializeField] private RectTransform windHudTarget;
    [SerializeField] private float spotlightPadding = 14f;

    [Header("Theme Colors")]
    [SerializeField] private Color backdropDimColor = new Color(0.05f, 0.04f, 0.03f, 0.72f);
    [SerializeField] private Color cardBgColor = new Color(0.94f, 0.88f, 0.78f, 0.98f);
    [SerializeField] private Color cardBorderColor = new Color(0.14f, 0.10f, 0.06f, 1f);
    [SerializeField] private Color headerTextColor = new Color(0.14f, 0.09f, 0.05f, 1f);
    [SerializeField] private Color bodyTextColor = new Color(0.22f, 0.16f, 0.11f, 1f);
    [SerializeField] private Color lowFrictionAccentColor = new Color(0.16f, 0.56f, 0.82f, 1f);
    [SerializeField] private Color highFrictionAccentColor = new Color(0.78f, 0.30f, 0.14f, 1f);
    [SerializeField] private Color windAccentColor = new Color(0.85f, 0.45f, 0.05f, 1f);
    [SerializeField] private Color spotlightGlowColor = new Color(1.00f, 0.78f, 0.18f, 1f);
    [SerializeField] private Color primaryBtnColor = new Color(0.26f, 0.64f, 0.22f, 1f);
    [SerializeField] private Color secondaryBtnColor = new Color(0.76f, 0.68f, 0.56f, 1f);

    // Built UI Elements
    private GameObject canvasObj;
    private RectTransform canvasRect;
    private CanvasGroup rootGroup;

    // 4-Panel Spotlight Cutout
    private RectTransform topDimRect;
    private RectTransform bottomDimRect;
    private RectTransform leftDimRect;
    private RectTransform rightDimRect;

    // Animated Highlight Box & Pointer Badge
    private RectTransform highlightFrameRect;
    private Image[] highlightEdges;
    private RectTransform pointerBadgeRect;
    private TextMeshProUGUI pointerBadgeText;

    // Left-Side Explanation Card
    private RectTransform cardRect;
    private Image topAccentBar;
    private TextMeshProUGUI stepCounterText;
    private TextMeshProUGUI categoryBadgeText;
    private TextMeshProUGUI titleText;
    private TextMeshProUGUI bodyText;
    private Button backButton;
    private Button skipButton;
    private Button nextButton;
    private TextMeshProUGUI nextButtonText;

    private readonly List<IntroSlide> activeSlides = new List<IntroSlide>();
    private FrictionCondition activeCondition = FrictionCondition.Normal;
    private bool activeHasWind = false;
    private int currentStep = 0;
    private bool isIntroActive = false;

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
        BuildIntroUI();
        canvasObj.SetActive(false);
    }

    private void OnValidate()
    {
        ApplyLeftSidePlacement();
        ApplyCustomFont();
        ApplyFontSizes();
    }

    private void Update()
    {
        if (!isIntroActive) return;

        rootGroup.alpha = Mathf.MoveTowards(rootGroup.alpha, 1f, Time.unscaledDeltaTime * 10f);

        float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 5.5f);
        if (highlightFrameRect != null && highlightFrameRect.gameObject.activeSelf)
        {
            float scale = Mathf.Lerp(0.985f, 1.025f, pulse);
            highlightFrameRect.localScale = new Vector3(scale, scale, 1f);

            Color edgeCol = Color.Lerp(windAccentColor, spotlightGlowColor, pulse);
            if (highlightEdges != null)
            {
                for (int i = 0; i < highlightEdges.Length; i++)
                {
                    if (highlightEdges[i] != null) highlightEdges[i].color = edgeCol;
                }
            }
        }

        if (pointerBadgeRect != null && pointerBadgeRect.gameObject.activeSelf)
        {
            float bobY = Mathf.Lerp(-4f, 4f, pulse);
            pointerBadgeRect.anchoredPosition = new Vector2(0f, -12f + bobY);
        }

        if (Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.Return))
        {
            OnNextClicked();
        }
        else if (Input.GetKeyDown(KeyCode.LeftArrow) && currentStep > 0)
        {
            OnBackClicked();
        }
    }

    private void OnDestroy()
    {
        if (canvasObj != null)
        {
            Destroy(canvasObj);
        }
    }

    /// <summary>
    /// Called by JolenGameManager after JolenWind and JolenGroundFriction are initialized for the level.
    /// Opens automatically when the level uses Low Friction or High Friction.
    /// </summary>
    public void TryOpenForLevel(int levelNumber, JolenLevelData levelData)
    {
        if (!triggerOnLowAndHighFriction)
        {
            CloseIntroPanel();
            return;
        }

        AutoDetectHUDTargets();

        FrictionCondition condition = DetectFrictionCondition(levelData);
        if (condition == FrictionCondition.Normal)
        {
            CloseIntroPanel();
            return;
        }

        if (!showEveryTime)
        {
            string seenKey = (condition == FrictionCondition.Low) ? LowFrictionSeenKey : HighFrictionSeenKey;
            if (PlayerPrefs.GetInt(seenKey, 0) == 1)
            {
                CloseIntroPanel();
                return;
            }
        }

        bool hasWind = DetectHasActiveWind(levelData);
        OpenIntroForCondition(condition, hasWind);
    }

    public void OpenIntroPanel()
    {
        AutoDetectHUDTargets();
        FrictionCondition detected = DetectFrictionCondition(null);
        if (detected == FrictionCondition.Normal) detected = FrictionCondition.Low;
        OpenIntroForCondition(detected, DetectHasActiveWind(null));
    }

    public void OpenIntroForCondition(FrictionCondition condition, bool hasWind)
    {
        AutoDetectHUDTargets();
        AutoDetectFont();
        ApplyCustomFont();
        ApplyFontSizes();
        ApplyLeftSidePlacement();

        activeCondition = condition;
        activeHasWind = hasWind;
        BuildSlidesForCondition(condition, hasWind);

        if (activeSlides.Count == 0)
        {
            CloseIntroPanel();
            return;
        }

        isIntroActive = true;
        currentStep = 0;
        rootGroup.alpha = 0f;
        canvasObj.SetActive(true);

        ShowStep(0);

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    public void CloseIntroPanel()
    {
        isIntroActive = false;
        if (canvasObj != null)
        {
            canvasObj.SetActive(false);
        }
    }

    private void CompleteAndClose()
    {
        if (activeCondition == FrictionCondition.Low)
        {
            PlayerPrefs.SetInt(LowFrictionSeenKey, 1);
        }
        else if (activeCondition == FrictionCondition.High)
        {
            PlayerPrefs.SetInt(HighFrictionSeenKey, 1);
        }

        if (activeHasWind)
        {
            PlayerPrefs.SetInt(WindSeenKey, 1);
        }

        PlayerPrefs.Save();
        CloseIntroPanel();
    }

    private void OnNextClicked()
    {
        if (currentStep < activeSlides.Count - 1)
        {
            ShowStep(currentStep + 1);
        }
        else
        {
            CompleteAndClose();
        }
    }

    private void OnBackClicked()
    {
        if (currentStep > 0)
        {
            ShowStep(currentStep - 1);
        }
    }

    private void ApplyLeftSidePlacement()
    {
        if (cardRect == null) return;

        cardRect.anchorMin = new Vector2(0f, 0.5f);
        cardRect.anchorMax = new Vector2(0f, 0.5f);
        cardRect.pivot = new Vector2(0f, 0.5f);
        cardRect.anchoredPosition = new Vector2(leftMargin, verticalOffset);
        cardRect.sizeDelta = cardSize;
    }

    private void ApplyFontSizes()
    {
        float metaSize = Mathf.Max(16f, bodyFontSize - 4f);

        if (categoryBadgeText != null) categoryBadgeText.fontSize = metaSize;
        if (stepCounterText != null) stepCounterText.fontSize = metaSize;

        if (titleText != null)
        {
            titleText.fontSize = titleFontSize;
            titleText.fontSizeMin = Mathf.Max(20f, titleFontSize - 6f);
            titleText.fontSizeMax = titleFontSize + 2f;
        }

        if (bodyText != null)
        {
            bodyText.fontSize = bodyFontSize;
            bodyText.fontSizeMin = Mathf.Max(18f, bodyFontSize - 5f);
            bodyText.fontSizeMax = bodyFontSize + 2f;
        }

        if (pointerBadgeText != null) pointerBadgeText.fontSize = Mathf.Max(18f, buttonFontSize);
        if (nextButtonText != null) nextButtonText.fontSize = buttonFontSize;

        if (backButton != null)
        {
            var tmp = backButton.GetComponentInChildren<TextMeshProUGUI>();
            if (tmp != null) tmp.fontSize = buttonFontSize;
        }
        if (skipButton != null)
        {
            var tmp = skipButton.GetComponentInChildren<TextMeshProUGUI>();
            if (tmp != null) tmp.fontSize = buttonFontSize;
        }
    }

    // ---------------------------------------------------------------
    //  DETECT LOW FRICTION, HIGH FRICTION & ACTIVE WIND
    // ---------------------------------------------------------------
    private FrictionCondition DetectFrictionCondition(JolenLevelData levelData)
    {
        if (frictionHudTarget != null)
        {
            TextMeshProUGUI hudTmp = frictionHudTarget.GetComponentInChildren<TextMeshProUGUI>(true);
            if (hudTmp != null && !string.IsNullOrEmpty(hudTmp.text))
            {
                FrictionCondition fromHud = ParseFrictionLabel(hudTmp.text);
                if (fromHud != FrictionCondition.Normal) return fromHud;
            }
        }

        if (JolenGroundFriction.Instance != null)
        {
            FrictionCondition fromManager = InspectObjectForFriction(JolenGroundFriction.Instance);
            if (fromManager != FrictionCondition.Normal) return fromManager;
        }

        if (levelData != null)
        {
            FrictionCondition fromData = InspectObjectForFriction(levelData);
            if (fromData != FrictionCondition.Normal) return fromData;
        }

        return FrictionCondition.Normal;
    }

    private FrictionCondition InspectObjectForFriction(object target)
    {
        if (target == null) return FrictionCondition.Normal;

        Type type = target.GetType();
        BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        foreach (FieldInfo f in type.GetFields(flags))
        {
            if (!f.Name.ToLowerInvariant().Contains("friction") &&
                !f.Name.ToLowerInvariant().Contains("surface") &&
                !f.Name.ToLowerInvariant().Contains("ground")) continue;

            object val = f.GetValue(target);
            if (val == null) continue;

            if (val is Enum || val is string)
            {
                FrictionCondition parsed = ParseFrictionLabel(val.ToString());
                if (parsed != FrictionCondition.Normal) return parsed;
            }
        }

        foreach (PropertyInfo p in type.GetProperties(flags))
        {
            if (!p.CanRead || p.GetIndexParameters().Length > 0) continue;
            if (!p.Name.ToLowerInvariant().Contains("friction") &&
                !p.Name.ToLowerInvariant().Contains("surface") &&
                !p.Name.ToLowerInvariant().Contains("ground")) continue;

            try
            {
                object val = p.GetValue(target, null);
                if (val == null) continue;

                if (val is Enum || val is string)
                {
                    FrictionCondition parsed = ParseFrictionLabel(val.ToString());
                    if (parsed != FrictionCondition.Normal) return parsed;
                }
            }
            catch { }
        }

        return FrictionCondition.Normal;
    }

    private FrictionCondition ParseFrictionLabel(string text)
    {
        if (string.IsNullOrEmpty(text)) return FrictionCondition.Normal;
        string lower = text.ToLowerInvariant();

        if (lower.Contains("low") || lower.Contains("slippery") || lower.Contains("ice") || lower.Contains("smooth"))
        {
            return FrictionCondition.Low;
        }

        if (lower.Contains("high") || lower.Contains("rough") || lower.Contains("mud") || lower.Contains("heavy grip"))
        {
            return FrictionCondition.High;
        }

        return FrictionCondition.Normal;
    }

    private bool DetectHasActiveWind(JolenLevelData levelData)
    {
        if (levelData != null && Mathf.Abs(levelData.windStrength) > 0.05f)
        {
            return true;
        }

        if (windHudTarget != null && windHudTarget.gameObject.activeInHierarchy)
        {
            TextMeshProUGUI windTmp = windHudTarget.GetComponentInChildren<TextMeshProUGUI>(true);
            if (windTmp != null && !string.IsNullOrEmpty(windTmp.text))
            {
                string lower = windTmp.text.ToLowerInvariant();
                if (!lower.Contains("none") && !lower.Contains("(0)") && !lower.Contains("(0.0)"))
                {
                    return true;
                }
            }
        }

        return false;
    }

    // ---------------------------------------------------------------
    //  BUILD SLIDES TAILORED TO LOW OR HIGH FRICTION + WIND
    // ---------------------------------------------------------------
    private void BuildSlidesForCondition(FrictionCondition condition, bool hasWind)
    {
        activeSlides.Clear();

        bool showWindSlide = includeWindStepWhenActive && hasWind &&
                             (showEveryTime || PlayerPrefs.GetInt(WindSeenKey, 0) == 0);

        if (condition == FrictionCondition.Low)
        {
            activeSlides.Add(new IntroSlide
            {
                category = "LOW FRICTION SURFACE",
                title = "LOW GROUND FRICTION",
                body =
                    "Look at the top-left <b>Ground: LOW FRICTION</b> indicator.\n\n" +
                    "• <b>LESS GRIP, LONGER SLIDE:</b> Smooth ground barely slows your jolen down after landing.\n" +
                    "• <b>USE LIGHTER POWER:</b> Pull back less than usual so your shot doesn't slide right past the circle!",
                accentColor = lowFrictionAccentColor,
                spotlightTarget = frictionHudTarget,
                calloutLabel = "▲  LOOK HERE: LOW FRICTION"
            });

            if (showWindSlide)
            {
                activeSlides.Add(new IntroSlide
                {
                    category = "AIR RESISTANCE",
                    title = "WIND DIRECTION & FORCE",
                    body =
                        "Check the top <b>Wind</b> arrow and strength number before releasing your shot.\n\n" +
                        "• <b>CROSSWIND DRIFT:</b> Wind pushes your jolen mid-air in the arrow's direction.\n" +
                        "• <b>HOW TO COUNTER:</b> Aim slightly <i>against</i> the arrow or apply opposite <b>Curve [A/D]</b>.",
                    accentColor = windAccentColor,
                    spotlightTarget = windHudTarget,
                    calloutLabel = "▲  LOOK HERE: WIND & STRENGTH"
                });
            }

            activeSlides.Add(new IntroSlide
            {
                category = "LOW FRICTION STRATEGY",
                title = "CONTROLLING YOUR SLIDE",
                body =
                    "Combine surface grip and wind before releasing <b>[SPACE]</b>:\n\n" +
                    "• Tap or use <b>lower Power</b>—your jolen will glide the rest of the way.\n" +
                    (hasWind ? "• Adjust <b>Aim</b> or <b>Curve [A/D]</b> against the wind so it lands on line.\n" : "") +
                    "• Let your jolen roll into the cluster to trigger chain knock-outs!",
                accentColor = primaryBtnColor,
                spotlightTarget = null,
                calloutLabel = ""
            });
        }
        else if (condition == FrictionCondition.High)
        {
            activeSlides.Add(new IntroSlide
            {
                category = "HIGH FRICTION SURFACE",
                title = "HIGH GROUND FRICTION",
                body =
                    "Look at the top-left <b>Ground: HIGH FRICTION</b> indicator.\n\n" +
                    "• <b>STRONG GRIP, SHORT ROLL:</b> Rough ground grabs your jolen and stops it quickly.\n" +
                    "• <b>USE STRONGER POWER:</b> Charge a fuller shot so your marble doesn't stop short of the circle!",
                accentColor = highFrictionAccentColor,
                spotlightTarget = frictionHudTarget,
                calloutLabel = "▲  LOOK HERE: HIGH FRICTION"
            });

            if (showWindSlide)
            {
                activeSlides.Add(new IntroSlide
                {
                    category = "AIR RESISTANCE",
                    title = "WIND DIRECTION & FORCE",
                    body =
                        "Check the top <b>Wind</b> arrow and strength number before releasing your shot.\n\n" +
                        "• <b>CROSSWIND DRIFT:</b> Wind pushes your jolen mid-air in the arrow's direction.\n" +
                        "• <b>HOW TO COUNTER:</b> Aim slightly <i>against</i> the arrow or apply opposite <b>Curve [A/D]</b>.",
                    accentColor = windAccentColor,
                    spotlightTarget = windHudTarget,
                    calloutLabel = "▲  LOOK HERE: WIND & STRENGTH"
                });
            }

            activeSlides.Add(new IntroSlide
            {
                category = "HIGH FRICTION STRATEGY",
                title = "BREAKING THROUGH ROUGH GROUND",
                body =
                    "Power through high friction before releasing <b>[SPACE]</b>:\n\n" +
                    "• Charge <b>higher Power</b> so your jolen keeps momentum on impact.\n" +
                    "• Use a <b>Heavy Jolen</b>—it carries more force to knock targets out of the ring.\n" +
                    (hasWind ? "• Compensate for <b>Wind</b> with opposite aim or <b>Curve [A/D]</b>." : "• Use <b>Angle [W/S]</b> to carry farther through the air before touching the ground."),
                accentColor = primaryBtnColor,
                spotlightTarget = null,
                calloutLabel = ""
            });
        }
    }

    // ---------------------------------------------------------------
    //  STEP RENDERING & SPOTLIGHT TARGETING
    // ---------------------------------------------------------------
    private void ShowStep(int stepIndex)
    {
        if (activeSlides.Count == 0) return;

        currentStep = Mathf.Clamp(stepIndex, 0, activeSlides.Count - 1);
        ApplyLeftSidePlacement();
        ApplyFontSizes();
        Canvas.ForceUpdateCanvases();

        IntroSlide slide = activeSlides[currentStep];

        if (backButton != null) backButton.gameObject.SetActive(currentStep > 0);
        if (skipButton != null) skipButton.gameObject.SetActive(currentStep < activeSlides.Count - 1);
        if (nextButtonText != null) nextButtonText.text = (currentStep == activeSlides.Count - 1) ? "GOT IT!" : "NEXT ▶";

        stepCounterText.text = $"GUIDE  {currentStep + 1} / {activeSlides.Count}";
        categoryBadgeText.text = slide.category;
        categoryBadgeText.color = slide.accentColor;
        titleText.text = slide.title;
        bodyText.text = slide.body;
        topAccentBar.color = slide.accentColor;

        if (slide.spotlightTarget != null)
        {
            SetSpotlightTarget(slide.spotlightTarget, slide.calloutLabel);
        }
        else
        {
            ClearSpotlight();
        }
    }

    private void SetSpotlightTarget(RectTransform target, string calloutLabel)
    {
        if (target == null || !target.gameObject.activeInHierarchy)
        {
            ClearSpotlight();
            return;
        }

        Vector3[] worldCorners = new Vector3[4];
        target.GetWorldCorners(worldCorners);

        Canvas targetCanvas = target.GetComponentInParent<Canvas>();
        Camera cam = (targetCanvas != null && targetCanvas.renderMode != RenderMode.ScreenSpaceOverlay)
            ? targetCanvas.worldCamera
            : null;

        float minX = float.MaxValue;
        float maxX = float.MinValue;
        float minY = float.MaxValue;
        float maxY = float.MinValue;

        for (int i = 0; i < 4; i++)
        {
            Vector2 screenPt = RectTransformUtility.WorldToScreenPoint(cam, worldCorners[i]);
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screenPt, null, out Vector2 localPt))
            {
                if (localPt.x < minX) minX = localPt.x;
                if (localPt.x > maxX) maxX = localPt.x;
                if (localPt.y < minY) minY = localPt.y;
                if (localPt.y > maxY) maxY = localPt.y;
            }
        }

        float halfW = canvasRect.rect.width * 0.5f;
        float halfH = canvasRect.rect.height * 0.5f;

        minX = Mathf.Max(-halfW, minX - spotlightPadding);
        maxX = Mathf.Min(halfW, maxX + spotlightPadding);
        minY = Mathf.Max(-halfH, minY - spotlightPadding);
        maxY = Mathf.Min(halfH, maxY + spotlightPadding);

        SetRectBounds(topDimRect, -halfW, maxY, halfW, halfH);
        SetRectBounds(bottomDimRect, -halfW, -halfH, halfW, minY);
        SetRectBounds(leftDimRect, -halfW, minY, minX, maxY);
        SetRectBounds(rightDimRect, maxX, minY, halfW, maxY);

        highlightFrameRect.gameObject.SetActive(true);
        SetRectBounds(highlightFrameRect, minX, minY, maxX, maxY);

        if (pointerBadgeRect != null && pointerBadgeText != null)
        {
            pointerBadgeRect.gameObject.SetActive(true);
            pointerBadgeText.text = calloutLabel;
        }
    }

    private void ClearSpotlight()
    {
        float halfW = canvasRect.rect.width * 0.5f;
        float halfH = canvasRect.rect.height * 0.5f;

        SetRectBounds(topDimRect, -halfW, -halfH, halfW, halfH);
        SetRectBounds(bottomDimRect, 0f, 0f, 0f, 0f);
        SetRectBounds(leftDimRect, 0f, 0f, 0f, 0f);
        SetRectBounds(rightDimRect, 0f, 0f, 0f, 0f);

        if (highlightFrameRect != null) highlightFrameRect.gameObject.SetActive(false);
        if (pointerBadgeRect != null) pointerBadgeRect.gameObject.SetActive(false);
    }

    private void SetRectBounds(RectTransform rt, float xMin, float yMin, float xMax, float yMax)
    {
        if (rt == null) return;
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = new Vector2((xMin + xMax) * 0.5f, (yMin + yMax) * 0.5f);
        rt.sizeDelta = new Vector2(Mathf.Max(0f, xMax - xMin), Mathf.Max(0f, yMax - yMin));
    }

    // ---------------------------------------------------------------
    //  AUTO-DISCOVERY FOR HUD TARGETS & CUSTOM FONT
    // ---------------------------------------------------------------
    private void AutoDetectHUDTargets()
    {
        TextMeshProUGUI[] allTexts = FindObjectsByType<TextMeshProUGUI>(FindObjectsSortMode.None);

        foreach (var t in allTexts)
        {
            if (t == null || !t.gameObject.activeInHierarchy) continue;

            if (frictionHudTarget == null && t.text.Contains("Ground:"))
            {
                frictionHudTarget = FindPanelContainer(t.rectTransform);
            }

            if (windHudTarget == null && t.text.Contains("Wind"))
            {
                windHudTarget = FindPanelContainer(t.rectTransform);
            }
        }
    }

    private RectTransform FindPanelContainer(RectTransform textRt)
    {
        if (textRt.parent is RectTransform parentRt && parentRt.GetComponent<Image>() != null)
        {
            return parentRt;
        }
        return textRt;
    }

    private void AutoDetectFont()
    {
        if (customFont != null) return;

        TextMeshProUGUI[] texts = FindObjectsByType<TextMeshProUGUI>(FindObjectsSortMode.None);
        foreach (var t in texts)
        {
            if (t != null && t.font != null &&
                (t.text.Contains("Ground:") || t.text.Contains("Wind") || t.text.Contains("Jolens")))
            {
                customFont = t.font;
                break;
            }
        }
    }

    private void ApplyCustomFont()
    {
        if (customFont == null) return;
        if (stepCounterText != null) stepCounterText.font = customFont;
        if (categoryBadgeText != null) categoryBadgeText.font = customFont;
        if (titleText != null) titleText.font = customFont;
        if (bodyText != null) bodyText.font = customFont;
        if (pointerBadgeText != null) pointerBadgeText.font = customFont;
        if (nextButtonText != null) nextButtonText.font = customFont;

        if (backButton != null)
        {
            var tmp = backButton.GetComponentInChildren<TextMeshProUGUI>();
            if (tmp != null) tmp.font = customFont;
        }
        if (skipButton != null)
        {
            var tmp = skipButton.GetComponentInChildren<TextMeshProUGUI>();
            if (tmp != null) tmp.font = customFont;
        }
    }

    // ---------------------------------------------------------------
    //  BUILD SPOTLIGHT OVERLAY & LEFT-SIDE CARD
    // ---------------------------------------------------------------
    private void BuildIntroUI()
    {
        if (canvasObj != null) return;

        canvasObj = new GameObject("JolenMechanicsIntroCanvas");
        canvasObj.transform.SetParent(transform, false);

        Canvas canvas = canvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 40;

        CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        canvasObj.AddComponent<GraphicRaycaster>();
        canvasRect = canvasObj.GetComponent<RectTransform>();
        rootGroup = canvasObj.AddComponent<CanvasGroup>();

        topDimRect = CreateDimPanel("TopDim", canvasObj.transform);
        bottomDimRect = CreateDimPanel("BottomDim", canvasObj.transform);
        leftDimRect = CreateDimPanel("LeftDim", canvasObj.transform);
        rightDimRect = CreateDimPanel("RightDim", canvasObj.transform);

        GameObject frameObj = new GameObject("SpotlightHighlightFrame", typeof(RectTransform));
        frameObj.transform.SetParent(canvasObj.transform, false);
        highlightFrameRect = frameObj.GetComponent<RectTransform>();

        highlightEdges = new Image[4];
        highlightEdges[0] = CreateEdgeLine("TopEdge", highlightFrameRect, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 5f));
        highlightEdges[1] = CreateEdgeLine("BottomEdge", highlightFrameRect, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 5f));
        highlightEdges[2] = CreateEdgeLine("LeftEdge", highlightFrameRect, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(5f, 0f));
        highlightEdges[3] = CreateEdgeLine("RightEdge", highlightFrameRect, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(5f, 0f));

        GameObject badgeObj = new GameObject("PointerBadge", typeof(RectTransform), typeof(Image));
        badgeObj.transform.SetParent(highlightFrameRect, false);
        pointerBadgeRect = badgeObj.GetComponent<RectTransform>();
        pointerBadgeRect.anchorMin = new Vector2(0.5f, 0f);
        pointerBadgeRect.anchorMax = new Vector2(0.5f, 0f);
        pointerBadgeRect.pivot = new Vector2(0.5f, 1f);
        pointerBadgeRect.anchoredPosition = new Vector2(0f, -12f);
        pointerBadgeRect.sizeDelta = new Vector2(430f, 46f);

        Image badgeBg = badgeObj.GetComponent<Image>();
        badgeBg.color = windAccentColor;
        badgeBg.raycastTarget = false;

        Outline badgeOutline = badgeObj.AddComponent<Outline>();
        badgeOutline.effectColor = cardBorderColor;
        badgeOutline.effectDistance = new Vector2(2f, -2f);

        pointerBadgeText = CreateText("BadgeText", pointerBadgeRect, Vector2.zero, Vector2.zero,
            20f, FontStyles.Bold, TextAlignmentOptions.Center, Color.white);
        pointerBadgeText.rectTransform.anchorMin = Vector2.zero;
        pointerBadgeText.rectTransform.anchorMax = Vector2.one;
        pointerBadgeText.rectTransform.offsetMin = new Vector2(10f, 0f);
        pointerBadgeText.rectTransform.offsetMax = new Vector2(-10f, 0f);

        // Standalone Left-Side Explanation Card
        GameObject cardObj = new GameObject("MechanicsIntroCard", typeof(RectTransform), typeof(Image));
        cardObj.transform.SetParent(canvasObj.transform, false);
        cardRect = cardObj.GetComponent<RectTransform>();
        ApplyLeftSidePlacement();

        Image cardBg = cardObj.GetComponent<Image>();
        cardBg.color = cardBgColor;

        Outline cardOutline = cardObj.AddComponent<Outline>();
        cardOutline.effectColor = cardBorderColor;
        cardOutline.effectDistance = new Vector2(4f, -4f);

        // Top Accent Bar
        GameObject accentObj = new GameObject("TopAccent", typeof(RectTransform), typeof(Image));
        accentObj.transform.SetParent(cardRect, false);
        RectTransform accentRt = accentObj.GetComponent<RectTransform>();
        accentRt.anchorMin = new Vector2(0f, 1f);
        accentRt.anchorMax = new Vector2(1f, 1f);
        accentRt.pivot = new Vector2(0.5f, 1f);
        accentRt.sizeDelta = new Vector2(0f, 14f);
        topAccentBar = accentObj.GetComponent<Image>();
        topAccentBar.color = lowFrictionAccentColor;

        // Top Metadata Row
        categoryBadgeText = CreateText("CategoryBadge", cardRect,
            new Vector2(24f, -22f), new Vector2(-190f, -52f),
            20f, FontStyles.Bold, TextAlignmentOptions.Left, lowFrictionAccentColor);

        stepCounterText = CreateText("StepCounter", cardRect,
            new Vector2(240f, -22f), new Vector2(-24f, -52f),
            20f, FontStyles.Bold, TextAlignmentOptions.Right, bodyTextColor);

        // Title
        titleText = CreateText("TitleText", cardRect,
            new Vector2(24f, -54f), new Vector2(-24f, -102f),
            titleFontSize, FontStyles.Bold, TextAlignmentOptions.Left, headerTextColor);
        titleText.enableAutoSizing = true;
        titleText.fontSizeMin = 24f;
        titleText.fontSizeMax = 34f;

        // Divider
        GameObject div = new GameObject("Divider", typeof(RectTransform), typeof(Image));
        div.transform.SetParent(cardRect, false);
        RectTransform divRt = div.GetComponent<RectTransform>();
        divRt.anchorMin = new Vector2(0f, 1f);
        divRt.anchorMax = new Vector2(1f, 1f);
        divRt.pivot = new Vector2(0.5f, 1f);
        divRt.offsetMin = new Vector2(24f, -108f);
        divRt.offsetMax = new Vector2(-24f, -105f);
        div.GetComponent<Image>().color = new Color(0.25f, 0.18f, 0.12f, 0.25f);

        // Body Explanation Text
        GameObject bodyObj = new GameObject("BodyText", typeof(RectTransform));
        bodyObj.transform.SetParent(cardRect, false);
        RectTransform bodyRt = bodyObj.GetComponent<RectTransform>();
        bodyRt.anchorMin = Vector2.zero;
        bodyRt.anchorMax = Vector2.one;
        bodyRt.offsetMin = new Vector2(24f, 84f);
        bodyRt.offsetMax = new Vector2(-24f, -116f);

        bodyText = bodyObj.AddComponent<TextMeshProUGUI>();
        if (customFont != null) bodyText.font = customFont;
        bodyText.fontSize = bodyFontSize;
        bodyText.enableAutoSizing = true;
        bodyText.fontSizeMin = 19f;
        bodyText.fontSizeMax = 26f;
        bodyText.fontStyle = FontStyles.Normal;
        bodyText.alignment = TextAlignmentOptions.TopLeft;
        bodyText.color = bodyTextColor;
        bodyText.enableWordWrapping = true;
        bodyText.lineSpacing = 5f;
        bodyText.raycastTarget = false;

        // Navigation Buttons Row
        skipButton = CreateCardButton("SkipButton", cardRect, new Vector2(22f, 20f), new Vector2(0f, 0f),
            new Vector2(115f, 48f), "SKIP", secondaryBtnColor, headerTextColor, OnSkipClicked);

        backButton = CreateCardButton("BackButton", cardRect, new Vector2(-178f, 20f), new Vector2(1f, 0f),
            new Vector2(135f, 48f), "◀ BACK", secondaryBtnColor, headerTextColor, OnBackClicked);

        nextButton = CreateCardButton("NextButton", cardRect, new Vector2(-22f, 20f), new Vector2(1f, 0f),
            new Vector2(145f, 48f), "NEXT ▶", primaryBtnColor, Color.white, OnNextClicked);
        nextButtonText = nextButton.GetComponentInChildren<TextMeshProUGUI>();

        ApplyFontSizes();
    }

    private void OnSkipClicked()
    {
        CompleteAndClose();
    }

    private RectTransform CreateDimPanel(string name, Transform parent)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform), typeof(Image));
        obj.transform.SetParent(parent, false);
        Image img = obj.GetComponent<Image>();
        img.color = backdropDimColor;
        img.raycastTarget = true;
        return obj.GetComponent<RectTransform>();
    }

    private Image CreateEdgeLine(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 sizeDelta)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform), typeof(Image));
        obj.transform.SetParent(parent, false);
        RectTransform rt = obj.GetComponent<RectTransform>();
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = sizeDelta;
        Image img = obj.GetComponent<Image>();
        img.color = spotlightGlowColor;
        img.raycastTarget = false;
        return img;
    }

    private Button CreateCardButton(string name, Transform parent, Vector2 anchoredPos, Vector2 anchorAndPivot,
        Vector2 size, string label, Color bgColor, Color txtColor, UnityEngine.Events.UnityAction onClick)
    {
        GameObject btnObj = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        btnObj.transform.SetParent(parent, false);

        RectTransform rt = btnObj.GetComponent<RectTransform>();
        rt.anchorMin = anchorAndPivot;
        rt.anchorMax = anchorAndPivot;
        rt.pivot = anchorAndPivot;
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta = size;

        Image img = btnObj.GetComponent<Image>();
        img.color = bgColor;

        Outline outline = btnObj.AddComponent<Outline>();
        outline.effectColor = cardBorderColor;
        outline.effectDistance = new Vector2(2f, -2f);

        Button btn = btnObj.GetComponent<Button>();
        btn.onClick.AddListener(onClick);

        TextMeshProUGUI tmp = CreateText("Label", rt, Vector2.zero, Vector2.zero,
            buttonFontSize, FontStyles.Bold, TextAlignmentOptions.Center, txtColor);
        tmp.rectTransform.anchorMin = Vector2.zero;
        tmp.rectTransform.anchorMax = Vector2.one;
        tmp.rectTransform.offsetMin = Vector2.zero;
        tmp.rectTransform.offsetMax = Vector2.zero;
        tmp.text = label;

        return btn;
    }

    private TextMeshProUGUI CreateText(string name, Transform parent, Vector2 topLeft, Vector2 bottomRight,
        float size, FontStyles style, TextAlignmentOptions align, Color color)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform));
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
        tmp.raycastTarget = false;
        return tmp;
    }

    [ContextMenu("Test: Preview Low Friction & Wind")]
    public void PreviewLowFriction()
    {
        OpenIntroForCondition(FrictionCondition.Low, true);
    }

    [ContextMenu("Test: Preview High Friction & Wind")]
    public void PreviewHighFriction()
    {
        OpenIntroForCondition(FrictionCondition.High, true);
    }

    [ContextMenu("Test: Reset Seen Flags")]
    public void ResetIntroSeenFlag()
    {
        PlayerPrefs.DeleteKey(LowFrictionSeenKey);
        PlayerPrefs.DeleteKey(HighFrictionSeenKey);
        PlayerPrefs.DeleteKey(WindSeenKey);
        PlayerPrefs.Save();
    }
}