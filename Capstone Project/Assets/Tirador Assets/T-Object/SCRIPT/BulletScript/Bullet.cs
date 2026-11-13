using System.Collections;
using UnityEngine;

public class Bullet : MonoBehaviour
{
    [Header("Bullet Hit Effect")]
    public GameObject particlePrefab;
    int bounceCount;

    /// <summary>Where this bullet was fired from. Used by the range mission to measure the shot distance.</summary>
    public Vector3 ShotOrigin { get; private set; }

    private Rigidbody rb;
    private float nextImpactSoundTime;

    /// <summary>The rock's weight in kg (set by PlayerShoot from the AmmoData right after it is fired).</summary>
    public float Mass => rb != null ? rb.mass : 1f;

    private void Awake()
    {
        rb = GetComponentInParent<Rigidbody>();

        // The bullet is created at the fire point, so its spawn position is where the shot was fired from.
        ShotOrigin = transform.position;
    }

    private void FixedUpdate()
    {
        Debug.Log("Bounce Counting: " + bounceCount);
    }
    private void OnCollisionEnter(Collision collision)
    {
        if (collision.gameObject.CompareTag("Target"))
        {
            // Heavy targets: a rock that is too light just bounces off (no break, no score)
            TargetArmor armor = collision.gameObject.GetComponentInParent<TargetArmor>();
            if (armor != null && !armor.CanBreak(Mass))
            {
                armor.OnBlocked(collision.contacts[0].point, Mass);
                StartCoroutine(BounceCount());
                return;
            }

            Vector3 impactPoint = collision.contacts[0].point;
            TiradorSfx.PlayTargetBreak(impactPoint);
            if (particlePrefab != null)
            {
                GameObject.Instantiate(particlePrefab, impactPoint, Quaternion.identity);
            }

            TargetDestruction targetScript = collision.gameObject.GetComponent<TargetDestruction>();
            if (targetScript != null)
            {
                targetScript.TriggerExplosion();
            }

            // Alert the GameManager that a target was destroyed
            if (GameManagerTirador.Instance != null)
            {
                GameManagerTirador.Instance.TargetHit(ShotOrigin, collision.gameObject.transform.position);
            }

            Destroy(collision.gameObject);
            Destroy(gameObject);
        }
        else
        {
            PlayImpact(collision);
            StartCoroutine(BounceCount());
        }
    }

    private void PlayImpact(Collision collision)
    {
        if (Time.time < nextImpactSoundTime) return;
        if (collision.contactCount == 0) return;

        nextImpactSoundTime = Time.time + 0.08f;
        TiradorSfx.PlayRockHit(collision.contacts[0].point, collision.relativeVelocity.magnitude);
    }
    private IEnumerator BounceCount()
    {
        bounceCount++;
        yield return new WaitForSeconds(0.1f);
    }
}