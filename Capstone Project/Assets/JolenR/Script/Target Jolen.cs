using UnityEngine;
using TMPro;

public class TargetJolen : MonoBehaviour
{
    [Header("UI Display")]
    [SerializeField] private TextMeshPro angleText; // 3D TextMeshPro component
    [SerializeField] private Vector3 textOffset = new Vector3(0f, 0.75f, 0f);

    private Transform playerBall;
    private Camera mainCamera;

    public void SetupTarget(Transform playerTransform, Camera cam)
    {
        playerBall = playerTransform;
        mainCamera = cam;

        if (mainCamera == null) mainCamera = Camera.main;

        UpdateAngleDisplay();
    }

    private void Update()
    {
        if (playerBall == null) return;

        UpdateAngleDisplay();
    }

    private void LateUpdate()
    {
        // 1. Billboarding: Ensures the text is always upright and directly facing the camera screen
        if (angleText != null && mainCamera != null)
        {
            angleText.transform.position = transform.position + textOffset;
            angleText.transform.rotation = Quaternion.LookRotation(mainCamera.transform.forward, Vector3.up);
        }
    }

    private void UpdateAngleDisplay()
    {
        if (playerBall == null || angleText == null) return;

        // Vector from player jolen to this target jolen
        Vector3 directionToTarget = transform.position - playerBall.position;

        // 1. Horizontal bearing angle relative to world forward (Z-axis)
        float horizontalAngle = Mathf.Atan2(directionToTarget.x, directionToTarget.z) * Mathf.Rad2Deg;
        if (horizontalAngle < 0) horizontalAngle += 360f;

        // 2. Vertical elevation angle
        float horizontalDistance = new Vector2(directionToTarget.x, directionToTarget.z).magnitude;
        float elevationAngle = Mathf.Atan2(directionToTarget.y, horizontalDistance) * Mathf.Rad2Deg;

        // Display horizontal angle and elevation angle
        angleText.text = $"{horizontalAngle:F1}°";
    }
}