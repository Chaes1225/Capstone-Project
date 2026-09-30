using UnityEngine;

public class CharacterSpawner : MonoBehaviour
{
    [Header("Spawn Settings")]
    public Transform playerController;
    public GameObject[] characterVisualPrefabs;

    [Tooltip("Check this for Hub/Gameplay scenes. Uncheck it for the Main Menu scene.")]
    public bool spawnOnAwake = true;

    private GameObject currentSpawnedModel;

    private void Awake()
    {
        // Automatically spawn when the scene loads if this is a gameplay level
        if (spawnOnAwake)
        {
            SpawnSelectedCharacter();
        }
    }

    // Triggered manually by MainMenuManager OR automatically by Awake
    public void SpawnSelectedCharacter()
    {
        int selectedID = PlayerPrefs.GetInt("SelectedCharacterID", 0);

        if (selectedID < 0 || selectedID >= characterVisualPrefabs.Length)
        {
            selectedID = 0;
        }

        // Destroy the previous model if one exists
        if (currentSpawnedModel != null)
        {
            Destroy(currentSpawnedModel);
        }

        if (characterVisualPrefabs.Length > 0 && characterVisualPrefabs[selectedID] != null)
        {
            currentSpawnedModel = Instantiate(
                characterVisualPrefabs[selectedID],
                playerController.position,
                playerController.rotation
            );

            // Force it to be visible and inherit the controller's exact scale
            currentSpawnedModel.SetActive(true);
            currentSpawnedModel.transform.SetParent(playerController);
            currentSpawnedModel.transform.localPosition = Vector3.zero;
            currentSpawnedModel.transform.localRotation = Quaternion.identity;
            currentSpawnedModel.transform.localScale = Vector3.one;

            // Link the Animator if this is a gameplay scene
            Animator spawnedAnim = currentSpawnedModel.GetComponentInChildren<Animator>();
            PlayerMovement movementScript = playerController.GetComponent<PlayerMovement>();

            if (spawnedAnim != null && movementScript != null)
            {
                movementScript.characterAnimator = spawnedAnim;
            }
        }
    }
}