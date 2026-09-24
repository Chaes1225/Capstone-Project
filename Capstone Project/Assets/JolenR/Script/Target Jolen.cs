using UnityEngine;
using TMPro;

public class TargetJolen : MonoBehaviour
{
    [Header("Sequence & Color Settings")]
    public int targetIndex = 1;
    [SerializeField] private MeshRenderer meshRenderer;

    [Header("UI Display")]
    [SerializeField] private TextMeshPro angleText;
    [SerializeField] private Vector3 textOffset = new Vector3(0f, 0.85f, 0f);

    [Header("Score & Hit Settings")]
    [SerializeField] private int pointsOnHit = 100;
    [SerializeField] private GameObject hitEffectPrefab;
    [SerializeField] private string playerTag = "Player";

    private Transform playerBall;
    private Camera mainCamera;
    private Rigidbody rb;
    private Vector3 initialPosition; // Lock position para hindi tumalsik sa labas
    private bool isDestroyed = false;
    private float wrongHitCooldown = 0f;

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        if (rb != null)
        {
            // I-lock ang posisyon para kahit mabigat ang bumangga, hindi ito lilipad palabas ng mapa
            rb.isKinematic = true;
        }
    }

    public void SetupTarget(Transform playerTransform, Camera cam, int orderNumber, Color targetColor)
    {
        playerBall = playerTransform;
        mainCamera = cam;
        targetIndex = orderNumber;
        initialPosition = transform.position; // Itala ang orihinal na pwesto sa sahig

        if (mainCamera == null) mainCamera = Camera.main;

        if (meshRenderer == null) meshRenderer = GetComponent<MeshRenderer>();
        if (meshRenderer != null)
        {
            meshRenderer.material.color = targetColor;
        }

        if (JolenGameManager.Instance != null)
        {
            JolenGameManager.Instance.RegisterTarget();
        }

        UpdateAngleDisplay();
    }

    private void Update()
    {
        if (wrongHitCooldown > 0f)
        {
            wrongHitCooldown -= Time.deltaTime;
        }

        if (isDestroyed) return;

        // SIGURADUHING HINDI NALALAGLAG O LUMULUBOG SA SAHIG:
        // Kung sakaling may impact na nagtulak sa kanya pababa o palabas, ibalik sa posisyon
        if (transform.position.y < initialPosition.y - 0.5f || Vector3.Distance(transform.position, initialPosition) > 1.5f)
        {
            transform.position = initialPosition;
            if (rb != null)
            {
                rb.velocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }
        }

        if (playerBall != null)
        {
            UpdateAngleDisplay();
        }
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

        if (collision.gameObject.CompareTag(playerTag) || collision.gameObject.GetComponent<Shoot>() != null)
        {
            Shoot shooter = collision.gameObject.GetComponent<Shoot>();
            CheckHitSequence(shooter, collision.rigidbody);
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (isDestroyed) return;

        if (other.CompareTag(playerTag) || other.GetComponent<Shoot>() != null)
        {
            Shoot shooter = other.GetComponent<Shoot>();
            CheckHitSequence(shooter, other.attachedRigidbody);
        }
    }

    private void CheckHitSequence(Shoot shooter, Rigidbody playerRb)
    {
        int requiredIndex = (JolenGameManager.Instance != null) ? JolenGameManager.Instance.GetCurrentRequiredIndex() : 1;

        // 1. TAMANG TARGET: Dito lang puwedeng mawala ang target
        if (targetIndex == requiredIndex)
        {
            if (shooter != null)
            {
                shooter.OnTargetHitSuccess();
            }
            HitTarget();
        }
        else
        {
            // 2. MALING TARGET: Hinding-hindi mawawala!
            if (wrongHitCooldown <= 0f)
            {
                wrongHitCooldown = 1.0f;

                Debug.LogWarning($"Maling bola #{targetIndex}! Nanatili sa pwesto at lalong bumigat ang jolen mo.");

                if (shooter != null)
                {
                    shooter.IncreaseWeightPenalty();
                }

                if (JolenGameManager.Instance != null)
                {
                    JolenGameManager.Instance.AddScore(-50);
                }

                // Patalbugin pabalik ang mabigat na player ball para hindi sumiksik sa loob ng target
                if (playerRb != null)
                {
                    Vector3 bounceDirection = (playerRb.position - transform.position).normalized;
                    bounceDirection.y = 0.1f;
                    playerRb.velocity = Vector3.zero; // pigilan ang baon
                    playerRb.AddForce(bounceDirection * 7f, ForceMode.Impulse);
                }
            }

            // Manatili sa orihinal na posisyon
            transform.position = initialPosition;
        }
    }

    private void HitTarget()
    {
        isDestroyed = true;

        if (hitEffectPrefab != null)
        {
            Instantiate(hitEffectPrefab, transform.position, Quaternion.identity);
        }

        // TATAWAGIN ANG GAMEMANAGER (Doon mag-ti-trigger ang SlowMo kapag huli na ito)
        if (JolenGameManager.Instance != null)
        {
            JolenGameManager.Instance.TargetDestroyed(pointsOnHit);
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

        angleText.text = $"#{targetIndex}\nAim: {requiredYaw:F1}°\nArc: {requiredPitch:F1}°";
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