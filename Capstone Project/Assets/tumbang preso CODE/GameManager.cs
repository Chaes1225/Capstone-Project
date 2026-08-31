using UnityEngine;
using TMPro;

public class GameManager : MonoBehaviour
{
    [Header("Level System")]
    public GameObject[] levels;
    public int currentLevelIndex = 0;

    [Header("Retry System")]
    public int maxRetries = 3;
    public int currentRetries;

    [Header("Gameplay Tracking")]
    public PlayerThrow playerThrowScript;
    public int totalLataSaLevel = 0;
    public int lataNatumba = 0;

    [Header("UI Panels")]
    public TextMeshProUGUI levelTextUI;
    public TextMeshProUGUI attemptTextUI; // BAGO: Dito natin ilalagay yung text para sa attempts
    public GameObject levelCompletePanel;
    public GameObject gameOverPanel;
    public GameObject gameClearPanel;

    void Start()
    {
        currentRetries = maxRetries; // I-set ang 3 retries sa simula
        UpdateAttemptUI(); // I-update agad ang screen pag-start

        if (levelCompletePanel != null) levelCompletePanel.SetActive(false);
        if (gameOverPanel != null) gameOverPanel.SetActive(false);
        if (gameClearPanel != null) gameClearPanel.SetActive(false);

        LoadLevel(currentLevelIndex);
    }

    public void LoadLevel(int levelIndex)
    {
        for (int i = 0; i < levels.Length; i++)
        {
            if (levels[i] != null) levels[i].SetActive(false);
        }

        if (levelIndex < levels.Length && levels[levelIndex] != null)
        {
            levels[levelIndex].SetActive(true);
            lataNatumba = 0;

            LataDetector[] mgaLata = levels[levelIndex].GetComponentsInChildren<LataDetector>();
            totalLataSaLevel = mgaLata.Length;

            foreach (LataDetector lata in mgaLata)
            {
                lata.ResetLata();
            }

            if (playerThrowScript != null)
            {
                playerThrowScript.ResetPlayerForNewLevel();
            }

            if (levelTextUI != null)
            {
                levelTextUI.text = "LEVEL " + (levelIndex + 1);
            }

            UpdateAttemptUI(); // Siguraduhing updated ang text pag-load ng bagong level
        }
    }

    // BAGO: Function para mabilis i-update ang text
    void UpdateAttemptUI()
    {
        if (attemptTextUI != null)
        {
            attemptTextUI.text = "ATTEMPTS: " + currentRetries;
        }
    }

    public void LataTumumba()
    {
        lataNatumba++;

        if (lataNatumba >= totalLataSaLevel)
        {
            LevelComplete();
        }
    }

    public void LevelComplete()
    {
        if (currentLevelIndex == levels.Length - 1)
        {
            if (gameClearPanel != null) gameClearPanel.SetActive(true);
        }
        else
        {
            if (levelCompletePanel != null) levelCompletePanel.SetActive(true);
        }
    }

    public void NextLevelButton()
    {
        currentRetries = maxRetries; // Reset ang retries pag pumasa sa next level
        UpdateAttemptUI();

        if (levelCompletePanel != null) levelCompletePanel.SetActive(false);
        currentLevelIndex++;
        LoadLevel(currentLevelIndex);
    }

    public void CheckGameOver()
    {
        if (lataNatumba < totalLataSaLevel)
        {
            currentRetries--; // Bawasan ang buhay
            UpdateAttemptUI(); // I-update ang screen dahil nabawasan

            if (gameOverPanel != null) gameOverPanel.SetActive(true);

            if (currentRetries > 0)
                Debug.Log("Game Over! Retries left: " + currentRetries);
            else
                Debug.Log("Ubos na ang retries! Babalik sa Level 1.");
        }
    }

    public void RetryLevelButton()
    {
        if (gameOverPanel != null) gameOverPanel.SetActive(false);

        if (currentRetries > 0)
        {
            // Try again sa current level
            LoadLevel(currentLevelIndex);
        }
        else
        {
            // Ubos na ang retry, balik Level 1!
            currentLevelIndex = 0;
            currentRetries = maxRetries;
            UpdateAttemptUI();
            LoadLevel(currentLevelIndex);
        }
    }
}