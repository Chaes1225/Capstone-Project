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

    [Header("Panel Positioning (Mas negative X = mas pakaliwa)")]
    public Vector2 lataPanelOffsetFromCenter = new Vector2(-250f, 155f);
    public Vector2 windPanelOffset = new Vector2(-460f, 115f);
    public Vector2 questPanelOffset = new Vector2(-470f, -35f);
    public Vector2 inventoryPanelOffset = new Vector2(-490f, 0f);
    public float screenEdgePadding = 24f;

    [Header("Selected UI Highlight Effects")]
    public RectTransform pointerArrow;
    public float pointerDistance = 90f;
    public bool rotateArrowToTarget = true;
    public Color glowOutlineColor = new Color(1f, 0.85f, 0.1f, 1f);
    public float pulseScaleAmount = 0.08f;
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
    private bool hasFinished = false;
    private bool nextPressed = false;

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

    // Highlighted UI state
    private RectTransform highlightedTarget;
    private Transform savedParent;
    private int savedSiblingIndex;
    private Vector3 savedLocalScale;
    private Outline addedGlowOutline;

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

        HideTutorialUI();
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

            if (!isCountingDown)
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

    // AYOS: Direktang tinatawag ang PlayerThrow.ForceResetAim() para
    // mawala ang trajectory line at ma-reset ang charging state.
    void ResetPlayerTrajectoryAndCharge()
    {
        if (player == null) return;

        player.ForceResetAim();
        EnsureCameraActive(mainCamera != null ? mainCamera : Camera.main);
    }

    // Ibalik ang lahat ng kontrol ng player pagkatapos ng tutorial
    // (isinara ang mga ito ng lumang tutorial na pinatigil natin sa gitna)
    void UnlockPlayerControls()
    {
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
        player.inputLocked = true;

        Camera cam = mainCamera != null ? mainCamera : Camera.main;
        EnsureCameraActive(cam);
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
            if (dirToPlayer.sqrMagnitude < 0.01f) dirToPlayer = -player.transform.forward;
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
            cam.transform.SetParent(savedCamParent, worldPositionStays: true);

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

        // Linisin ang trajectory/charge bago i-unlock ang controls
        ResetPlayerTrajectoryAndCharge();

        isCountingDown = false;
        UnlockPlayerControls();
        ResetPlayerTrajectoryAndCharge();   // AYOS: linisin ulit pagkatapos mismo ng unlock
        isRunning = false;
        hasFinished = true;

        // Susunod na frame: siguraduhing malinis pa rin
        yield return null;
        ResetPlayerTrajectoryAndCharge();

        // Ibalik ulit, kung sakaling may lumang script na nagsara ulit ng kontrol
        UnlockPlayerControls();

        Debug.Log("[Tutorial] Tapos na. allowCharge=" + player.allowCharge +
                  ", allowThrow=" + player.allowThrow +
                  ", inputLocked=" + player.inputLocked +
                  ", QuestUI.IsOpen=" + QuestUI.IsOpen +
                  ", LevelSelectUI.IsOpen=" + LevelSelectUI.IsOpen +
                  ", ModeSelectUI.IsOpen=" + ModeSelectUI.IsOpen);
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
            addedGlowOutline.effectDistance = new Vector2(5f, -5f);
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
        if (darkOverlayPanel != null) darkOverlayPanel.SetActive(false);
        if (descriptionPanel != null) descriptionPanel.gameObject.SetActive(false);
        if (pointerArrow != null) pointerArrow.gameObject.SetActive(false);
    }

    IEnumerator WaitForNext()
    {
        nextPressed = false;
        yield return new WaitUntil(() => nextPressed);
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
        if (gameManager.ActiveLevels == null || gameManager.ActiveLevels.Length == 0) return null;
        LataDetector lata = gameManager.ActiveLevels[0].GetComponentInChildren<LataDetector>();
        return lata != null ? lata.transform : null;
    }
}