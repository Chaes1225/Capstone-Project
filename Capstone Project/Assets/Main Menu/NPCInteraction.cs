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

    [Header("Breathing Effect")]
    [Tooltip("Bilis ng paglaki at pagliit ng button")]
    public float breathSpeed = 3.5f;
    [Tooltip("Laki ng pag-expand (0.08 = 8% mas malaki sa original size)")]
    public float breathAmount = 0.08f;

    private bool isPlayerInRange = false;
    private Vector3 originalScale;
    private float breathTimer = 0f;

    private void Start()
    {
        if (interactionPromptUI != null)
        {
            originalScale = interactionPromptUI.transform.localScale;
            interactionPromptUI.SetActive(false);
        }
    }

    private void Update()
    {
        if (isPlayerInRange)
        {
            // Breathing effect habang nakalabas ang prompt
            if (interactionPromptUI != null && interactionPromptUI.activeSelf)
            {
                breathTimer += Time.deltaTime * breathSpeed;
                float scaleOffset = Mathf.Sin(breathTimer) * breathAmount;
                interactionPromptUI.transform.localScale = originalScale * (1f + scaleOffset);
            }

            // Listen for the 'E' key press only if the player is close enough
            if (Input.GetKeyDown(KeyCode.E))
            {
                StartMiniGame();
            }
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Player"))
        {
            isPlayerInRange = true;
            breathTimer = 0f;

            if (interactionPromptUI != null)
            {
                interactionPromptUI.transform.localScale = originalScale;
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
                interactionPromptUI.transform.localScale = originalScale;
                interactionPromptUI.SetActive(false);
            }
        }
    }

    private void StartMiniGame()
    {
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