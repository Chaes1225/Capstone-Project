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
    public CharacterSpawner mapCharacterSpawner; // NEW: Added this back!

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

        ToggleAllCharacters(false);

        if (mapHubManager != null) mapHubManager.enabled = false;
    }

    public void GoToCharacterSelection()
    {
        titleScreenPanel.SetActive(false);
        characterSelectionPanel.SetActive(true);

        mapHubManager.MAPS.SetActive(false);
        mapHubManager.playerCapsule.gameObject.SetActive(false);

        UpdateCharacterDisplay();

        if (mapHubManager != null) mapHubManager.enabled = false;
    }

    public void NextCharacter()
    {
        currentCharacterIndex++;
        if (currentCharacterIndex >= characterModels.Length)
        {
            currentCharacterIndex = 0;
        }
        UpdateCharacterDisplay();
    }

    public void PreviousCharacter()
    {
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

    public void SelectAndPlay()
    {
        PlayerPrefs.SetInt("SelectedCharacterID", currentCharacterIndex);
        PlayerPrefs.Save();

        // NEW: Tell the spawner to instantiate the model on the map!
        if (mapCharacterSpawner != null)
        {
            mapCharacterSpawner.SpawnSelectedCharacter();
        }

        GoToMaps();
    }

    public void GoToMaps()
    {
        titleScreenPanel.SetActive(false);
        characterSelectionPanel.SetActive(false);

        ToggleAllCharacters(false);

        mapHubManager.MAPS.SetActive(true);
        mapHubManager.playerCapsule.gameObject.SetActive(true);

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