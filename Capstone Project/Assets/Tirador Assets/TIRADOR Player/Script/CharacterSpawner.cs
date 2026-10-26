using UnityEngine;

public class CharacterSpawner : MonoBehaviour
{
    [Header("Spawn Settings")]
    [Tooltip("The root controller object in the scene (e.g., PLAYER HOLDER)")]
    public Transform playerController;

    [Tooltip("Check this for Gameplay/Level/Hub scenes. Uncheck it for the Main Menu character selection scene.")]
    public bool spawnOnAwake = true;

    [Header("Character Visual Prefabs")]
    [Tooltip("Array of character visual prefabs (MC 1, MC 2, MC 3, Nena, etc.)")]
    public GameObject[] characterVisualPrefabs;

    private int currentIndex = 0;
    private GameObject currentSpawnedModel;

    private const string CharacterPrefKey = "SelectedCharacterID";

    void Awake()
    {
        // 1. Fetch saved character ID from PlayerPrefs
        currentIndex = PlayerPrefs.GetInt(CharacterPrefKey, 0);

        // 2. Validate index bounds against prefab array length
        if (characterVisualPrefabs == null || characterVisualPrefabs.Length == 0)
        {
            Debug.LogWarning("[CharacterSpawner] No character visual prefabs assigned!");
            return;
        }

        if (currentIndex < 0 || currentIndex >= characterVisualPrefabs.Length)
        {
            currentIndex = 0;
            PlayerPrefs.SetInt(CharacterPrefKey, 0);
            PlayerPrefs.Save();
        }

        // 3. Auto-spawn on level load if enabled
        if (spawnOnAwake)
        {
            SpawnCurrentCharacter();
        }
    }

    /// <summary>
    /// Spawns the character model at currentIndex and binds components.
    /// </summary>
    public void SpawnCurrentCharacter()
    {
        if (characterVisualPrefabs == null || characterVisualPrefabs.Length == 0) return;

        // Clean up previous preview/model if swapping in real-time
        if (currentSpawnedModel != null)
        {
            Destroy(currentSpawnedModel);
        }

        Transform targetParent = (playerController != null) ? playerController : this.transform;

        if (characterVisualPrefabs[currentIndex] == null)
        {
            Debug.LogError($"[CharacterSpawner] Character prefab at index {currentIndex} is null!");
            return;
        }

        // Instantiate model under the parent
        currentSpawnedModel = Instantiate(characterVisualPrefabs[currentIndex], targetParent);

        // Calculate offset so feet align to the bottom of the capsule collider instead of its center
        Vector3 spawnLocalPosition = Vector3.zero;
        CapsuleCollider col = targetParent.GetComponent<CapsuleCollider>();
        if (col != null)
        {
            float footOffsetY = col.center.y - (col.height * 0.5f);
            spawnLocalPosition = new Vector3(0f, footOffsetY, 0f);
        }

        // Apply corrected transform values
        currentSpawnedModel.transform.localPosition = spawnLocalPosition;
        currentSpawnedModel.transform.localRotation = Quaternion.identity;
        currentSpawnedModel.transform.localScale = Vector3.one;

        // Notify PlayerMovement and PlayerShoot on playerController to refresh references
        if (playerController != null)
        {
            PlayerMovement mover = playerController.GetComponent<PlayerMovement>();
            if (mover != null)
            {
                mover.InitializeComponents();
            }

            PlayerShoot shooter = playerController.GetComponent<PlayerShoot>();
            if (shooter != null)
            {
                shooter.RefreshFirePoint();
            }
        }
    }

    /// <summary>
    /// Hook this to the UI Right Arrow button in the Character Select Menu.
    /// </summary>
    public void NextCharacter()
    {
        if (characterVisualPrefabs == null || characterVisualPrefabs.Length == 0) return;

        // Dynamically wrap around based on the total number of prefabs
        currentIndex = (currentIndex + 1) % characterVisualPrefabs.Length;
        SaveAndRefresh();
    }

    /// <summary>
    /// Hook this to the UI Left Arrow button in the Character Select Menu.
    /// </summary>
    public void PreviousCharacter()
    {
        if (characterVisualPrefabs == null || characterVisualPrefabs.Length == 0) return;

        currentIndex--;
        if (currentIndex < 0)
        {
            currentIndex = characterVisualPrefabs.Length - 1;
        }
        SaveAndRefresh();
    }

    private void SaveAndRefresh()
    {
        PlayerPrefs.SetInt(CharacterPrefKey, currentIndex);
        PlayerPrefs.Save();
        SpawnCurrentCharacter();
    }

    /// <summary>
    /// Manually force a specific character index by code if needed.
    /// </summary>
    public void SetCharacter(int index)
    {
        if (characterVisualPrefabs == null || index < 0 || index >= characterVisualPrefabs.Length) return;

        currentIndex = index;
        SaveAndRefresh();
    }
}