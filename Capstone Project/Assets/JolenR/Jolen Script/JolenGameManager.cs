using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement; // Kina-kailangan para sa Scene reloading
using TMPro;

public class JolenGameManager : MonoBehaviour
{
    public static JolenGameManager Instance { get; private set; }

    [Header("Score & Round UI")]
    [SerializeField] private TextMeshProUGUI scoreText;
    [SerializeField] private TextMeshProUGUI roundText;
    [SerializeField] private TextMeshProUGUI targetOrderText;
    [SerializeField] private TextMeshProUGUI timerText;
    [SerializeField] private string scorePrefix = "Score: ";

    [Header("Panels")]
    [SerializeField] private GameObject winLevelPanel;
    [SerializeField] private GameObject gameOverPanel;
    [SerializeField] private GameObject pausePanel;
    [SerializeField] private GameObject levelSelectPanel;
    [SerializeField] private GameObject tutorialOverlayPanel; // Overlay para sa Level 1 Tutorial

    [Header("UI Text Summaries")]
    [SerializeField] private TextMeshProUGUI winTitleText;
    [SerializeField] private TextMeshProUGUI roundScoreSummaryText;
    [SerializeField] private TextMeshProUGUI clearTimeText;

    [Header("Countdown Timer Settings")]
    private float levelTimeLimit = 15f;
    private float currentCountdownTimer = 15f;
    private bool isTimerRunning = false;

    [Header("Level Buttons (Level 1 hanggang 5)")]
    [SerializeField] private Button[] levelButtons;

    [Header("Cinematic Slow-Motion")]
    [SerializeField] private float slowMoScale = 0.2f;
    [SerializeField] private float slowMoDuration = 2.0f;

    [Header("Dependencies")]
    [SerializeField] private TargetSpawner targetSpawner;
    [SerializeField] private Shoot playerShoot;

    private static int currentLevel = 1;
    private static int highestUnlockedLevel = 1;
    private static int currentScore = 0;

    private int activeTargetCount = 0;
    private int currentRequiredIndex = 1;
    private bool isTransitioning = false;
    private bool isPaused = false;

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
    }

    private void Start()
    {
        if (winLevelPanel != null) winLevelPanel.SetActive(false);
        if (gameOverPanel != null) gameOverPanel.SetActive(false);
        if (pausePanel != null) pausePanel.SetActive(false);

        // Kusa nitong ikakarga ang kasalukuyang Level pagka-start o pagka-reload ng Scene
        LoadSelectedLevel(currentLevel);
    }

    private void Update()
    {
        // ESC KEY PAUSE TOGGLE
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            bool isMainUIOpen = (levelSelectPanel != null && levelSelectPanel.activeInHierarchy) ||
                               (winLevelPanel != null && winLevelPanel.activeInHierarchy) ||
                               (gameOverPanel != null && gameOverPanel.activeInHierarchy);

            if (!isMainUIOpen && !isTransitioning)
            {
                if (isPaused)
                {
                    ResumeGame();
                }
                else
                {
                    PauseGame();
                }
            }
        }

        // COUNTDOWN TIMER LOGIC
        if (isTimerRunning && !isTransitioning && !isPaused)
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

    // --- PAUSE & RESUME LOGIC ---
    public void PauseGame()
    {
        isPaused = true;
        Time.timeScale = 0f;

        if (pausePanel != null) pausePanel.SetActive(true);

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    public void ResumeGame()
    {
        isPaused = false;
        Time.timeScale = 1.0f;

        if (pausePanel != null) pausePanel.SetActive(false);

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = false;
    }

    // --- LEVEL LOAD & RETRY LOGIC ---
    public void LoadSelectedLevel(int levelNumber)
    {
        if (levelNumber > highestUnlockedLevel) return;

        Time.timeScale = 1.0f;
        Time.fixedDeltaTime = 0.02f;

        isPaused = false;
        currentLevel = levelNumber;
        currentRequiredIndex = 1;
        activeTargetCount = 0;
        isTransitioning = false;

        // Isara muna ang mga UI Panel
        if (winLevelPanel != null) winLevelPanel.SetActive(false);
        if (gameOverPanel != null) gameOverPanel.SetActive(false);
        if (pausePanel != null) pausePanel.SetActive(false);
        if (levelSelectPanel != null) levelSelectPanel.SetActive(false);

        // Ipakita ang Tutorial Overlay sa Level 1 lamang
        if (tutorialOverlayPanel != null)
        {
            tutorialOverlayPanel.SetActive(currentLevel == 1);
        }

        // 1. I-setup ang targets at obstacles sa Spawner
        if (targetSpawner != null)
        {
            targetSpawner.SetupLevel(levelNumber);
        }

        // 2. Basahin ang timeLimitSeconds mula sa JolenLevelData Asset
        JolenLevelData levelData = (targetSpawner != null) ? targetSpawner.GetCurrentLevelData(levelNumber) : null;
        if (levelData != null)
        {
            levelTimeLimit = levelData.timeLimitSeconds;
        }
        else
        {
            levelTimeLimit = 15f; // Default fallback
        }

        currentCountdownTimer = levelTimeLimit;
        isTimerRunning = true;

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
        // I-reset ang oras at i-reload ang buong Scene para sa malinis na restart
        Time.timeScale = 1.0f;
        Time.fixedDeltaTime = 0.02f;

        Scene activeScene = SceneManager.GetActiveScene();
        SceneManager.LoadScene(activeScene.name);
    }

    public void OpenLevelSelectMenu()
    {
        isPaused = false;
        isTimerRunning = false;
        Time.timeScale = 1.0f;

        if (winLevelPanel != null) winLevelPanel.SetActive(false);
        if (gameOverPanel != null) gameOverPanel.SetActive(false);
        if (pausePanel != null) pausePanel.SetActive(false);
        if (tutorialOverlayPanel != null) tutorialOverlayPanel.SetActive(false);
        if (levelSelectPanel != null) levelSelectPanel.SetActive(true);

        UpdateLevelButtonsState();

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    // --- GAME EVENT LOGIC (REGISTER & SCORE METHODS) ---
    public int GetCurrentRequiredIndex() => currentRequiredIndex;

    public void RegisterTarget()
    {
        activeTargetCount++;
    }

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
        UpdateScoreUI();

        if (activeTargetCount <= 0 && !isTransitioning)
        {
            isTimerRunning = false;
            StartCoroutine(TriggerSlowMoThenShowWinPanel());
        }
        else
        {
            if (playerShoot != null)
            {
                playerShoot.FaceNearestTarget();
            }
        }
    }

    private void TriggerGameOver()
    {
        isTransitioning = true;
        isTimerRunning = false;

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
        if (winLevelPanel != null) winLevelPanel.SetActive(true);
        if (gameOverPanel != null) gameOverPanel.SetActive(false);
        if (pausePanel != null) pausePanel.SetActive(false);
        if (levelSelectPanel != null) levelSelectPanel.SetActive(false);

        if (currentLevel >= highestUnlockedLevel && highestUnlockedLevel < 5)
        {
            highestUnlockedLevel = currentLevel + 1;
        }

        if (winTitleText != null)
        {
            winTitleText.text = (currentLevel >= 5) ? "CONGRATULATIONS!\nLAHAT NG LEVEL TAPOS NA!" : $"LEVEL {currentLevel} CLEARED!";
        }

        if (roundScoreSummaryText != null)
        {
            roundScoreSummaryText.text = $"Total Score: {currentScore}";
        }

        if (clearTimeText != null)
        {
            float timeUsed = levelTimeLimit - currentCountdownTimer;
            clearTimeText.text = $"Time Used: {timeUsed:F1}s";
        }

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    // --- LEVEL BUTTON HANDLERS ---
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
                levelButtons[i].interactable = (levelNum <= highestUnlockedLevel);
            }
        }
    }

    private void UpdateTimerUI()
    {
        if (timerText != null)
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
        if (scoreText != null) scoreText.text = $"{scorePrefix}{currentScore}";
        if (roundText != null) roundText.text = $"Level: {currentLevel}";

        if (targetOrderText != null)
        {
            string colorName = "";
            switch (currentRequiredIndex)
            {
                case 1: colorName = "<color=red>PULA (#1)</color>"; break;
                case 2: colorName = "<color=blue>ASUL (#2)</color>"; break;
                case 3: colorName = "<color=yellow>DILAW (#3)</color>"; break;
                case 4: colorName = "<color=orange>ORANGE (#4)</color>"; break;
                case 5: colorName = "<color=magenta>VIOLET (#5)</color>"; break;
                default: colorName = $"#{currentRequiredIndex}"; break;
            }

            targetOrderText.text = $"Target: {colorName}";
        }
    }
}