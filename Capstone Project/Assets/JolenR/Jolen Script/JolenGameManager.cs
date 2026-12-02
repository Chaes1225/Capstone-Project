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
    [SerializeField] private bool keepPreplacedTargets = true;
    [SerializeField] private TargetSpawner targetSpawner;
    [SerializeField] private Shoot playerShoot;
    [SerializeField] private JolenTargetOrderUI targetOrderUI;
    [SerializeField] private JolenInventory jolenInventory;
    [SerializeField] private JolenMechanicsIntroPanel mechanicsIntroPanel;

    // 0 = Tutorial (Element 0), 1 = Level 1 (Element 1), ..., 5 = Level 5 (Element 5)
    private static int currentLevel = 0;
    private static int highestUnlockedLevel = 0;
    private static int currentScore = 0;

    private int activeTargetCount = 0;
    private int totalTargetCount = 0;
    private int knocksThisShot = 0;
    private bool isTransitioning = false;
    private bool isPaused = false;
    private bool isLevelSelectOpen = true;

    private readonly List<GameObject> resolvedLevelSelectContainers = new List<GameObject>();
    private readonly List<TargetJolen> preplacedSceneTargets = new List<TargetJolen>();

    public bool IsRoundEnding => isTransitioning || activeTargetCount <= 0;

    private JolenMechanicsIntroPanel ActiveMechanicsIntro =>
        mechanicsIntroPanel != null ? mechanicsIntroPanel : JolenMechanicsIntroPanel.Instance;

    private bool IsTutorialLevel(JolenLevelData data)
    {
        if (currentLevel == 0) return true;
        if (data != null && !string.IsNullOrEmpty(data.levelName) && data.levelName.ToLower().Contains("tutorial"))
        {
            return true;
        }
        return false;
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

    private void LateUpdate()
    {
        if (!isLevelSelectHidden) return;

        for (int i = 0; i < levelSelectPanels.Count; i++)
        {
            if (levelSelectPanels[i] != null && levelSelectPanels[i].activeSelf)
            {
                levelSelectPanels[i].SetActive(false);
            }
        }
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

        if (!PlayerPrefs.HasKey("HighestUnlockedLevel") && !PlayerPrefs.HasKey("Jolen_HighestUnlockedIndex"))
        {
            PlayerPrefs.SetInt("HighestUnlockedLevel", 0);
            PlayerPrefs.SetInt("Jolen_HighestUnlockedIndex", 0);
            PlayerPrefs.Save();
            NotifyAllLevelSelectManagersReset();
        }

        highestUnlockedLevel = Mathf.Max(
            0,
            Mathf.Max(
                PlayerPrefs.GetInt("HighestUnlockedLevel", 0),
                PlayerPrefs.GetInt("Jolen_HighestUnlockedIndex", 0)));

        CachePreplacedSceneTargets();
        ResolveDependencies();
        ResolveLevelSelectContainers();
    }

    private void CachePreplacedSceneTargets()
    {
        preplacedSceneTargets.Clear();
        TargetJolen[] found = FindObjectsByType<TargetJolen>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < found.Length; i++)
        {
            if (found[i] != null && found[i].gameObject.scene.IsValid())
            {
                preplacedSceneTargets.Add(found[i]);
            }
        }
    }

    private void ResolveDependencies()
    {
        if (targetSpawner == null)
        {
            targetSpawner = FindFirstObjectByType<TargetSpawner>(FindObjectsInactive.Include);
        }

        if (playerShoot == null)
        {
            playerShoot = FindFirstObjectByType<Shoot>(FindObjectsInactive.Include);
        }

        if (targetOrderUI == null)
        {
            targetOrderUI = FindFirstObjectByType<JolenTargetOrderUI>(FindObjectsInactive.Include);
        }

        if (jolenInventory == null)
        {
            jolenInventory = FindFirstObjectByType<JolenInventory>(FindObjectsInactive.Include);
        }

        if (mechanicsIntroPanel == null)
        {
            mechanicsIntroPanel = FindFirstObjectByType<JolenMechanicsIntroPanel>(FindObjectsInactive.Include);
        }

        EnsureEnvironmentIntroManager();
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

            int retryLevel = PlayerPrefs.GetInt("LastActiveLevel", 0);
            LoadSelectedLevel(retryLevel);
        }
        else
        {
            OpenLevelSelectMenu();
        }
    }

    private void Update()
    {
        bool isIntroOpen = (ActiveMechanicsIntro != null && ActiveMechanicsIntro.IsIntroActive) ||
                           (JolenEnvironmentIntroManager.Instance != null && JolenEnvironmentIntroManager.Instance.IsIntroActive);

        if (Input.GetKeyDown(KeyCode.Escape))
        {
            bool isMainUIOpen = isLevelSelectOpen ||
                               (winLevelPanel != null && winLevelPanel.activeInHierarchy) ||
                               (gameOverPanel != null && gameOverPanel.activeInHierarchy);

            bool isTutorialActive = (JolenTutorialManager.Instance != null && JolenTutorialManager.Instance.IsTutorialActive) || isIntroOpen;

            if (!isMainUIOpen && !isTransitioning && !isTutorialActive && !isIntroActive)
            {
                if (isPaused) ResumeGame();
                else PauseGame();
            }
        }

        if (isTimerRunning && !isTransitioning && !isPaused && !isIntroOpen && currentLevel > 0)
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
        bool isTutorialOpen = (JolenTutorialManager.Instance != null && JolenTutorialManager.Instance.IsTutorialActive);

        if (!isLevelSelectOpen || isTutorialOpen || JolenLevelSelectManager.MenuDismissedForGameplay)
        {
            if (levelSelectPanel != null && levelSelectPanel.scene.IsValid() && levelSelectPanel.activeSelf)
            {
                levelSelectPanel.SetActive(false);
            }

            for (int i = 0; i < resolvedLevelSelectContainers.Count; i++)
            {
                GameObject panel = resolvedLevelSelectContainers[i];
                if (panel != null && panel.activeSelf)
                {
                    panel.SetActive(false);
                }
            }

            bool isEndOrPausePanelOpen =
                (winLevelPanel != null && winLevelPanel.activeInHierarchy) ||
                (gameOverPanel != null && gameOverPanel.activeInHierarchy) ||
                (pausePanel != null && pausePanel.activeInHierarchy);

            if (!isPaused && !isTransitioning && !isEndOrPausePanelOpen && Time.timeScale == 0f)
            {
                Time.timeScale = 1.0f;
                Time.fixedDeltaTime = 0.02f;
            }
        }
    }

    private void ActivatePreplacedTargets()
    {
        int alreadyActiveCount = 0;
        List<TargetJolen> newlyActivated = new List<TargetJolen>();

        for (int i = 0; i < preplacedSceneTargets.Count; i++)
        {
            TargetJolen target = preplacedSceneTargets[i];
            if (target == null) continue;

            if (target.gameObject.activeInHierarchy)
            {
                alreadyActiveCount++;
            }
            else
            {
                Transform parent = target.transform.parent;
                if (parent != null && !parent.gameObject.activeSelf && parent.name == "Jolens")
                {
                    parent.gameObject.SetActive(true);
                }

                if (!target.gameObject.activeSelf)
                {
                    target.gameObject.SetActive(true);
                }

                if (target.gameObject.activeInHierarchy)
                {
                    newlyActivated.Add(target);
                }
            }
        }

        // Preserve count for targets whose Start/OnEnable already ran; newly activated ones will call RegisterTarget()
        activeTargetCount = alreadyActiveCount;
        totalTargetCount = alreadyActiveCount;
    }

    private void ActivateGameplayCameraAndAim()
    {
        GameObject mainVcam = GameObject.Find("Virtual Camera");
        if (mainVcam != null && !mainVcam.activeSelf)
        {
            mainVcam.SetActive(true);
        }

        GameObject menuVcam = GameObject.Find("Virtual Camera (1)");
        if (menuVcam != null && menuVcam.activeSelf)
        {
            menuVcam.SetActive(false);
        }

        if (playerShoot != null)
        {
            if (!playerShoot.gameObject.activeSelf) playerShoot.gameObject.SetActive(true);
            playerShoot.enabled = true;
            playerShoot.FaceNearestTarget();

            TargetJolen[] spawnedTargets = FindObjectsByType<TargetJolen>(FindObjectsSortMode.None);
            if (spawnedTargets.Length == 0)
            {
                GameObject circleObj = GameObject.Find("TargetCircle");
                if (circleObj != null)
                {
                    Vector3 flatDir = circleObj.transform.position - playerShoot.transform.position;
                    flatDir.y = 0f;
                    if (flatDir.sqrMagnitude > 0.001f)
                    {
                        playerShoot.transform.rotation = Quaternion.LookRotation(flatDir.normalized);
                    }
                }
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

            bool isIntroOpen = (ActiveMechanicsIntro != null && ActiveMechanicsIntro.IsIntroActive) ||
                               (JolenEnvironmentIntroManager.Instance != null && JolenEnvironmentIntroManager.Instance.IsIntroActive);
            if (!isTimerRunning || isPaused || isTransitioning || isIntroOpen) continue;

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
        if (ActiveMechanicsIntro != null && ActiveMechanicsIntro.IsIntroActive) return;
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

    private void AddContainerDirect(GameObject go)
    {
        if (go == null) return;

        GameObject target = go;
        if (!target.scene.IsValid())
        {
            target = GameObject.Find(go.name);
        }

        if (target == null || !target.scene.IsValid()) return;
        if (target.GetComponent<Canvas>() != null) return;
        if (gameplayHUDParent != null && target == gameplayHUDParent) return;
        if (winLevelPanel != null && target == winLevelPanel) return;
        if (gameOverPanel != null && target == gameOverPanel) return;
        if (pausePanel != null && target == pausePanel) return;

        if (!resolvedLevelSelectContainers.Contains(target))
        {
            resolvedLevelSelectContainers.Add(target);
        }
    }

    private void AddPanelDirectlyBelowCanvas(Transform leaf)
    {
        if (leaf == null) return;

        Transform current = leaf;
        while (current.parent != null)
        {
            if (current.parent.GetComponent<Canvas>() != null)
            {
                AddContainerDirect(current.gameObject);
                return;
            }
            current = current.parent;
        }
    }

    private void ResolveLevelSelectContainers()
    {
        resolvedLevelSelectContainers.Clear();

        if (levelSelectPanel != null)
        {
            AddContainerDirect(levelSelectPanel);
        }

        if (levelButtons != null)
        {
            for (int i = 0; i < levelButtons.Length; i++)
            {
                if (levelButtons[i] != null)
                {
                    AddPanelDirectlyBelowCanvas(levelButtons[i].transform);
                }
            }
        }

        JolenLevelSelectManager[] managers = FindObjectsByType<JolenLevelSelectManager>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < managers.Length; i++)
        {
            if (managers[i] == null) continue;
            AddContainerDirect(managers[i].GetLevelSelectRoot());
            if (managers[i].GetComponent<RectTransform>() != null)
            {
                AddContainerDirect(managers[i].gameObject);
            }
        }
    }

    private void NotifyAllLevelSelectManagersVisible(bool visible)
    {
        JolenLevelSelectManager[] managers = FindObjectsByType<JolenLevelSelectManager>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < managers.Length; i++)
        {
            if (managers[i] != null)
            {
                managers[i].SetMenuVisible(visible);
            }
        }
    }

    private void NotifyAllLevelSelectManagersUnlock(int index)
    {
        JolenLevelSelectManager[] managers = FindObjectsByType<JolenLevelSelectManager>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < managers.Length; i++)
        {
            if (managers[i] != null)
            {
                managers[i].UnlockButtonIndexInstance(index);
            }
        }
    }

    private void NotifyAllLevelSelectManagersReset()
    {
        JolenLevelSelectManager[] managers = FindObjectsByType<JolenLevelSelectManager>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < managers.Length; i++)
        {
            if (managers[i] != null)
            {
                managers[i].ResetProgress();
            }
        }
    }

    private void SetLevelSelectUIVisible(bool visible)
    {
        isLevelSelectOpen = visible;
        JolenLevelSelectManager.MenuDismissedForGameplay = !visible;

        if (resolvedLevelSelectContainers.Count == 0)
        {
            ResolveLevelSelectContainers();
        }

        if (levelSelectPanel != null && levelSelectPanel.scene.IsValid())
        {
            levelSelectPanel.SetActive(visible);
        }

        for (int i = 0; i < resolvedLevelSelectContainers.Count; i++)
        {
            if (resolvedLevelSelectContainers[i] != null)
            {
                resolvedLevelSelectContainers[i].SetActive(visible);
            }
        }

        NotifyAllLevelSelectManagersVisible(visible);
    }

    public void LoadSelectedLevel(int levelNumber)
    {
        if (levelNumber > highestUnlockedLevel) return;

        ResolveDependencies();
        JolenLevelSelectManager.MenuDismissedForGameplay = true;

        Time.timeScale = 1.0f;
        Time.fixedDeltaTime = 0.02f;

        if (SoundManager.Instance != null)
        {
            SoundManager.Instance.MuteBGM(false);
            SoundManager.Instance.PauseAllSounds(false);
        }

        isPaused = false;
        currentLevel = levelNumber;
        knocksThisShot = 0;
        isTransitioning = false;
        currentScore = 0;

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
        SetLevelSelectUIVisible(false);

        if (gameplayHUDParent != null) gameplayHUDParent.SetActive(true);
        if (jolenInventory != null) jolenInventory.SetUIVisible(true);
        if (JolenWind.Instance != null) JolenWind.Instance.SetUIVisible(true);

        if (playerShoot != null) playerShoot.ResetToOrigin();

        bool hasPreplacedTargets = keepPreplacedTargets && preplacedSceneTargets.Count > 0;
        if (hasPreplacedTargets)
        {
            ActivatePreplacedTargets();
        }
        else
        {
            activeTargetCount = 0;
            totalTargetCount = 0;
            if (targetSpawner != null) targetSpawner.SetupLevel(levelNumber);
        }

        JolenLevelData levelData = (targetSpawner != null) ? targetSpawner.GetCurrentLevelData(levelNumber) : null;
        bool isTutorial = IsTutorialLevel(levelData);

        if (JolenGroundFriction.Instance != null)
        {
            JolenGroundFriction.Instance.SetUIVisible(true);
            JolenGroundFriction.Instance.SetupForLevel(levelData);
        }

        JolenEnvironmentIntroManager introManager = EnsureEnvironmentIntroManager();

        if (isTutorial)
        {
            isTimerRunning = false;
            if (timerText != null) timerText.gameObject.SetActive(false);

            if (ActiveMechanicsIntro != null) ActiveMechanicsIntro.CloseIntroPanel();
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

            isTimerRunning = useTimeLimit;
            if (timerText != null) timerText.gameObject.SetActive(useTimeLimit);
            if (useTimeLimit) powerUpSpawnRoutine = StartCoroutine(PowerUpSpawnLoop());

            if (introManager != null && introManager.ShouldShowForLevel(levelNumber, levelData))
            {
                introManager.OpenIntroPanel();
            }
            else if (introManager != null)
            {
                introManager.CloseIntroPanel();
            }
        }

        if (!isTutorial && ActiveMechanicsIntro != null)
        {
            ActiveMechanicsIntro.TryOpenForLevel(currentLevel, levelData);
        }

        levelTimeLimit = (levelData != null && !isTutorial) ? levelData.timeLimitSeconds : 15f;
        if (isTutorial) levelTimeLimit = 999999f;

        currentCountdownTimer = levelTimeLimit;

        if (playerShoot != null)
        {
            bool loseRule = (levelData == null || levelData.loseJolenOnMiss) && !isTutorial;
            playerShoot.SetLoseJolenOnMiss(loseRule);
            playerShoot.ResetWeightPenaltyCompletely();
        }

        ActivateGameplayCameraAndAim();

        if (playerShoot != null)
        {
            playerShoot.TriggerRoundOverview();
        }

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
        if (currentLevel < GetLastLevelNumber()) LoadSelectedLevel(currentLevel + 1);
    }

    public void OpenLevelSelectMenu()
    {
        isPaused = false;
        isTimerRunning = false;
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

        if (gameplayHUDParent != null) gameplayHUDParent.SetActive(false);
        if (jolenInventory != null) jolenInventory.SetUIVisible(false);
        if (JolenWind.Instance != null) JolenWind.Instance.SetUIVisible(false);
        if (JolenGroundFriction.Instance != null) JolenGroundFriction.Instance.SetUIVisible(false);
        if (JolenTutorialManager.Instance != null) JolenTutorialManager.Instance.CloseTutorialPanel();
        if (ActiveMechanicsIntro != null) ActiveMechanicsIntro.CloseIntroPanel();
        if (JolenEnvironmentIntroManager.Instance != null) JolenEnvironmentIntroManager.Instance.CloseIntroPanel();

        if (playerShoot != null) playerShoot.ResetToOrigin();
        if (JolenWind.Instance != null) JolenWind.Instance.Clear();
        if (winLevelPanel != null) winLevelPanel.SetActive(false);
        if (gameOverPanel != null) gameOverPanel.SetActive(false);
        if (pausePanel != null) pausePanel.SetActive(false);
        SetLevelSelectUIVisible(true);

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

        JolenLevelData currentData = (targetSpawner != null) ? targetSpawner.GetCurrentLevelData(currentLevel) : null;
        if (IsTutorialLevel(currentData) && JolenTutorialManager.Instance != null)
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
        JolenLevelData currentData = (targetSpawner != null) ? targetSpawner.GetCurrentLevelData(currentLevel) : null;
        if (IsTutorialLevel(currentData)) return;

        isTransitioning = true;
        isTimerRunning = false;
        Time.timeScale = 0f;
        if (powerUpSpawnRoutine != null) StopCoroutine(powerUpSpawnRoutine);
        if (activePowerUpInstance != null) Destroy(activePowerUpInstance);

        if (SoundManager.Instance != null) SoundManager.Instance.PlayFailSound();
        if (jolenInventory != null) jolenInventory.SetUIVisible(false);
        if (JolenWind.Instance != null) JolenWind.Instance.SetUIVisible(false);
        if (JolenGroundFriction.Instance != null) JolenGroundFriction.Instance.SetUIVisible(false);
        if (JolenTutorialManager.Instance != null) JolenTutorialManager.Instance.CloseTutorialPanel();
        if (ActiveMechanicsIntro != null) ActiveMechanicsIntro.CloseIntroPanel();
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
        yield return new WaitForSecondsRealtime(slowMoDuration);
        Time.timeScale = 1.0f;
        Time.fixedDeltaTime = 0.02f;
        ShowWinPanel();
    }

    private void ShowWinPanel()
    {
        if (SoundManager.Instance != null) SoundManager.Instance.PlayWinSound();
        if (jolenInventory != null) jolenInventory.SetUIVisible(false);
        if (JolenWind.Instance != null) JolenWind.Instance.SetUIVisible(false);
        if (JolenGroundFriction.Instance != null) JolenGroundFriction.Instance.SetUIVisible(false);
        if (JolenTutorialManager.Instance != null) JolenTutorialManager.Instance.CloseTutorialPanel();
        if (ActiveMechanicsIntro != null) ActiveMechanicsIntro.CloseIntroPanel();
        if (JolenEnvironmentIntroManager.Instance != null) JolenEnvironmentIntroManager.Instance.CloseIntroPanel();
        if (winLevelPanel != null) winLevelPanel.SetActive(true);
        if (gameOverPanel != null) gameOverPanel.SetActive(false);
        if (pausePanel != null) pausePanel.SetActive(false);
        SetLevelSelectUIVisible(false);

        if (powerUpSpawnRoutine != null) StopCoroutine(powerUpSpawnRoutine);
        if (activePowerUpInstance != null) Destroy(activePowerUpInstance);

        int maxLevels = GetLastLevelNumber();
        if (currentLevel >= highestUnlockedLevel && currentLevel < maxLevels)
        {
            highestUnlockedLevel = currentLevel + 1;
            SaveUnlockProgress();
        }

        LevelSelectManager.UnlockButtonIndex(highestUnlockedLevel);

        UpdateLevelButtonsState();
        if (nextLevelButton != null) nextLevelButton.interactable = (currentLevel < maxLevels);

        JolenLevelData currentData = (targetSpawner != null) ? targetSpawner.GetCurrentLevelData(currentLevel) : null;
        bool isTutorial = IsTutorialLevel(currentData);

        if (winTitleText != null)
        {
            if (isTutorial) winTitleText.text = "TUTORIAL CLEARED!";
            else winTitleText.text = (currentLevel >= maxLevels) ? "CONGRATULATIONS!\nALL LEVELS COMPLETED!" : $"LEVEL {currentLevel} CLEARED!";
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

    public void PlayTutorial() => LoadSelectedLevel(0);
    public void PlayLevel1() => LoadSelectedLevel(1);
    public void PlayLevel2() => LoadSelectedLevel(2);
    public void PlayLevel3() => LoadSelectedLevel(3);
    public void PlayLevel4() => LoadSelectedLevel(4);
    public void PlayLevel5() => LoadSelectedLevel(5);

    private int GetLastLevelNumber()
    {
        return (targetSpawner != null) ? targetSpawner.GetHighestLevelNumber() : 5;
    }

    private void SaveUnlockProgress()
    {
        PlayerPrefs.SetInt("HighestUnlockedLevel", highestUnlockedLevel);
        PlayerPrefs.SetInt("Jolen_HighestUnlockedIndex", highestUnlockedLevel);
        PlayerPrefs.Save();

        NotifyAllLevelSelectManagersUnlock(highestUnlockedLevel);
    }

    [ContextMenu("Reset Level Progress")]
    public void ResetLevelProgress()
    {
        highestUnlockedLevel = 0;
        PlayerPrefs.SetInt("HighestUnlockedLevel", 0);
        PlayerPrefs.SetInt("Jolen_HighestUnlockedIndex", 0);
        PlayerPrefs.Save();

        NotifyAllLevelSelectManagersReset();
        UpdateLevelButtonsState();
    }

    private void UpdateLevelButtonsState()
    {
        LevelSelectManager.UnlockButtonIndex(highestUnlockedLevel);

        if (levelButtons == null) return;
        for (int i = 0; i < levelButtons.Length; i++)
        {
            if (levelButtons[i] != null)
            {
                int levelNum = i;
                JolenLevelData data = (targetSpawner != null) ? targetSpawner.GetCurrentLevelData(levelNum) : null;
                TextMeshProUGUI btnText = levelButtons[i].GetComponentInChildren<TextMeshProUGUI>();
                if (btnText != null && data != null) btnText.text = data.levelName;
                levelButtons[i].interactable = (levelNum <= highestUnlockedLevel);
            }
        }

        NotifyAllLevelSelectManagersUnlock(highestUnlockedLevel);
    }

    private void UpdateTimerUI()
    {
        if (timerText != null && currentLevel > 0 && useTimeLimit)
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
        JolenLevelData currentData = (targetSpawner != null) ? targetSpawner.GetCurrentLevelData(currentLevel) : null;
        if (roundText != null) roundText.text = (currentData != null) ? currentData.levelName : $"Level: {currentLevel}";
        if (targetOrderText != null)
        {
            targetOrderText.text = $"Jolens in circle: {activeTargetCount}/{totalTargetCount}";
        }
    }
}