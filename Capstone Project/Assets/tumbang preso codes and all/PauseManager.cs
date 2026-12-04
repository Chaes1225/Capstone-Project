using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.EventSystems;

public class PauseManager : MonoBehaviour
{
    public static bool isPaused = false;

    [Header("Pause UI")]
    public GameObject pauseMenuUI;

    [Header("Game References (para sa Restart at Select Mode)")]
    public GameManager gameManager;
    public PlayerThrow playerThrow;
    public ModeSelectUI modeSelectUI;

    [Header("Scene Settings")]
    public string plazaHubSceneName = "PLAZA HUB";

    private bool wasInputLockedBeforePause = false;

    void Awake()
    {
        isPaused = false;
        ResolveReferences();

        if (pauseMenuUI != null)
            pauseMenuUI.SetActive(false);
    }

    void ResolveReferences()
    {
        if (gameManager == null)
            gameManager = FindObjectOfType<GameManager>(true);

        if (playerThrow == null)
            playerThrow = FindObjectOfType<PlayerThrow>(true);

        if (modeSelectUI == null)
            modeSelectUI = FindObjectOfType<ModeSelectUI>(true);
    }

    void OnDisable()
    {
        if (isPaused)
        {
            Time.timeScale = 1f;
            isPaused = false;
        }
    }

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            if (isPaused)
            {
                Resume();
            }
            else if (CanPauseNow())
            {
                Pause();
            }
        }
    }

    bool CanPauseNow()
    {
        // Huwag mag-pause habang nakabukas ang Mode Select o Level Select
        if (ModeSelectUI.IsOpen || LevelSelectUI.IsOpen) return false;

        // Huwag mag-pause habang nakabukas ang mga banner/result panel sa 2-Player mode
        if (TwoPlayerManager.Active && TwoPlayerManager.Instance != null)
        {
            TwoPlayerManager tpm = TwoPlayerManager.Instance;
            if ((tpm.turnBanner != null && tpm.turnBanner.activeInHierarchy) ||
                (tpm.pamanoResultPanel != null && tpm.pamanoResultPanel.activeInHierarchy) ||
                (tpm.winPanel != null && tpm.winPanel.activeInHierarchy))
            {
                return false;
            }
        }

        return true;
    }

    public void Pause()
    {
        if (isPaused) return;
        ResolveReferences();

        if (pauseMenuUI != null)
        {
            pauseMenuUI.SetActive(true);
            pauseMenuUI.transform.SetAsLastSibling();
        }

        // I-lock muna ang Spacebar throw/charge habang naka-pause
        if (playerThrow != null)
        {
            wasInputLockedBeforePause = playerThrow.inputLocked;
            playerThrow.inputLocked = true;
        }

        Time.timeScale = 0f;
        isPaused = true;
    }

    // 1. RESUME BUTTON
    public void Resume()
    {
        if (pauseMenuUI != null)
            pauseMenuUI.SetActive(false);

        Time.timeScale = 1f;
        isPaused = false;

        if (playerThrow != null)
            playerThrow.inputLocked = wasInputLockedBeforePause;

        ClearUISelection();
    }

    // 2. RESTART BUTTON (gumagana sa Solo at 2-Player, kasama ang pag-reset ng Tutorial)
    public void Restart()
    {
        ResolveReferences();
        Resume();
        ResetAllTutorials();

        if (TwoPlayerManager.Active && TwoPlayerManager.Instance != null)
        {
            TwoPlayerManager.Instance.StartMatch();
        }
        else if (gameManager != null)
        {
            gameManager.LoadLevel(gameManager.currentLevelIndex);
            if (playerThrow != null)
            {
                playerThrow.inputLocked = false;
                playerThrow.ResetPlayerForNewLevel();
            }
        }
    }

    // 3. SELECT MODE BUTTON
    public void SelectMode()
    {
        ResolveReferences();
        Resume();
        ResetAllTutorials();

        if (TwoPlayerManager.Active && TwoPlayerManager.Instance != null)
            TwoPlayerManager.Instance.StopMatch();

        if (playerThrow != null)
            playerThrow.inputLocked = true;

        if (modeSelectUI != null)
            modeSelectUI.Show();
        else
            Debug.LogWarning("PauseManager: Walang nahanap na ModeSelectUI sa scene!");
    }

    // 4. BACK TO PLAZA BUTTON
    public void GoToMainPlazaHub()
    {
        Time.timeScale = 1f;
        isPaused = false;
        ResetAllTutorials();
        ClearUISelection();

        SceneManager.LoadScene(plazaHubSceneName);
    }

    void ResetAllTutorials()
    {
        SoloInGameTutorial soloTut = FindObjectOfType<SoloInGameTutorial>(true);
        if (soloTut != null)
            soloTut.ResetTutorial();

        InteractiveTutorial interTut = FindObjectOfType<InteractiveTutorial>(true);
        if (interTut != null)
            interTut.ResetTutorial();
    }

    void ClearUISelection()
    {
        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(null);
    }
}