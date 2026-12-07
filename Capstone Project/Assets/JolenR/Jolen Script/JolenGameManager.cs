using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using TMPro;

public class JolenGameManager : MonoBehaviour
{
    public static JolenGameManager Instance { get; private set; }

    [Header("Gameplay HUD / UI to Hide in Menu")]
    [SerializeField] private GameObject gameplayHUDParent;

    [Header("Tutorial HUD Visibility")]
    [Tooltip("ON = keeps the Wind and Ground Friction panels visible during the Tutorial. OFF = hides both until Level 1.")]
    [SerializeField] private bool showWindAndFrictionInTutorial = true;

    [Header("Hit Effects")]
    [SerializeField] private GameObject targetHitEffectPrefab;

    [Header("Knock-Out Scoring")]
    [SerializeField] private int knockOutPoints = 100;
    [Tooltip("Extra points for each additional jolen knocked out by the SAME shot (chain)")]
    [SerializeField] private int chainBonusPoints = 50;
    [SerializeField] private int heavyKnockOutBonus = 50;
    [Tooltip("Bonus when the shot was taken with a jolen you knocked out earlier")]
    [SerializeField] private int reuseJolenBonus = 25;

    [Header("Score & Round UI")]
    [SerializeField] private TextMeshProUGUI scoreText;
    [SerializeField] private TextMeshProUGUI roundText;
    [SerializeField] private TextMeshProUGUI targetOrderText;
    [SerializeField] private TextMeshProUGUI timerText;

    [Header("Panels")]
    [SerializeField] private GameObject winLevelPanel;
    [SerializeField] private GameObject gameOverPanel;
    [SerializeField] private GameObject pausePanel;
    [SerializeField] private GameObject levelSelectPanel;

    [Header("Win Panel UI & Buttons")]
    [SerializeField] private TextMeshProUGUI winTitleText;
    [SerializeField] private TextMeshProUGUI roundScoreSummaryText;
    [SerializeField] private TextMeshProUGUI clearTimeText;
    [SerializeField] private Button nextLevelButton;

    [Header("Win Panel Captured Photo")]
    [Tooltip("Optional: drag the inner parchment frame RectTransform here. Leave empty to auto-detect it inside WinLevelPanel.")]
    [SerializeField] private RectTransform winPhotoTarget;
    [Tooltip("Real-time seconds into slow-motion before snapping the victory photo.")]
    [SerializeField] private float photoCaptureDelay = 0.35f;
    [Tooltip("Inset padding (Left, Bottom, Right, Top) inside the parchment paper so its border and Next Level button stay visible.")]
    [SerializeField] private Vector4 photoFramePadding = new Vector4(12f, 48f, 12f, 12f);
    [SerializeField] private Color photoInnerBorderColor = new Color(0.14f, 0.10f, 0.06f, 1f);

    [Header("Countdown Timer Settings")]
    [Tooltip("OFF = no time limit: you only lose when you run out of jolens. ON = the old countdown (time-bonus power-ups come back too)")]
    [SerializeField] private bool useTimeLimit = false;
    private float levelTimeLimit = 15f;
    private float currentCountdownTimer = 15f;
    private bool isTimerRunning = false;

    [Header("Recurring Power-Up Settings")]
    [SerializeField] private GameObject timePowerUpPrefab;
    [Tooltip("How high above the ground the power-up floats")]
    [SerializeField] private float powerUpHoverHeight = 1.0f;
    private Coroutine powerUpSpawnRoutine;
    private GameObject activePowerUpInstance;

    [Header("Level Buttons (UI List)")]
    [SerializeField] private Button[] levelButtons;

    [Header("Cinematic Slow-Motion")]
    [SerializeField] private float slowMoScale = 0.2f;
    [SerializeField] private float slowMoDuration = 2.0f;

    [Header("Dependencies")]
    [SerializeField] private TargetSpawner targetSpawner;
    [SerializeField] private Shoot playerShoot;
    [SerializeField] private JolenTargetOrderUI targetOrderUI;
    [SerializeField] private JolenInventory jolenInventory;

    private static int currentLevel = 1;
    private static int highestUnlockedLevel = 1;
    private static int currentScore = 0;

    private int activeTargetCount = 0;
    private int totalTargetCount = 0;
    private int knocksThisShot = 0;
    private bool isTransitioning = false;
    private bool isPaused = false;
    private bool enforceTutorialNormalFriction = false;
    private JolenLevelData runtimeTutorialNormalData;

    // Captured Win Photo state
    private Texture2D capturedWinPhoto;
    private RawImage winPhotoRawImage;
    private RectTransform winPhotoContainerRect;

    public bool IsRoundEnding => isTransitioning || activeTargetCount <= 0;

    private JolenLevelData ResolveLevelDataForSlot(int slotNumber)
    {
        if (targetSpawner == null) return null;

        // Slot 1 is Tutorial (which uses Level Number 0 in Tutorial.asset)
        if (slotNumber == 1)
        {
            JolenLevelData zeroData = targetSpawner.GetCurrentLevelData(0);
            if (zeroData != null && !string.IsNullOrEmpty(zeroData.levelName) &&
                zeroData.levelName.IndexOf("tutorial", System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return zeroData;
            }

            JolenLevelData oneData = targetSpawner.GetCurrentLevelData(1);
            if (oneData != null && !string.IsNullOrEmpty(oneData.levelName) &&
                oneData.levelName.IndexOf("tutorial", System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return oneData;
            }

            return zeroData;
        }

        // Slot 2+ corresponds to Level 1, Level 2, etc. (levelNumber = slotNumber - 1)
        int expectedLevelNum = slotNumber - 1;
        JolenLevelData byExpected = targetSpawner.GetCurrentLevelData(expectedLevelNum);
        if (byExpected != null && !string.IsNullOrEmpty(byExpected.levelName) &&
            byExpected.levelName.IndexOf("tutorial", System.StringComparison.OrdinalIgnoreCase) < 0 &&
            byExpected.levelNumber == expectedLevelNum)
        {
            return byExpected;
        }

        JolenLevelData bySlot = targetSpawner.GetCurrentLevelData(slotNumber);
        if (bySlot != null) return bySlot;

        return byExpected;
    }

    private bool IsTutorialSlot(int slotNumber, JolenLevelData data)
    {
        if (slotNumber == 1) return true;
        if (data != null && !string.IsNullOrEmpty(data.levelName))
        {
            return data.levelName.IndexOf("tutorial", System.StringComparison.OrdinalIgnoreCase) >= 0;
        }
        return false;
    }

    private void ApplyTutorialNormalFriction()
    {
        if (JolenGroundFriction.Instance == null) return;

        if (runtimeTutorialNormalData == null)
        {
            runtimeTutorialNormalData = ScriptableObject.CreateInstance<JolenLevelData>();
            runtimeTutorialNormalData.name = "RuntimeTutorialNormalFriction";
            runtimeTutorialNormalData.levelNumber = 0;
            runtimeTutorialNormalData.levelName = "Tutorial";
        }

        runtimeTutorialNormalData.groundFrictionMode = JolenFrictionMode.Normal;
        JolenGroundFriction.Instance.SetupForLevel(runtimeTutorialNormalData);
        JolenGroundFriction.Instance.SetUIVisible(showWindAndFrictionInTutorial);
    }

    private void EnsureInventoryUIVisible()
    {
        if (jolenInventory == null)
        {
            jolenInventory = FindFirstObjectByType<JolenInventory>(FindObjectsInactive.Include);
        }

        if (jolenInventory != null)
        {
            if (!jolenInventory.gameObject.activeSelf)
            {
                jolenInventory.gameObject.SetActive(true);
            }
            jolenInventory.enabled = true;
            jolenInventory.SetUIVisible(true);

            // Ensure any child UI containers or CanvasGroups are visible and not pushed below screen edge
            RectTransform[] childRects = jolenInventory.GetComponentsInChildren<RectTransform>(true);
            for (int i = 0; i < childRects.Length; i++)
            {
                RectTransform rt = childRects[i];
                if (rt == null) continue;

                if (!rt.gameObject.activeSelf &&
                    (rt.name.IndexOf("Inventory", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                     rt.name.IndexOf("Slot", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                     rt.name.IndexOf("Panel", System.StringComparison.OrdinalIgnoreCase) >= 0))
                {
                    rt.gameObject.SetActive(true);
                }

                CanvasGroup cg = rt.GetComponent<CanvasGroup>();
                if (cg != null)
                {
                    cg.alpha = 1f;
                    cg.interactable = true;
                    cg.blocksRaycasts = true;
                }

                // If bottom-anchored container was shifted below the bottom edge, lift it onto screen
                if (rt.parent != null && rt.parent.GetComponent<Canvas>() != null &&
                    Mathf.Approximately(rt.anchorMin.y, 0f) && Mathf.Approximately(rt.anchorMax.y, 0f) &&
                    rt.anchoredPosition.y < 16f)
                {
                    rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, 24f);
                }
            }
        }
    }

    private JolenEnvironmentIntroManager EnsureEnvironmentIntroManager()
    {
        if (JolenEnvironmentIntroManager.Instance != null)
        {
            return JolenEnvironmentIntroManager.Instance;
        }

        JolenEnvironmentIntroManager existing = FindFirstObjectByType<JolenEnvironmentIntroManager>();
        if (existing != null)
        {
            return existing;
        }

        GameObject introObj = new GameObject("JolenEnvironmentIntroManager");
        introObj.transform.SetParent(transform, false);
        return introObj.AddComponent<JolenEnvironmentIntroManager>();
    }

    // ---------------------------------------------------------------
    //  LEVEL SELECT MENU: find it by itself and hide it for real
    // ---------------------------------------------------------------
    private readonly List<GameObject> levelSelectPanels = new List<GameObject>();
    private bool isLevelSelectHidden = false;

    private static bool IsRelated(Transform t, GameObject other)
    {
        return other != null && (t == other.transform || other.transform.IsChildOf(t));
    }

    private bool IsProtectedPanel(Transform t)
    {
        if (t == null) return true;

        Canvas ownCanvas = t.GetComponent<Canvas>();
        if (ownCanvas != null && ownCanvas.isRootCanvas) return true;

        return IsRelated(t, winLevelPanel) || IsRelated(t, gameOverPanel) ||
               IsRelated(t, pausePanel) || IsRelated(t, gameplayHUDParent);
    }

    private void AddLevelSelectPanel(GameObject go)
    {
        if (go == null || !go.scene.IsValid()) return;
        if (IsProtectedPanel(go.transform)) return;
        if (!levelSelectPanels.Contains(go)) levelSelectPanels.Add(go);
    }

    private void AddPanelContaining(Transform leaf)
    {
        if (leaf == null) return;

        Canvas parentCanvas = leaf.GetComponentInParent<Canvas>(true);
        if (parentCanvas == null) return;

        Transform rootCanvasTransform = parentCanvas.rootCanvas.transform;
        Transform current = leaf;

        while (current.parent != null && current.parent != rootCanvasTransform)
        {
            current = current.parent;
        }

        if (current.parent == rootCanvasTransform)
        {
            AddLevelSelectPanel(current.gameObject);
        }
    }

    private void ResolveLevelSelectPanels()
    {
        levelSelectPanels.Clear();

        AddLevelSelectPanel(levelSelectPanel);

        if (levelButtons != null)
        {
            for (int i = 0; i < levelButtons.Length; i++)
            {
                if (levelButtons[i] != null) AddPanelContaining(levelButtons[i].transform);
            }
        }

        Button[] sceneButtons = FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < sceneButtons.Length; i++)
        {
            Button btn = sceneButtons[i];
            if (btn == null || !btn.gameObject.scene.IsValid()) continue;

            int count = btn.onClick.GetPersistentEventCount();
            for (int e = 0; e < count; e++)
            {
                string method = btn.onClick.GetPersistentMethodName(e);
                if (string.IsNullOrEmpty(method)) continue;

                if (method == "PlayTutorial" || method.StartsWith("PlayLevel") ||
                    method == "LoadSelectedLevel" || method == "OnLevelButtonClicked")
                {
                    AddPanelContaining(btn.transform);
                    break;
                }
            }
        }
    }

    private void SetLevelSelectVisible(bool visible)
    {
        isLevelSelectHidden = !visible;

        ResolveLevelSelectPanels();

        if (levelSelectPanels.Count == 0)
        {
            Debug.LogWarning("JolenGameManager: could not find the Level Select panel. Drag it into the 'Level Select Panel' field of the GameManager.");
            return;
        }

        for (int i = 0; i < levelSelectPanels.Count; i++)
        {
            if (levelSelectPanels[i] == null) continue;
            levelSelectPanels[i].SetActive(visible);
        }
    }

    private bool IsLevelSelectVisible()
    {
        for (int i = 0; i < levelSelectPanels.Count; i++)
        {
            if (levelSelectPanels[i] != null && levelSelectPanels[i].activeInHierarchy) return true;
        }

        return levelSelectPanel != null && levelSelectPanel.activeInHierarchy;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;

        Time.timeScale = 1.0f;
        Time.fixedDeltaTime = 0.02f;

        highestUnlockedLevel = Mathf.Max(
            PlayerPrefs.GetInt("HighestUnlockedLevel", 1),
            PlayerPrefs.GetInt("Jolen_HighestUnlockedIndex", 1));

        if (targetSpawner == null)
        {
            targetSpawner = FindFirstObjectByType<TargetSpawner>(FindObjectsInactive.Include);
        }

        if (playerShoot == null)
        {
            playerShoot = FindFirstObjectByType<Shoot>(FindObjectsInactive.Include);
        }

        if (jolenInventory == null)
        {
            jolenInventory = FindFirstObjectByType<JolenInventory>(FindObjectsInactive.Include);
        }

        EnsureEnvironmentIntroManager();
    }

    private void OnDestroy()
    {
        ClearCapturedWinPhoto();
        if (runtimeTutorialNormalData != null)
        {
            Destroy(runtimeTutorialNormalData);
        }
    }

    private void Start()
    {
        if (winLevelPanel != null) winLevelPanel.SetActive(false);
        if (gameOverPanel != null) gameOverPanel.SetActive(false);
        if (pausePanel != null) pausePanel.SetActive(false);

        if (PlayerPrefs.GetInt("IsRetrying", 0) == 1)
        {
            PlayerPrefs.SetInt("IsRetrying", 0);
            PlayerPrefs.Save();

            int retryLevel = PlayerPrefs.GetInt("LastActiveLevel", 1);
            LoadSelectedLevel(retryLevel);
        }
        else
        {
            OpenLevelSelectMenu();
        }
    }

    private void Update()
    {
        bool isIntroActive = (JolenEnvironmentIntroManager.Instance != null && JolenEnvironmentIntroManager.Instance.IsIntroActive);

        // Guarantee Tutorial panel never lingers outside the Tutorial level
        if (currentLevel != 1 && JolenTutorialManager.Instance != null && JolenTutorialManager.Instance.IsTutorialActive)
        {
            JolenTutorialManager.Instance.CloseTutorialPanel();
        }

        if (Input.GetKeyDown(KeyCode.Escape))
        {
            bool isMainUIOpen = IsLevelSelectVisible() ||
                               (winLevelPanel != null && winLevelPanel.activeInHierarchy) ||
                               (gameOverPanel != null && gameOverPanel.activeInHierarchy);

            bool isTutorialActive = (JolenTutorialManager.Instance != null && JolenTutorialManager.Instance.IsTutorialActive);

            if (!isMainUIOpen && !isTransitioning && !isTutorialActive && !isIntroActive)
            {
                if (isPaused) ResumeGame();
                else PauseGame();
            }
        }

        JolenLevelData currentData = ResolveLevelDataForSlot(currentLevel);
        bool isTutorial = IsTutorialSlot(currentLevel, currentData);

        if (isTimerRunning && !isTransitioning && !isPaused && !isIntroActive && !isTutorial)
        {
            currentCountdownTimer -= Time.deltaTime;

            if (currentCountdownTimer <= 0f)
            {
                currentCountdownTimer = 0f;
                isTimerRunning = false;
                UpdateTimerUI();
                TriggerGameOver();
            }
            else
            {
                UpdateTimerUI();
            }
        }
    }

    private void LateUpdate()
    {
        if (enforceTutorialNormalFriction && JolenGroundFriction.Instance != null)
        {
            if (JolenGroundFriction.Instance.CurrentMode != JolenFrictionMode.Normal)
            {
                ApplyTutorialNormalFriction();
            }
            enforceTutorialNormalFriction = false;
        }

        if (!isLevelSelectHidden) return;

        for (int i = 0; i < levelSelectPanels.Count; i++)
        {
            if (levelSelectPanels[i] != null && levelSelectPanels[i].activeSelf)
            {
                levelSelectPanels[i].SetActive(false);
            }
        }
    }

    public void AddTime(float seconds)
    {
        currentCountdownTimer += seconds;
        UpdateTimerUI();

        if (activePowerUpInstance != null)
        {
            Destroy(activePowerUpInstance);
            activePowerUpInstance = null;
        }
    }

    private IEnumerator PowerUpSpawnLoop()
    {
        while (isTimerRunning)
        {
            yield return new WaitForSeconds(10f);

            bool isIntroActive = (JolenEnvironmentIntroManager.Instance != null && JolenEnvironmentIntroManager.Instance.IsIntroActive);
            if (!isTimerRunning || isPaused || isTransitioning || isIntroActive) continue;

            if (activePowerUpInstance != null)
            {
                Destroy(activePowerUpInstance);
                activePowerUpInstance = null;
            }

            if (timePowerUpPrefab != null)
            {
                if (!TryGetPowerUpSpawnPosition(out Vector3 spawnPos)) continue;

                activePowerUpInstance = Instantiate(timePowerUpPrefab, spawnPos, Quaternion.identity);

                float elapsed = 0f;
                while (elapsed < 8f)
                {
                    if (activePowerUpInstance == null) break;
                    elapsed += Time.deltaTime;
                    yield return null;
                }

                if (activePowerUpInstance != null)
                {
                    Destroy(activePowerUpInstance);
                    activePowerUpInstance = null;
                }
            }
        }
    }

    private bool TryGetPowerUpSpawnPosition(out Vector3 spawnPos)
    {
        spawnPos = Vector3.zero;

        if (targetSpawner == null)
        {
            Debug.LogWarning("JolenGameManager: assign the TargetSpawner so power-ups know where the ground and fence are.");
            return false;
        }

        return targetSpawner.TryGetPowerUpPosition(powerUpHoverHeight, out spawnPos);
    }

    public void PauseGame()
    {
        if (JolenTutorialManager.Instance != null && JolenTutorialManager.Instance.IsTutorialActive) return;
        if (JolenEnvironmentIntroManager.Instance != null && JolenEnvironmentIntroManager.Instance.IsIntroActive) return;

        isPaused = true;
        Time.timeScale = 0f;
        if (SoundManager.Instance != null) SoundManager.Instance.PauseAllSounds(true);
        if (pausePanel != null) pausePanel.SetActive(true);
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    public void ResumeGame()
    {
        isPaused = false;
        Time.timeScale = 1.0f;
        if (SoundManager.Instance != null) SoundManager.Instance.PauseAllSounds(false);
        if (pausePanel != null) pausePanel.SetActive(false);
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    public void LoadPlazaHub()
    {
        Time.timeScale = 1.0f;
        if (SoundManager.Instance != null) SoundManager.Instance.MuteBGM(false);
        SceneManager.LoadScene("PLAZA HUB");
    }

    public void LoadSelectedLevel(int levelNumber)
    {
        if (levelNumber > highestUnlockedLevel) return;

        Time.timeScale = 1.0f;
        Time.fixedDeltaTime = 0.02f;

        if (SoundManager.Instance != null)
        {
            SoundManager.Instance.MuteBGM(false);
            SoundManager.Instance.PauseAllSounds(false);
        }

        isPaused = false;
        currentLevel = levelNumber;
        activeTargetCount = 0;
        totalTargetCount = 0;
        knocksThisShot = 0;
        isTransitioning = false;
        currentScore = 0;
        enforceTutorialNormalFriction = false;

        ClearCapturedWinPhoto();

        if (powerUpSpawnRoutine != null)
        {
            StopCoroutine(powerUpSpawnRoutine);
            powerUpSpawnRoutine = null;
        }

        if (activePowerUpInstance != null)
        {
            Destroy(activePowerUpInstance);
            activePowerUpInstance = null;
        }

        PlayerPrefs.SetInt("LastActiveLevel", currentLevel);
        PlayerPrefs.Save();

        if (winLevelPanel != null) winLevelPanel.SetActive(false);
        if (gameOverPanel != null) gameOverPanel.SetActive(false);
        if (pausePanel != null) pausePanel.SetActive(false);
        SetLevelSelectVisible(false);

        if (gameplayHUDParent != null) gameplayHUDParent.SetActive(true);
        EnsureInventoryUIVisible();

        if (playerShoot != null) playerShoot.ResetToOrigin();

        if (targetSpawner != null) targetSpawner.SetupLevel(levelNumber);

        JolenLevelData levelData = ResolveLevelDataForSlot(levelNumber);
        bool isTutorial = IsTutorialSlot(levelNumber, levelData);

        JolenEnvironmentIntroManager introManager = EnsureEnvironmentIntroManager();

        if (isTutorial)
        {
            isTimerRunning = false;
            if (timerText != null) timerText.gameObject.SetActive(false);

            if (JolenWind.Instance != null)
            {
                JolenWind.Instance.Clear();
                JolenWind.Instance.SetUIVisible(showWindAndFrictionInTutorial);
            }

            // Force Normal Ground Friction in the Tutorial level
            ApplyTutorialNormalFriction();
            enforceTutorialNormalFriction = true;

            if (introManager != null) introManager.CloseIntroPanel();

            if (JolenTutorialManager.Instance != null)
            {
                JolenTutorialManager.Instance.OpenTutorialPanel();
            }
        }
        else
        {
            if (JolenTutorialManager.Instance != null)
            {
                JolenTutorialManager.Instance.CloseTutorialPanel();
            }

            if (JolenWind.Instance != null)
            {
                JolenWind.Instance.SetUIVisible(true);
            }

            if (JolenGroundFriction.Instance != null)
            {
                JolenGroundFriction.Instance.SetUIVisible(true);
                JolenGroundFriction.Instance.SetupForLevel(levelData);
            }

            isTimerRunning = useTimeLimit;
            if (timerText != null) timerText.gameObject.SetActive(useTimeLimit);
            if (useTimeLimit) powerUpSpawnRoutine = StartCoroutine(PowerUpSpawnLoop());

            // Show the Ground Friction & Wind intro card ONLY on Level 1
            if (introManager != null && introManager.ShouldShowForLevel(levelNumber, levelData))
            {
                introManager.OpenIntroPanel();
            }
            else if (introManager != null)
            {
                introManager.CloseIntroPanel();
            }
        }

        levelTimeLimit = (levelData != null && !isTutorial) ? levelData.timeLimitSeconds : 15f;
        if (isTutorial) levelTimeLimit = 999999f;

        currentCountdownTimer = levelTimeLimit;

        if (playerShoot != null)
        {
            bool loseRule = (levelData == null || levelData.loseJolenOnMiss) && !isTutorial;
            playerShoot.SetLoseJolenOnMiss(loseRule);
            playerShoot.ResetWeightPenaltyCompletely();
            playerShoot.FaceNearestTarget();
            playerShoot.TriggerRoundOverview();
        }

        // Re-verify Inventory UI after Shoot resets its jolen slots
        EnsureInventoryUIVisible();

        UpdateScoreUI();
        UpdateTimerUI();
    }

    public void RetryCurrentLevel()
    {
        Time.timeScale = 1.0f;
        Time.fixedDeltaTime = 0.02f;
        if (SoundManager.Instance != null)
        {
            SoundManager.Instance.MuteBGM(false);
            SoundManager.Instance.PauseAllSounds(false);
        }

        PlayerPrefs.SetInt("IsRetrying", 1);
        PlayerPrefs.SetInt("LastActiveLevel", currentLevel);
        PlayerPrefs.Save();

        Scene activeScene = SceneManager.GetActiveScene();
        SceneManager.LoadScene(activeScene.name);
    }

    public void PlayNextLevel()
    {
        int maxLevels = (targetSpawner != null) ? targetSpawner.GetTotalLevelCount() : 6;
        if (currentLevel < maxLevels) LoadSelectedLevel(currentLevel + 1);
    }

    public void OpenLevelSelectMenu()
    {
        isPaused = false;
        isTimerRunning = false;
        enforceTutorialNormalFriction = false;
        Time.timeScale = 0f;

        if (SoundManager.Instance != null)
        {
            SoundManager.Instance.MuteBGM(true);
        }

        if (powerUpSpawnRoutine != null)
        {
            StopCoroutine(powerUpSpawnRoutine);
            powerUpSpawnRoutine = null;
        }

        if (activePowerUpInstance != null)
        {
            Destroy(activePowerUpInstance);
            activePowerUpInstance = null;
        }

        PlayerPrefs.SetInt("IsRetrying", 0);
        PlayerPrefs.Save();

        HidePowerBarUI();
        if (gameplayHUDParent != null) gameplayHUDParent.SetActive(false);
        if (jolenInventory != null) jolenInventory.SetUIVisible(false);
        if (JolenWind.Instance != null) JolenWind.Instance.SetUIVisible(false);
        if (JolenGroundFriction.Instance != null) JolenGroundFriction.Instance.SetUIVisible(false);
        if (JolenTutorialManager.Instance != null) JolenTutorialManager.Instance.CloseTutorialPanel();
        if (JolenEnvironmentIntroManager.Instance != null) JolenEnvironmentIntroManager.Instance.CloseIntroPanel();

        if (playerShoot != null) playerShoot.ResetToOrigin();
        if (JolenWind.Instance != null) JolenWind.Instance.Clear();
        if (winLevelPanel != null) winLevelPanel.SetActive(false);
        if (gameOverPanel != null) gameOverPanel.SetActive(false);
        if (pausePanel != null) pausePanel.SetActive(false);
        SetLevelSelectVisible(true);

        UpdateLevelButtonsState();
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    public void RegisterTarget()
    {
        activeTargetCount++;
        totalTargetCount++;
        UpdateScoreUI();
    }

    public void AddScore(int points)
    {
        currentScore += points;
        UpdateScoreUI();
    }

    public void OnOutOfJolens()
    {
        if (isTransitioning || activeTargetCount <= 0) return;
        TriggerGameOver();
    }

    public void OnShotFired()
    {
        knocksThisShot = 0;
    }

    public void OnTargetKnockedOut(TargetJolen jolen, Vector3 position)
    {
        if (jolen == null) return;

        activeTargetCount = Mathf.Max(0, activeTargetCount - 1);
        knocksThisShot++;

        int points = knockOutPoints;

        if (knocksThisShot > 1) points += chainBonusPoints * (knocksThisShot - 1);

        if (jolen.WeightClass == JolenWeightClass.Heavy) points += heavyKnockOutBonus;

        if (playerShoot != null && playerShoot.IsUsingKnockedOutJolen) points += reuseJolenBonus;

        currentScore += points;

        JolenLevelData currentData = ResolveLevelDataForSlot(currentLevel);
        if (IsTutorialSlot(currentLevel, currentData) && JolenTutorialManager.Instance != null)
        {
            JolenTutorialManager.Instance.NotifyTargetHitInTutorial(activeTargetCount <= 0);
        }

        if (SoundManager.Instance != null)
        {
            SoundManager.Instance.PlayHitTargetSound();
        }

        if (targetHitEffectPrefab != null)
        {
            Instantiate(targetHitEffectPrefab, position, Quaternion.identity);
        }

        if (targetOrderUI != null) targetOrderUI.MarkKnockedOut(jolen.targetIndex);

        if (playerShoot != null)
        {
            playerShoot.CollectJolen(jolen.targetIndex, jolen.WeightClass, jolen.BaseColor);
            playerShoot.NotifyKnockOut();
        }

        UpdateScoreUI();

        if (activeTargetCount <= 0 && !isTransitioning)
        {
            isTimerRunning = false;
            if (powerUpSpawnRoutine != null) StopCoroutine(powerUpSpawnRoutine);
            StartCoroutine(TriggerSlowMoThenShowWinPanel());
        }
        else if (playerShoot != null)
        {
            playerShoot.FaceNearestTarget();
        }
    }

    private void TriggerGameOver()
    {
        JolenLevelData currentData = ResolveLevelDataForSlot(currentLevel);
        if (IsTutorialSlot(currentLevel, currentData)) return;

        isTransitioning = true;
        isTimerRunning = false;
        Time.timeScale = 0f;
        if (powerUpSpawnRoutine != null) StopCoroutine(powerUpSpawnRoutine);
        if (activePowerUpInstance != null) Destroy(activePowerUpInstance);

        if (SoundManager.Instance != null) SoundManager.Instance.PlayFailSound();
        HidePowerBarUI();
        if (jolenInventory != null) jolenInventory.SetUIVisible(false);
        if (JolenWind.Instance != null) JolenWind.Instance.SetUIVisible(false);
        if (JolenGroundFriction.Instance != null) JolenGroundFriction.Instance.SetUIVisible(false);
        if (JolenTutorialManager.Instance != null) JolenTutorialManager.Instance.CloseTutorialPanel();
        if (JolenEnvironmentIntroManager.Instance != null) JolenEnvironmentIntroManager.Instance.CloseIntroPanel();
        if (gameOverPanel != null) gameOverPanel.SetActive(true);
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    private IEnumerator TriggerSlowMoThenShowWinPanel()
    {
        isTransitioning = true;
        Time.timeScale = slowMoScale;
        Time.fixedDeltaTime = 0.02f * Time.timeScale;

        float delayBeforeSnap = Mathf.Clamp(photoCaptureDelay, 0f, Mathf.Max(0f, slowMoDuration * 0.5f));
        if (delayBeforeSnap > 0f)
        {
            yield return new WaitForSecondsRealtime(delayBeforeSnap);
        }

        yield return new WaitForEndOfFrame();
        CaptureGameplaySnapshot();

        float remainingSlowMo = Mathf.Max(0f, slowMoDuration - delayBeforeSnap);
        if (remainingSlowMo > 0f)
        {
            yield return new WaitForSecondsRealtime(remainingSlowMo);
        }

        Time.timeScale = 1.0f;
        Time.fixedDeltaTime = 0.02f;
        ShowWinPanel();
    }

    // ---------------------------------------------------------------
    //  WIN PANEL SNAPSHOT CAPTURE & PARCHMENT CARD DISPLAY
    // ---------------------------------------------------------------
    private void CaptureGameplaySnapshot()
    {
        Camera cam = Camera.main != null ? Camera.main : FindFirstObjectByType<Camera>();
        if (cam == null) return;

        int captureWidth = Mathf.Clamp(Screen.width, 640, 1920);
        int captureHeight = Mathf.Clamp(Screen.height, 360, 1080);

        RenderTexture rt = new RenderTexture(captureWidth, captureHeight, 24, RenderTextureFormat.ARGB32);
        rt.antiAliasing = 2;

        RenderTexture previousTarget = cam.targetTexture;
        RenderTexture previousActive = RenderTexture.active;

        try
        {
            cam.targetTexture = rt;
            cam.Render();

            RenderTexture.active = rt;
            ClearCapturedWinPhoto();

            capturedWinPhoto = new Texture2D(captureWidth, captureHeight, TextureFormat.RGB24, false);
            capturedWinPhoto.wrapMode = TextureWrapMode.Clamp;
            capturedWinPhoto.filterMode = FilterMode.Bilinear;
            capturedWinPhoto.ReadPixels(new Rect(0, 0, captureWidth, captureHeight), 0, 0);
            capturedWinPhoto.Apply(false, false);
        }
        finally
        {
            cam.targetTexture = previousTarget;
            RenderTexture.active = previousActive;
            rt.Release();
            Destroy(rt);
        }
    }

    private void ClearCapturedWinPhoto()
    {
        if (capturedWinPhoto != null)
        {
            Destroy(capturedWinPhoto);
            capturedWinPhoto = null;
        }
    }

    private void DisplayCapturedPhotoOnWinPanel()
    {
        if (winLevelPanel == null || capturedWinPhoto == null) return;

        Canvas.ForceUpdateCanvases();

        RectTransform targetFrame = ResolveWinPhotoFrame();
        if (targetFrame == null) return;

        EnsureWinPhotoDisplay(targetFrame);
        if (winPhotoRawImage == null) return;

        winPhotoRawImage.texture = capturedWinPhoto;
        winPhotoRawImage.color = Color.white;
        winPhotoRawImage.gameObject.SetActive(true);

        Canvas.ForceUpdateCanvases();
        ApplyAspectCropUV(winPhotoRawImage, capturedWinPhoto);
    }

    private RectTransform ResolveWinPhotoFrame()
    {
        if (winPhotoTarget != null)
        {
            return FindInnermostCardFrame(winPhotoTarget);
        }

        if (winLevelPanel == null) return null;

        RectTransform panelRt = winLevelPanel.GetComponent<RectTransform>();
        Image[] images = winLevelPanel.GetComponentsInChildren<Image>(true);

        RectTransform bestRotatedCard = null;
        float bestRotatedArea = 0f;

        RectTransform bestCard = null;
        float bestCardArea = 0f;

        for (int i = 0; i < images.Length; i++)
        {
            Image img = images[i];
            if (img == null || img.gameObject == winLevelPanel) continue;
            if (img.GetComponent<Button>() != null || img.GetComponentInParent<Button>() != null) continue;
            if (img.gameObject.name == "WinCapturedPhotoFrame" || img.gameObject.name == "WinCapturedPhoto") continue;

            RectTransform rt = img.rectTransform;
            Vector2 size = rt.rect.size;
            if (size.x < 140f || size.y < 140f) continue;

            if (panelRt != null && size.x > panelRt.rect.width * 0.72f && size.y > panelRt.rect.height * 0.72f)
            {
                continue;
            }

            float aspect = size.x / Mathf.Max(1f, size.y);
            if (aspect > 1.75f || aspect < 0.45f) continue;

            float area = size.x * size.y;
            float zAngle = Mathf.Abs(Mathf.DeltaAngle(0f, rt.localEulerAngles.z));

            if (zAngle > 0.5f && area > bestRotatedArea)
            {
                bestRotatedArea = area;
                bestRotatedCard = rt;
            }
            else if (area > bestCardArea)
            {
                bestCardArea = area;
                bestCard = rt;
            }
        }

        RectTransform chosen = bestRotatedCard != null ? bestRotatedCard : bestCard;
        winPhotoTarget = (chosen != null) ? FindInnermostCardFrame(chosen) : null;
        return winPhotoTarget;
    }

    private RectTransform FindInnermostCardFrame(RectTransform rootCard)
    {
        if (rootCard == null) return null;

        RectTransform current = rootCard;
        bool foundChildCard = true;

        while (foundChildCard)
        {
            foundChildCard = false;
            float parentArea = Mathf.Max(1f, current.rect.width * current.rect.height);

            for (int i = 0; i < current.childCount; i++)
            {
                Transform child = current.GetChild(i);
                if (child == null || !child.gameObject.activeSelf) continue;
                if (child.name == "WinCapturedPhotoFrame" || child.name == "WinCapturedPhoto") continue;
                if (child.GetComponent<Button>() != null) continue;

                Image childImg = child.GetComponent<Image>();
                if (childImg == null) continue;

                RectTransform childRt = childImg.rectTransform;
                float childArea = childRt.rect.width * childRt.rect.height;

                if (childArea >= parentArea * 0.45f && childRt.rect.width >= 120f && childRt.rect.height >= 120f)
                {
                    current = childRt;
                    foundChildCard = true;
                    break;
                }
            }
        }

        return current;
    }

    private void EnsureWinPhotoDisplay(RectTransform frameParent)
    {
        if (winPhotoRawImage == null || winPhotoContainerRect == null || winPhotoContainerRect.parent != frameParent)
        {
            Transform existing = frameParent.Find("WinCapturedPhotoFrame");
            if (existing != null)
            {
                Destroy(existing.gameObject);
            }

            GameObject frameObj = new GameObject("WinCapturedPhotoFrame", typeof(RectTransform), typeof(Image));
            frameObj.transform.SetParent(frameParent, false);

            winPhotoContainerRect = frameObj.GetComponent<RectTransform>();
            winPhotoContainerRect.anchorMin = Vector2.zero;
            winPhotoContainerRect.anchorMax = Vector2.one;
            winPhotoContainerRect.offsetMin = new Vector2(photoFramePadding.x, photoFramePadding.y);
            winPhotoContainerRect.offsetMax = new Vector2(-photoFramePadding.z, -photoFramePadding.w);
            winPhotoContainerRect.localRotation = Quaternion.identity;
            winPhotoContainerRect.localScale = Vector3.one;

            Image borderImg = frameObj.GetComponent<Image>();
            borderImg.color = photoInnerBorderColor;
            borderImg.raycastTarget = false;

            GameObject photoObj = new GameObject("WinCapturedPhoto", typeof(RectTransform), typeof(RawImage));
            photoObj.transform.SetParent(frameObj.transform, false);

            RectTransform photoRt = photoObj.GetComponent<RectTransform>();
            photoRt.anchorMin = Vector2.zero;
            photoRt.anchorMax = Vector2.one;
            photoRt.offsetMin = new Vector2(4f, 4f);
            photoRt.offsetMax = new Vector2(-4f, -4f);

            winPhotoRawImage = photoObj.GetComponent<RawImage>();
            winPhotoRawImage.raycastTarget = false;
        }

        int targetSiblingIndex = frameParent.childCount - 1;
        for (int i = 0; i < frameParent.childCount; i++)
        {
            Transform sibling = frameParent.GetChild(i);
            if (sibling != null && sibling != winPhotoContainerRect && sibling.GetComponent<Button>() != null)
            {
                targetSiblingIndex = Mathf.Max(0, i - 1);
                break;
            }
        }
        winPhotoContainerRect.SetSiblingIndex(targetSiblingIndex);
    }

    private void ApplyAspectCropUV(RawImage rawImg, Texture tex)
    {
        if (rawImg == null || tex == null || tex.height == 0) return;

        Rect rect = rawImg.rectTransform.rect;
        if (rect.width <= 1f || rect.height <= 1f)
        {
            rawImg.uvRect = new Rect(0f, 0f, 1f, 1f);
            return;
        }

        float targetAspect = rect.width / rect.height;
        float texAspect = (float)tex.width / tex.height;

        if (texAspect > targetAspect)
        {
            float normalizedWidth = targetAspect / texAspect;
            float xOffset = (1f - normalizedWidth) * 0.5f;
            rawImg.uvRect = new Rect(xOffset, 0f, normalizedWidth, 1f);
        }
        else
        {
            float normalizedHeight = texAspect / targetAspect;
            float yOffset = (1f - normalizedHeight) * 0.5f;
            rawImg.uvRect = new Rect(0f, yOffset, 1f, normalizedHeight);
        }
    }

    private void HidePowerBarUI()
    {
        JolenPowerBarUI powerBar = FindFirstObjectByType<JolenPowerBarUI>(FindObjectsInactive.Exclude);
        if (powerBar != null)
        {
            powerBar.gameObject.SetActive(false);
        }
    }

    private void ShowWinPanel()
    {
        if (SoundManager.Instance != null) SoundManager.Instance.PlayWinSound();
        HidePowerBarUI();
        if (jolenInventory != null) jolenInventory.SetUIVisible(false);
        if (JolenWind.Instance != null) JolenWind.Instance.SetUIVisible(false);
        if (JolenGroundFriction.Instance != null) JolenGroundFriction.Instance.SetUIVisible(false);
        if (JolenTutorialManager.Instance != null) JolenTutorialManager.Instance.CloseTutorialPanel();
        if (JolenEnvironmentIntroManager.Instance != null) JolenEnvironmentIntroManager.Instance.CloseIntroPanel();
        if (winLevelPanel != null) winLevelPanel.SetActive(true);
        if (gameOverPanel != null) gameOverPanel.SetActive(false);
        if (pausePanel != null) pausePanel.SetActive(false);
        SetLevelSelectVisible(false);

        DisplayCapturedPhotoOnWinPanel();

        if (powerUpSpawnRoutine != null) StopCoroutine(powerUpSpawnRoutine);
        if (activePowerUpInstance != null) Destroy(activePowerUpInstance);

        int maxLevels = (targetSpawner != null) ? targetSpawner.GetTotalLevelCount() : 6;
        if (currentLevel >= highestUnlockedLevel && currentLevel < maxLevels)
        {
            highestUnlockedLevel = currentLevel + 1;
            PlayerPrefs.SetInt("HighestUnlockedLevel", highestUnlockedLevel);
            PlayerPrefs.SetInt("Jolen_HighestUnlockedIndex", highestUnlockedLevel);
            PlayerPrefs.Save();
        }

        UpdateLevelButtonsState();
        if (nextLevelButton != null) nextLevelButton.interactable = (currentLevel < maxLevels);

        JolenLevelData currentData = ResolveLevelDataForSlot(currentLevel);
        bool isTutorial = IsTutorialSlot(currentLevel, currentData);

        if (winTitleText != null)
        {
            if (isTutorial) winTitleText.text = "TUTORIAL CLEARED!";
            else winTitleText.text = (currentLevel >= maxLevels) ? "CONGRATULATIONS!\nALL LEVELS COMPLETED!" : $"LEVEL {currentLevel - 1} CLEARED!";
        }

        if (roundScoreSummaryText != null) roundScoreSummaryText.text = $"Total Score: {currentScore}";
        if (clearTimeText != null)
        {
            if (isTutorial)
            {
                clearTimeText.text = "Tutorial Completed!";
            }
            else if (useTimeLimit)
            {
                float timeUsed = levelTimeLimit - currentCountdownTimer;
                clearTimeText.text = $"Time Used: {timeUsed:F1}s";
            }
            else
            {
                int jolensLeft = (playerShoot != null) ? playerShoot.JolensLeft : 0;
                clearTimeText.text = $"Jolens Left: {jolensLeft}";
            }
        }

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    public void PlayLevel1() => LoadSelectedLevel(1);
    public void PlayLevel2() => LoadSelectedLevel(2);
    public void PlayLevel3() => LoadSelectedLevel(3);
    public void PlayLevel4() => LoadSelectedLevel(4);
    public void PlayLevel5() => LoadSelectedLevel(5);

    private void UpdateLevelButtonsState()
    {
        if (levelButtons == null) return;
        for (int i = 0; i < levelButtons.Length; i++)
        {
            if (levelButtons[i] != null)
            {
                int levelNum = i + 1;
                JolenLevelData data = ResolveLevelDataForSlot(levelNum);
                TextMeshProUGUI btnText = levelButtons[i].GetComponentInChildren<TextMeshProUGUI>();
                if (btnText != null && data != null) btnText.text = data.levelName;
                levelButtons[i].interactable = (levelNum <= highestUnlockedLevel);
            }
        }
    }

    private void UpdateTimerUI()
    {
        JolenLevelData currentData = ResolveLevelDataForSlot(currentLevel);
        bool isTutorial = IsTutorialSlot(currentLevel, currentData);

        if (timerText != null && !isTutorial && useTimeLimit)
        {
            int seconds = Mathf.CeilToInt(currentCountdownTimer);
            if (seconds <= 5)
            {
                timerText.text = $"Time: <color=red>{seconds}s</color>";
            }
            else
            {
                timerText.text = $"Time: {seconds}s";
            }
        }
    }

    private void UpdateScoreUI()
    {
        if (scoreText != null) scoreText.text = "";
        JolenLevelData currentData = ResolveLevelDataForSlot(currentLevel);
        if (roundText != null) roundText.text = (currentData != null) ? currentData.levelName : $"Level: {currentLevel}";
        if (targetOrderText != null)
        {
            targetOrderText.text = $"Jolens in circle: {activeTargetCount}/{totalTargetCount}";
        }
    }
}