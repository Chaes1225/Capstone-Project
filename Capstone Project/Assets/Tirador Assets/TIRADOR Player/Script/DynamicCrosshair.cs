using UnityEngine;
using UnityEngine.UI;

public class DynamicCrosshair : MonoBehaviour
{
    public Image crosshairImage;
    public Transform playerCamera;
    public float range = 50f;

    private Color defaultColor = Color.white;
    private Color targetColor = Color.red;

    void Update()
    {
        RaycastHit hit;
        // Cast a invisible line from the center of the camera forward
        if (Physics.Raycast(playerCamera.position, playerCamera.forward, out hit, range))
        {
            if (hit.collider.CompareTag("Target"))
            {
                crosshairImage.color = targetColor;
                return;
            }
        }
        crosshairImage.color = defaultColor;
    }
}