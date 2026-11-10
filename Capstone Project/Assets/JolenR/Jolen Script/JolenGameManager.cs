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
    [SerializeField] private string scorePrefix = "Score: ";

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

        highestUnlockedLevel = PlayerPrefs.GetInt("HighestUnlockedLevel", 1);

        // Awtomatikong hahanapin ang Shoot script kung nakalimutang i-drag sa Inspector
        if (playerShoot == null)
        {
            playerShoot = FindFirstObjectByType<Shoot>();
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
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            bool isMainUIOpen = (levelSelectPanel != null && levelSelectPanel.activeInHierarchy) ||
                               (winLevelPanel != null && winLevelPanel.activeInHierarchy) ||
                               (gameOverPanel != null && gameOverPanel.activeInHierarchy);

            if (!isMainUIOpen && !isTransitioning && !isTutorialActive)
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

        // Hihinto ang timer kung nasa Tutorial mode (Level 1) o kung hindi pa nag-ii-start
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

    public void CompleteTutorialAndStartGame()
    {
        isTutorialActive = false;
        Time.timeScale = 1.0f;

        if (tutorialOverlayPanel != null)
        {
            tutorialOverlayPanel.SetActive(false);
        }

        isTimerRunning = true;

        if (playerShoot != null)
        {
            playerShoot.OnTargetHitSuccess();
            playerShoot.FaceNearestTarget();
            playerShoot.TriggerRoundOverview();
        }

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = false;
    }

    public void PauseGame()
    {
        if (isTutorialActive) return;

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

    public void LoadLevelByData(JolenLevelData data)
    {
        if (data == null) return;
        LoadSelectedLevel(data.levelNumber);
    }

    public void LoadSelectedLevel(int levelNumber)
    {
        if (levelNumber > highestUnlockedLevel)
        {
            Debug.LogWarning($"Level {levelNumber} is locked!");
            return;
        }

        Time.timeScale = 1.0f;
        Time.fixedDeltaTime = 0.02f;

        isPaused = false;
        currentLevel = levelNumber;
        currentRequiredIndex = 1;
        activeTargetCount = 0;
        isTransitioning = false;

        PlayerPrefs.SetInt("LastActiveLevel", currentLevel);
        PlayerPrefs.Save();

        if (winLevelPanel != null) winLevelPanel.SetActive(false);
        if (gameOverPanel != null) gameOverPanel.SetActive(false);
        if (pausePanel != null) pausePanel.SetActive(false);
        if (levelSelectPanel != null) levelSelectPanel.SetActive(false);

        // SIGURADONG BUMABALIK SA ORIHINAL NA POSISYON AT NA-RESET ANG BIGAT NG BOLA
        if (playerShoot != null)
        {
            playerShoot.ResetToOrigin();
        }

        if (currentLevel == 1)
        {
            isTutorialActive = true;
            isTimerRunning = false;
            Time.timeScale = 0f;

            if (tutorialOverlayPanel != null)
            {
                tutorialOverlayPanel.SetActive(true);
            }

            // Itago ang timer UI sa Level 1 (Tutorial) dahil walang time limit
            if (timerText != null)
            {
                timerText.gameObject.SetActive(false);
            }

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
        else
        {
            isTutorialActive = false;
            isTimerRunning = true;
            if (tutorialOverlayPanel != null) tutorialOverlayPanel.SetActive(false);

            // Ipakita ulit ang timer para sa mga susunod na level
            if (timerText != null)
            {
                timerText.gameObject.SetActive(true);
            }
        }

        if (targetSpawner != null)
        {
            targetSpawner.SetupLevel(levelNumber);
        }

        JolenLevelData levelData = (targetSpawner != null) ? targetSpawner.GetCurrentLevelData(levelNumber) : null;
        if (levelData != null)
        {
            levelTimeLimit = levelData.timeLimitSeconds;
        }
        else
        {
            levelTimeLimit = 15f;
        }

        // Kung Level 1, gawing walang hanggan o huwag pansinin ang time limit
        if (currentLevel == 1)
        {
            levelTimeLimit = 999999f;
        }

        currentCountdownTimer = levelTimeLimit;

        if (!isTutorialActive && playerShoot != null)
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

        PlayerPrefs.SetInt("IsRetrying", 1);
        PlayerPrefs.SetInt("LastActiveLevel", currentLevel);
        PlayerPrefs.Save();

        Scene activeScene = SceneManager.GetActiveScene();
        SceneManager.LoadScene(activeScene.name);
    }

    public void PlayNextLevel()
    {
        int maxLevels = (targetSpawner != null) ? targetSpawner.GetTotalLevelCount() : 5;
        if (currentLevel < maxLevels)
        {
            LoadSelectedLevel(currentLevel + 1);
        }
    }

    public void OpenLevelSelectMenu()
    {
        isPaused = false;
        isTimerRunning = false;
        isTutorialActive = false;
        Time.timeScale = 0f;

        PlayerPrefs.SetInt("IsRetrying", 0);
        PlayerPrefs.Save();

        if (playerShoot != null)
        {
            playerShoot.ResetToOrigin();
        }

        if (winLevelPanel != null) winLevelPanel.SetActive(false);
        if (gameOverPanel != null) gameOverPanel.SetActive(false);
        if (pausePanel != null) pausePanel.SetActive(false);
        if (tutorialOverlayPanel != null) tutorialOverlayPanel.SetActive(false);
        if (levelSelectPanel != null) levelSelectPanel.SetActive(true);

        UpdateLevelButtonsState();

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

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

        if (targetOrderUI != null)
        {
            targetOrderUI.UpdateActiveHighlight(currentRequiredIndex);
        }

        if (targetSpawner != null)
        {
            targetSpawner.UpdateWorldTargetIndicator(currentRequiredIndex);
        }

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
        if (currentLevel == 1) return; // Walang game over sa tutorial kahit maubos ang oras

        isTransitioning = true;
        isTimerRunning = false;
        Time.timeScale = 0f;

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

        int maxLevels = (targetSpawner != null) ? targetSpawner.GetTotalLevelCount() : 5;

        if (currentLevel >= highestUnlockedLevel && currentLevel < maxLevels)
        {
            highestUnlockedLevel = currentLevel + 1;
            PlayerPrefs.SetInt("HighestUnlockedLevel", highestUnlockedLevel);
            PlayerPrefs.Save();
        }

        UpdateLevelButtonsState();

        if (nextLevelButton != null)
        {
            nextLevelButton.interactable = (currentLevel < maxLevels);
        }

        if (winTitleText != null)
        {
            winTitleText.text = (currentLevel >= maxLevels) ? "CONGRATULATIONS!\nLAHAT NG LEVEL TAPOS NA!" : $"LEVEL {currentLevel} CLEARED!";
        }

        if (roundScoreSummaryText != null)
        {
            roundScoreSummaryText.text = $"Total Score: {currentScore}";
        }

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

    [ContextMenu("Reset Level Progress")]
    public void ResetLevelProgress()
    {
        PlayerPrefs.DeleteKey("HighestUnlockedLevel");
        PlayerPrefs.DeleteKey("IsRetrying");
        PlayerPrefs.DeleteKey("LastActiveLevel");
        highestUnlockedLevel = 1;
        UpdateLevelButtonsState();
        Debug.Log("Na-reset na ang level progress!");
    }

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
                if (btnText != null && data != null)
                {
                    btnText.text = data.levelName;
                }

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
        if (scoreText != null) scoreText.text = $"{scorePrefix}{currentScore}";

        JolenLevelData currentData = (targetSpawner != null) ? targetSpawner.GetCurrentLevelData(currentLevel) : null;
        if (roundText != null)
        {
            roundText.text = (currentData != null) ? currentData.levelName : $"Level: {currentLevel}";
        }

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