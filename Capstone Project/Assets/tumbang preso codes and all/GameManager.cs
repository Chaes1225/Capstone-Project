using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using UnityEngine.SceneManagement;

public class GameManager : MonoBehaviour
{
    [Header("Scene Settings")]
    [Tooltip("Eksaktong pangalan ng Plaza Hub scene file sa Build Settings.")]
    public string plazaHubSceneName = "PLAZA HUB";

    [Header("Level System")]
    public GameObject[] levels;
    public int currentLevelIndex = 0;

    [Header("Retry System")]
    public int maxRetries = 3;
    public int currentRetries;

    [Header("Gameplay Tracking")]
    public PlayerThrow playerThrowScript;
    public int totalLataSaLevel = 0;
    public int lataNatumba = 0;

    [Header("UI Panels")]
    public TextMeshProUGUI levelTextUI;
    public TextMeshProUGUI attemptTextUI;
    [Tooltip("I-drag dito ang winPanel (yung may Polaroid_Container)")]
    public GameObject levelCompletePanel;
    [Tooltip("I-drag dito ang losePanel (duplicated winPanel)")]
    public GameObject gameOverPanel;
    public GameObject gameClearPanel;

    [Header("Polaroid Picture Animation Settings")]
    [Tooltip("Optional: Auto-detected sa loob ng Win at Lose Panel kung blank")]
    public RectTransform polaroidContainer;
    public RawImage snapshotRawImage;
    public Image cameraFlashImage;
    public float flashSpeed = 4.5f;
    public float shrinkSpeed = 4f;

    [Header("Mode Select / Level Select")]
    [Tooltip("Lalabas muna ang Mode Select (Solo o 2P) bago magsimula ang laro. Iwanang blangko kung ayaw.")]
    public ModeSelectUI modeSelect;
    [Tooltip("Naka-check = lalabas muna ang Level Select pagkapili ng Solo.")]
    public bool showLevelSelectFirst = true;
    public LevelSelectUI levelSelect;   // I-drag dito ang Canvas na may LevelSelectUI

    [Header("Mga Level ng 2P (optional)")]
    [Tooltip("Kapag may laman, ito ang gagamitin sa 2P sa halip na ang Levels ng Solo. Iwanang walang laman kung pareho lang ang level design.")]
    public GameObject[] twoPlayerLevels;

    [Header("Level ng Pamano (optional)")]
    [Tooltip("Hiwalay na level para sa pamano. HUWAG ilagay sa Levels o 2P Levels. Kapag blangko, gagamitin ang Pamano Level Index ng TwoPlayerManager.")]
    public GameObject pamanoLevel;

    // Ang mga level na gagamitin ngayon: pang-2P kung may laman at nasa 2P, kung hindi ay pang-Solo
    public GameObject[] ActiveLevels
    {
        get
        {
            bool use2P = TwoPlayerManager.Active && twoPlayerLevels != null && twoPlayerLevels.Length > 0;
            return use2P ? twoPlayerLevels : levels;
        }
    }

    // para isang beses lang mabilang ang panalo sa bawat level
    private bool levelCompleted = false;
    private bool isLoadingScene = false;

    // Polaroid animation state (gumagana sa parehong Win Panel at Lose Panel)
    private Dictionary<RectTransform, Vector3> savedPolaroidScales = new Dictionary<RectTransform, Vector3>();
    private Dictionary<RectTransform, Quaternion> savedPolaroidRotations = new Dictionary<RectTransform, Quaternion>();
    private Texture2D capturedPhoto;
    private Coroutine polaroidRoutine;

    void Awake()
    {
        SetupPolaroidReferences();
    }

    void SetupPolaroidReferences()
    {
        // I-save ang original scale at rotation ng Polaroid_Container sa Win, Lose, at Clear panels
        CachePanelPolaroid(levelCompletePanel);
        CachePanelPolaroid(gameOverPanel);
        CachePanelPolaroid(gameClearPanel);

        // Auto-hook ng BACK2HUB_BTN sa Win at Lose panel kung meron
        HookBackToHubButton(levelCompletePanel);
        HookBackToHubButton(gameOverPanel);
        HookBackToHubButton(gameClearPanel);

        // Kung walang naka-assign na Camera Flash Image, gagawa tayo ng white overlay sa Canvas
        if (cameraFlashImage == null)
        {
            GameObject refPanel = levelCompletePanel != null ? levelCompletePanel : gameOverPanel;
            Canvas parentCanvas = refPanel != null ? refPanel.GetComponentInParent<Canvas>() : null;
            if (parentCanvas != null)
            {
                GameObject flashObj = new GameObject("AutoCameraFlash", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                flashObj.transform.SetParent(parentCanvas.transform, false);
                flashObj.transform.SetAsLastSibling();

                RectTransform rt = flashObj.GetComponent<RectTransform>();
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;

                cameraFlashImage = flashObj.GetComponent<Image>();
                cameraFlashImage.color = new Color(1f, 1f, 1f, 0f);
                cameraFlashImage.raycastTarget = false;
            }
        }

        if (cameraFlashImage != null)
        {
            cameraFlashImage.gameObject.SetActive(false);
        }
    }

    void CachePanelPolaroid(GameObject panel)
    {
        if (panel == null) return;

        RectTransform rt = FindPolaroidContainer(panel);
        if (rt != null)
        {
            if (!savedPolaroidScales.ContainsKey(rt))
                savedPolaroidScales[rt] = rt.localScale;
            if (!savedPolaroidRotations.ContainsKey(rt))
                savedPolaroidRotations[rt] = rt.localRotation;
        }
    }

    RectTransform FindPolaroidContainer(GameObject panel)
    {
        if (panel == null) return null;

        Transform pc = FindDeepChild(panel.transform, "Polaroid_Container");
        if (pc != null) return pc.GetComponent<RectTransform>();

        if (panel == levelCompletePanel && polaroidContainer != null)
            return polaroidContainer;

        return null;
    }

    void HookBackToHubButton(GameObject panel)
    {
        if (panel == null) return;

        Transform hubBtn = FindDeepChild(panel.transform, "BACK2HUB_BTN");
        if (hubBtn != null)
        {
            Button btn = hubBtn.GetComponent<Button>();
            if (btn != null)
            {
                btn.onClick.RemoveListener(GoToMainPlazaHub);
                btn.onClick.AddListener(GoToMainPlazaHub);
            }
        }
    }

    Transform FindDeepChild(Transform parent, string childName)
    {
        if (parent == null) return null;

        Transform direct = parent.Find(childName);
        if (direct != null) return direct;

        for (int i = 0; i < parent.childCount; i++)
        {
            Transform found = FindDeepChild(parent.GetChild(i), childName);
            if (found != null) return found;
        }
        return null;
    }

    void Start()
    {
        // Siguraduhing nakikita at malaya ang cursor, kahit galing sa ibang scene na nagtago nito
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        if (levelCompletePanel != null) levelCompletePanel.SetActive(false);
        if (gameOverPanel != null) gameOverPanel.SetActive(false);
        if (gameClearPanel != null) gameClearPanel.SetActive(false);

        if (modeSelect != null)
        {
            // Walang level na ilo-load hanggang may mapiling mode
            HideAllLevels();
            currentRetries = maxRetries;
            UpdateAttemptUI();
            modeSelect.Show();
        }
        else
        {
            BeginSolo();
        }
    }

    // Simula ng Solo mode (ito ang dating Start)
    public void BeginSolo()
    {
        if (playerThrowScript != null)
        {
            playerThrowScript.twoPlayerMode = false;
            playerThrowScript.inputLocked = false;
        }

        currentRetries = maxRetries;
        UpdateAttemptUI();

        if (levelCompletePanel != null) levelCompletePanel.SetActive(false);
        if (gameOverPanel != null) gameOverPanel.SetActive(false);
        if (gameClearPanel != null) gameClearPanel.SetActive(false);

        LevelSelectUI.Unlock(currentLevelIndex);   // bukas na ang level na sinimulan

        if (showLevelSelectFirst && levelSelect != null)
        {
            HideAllLevels();
            levelSelect.OpenPanel();
        }
        else
        {
            LoadLevel(currentLevelIndex);
        }
    }

    void HideAllLevels()
    {
        for (int i = 0; i < levels.Length; i++)
        {
            if (levels[i] != null) levels[i].SetActive(false);
        }

        if (twoPlayerLevels != null)
        {
            for (int i = 0; i < twoPlayerLevels.Length; i++)
            {
                if (twoPlayerLevels[i] != null) twoPlayerLevels[i].SetActive(false);
            }
        }

        // Laging nakatago ang pamano level kapag ibang level ang nilo-load
        if (pamanoLevel != null) pamanoLevel.SetActive(false);
    }

    public void LoadLevel(int levelIndex)
    {
        levelCompleted = false; // bagong level o retry, hindi pa tapos
        if (levelSelect != null) levelSelect.NotifyLevelLoaded();

        HideAllLevels();

        GameObject[] set = ActiveLevels;

        if (levelIndex >= 0 && levelIndex < set.Length && set[levelIndex] != null)
        {
            set[levelIndex].SetActive(true);
            lataNatumba = 0;

            LataDetector[] mgaLata = set[levelIndex].GetComponentsInChildren<LataDetector>();
            totalLataSaLevel = mgaLata.Length;

            foreach (LataDetector lata in mgaLata)
            {
                lata.ResetLata();
            }

            if (playerThrowScript != null)
            {
                playerThrowScript.ResetPlayerForNewLevel();
            }

            if (levelTextUI != null)
            {
                levelTextUI.text = "LEVEL " + (levelIndex + 1);
            }

            UpdateAttemptUI();
        }
    }

    // Ilo-load ang hiwalay na level ng pamano. Ibinabalik ang root nito.
    public GameObject LoadPamanoLevel()
    {
        levelCompleted = false;
        if (levelSelect != null) levelSelect.NotifyLevelLoaded();

        HideAllLevels();

        pamanoLevel.SetActive(true);
        lataNatumba = 0;

        LataDetector[] mgaLata = pamanoLevel.GetComponentsInChildren<LataDetector>();
        totalLataSaLevel = mgaLata.Length;

        foreach (LataDetector lata in mgaLata)
        {
            lata.ResetLata();
        }

        if (playerThrowScript != null)
        {
            playerThrowScript.ResetPlayerForNewLevel();
        }

        if (levelTextUI != null)
        {
            levelTextUI.text = "PAMANO";
        }

        UpdateAttemptUI();

        return pamanoLevel;
    }

    void UpdateAttemptUI()
    {
        if (attemptTextUI != null)
        {
            attemptTextUI.text = "ATTEMPTS: " + currentRetries;
        }
    }

    public void LataTumumba()
    {
        // 2P mode: ang TwoPlayerManager ang nagbibilang ng puntos
        if (TwoPlayerManager.Active && TwoPlayerManager.Instance != null)
        {
            TwoPlayerManager.Instance.OnCanFell();
            return;
        }

        lataNatumba++;

        if (lataNatumba >= totalLataSaLevel)
        {
            LevelComplete();
        }
    }

    public void LevelComplete()
    {
        // 2P mode: walang epekto sa progress ng Solo
        if (TwoPlayerManager.Active) return;

        // isang beses lang kada panalo
        if (levelCompleted) return;
        levelCompleted = true;

        // sabihin sa Quest system na nanalo (bago tumaas ang level index)
        if (QuestManager.Instance != null && playerThrowScript != null)
        {
            QuestManager.Instance.OnLevelWon(currentLevelIndex, playerThrowScript.TsinelasUsed);
        }

        LevelSelectUI.Unlock(currentLevelIndex + 1);   // buksan ang susunod na level sa Level Select

        if (currentLevelIndex == levels.Length - 1)
        {
            // Natapos ang huling level sa Solo: bukas na ang 2P (naka-save)
            ModeSelectUI.UnlockTwoPlayer();

            if (gameClearPanel != null)
            {
                if (FindPolaroidContainer(gameClearPanel) != null)
                    TriggerPolaroidPanel(gameClearPanel);
                else
                    gameClearPanel.SetActive(true);
            }
            else
            {
                TriggerPolaroidPanel(levelCompletePanel);
            }
        }
        else
        {
            TriggerPolaroidPanel(levelCompletePanel);
        }
    }

    // ==========================================
    // POLAROID PICTURE-TAKING ANIMATION (WIN & LOSE)
    // ==========================================

    void TriggerPolaroidPanel(GameObject targetPanel)
    {
        if (targetPanel == null) return;

        if (polaroidRoutine != null) StopCoroutine(polaroidRoutine);
        polaroidRoutine = StartCoroutine(PlayPolaroidPictureRoutine(targetPanel));
    }

    IEnumerator PlayPolaroidPictureRoutine(GameObject targetPanel)
    {
        // 1. Kunan ng picture ang screen bago lumabas ang panel
        yield return new WaitForEndOfFrame();

        if (capturedPhoto != null) Destroy(capturedPhoto);
        capturedPhoto = ScreenCapture.CaptureScreenshotAsTexture();

        // Hanapin ang Polaroid_Container at SnapShot_Texture sa loob ng targetPanel (Win o Lose)
        RectTransform targetPolaroid = FindPolaroidContainer(targetPanel);

        RawImage targetSnapshot = null;
        if (targetPolaroid != null)
        {
            Transform snapTransform = FindDeepChild(targetPolaroid, "SnapShot_Texture");
            if (snapTransform != null)
                targetSnapshot = snapTransform.GetComponent<RawImage>();

            if (targetSnapshot == null)
                targetSnapshot = targetPolaroid.GetComponentInChildren<RawImage>(true);
        }
        if (targetSnapshot == null && targetPanel == levelCompletePanel)
            targetSnapshot = snapshotRawImage;

        if (targetSnapshot != null && capturedPhoto != null)
        {
            targetSnapshot.texture = capturedPhoto;
        }

        // 2. Itago muna ang lahat ng buttons sa loob ng panel bago buksan
        List<GameObject> panelButtons = new List<GameObject>();
        Button[] foundButtons = targetPanel.GetComponentsInChildren<Button>(true);
        for (int i = 0; i < foundButtons.Length; i++)
        {
            if (foundButtons[i] != null && foundButtons[i].gameObject.activeSelf)
            {
                panelButtons.Add(foundButtons[i].gameObject);
                foundButtons[i].gameObject.SetActive(false);
            }
        }

        // Buksan ang panel
        targetPanel.SetActive(true);
        targetPanel.transform.SetAsLastSibling();

        // 3. Palakihin muna ang Polaroid bago mag-shrink pababa sa frame
        Vector3 finalScale = Vector3.one;
        Quaternion finalRot = Quaternion.identity;

        if (targetPolaroid != null)
        {
            if (!savedPolaroidScales.ContainsKey(targetPolaroid))
                savedPolaroidScales[targetPolaroid] = targetPolaroid.localScale;
            if (!savedPolaroidRotations.ContainsKey(targetPolaroid))
                savedPolaroidRotations[targetPolaroid] = targetPolaroid.localRotation;

            finalScale = savedPolaroidScales[targetPolaroid];
            finalRot = savedPolaroidRotations[targetPolaroid];

            targetPolaroid.localScale = finalScale * 1.45f;
            targetPolaroid.localRotation = Quaternion.identity;
        }

        // 4. Camera Flash (puting screen na magfe-fade out)
        if (cameraFlashImage != null)
        {
            cameraFlashImage.transform.SetAsLastSibling();
            cameraFlashImage.gameObject.SetActive(true);

            Color c = Color.white;
            cameraFlashImage.color = c;

            while (cameraFlashImage.color.a > 0.01f)
            {
                c.a = Mathf.MoveTowards(c.a, 0f, flashSpeed * Time.unscaledDeltaTime);
                cameraFlashImage.color = c;
                yield return null;
            }

            cameraFlashImage.gameObject.SetActive(false);
        }

        // 5. Smooth shrink at slight tilt ng Polaroid papunta sa final position
        if (targetPolaroid != null)
        {
            while (Vector3.Distance(targetPolaroid.localScale, finalScale) > 0.005f)
            {
                float step = shrinkSpeed * Time.unscaledDeltaTime * 5f;
                targetPolaroid.localScale = Vector3.Lerp(targetPolaroid.localScale, finalScale, step);
                targetPolaroid.localRotation = Quaternion.Slerp(targetPolaroid.localRotation, finalRot, step);
                yield return null;
            }

            targetPolaroid.localScale = finalScale;
            targetPolaroid.localRotation = finalRot;
        }

        // 6. Ipakita na ulit ang mga buttons ng panel
        for (int i = 0; i < panelButtons.Count; i++)
        {
            if (panelButtons[i] != null)
                panelButtons[i].SetActive(true);
        }

        polaroidRoutine = null;
    }

    public void NextLevelButton()
    {
        currentRetries = maxRetries;
        UpdateAttemptUI();

        if (polaroidRoutine != null)
        {
            StopCoroutine(polaroidRoutine);
            polaroidRoutine = null;
        }

        if (cameraFlashImage != null) cameraFlashImage.gameObject.SetActive(false);
        if (levelCompletePanel != null) levelCompletePanel.SetActive(false);

        currentLevelIndex++;
        LoadLevel(currentLevelIndex);
    }

    public void CheckGameOver()
    {
        if (TwoPlayerManager.Active) return;

        if (lataNatumba < totalLataSaLevel)
        {
            currentRetries--;
            UpdateAttemptUI();

            // Gumamit din ng Polaroid picture-taking animation sa Lose Panel
            TriggerPolaroidPanel(gameOverPanel);

            if (currentRetries > 0)
                Debug.Log("Game Over! Retries left: " + currentRetries);
            else
                Debug.Log("Ubos na ang retries! Babalik sa Level 1.");
        }
    }

    public void RetryLevelButton()
    {
        if (polaroidRoutine != null)
        {
            StopCoroutine(polaroidRoutine);
            polaroidRoutine = null;
        }

        if (cameraFlashImage != null) cameraFlashImage.gameObject.SetActive(false);
        if (gameOverPanel != null) gameOverPanel.SetActive(false);

        if (currentRetries > 0)
        {
            LoadLevel(currentLevelIndex);
        }
        else
        {
            currentLevelIndex = 0;
            currentRetries = maxRetries;
            UpdateAttemptUI();
            LoadLevel(currentLevelIndex);
        }
    }

    // ==========================================
    // BACK TO PLAZA HUB BUTTON FUNCTION
    // ==========================================

    public void GoToMainPlazaHub()
    {
        if (isLoadingScene) return;
        isLoadingScene = true;

        Time.timeScale = 1f;

        if (TwoPlayerManager.Active && TwoPlayerManager.Instance != null)
            TwoPlayerManager.Instance.StopMatch();

        if (levelCompletePanel != null) levelCompletePanel.SetActive(false);
        if (gameOverPanel != null) gameOverPanel.SetActive(false);
        if (gameClearPanel != null) gameClearPanel.SetActive(false);

        if (Application.CanStreamedLevelBeLoaded(plazaHubSceneName))
        {
            SceneManager.LoadScene(plazaHubSceneName);
        }
        else
        {
            isLoadingScene = false;
            Debug.LogError("[GameManager] Hindi mahanap ang scene na '" + plazaHubSceneName + "'! Siguraduhing naka-add ito sa File > Build Settings > Scenes In Build.");
        }
    }

    public void BackToPlazaHub()
    {
        GoToMainPlazaHub();
    }

    void OnDestroy()
    {
        if (capturedPhoto != null) Destroy(capturedPhoto);
    }
}