using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class UIManagerTirador : MonoBehaviour
{
    public static UIManagerTirador Instance { get; private set; }

    [Header("Menu Views")]
    [SerializeField] private GameObject levelSelectionPanel;
    [SerializeField] private Button[] levelPlayButtons;
    [Tooltip("Color applied to child graphics (like the arrow) on locked level buttons")]
    [SerializeField] private Color lockedChildColor = new Color(1f, 1f, 1f, 0.5f);
    [SerializeField] private GameObject pausePanel;
    [SerializeField] private GameObject failedPanel;

    [Header("In-Game HUD Canvas & Panels")]
    [Tooltip("Drag every gameplay HUD element that should disappear during Level Selection or Menus (Ammo, Crosshair, ForceBar, Angle, etc.)")]
    [SerializeField] private GameObject[] gameplayHUDPanels;

    [Header("Dynamic HUD Elements")]
    [Tooltip("The text that shows the time. Point this at the real Timer_Text child.")]
    [SerializeField] private TextMeshProUGUI timerText;
    [Tooltip("The whole TIMER object (background + text). Shown/hidden as one. If empty, only the text is switched.")]
    [SerializeField] private GameObject timerHolder;
    [Tooltip("The text that shows the targets count. Point this at the real Mission_Tracker child.")]
    [SerializeField] private TextMeshProUGUI missionTrackerText;
    [Tooltip("The whole MISSION TRACKER object (background + text). If empty, only the text is switched.")]
    [SerializeField] private GameObject missionTrackerHolder;

    [Header("Win Screen & Polaroid Presentation")]
    [SerializeField] private GameObject winPanel;
    [SerializeField] private RawImage snapshotRawImage;
    [SerializeField] private Image cameraFlashImage;
    [SerializeField] private RectTransform polaroidContainer;
    [SerializeField] private GameObject nextLevelButton;
    [SerializeField] private float flashSpeed = 5f;
    [SerializeField] private float shrinkSpeed = 4f;

    [Header("Snapshot Render Settings")]
    [SerializeField] private int snapshotWidth = 1024;
    [SerializeField] private int snapshotHeight = 768;

    private Vector3 finalPolaroidScale;
    private Quaternion finalPolaroidRotation;

    private void Awake()
    {
        if (Instance == null) Instance = this;
        else
        {
            Destroy(gameObject);
            return;
        }

        if (polaroidContainer != null)
        {
            finalPolaroidScale = polaroidContainer.localScale;
            finalPolaroidRotation = polaroidContainer.localRotation;
        }

        if (cameraFlashImage != null)
        {
            cameraFlashImage.gameObject.SetActive(false);
        }
    }

    // ==========================================
    // MENU & HUD STATE CONTROLS
    // ==========================================

    public void ShowLevelSelectionMenu(int highestUnlockedLevel)
    {
        if (levelSelectionPanel != null) levelSelectionPanel.SetActive(true);
        if (winPanel != null) winPanel.SetActive(false);
        if (failedPanel != null) failedPanel.SetActive(false);
        if (pausePanel != null) pausePanel.SetActive(false);

        // Hide all gameplay HUDs while browsing levels
        SetGameplayHUDActive(false);

        // Update interactable state on level selection buttons
        if (levelPlayButtons != null)
        {
            for (int i = 0; i < levelPlayButtons.Length; i++)
            {
                if (levelPlayButtons[i] != null)
                {
                    bool unlocked = (i <= highestUnlockedLevel);
                    levelPlayButtons[i].interactable = unlocked;
                    TintButtonChildren(levelPlayButtons[i], unlocked);
                }
            }
        }
    }

    /// <summary>
    /// A Button only tints its own Target Graphic. This dims every other child Image
    /// (e.g. the arrow icon) so it matches the locked/unlocked state.
    /// </summary>
    private void TintButtonChildren(Button button, bool unlocked)
    {
        Graphic targetGraphic = button.targetGraphic;
        Color tint = unlocked ? Color.white : lockedChildColor;

        Graphic[] graphics = button.GetComponentsInChildren<Graphic>(true);
        for (int i = 0; i < graphics.Length; i++)
        {
            // Skip the button's own background; the Button handles that one.
            if (graphics[i] == targetGraphic) continue;
            graphics[i].color = tint;
        }
    }

    public void OnLevelStarted()
    {
        if (levelSelectionPanel != null) levelSelectionPanel.SetActive(false);
        if (winPanel != null) winPanel.SetActive(false);
        if (failedPanel != null) failedPanel.SetActive(false);
        if (pausePanel != null) pausePanel.SetActive(false);
        if (cameraFlashImage != null) cameraFlashImage.gameObject.SetActive(false);

        // Turn on in-game crosshair, ammo bar, timers, angle tracker
        SetGameplayHUDActive(true);
    }

    public void SetGameplayHUDActive(bool active)
    {
        if (gameplayHUDPanels == null) return;

        for (int i = 0; i < gameplayHUDPanels.Length; i++)
        {
            if (gameplayHUDPanels[i] != null)
            {
                gameplayHUDPanels[i].SetActive(active);
            }
        }
    }

    [Header("Layers")]
    [Tooltip("Layer order of the pause menu. It sits above the tutorial dark layer and its text, so it is always on top. Keep it higher than the Tutorial Manager's orders (400 to 500). Default 600.")]
    [SerializeField] private int pausePanelOrder = 600;

    public void SetPauseMenuActive(bool active)
    {
        if (pausePanel == null) return;
        if (active) LiftAboveEverything(pausePanel, pausePanelOrder);
        pausePanel.SetActive(active);
    }

    // Gives a panel its own layer on top of the other UI (buttons keep working because it also gets a raycaster)
    public static void LiftAboveEverything(GameObject panel, int order)
    {
        if (panel == null) return;
        Canvas c = panel.GetComponent<Canvas>();
        if (c == null) c = panel.AddComponent<Canvas>();
        c.overrideSorting = true;
        c.sortingOrder = order;
        if (panel.GetComponent<GraphicRaycaster>() == null) panel.AddComponent<GraphicRaycaster>();
    }

    public GameObject PausePanelObject => pausePanel;

    public bool IsPauseMenuActive()
    {
        return pausePanel != null && pausePanel.activeSelf;
    }

    public bool IsLevelSelectActive()
    {
        return levelSelectionPanel != null && levelSelectionPanel.activeSelf;
    }

    public void ShowFailedPanel()
    {
        SetGameplayHUDActive(false);
        if (failedPanel != null) failedPanel.SetActive(true);
    }

    // ==========================================
    // TEXT & STATS BINDINGS
    // ==========================================

    public void UpdateScoreDisplay(int currentScore, int targetsNeeded)
    {
        if (missionTrackerText != null)
        {
            missionTrackerText.text = $"Targets: {currentScore} / {targetsNeeded}";
        }
    }

    public void UpdateTimerDisplay(float secondsRemaining, bool visible)
    {
        // Switch the whole holder (background + text), not just the text.
        GameObject target = timerHolder != null ? timerHolder : (timerText != null ? timerText.gameObject : null);
        if (target == null) return;

        if (target.activeSelf != visible) target.SetActive(visible);
        if (visible && timerText != null)
        {
            timerText.text = Mathf.CeilToInt(secondsRemaining).ToString("00") + "s";
        }
    }

    /// <summary>Shows or hides the whole mission tracker (background + text).</summary>
    public void SetMissionTrackerVisible(bool visible)
    {
        GameObject target = missionTrackerHolder != null ? missionTrackerHolder : (missionTrackerText != null ? missionTrackerText.gameObject : null);
        if (target != null && target.activeSelf != visible) target.SetActive(visible);
    }

    // ==========================================
    // WIN SEQUENCE ANIMATION & SNAPSHOT
    // ==========================================

    public void TriggerWinSequence(Camera gameCam)
    {
        SetGameplayHUDActive(false);
        StartCoroutine(CaptureAndAnimateWin(gameCam));
    }

    private IEnumerator CaptureAndAnimateWin(Camera gameCam)
    {
        yield return new WaitForSeconds(0.4f);

        // Hide dynamic billboards from snapshot
        Billboard[] billboards = FindObjectsOfType<Billboard>();
        foreach (Billboard b in billboards)
        {
            if (b.canvasToHideOnWin != null) b.canvasToHideOnWin.SetActive(false);
        }

        // Render camera snapshot to texture
        if (gameCam != null)
        {
            RenderTexture rt = new RenderTexture(snapshotWidth, snapshotHeight, 24);
            gameCam.targetTexture = rt;
            gameCam.Render();

            RenderTexture.active = rt;
            Texture2D snapshot = new Texture2D(snapshotWidth, snapshotHeight, TextureFormat.RGB24, false);
            snapshot.ReadPixels(new Rect(0, 0, snapshotWidth, snapshotHeight), 0, 0);
            snapshot.Apply();

            if (snapshotRawImage != null)
            {
                snapshotRawImage.texture = snapshot;
            }

            gameCam.targetTexture = null;
            RenderTexture.active = null;
            Destroy(rt);
        }

        yield return new WaitForSeconds(1.6f);

        Time.timeScale = 0f;

        // Camera flash & polaroid presentation
        if (cameraFlashImage != null)
        {
            cameraFlashImage.gameObject.SetActive(true);
            Color flashColor = cameraFlashImage.color;
            flashColor.a = 0f;
            cameraFlashImage.color = flashColor;

            while (cameraFlashImage.color.a < 1f)
            {
                flashColor.a += Time.unscaledDeltaTime * (flashSpeed * 2f);
                cameraFlashImage.color = flashColor;
                yield return null;
            }

            if (polaroidContainer != null)
            {
                polaroidContainer.localScale = finalPolaroidScale * 4f;
                polaroidContainer.localRotation = Quaternion.Euler(0, 0, 0);
            }
            if (nextLevelButton != null) nextLevelButton.SetActive(false);

            if (winPanel != null) winPanel.SetActive(true);
            yield return new WaitForSecondsRealtime(0.05f);

            float animProgress = 0f;
            while (animProgress < 1f)
            {
                animProgress += Time.unscaledDeltaTime * shrinkSpeed;
                float easeProgress = Mathf.SmoothStep(0f, 1f, animProgress);

                if (cameraFlashImage.color.a > 0f)
                {
                    flashColor.a = Mathf.Lerp(1f, 0f, easeProgress);
                    cameraFlashImage.color = flashColor;
                }

                if (polaroidContainer != null)
                {
                    polaroidContainer.localScale = Vector3.Lerp(finalPolaroidScale * 4f, finalPolaroidScale, easeProgress);
                    polaroidContainer.localRotation = Quaternion.Lerp(Quaternion.identity, finalPolaroidRotation, easeProgress);
                }

                yield return null;
            }

            cameraFlashImage.gameObject.SetActive(false);
            if (nextLevelButton != null) nextLevelButton.SetActive(true);
        }
        else
        {
            if (winPanel != null) winPanel.SetActive(true);
        }
    }
}