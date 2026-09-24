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
    [SerializeField] private string scorePrefix = "Score: ";

    [Header("Win / Next Level Panel UI")]
    [Tooltip("Ang Panel UI na lilitaw pagkatapos ng slow-mo")]
    [SerializeField] private GameObject winLevelPanel;
    [SerializeField] private Button nextLevelButton;
    [SerializeField] private TextMeshProUGUI winTitleText;
    [SerializeField] private TextMeshProUGUI roundScoreSummaryText;

    [Header("Cinematic Slow-Motion Settings")]
    [Tooltip("Gaano kabagal ang laro (0.2f = 20% ng normal speed)")]
    [SerializeField] private float slowMoScale = 0.2f;
    [Tooltip("Ilang segundo itatagal ng slow-mo bago lumabas ang Win Panel (Real-time seconds)")]
    [SerializeField] private float slowMoDuration = 2.0f;

    [Header("Dependencies")]
    [SerializeField] private TargetSpawner targetSpawner;
    [SerializeField] private Shoot playerShoot;

    private int currentScore = 0;
    private int currentRound = 1;
    private int activeTargetCount = 0;
    private int currentRequiredIndex = 1;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;

        // Siguraduhing normal ang oras sa simula
        Time.timeScale = 1.0f;
        Time.fixedDeltaTime = 0.02f;

        if (nextLevelButton != null)
        {
            nextLevelButton.onClick.AddListener(StartNextLevel);
        }

        // Itago muna ang win panel sa simula
        if (winLevelPanel != null)
        {
            winLevelPanel.SetActive(false);
        }

        UpdateScoreUI();
    }

    public int GetCurrentRequiredIndex()
    {
        return currentRequiredIndex;
    }

    public int GetActiveTargetCount()
    {
        return activeTargetCount;
    }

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

        // KUNG NAWASAK NA ANG HULING TARGET SA ROUND:
        if (activeTargetCount <= 0)
        {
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
        // 1. Simulan ang Slow-Motion
        Time.timeScale = slowMoScale;
        Time.fixedDeltaTime = 0.02f * Time.timeScale; // Panatilihing maayos ang physics collision sa slow-mo

        // 2. Maghintay base sa totoong oras (Realtime) habang mabagal ang eksena sa laro
        yield return new WaitForSecondsRealtime(slowMoDuration);

        // 3. Ibalik sa normal ang bilis ng laro pagtapos ng cinematic effect
        Time.timeScale = 1.0f;
        Time.fixedDeltaTime = 0.02f;

        // 4. Palabasin ang Win / Next Level Panel!
        ShowWinPanel();
    }

    private void ShowWinPanel()
    {
        if (winLevelPanel != null)
        {
            winLevelPanel.SetActive(true);
        }

        if (winTitleText != null)
        {
            winTitleText.text = $"ROUND {currentRound} CLEARED!";
        }

        if (roundScoreSummaryText != null)
        {
            roundScoreSummaryText.text = $"Total Score: {currentScore}";
        }

        // Ilitaw at i-unlock ang mouse cursor para mapindot ang Next Level button
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    public void StartNextLevel()
    {
        // Siguraduhing normal ang time scale
        Time.timeScale = 1.0f;
        Time.fixedDeltaTime = 0.02f;

        currentRound++;
        currentRequiredIndex = 1;

        // Itago ulit ang win panel
        if (winLevelPanel != null)
        {
            winLevelPanel.SetActive(false);
        }

        activeTargetCount = 0;

        // Mag-spawn ng panibagong round ng obstacles at sequence targets
        if (targetSpawner != null)
        {
            targetSpawner.SpawnAllTargets();
        }

        // Ibalik sa normal na bigat ang bola, itutok sa Target #1, at mag-overview zoom out
        if (playerShoot != null)
        {
            playerShoot.OnTargetHitSuccess();
            playerShoot.FaceNearestTarget();
            playerShoot.TriggerRoundOverview();
        }

        UpdateScoreUI();
    }

    private void UpdateScoreUI()
    {
        if (scoreText != null)
        {
            scoreText.text = $"{scorePrefix}{currentScore}";
        }

        if (roundText != null)
        {
            roundText.text = $"Round: {currentRound}";
        }

        if (targetOrderText != null)
        {
            targetOrderText.text = $"Next Target: #{currentRequiredIndex}";
        }
    }
}