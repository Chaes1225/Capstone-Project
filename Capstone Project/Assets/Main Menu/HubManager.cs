using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

public class HubManager : MonoBehaviour
{
    [Header("References")]
    public Transform playerCapsule;
    public GameObject playButtonUI;

    [Header("Settings")]
    public float moveSpeed = 5f;

    private Vector3 targetPosition;
    private bool isMoving = false;

    // Stores the scene name of the currently selected square
    private string currentSelectedScene = "";

    void Start()
    {
        targetPosition = playerCapsule.position;
        playButtonUI.SetActive(false);
    }

    void Update()
    {
        // 1. Detect clicks on the black squares
        if (Input.GetMouseButtonDown(0))
        {
            Ray ray = Camera.main.ScreenPointToRay(Input.mousePosition);
            if (Physics.Raycast(ray, out RaycastHit hit))
            {
                if (hit.collider.CompareTag("MapSquare"))
                {
                    // Set target destination (keeping the capsule's original Y height)
                    targetPosition = new Vector3(hit.transform.position.x, playerCapsule.position.y, hit.transform.position.z);
                    isMoving = true;
                    playButtonUI.SetActive(false); // Hide button while moving

                    // Grab the scene name from the clicked square
                    MapLocation locationInfo = hit.collider.GetComponent<MapLocation>();
                    if (locationInfo != null)
                    {
                        currentSelectedScene = locationInfo.hubSceneName;
                    }
                    else
                    {
                        Debug.LogWarning("Clicked a MapSquare, but it is missing the MapLocation script!");
                        currentSelectedScene = ""; // Clear it so the play button won't activate
                    }
                }
            }
        }

        // 2. Move the capsule
        if (isMoving)
        {
            playerCapsule.position = Vector3.MoveTowards(playerCapsule.position, targetPosition, moveSpeed * Time.deltaTime);

            // Check if capsule has arrived
            if (Vector3.Distance(playerCapsule.position, targetPosition) < 0.01f)
            {
                isMoving = false;

                // Only show the play button if a valid scene is selected
                if (!string.IsNullOrEmpty(currentSelectedScene))
                {
                    playButtonUI.SetActive(true);
                }
            }
        }
    }

    // 3. Call this function from your UI Play Button's OnClick event
    public void LoadSelectedMap()
    {
        if (!string.IsNullOrEmpty(currentSelectedScene))
        {
            // Using Async for a smoother transition without freezing the editor/game
            SceneManager.LoadSceneAsync(currentSelectedScene);
        }
    }
}