using UnityEngine;

public class JolenPowerUp : MonoBehaviour
{
    [Header("Power-Up Settings")]
    [SerializeField] private float timeBonus = 10f;
    [SerializeField] private int scoreBonus = 50; // Opsyonal na dagdag score kapag nakuha
    [SerializeField] private GameObject collectionEffectPrefab;

    private void OnCollisionEnter(Collision collision)
    {
        // Kapag tinamaan ng jolen (Shoot)
        if (collision.gameObject.CompareTag("Player") || collision.gameObject.GetComponent<Shoot>() != null)
        {
            TriggerPowerUp();
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        // Kung trigger-based ang collider
        if (other.CompareTag("Player") || other.GetComponent<Shoot>() != null)
        {
            TriggerPowerUp();
        }
    }

    private void TriggerPowerUp()
    {
        // Tawagin ang GameManager para magdagdag ng oras
        if (JolenGameManager.Instance != null)
        {
            JolenGameManager.Instance.AddTime(timeBonus);
            JolenGameManager.Instance.AddScore(scoreBonus);
        }

        // Magpatugtog ng hit/collection sound kung gusto mo
        if (SoundManager.Instance != null)
        {
            SoundManager.Instance.PlayHitTargetSound();
        }

        // Mag-spawn ng visual effect kung meron man
        if (collectionEffectPrefab != null)
        {
            Instantiate(collectionEffectPrefab, transform.position, Quaternion.identity);
        }

        // Burahin na ang power-up sa laro pagkatapos makuha
        Destroy(gameObject);
    }
}