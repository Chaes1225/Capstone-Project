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
    [SerializeField] private GameObject tutorialOverlayPanel; // Panel para sa Tutorial ng Level 1

    [Header("UI Text Summaries")]
    [SerializeField] private TextMeshProUGUI winTitleText;
    [SerializeField] private TextMeshProUGUI roundScoreSummaryText;
    [SerializeField] private TextMeshProUGUI clearTimeText;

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

    private static int currentLevel = 1;
    private static int highestUnlockedLevel = 1;
    private static int currentScore = 0;

    private int activeTargetCount = 0;
    private int currentRequiredIndex = 1;
    private bool isTransitioning = false;
    private bool isPaused = false;
    private bool isTutorialActive = false; // BAGONG FLAG: Para harangan ang laro hangga't 'di nag-u-umpisa sa Tutorial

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

        // Babasahin ang na-save na progress; default ay Level 1 pa rin kung bago
        highestUnlockedLevel = PlayerPrefs.GetInt("HighestUnlockedLevel", 1);
    }

    private void Start()
    {
        if (winLevelPanel != null) winLevelPanel.SetActive(false);
        if (gameOverPanel != null) gameOverPanel.SetActive(false);
        if (pausePanel != null) pausePanel.SetActive(false);

        OpenLevelSelectMenu();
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

        // PATAKBUHIN LANG ANG TIMER KUNG TAPOS NA SA TUTORIAL
        if (isTimerRunning && !isTransitioning && !isPaused && !isTutorialActive)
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

    // --- TUTORIAL OVERLAY HANDLER ---
    // I-connect ito sa "Start" o "OK" Button sa iyong Tutorial Panel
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

        if (winLevelPanel != null) winLevelPanel.SetActive(false);
        if (gameOverPanel != null) gameOverPanel.SetActive(false);
        if (pausePanel != null) pausePanel.SetActive(false);
        if (levelSelectPanel != null) levelSelectPanel.SetActive(false);

        // KUNG LEVEL 1: I-PAUSE MUNA AT IPAKITA ANG TUTORIAL OVERLAY
        if (currentLevel == 1)
        {
            isTutorialActive = true;
            isTimerRunning = false;
            Time.timeScale = 0f; // Naka-pause habang nagbabasa ng Tutorial

            if (tutorialOverlayPanel != null)
            {
                tutorialOverlayPanel.SetActive(true);
            }

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
        else
        {
            isTutorialActive = false;
            isTimerRunning = true;
            if (tutorialOverlayPanel != null) tutorialOverlayPanel.SetActive(false);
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

        Scene activeScene = SceneManager.GetActiveScene();
        SceneManager.LoadScene(activeScene.name);
    }

    public void OpenLevelSelectMenu()
    {
        isPaused = false;
        isTimerRunning = false;
        isTutorialActive = false;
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

        int maxLevels = (targetSpawner != null) ? targetSpawner.GetTotalLevelCount() : 5;

        // KAPAG HINDI PA NATATAPOS ANG LEVEL 1 (TUTORIAL), MANANATILING LEVEL 1 PA RIN
        if (currentLevel >= highestUnlockedLevel && highestUnlockedLevel < maxLevels)
        {
            highestUnlockedLevel = currentLevel + 1;
            PlayerPrefs.SetInt("HighestUnlockedLevel", highestUnlockedLevel);
            PlayerPrefs.Save();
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
            clearTimeText.text = $"Time Used: {timeUsed:F1}s";
        }

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    public void PlayLevel1() => LoadSelectedLevel(1);
    public void PlayLevel2() => LoadSelectedLevel(2);
    public void PlayLevel3() => LoadSelectedLevel(3);
    public void PlayLevel4() => LoadSelectedLevel(4);
    public void PlayLevel5() => LoadSelectedLevel(5);

    public void ResetLevelProgress()
    {
        PlayerPrefs.DeleteKey("HighestUnlockedLevel");
        highestUnlockedLevel = 1;
        UpdateLevelButtonsState();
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

                // SIYANDO: UNLOCKED LANG KUNG PUMANTAY O LUMAMPAS NA SA HIGHEST UNLOCKED LEVEL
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