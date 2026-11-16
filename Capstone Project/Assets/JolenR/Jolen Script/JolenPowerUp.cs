using UnityEngine;

public class JolenPowerUp : MonoBehaviour
{
    [Header("Power-Up Settings")]
    [SerializeField] private float timeBonus = 15f;
    [SerializeField] private int scoreBonus = 50;
    [SerializeField] private GameObject collectionEffectPrefab;
    [SerializeField] private float collectionRadius = 1.5f;

    private Transform playerBall;
    private Shoot playerShootScript;

    private void Start()
    {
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
        // 1. Magdagdag ng oras at score sa GameManager
        if (JolenGameManager.Instance != null)
        {
            JolenGameManager.Instance.AddTime(timeBonus); // +15 seconds
            JolenGameManager.Instance.AddScore(scoreBonus);
        }

        // 2. Alisin ang weight penalty / Ibalik sa normal (1x) ang bigat ng bola
        if (playerShootScript != null)
        {
            playerShootScript.ResetWeightPenaltyCompletely();
            Debug.Log("Weight penalty reset! Bola ay naging normal ulit.");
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

        // 4. Burahin ang power-up matapos makuha
        Destroy(gameObject);
    }
}