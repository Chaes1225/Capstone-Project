using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class JolenTutorialManager : MonoBehaviour
{
    public static JolenTutorialManager Instance { get; private set; }

    [Header("Tutorial Activation")]
    [Tooltip("Runs automatically when the Tutorial level (Level 1) is opened")]
    [SerializeField] private bool enableTutorialLevel = true;
    [SerializeField] private bool allowSkipTutorial = true;
    [SerializeField] private KeyCode skipKey = KeyCode.Tab;
    [SerializeField] private float stepAdvanceDelay = 0.45f;

    [Header("Tutorial Card Layout & Styling")]
    [Tooltip("Optional: assign your TextMeshPro Font Asset. If left empty, auto-detects your HUD font")]
    [SerializeField] private TMP_FontAsset tutorialFont;
    [SerializeField] private Vector2 cardAnchoredPosition = new Vector2(36f, -195f);
    [SerializeField] private Vector2 cardSize = new Vector2(760f, 290f);
    [SerializeField] private Color cardBackgroundColor = new Color(0.93f, 0.87f, 0.77f, 0.97f);
    [SerializeField] private Color cardBorderColor = new Color(0.14f, 0.10f, 0.06f, 1f);
    [SerializeField] private Color progressBarColor = new Color(0.21f, 0.73f, 0.18f, 1f);
    [SerializeField] private Color titleTextColor = new Color(0.14f, 0.09f, 0.05f, 1f);
    [SerializeField] private Color bodyTextColor = new Color(0.14f, 0.10f, 0.07f, 1f);
    [SerializeField] private Color highlightFooterColor = new Color(0.66f, 0.27f, 0.02f, 1f);

    [Header("Highlight Outline Styling")]
    [SerializeField] private Color outlineColor = new Color(1f, 0.84f, 0.16f, 1f);
    [SerializeField] private Color outlineShadowColor = new Color(0.12f, 0.08f, 0.03f, 0.95f);
    [SerializeField] private float outlineThickness = 4.5f;
    [SerializeField] private Vector2 highlightPadding = new Vector2(24f, 18f);
    [SerializeField] private float pulseSpeed = 4.5f;
    [SerializeField] private float pulseScaleAmount = 0.07f;

    [Header("Optional Custom Highlight Overrides (Auto-Detected if Empty)")]
    [SerializeField] private RectTransform shootHighlightUI;
    [SerializeField] private RectTransform aimHighlightUI;
    [SerializeField] private RectTransform curveHighlightUI;
    [SerializeField] private RectTransform releaseHighlightUI;
    [SerializeField] private RectTransform overviewHighlightUI;
    [SerializeField] private RectTransform inventoryHighlightUI;
    [SerializeField] private RectTransform objectiveHighlightUI;

    [Header("Optional 3D World Targets")]
    [SerializeField] private Transform playerJolenTransform;
    [SerializeField] private Transform arenaCenterTransform;

    private const int TotalSteps = 7;

    private int currentStep = 0;
    private bool isTutorialActive = false;
    private bool isTutorialCompleted = false;
    private bool isAdvancingStep = false;
    private float overviewHoldTimer = 0f;

    // Built-in Canvas & Card UI
    private GameObject tutorialCanvasObj;
    private RectTransform canvasRect;
    private GameObject cardRoot;
    private RectTransform cardRt;
    private RectTransform footerDividerRt;
    private TextMeshProUGUI stepCounterText;
    private TextMeshProUGUI titleText;
    private TextMeshProUGUI descriptionText;
    private TextMeshProUGUI hintStatusText;
    private TextMeshProUGUI skipLabelText;
    private Image progressFillImage;
    private Button skipButton;

    // Hollow Outline Frame & Pointer Arrow
    private RectTransform highlightBoxRect;
    private readonly Image[] outlineEdges = new Image[4];
    private RectTransform pointerArrowRect;
    private TextMeshProUGUI pointerArrowText;

    // Auto-detected references
    private Camera mainCam;
    private Shoot cachedShoot;
    private RectTransform autoAngleTextRect;
    private RectTransform autoPowerSliderRect;
    private RectTransform autoTargetOrderRect;

    public int CurrentStep => currentStep;
    public bool IsTutorialActive => isTutorialActive;
    public bool IsTutorialCompleted => isTutorialCompleted;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;

        // Migrate older Inspector coordinates so the card sits cleanly below the Wind & Ground panels
        if (cardAnchoredPosition.y > -160f)
        {
            cardAnchoredPosition = new Vector2(36f, -195f);
        }
        if (cardSize.x > 800f)
        {
            cardSize.x = 760f;
        }

        mainCam = Camera.main;
        AutoDetectSceneReferences();
        EnsureBuiltInTutorialUI();
        SetTutorialVisible(false);
    }

    private void Update()
    {
        if (!isTutorialActive || isTutorialCompleted) return;
        if (Time.timeScale <= 0f) return;

        if (allowSkipTutorial && Input.GetKeyDown(skipKey))
        {
            CompleteTutorial();
            return;
        }

        MonitorDirectStepInputs();
        UpdateHighlightVisuals();
    }

    private void OnDestroy()
    {
        if (tutorialCanvasObj != null)
        {
            Destroy(tutorialCanvasObj);
        }
    }

    public void OpenTutorialPanel()
    {
        if (!enableTutorialLevel)
        {
            isTutorialCompleted = true;
            isTutorialActive = false;
            SetTutorialVisible(false);
            return;
        }

        AutoDetectSceneReferences();
        EnsureBuiltInTutorialUI();
        ApplyFontToAllCardTexts();

        if (JolenInventory.Instance != null)
        {
            JolenInventory.Instance.EnsureTutorialSampleJolens(Color.green);
        }

        currentStep = 0;
        isTutorialCompleted = false;
        isTutorialActive = true;
        isAdvancingStep = false;
        overviewHoldTimer = 0f;

        SetTutorialVisible(true);
        RefreshStepUI();
    }

    public void CloseTutorialPanel()
    {
        StopAllCoroutines();
        isAdvancingStep = false;
        isTutorialActive = false;
        SetTutorialVisible(false);
    }

    public void TryAdvanceStep(int stepIndex)
    {
        if (!isTutorialActive || isTutorialCompleted || isAdvancingStep) return;
        if (stepIndex != currentStep) return;

        StartCoroutine(AdvanceAfterDelayRoutine(stepIndex));
    }

    public void NotifyTargetHitInTutorial(bool isLastTarget)
    {
        if (!isTutorialActive || isTutorialCompleted) return;

        if (currentStep >= TotalSteps - 1 || isLastTarget)
        {
            currentStep = TotalSteps - 1;
            RefreshStepUI();
            StartCoroutine(CompleteAfterFinalStepRoutine());
        }
    }

    public void SkipTutorial()
    {
        CompleteTutorial();
    }

    private void CompleteTutorial()
    {
        StopAllCoroutines();
        isAdvancingStep = false;
        isTutorialActive = false;
        isTutorialCompleted = true;
        currentStep = TotalSteps;
        SetTutorialVisible(false);

        if (SoundManager.Instance != null)
        {
            SoundManager.Instance.PlayWinSound();
        }
    }

    private IEnumerator AdvanceAfterDelayRoutine(int completedStep)
    {
        isAdvancingStep = true;
        SetHintStatus("<color=#1D7A2E>Nice! Advancing to next step...</color>");

        if (SoundManager.Instance != null)
        {
            SoundManager.Instance.PlayShiftOverviewSound();
        }

        yield return new WaitForSeconds(stepAdvanceDelay);

        if (!isTutorialActive || isTutorialCompleted) yield break;

        if (currentStep == completedStep)
        {
            currentStep++;
            if (currentStep >= TotalSteps)
            {
                CompleteTutorial();
            }
            else
            {
                RefreshStepUI();
            }
        }

        isAdvancingStep = false;
    }

    private IEnumerator CompleteAfterFinalStepRoutine()
    {
        isAdvancingStep = true;
        SetHintStatus("<color=#1D7A2E>Target knocked out! Tutorial Complete!</color>");
        yield return new WaitForSeconds(0.85f);
        CompleteTutorial();
    }

    private void MonitorDirectStepInputs()
    {
        if (isAdvancingStep) return;

        // Step 0: Hold Space to begin charging
        if (currentStep == 0 && Input.GetKeyDown(KeyCode.Space))
        {
            TryAdvanceStep(0);
        }
        // Step 1: Aim with Mouse or W/S while holding Space
        else if (currentStep == 1)
        {
            if (Input.GetKey(KeyCode.Space))
            {
                float mx = Mathf.Abs(Input.GetAxis("Mouse X"));
                float my = Mathf.Abs(Input.GetAxis("Mouse Y"));
                if (mx > 0.15f || my > 0.15f || Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.S))
                {
                    TryAdvanceStep(1);
                }
            }
            else
            {
                SetHintStatus("<color=#B34700>Hold SPACE, then move the Mouse or press W / S!</color>");
            }
        }
        // Step 2: Curve the ball with A/D or Left/Right arrows while charging
        else if (currentStep == 2)
        {
            if (Input.GetKey(KeyCode.Space))
            {
                if (Mathf.Abs(Input.GetAxis("Horizontal")) > 0.1f)
                {
                    TryAdvanceStep(2);
                }
            }
            else
            {
                SetHintStatus("<color=#B34700>Hold SPACE first, then press A or D to curve!</color>");
            }
        }
        // Step 3: Release Space to shoot
        else if (currentStep == 3 && Input.GetKeyUp(KeyCode.Space))
        {
            TryAdvanceStep(3);
        }
        // Step 4: Hold Left Shift to view from above
        else if (currentStep == 4)
        {
            if (Input.GetKey(KeyCode.LeftShift))
            {
                overviewHoldTimer += Time.deltaTime;
                if (overviewHoldTimer >= 0.45f)
                {
                    TryAdvanceStep(4);
                }
            }
        }
        // Step 5: Scroll Mouse Wheel to switch jolens in the inventory box
        else if (currentStep == 5)
        {
            if (Input.GetKey(KeyCode.Space))
            {
                SetHintStatus("<color=#B34700>Release SPACE first, then scroll the Mouse Wheel!</color>");
            }
            else if (Mathf.Abs(Input.mouseScrollDelta.y) >= 0.1f)
            {
                TryAdvanceStep(5);
            }
        }
    }

    private void SetHintStatus(string message)
    {
        if (hintStatusText == null || hintStatusText.text == message) return;
        hintStatusText.text = message;
        UpdateCardLayout();
    }

    private void RefreshStepUI()
    {
        if (stepCounterText != null)
        {
            stepCounterText.text = $"TUTORIAL LEVEL  •  STEP {currentStep + 1} OF {TotalSteps}";
        }

        if (progressFillImage != null)
        {
            progressFillImage.fillAmount = (float)(currentStep + 1) / TotalSteps;
        }

        switch (currentStep)
        {
            case 0:
                titleText.text = "1. HOW TO SHOOT (CHARGE)";
                descriptionText.text = "Press and hold <b><color=#B84A00>[SPACE]</color></b> to ready your jolen and enter aiming mode.";
                hintStatusText.text = "Highlighted: Your Jolen — Hold SPACE to start!";
                break;

            case 1:
                titleText.text = "2. HOW TO AIM & ADJUST ARC";
                descriptionText.text = "While holding <b><color=#B84A00>[SPACE]</color></b>, move the <b><color=#B84A00>[MOUSE]</color></b> left/right to aim, pull down/up for power, and press <b><color=#B84A00>[W] / [S]</color></b> to adjust your launch angle.";
                hintStatusText.text = "Highlighted: Angle & Power HUD — Adjust your aim now!";
                break;

            case 2:
                titleText.text = "3. HOW TO CURVE THE BALL";
                descriptionText.text = "While charging, hold <b><color=#B84A00>[A]</color></b> or <b><color=#B84A00>[D]</color></b> (or <b><color=#B84A00>[LEFT] / [RIGHT]</color></b>) to bend your shot sideways around obstacles.";
                hintStatusText.text = "Highlighted: Curve Indicator — Hold A or D to bend the path!";
                break;

            case 3:
                titleText.text = "4. RELEASE TO SHOOT";
                descriptionText.text = "Line up your trajectory dots with a target and release <b><color=#B84A00>[SPACE]</color></b> to launch your jolen!";
                hintStatusText.text = "Highlighted: Power Gauge — Release SPACE to fire!";
                break;

            case 4:
                titleText.text = "5. HOW TO VIEW FROM ABOVE";
                descriptionText.text = "Between shots, hold <b><color=#B84A00>[LEFT SHIFT]</color></b> to zoom out into an overhead bird's-eye view of the entire arena.";
                hintStatusText.text = "Highlighted: Top-Down Arena View — Hold LEFT SHIFT!";
                break;

            case 5:
                titleText.text = "6. YOUR JOLEN INVENTORY";
                descriptionText.text = "The bottom box holds your jolens: <b><color=#B84A00>[S]</color></b> (Light), <b><color=#B84A00>[SH]</color></b> (Heavy), plus knocked-out targets! Scroll the <b><color=#B84A00>[MOUSE WHEEL]</color></b> to switch.";
                hintStatusText.text = "Highlighted: Inventory Box — Scroll Mouse Wheel to switch!";
                break;

            case 6:
                titleText.text = "7. CLEAR THE TARGET CIRCLE";
                descriptionText.text = "Use everything you learned—aim, curve, and pick the right jolen—to knock a target jolen out of the ring!";
                hintStatusText.text = "Highlighted: Target Objective — Knock a jolen out!";
                break;
        }

        UpdateCardLayout();
    }

    // ---------------------------------------------------------------
    //  AUTO-FIT CARD HEIGHT SO ALL TEXT STAYS INSIDE THE BOX
    // ---------------------------------------------------------------
    private void UpdateCardLayout()
    {
        if (cardRt == null || descriptionText == null || hintStatusText == null || titleText == null) return;

        float width = Mathf.Max(cardSize.x, 720f);
        float sidePadding = 26f;
        float contentWidth = width - (sidePadding * 2f);

        cardRt.anchoredPosition = cardAnchoredPosition;

        float cursorY = -80f;
        SetTopAnchoredRect(titleText.rectTransform, sidePadding, -sidePadding, cursorY, cursorY - 36f);
        cursorY -= 44f;

        float descHeight = Mathf.Max(52f, descriptionText.GetPreferredValues(descriptionText.text, contentWidth, 0f).y + 6f);
        SetTopAnchoredRect(descriptionText.rectTransform, sidePadding, -sidePadding, cursorY, cursorY - descHeight);
        cursorY -= (descHeight + 14f);

        if (footerDividerRt != null)
        {
            SetTopAnchoredRect(footerDividerRt, sidePadding, -sidePadding, cursorY, cursorY - 2f);
            cursorY -= 12f;
        }

        float hintHeight = Mathf.Max(28f, hintStatusText.GetPreferredValues(hintStatusText.text, contentWidth, 0f).y + 6f);
        SetTopAnchoredRect(hintStatusText.rectTransform, sidePadding, -sidePadding, cursorY, cursorY - hintHeight);
        cursorY -= (hintHeight + 22f);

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
    //  HOLLOW OUTLINE FRAME & POINTER ARROW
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

        RectTransform targetUI = GetCurrentUIHighlightTarget();
        if (targetUI != null && targetUI.gameObject.activeInHierarchy)
        {
            PositionHighlightAroundUI(targetUI, pulse);
            return;
        }

        Transform worldTarget = GetCurrentWorldHighlightTarget();
        if (worldTarget != null && mainCam != null)
        {
            PositionHighlightAroundWorldObject(worldTarget, pulse);
            return;
        }

        highlightBoxRect.gameObject.SetActive(false);
    }

    private RectTransform GetCurrentUIHighlightTarget()
    {
        switch (currentStep)
        {
            case 0: return shootHighlightUI;
            case 1: return aimHighlightUI != null ? aimHighlightUI : autoAngleTextRect;
            case 2: return curveHighlightUI != null ? curveHighlightUI : autoAngleTextRect;
            case 3: return releaseHighlightUI != null ? releaseHighlightUI : autoPowerSliderRect;
            case 4: return overviewHighlightUI;
            case 5:
                if (inventoryHighlightUI != null) return inventoryHighlightUI;
                if (JolenInventory.Instance != null) return JolenInventory.Instance.InventoryBoxRect;
                return null;
            case 6: return objectiveHighlightUI != null ? objectiveHighlightUI : autoTargetOrderRect;
            default: return null;
        }
    }

    private Transform GetCurrentWorldHighlightTarget()
    {
        if (currentStep == 0 || currentStep == 3)
        {
            return playerJolenTransform;
        }

        if (currentStep == 4)
        {
            return arenaCenterTransform != null ? arenaCenterTransform : playerJolenTransform;
        }

        if (currentStep == 6)
        {
            TargetJolen[] targets = FindObjectsByType<TargetJolen>(FindObjectsSortMode.None);
            foreach (var t in targets)
            {
                if (t != null && t.gameObject.activeInHierarchy && t.State == JolenState.InCircle)
                {
                    return t.transform;
                }
            }
        }

        return playerJolenTransform;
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
        size.x = Mathf.Max(size.x, 120f);
        size.y = Mathf.Max(size.y, 50f);

        highlightBoxRect.gameObject.SetActive(true);
        highlightBoxRect.anchoredPosition = center;
        highlightBoxRect.sizeDelta = size;
        highlightBoxRect.localScale = new Vector3(pulseScale, pulseScale, 1f);

        UpdatePointerArrow(center, size);
    }

    private void PositionHighlightAroundWorldObject(Transform target, float pulseScale)
    {
        Vector3 screenPos = mainCam.WorldToScreenPoint(target.position);
        if (screenPos.z <= 0f)
        {
            highlightBoxRect.gameObject.SetActive(false);
            return;
        }

        RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screenPos, null, out Vector2 localPt);

        float boxDimension = (currentStep == 4) ? 260f : 125f;
        Vector2 size = new Vector2(boxDimension, boxDimension);

        highlightBoxRect.gameObject.SetActive(true);
        highlightBoxRect.anchoredPosition = localPt;
        highlightBoxRect.sizeDelta = size;
        highlightBoxRect.localScale = new Vector3(pulseScale, pulseScale, 1f);

        UpdatePointerArrow(localPt, size);
    }

    private void UpdatePointerArrow(Vector2 boxCenter, Vector2 boxSize)
    {
        if (pointerArrowRect == null) return;

        float bounce = Mathf.Sin(Time.unscaledTime * pulseSpeed * 1.3f) * 8f;
        bool placeBelow = boxCenter.y > 180f;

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

    private void SetTutorialVisible(bool visible)
    {
        if (tutorialCanvasObj != null)
        {
            tutorialCanvasObj.SetActive(visible);
        }
    }

    private void AutoDetectSceneReferences()
    {
        if (mainCam == null) mainCam = Camera.main;

        if (cachedShoot == null)
        {
            cachedShoot = FindFirstObjectByType<Shoot>();
        }

        if (cachedShoot != null && playerJolenTransform == null)
        {
            Rigidbody rb = cachedShoot.GetComponentInChildren<Rigidbody>();
            playerJolenTransform = (rb != null) ? rb.transform : cachedShoot.transform;
        }

        if (tutorialFont == null || autoAngleTextRect == null || autoPowerSliderRect == null || autoTargetOrderRect == null)
        {
            TextMeshProUGUI[] allTexts = FindObjectsByType<TextMeshProUGUI>(FindObjectsSortMode.None);
            foreach (var t in allTexts)
            {
                if (t == null) continue;

                if (tutorialFont == null && t.font != null &&
                    (t.text.Contains("Ground:") || t.text.Contains("Wind") || t.text.Contains("Angle:") || t.text.Contains("Jolens in circle:")))
                {
                    tutorialFont = t.font;
                }

                if (autoAngleTextRect == null && t.text.Contains("Angle:"))
                {
                    autoAngleTextRect = t.rectTransform;
                }
                else if (autoTargetOrderRect == null && t.text.Contains("Jolens in circle:"))
                {
                    autoTargetOrderRect = t.rectTransform;
                }
            }

            Slider[] allSliders = FindObjectsByType<Slider>(FindObjectsSortMode.None);
            if (allSliders.Length > 0 && autoPowerSliderRect == null)
            {
                autoPowerSliderRect = allSliders[0].GetComponent<RectTransform>();
            }
        }
    }

    private void ApplyFontToAllCardTexts()
    {
        if (tutorialFont == null) return;
        if (stepCounterText != null) stepCounterText.font = tutorialFont;
        if (titleText != null) titleText.font = tutorialFont;
        if (descriptionText != null) descriptionText.font = tutorialFont;
        if (hintStatusText != null) hintStatusText.font = tutorialFont;
        if (skipLabelText != null) skipLabelText.font = tutorialFont;
    }

    // ---------------------------------------------------------------
    //  BUILT-IN TUTORIAL CARD & HOLLOW OUTLINE OVERLAY UI
    // ---------------------------------------------------------------
    private void EnsureBuiltInTutorialUI()
    {
        if (tutorialCanvasObj != null) return;

        tutorialCanvasObj = new GameObject("JolenTutorialCanvas");
        tutorialCanvasObj.transform.SetParent(transform, false);

        Canvas canvas = tutorialCanvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 30;

        CanvasScaler scaler = tutorialCanvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        tutorialCanvasObj.AddComponent<GraphicRaycaster>();
        canvasRect = tutorialCanvasObj.GetComponent<RectTransform>();

        // 1. Hollow 4-Edge Highlight Outline Frame (No Center Fill)
        GameObject hlObj = new GameObject("TutorialHighlightOutline", typeof(RectTransform));
        hlObj.transform.SetParent(tutorialCanvasObj.transform, false);

        highlightBoxRect = hlObj.GetComponent<RectTransform>();
        highlightBoxRect.anchorMin = new Vector2(0.5f, 0.5f);
        highlightBoxRect.anchorMax = new Vector2(0.5f, 0.5f);
        highlightBoxRect.pivot = new Vector2(0.5f, 0.5f);
        highlightBoxRect.sizeDelta = new Vector2(160f, 80f);

        float thickness = Mathf.Max(2f, outlineThickness);
        outlineEdges[0] = CreateOutlineEdge("TopEdge", highlightBoxRect, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, thickness));
        outlineEdges[1] = CreateOutlineEdge("BottomEdge", highlightBoxRect, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, thickness));
        outlineEdges[2] = CreateOutlineEdge("LeftEdge", highlightBoxRect, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(thickness, 0f));
        outlineEdges[3] = CreateOutlineEdge("RightEdge", highlightBoxRect, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), new Vector2(thickness, 0f));

        // Bouncing Pointer Arrow attached to the highlight outline
        GameObject arrowObj = new GameObject("HighlightPointerArrow", typeof(RectTransform));
        arrowObj.transform.SetParent(hlObj.transform, false);

        pointerArrowRect = arrowObj.GetComponent<RectTransform>();
        pointerArrowRect.anchorMin = new Vector2(0.5f, 0.5f);
        pointerArrowRect.anchorMax = new Vector2(0.5f, 0.5f);
        pointerArrowRect.pivot = new Vector2(0.5f, 0.5f);
        pointerArrowRect.sizeDelta = new Vector2(60f, 44f);

        pointerArrowText = arrowObj.AddComponent<TextMeshProUGUI>();
        pointerArrowText.text = "▼";
        pointerArrowText.fontSize = 34f;
        pointerArrowText.fontStyle = FontStyles.Bold;
        pointerArrowText.alignment = TextAlignmentOptions.Center;
        pointerArrowText.color = outlineColor;
        pointerArrowText.outlineWidth = 0.35f;
        pointerArrowText.outlineColor = outlineShadowColor;
        pointerArrowText.raycastTarget = false;

        // 2. Left-Aligned Tutorial Instruction Card (Below Ground & Wind Panels)
        cardRoot = new GameObject("TutorialCard", typeof(RectTransform), typeof(Image));
        cardRoot.transform.SetParent(tutorialCanvasObj.transform, false);

        cardRt = cardRoot.GetComponent<RectTransform>();
        cardRt.anchorMin = new Vector2(0f, 1f);
        cardRt.anchorMax = new Vector2(0f, 1f);
        cardRt.pivot = new Vector2(0f, 1f);
        cardRt.anchoredPosition = cardAnchoredPosition;
        cardRt.sizeDelta = cardSize;

        Image cardBg = cardRoot.GetComponent<Image>();
        cardBg.color = cardBackgroundColor;
        cardBg.raycastTarget = true;

        Outline cardBorder = cardRoot.AddComponent<Outline>();
        cardBorder.effectColor = cardBorderColor;
        cardBorder.effectDistance = new Vector2(3.5f, -3.5f);

        // Progress Bar flush along the top edge of the card
        GameObject progBgObj = new GameObject("ProgressBarBg", typeof(RectTransform), typeof(Image));
        progBgObj.transform.SetParent(cardRoot.transform, false);
        RectTransform progBgRt = progBgObj.GetComponent<RectTransform>();
        progBgRt.anchorMin = new Vector2(0f, 1f);
        progBgRt.anchorMax = new Vector2(1f, 1f);
        progBgRt.pivot = new Vector2(0.5f, 1f);
        progBgRt.anchoredPosition = Vector2.zero;
        progBgRt.sizeDelta = new Vector2(0f, 14f);
        progBgObj.GetComponent<Image>().color = new Color(0.20f, 0.15f, 0.10f, 0.22f);

        GameObject progFillObj = new GameObject("ProgressBarFill", typeof(RectTransform), typeof(Image));
        progFillObj.transform.SetParent(progBgObj.transform, false);
        RectTransform progFillRt = progFillObj.GetComponent<RectTransform>();
        progFillRt.anchorMin = Vector2.zero;
        progFillRt.anchorMax = Vector2.one;
        progFillRt.offsetMin = Vector2.zero;
        progFillRt.offsetMax = Vector2.zero;
        progressFillImage = progFillObj.GetComponent<Image>();
        progressFillImage.color = progressBarColor;
        progressFillImage.type = Image.Type.Filled;
        progressFillImage.fillMethod = Image.FillMethod.Horizontal;

        // Step Counter Header
        stepCounterText = CreateCardText("StepCounter", cardRoot.transform,
            new Vector2(26f, -28f), new Vector2(-210f, -64f),
            18f, FontStyles.Bold, TextAlignmentOptions.Left, new Color(0.36f, 0.27f, 0.18f, 1f));

        // Step Title
        titleText = CreateCardText("StepTitle", cardRoot.transform,
            new Vector2(26f, -80f), new Vector2(-26f, -116f),
            25f, FontStyles.Bold, TextAlignmentOptions.Left, titleTextColor);

        // Step Description
        descriptionText = CreateCardText("StepDescription", cardRoot.transform,
            new Vector2(26f, -124f), new Vector2(-26f, -202f),
            21f, FontStyles.Normal, TextAlignmentOptions.TopLeft, bodyTextColor);
        descriptionText.lineSpacing = 6f;

        // Subtle Divider Line above Footer
        GameObject divObj = new GameObject("FooterDivider", typeof(RectTransform), typeof(Image));
        divObj.transform.SetParent(cardRoot.transform, false);
        footerDividerRt = divObj.GetComponent<RectTransform>();
        Image divImg = divObj.GetComponent<Image>();
        divImg.color = new Color(0.25f, 0.18f, 0.12f, 0.25f);
        divImg.raycastTarget = false;

        // Highlight Callout Footer
        hintStatusText = CreateCardText("HighlightStatus", cardRoot.transform,
            new Vector2(26f, -218f), new Vector2(-26f, -258f),
            19f, FontStyles.Bold, TextAlignmentOptions.Left, highlightFooterColor);

        // Skip Button (Top-Right inside the Card)
        if (allowSkipTutorial)
        {
            GameObject skipObj = new GameObject("SkipTutorialButton", typeof(RectTransform), typeof(Image), typeof(Button));
            skipObj.transform.SetParent(cardRoot.transform, false);

            RectTransform skipRt = skipObj.GetComponent<RectTransform>();
            skipRt.anchorMin = new Vector2(1f, 1f);
            skipRt.anchorMax = new Vector2(1f, 1f);
            skipRt.pivot = new Vector2(1f, 1f);
            skipRt.anchoredPosition = new Vector2(-22f, -24f);
            skipRt.sizeDelta = new Vector2(166f, 42f);

            Image skipImg = skipObj.GetComponent<Image>();
            skipImg.color = new Color(0.26f, 0.23f, 0.20f, 0.96f);

            Outline skipOutline = skipObj.AddComponent<Outline>();
            skipOutline.effectColor = new Color(0.12f, 0.09f, 0.06f, 1f);
            skipOutline.effectDistance = new Vector2(2f, -2f);

            skipButton = skipObj.GetComponent<Button>();
            skipButton.onClick.AddListener(SkipTutorial);

            GameObject skipLabelObj = new GameObject("SkipLabel", typeof(RectTransform));
            skipLabelObj.transform.SetParent(skipObj.transform, false);

            RectTransform skipLabelRt = skipLabelObj.GetComponent<RectTransform>();
            skipLabelRt.anchorMin = Vector2.zero;
            skipLabelRt.anchorMax = Vector2.one;
            skipLabelRt.offsetMin = Vector2.zero;
            skipLabelRt.offsetMax = Vector2.zero;

            skipLabelText = skipLabelObj.AddComponent<TextMeshProUGUI>();
            if (tutorialFont != null) skipLabelText.font = tutorialFont;
            skipLabelText.fontSize = 17f;
            skipLabelText.fontStyle = FontStyles.Bold;
            skipLabelText.alignment = TextAlignmentOptions.Center;
            skipLabelText.color = Color.white;
            skipLabelText.raycastTarget = false;
            skipLabelText.text = "SKIP [TAB]";
        }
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
        if (tutorialFont != null) tmp.font = tutorialFont;
        tmp.fontSize = size;
        tmp.fontStyle = style;
        tmp.alignment = align;
        tmp.color = color;
        tmp.enableWordWrapping = true;
        tmp.raycastTarget = false;
        return tmp;
    }
}