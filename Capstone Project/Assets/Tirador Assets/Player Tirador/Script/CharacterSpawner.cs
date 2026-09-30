using UnityEngine;

public class CharacterSpawner : MonoBehaviour
{
    [Header("Spawn Settings")]
    [Tooltip("The object that handles movement (e.g., PLAYER HOLDER or playerCapsule)")]
    public Transform playerController;

    [Tooltip("Check this for Hub/Gameplay scenes. Uncheck it for the Main Menu scene.")]
    public bool spawnOnAwake = true;

    

    [Tooltip("Array of character visual prefabs. MUST match the order from the Main Menu!")]
    public GameObject[] characterVisualPrefabs;

    void Awake()
    {
        // Automatically spawn when the scene loads if this is a gameplay level
        if (spawnOnAwake)
        {
            SpawnSelectedCharacter();
        }
    }

    public void SpawnSelectedCharacter()
    {
        // 1. Retrieve the saved character ID (Defaults to 0 if nothing is saved)
        int selectedID = PlayerPrefs.GetInt("SelectedCharacterID", 0);

        // 2. Safety Check: Ensure the ID isn't out of bounds
        if (selectedID < 0 || selectedID >= characterVisualPrefabs.Length)
        {
            Debug.LogWarning("Saved Character ID is out of bounds. Defaulting to Character 0.");
            selectedID = 0;
        }

        // 3. Spawn the character model
        if (characterVisualPrefabs[selectedID] != null)
        {
            // Instantiate the model at the controller's exact position and rotation
            GameObject spawnedModel = Instantiate(
                characterVisualPrefabs[selectedID],
                playerController.position,
                playerController.rotation
            );

            // 4. Parent the model to the controller so it moves when the controller moves
            spawnedModel.transform.SetParent(playerController);

            // 5. (Optional) Zero out local position/rotation just in case the prefab had offsets
            spawnedModel.transform.localPosition = Vector3.zero;
            spawnedModel.transform.localRotation = Quaternion.identity;

            spawnedModel.transform.localScale = Vector3.one;
        }
    }
}