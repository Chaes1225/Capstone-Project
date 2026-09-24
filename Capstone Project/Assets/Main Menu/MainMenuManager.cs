using UnityEngine;

public class MainMenuManager : MonoBehaviour
{
    [Header("UI Panels")]
    public GameObject titleScreenPanel;
    public GameObject characterSelectionPanel;

    [Header("Character Carousel Settings")]
    [Tooltip("Drag your 3D character models (e.g., Capsules) here")]
    public GameObject[] characterModels;
    private int currentCharacterIndex = 0;

    [Header("Map References")]
    [Tooltip("Drag the GameObject holding your HubManager script here")]
    public HubManager mapHubManager;

    [Header("Spawner Reference")]
    public CharacterSpawner mapCharacterSpawner;

    private void Start()
    {
        ShowTitleScreen();
    }

    public void ShowTitleScreen()
    {
        titleScreenPanel.SetActive(true);
        characterSelectionPanel.SetActive(false);

        mapHubManager.MAPS.SetActive(false);
        mapHubManager.playerCapsule.gameObject.SetActive(false);

        ToggleAllCharacters(false); // Hide carousel characters on the title screen

        // Turn off the 3D map interactions
        if (mapHubManager != null) mapHubManager.enabled = false;
    }

    public void GoToCharacterSelection()
    {
        titleScreenPanel.SetActive(false);
        characterSelectionPanel.SetActive(true);

        mapHubManager.MAPS.SetActive(false); // Ensure map is hidden
        mapHubManager.playerCapsule.gameObject.SetActive(false); // Ensure map player is hidden

        UpdateCharacterDisplay(); // Show the currently selected character from the array

        if (mapHubManager != null) mapHubManager.enabled = false;
    }

    // --- CAROUSEL LOGIC ---

    public void NextCharacter()
    {
        currentCharacterIndex++;
        if (currentCharacterIndex >= characterModels.Length)
        {
            currentCharacterIndex = 0; // Loop back to the start
        }
        UpdateCharacterDisplay();
    }

    public void PreviousCharacter()
    {
        currentCharacterIndex--;
        if (currentCharacterIndex < 0)
        {
            currentCharacterIndex = characterModels.Length - 1; // Loop to the end
        }
        UpdateCharacterDisplay();
    }

    private void UpdateCharacterDisplay()
    {
        ToggleAllCharacters(false); // Turn them all off first

        // Turn on only the currently selected one
        if (characterModels.Length > 0 && characterModels[currentCharacterIndex] != null)
        {
            characterModels[currentCharacterIndex].SetActive(true);
        }
    }

    private void ToggleAllCharacters(bool state)
    {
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
        PlayerPrefs.SetInt("SelectedCharacterID", currentCharacterIndex);
        PlayerPrefs.Save();

        // NEW: Tell the Spawner to generate the model right now!
        if (mapCharacterSpawner != null)
        {
            mapCharacterSpawner.SpawnSelectedCharacter();
        }
        GoToMaps();
    }

    // --- STANDARD FLOW ---

    public void GoToMaps()
    {
        titleScreenPanel.SetActive(false);
        characterSelectionPanel.SetActive(false);

        ToggleAllCharacters(false); // Hide the selection models so they don't block the map view

        mapHubManager.MAPS.SetActive(true);
        mapHubManager.playerCapsule.gameObject.SetActive(true);

        // Turn the 3D map interactions back on!
        if (mapHubManager != null) mapHubManager.enabled = true;
    }

    public void BackToTitleScreen()
    {
        ShowTitleScreen();
    }

    public void BackToCharacterSelection()
    {
        GoToCharacterSelection();
        mapHubManager.playButtonUI.SetActive(false);
        mapHubManager.MAPS.SetActive(false);
        mapHubManager.playerCapsule.gameObject.SetActive(false);
    }

    public void QuitGame()
    {
        Application.Quit();
    }
}