using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class JolenGameManager : MonoBehaviour
{
    public static JolenGameManager Instance { get; private set; }

    [Header("Score & Round UI")]
    [SerializeField] private TextMeshProUGUI scoreText;
    [SerializeField] private TextMeshProUGUI roundText;
    [SerializeField] private TextMeshProUGUI targetOrderText; // Halimbawa: "Hit Target: #1 (Red)"
    [SerializeField] private string scorePrefix = "Score: ";

    [Header("Next Level Panel")]
    [SerializeField] private GameObject nextLevelPanel;
    [SerializeField] private Button nextLevelButton;
    [SerializeField] private TextMeshProUGUI levelCompleteText;

    [Header("Dependencies")]
    [SerializeField] private TargetSpawner targetSpawner;
    [SerializeField] private Shoot playerShoot;

    private int currentScore = 0;
    private int currentRound = 1;
    private int activeTargetCount = 0;
    private int currentRequiredIndex = 1; // Nagsisimula sa #1

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;

        if (nextLevelButton != null)
        {
            nextLevelButton.onClick.AddListener(StartNextLevel);
        }

        if (nextLevelPanel != null)
        {
            nextLevelPanel.SetActive(false);
        }

        UpdateScoreUI();
    }

    public int GetCurrentRequiredIndex()
    {
        return currentRequiredIndex;
    }

    public void RegisterTarget()
    {
        activeTargetCount++;
    }

    public void AddScore(int points)
    {
        TargetDestroyed(points);
    }

    public void TargetDestroyed(int points)
    {
        currentScore += points;
        activeTargetCount--;

        // Lilipat na sa kasunod na numero
        currentRequiredIndex++;

        UpdateScoreUI();

        // Kusa nang haharap ang camera at player sa susunod na numero
        if (playerShoot != null)
        {
            playerShoot.FaceNearestTarget();
        }

        if (activeTargetCount <= 0)
        {
            ShowNextLevelPanel();
        }
    }

    private void ShowNextLevelPanel()
    {
        if (nextLevelPanel != null)
        {
            nextLevelPanel.SetActive(true);
        }

        if (levelCompleteText != null)
        {
            levelCompleteText.text = $"ROUND {currentRound} CLEARED!";
        }

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    public void StartNextLevel()
    {
        currentRound++;
        currentRequiredIndex = 1; // Reset sa #1 para sa bagong round

        if (nextLevelPanel != null)
        {
            nextLevelPanel.SetActive(false);
        }

        activeTargetCount = 0;

        if (targetSpawner != null)
        {
            targetSpawner.SpawnAllTargets();
        }

        if (playerShoot != null)
        {
            playerShoot.FaceNearestTarget();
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