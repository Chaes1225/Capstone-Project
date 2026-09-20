using UnityEngine;
using TMPro;

public class TargetJolen : MonoBehaviour
{
    [Header("UI Display")]
    [SerializeField] private TextMeshPro angleText;
    [SerializeField] private Vector3 textOffset = new Vector3(0f, 0.85f, 0f);

    [Header("Score & Hit Settings")]
    [SerializeField] private int pointsOnHit = 100;
    [SerializeField] private GameObject hitEffectPrefab; // Optional: Particle or pop effect
    [SerializeField] private string playerTag = "Player";

    private Transform playerBall;
    private Camera mainCamera;
    private bool isDestroyed = false;

    public void SetupTarget(Transform playerTransform, Camera cam)
    {
        playerBall = playerTransform;
        mainCamera = cam;

        if (mainCamera == null) mainCamera = Camera.main;

        UpdateAngleDisplay();
    }

    private void Update()
    {
        if (playerBall == null || isDestroyed) return;
        UpdateAngleDisplay();
    }

    private void LateUpdate()
    {
        if (angleText != null && mainCamera != null && !isDestroyed)
        {
            angleText.transform.position = transform.position + textOffset;
            angleText.transform.rotation = Quaternion.LookRotation(mainCamera.transform.forward, Vector3.up);
        }
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (isDestroyed) return;

        // Check if hit by the player's jolen
        if (collision.gameObject.CompareTag(playerTag) || collision.gameObject.GetComponent<Shoot>() != null)
        {
            HitTarget();
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (isDestroyed) return;

        // Supports trigger colliders as well
        if (other.CompareTag(playerTag) || other.GetComponent<Shoot>() != null)
        {
            HitTarget();
        }
    }

    private void HitTarget()
    {
        isDestroyed = true;

        // Use JolenGameManager instead of GameManager
        if (JolenGameManager.Instance != null)
        {
            JolenGameManager.Instance.AddScore(pointsOnHit);
        }

        if (hitEffectPrefab != null)
        {
            Instantiate(hitEffectPrefab, transform.position, Quaternion.identity);
        }

        Destroy(gameObject);
    }

    private void UpdateAngleDisplay()
    {
        if (playerBall == null || angleText == null) return;

        Vector3 toTarget = transform.position - playerBall.position;
        float horizontalDistance = new Vector2(toTarget.x, toTarget.z).magnitude;
        float heightDifference = toTarget.y;

        float requiredYaw = Mathf.Atan2(toTarget.x, toTarget.z) * Mathf.Rad2Deg;
        if (requiredYaw < 0) requiredYaw += 360f;

        float launchSpeed = 15f;
        float gravity = Mathf.Abs(Physics.gravity.y);
        float requiredPitch = CalculateRequiredPitchAngle(launchSpeed, horizontalDistance, heightDifference, gravity);

        angleText.text = $"Aim: {requiredYaw:F1}°\nArc: {requiredPitch:F1}°";
    }

    private float CalculateRequiredPitchAngle(float v, float x, float y, float g)
    {
        float v2 = v * v;
        float v4 = v2 * v2;
        float underRoot = v4 - g * (g * (x * x) + 2f * y * v2);

        if (underRoot >= 0)
        {
            float tanTheta = (v2 - Mathf.Sqrt(underRoot)) / (g * x);
            return Mathf.Atan(tanTheta) * Mathf.Rad2Deg;
        }

        return Mathf.Atan2(y, x) * Mathf.Rad2Deg;
    }
}