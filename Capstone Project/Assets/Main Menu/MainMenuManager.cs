using UnityEngine;

public class MainMenuManager : MonoBehaviour
{
    [Header("UI Panels")]
    public GameObject titleScreenPanel;
    public GameObject characterSelectionPanel;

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

    private void Start()
    {
        // Load the previously saved character index so the carousel opens to the right character
        currentCharacterIndex = PlayerPrefs.GetInt(CharacterPrefKey, 0);

        if (characterModels != null && characterModels.Length > 0)
        {
            if (currentCharacterIndex < 0 || currentCharacterIndex >= characterModels.Length)
            {
                currentCharacterIndex = 0;
            }
        }

        ShowTitleScreen();
    }

    public void ShowTitleScreen()
    {
        if (titleScreenPanel != null) titleScreenPanel.SetActive(true);
        if (characterSelectionPanel != null) characterSelectionPanel.SetActive(false);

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
        if (titleScreenPanel != null) titleScreenPanel.SetActive(false);
        if (characterSelectionPanel != null) characterSelectionPanel.SetActive(true);

        if (mapHubManager != null)
        {
            if (mapHubManager.MAPS != null) mapHubManager.MAPS.SetActive(false);
            if (mapHubManager.playerCapsule != null) mapHubManager.playerCapsule.gameObject.SetActive(false);
            mapHubManager.enabled = false;
        }

        UpdateCharacterDisplay();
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

        // Matches the updated method name in CharacterSpawner.cs
        if (mapCharacterSpawner != null)
        {
            mapCharacterSpawner.SetCharacter(currentCharacterIndex);
        }

        GoToMaps();
    }

    // --- STANDARD FLOW ---

    public void GoToMaps()
    {
        if (titleScreenPanel != null) titleScreenPanel.SetActive(false);
        if (characterSelectionPanel != null) characterSelectionPanel.SetActive(false);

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