using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
#if UNITY_EDITOR
using UnityEditor;
#endif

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

    [Header("Level Select Star Ratings (built at runtime under each button)")]
    [Tooltip("OFF: no stars are added to the level buttons.")]
    [SerializeField] private bool showStarRatings = true;
    [Tooltip("Show empty stars on LOCKED level buttons too (a preview of what to earn).")]
    [SerializeField] private bool showStarsOnLockedLevels = true;
    [Tooltip("ON: stars are PaperUIKit images (CheckboxStarFill / CheckBoxStar). OFF: text glyphs (★).")]
    [SerializeField] private bool useImageStars = true;
    [Tooltip("The filled star icon, shown for earned stars. Empty: auto-assigned from PaperUIKit (Assets/PaperUIKit/PNGs/Buttons/CheckboxStarFill.png). Drag any other sprite in to change it.")]
    [SerializeField] private Sprite starFilledSprite;
    [Tooltip("The empty star icon, shown for stars not yet earned. Empty: auto-assigned from PaperUIKit (Assets/PaperUIKit/PNGs/Buttons/CheckBoxStar.png).")]
    [SerializeField] private Sprite starEmptySprite;
    [Tooltip("Size of each star icon, in pixels.")]
    [SerializeField] private Vector2 starIconSize = new Vector2(48f, 48f);
    [Tooltip("Gap between star icons, in pixels.")]
    [SerializeField] private float starSpacing = 8f;
    [Tooltip("How many stars each level can earn.")]
    [SerializeField] private int starCount = 3;
    [Tooltip("Glyph used for a star when Image Stars is OFF: any character (★, ☆, ● ...).")]
    [SerializeField] private string starSymbol = "\u2605";
    [Tooltip("Font size of the text stars (Image Stars OFF only).")]
    [SerializeField] private float starFontSize = 30f;
    [Tooltip("Width of the text star label box (Image Stars OFF only).")]
    [SerializeField] private float starRowWidth = 240f;
    [Tooltip("Star row position relative to the BOTTOM-LEFT corner of its button (x = right, y = up). Tune live in Play mode or drag the green dot in the Scene view.")]
    [SerializeField] private Vector2 starOffset = new Vector2(0f, -46f);
    [Tooltip("Tint of an earned star (Image mode) / color of earned text stars.")]
    [SerializeField] private Color starEarnedColor = new Color(1f, 0.85f, 0.2f, 1f);
    [Tooltip("Tint of a star not yet earned (Image mode) / color of unearned text stars.")]
    [SerializeField] private Color starEmptyColor = new Color(1f, 1f, 1f, 0.35f);
    [Tooltip("2nd star: the level's BEST accuracy (0..1) must reach this (0.75 = 75%).")]
    [Range(0f, 1f)][SerializeField] private float star2Accuracy = 0.75f;
    [Tooltip("3rd star: the level's BEST accuracy (0..1) must reach this (0.9 = 90%).")]
    [Range(0f, 1f)][SerializeField] private float star3Accuracy = 0.9f;

    /// <summary>One star row container per level button, built lazily on first use.</summary>
    private RectTransform[] starRows;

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

#if UNITY_EDITOR
        // Auto-fill the star icons from PaperUIKit the first time the game runs
        // (the user can swap them any time in the Inspector).
        AutoAssignStarSprites();
#endif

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

#if UNITY_EDITOR
    // Also runs in EDIT MODE whenever this component is touched in the Inspector,
    // so the star icons are visible without ever pressing Play.
    private void OnValidate()
    {
        AutoAssignStarSprites();
    }

    private void AutoAssignStarSprites()
    {
        bool changed = false;
        if (starFilledSprite == null)
        {
            starFilledSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/PaperUIKit/PNGs/Buttons/CheckboxStarFill.png");
            changed = starFilledSprite != null;
        }
        if (starEmptySprite == null)
        {
            starEmptySprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/PaperUIKit/PNGs/Buttons/CheckBoxStar.png");
            changed = changed || starEmptySprite != null;
        }
        if (changed) EditorUtility.SetDirty(this);   // so the assignment is saved with the scene
    }
#endif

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

        RefreshStarRatings(highestUnlockedLevel);   // show what each level has earned (Step 4 records)
    }

    // ==========================================
    // LEVEL SELECT STAR RATINGS (Step 5)
    // ==========================================

    /// <summary>(Re)builds the star row under every level button from the saved records (TiradorRecords).
    /// Runs each time the level select opens, so a fresh win updates the stars immediately.</summary>
    private void RefreshStarRatings(int highestUnlockedLevel)
    {
        if (!showStarRatings || levelPlayButtons == null) return;

        if (starRows == null || starRows.Length != levelPlayButtons.Length)
            starRows = new RectTransform[levelPlayButtons.Length];

        for (int i = 0; i < levelPlayButtons.Length; i++)
        {
            Button button = levelPlayButtons[i];
            if (button == null) continue;

            if (starRows[i] == null)
                starRows[i] = BuildStarRow(button);

            RectTransform row = starRows[i];
            if (row == null) continue;

            // Re-apply the Inspector settings each time, so edits during Play show on the next open
            row.anchoredPosition = starOffset;
            row.sizeDelta = StarRowSize();

            bool unlocked = i <= highestUnlockedLevel;
            bool visible = unlocked || showStarsOnLockedLevels;
            row.gameObject.SetActive(visible);
            if (!visible) continue;

            int earned = StarsEarned(i);
            if (UseStarImages()) SyncImageStars(row, earned);
            else SyncTextStar(row, earned);
        }
    }

    /// <summary>Image stars when ON and at least one sprite is assigned; otherwise text glyphs (★).</summary>
    private bool UseStarImages()
    {
        return useImageStars && (starFilledSprite != null || starEmptySprite != null);
    }

    /// <summary>Size of the star row - shared by the runtime build and the Scene view gizmo.</summary>
    private Vector2 StarRowSize()
    {
        if (UseStarImages())
            return new Vector2(starCount * starIconSize.x + Mathf.Max(0, starCount - 1) * starSpacing, starIconSize.y);
        return new Vector2(starRowWidth, starFontSize * 1.5f);
    }

    /// <summary>Star rule: 1 = level beaten, 2 = best accuracy reaches star2Accuracy, 3 = star3Accuracy.</summary>
    private int StarsEarned(int level)
    {
        if (!TiradorRecords.HasRecord(level)) return 0;

        int earned = 1;
        float accuracy = TiradorRecords.GetBestAccuracy(level);
        if (accuracy >= star2Accuracy) earned++;
        if (accuracy >= star3Accuracy) earned++;
        return Mathf.Min(earned, starCount);
    }

    /// <summary>The row container as a child of the button, positioned by starOffset (no graphic of its own).</summary>
    private RectTransform BuildStarRow(Button button)
    {
        GameObject go = new GameObject("Stars", typeof(RectTransform));
        go.layer = button.gameObject.layer;
        go.transform.SetParent(button.transform, false);

        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 0f);   // bottom-left corner of the button
        rt.pivot = new Vector2(0f, 0f);
        rt.anchoredPosition = starOffset;
        rt.sizeDelta = StarRowSize();

        return rt;
    }

    /// <summary>Keeps 'starCount' Image children in the row: filled sprite + earned tint for earned stars,
    /// empty sprite + dim tint for the rest. Raycast off, so the level button still clicks.</summary>
    private void SyncImageStars(RectTransform row, int earned)
    {
        // Remove text-mode leftovers and extras beyond starCount. Destroy() is deferred to the end of
        // the frame, so children are hidden FIRST (childCount would otherwise stay stale this frame).
        int kept = 0;
        for (int c = 0; c < row.childCount; c++)
        {
            Transform child = row.GetChild(c);
            bool isStar = child.GetComponent<Image>() != null;
            if (isStar && kept < starCount) { kept++; continue; }

            if (child.gameObject.activeSelf)
            {
                child.gameObject.SetActive(false);
                Destroy(child.gameObject);
            }
        }

        // Create the missing ones
        while (kept < starCount)
        {
            GameObject go = new GameObject("Star", typeof(RectTransform), typeof(Image));
            go.layer = row.gameObject.layer;
            go.transform.SetParent(row, false);

            Image img = go.GetComponent<Image>();
            img.raycastTarget = false;   // never swallow the button click
            img.preserveAspect = true;
            kept++;
        }

        // Position, sprite and tint every star (index among the ACTIVE children)
        int index = 0;
        for (int c = 0; c < row.childCount; c++)
        {
            Transform child = row.GetChild(c);
            if (!child.gameObject.activeSelf) continue;   // doomed by a star-count change
            Image img = child.GetComponent<Image>();
            if (img == null) continue;

            bool isEarned = index < earned;
            img.sprite = isEarned ? starFilledSprite
                       : (starEmptySprite != null ? starEmptySprite : starFilledSprite);
            img.color = isEarned ? starEarnedColor : starEmptyColor;

            RectTransform rt = img.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 0.5f);   // left to right, vertically centered
            rt.pivot = new Vector2(0f, 0.5f);
            rt.anchoredPosition = new Vector2(index * (starIconSize.x + starSpacing), 0f);
            rt.sizeDelta = starIconSize;
            index++;
        }
    }

    /// <summary>Text fallback (Image Stars OFF): one rich-text label, e.g. "★★☆".</summary>
    private void SyncTextStar(RectTransform row, int earned)
    {
        // Keep the first TMP label; hide+destroy image-mode children (and any extra labels)
        TextMeshProUGUI label = null;
        for (int c = 0; c < row.childCount; c++)
        {
            Transform child = row.GetChild(c);
            TextMeshProUGUI t = child.GetComponent<TextMeshProUGUI>();
            if (t != null && label == null) { label = t; continue; }
            if (child.gameObject.activeSelf)
            {
                child.gameObject.SetActive(false);
                Destroy(child.gameObject);
            }
        }

        if (label == null)
        {
            GameObject go = new GameObject("StarText", typeof(RectTransform));
            go.layer = row.gameObject.layer;
            go.transform.SetParent(row, false);

            label = go.AddComponent<TextMeshProUGUI>();
            TMP_FontAsset font = LessonUI.FindChalkFont();
            if (font != null) label.font = font;

            label.alignment = TextAlignmentOptions.Center;
            label.enableWordWrapping = false;
            label.raycastTarget = false;
            label.color = Color.white;   // the per-star colors come from the rich text

            RectTransform rt = label.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = StarRowSize();
        }

        label.fontSize = starFontSize;
        label.text = BuildStarText(earned);
    }

    /// <summary>Rich text: earned stars in starEarnedColor, the rest in starEmptyColor (e.g. "★★☆").</summary>
    private string BuildStarText(int earned)
    {
        string filled = "<color=#" + ColorUtility.ToHtmlStringRGBA(starEarnedColor) + ">";
        string empty = "<color=#" + ColorUtility.ToHtmlStringRGBA(starEmptyColor) + ">";
        const string close = "</color>";

        string s = "";
        for (int i = 0; i < starCount; i++)
            s += (i < earned ? filled : empty) + starSymbol + close;
        return s;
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

#if UNITY_EDITOR
    // =====================================================================
    // Edit-mode preview for the runtime-built star rows (Step 5).
    // Select this component's object: every level button gets a magenta
    // outline where its stars will appear, a sample "★★★" label, and a
    // green drag dot. starOffset is SHARED by all rows, so dragging any
    // dot moves every row at once (they stay aligned, by design).
    // Writes the same Inspector field the runtime code reads, so the
    // layout is saved with the scene - no Play needed.
    // =====================================================================

    private void OnDrawGizmos()
    {
        DrawStarPreview(false);
    }

    private void OnDrawGizmosSelected()
    {
        DrawStarPreview(true);
    }

    private void DrawStarPreview(bool withHandles)
    {
        if (!showStarRatings || levelPlayButtons == null) return;

        Vector2 size = StarRowSize();   // matches the runtime row, image or text mode
        string sample = "";
        for (int i = 0; i < starCount; i++) sample += starSymbol;

        Gizmos.color = new Color(1f, 0.45f, 0.95f, 0.9f);
        Handles.color = new Color(0.35f, 1f, 0.6f, 1f);

        for (int i = 0; i < levelPlayButtons.Length; i++)
        {
            Button button = levelPlayButtons[i];
            if (button == null) continue;
            RectTransform rt = button.transform as RectTransform;
            if (rt == null) continue;

            // Same math as BuildStarRow: anchor bottom-left of the button + starOffset
            Vector2 min = rt.rect.min + starOffset;
            Vector2 max = min + size;

            Vector3 bl = rt.TransformPoint(new Vector3(min.x, min.y, 0f));
            Vector3 tl = rt.TransformPoint(new Vector3(min.x, max.y, 0f));
            Vector3 tr = rt.TransformPoint(new Vector3(max.x, max.y, 0f));
            Vector3 br = rt.TransformPoint(new Vector3(max.x, min.y, 0f));

            Gizmos.DrawLine(bl, tl);
            Gizmos.DrawLine(tl, tr);
            Gizmos.DrawLine(tr, br);
            Gizmos.DrawLine(br, bl);

            Vector3 center = rt.TransformPoint(new Vector3((min.x + max.x) * 0.5f, (min.y + max.y) * 0.5f, 0f));
            Handles.Label(center, sample);

            if (!withHandles) continue;

            float h = HandleUtility.GetHandleSize(center) * 0.13f;
            EditorGUI.BeginChangeCheck();
            Vector3 moved = Handles.FreeMoveHandle(center, h, Vector3.zero, Handles.DotHandleCap);
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(this, "Move star row");
                starOffset += (Vector2)rt.InverseTransformVector(moved - center);
                EditorUtility.SetDirty(this);
            }
        }
    }
#endif
}