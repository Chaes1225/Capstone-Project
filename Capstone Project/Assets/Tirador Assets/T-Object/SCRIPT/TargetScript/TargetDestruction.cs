using UnityEngine;

public class TargetDestruction : MonoBehaviour
{
    [Header("Target Explosion")]
    [Tooltip("Drag the target's exploding particle prefab here (e.g., scattering pieces)")]
    public GameObject explosionParticlePrefab;

    [Header("Position and Size")]
    [Tooltip("Spawn the explosion at the middle of the target's visible mesh instead of at its pivot point.")]
    public bool centerOnTarget = true;

    [Tooltip("Shrink or grow the explosion to match the target's size.")]
    public bool scaleToTarget = true;

    [Tooltip("How wide (in meters) your explosion prefab is when its scale is 1. Look at the prefab in the Scene view. Smaller number = bigger explosion on the target.")]
    public float prefabSizeAtScaleOne = 2f;

    [Tooltip("Extra multiplier after matching the target. 1 = same size as the target, 0.5 = half, 2 = double.")]
    public float sizeMultiplier = 1f;

    [Tooltip("Move the explosion by this much (meters) after centering. Y moves it up or down.")]
    public Vector3 extraOffset = Vector3.zero;

    // The bullet will call this function right before it destroys the target
    public void TriggerExplosion()
    {
        if (explosionParticlePrefab == null) return;

        Vector3 position = transform.position;
        float targetSize = 0f;

        if (TryGetVisibleBounds(out Bounds bounds))
        {
            if (centerOnTarget) position = bounds.center;
            targetSize = Mathf.Max(bounds.size.x, Mathf.Max(bounds.size.y, bounds.size.z));
        }
        position += extraOffset;

        GameObject explosion = Instantiate(explosionParticlePrefab, position, transform.rotation);

        if (scaleToTarget && targetSize > 0.0001f && prefabSizeAtScaleOne > 0.0001f)
        {
            float factor = (targetSize / prefabSizeAtScaleOne) * sizeMultiplier;
            explosion.transform.localScale = explosion.transform.localScale * factor;

            // Make the particles follow the object's scale (size, speed and spread together)
            ParticleSystem[] systems = explosion.GetComponentsInChildren<ParticleSystem>(true);
            for (int i = 0; i < systems.Length; i++)
            {
                var main = systems[i].main;
                main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            }
        }

        // Clean up the particle effect after 3 seconds
        Destroy(explosion, 3f);
    }

    // The box around everything you can see of this target (particles, trails and lines are ignored)
    private bool TryGetVisibleBounds(out Bounds bounds)
    {
        bounds = new Bounds(transform.position, Vector3.zero);
        bool found = false;

        Renderer[] renderers = GetComponentsInChildren<Renderer>();
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer r = renderers[i];
            if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
            if (!r.enabled) continue;

            if (!found) { bounds = r.bounds; found = true; }
            else bounds.Encapsulate(r.bounds);
        }
        return found;
    }
}