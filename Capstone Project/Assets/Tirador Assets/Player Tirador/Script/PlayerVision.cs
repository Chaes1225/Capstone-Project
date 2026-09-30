using UnityEngine;

public class PlayerVision : MonoBehaviour
{
    [Header("Settings")]
    public float viewDistance = 50f; // Increased because the ray now travels from the camera in the sky

    [Header("References")]
    [Tooltip("Drag your Main Camera here")]
    public Camera playerCamera;

    [Tooltip("Drag your Red Dot UI element (RectTransform) here")]
    public RectTransform crosshairUI;

    private RockItem currentRock;

    // Variables to store data for the Gizmo
    private Vector3 hitPosition;
    private bool isHitting;
    private Ray gizmoRay;

    void Update()
    {
        if (playerCamera == null) playerCamera = Camera.main;

        // 1. Determine where the crosshair is on the screen
        // If assigned, it uses the exact UI dot location (works for moving or centered dots).
        // If empty, it defaults to the exact center of your screen.
        Vector3 screenPosition = crosshairUI != null ? crosshairUI.position : new Vector3(Screen.width / 2f, Screen.height / 2f, 0f);

        // 2. Shoot a ray out of the camera passing directly through that screen point
        Ray ray = playerCamera.ScreenPointToRay(screenPosition);
        gizmoRay = ray; // Store for the Gizmo

        if (Physics.Raycast(ray, out RaycastHit hit, viewDistance))
        {
            isHitting = true;
            hitPosition = hit.point;

            RockItem hitRock = hit.collider.GetComponent<RockItem>();

            if (hitRock != null)
            {
                if (currentRock != hitRock)
                {
                    ClearTarget();
                    currentRock = hitRock;
                    currentRock.ShowWeight();
                }
            }
            else
            {
                ClearTarget();
            }
        }
        else
        {
            isHitting = false;
            ClearTarget();
        }
    }

    void ClearTarget()
    {
        if (currentRock != null)
        {
            currentRock.HideWeight();
            currentRock = null;
        }
    }

    void OnDrawGizmos()
    {
        if (Application.isPlaying)
        {
            if (isHitting)
            {
                Gizmos.color = Color.green;
                Gizmos.DrawLine(gizmoRay.origin, hitPosition);
                Gizmos.DrawSphere(hitPosition, 0.15f);
            }
            else
            {
                Gizmos.color = Color.red;
                Gizmos.DrawRay(gizmoRay.origin, gizmoRay.direction * viewDistance);
            }
        }
    }
}