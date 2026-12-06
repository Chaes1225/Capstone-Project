using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Serialization;
using TMPro;

[DefaultExecutionOrder(1000)]
public class SoloInGameTutorial : MonoBehaviour
{
    [Header("Core References")]
    public GameManager gameManager;
    public PlayerThrow player;
    public Camera mainCamera;

    [Tooltip("I-drag dito ang dati mong TutorialPanel (yung may A/D, W/S, Space).")]
    public GameObject existingTutorialPanel;

    [Tooltip("I-drag dito yung 'countdown text' object mula sa Hierarchy.")]
    public TextMeshProUGUI countdownText;

    [Header("Tutorial UI (Ilagay sa pinakababa ng main Canvas)")]
    public GameObject darkOverlayPanel;       // Plain UI Panel (Black, Alpha ~195)
    public RectTransform descriptionPanel;    // RectTransform ng DescriptionPanel
    public TextMeshProUGUI titleText;
    public TextMeshProUGUI descriptionText;

    [FormerlySerializedAs("nextButtonText")]
    [Tooltip("Plain TextMeshProUGUI lang sa loob ng DescriptionPanel.")]
    public TextMeshProUGUI promptText;

    [Header("Keyboard Prompt Settings")]
    public KeyCode nextStepKey = KeyCode.Space;

    [Header("Continue Green Flash Effect")]
    [Tooltip("Optional: I-drag dito ang Image ng DescriptionPanel. Kusang kukunin sa DescriptionPanel kung blangko.")]
    public Image descriptionPanelImage;
    public Color successPanelColor = new Color(0.3f, 0.95f, 0.45f, 1f);
    public float greenFlashDuration = 0.4f;
    public float successPopScale = 1.05f;
    [Tooltip("Optional: Sound effect kapag pinindot ang Space para mag-continue.")]
    public AudioClip continueSfx;
    [Range(0f, 1f)]
    public float sfxVolume = 0.9f;

    [Header("Panel Positioning (Mas negative X = mas pakaliwa)")]
    public Vector2 lataPanelOffsetFromCenter = new Vector2(-250f, 155f);
    public Vector2 windPanelOffset = new Vector2(-460f, 115f);
    public Vector2 questPanelOffset = new Vector2(-470f, -35f);
    public Vector2 inventoryPanelOffset = new Vector2(-490f, 0f);
    public float screenEdgePadding = 24f;

    [Header("Selected UI Highlight & Ripple Border Effects")]
    public RectTransform pointerArrow;
    public float pointerDistance = 90f;
    public bool rotateArrowToTarget = true;
    public Color glowOutlineColor = new Color(1f, 0.85f, 0.1f, 1f);
    [Tooltip("Optional: I-drag dito kung may sarili kang 9-slice border sprite. Iwang blangko para gumawa ng malinis na yellow border kusa.")]
    public Sprite customHighlightBorderSprite;
    public float highlightBorderPadding = 8f;
    public float rippleExpandPixels = 18f;
    public float rippleSpeed = 1.35f;
    public float pulseScaleAmount = 0.05f;
    public float pulseSpeed = 5f;

    [Header("3 UI Elements na Iha-highlight")]
    public RectTransform windUI;
    public RectTransform questButtonUI;
    public RectTransform inventoryUI;

    [Header("Camera Zoom & Lata Glow Settings")]
    public float zoomDuration = 0.8f;
    public float zoomDistanceFromLata = 2.8f;
    public float zoomHeightOffset = 0.75f;
    public Color lataGlowColor = new Color(1f, 0.82f, 0.15f, 1f);

    [Header("Settings")]
    public bool playOncePerSession = true;

    private bool sawExistingPanelOpen = false;
    private bool isRunning = false;
    private bool isCountingDown = false;
    private bool isFlashingPanel = false;
    private bool hasFinished = false;
    private bool nextPressed = false;

    // DescriptionPanel color & scale cache para sa green flash
    private Color originalPanelColor = Color.white;
    private Vector3 originalPanelScale = Vector3.one;
    private bool panelDefaultsCached = false;
    private AudioSource sfxSource;
    private bool createdCustomSfxSource = false;

    // Camera override sa LateUpdate para zero shake
    private bool overrideCamera = false;
    private Vector3 desiredCamPos;
    private Quaternion desiredCamRot;
    private Transform savedCamParent;
    private List<MonoBehaviour> pausedCameraScripts = new List<MonoBehaviour>();

    // Lata glow state
    private Transform glowingLata;
    private Light lataHighlightLight;
    private List<Material> lataMaterials = new List<Material>();
    private List<Color> lataOriginalEmissions = new List<Color>();

    // Highlighted UI + Ripple Border state
    private RectTransform highlightedTarget;
    private Transform savedParent;
    private int savedSiblingIndex;
    private Vector3 savedLocalScale;
    private Outline addedGlowOutline;

    private RectTransform highlightFrameRoot;
    private RectTransform innerBorderRect;
    private RectTransform outerRippleRect;
    private Image innerBorderImage;
    private Image outerRippleImage;
    private Sprite generatedBorderSprite;

    void Awake()
    {
        if (countdownText == null)
        {
            foreach (TextMeshProUGUI tmp in FindObjectsOfType<TextMeshProUGUI>(true))
            {
                if (tmp.name.ToLower().Contains("countdown"))
                {
                    countdownText = tmp;
                    break;
                }
            }
        }

        CacheDescriptionPanelDefaults();
        HideTutorialUI();
    }

    void OnDestroy()
    {
        if (highlightFrameRoot != null)
            Destroy(highlightFrameRoot.gameObject);

        if (createdCustomSfxSource && sfxSource != null)
            Destroy(sfxSource.gameObject);
    }

    void CacheDescriptionPanelDefaults()
    {
        if (panelDefaultsCached) return;

        if (descriptionPanel != null)
        {
            if (descriptionPanelImage == null)
                descriptionPanelImage = descriptionPanel.GetComponent<Image>();

            originalPanelScale = descriptionPanel.localScale;
            if (originalPanelScale.sqrMagnitude < 0.001f)
                originalPanelScale = Vector3.one;
        }

        if (descriptionPanelImage != null)
        {
            originalPanelColor = descriptionPanelImage.color;
            panelDefaultsCached = true;
        }
    }

    void ResetDescriptionPanelAppearance()
    {
        if (descriptionPanelImage != null && panelDefaultsCached)
            descriptionPanelImage.color = originalPanelColor;

        if (descriptionPanel != null && panelDefaultsCached)
            descriptionPanel.localScale = originalPanelScale;
    }

    // Tinatawag ng PauseManager kapag nag-Restart, Select Mode, o Back to Plaza
    public void ResetTutorial()
    {
        StopAllCoroutines();

        Camera cam = mainCamera != null ? mainCamera : Camera.main;
        overrideCamera = false;
        if (cam != null && savedCamParent != null)
        {
            cam.transform.SetParent(savedCamParent, worldPositionStays: true);
            savedCamParent = null;
        }
        PauseExternalCameraScripts(cam, false);

        // Ibalik ang InteractiveTutorial para gumana ulit sa susunod na Solo o Multiplayer match
        foreach (InteractiveTutorial inter in FindObjectsOfType<InteractiveTutorial>(true))
        {
            if (inter != null)
                inter.enabled = true;
        }

        SetLataGlow(null, false);
        ClearHighlight();
        ResetDescriptionPanelAppearance();
        HideTutorialUI();
        SuppressCountdownObject();

        sawExistingPanelOpen = false;
        isRunning = false;
        isCountingDown = false;
        isFlashingPanel = false;
        hasFinished = false;
        nextPressed = false;
    }

    void Update()
    {
        if (gameManager == null || player == null) return;

        bool inSoloLevel1 = !TwoPlayerManager.Active
                            && gameManager.currentLevelIndex == 0
                            && !ModeSelectUI.IsOpen
                            && !LevelSelectUI.IsOpen;

        if (!inSoloLevel1)
        {
            sawExistingPanelOpen = false;
            return;
        }

        if (!isRunning && !(playOncePerSession && hasFinished))
        {
            if (existingTutorialPanel != null)
            {
                bool oldCountdownTriggered = sawExistingPanelOpen && IsEarlyCountdownActive();

                if (existingTutorialPanel.activeInHierarchy && !oldCountdownTriggered)
                {
                    sawExistingPanelOpen = true;
                }
                else if (sawExistingPanelOpen && (!existingTutorialPanel.activeInHierarchy || oldCountdownTriggered))
                {
                    sawExistingPanelOpen = false;
                    existingTutorialPanel.SetActive(false);
                    StopEarlyTutorialCountdown();
                    StartCoroutine(RunTutorialFlow());
                }
            }
            else
            {
                StartCoroutine(RunTutorialFlow());
            }
        }

        if (isRunning)
        {
            player.inputLocked = true;

            if (!isCountingDown && !isFlashingPanel)
            {
                if (Input.GetKeyDown(nextStepKey) || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
                {
                    nextPressed = true;
                }
            }
        }

        UpdateHighlightEffects();
        UpdateLataGlowEffect();
    }

    void LateUpdate()
    {
        if (gameManager == null) return;

        bool inSoloLevel1 = !TwoPlayerManager.Active
                            && gameManager.currentLevelIndex == 0
                            && !ModeSelectUI.IsOpen
                            && !LevelSelectUI.IsOpen;

        if (inSoloLevel1 && !hasFinished && !isCountingDown)
        {
            SuppressCountdownObject();
        }

        if (overrideCamera)
        {
            Camera cam = mainCamera != null ? mainCamera : Camera.main;
            if (cam != null)
            {
                EnsureCameraActive(cam);
                cam.transform.position = desiredCamPos;
                cam.transform.rotation = desiredCamRot;
            }
        }
    }

    void EnsureCameraActive(Camera cam)
    {
        if (cam == null) return;
        Transform t = cam.transform;
        while (t != null)
        {
            if (!t.gameObject.activeSelf)
                t.gameObject.SetActive(true);
            t = t.parent;
        }
        if (!cam.enabled)
            cam.enabled = true;
    }

    bool IsEarlyCountdownActive()
    {
        if (countdownText == null) return false;
        string t = countdownText.text != null ? countdownText.text.Trim() : "";
        return countdownText.gameObject.activeInHierarchy && !string.IsNullOrEmpty(t);
    }

    void SuppressCountdownObject()
    {
        if (countdownText != null)
        {
            if (!string.IsNullOrEmpty(countdownText.text))
                countdownText.text = "";
            if (countdownText.gameObject.activeSelf)
                countdownText.gameObject.SetActive(false);
        }
    }

    void StopEarlyTutorialCountdown()
    {
        foreach (MonoBehaviour mb in FindObjectsOfType<MonoBehaviour>(true))
        {
            if (mb == null || mb == this) continue;

            if (mb is InteractiveTutorial inter)
            {
                inter.StopAllCoroutines();
                inter.HideAllStepObjects();
                inter.enabled = false;
                continue;
            }

            string typeName = mb.GetType().Name;
            bool referencesTutorial = typeName.Contains("Tutorial") || typeName.Contains("Countdown");

            if (!referencesTutorial)
            {
                FieldInfo[] fields = mb.GetType().GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                foreach (FieldInfo f in fields)
                {
                    object val = f.GetValue(mb);
                    if (val == null) continue;

                    if (existingTutorialPanel != null &&
                        (ReferenceEquals(val, existingTutorialPanel) || ReferenceEquals(val, existingTutorialPanel.transform)))
                    {
                        referencesTutorial = true;
                        break;
                    }

                    if (countdownText != null &&
                        (ReferenceEquals(val, countdownText) ||
                         ReferenceEquals(val, countdownText.gameObject) ||
                         ReferenceEquals(val, countdownText.transform)))
                    {
                        referencesTutorial = true;
                        break;
                    }
                }
            }

            if (referencesTutorial)
            {
                mb.StopAllCoroutines();
                mb.CancelInvoke();
                if (mb != gameManager && mb != player)
                    mb.enabled = false;
            }
        }

        SuppressCountdownObject();
    }

    // Tinatawag ang PlayerThrow.ForceResetAim() + ResetAimRotation() para mawala ang
    // trajectory line at siguradong nakatutok sa harap ang player at camera.
    void ResetPlayerTrajectoryAndCharge()
    {
        if (player == null) return;

        player.ForceResetAim();
        player.ResetAimRotation();
        EnsureCameraActive(mainCamera != null ? mainCamera : Camera.main);
    }

    void UnlockPlayerControls()
    {
        if (player == null) return;

        player.enabled = true;
        player.inputLocked = false;

        player.allowA = true;
        player.allowD = true;
        player.allowW = true;
        player.allowS = true;
        player.allowCharge = true;
        player.allowThrow = true;
    }

    IEnumerator RunTutorialFlow()
    {
        isRunning = true;
        isCountingDown = false;
        isFlashingPanel = false;
        if (player != null) player.inputLocked = true;

        Camera cam = mainCamera != null ? mainCamera : Camera.main;
        EnsureCameraActive(cam);

        // I-center muna ang player at camera bago kunin ang origCamPos/origCamRot
        // para hindi ma-save yung nakalingon na angle mula sa A/D practice step.
        ResetPlayerTrajectoryAndCharge();

        string promptLabel = $"Press [{nextStepKey}] to Continue";

        PauseExternalCameraScripts(cam, true);

        if (cam != null)
        {
            savedCamParent = cam.transform.parent;
            cam.transform.SetParent(null, worldPositionStays: true);
        }

        Vector3 origCamPos = cam != null ? cam.transform.position : Vector3.zero;
        Quaternion origCamRot = cam != null ? cam.transform.rotation : Quaternion.identity;

        // ====================================================
        // STEP 1: ZOOM SA LATA + UMIILAW NA LATA + UPPER-LEFT PANEL
        // ====================================================
        Transform lata = FindLevel1Lata();
        if (lata != null)
            SetLataGlow(lata, true);

        if (cam != null && lata != null)
        {
            Vector3 dirToPlayer = origCamPos - lata.position;
            dirToPlayer.y = 0f;
            if (dirToPlayer.sqrMagnitude < 0.01f && player != null) dirToPlayer = -player.transform.forward;
            if (dirToPlayer.sqrMagnitude < 0.01f) dirToPlayer = Vector3.back;
            dirToPlayer.Normalize();

            Vector3 targetPos = lata.position + (dirToPlayer * zoomDistanceFromLata) + (Vector3.up * zoomHeightOffset);
            Quaternion targetRot = Quaternion.LookRotation((lata.position + Vector3.up * 0.3f) - targetPos);

            yield return MoveCamera(origCamPos, origCamRot, targetPos, targetRot, zoomDuration);
        }

        SetDarkOverlay(false);
        ShowDescription(
            "YOUR TARGET (LATA)",
            "This is your target! Knock down the tin can using your slipper before you run out of throws.",
            promptLabel
        );
        PositionPanelAtScreenOffset(lataPanelOffsetFromCenter);
        yield return WaitForNext();

        // ====================================================
        // IBALIK ANG CAMERA BAGO MAG-UI HIGHLIGHTS
        // ====================================================
        SetLataGlow(null, false);
        HideTutorialUI();

        if (cam != null && lata != null)
        {
            yield return MoveCamera(desiredCamPos, desiredCamRot, origCamPos, origCamRot, 0.6f);
        }

        overrideCamera = false;
        if (cam != null && savedCamParent != null)
        {
            cam.transform.SetParent(savedCamParent, worldPositionStays: true);
            savedCamParent = null;
        }

        if (player != null) player.ResetAimRotation();
        EnsureCameraActive(cam);
        PauseExternalCameraScripts(cam, false);

        // ====================================================
        // STEP 2: HIGHLIGHT WIND UI
        // ====================================================
        SetDarkOverlay(true);
        HighlightUI(windUI);
        ShowDescription(
            "WIND INDICATOR",
            "This shows the wind direction and speed. Strong wind pushes your slipper mid-air, so adjust your aim!",
            promptLabel
        );
        PositionPanelNearUI(windUI, windPanelOffset);
        yield return WaitForNext();

        // ====================================================
        // STEP 3: HIGHLIGHT QUEST BUTTON
        // ====================================================
        HighlightUI(questButtonUI);
        ShowDescription(
            "QUESTS & OBJECTIVES",
            "Click this Quest button to view your missions. Complete quests to earn rewards and unlock new slippers!",
            promptLabel
        );
        PositionPanelNearUI(questButtonUI, questPanelOffset);
        yield return WaitForNext();

        // ====================================================
        // STEP 4: HIGHLIGHT SLIPPER INVENTORY
        // ====================================================
        HighlightUI(inventoryUI);
        ShowDescription(
            "SLIPPER INVENTORY",
            "Select your unlocked slippers here. Each slipper has different throwing speed and wind resistance!",
            $"Press [{nextStepKey}] to Start"
        );
        PositionPanelNearUI(inventoryUI, inventoryPanelOffset);
        yield return WaitForNext();

        // ====================================================
        // STEP 5: TAPOS NA TUTORIAL -> 3, 2, 1, GO! COUNTDOWN
        // ====================================================
        ClearHighlight();
        HideTutorialUI();

        isCountingDown = true;
        yield return PlayFinalCountdown();

        // Linisin ang trajectory/charge at i-center ang camera bago i-unlock ang controls
        ResetPlayerTrajectoryAndCharge();

        isCountingDown = false;
        UnlockPlayerControls();
        ResetPlayerTrajectoryAndCharge();
        isRunning = false;
        hasFinished = true;

        // Susunod na frame: siguraduhing nakaharap pa rin sa gitna at malinis
        yield return null;
        ResetPlayerTrajectoryAndCharge();
        UnlockPlayerControls();
    }

    IEnumerator PlayFinalCountdown()
    {
        if (countdownText == null) yield break;

        Transform origParent = countdownText.transform.parent;
        int origSibling = countdownText.transform.GetSiblingIndex();
        Color origColor = countdownText.color;
        Vector3 origScale = countdownText.transform.localScale;
        if (origScale.sqrMagnitude < 0.001f) origScale = Vector3.one;

        Transform mainCanvas = darkOverlayPanel != null ? darkOverlayPanel.transform.parent : null;
        if (mainCanvas != null)
        {
            countdownText.transform.SetParent(mainCanvas, worldPositionStays: true);
        }

        countdownText.gameObject.SetActive(true);
        countdownText.enabled = true;
        countdownText.transform.SetAsLastSibling();

        CanvasGroup cg = countdownText.GetComponent<CanvasGroup>();
        if (cg != null) cg.alpha = 1f;

        Color visibleColor = origColor;
        visibleColor.a = 1f;
        countdownText.color = visibleColor;

        if (GameAudioManager.Instance != null)
            GameAudioManager.Instance.PlayCountdown();

        string[] steps = { "3", "2", "1", "GO!" };
        foreach (string s in steps)
        {
            countdownText.text = s;
            countdownText.color = visibleColor;
            float t = 0f;
            float dur = (s == "GO!") ? 0.65f : 0.85f;
            while (t < dur)
            {
                t += Time.deltaTime;
                float pop = Mathf.Lerp(1.3f, 1f, Mathf.Clamp01(t / 0.25f));
                countdownText.transform.localScale = origScale * pop;
                yield return null;
            }
        }

        countdownText.text = "";
        countdownText.transform.localScale = origScale;
        countdownText.gameObject.SetActive(false);

        if (origParent != null)
        {
            countdownText.transform.SetParent(origParent, worldPositionStays: true);
            countdownText.transform.SetSiblingIndex(origSibling);
        }
    }

    void SetLataGlow(Transform lata, bool enable)
    {
        if (!enable)
        {
            for (int i = 0; i < lataMaterials.Count; i++)
            {
                if (lataMaterials[i] != null && lataMaterials[i].HasProperty("_EmissionColor"))
                    lataMaterials[i].SetColor("_EmissionColor", lataOriginalEmissions[i]);
            }
            lataMaterials.Clear();
            lataOriginalEmissions.Clear();

            if (lataHighlightLight != null)
            {
                Destroy(lataHighlightLight.gameObject);
                lataHighlightLight = null;
            }
            glowingLata = null;
            return;
        }

        if (lata == null) return;

        glowingLata = lata;
        lataMaterials.Clear();
        lataOriginalEmissions.Clear();

        foreach (Renderer r in lata.GetComponentsInChildren<Renderer>())
        {
            foreach (Material mat in r.materials)
            {
                if (mat != null && mat.HasProperty("_EmissionColor"))
                {
                    mat.EnableKeyword("_EMISSION");
                    lataMaterials.Add(mat);
                    lataOriginalEmissions.Add(mat.GetColor("_EmissionColor"));
                }
            }
        }

        GameObject lightObj = new GameObject("LataTutorialGlowLight");
        lightObj.transform.position = lata.position + Vector3.up * 0.45f;
        lataHighlightLight = lightObj.AddComponent<Light>();
        lataHighlightLight.type = LightType.Point;
        lataHighlightLight.color = lataGlowColor;
        lataHighlightLight.range = 3.0f;
        lataHighlightLight.intensity = 1.4f;
    }

    void UpdateLataGlowEffect()
    {
        if (glowingLata == null) return;

        float wave = (Mathf.Sin(Time.unscaledTime * 5f) + 1f) * 0.5f;
        float emissionStrength = Mathf.Lerp(0.25f, 0.85f, wave);

        for (int i = 0; i < lataMaterials.Count; i++)
        {
            if (lataMaterials[i] != null)
                lataMaterials[i].SetColor("_EmissionColor", lataGlowColor * emissionStrength);
        }

        if (lataHighlightLight != null)
            lataHighlightLight.intensity = Mathf.Lerp(0.8f, 2.0f, wave);
    }

    void PositionPanelAtScreenOffset(Vector2 offsetFromCenter)
    {
        if (descriptionPanel == null) return;
        float scale = GetCanvasScale();
        Vector2 center = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
        descriptionPanel.position = center + (offsetFromCenter * scale);
        ClampPanelToScreen();
    }

    void PositionPanelNearUI(RectTransform target, Vector2 offset)
    {
        if (descriptionPanel == null) return;
        if (target == null)
        {
            PositionPanelAtScreenOffset(Vector2.zero);
            return;
        }

        float scale = GetCanvasScale();
        descriptionPanel.position = (Vector2)target.position + (offset * scale);
        ClampPanelToScreen();
    }

    void ClampPanelToScreen()
    {
        if (descriptionPanel == null) return;
        Vector3[] corners = new Vector3[4];
        descriptionPanel.GetWorldCorners(corners);

        float minX = corners[0].x;
        float maxX = corners[2].x;
        float minY = corners[0].y;
        float maxY = corners[2].y;

        Vector3 shift = Vector3.zero;
        if (minX < screenEdgePadding) shift.x += (screenEdgePadding - minX);
        if (maxX > Screen.width - screenEdgePadding) shift.x -= (maxX - (Screen.width - screenEdgePadding));
        if (minY < screenEdgePadding) shift.y += (screenEdgePadding - minY);
        if (maxY > Screen.height - screenEdgePadding) shift.y -= (maxY - (Screen.height - screenEdgePadding));

        descriptionPanel.position += shift;
    }

    float GetCanvasScale()
    {
        Canvas c = descriptionPanel != null ? descriptionPanel.GetComponentInParent<Canvas>() : null;
        return c != null ? c.scaleFactor : 1f;
    }

    void PauseExternalCameraScripts(Camera cam, bool pause)
    {
        if (pause)
        {
            pausedCameraScripts.Clear();
            if (cam == null) return;

            foreach (MonoBehaviour mb in cam.GetComponents<MonoBehaviour>())
            {
                if (mb != null && mb.enabled && mb != this)
                {
                    if (mb.GetType().Name.Contains("UniversalAdditionalCameraData")) continue;
                    mb.enabled = false;
                    pausedCameraScripts.Add(mb);
                }
            }
        }
        else
        {
            foreach (MonoBehaviour mb in pausedCameraScripts)
            {
                if (mb != null) mb.enabled = true;
            }
            pausedCameraScripts.Clear();
        }
    }

    // ====================================================
    // UI HIGHLIGHT + GLOWING YELLOW BORDER & RIPPLE PULSE
    // ====================================================

    void EnsureHighlightBorderObjects(Transform canvasParent)
    {
        if (highlightFrameRoot != null) return;

        Sprite borderSprite = customHighlightBorderSprite != null
            ? customHighlightBorderSprite
            : GetOrCreateHollowBorderSprite();

        GameObject rootObj = new GameObject("TutorialHighlightFrame", typeof(RectTransform));
        highlightFrameRoot = rootObj.GetComponent<RectTransform>();
        highlightFrameRoot.SetParent(canvasParent, false);
        highlightFrameRoot.anchorMin = new Vector2(0.5f, 0.5f);
        highlightFrameRoot.anchorMax = new Vector2(0.5f, 0.5f);
        highlightFrameRoot.pivot = new Vector2(0.5f, 0.5f);

        // 1. Outer Ripple Border (lumalaki palabas at nagfe-fade out)
        GameObject outerObj = new GameObject("OuterRippleBorder", typeof(RectTransform), typeof(Image));
        outerRippleRect = outerObj.GetComponent<RectTransform>();
        outerRippleRect.SetParent(highlightFrameRoot, false);
        outerRippleRect.anchorMin = new Vector2(0.5f, 0.5f);
        outerRippleRect.anchorMax = new Vector2(0.5f, 0.5f);
        outerRippleRect.pivot = new Vector2(0.5f, 0.5f);
        outerRippleRect.anchoredPosition = Vector2.zero;

        outerRippleImage = outerObj.GetComponent<Image>();
        outerRippleImage.sprite = borderSprite;
        outerRippleImage.type = Image.Type.Sliced;
        outerRippleImage.raycastTarget = false;

        // 2. Inner Solid Glowing Border (nakabalot sa UI box)
        GameObject innerObj = new GameObject("InnerGlowBorder", typeof(RectTransform), typeof(Image));
        innerBorderRect = innerObj.GetComponent<RectTransform>();
        innerBorderRect.SetParent(highlightFrameRoot, false);
        innerBorderRect.anchorMin = new Vector2(0.5f, 0.5f);
        innerBorderRect.anchorMax = new Vector2(0.5f, 0.5f);
        innerBorderRect.pivot = new Vector2(0.5f, 0.5f);
        innerBorderRect.anchoredPosition = Vector2.zero;

        innerBorderImage = innerObj.GetComponent<Image>();
        innerBorderImage.sprite = borderSprite;
        innerBorderImage.type = Image.Type.Sliced;
        innerBorderImage.raycastTarget = false;
    }

    Sprite GetOrCreateHollowBorderSprite()
    {
        if (generatedBorderSprite != null) return generatedBorderSprite;

        int size = 64;
        int thickness = 4;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                bool isEdge = x < thickness || x >= size - thickness || y < thickness || y >= size - thickness;
                tex.SetPixel(x, y, isEdge ? Color.white : Color.clear);
            }
        }

        tex.Apply();
        Vector4 borders = new Vector4(thickness + 2, thickness + 2, thickness + 2, thickness + 2);
        generatedBorderSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, borders);
        return generatedBorderSprite;
    }

    void HighlightUI(RectTransform target)
    {
        ClearHighlight();
        if (target == null || darkOverlayPanel == null) return;

        highlightedTarget = target;
        savedParent = target.parent;
        savedSiblingIndex = target.GetSiblingIndex();
        savedLocalScale = target.localScale;

        Transform mainCanvas = darkOverlayPanel.transform.parent;
        target.SetParent(mainCanvas, worldPositionStays: true);
        target.SetSiblingIndex(darkOverlayPanel.transform.GetSiblingIndex() + 1);

        if (target.GetComponent<Graphic>() != null)
        {
            addedGlowOutline = target.gameObject.AddComponent<Outline>();
            addedGlowOutline.effectColor = glowOutlineColor;
            addedGlowOutline.effectDistance = new Vector2(4f, -4f);
        }

        // I-activate at iposisyon ang Glowing Yellow Box + Ripple Border sa ibabaw ng target
        EnsureHighlightBorderObjects(mainCanvas);
        if (highlightFrameRoot != null)
        {
            highlightFrameRoot.gameObject.SetActive(true);
            highlightFrameRoot.SetSiblingIndex(target.GetSiblingIndex() + 1);
        }

        if (descriptionPanel != null)
            descriptionPanel.transform.SetAsLastSibling();

        if (pointerArrow != null)
        {
            pointerArrow.gameObject.SetActive(true);
            pointerArrow.transform.SetAsLastSibling();
        }
    }

    void UpdateHighlightEffects()
    {
        if (highlightedTarget == null) return;

        float wave = (Mathf.Sin(Time.unscaledTime * pulseSpeed) + 1f) * 0.5f;
        highlightedTarget.localScale = savedLocalScale * (1f + (wave * pulseScaleAmount));

        if (addedGlowOutline != null)
        {
            Color c = glowOutlineColor;
            c.a = Mathf.Lerp(0.45f, 1f, wave);
            addedGlowOutline.effectColor = c;
        }

        // I-sync ang yellow border box at outward ripple animation sa sukat ng highlightedTarget
        if (highlightFrameRoot != null && highlightFrameRoot.gameObject.activeSelf)
        {
            Vector3[] corners = new Vector3[4];
            highlightedTarget.GetWorldCorners(corners);
            highlightFrameRoot.position = (corners[0] + corners[2]) * 0.5f;
            highlightFrameRoot.rotation = highlightedTarget.rotation;

            float scaleRatio = 1f;
            if (highlightFrameRoot.parent != null && highlightFrameRoot.parent.lossyScale.x > 0.0001f)
                scaleRatio = highlightedTarget.lossyScale.x / highlightFrameRoot.parent.lossyScale.x;

            Vector2 baseSize = (highlightedTarget.rect.size * scaleRatio) + Vector2.one * (highlightBorderPadding * 2f);
            highlightFrameRoot.sizeDelta = baseSize;

            if (innerBorderRect != null && innerBorderImage != null)
            {
                innerBorderRect.sizeDelta = baseSize;
                Color innerCol = glowOutlineColor;
                innerCol.a = Mathf.Lerp(0.8f, 1f, wave);
                innerBorderImage.color = innerCol;
            }

            if (outerRippleRect != null && outerRippleImage != null)
            {
                float cycle = (Time.unscaledTime * rippleSpeed) % 1f;
                float eased = 1f - Mathf.Pow(1f - cycle, 2f);

                outerRippleRect.sizeDelta = baseSize + Vector2.one * (eased * rippleExpandPixels * 2f);

                Color outerCol = glowOutlineColor;
                outerCol.a = Mathf.Lerp(0.85f, 0f, cycle);
                outerRippleImage.color = outerCol;
            }
        }

        if (pointerArrow != null && pointerArrow.gameObject.activeSelf)
        {
            Vector2 screenCenter = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
            Vector2 toCenter = (screenCenter - (Vector2)highlightedTarget.position).normalized;
            if (toCenter == Vector2.zero) toCenter = Vector2.up;

            pointerArrow.position = (Vector2)highlightedTarget.position + toCenter * (pointerDistance + (wave * 14f));
            if (rotateArrowToTarget) pointerArrow.up = -toCenter;
        }
    }

    void ClearHighlight()
    {
        if (addedGlowOutline != null)
        {
            Destroy(addedGlowOutline);
            addedGlowOutline = null;
        }

        if (highlightFrameRoot != null)
            highlightFrameRoot.gameObject.SetActive(false);

        if (highlightedTarget != null)
        {
            highlightedTarget.localScale = savedLocalScale;
            if (savedParent != null)
            {
                highlightedTarget.SetParent(savedParent, worldPositionStays: true);
                highlightedTarget.SetSiblingIndex(savedSiblingIndex);
            }
        }
        highlightedTarget = null;
        savedParent = null;

        if (pointerArrow != null)
            pointerArrow.gameObject.SetActive(false);
    }

    void ShowDescription(string title, string body, string promptLabel)
    {
        CacheDescriptionPanelDefaults();
        ResetDescriptionPanelAppearance();

        if (descriptionPanel != null)
        {
            descriptionPanel.gameObject.SetActive(true);
            descriptionPanel.transform.SetAsLastSibling();
        }
        if (titleText != null) titleText.text = title;
        if (descriptionText != null) descriptionText.text = body;
        if (promptText != null) promptText.text = promptLabel;
    }

    void SetDarkOverlay(bool active)
    {
        if (darkOverlayPanel == null) return;
        darkOverlayPanel.SetActive(active);
        if (active) darkOverlayPanel.transform.SetAsLastSibling();
        if (descriptionPanel != null && descriptionPanel.gameObject.activeSelf)
            descriptionPanel.transform.SetAsLastSibling();
    }

    void HideTutorialUI()
    {
        ResetDescriptionPanelAppearance();
        if (darkOverlayPanel != null) darkOverlayPanel.SetActive(false);
        if (descriptionPanel != null) descriptionPanel.gameObject.SetActive(false);
        if (pointerArrow != null) pointerArrow.gameObject.SetActive(false);
        if (highlightFrameRoot != null) highlightFrameRoot.gameObject.SetActive(false);
    }

    void PlayContinueSound()
    {
        if (continueSfx == null) return;

        if (sfxSource == null)
        {
            GameObject sfxObj = new GameObject("SoloTutorialContinueSFX");
            sfxSource = sfxObj.AddComponent<AudioSource>();
            sfxSource.playOnAwake = false;
            sfxSource.spatialBlend = 0f;
            createdCustomSfxSource = true;
        }

        sfxSource.PlayOneShot(continueSfx, sfxVolume);
    }

    IEnumerator FlashDescriptionPanelGreen()
    {
        isFlashingPanel = true;
        PlayContinueSound();
        CacheDescriptionPanelDefaults();

        float duration = Mathf.Max(0.05f, greenFlashDuration);
        float elapsed = 0f;

        Color targetGreen = successPanelColor;
        if (panelDefaultsCached)
            targetGreen.a = originalPanelColor.a;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);

            float colorCurve = Mathf.Sin(t * Mathf.PI);
            if (descriptionPanelImage != null)
                descriptionPanelImage.color = Color.Lerp(originalPanelColor, targetGreen, Mathf.Clamp01(colorCurve * 1.35f));

            if (descriptionPanel != null)
            {
                float pop = Mathf.Sin(t * Mathf.PI);
                float scaleMult = Mathf.Lerp(1f, successPopScale, pop);
                descriptionPanel.localScale = originalPanelScale * scaleMult;
            }

            yield return null;
        }

        ResetDescriptionPanelAppearance();
        isFlashingPanel = false;
    }

    IEnumerator WaitForNext()
    {
        nextPressed = false;
        yield return new WaitUntil(() => nextPressed);
        yield return FlashDescriptionPanelGreen();
    }

    IEnumerator MoveCamera(Vector3 fromPos, Quaternion fromRot, Vector3 toPos, Quaternion toRot, float duration)
    {
        overrideCamera = true;
        float t = 0f;
        while (t < duration)
        {
            t += Time.deltaTime;
            float s = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / duration));
            desiredCamPos = Vector3.Lerp(fromPos, toPos, s);
            desiredCamRot = Quaternion.Slerp(fromRot, toRot, s);
            yield return null;
        }
        desiredCamPos = toPos;
        desiredCamRot = toRot;
    }

    Transform FindLevel1Lata()
    {
        if (gameManager == null || gameManager.ActiveLevels == null || gameManager.ActiveLevels.Length == 0) return null;
        if (gameManager.ActiveLevels[0] == null) return null;
        LataDetector lata = gameManager.ActiveLevels[0].GetComponentInChildren<LataDetector>(true);
        return lata != null ? lata.transform : null;
    }
}