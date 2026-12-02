using UnityEngine;

public class LataHitSFX : MonoBehaviour
{
    [Tooltip("Minimum lakas ng bangga para tumunog (iwas false sound pagka-load ng level).")]
    public float minImpactSpeed = 1.5f;

    [Tooltip("Cooldown bago tumunog ulit ang parehong lata.")]
    public float perCanCooldown = 0.3f;

    private float enableTime;
    private float lastHitTime = -10f;

    void OnEnable()
    {
        enableTime = Time.time;
    }

    void OnCollisionEnter(Collision collision)
    {
        // Huwag tumunog sa unang 0.3s pagka-activate ng level habang lumalapag ang lata
        if (Time.time - enableTime < 0.3f) return;
        if (Time.time - lastHitTime < perCanCooldown) return;

        if (collision.relativeVelocity.magnitude >= minImpactSpeed)
        {
            lastHitTime = Time.time;
            if (GameAudioManager.Instance != null)
                GameAudioManager.Instance.PlayLataHit();
        }
    }
}