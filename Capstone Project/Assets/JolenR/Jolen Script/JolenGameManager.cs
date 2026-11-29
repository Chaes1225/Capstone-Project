using System.Collections;
using System.Collections.Generic;
using System.Reflection;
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
            NotifyLevelSelectManager("ResetProgress", null);
        }

        highestUnlockedLevel = Mathf.Max(
            0,
            Mathf.Max(
                PlayerPrefs.GetInt("HighestUnlockedLevel", 0),
                PlayerPrefs.GetInt("Jolen_HighestUnlockedIndex", 0)));

        if (playerShoot == null)
        {
            playerShoot = FindFirstObjectByType<Shoot>();
        }

        if (jolenInventory == null)
        {
            jolenInventory = FindFirstObjectByType<JolenInventory>();
        }

        if (mechanicsIntroPanel == null)
        {
            mechanicsIntroPanel = FindFirstObjectByType<JolenMechanicsIntroPanel>();
        }

        ResolveLevelSelectContainers();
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
        bool isIntroOpen = (ActiveMechanicsIntro != null && ActiveMechanicsIntro.IsIntroActive);

        if (Input.GetKeyDown(KeyCode.Escape))
        {
            bool isMainUIOpen = isLevelSelectOpen ||
                               (winLevelPanel != null && winLevelPanel.activeInHierarchy) ||
                               (gameOverPanel != null && gameOverPanel.activeInHierarchy);

            bool isTutorialActive = (JolenTutorialManager.Instance != null && JolenTutorialManager.Instance.IsTutorialActive) || isIntroOpen;

            if (!isMainUIOpen && !isTransitioning && !isTutorialActive)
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

            bool isIntroOpen = (ActiveMechanicsIntro != null && ActiveMechanicsIntro.IsIntroActive);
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

    private bool IsGameplayOrSystemUI(Transform t)
    {
        if (t == null) return true;
        if (gameplayHUDParent != null && (t == gameplayHUDParent.transform || gameplayHUDParent.transform.IsChildOf(t))) return true;
        if (winLevelPanel != null && (t == winLevelPanel.transform || winLevelPanel.transform.IsChildOf(t))) return true;
        if (gameOverPanel != null && (t == gameOverPanel.transform || gameOverPanel.transform.IsChildOf(t))) return true;
        if (pausePanel != null && (t == pausePanel.transform || pausePanel.transform.IsChildOf(t))) return true;

        string lower = t.name.ToLowerInvariant();
        return lower.Contains("tutorial") || lower.Contains("mechanicsintro");
    }

    private void AddContainerUnique(GameObject go)
    {
        if (go == null || !go.scene.IsValid()) return;
        if (IsGameplayOrSystemUI(go.transform)) return;

        if (!resolvedLevelSelectContainers.Contains(go))
        {
            resolvedLevelSelectContainers.Add(go);
        }
    }

    private void AddTopUIContainerFor(Transform leaf)
    {
        if (leaf == null) return;

        Transform current = leaf;
        Transform topContainer = null;

        while (current.parent != null)
        {
            Transform parent = current.parent;
            if (parent.GetComponent<Canvas>() != null)
            {
                bool isSharedCanvas = IsGameplayOrSystemUI(parent);
                topContainer = isSharedCanvas ? current : parent;
                break;
            }

            topContainer = current;
            current = parent;
        }

        if (topContainer != null)
        {
            AddContainerUnique(topContainer.gameObject);
        }
    }

    private void ResolveLevelSelectContainers()
    {
        resolvedLevelSelectContainers.Clear();

        // 1. Direct Inspector reference on JolenGameManager
        if (levelSelectPanel != null && levelSelectPanel.scene.IsValid())
        {
            AddContainerUnique(levelSelectPanel);
        }

        // 2. Buttons assigned on JolenGameManager
        if (levelButtons != null)
        {
            for (int i = 0; i < levelButtons.Length; i++)
            {
                if (levelButtons[i] != null)
                {
                    AddTopUIContainerFor(levelButtons[i].transform);
                }
            }
        }

        // 3. Any scene Button whose Inspector OnClick() calls PlayTutorial / PlayLevel1-5 / LoadSelectedLevel / OnLevelButtonClicked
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
                    AddTopUIContainerFor(btn.transform);
                    break;
                }
            }
        }
    }

    private void NotifyLevelSelectManager(string methodName, object arg)
    {
        MonoBehaviour[] allBehaviours = FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < allBehaviours.Length; i++)
        {
            MonoBehaviour mb = allBehaviours[i];
            if (mb == null) continue;

            string typeName = mb.GetType().Name;
            if (typeName != "JolenLevelSelectManager" && typeName != "LevelSelectManager") continue;

            MethodInfo m = mb.GetType().GetMethod(methodName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (m != null)
            {
                m.Invoke(mb, arg != null ? new object[] { arg } : null);
            }
        }
    }

    private void SetLevelSelectUIVisible(bool visible)
    {
        isLevelSelectOpen = visible;

        if (resolvedLevelSelectContainers.Count == 0)
        {
            ResolveLevelSelectContainers();
        }

        for (int i = 0; i < resolvedLevelSelectContainers.Count; i++)
        {
            if (resolvedLevelSelectContainers[i] != null)
            {
                resolvedLevelSelectContainers[i].SetActive(visible);
            }
        }

        NotifyLevelSelectManager("SetMenuVisible", visible);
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

        if (targetSpawner != null) targetSpawner.SetupLevel(levelNumber);

        JolenLevelData levelData = (targetSpawner != null) ? targetSpawner.GetCurrentLevelData(levelNumber) : null;
        bool isTutorial = IsTutorialLevel(levelData);

        if (isTutorial)
        {
            isTimerRunning = false;
            if (timerText != null) timerText.gameObject.SetActive(false);

            if (ActiveMechanicsIntro != null)
            {
                ActiveMechanicsIntro.CloseIntroPanel();
            }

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
        }

        if (JolenGroundFriction.Instance != null)
        {
            JolenGroundFriction.Instance.SetUIVisible(true);
            JolenGroundFriction.Instance.SetupForLevel(levelData);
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
            playerShoot.FaceNearestTarget();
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

        NotifyLevelSelectManager("UnlockButtonIndexInstance", highestUnlockedLevel);
    }

    [ContextMenu("Reset Level Progress")]
    public void ResetLevelProgress()
    {
        highestUnlockedLevel = 0;
        PlayerPrefs.SetInt("HighestUnlockedLevel", 0);
        PlayerPrefs.SetInt("Jolen_HighestUnlockedIndex", 0);
        PlayerPrefs.Save();

        NotifyLevelSelectManager("ResetProgress", null);
        UpdateLevelButtonsState();
    }

    private void UpdateLevelButtonsState()
    {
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

        NotifyLevelSelectManager("UnlockButtonIndexInstance", highestUnlockedLevel);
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