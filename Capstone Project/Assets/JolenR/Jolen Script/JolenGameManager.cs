using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class JolenGameManager : MonoBehaviour
{
    public static JolenGameManager Instance { get; private set; }

    [Header("Score & Round UI")]
    [SerializeField] private TextMeshProUGUI scoreText;
    [SerializeField] private TextMeshProUGUI roundText;
    [SerializeField] private TextMeshProUGUI targetOrderText;
    [SerializeField] private TextMeshProUGUI timerText; // UI para sa tumatakbong oras
    [SerializeField] private string scorePrefix = "Score: ";

    [Header("Panels")]
    [SerializeField] private GameObject winLevelPanel;
    [SerializeField] private GameObject levelSelectPanel;
    [SerializeField] private TextMeshProUGUI winTitleText;
    [SerializeField] private TextMeshProUGUI roundScoreSummaryText;
    [SerializeField] private TextMeshProUGUI clearTimeText; // UI para sa pinal na oras sa Win Panel

    [Header("Level Buttons (Level 1 hanggang 5)")]
    [SerializeField] private Button[] levelButtons;

    [Header("Cinematic Slow-Motion")]
    [SerializeField] private float slowMoScale = 0.2f;
    [SerializeField] private float slowMoDuration = 2.0f;

    [Header("Dependencies")]
    [SerializeField] private TargetSpawner targetSpawner;
    [SerializeField] private Shoot playerShoot;

    private int currentScore = 0;
    private int currentLevel = 1;
    private int activeTargetCount = 0;
    private int currentRequiredIndex = 1;
    private int highestUnlockedLevel = 1;
    private bool isTransitioning = false;

    // Timer variables
    private float levelTimer = 0f;
    private bool isTimerRunning = false;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;

        Time.timeScale = 0f;
        Time.fixedDeltaTime = 0.02f;
    }

    private void Start()
    {
        if (winLevelPanel != null) winLevelPanel.SetActive(false);

        if (levelSelectPanel != null)
        {
            levelSelectPanel.SetActive(true);
            UpdateLevelButtonsState();
        }

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        UpdateScoreUI();
    }

    private void Update()
    {
        // Tumatakbo ang oras habang naglalaro ang player
        if (isTimerRunning)
        {
            levelTimer += Time.deltaTime;
            UpdateTimerUI();
        }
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

        // Kapag natamaan ang HULING target
        if (activeTargetCount <= 0 && !isTransitioning)
        {
            isTimerRunning = false; // I-hinto ang oras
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
        if (levelSelectPanel != null) levelSelectPanel.SetActive(false);

        if (currentLevel >= highestUnlockedLevel && highestUnlockedLevel < 5)
        {
            highestUnlockedLevel = currentLevel + 1;
        }

        if (winTitleText != null)
        {
            if (currentLevel >= 5)
            {
                winTitleText.text = "CONGRATULATIONS!\nLAHAT NG LEVEL TAPOS NA!";
            }
            else
            {
                winTitleText.text = $"LEVEL {currentLevel} CLEARED!";
            }
        }

        if (roundScoreSummaryText != null)
        {
            roundScoreSummaryText.text = $"Total Score: {currentScore}";
        }

        // Ipakita ang na-record na oras sa Win Panel
        if (clearTimeText != null)
        {
            int minutes = Mathf.FloorToInt(levelTimer / 60f);
            int seconds = Mathf.FloorToInt(levelTimer % 60f);
            float milliseconds = (levelTimer * 100f) % 100f;

            clearTimeText.text = $"Clear Time: {minutes:00}:{seconds:00}.{milliseconds:00}";
        }

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    public void OpenLevelSelectMenu()
    {
        isTimerRunning = false;

        if (winLevelPanel != null) winLevelPanel.SetActive(false);
        if (levelSelectPanel != null) levelSelectPanel.SetActive(true);

        UpdateLevelButtonsState();

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    public void PlayLevel1() => LoadSelectedLevel(1);
    public void PlayLevel2() => LoadSelectedLevel(2);
    public void PlayLevel3() => LoadSelectedLevel(3);
    public void PlayLevel4() => LoadSelectedLevel(4);
    public void PlayLevel5() => LoadSelectedLevel(5);

    public void LoadSelectedLevel(int levelNumber)
    {
        if (levelNumber > highestUnlockedLevel) return;

        Time.timeScale = 1.0f;
        Time.fixedDeltaTime = 0.02f;

        currentLevel = levelNumber;
        currentRequiredIndex = 1;
        activeTargetCount = 0;
        isTransitioning = false;

        levelTimer = 0f;
        isTimerRunning = true;

        if (winLevelPanel != null) winLevelPanel.SetActive(false);
        if (levelSelectPanel != null) levelSelectPanel.SetActive(false);

        // 1. I-setup ang bagong targets at map bounds sa Spawner
        if (targetSpawner != null)
        {
            targetSpawner.SetupLevel(levelNumber);
        }

        // 2. I-RESET ANG PLAYER JOLEN POSISYON AT FORCE
        if (playerShoot != null)
        {
            // Tiyaking babalik sa baseline position ang Player
            Vector3 startPos = new Vector3(0f, -2.5f, -6.5f); // Ang iyong player baseline start pos
            playerShoot.ResetToOrigin(startPos);

            playerShoot.OnTargetHitSuccess();
            playerShoot.FaceNearestTarget();
            playerShoot.TriggerRoundOverview();
        }

        UpdateScoreUI();
    }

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
            int minutes = Mathf.FloorToInt(levelTimer / 60f);
            int seconds = Mathf.FloorToInt(levelTimer % 60f);
            timerText.text = $"Time: {minutes:00}:{seconds:00}";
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