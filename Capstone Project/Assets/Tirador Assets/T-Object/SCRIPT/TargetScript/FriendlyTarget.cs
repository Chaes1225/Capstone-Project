using UnityEngine;

public class FriendlyTarget : MonoBehaviour
{
    [Header("Visual Feedback")]
    public GameObject hitVfxPrefab;
    public AudioClip penaltySfx;
    public int scorePenalty = 2;

    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Bullet"))
        {
            OnHit();
            Destroy(other.gameObject);
        }
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (collision.gameObject.CompareTag("Bullet"))
        {
            OnHit();
            Destroy(collision.gameObject);
        }
    }

    private void OnHit()
    {
        if (hitVfxPrefab != null)
        {
            Instantiate(hitVfxPrefab, transform.position, transform.rotation);
        }

        if (penaltySfx != null)
        {
            AudioSource.PlayClipAtPoint(penaltySfx, transform.position);
        }
        else
        {
            TiradorSfx.PlayPenalty(transform.position);
        }

        if (GameManagerTirador.Instance != null)
        {
            GameManagerTirador.Instance.FriendlyTargetHit(scorePenalty);
        }

        Destroy(gameObject);
    }
}