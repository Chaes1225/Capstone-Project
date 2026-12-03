using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

public class MainMenuManager : MonoBehaviour
{
    [Header("UI Panels")]
    public GameObject titleScreenPanel;
    public GameObject characterSelectionPanel;
    public GameObject creditsPanel;

    [Header("Character Carousel Settings")]
    [Tooltip("Drag your 3D character preview objects here (matching the character prefabs)")]
    public GameObject[] characterModels;
    private int currentCharacterIndex = 0;

    [Header("Map References")]
    [Tooltip("Drag the GameObject holding your HubManager script here")]
    public HubManager mapHubManager;

    [Header("Spawner Reference")]
    public CharacterSpawner mapCharacterSpawner;

    private const string CharacterPrefKey = "SelectedCharacterID";

    /// <summary>Set by the Plaza Hub option menu: when true, the main scene opens straight on character selection.</summary>
    public static bool OpenCharacterSelectOnLoad = false;

    private void Start()
    {
        // 1. Ensure time scale is unpaused when opening menu
        Time.timeScale = 1f;

        // 2. Unlock and show cursor for menu navigation
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        // 3. Load saved character ID and validate against array bounds
        currentCharacterIndex = PlayerPrefs.GetInt(CharacterPrefKey, 0);

        if (characterModels != null && characterModels.Length > 0)
        {
            if (currentCharacterIndex < 0 || currentCharacterIndex >= characterModels.Length)
            {
                currentCharacterIndex = 0;
            }
        }
        else
        {
            currentCharacterIndex = 0;
        }

        ShowTitleScreen();

        // Coming back from the Plaza Hub's "Character Select" button
        if (OpenCharacterSelectOnLoad)
        {
            OpenCharacterSelectOnLoad = false;
            StartCoroutine(OpenCharacterSelectNextFrame());
        }
    }

    // Does what the Play button does: show the selection screen AND move the camera to the character spot.
    // Waits one frame so the camera script has finished its own Start first.
    private IEnumerator OpenCharacterSelectNextFrame()
    {
        yield return null;

        GoToCharacterSelection();

        MenuCameraOrbit orbit = FindObjectOfType<MenuCameraOrbit>();
        if (orbit != null) orbit.EnterCharacterSelect();
    }

    public void ShowTitleScreen()
    {
        // Ensure cursor is usable
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        if (titleScreenPanel != null) titleScreenPanel.SetActive(true);
        if (characterSelectionPanel != null) characterSelectionPanel.SetActive(false);
        if (creditsPanel != null) creditsPanel.SetActive(false);

        if (mapHubManager != null)
        {
            if (mapHubManager.MAPS != null) mapHubManager.MAPS.SetActive(false);
            if (mapHubManager.playerCapsule != null) mapHubManager.playerCapsule.gameObject.SetActive(false);
            mapHubManager.enabled = false;
        }

        ToggleAllCharacters(false);
    }

    public void GoToCharacterSelection()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        if (titleScreenPanel != null) titleScreenPanel.SetActive(false);
        if (characterSelectionPanel != null) characterSelectionPanel.SetActive(true);
        if (creditsPanel != null) creditsPanel.SetActive(false);

        if (mapHubManager != null)
        {
            if (mapHubManager.MAPS != null) mapHubManager.MAPS.SetActive(false);
            if (mapHubManager.playerCapsule != null) mapHubManager.playerCapsule.gameObject.SetActive(false);
            mapHubManager.enabled = false;
        }

        UpdateCharacterDisplay();
    }

    // --- CREDITS FLOW ---

    public void OpenCredits()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        if (titleScreenPanel != null) titleScreenPanel.SetActive(false);
        if (characterSelectionPanel != null) characterSelectionPanel.SetActive(false);
        if (creditsPanel != null) creditsPanel.SetActive(true);
    }

    public void CloseCredits()
    {
        ShowTitleScreen();
    }

    // --- CAROUSEL LOGIC ---

    public void NextCharacter()
    {
        if (characterModels == null || characterModels.Length == 0) return;

        currentCharacterIndex = (currentCharacterIndex + 1) % characterModels.Length;
        UpdateCharacterDisplay();
    }

    public void PreviousCharacter()
    {
        if (characterModels == null || characterModels.Length == 0) return;

        currentCharacterIndex--;
        if (currentCharacterIndex < 0)
        {
            currentCharacterIndex = characterModels.Length - 1;
        }
        UpdateCharacterDisplay();
    }

    private void UpdateCharacterDisplay()
    {
        ToggleAllCharacters(false);

        if (characterModels != null && characterModels.Length > 0)
        {
            if (currentCharacterIndex >= 0 && currentCharacterIndex < characterModels.Length)
            {
                if (characterModels[currentCharacterIndex] != null)
                {
                    characterModels[currentCharacterIndex].SetActive(true);
                }
            }
        }
    }

    private void ToggleAllCharacters(bool state)
    {
        if (characterModels == null) return;

        for (int i = 0; i < characterModels.Length; i++)
        {
            if (characterModels[i] != null)
            {
                characterModels[i].SetActive(state);
            }
        }
    }

    // Triggered by the central "Play" button in the character select screen
    public void SelectAndPlay()
    {
        PlayerPrefs.SetInt(CharacterPrefKey, currentCharacterIndex);
        PlayerPrefs.Save();

        // Pass the updated index to the spawner so it creates the chosen model for gameplay
        if (mapCharacterSpawner != null)
        {
            mapCharacterSpawner.SetCharacter(currentCharacterIndex);
        }

        Time.timeScale = 1f;
        SceneManager.LoadScene("PLAZA HUB");
    }

    // --- STANDARD FLOW ---

    public void GoToMaps()
    {
        if (titleScreenPanel != null) titleScreenPanel.SetActive(false);
        if (characterSelectionPanel != null) characterSelectionPanel.SetActive(false);
        if (creditsPanel != null) creditsPanel.SetActive(false);

        ToggleAllCharacters(false);

        if (mapHubManager != null)
        {
            if (mapHubManager.MAPS != null) mapHubManager.MAPS.SetActive(true);
            if (mapHubManager.playerCapsule != null) mapHubManager.playerCapsule.gameObject.SetActive(true);
            mapHubManager.enabled = true;
        }
    }

    public void BackToTitleScreen()
    {
        ShowTitleScreen();
    }

    public void BackToCharacterSelection()
    {
        GoToCharacterSelection();

        if (mapHubManager != null)
        {
            if (mapHubManager.playButtonUI != null) mapHubManager.playButtonUI.SetActive(false);
            if (mapHubManager.MAPS != null) mapHubManager.MAPS.SetActive(false);
            if (mapHubManager.playerCapsule != null) mapHubManager.playerCapsule.gameObject.SetActive(false);
        }
    }

    public void QuitGame()
    {
        Application.Quit();
    }
}