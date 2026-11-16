using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using TMPro;

public class JolenGameManager : MonoBehaviour
{
    public static JolenGameManager Instance { get; private set; }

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
    [SerializeField] private GameObject tutorialOverlayPanel;

    [Header("Win Panel UI & Buttons")]
    [SerializeField] private TextMeshProUGUI winTitleText;
    [SerializeField] private TextMeshProUGUI roundScoreSummaryText;
    [SerializeField] private TextMeshProUGUI clearTimeText;
    [SerializeField] private Button nextLevelButton;

    [Header("Countdown Timer Settings")]
    private float levelTimeLimit = 15f;
    private float currentCountdownTimer = 15f;
    private bool isTimerRunning = false;

    [Header("Recurring Power-Up Settings")]
    [SerializeField] private GameObject timePowerUpPrefab;
    [SerializeField] private Transform mapBoundaryTransform;
    [SerializeField] private float spawnHeight = 0.5f;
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

    private static int currentLevel = 1;
    private static int highestUnlockedLevel = 1;
    private static int currentScore = 0;

    private int activeTargetCount = 0;
    private int currentRequiredIndex = 1;
    private bool isTransitioning = false;
    private bool isPaused = false;
    private bool isTutorialActive = false;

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
        AudioListener.pause = false;

        highestUnlockedLevel = PlayerPrefs.GetInt("HighestUnlockedLevel", 1);

        if (playerShoot == null)
        {
            playerShoot = FindFirstObjectByType<Shoot>();
        }
    }

    private void Start()
    {
        AudioListener.pause = false;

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
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            bool isMainUIOpen = (levelSelectPanel != null && levelSelectPanel.activeInHierarchy) ||
                               (winLevelPanel != null && winLevelPanel.activeInHierarchy) ||
                               (gameOverPanel != null && gameOverPanel.activeInHierarchy);

            if (!isMainUIOpen && !isTransitioning && !isTutorialActive)
            {
                if (isPaused) ResumeGame();
                else PauseGame();
            }
        }

        if (isTimerRunning && !isTransitioning && !isPaused && !isTutorialActive && currentLevel > 1)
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

        // Kung nakuha ang power-up, burahin agad ang reference para makapag-spawn ulit mamaya
        if (activePowerUpInstance != null)
        {
            Destroy(activePowerUpInstance);
            activePowerUpInstance = null;
        }
    }

    // Coroutine para mag-spawn tuwing bawat 10 seconds at mawawala pagkalipas ng 8 seconds
    private IEnumerator PowerUpSpawnLoop()
    {
        while (isTimerRunning)
        {
            // Maghintay ng 10 segundo bago mag-spawn
            yield return new WaitForSeconds(10f);

            if (!isTimerRunning || isPaused || isTransitioning) continue;

            // Kung may lumang active power-up pa, burahin muna bago mag-spawn ng bago
            if (activePowerUpInstance != null)
            {
                Destroy(activePowerUpInstance);
                activePowerUpInstance = null;
            }

            if (timePowerUpPrefab != null)
            {
                Vector3 spawnPos;

                if (mapBoundaryTransform != null)
                {
                    Collider boundaryCol = mapBoundaryTransform.GetComponent<Collider>();
                    if (boundaryCol != null)
                    {
                        Bounds bounds = boundaryCol.bounds;
                        float randomX = Random.Range(bounds.min.x + 1.5f, bounds.max.x - 1.5f);
                        float randomZ = Random.Range(bounds.min.z + 1.5f, bounds.max.z - 1.5f);
                        spawnPos = new Vector3(randomX, spawnHeight, randomZ);
                    }
                    else
                    {
                        Vector3 centerPos = mapBoundaryTransform.position;
                        float randomX = Random.Range(-3.5f, 3.5f);
                        float randomZ = Random.Range(-3.5f, 3.5f);
                        spawnPos = new Vector3(centerPos.x + randomX, spawnHeight, centerPos.z + randomZ);
                    }
                }
                else
                {
                    spawnPos = new Vector3(0f, spawnHeight, 5f);
                }

                // I-spawn ang power-up
                activePowerUpInstance = Instantiate(timePowerUpPrefab, spawnPos, Quaternion.identity);
                Debug.Log($"Power-Up spawned at: {spawnPos}");

                // Hintayin ang 8 segundo para kusang mawala kung hindi nakuha
                float elapsed = 0f;
                while (elapsed < 8f)
                {
                    if (activePowerUpInstance == null) break; // Kung sakaling nakuha na ng player
                    elapsed += Time.deltaTime;
                    yield return null;
                }

                // Kung lumipas na ang 8 seconds at hindi pa rin nakukuha, burahin na sa mapa
                if (activePowerUpInstance != null)
                {
                    Destroy(activePowerUpInstance);
                    activePowerUpInstance = null;
                    Debug.Log("Power-Up expired and destroyed.");
                }
            }
        }
    }

    public void PauseGame()
    {
        if (isTutorialActive) return;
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
        AudioListener.pause = false;
        if (SoundManager.Instance != null) SoundManager.Instance.PauseAllSounds(false);
        SceneManager.LoadScene("PLAZA HUB");
    }

    public void LoadSelectedLevel(int levelNumber)
    {
        if (levelNumber > highestUnlockedLevel) return;

        Time.timeScale = 1.0f;
        Time.fixedDeltaTime = 0.02f;
        AudioListener.pause = false;
        if (SoundManager.Instance != null) SoundManager.Instance.PauseAllSounds(false);

        isPaused = false;
        currentLevel = levelNumber;
        currentRequiredIndex = 1;
        activeTargetCount = 0;
        isTransitioning = false;
        currentScore = 0;

        // Ihinto ang lumang power-up routine kung meron man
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
        if (levelSelectPanel != null) levelSelectPanel.SetActive(false);

        if (playerShoot != null) playerShoot.ResetToOrigin();

        if (currentLevel == 1)
        {
            isTimerRunning = false;
            if (tutorialOverlayPanel != null) tutorialOverlayPanel.SetActive(false);
            if (timerText != null) timerText.gameObject.SetActive(false);
        }
        else
        {
            isTimerRunning = true;
            if (timerText != null) timerText.gameObject.SetActive(true);

            // Simulan ang paulit-ulit na pag-spawn ng power-up para sa mga timed levels
            powerUpSpawnRoutine = StartCoroutine(PowerUpSpawnLoop());
        }

        if (targetSpawner != null) targetSpawner.SetupLevel(levelNumber);

        JolenLevelData levelData = (targetSpawner != null) ? targetSpawner.GetCurrentLevelData(levelNumber) : null;
        levelTimeLimit = (levelData != null && currentLevel > 1) ? levelData.timeLimitSeconds : 15f;
        if (currentLevel == 1) levelTimeLimit = 999999f;

        currentCountdownTimer = levelTimeLimit;

        if (playerShoot != null)
        {
            playerShoot.OnTargetHitSuccess();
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
        AudioListener.pause = false;
        if (SoundManager.Instance != null) SoundManager.Instance.PauseAllSounds(false);

        PlayerPrefs.SetInt("IsRetrying", 1);
        PlayerPrefs.SetInt("LastActiveLevel", currentLevel);
        PlayerPrefs.Save();

        Scene activeScene = SceneManager.GetActiveScene();
        SceneManager.LoadScene(activeScene.name);
    }

    public void PlayNextLevel()
    {
        int maxLevels = (targetSpawner != null) ? targetSpawner.GetTotalLevelCount() : 5;
        if (currentLevel < maxLevels) LoadSelectedLevel(currentLevel + 1);
    }

    public void OpenLevelSelectMenu()
    {
        isPaused = false;
        isTimerRunning = false;
        isTutorialActive = false;
        Time.timeScale = 0f;
        AudioListener.pause = false;
        if (SoundManager.Instance != null) SoundManager.Instance.PauseAllSounds(false);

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

        if (playerShoot != null) playerShoot.ResetToOrigin();
        if (winLevelPanel != null) winLevelPanel.SetActive(false);
        if (gameOverPanel != null) gameOverPanel.SetActive(false);
        if (pausePanel != null) pausePanel.SetActive(false);
        if (levelSelectPanel != null) levelSelectPanel.SetActive(true);

        UpdateLevelButtonsState();
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    public int GetCurrentRequiredIndex() => currentRequiredIndex;

    public void RegisterTarget() => activeTargetCount++;

    public void AddScore(int points)
    {
        currentScore += points;
        UpdateScoreUI();
    }

    public void TargetDestroyed(int points)
    {
        currentScore += points;
        activeTargetCount--;
        currentRequiredIndex++;

        if (SoundManager.Instance != null) SoundManager.Instance.PlayHitTargetSound();
        if (targetOrderUI != null) targetOrderUI.UpdateActiveHighlight(currentRequiredIndex);
        if (targetSpawner != null) targetSpawner.UpdateWorldTargetIndicator(currentRequiredIndex);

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
        if (currentLevel == 1) return;
        isTransitioning = true;
        isTimerRunning = false;
        Time.timeScale = 0f;
        if (powerUpSpawnRoutine != null) StopCoroutine(powerUpSpawnRoutine);
        if (activePowerUpInstance != null) Destroy(activePowerUpInstance);

        if (SoundManager.Instance != null) SoundManager.Instance.PlayFailSound();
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
        if (winLevelPanel != null) winLevelPanel.SetActive(true);
        if (gameOverPanel != null) gameOverPanel.SetActive(false);
        if (pausePanel != null) pausePanel.SetActive(false);
        if (levelSelectPanel != null) levelSelectPanel.SetActive(false);

        if (powerUpSpawnRoutine != null) StopCoroutine(powerUpSpawnRoutine);
        if (activePowerUpInstance != null) Destroy(activePowerUpInstance);

        int maxLevels = (targetSpawner != null) ? targetSpawner.GetTotalLevelCount() : 5;
        if (currentLevel >= highestUnlockedLevel && currentLevel < maxLevels)
        {
            highestUnlockedLevel = currentLevel + 1;
            PlayerPrefs.SetInt("HighestUnlockedLevel", highestUnlockedLevel);
            PlayerPrefs.Save();
        }

        UpdateLevelButtonsState();
        if (nextLevelButton != null) nextLevelButton.interactable = (currentLevel < maxLevels);
        if (winTitleText != null) winTitleText.text = (currentLevel >= maxLevels) ? "CONGRATULATIONS!\nALL LEVELS COMPLETED!" : $"LEVEL {currentLevel} CLEARED!";
        if (roundScoreSummaryText != null) roundScoreSummaryText.text = $"Total Score: {currentScore}";
        if (clearTimeText != null)
        {
            float timeUsed = levelTimeLimit - currentCountdownTimer;
            clearTimeText.text = (currentLevel == 1) ? "Tutorial Completed!" : $"Time Used: {timeUsed:F1}s";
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
                JolenLevelData data = (targetSpawner != null) ? targetSpawner.GetCurrentLevelData(levelNum) : null;
                TextMeshProUGUI btnText = levelButtons[i].GetComponentInChildren<TextMeshProUGUI>();
                if (btnText != null && data != null) btnText.text = data.levelName;
                levelButtons[i].interactable = (levelNum <= highestUnlockedLevel);
            }
        }
    }

    private void UpdateTimerUI()
    {
        if (timerText != null && currentLevel > 1)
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
            string colorName = "";
            switch (currentRequiredIndex)
            {
                case 1: colorName = "<color=red>RED (#1)</color>"; break;
                case 2: colorName = "<color=blue>BLUE (#2)</color>"; break;
                case 3: colorName = "<color=yellow>YELLOW (#3)</color>"; break;
                case 4: colorName = "<color=orange>ORANGE (#4)</color>"; break;
                case 5: colorName = "<color=magenta>VIOLET (#5)</color>"; break;
                default: colorName = $"#{currentRequiredIndex}"; break;
            }
            targetOrderText.text = $"Target: {colorName}";
        }
    }
}