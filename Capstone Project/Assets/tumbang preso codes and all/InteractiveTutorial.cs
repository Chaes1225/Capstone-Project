using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;
using System.Collections;
using System.Collections.Generic;

public class InteractiveTutorial : MonoBehaviour
{
    [Header("Connections")]
    public GameManager gameManager;
    public GameObject tutorialPanel;
    public PlayerThrow playerThrowScript;
    public TextMeshProUGUI countdownText;

    [Header("Panel Canvas Group")]
    public CanvasGroup tutorialPanelCanvasGroup;

    [Header("Tutorial Steps (UI Objects)")]
    public GameObject[] tutorialSteps;

    [Header("Key Press Settings")]
    [Tooltip("Kung naka-check, kailangang mapindot pareho ang A at D (at W at S) bago lumipat. Kahit isa lang kung naka-uncheck.")]
    public bool requireBothPairKeys = true;

    [Tooltip("Kung naka-check, lalabas din ang controls tutorial (A/D, Space, W/S, Enter) bago mag-Pamano sa 2-Player mode.")]
    public bool playInTwoPlayerMode = true;

    [Tooltip("Naka-check by default para sa Solo Mode: pagkatapos ng Enter + green flash, mag-zoom agad sa lata ang SoloInGameTutorial.")]
    public bool skipEarlyCountdownForCameraZoom = true;

    [Header("Step Complete Green Flash Effect")]
    [Tooltip("Optional: I-drag dito ang Image ng TutorialPanel. Kusang kukunin sa TutorialPanel kung blangko.")]
    public Image tutorialPanelImage;
    public Color successPanelColor = new Color(0.3f, 0.95f, 0.45f, 1f);
    public float greenFlashDuration = 0.4f;
    public float successPopScale = 1.05f;

    [Header("Button / Key Breathing Effect")]
    [Tooltip("I-drag dito ang mga UI Image/Object ng keys (hal. [A], [D], [W], [S], [SPACE], [ENTER]) para mag-breathing effect.")]
    public GameObject[] breathingKeyIcons;
    public float breathingSpeed = 3.5f;
    public float breathingScaleAmount = 0.14f;
    [Range(0f, 0.5f)]
    public float breathingBrightnessPulse = 0.2f;

    private int currentStep = 0;
    private bool tutorialComplete = false;
    private bool isCountingDown = false;
    private bool isTransitioningStep = false;
    private bool hasStartedTutorial = false;
    private bool startedInTwoPlayer = false;

    // Single-press trackers
    private bool pressedA = false;
    private bool pressedD = false;
    private bool pressedW = false;
    private bool pressedS = false;

    // Panel color & scale cache para sa green flash
    private Color originalPanelColor = Color.white;
    private Vector3 originalPanelScale = Vector3.one;
    private bool panelDefaultsCached = false;

    // Breathing effect cache
    private Dictionary<Transform, Vector3> originalScales = new Dictionary<Transform, Vector3>();
    private Dictionary<Graphic, Color> originalColors = new Dictionary<Graphic, Color>();

    void Awake()
    {
        if (tutorialPanel == null)
        {
            if (tutorialSteps != null && tutorialSteps.Length > 0 && tutorialSteps[0] != null && tutorialSteps[0].transform.parent != null)
                tutorialPanel = tutorialSteps[0].transform.parent.gameObject;
            else
                tutorialPanel = this.gameObject;
        }

        // Siguraduhing may CanvasGroup para maitago ang visuals nang hindi pinapatay ang Update()
        if (tutorialPanel != null && tutorialPanelCanvasGroup == null)
        {
            tutorialPanelCanvasGroup = tutorialPanel.GetComponent<CanvasGroup>();
            if (tutorialPanelCanvasGroup == null)
                tutorialPanelCanvasGroup = tutorialPanel.AddComponent<CanvasGroup>();
        }

        CacheBreathingDefaults();
        CachePanelDefaults();
    }

    void Start()
    {
        CachePanelDefaults();
        ResetPanelVisualAppearance();

        if (countdownText != null)
        {
            countdownText.gameObject.SetActive(false);
        }

        HideAllStepObjects();
        ResetKeyFlags();

        // Itago muna via CanvasGroup (alpha = 0) habang nakabukas pa ang ModeSelect / LevelSelect / 2P Banner
        // IMPORTANTE: Huwag mag-SetActive(false) dito para hindi mamatay ang Update() ng script na ito!
        if (ModeSelectUI.IsOpen || LevelSelectUI.IsOpen || IsTwoPlayerBannerOpen())
        {
            SetPanelVisualsVisible(false);
        }
        else
        {
            SetPanelVisualsVisible(true);
        }
    }

    void OnDisable()
    {
        isTransitioningStep = false;
        ResetBreathingDefaults();
        ResetPanelVisualAppearance();
    }

    bool IsTwoPlayerBannerOpen()
    {
        if (!TwoPlayerManager.Active || TwoPlayerManager.Instance == null) return false;

        TwoPlayerManager tpm = TwoPlayerManager.Instance;
        return (tpm.turnBanner != null && tpm.turnBanner.activeInHierarchy) ||
               (tpm.pamanoResultPanel != null && tpm.pamanoResultPanel.activeInHierarchy) ||
               (tpm.winPanel != null && tpm.winPanel.activeInHierarchy);
    }

    void HideAllStepObjects()
    {
        if (tutorialSteps == null) return;
        for (int i = 0; i < tutorialSteps.Length; i++)
        {
            if (tutorialSteps[i] != null && tutorialSteps[i].activeSelf)
                tutorialSteps[i].SetActive(false);
        }
    }

    void CachePanelDefaults()
    {
        if (panelDefaultsCached) return;

        if (tutorialPanel != null)
        {
            if (tutorialPanelImage == null)
                tutorialPanelImage = tutorialPanel.GetComponent<Image>();

            originalPanelScale = tutorialPanel.transform.localScale;
            if (originalPanelScale.sqrMagnitude < 0.001f)
                originalPanelScale = Vector3.one;
        }

        if (tutorialPanelImage != null)
        {
            originalPanelColor = tutorialPanelImage.color;
            panelDefaultsCached = true;
        }
    }

    void ResetPanelVisualAppearance()
    {
        if (tutorialPanelImage != null && panelDefaultsCached)
            tutorialPanelImage.color = originalPanelColor;

        if (tutorialPanel != null && panelDefaultsCached)
            tutorialPanel.transform.localScale = originalPanelScale;
    }

    void Update()
    {
        // Kung lumipat ng mode (hal. nag-Multiplayer tapos bumalik sa Solo), i-reset para gumana sa pareho
        if (hasStartedTutorial && TwoPlayerManager.Active != startedInTwoPlayer)
        {
            hasStartedTutorial = false;
            tutorialComplete = false;
            currentStep = 0;
            isCountingDown = false;
            isTransitioningStep = false;
            ResetKeyFlags();
            HideAllStepObjects();
        }

        // Kung tapos na talaga ang tutorial, saka lang pwedeng patayin ang panel
        if (tutorialComplete)
        {
            ResetBreathingDefaults();
            ResetPanelVisualAppearance();
            if (tutorialPanel != null && tutorialPanel.activeSelf)
                tutorialPanel.SetActive(false);
            return;
        }

        bool allowedInCurrentMode = TwoPlayerManager.Active
            ? playInTwoPlayerMode
            : (gameManager != null && gameManager.currentLevelIndex == 0);

        // ==========================================
        // HABANG NASA MENU / IBANG LEVEL / 2P BANNER:
        // Itago lang ang visuals (alpha = 0), HUWAG SetActive(false)
        // para tuloy-tuloy pa rin ang Update()!
        // ==========================================

        if (gameManager == null ||
            !allowedInCurrentMode ||
            ModeSelectUI.IsOpen ||
            LevelSelectUI.IsOpen ||
            IsTwoPlayerBannerOpen())
        {
            isTransitioningStep = false;
            isCountingDown = false;
            ResetBreathingDefaults();
            ResetPanelVisualAppearance();
            HideAllStepObjects();
            SetPanelVisualsVisible(false);
            return;
        }

        // ==========================================
        // COUNTDOWN O GREEN FLASH TRANSITION
        // ==========================================

        if (isCountingDown || isTransitioningStep)
        {
            LockAllControls();
            return;
        }

        // ==========================================
        // STEP 4 - HANDOFF SA SOLO IN-GAME TUTORIAL
        // ==========================================

        if (currentStep == 4)
        {
            if (tutorialPanel != null && tutorialPanel.activeSelf)
            {
                tutorialPanel.SetActive(false);
            }

            UnlockAllControls();

            if (Input.GetKeyUp(KeyCode.Space))
            {
                tutorialComplete = true;
            }

            return;
        }

        // ==========================================
        // IPAKITA ANG TUTORIAL PANEL AT CURRENT STEP
        // ==========================================

        hasStartedTutorial = true;
        startedInTwoPlayer = TwoPlayerManager.Active;

        if (tutorialPanel != null)
        {
            if (!tutorialPanel.activeSelf)
                tutorialPanel.SetActive(true);

            tutorialPanel.transform.SetAsLastSibling();
            SetPanelVisualsVisible(true);
        }

        if (tutorialSteps != null &&
            currentStep < tutorialSteps.Length &&
            tutorialSteps[currentStep] != null &&
            !tutorialSteps[currentStep].activeSelf)
        {
            tutorialSteps[currentStep].SetActive(true);
        }

        UpdateBreathingEffect();
        LockAllControls();

        // ==========================================
        // TUTORIAL STEPS (1 PRESS LANG + GREEN FLASH)
        // ==========================================

        switch (currentStep)
        {
            case 0:
                if (playerThrowScript != null)
                {
                    playerThrowScript.allowA = true;
                    playerThrowScript.allowD = true;
                }

                if (Input.GetKeyDown(KeyCode.A)) pressedA = true;
                if (Input.GetKeyDown(KeyCode.D)) pressedD = true;

                bool aimDone = requireBothPairKeys ? (pressedA && pressedD) : (pressedA || pressedD);
                if (aimDone)
                {
                    StartCoroutine(CompleteStepWithGreenFlash(false));
                }
                break;

            case 1:
                if (playerThrowScript != null)
                {
                    playerThrowScript.allowA = true;
                    playerThrowScript.allowD = true;
                    playerThrowScript.allowCharge = true;
                }

                if (Input.GetKeyDown(KeyCode.Space))
                {
                    ClearUISelection();
                    StartCoroutine(CompleteStepWithGreenFlash(false));
                }
                break;

            case 2:
                if (playerThrowScript != null)
                {
                    playerThrowScript.allowA = true;
                    playerThrowScript.allowD = true;
                    playerThrowScript.allowW = true;
                    playerThrowScript.allowS = true;
                    playerThrowScript.allowCharge = true;
                }

                if (Input.GetKeyDown(KeyCode.W)) pressedW = true;
                if (Input.GetKeyDown(KeyCode.S)) pressedS = true;

                bool angleDone = requireBothPairKeys ? (pressedW && pressedS) : (pressedW || pressedS);
                if (angleDone)
                {
                    StartCoroutine(CompleteStepWithGreenFlash(false));
                }
                break;

            case 3:
                if (playerThrowScript != null)
                {
                    playerThrowScript.allowA = true;
                    playerThrowScript.allowD = true;
                    playerThrowScript.allowW = true;
                    playerThrowScript.allowS = true;
                    playerThrowScript.allowCharge = true;
                }

                if (Input.GetKeyDown(KeyCode.Return) ||
                    Input.GetKeyDown(KeyCode.KeypadEnter))
                {
                    ClearUISelection();
                    StartCoroutine(CompleteStepWithGreenFlash(!skipEarlyCountdownForCameraZoom));
                }
                break;
        }
    }

    // ==========================================
    // GREEN FLASH ROUTINE PAGKATAPOS NG STEP
    // ==========================================

    IEnumerator CompleteStepWithGreenFlash(bool startCountdownAfter)
    {
        isTransitioningStep = true;
        CachePanelDefaults();
        ResetBreathingDefaults();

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
            if (tutorialPanelImage != null)
                tutorialPanelImage.color = Color.Lerp(originalPanelColor, targetGreen, Mathf.Clamp01(colorCurve * 1.35f));

            if (tutorialPanel != null)
            {
                float pop = Mathf.Sin(t * Mathf.PI);
                float scaleMult = Mathf.Lerp(1f, successPopScale, pop);
                tutorialPanel.transform.localScale = originalPanelScale * scaleMult;
            }

            yield return null;
        }

        ResetPanelVisualAppearance();
        isTransitioningStep = false;

        // Sa 2-Player mode: tapos na ang controls tutorial pagkatapos ng Enter -> diretso laro na sa Pamano
        if (currentStep == 3 && TwoPlayerManager.Active)
        {
            HideAllStepObjects();
            tutorialComplete = true;
            ResetKeyFlags();

            if (tutorialPanel != null)
                tutorialPanel.SetActive(false);

            if (playerThrowScript != null)
            {
                playerThrowScript.ForceResetAim();
                playerThrowScript.ResetAimRotation();
                playerThrowScript.inputLocked = false;
            }

            UnlockAllControls();
            yield break;
        }

        if (startCountdownAfter)
        {
            StartCoroutine(StartCountdownRoutine());
        }
        else
        {
            NextStep();
        }
    }

    // ==========================================
    // BREATHING EFFECT NG MGA KEY ICONS
    // ==========================================

    void CacheBreathingDefaults()
    {
        if (breathingKeyIcons == null) return;

        for (int i = 0; i < breathingKeyIcons.Length; i++)
        {
            GameObject icon = breathingKeyIcons[i];
            if (icon == null) continue;

            Transform t = icon.transform;
            if (!originalScales.ContainsKey(t))
                originalScales[t] = t.localScale;

            Graphic g = icon.GetComponent<Graphic>();
            if (g != null && !originalColors.ContainsKey(g))
                originalColors[g] = g.color;
        }
    }

    void UpdateBreathingEffect()
    {
        if (breathingKeyIcons == null || breathingKeyIcons.Length == 0) return;

        float wave = (Mathf.Sin(Time.unscaledTime * breathingSpeed) + 1f) * 0.5f;
        float scaleMultiplier = 1f + (wave * breathingScaleAmount);

        for (int i = 0; i < breathingKeyIcons.Length; i++)
        {
            GameObject icon = breathingKeyIcons[i];
            if (icon == null || !icon.activeInHierarchy) continue;

            Transform t = icon.transform;
            if (!originalScales.ContainsKey(t))
                originalScales[t] = t.localScale;

            t.localScale = originalScales[t] * scaleMultiplier;

            Graphic g = icon.GetComponent<Graphic>();
            if (g != null)
            {
                if (!originalColors.ContainsKey(g))
                    originalColors[g] = g.color;

                Color baseCol = originalColors[g];
                Color pulsed = Color.Lerp(baseCol, Color.white, wave * breathingBrightnessPulse);
                pulsed.a = baseCol.a;
                g.color = pulsed;
            }
        }
    }

    void ResetBreathingDefaults()
    {
        foreach (var kvp in originalScales)
        {
            if (kvp.Key != null)
                kvp.Key.localScale = kvp.Value;
        }

        foreach (var kvp in originalColors)
        {
            if (kvp.Key != null)
                kvp.Key.color = kvp.Value;
        }
    }

    // ==========================================
    // FALLBACK COUNTDOWN ROUTINE
    // ==========================================

    IEnumerator StartCountdownRoutine()
    {
        isCountingDown = true;
        ResetBreathingDefaults();
        ResetPanelVisualAppearance();
        HideAllStepObjects();
        SetPanelVisualsVisible(false);

        if (countdownText != null)
        {
            countdownText.gameObject.SetActive(true);

            countdownText.text = "3";
            yield return new WaitForSecondsRealtime(1f);

            countdownText.text = "2";
            yield return new WaitForSecondsRealtime(1f);

            countdownText.text = "1";
            yield return new WaitForSecondsRealtime(1f);

            countdownText.text = "GO!";
            yield return new WaitForSecondsRealtime(1f);

            countdownText.gameObject.SetActive(false);
        }
        else
        {
            yield return new WaitForSecondsRealtime(4f);
        }

        currentStep = 4;
        ResetKeyFlags();
        isCountingDown = false;

        SetPanelVisualsVisible(true);
        UnlockAllControls();
    }

    // ==========================================
    // HELPERS
    // ==========================================

    void SetPanelVisualsVisible(bool visible)
    {
        if (tutorialPanelCanvasGroup != null)
        {
            tutorialPanelCanvasGroup.alpha = visible ? 1f : 0f;
            tutorialPanelCanvasGroup.interactable = visible;
            tutorialPanelCanvasGroup.blocksRaycasts = visible;
        }
    }

    void ResetKeyFlags()
    {
        pressedA = false;
        pressedD = false;
        pressedW = false;
        pressedS = false;
    }

    void ClearUISelection()
    {
        if (EventSystem.current != null)
        {
            EventSystem.current.SetSelectedGameObject(null);
        }
    }

    void NextStep()
    {
        ResetBreathingDefaults();
        ResetKeyFlags();

        if (tutorialSteps != null &&
            currentStep < tutorialSteps.Length &&
            tutorialSteps[currentStep] != null)
        {
            tutorialSteps[currentStep].SetActive(false);
        }

        currentStep++;

        if (currentStep == 4)
        {
            if (tutorialPanel != null)
            {
                tutorialPanel.SetActive(false);
            }

            UnlockAllControls();
            return;
        }

        if (tutorialSteps == null ||
            currentStep >= 5 ||
            currentStep >= tutorialSteps.Length)
        {
            tutorialComplete = true;
            UnlockAllControls();

            if (tutorialPanel != null)
            {
                tutorialPanel.SetActive(false);
            }
        }
    }

    // ==========================================
    // LOCK / UNLOCK CONTROLS
    // ==========================================

    void LockAllControls()
    {
        if (playerThrowScript != null)
        {
            playerThrowScript.allowA = false;
            playerThrowScript.allowD = false;
            playerThrowScript.allowW = false;
            playerThrowScript.allowS = false;
            playerThrowScript.allowCharge = false;
            playerThrowScript.allowThrow = false;
        }
    }

    void UnlockAllControls()
    {
        if (playerThrowScript != null)
        {
            playerThrowScript.allowA = true;
            playerThrowScript.allowD = true;
            playerThrowScript.allowW = true;
            playerThrowScript.allowS = true;
            playerThrowScript.allowCharge = true;
            playerThrowScript.allowThrow = true;
        }
    }
}