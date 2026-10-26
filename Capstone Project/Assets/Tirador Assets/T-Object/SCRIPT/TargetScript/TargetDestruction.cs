using UnityEngine;

public class TargetDestruction : MonoBehaviour
{
    [Header("Target Explosion")]
    [Tooltip("Drag the target's exploding particle prefab here (e.g., scattering pieces)")]
    public GameObject explosionParticlePrefab;

    // The bullet will call this function right before it destroys the target
    public void TriggerExplosion()
    {
        if (explosionParticlePrefab != null)
        {
            // Spawn the explosion exactly where the target is currently standing
            GameObject explosion = Instantiate(explosionParticlePrefab, transform.position, transform.rotation);

            // Clean up the particle effect after 3 seconds
            Destroy(explosion, 3f);
        }
    }
}