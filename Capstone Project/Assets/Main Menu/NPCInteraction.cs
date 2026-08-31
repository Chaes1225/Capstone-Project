using UnityEngine;
using UnityEngine.SceneManagement;

public class NPCInteraction : MonoBehaviour
{
    [Header("Target Mini-Game")]
    [Tooltip("Type the exact name of the scene to load (e.g., 'Tirador')")]
    public string sceneToLoad;

    [Header("UI Prompt")]
    [Tooltip("Assign a UI element (like a 'Press E to Play' Text/Canvas) to show when in range")]
    public GameObject interactionPromptUI;

    private bool isPlayerInRange = false;

    private void Start()
    {
        // Ensure the prompt is hidden by default
        if (interactionPromptUI != null)
        {
            interactionPromptUI.SetActive(false);
        }
    }

    private void Update()
    {
        // Listen for the 'E' key press only if the player is close enough
        if (isPlayerInRange && Input.GetKeyDown(KeyCode.E))
        {
            StartMiniGame();
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        // Check if the object entering the trigger is the Player
        if (other.CompareTag("Player"))
        {
            isPlayerInRange = true;
            if (interactionPromptUI != null)
            {
                interactionPromptUI.SetActive(true);
            }
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (other.CompareTag("Player"))
        {
            isPlayerInRange = false;
            if (interactionPromptUI != null)
            {
                interactionPromptUI.SetActive(false);
            }
        }
    }

    private void StartMiniGame()
    {
        // Use LoadSceneAsync to prevent the game from freezing during the transition
        if (!string.IsNullOrEmpty(sceneToLoad))
        {
            SceneManager.LoadSceneAsync(sceneToLoad);
        }
        else
        {
            Debug.LogWarning("Scene to load is empty on " + gameObject.name);
        }
    }
}