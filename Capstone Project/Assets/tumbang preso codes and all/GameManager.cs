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
    public TextMeshProUGUI attemptTextUI;
    public GameObject levelCompletePanel;
    public GameObject gameOverPanel;
    public GameObject gameClearPanel;

    [Header("Mode Select / Level Select")]
    [Tooltip("Lalabas muna ang Mode Select (Solo o 2P) bago magsimula ang laro. Iwanang blangko kung ayaw.")]
    public ModeSelectUI modeSelect;
    [Tooltip("Naka-check = lalabas muna ang Level Select pagkapili ng Solo.")]
    public bool showLevelSelectFirst = true;
    public LevelSelectUI levelSelect;   // I-drag dito ang Canvas na may LevelSelectUI

    // para isang beses lang mabilang ang panalo sa bawat level
    private bool levelCompleted = false;

    void Start()
    {
        // Siguraduhing nakikita at malaya ang cursor, kahit galing sa ibang scene na nagtago nito
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        if (levelCompletePanel != null) levelCompletePanel.SetActive(false);
        if (gameOverPanel != null) gameOverPanel.SetActive(false);
        if (gameClearPanel != null) gameClearPanel.SetActive(false);

        if (modeSelect != null)
        {
            // Walang level na ilo-load hanggang may mapiling mode
            HideAllLevels();
            currentRetries = maxRetries;
            UpdateAttemptUI();
            modeSelect.Show();
        }
        else
        {
            BeginSolo();
        }
    }

    // Simula ng Solo mode (ito ang dating Start)
    public void BeginSolo()
    {
        if (playerThrowScript != null)
        {
            playerThrowScript.twoPlayerMode = false;
            playerThrowScript.inputLocked = false;
        }

        currentRetries = maxRetries;
        UpdateAttemptUI();

        if (levelCompletePanel != null) levelCompletePanel.SetActive(false);
        if (gameOverPanel != null) gameOverPanel.SetActive(false);
        if (gameClearPanel != null) gameClearPanel.SetActive(false);

        LevelSelectUI.Unlock(currentLevelIndex);   // bukas na ang level na sinimulan

        if (showLevelSelectFirst && levelSelect != null)
        {
            HideAllLevels();
            levelSelect.OpenPanel();
        }
        else
        {
            LoadLevel(currentLevelIndex);
        }
    }

    void HideAllLevels()
    {
        for (int i = 0; i < levels.Length; i++)
        {
            if (levels[i] != null) levels[i].SetActive(false);
        }
    }

    public void LoadLevel(int levelIndex)
    {
        levelCompleted = false; // bagong level o retry, hindi pa tapos
        if (levelSelect != null) levelSelect.NotifyLevelLoaded();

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

            UpdateAttemptUI();
        }
    }


    void UpdateAttemptUI()
    {
        if (attemptTextUI != null)
        {
            attemptTextUI.text = "ATTEMPTS: " + currentRetries;
        }
    }

    public void LataTumumba()
    {
        // 2P mode: ang TwoPlayerManager ang nagbibilang ng puntos
        if (TwoPlayerManager.Active && TwoPlayerManager.Instance != null)
        {
            TwoPlayerManager.Instance.OnCanFell();
            return;
        }

        lataNatumba++;

        if (lataNatumba >= totalLataSaLevel)
        {
            LevelComplete();
        }
    }

    public void LevelComplete()
    {
        // 2P mode: walang epekto sa progress ng Solo
        if (TwoPlayerManager.Active) return;

        // isang beses lang kada panalo
        if (levelCompleted) return;
        levelCompleted = true;

        // sabihin sa Quest system na nanalo (bago tumaas ang level index)
        if (QuestManager.Instance != null && playerThrowScript != null)
        {
            QuestManager.Instance.OnLevelWon(currentLevelIndex, playerThrowScript.TsinelasUsed);
        }

        LevelSelectUI.Unlock(currentLevelIndex + 1);   // buksan ang susunod na level sa Level Select

        if (currentLevelIndex == levels.Length - 1)
        {
            // Natapos ang huling level sa Solo: bukas na ang 2P (naka-save)
            ModeSelectUI.UnlockTwoPlayer();

            if (gameClearPanel != null) gameClearPanel.SetActive(true);
        }
        else
        {
            if (levelCompletePanel != null) levelCompletePanel.SetActive(true);
        }
    }

    public void NextLevelButton()
    {
        currentRetries = maxRetries;
        UpdateAttemptUI();

        if (levelCompletePanel != null) levelCompletePanel.SetActive(false);
        currentLevelIndex++;
        LoadLevel(currentLevelIndex);
    }

    public void CheckGameOver()
    {
        if (TwoPlayerManager.Active) return;

        if (lataNatumba < totalLataSaLevel)
        {
            currentRetries--;
            UpdateAttemptUI();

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
            LoadLevel(currentLevelIndex);
        }
        else
        {
            currentLevelIndex = 0;
            currentRetries = maxRetries;
            UpdateAttemptUI();
            LoadLevel(currentLevelIndex);
        }
    }
}