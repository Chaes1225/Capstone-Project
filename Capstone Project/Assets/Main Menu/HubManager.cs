using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using UnityEngine.EventSystems; // 1. ADD THIS NAMESPACE

public class HubManager : MonoBehaviour
{
    [Header("References")]
    public Transform playerCapsule;
    public GameObject playButtonUI;
    public GameObject MAPS;
    //public GameObject Player;

    [Header("Settings")]
    public float moveSpeed = 5f;

    private Vector3 targetPosition;
    private bool isMoving = false;
    private string currentSelectedScene = "";

    void Start()
    {
        targetPosition = playerCapsule.position;
        playButtonUI.SetActive(false);
        
    }

    void Update()
    {
        // 2. ADD THIS SAFETY CHECK: If clicking on UI, do not shoot the raycast!
        if (Input.GetMouseButtonDown(0) && !EventSystem.current.IsPointerOverGameObject())
        {
            Ray ray = Camera.main.ScreenPointToRay(Input.mousePosition);
            if (Physics.Raycast(ray, out RaycastHit hit))
            {
                if (hit.collider.CompareTag("MapSquare"))
                {
                    targetPosition = new Vector3(hit.transform.position.x, playerCapsule.position.y, hit.transform.position.z);
                    isMoving = true;
                    playButtonUI.SetActive(false);

                    MapLocation locationInfo = hit.collider.GetComponent<MapLocation>();
                    if (locationInfo != null)
                    {
                        currentSelectedScene = locationInfo.hubSceneName;
                    }
                    else
                    {
                        currentSelectedScene = "";
                    }
                }
            }
        }

        if (isMoving)
        {
            playerCapsule.position = Vector3.MoveTowards(playerCapsule.position, targetPosition, moveSpeed * Time.deltaTime);

            if (Vector3.Distance(playerCapsule.position, targetPosition) < 0.01f)
            {
                isMoving = false;
                if (!string.IsNullOrEmpty(currentSelectedScene))
                {
                    playButtonUI.SetActive(true);
                }
            }
        }
    }

    public void LoadSelectedMap()
    {
        if (!string.IsNullOrEmpty(currentSelectedScene))
        {
            SceneManager.LoadSceneAsync(currentSelectedScene);
        }
    }
}