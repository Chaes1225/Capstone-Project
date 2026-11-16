using UnityEngine;

public class JolenPowerUp : MonoBehaviour
{
    [Header("Power-Up Settings")]
    [SerializeField] private float timeBonus = 15f;
    [SerializeField] private int scoreBonus = 50;
    [SerializeField] private GameObject collectionEffectPrefab;
    [SerializeField] private float collectionRadius = 1.5f;

    [Header("Rotation Settings")]
    [SerializeField] private float rotationSpeed = 90f;

    [Header("Glowing Emission Settings")]
    [SerializeField] private Renderer powerUpRenderer; // I-drag dito ang Mesh Renderer ng power-up
    [SerializeField] private Color glowColor = Color.cyan; // Kulay ng glow
    [SerializeField] private float minEmissionIntensity = 1f;
    [SerializeField] private float maxEmissionIntensity = 5f;
    [SerializeField] private float pulseSpeed = 3f;

    private Material powerUpMaterial;
    private Transform playerBall;
    private Shoot playerShootScript;

    private void Start()
    {
        // Kunin ang material mula sa Renderer para makapag-adjust ng emission
        if (powerUpRenderer == null)
        {
            powerUpRenderer = GetComponentInChildren<Renderer>();
        }

        if (powerUpRenderer != null)
        {
            // Gumamit ng SharedMaterial o instanced material para hindi maapektuhan ang iba
            powerUpMaterial = powerUpRenderer.material;
            powerUpMaterial.EnableKeyword("_EMISSION");
        }

        // Hanapin ang player ball at ang Shoot script nito
        GameObject ballObj = GameObject.FindGameObjectWithTag("Player");
        if (ballObj != null)
        {
            playerBall = ballObj.transform;
            playerShootScript = ballObj.GetComponent<Shoot>();
        }

        if (playerShootScript == null)
        {
            playerShootScript = FindFirstObjectByType<Shoot>();
            if (playerShootScript != null)
            {
                playerBall = playerShootScript.transform;
            }
        }
    }

    private void Update()
    {
        // 1. Ipaikot ang power-up sa Y-axis
        transform.Rotate(Vector3.up, rotationSpeed * Time.deltaTime, Space.World);

        // 2. I-animate ang Emission Glow (Pulsing effect)
        if (powerUpMaterial != null)
        {
            float emissionFactor = Mathf.Lerp(minEmissionIntensity, maxEmissionIntensity, (Mathf.Sin(Time.time * pulseSpeed) + 1f) / 2f);
            Color finalGlow = glowColor * Mathf.LinearToGammaSpace(emissionFactor);
            powerUpMaterial.SetColor("_EmissionColor", finalGlow);
        }

        // 3. Distance check para sa pagkuha ng power-up
        if (playerBall != null)
        {
            float distance = Vector3.Distance(transform.position, playerBall.position);
            if (distance <= collectionRadius)
            {
                TriggerPowerUp();
            }
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        CheckAndTrigger(other.gameObject);
    }

    private void OnCollisionEnter(Collision collision)
    {
        CheckAndTrigger(collision.gameObject);
    }

    private void CheckAndTrigger(GameObject hitObj)
    {
        if (hitObj.GetComponent<Shoot>() != null || hitObj.CompareTag("Player") || hitObj.name.Contains("Jolen") || hitObj.name.Contains("Ball"))
        {
            TriggerPowerUp();
        }
    }

    private void TriggerPowerUp()
    {
        // 1. Magdagdag ng oras at score
        if (JolenGameManager.Instance != null)
        {
            JolenGameManager.Instance.AddTime(timeBonus);
            JolenGameManager.Instance.AddScore(scoreBonus);
        }

        // 2. Alisin ang weight penalty
        if (playerShootScript != null)
        {
            playerShootScript.ResetWeightPenaltyCompletely();
        }

        // 3. Tunog at visual effect
        if (SoundManager.Instance != null)
        {
            SoundManager.Instance.PlayHitTargetSound();
        }

        if (collectionEffectPrefab != null)
        {
            Instantiate(collectionEffectPrefab, transform.position, Quaternion.identity);
        }

        // 4. Burahin ang power-up
        Destroy(gameObject);
    }
}