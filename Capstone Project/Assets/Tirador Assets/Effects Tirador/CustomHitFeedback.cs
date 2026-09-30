using UnityEngine;

public class CustomHitFeedback : MonoBehaviour
{
    [Header("Visuals")]
    [Tooltip("Drag a Particle System prefab here")]
    public GameObject hitParticlePrefab;

    [Header("Audio")]
    [Tooltip("Drag an audio clip here (optional)")]
    public AudioClip hitSound;
    [Range(0f, 1f)] public float soundVolume = 1f;

    // This function is called when the target is hit
    public void PlayFeedback(Vector3 hitPosition)
    {
        // 1. Spawn the Particle Effect
        if (hitParticlePrefab != null)
        {
            GameObject particles = Instantiate(hitParticlePrefab, hitPosition, Quaternion.identity);

            // Automatically destroy the particle object after 2 seconds to prevent memory leaks
            Destroy(particles, 2f);
        }

        // 2. Play the Sound Effect (spawns an invisible audio source that cleans itself up)
        if (hitSound != null)
        {
            AudioSource.PlayClipAtPoint(hitSound, hitPosition, soundVolume);
        }
    }
}