using UnityEngine;

[RequireComponent(typeof(BoxCollider))]
public class WindZoneTirador : MonoBehaviour
{
    [Header("Wind Direction & Strength")]
    [Tooltip("Direction vector of the wind (e.g. X: 1, Y: 0, Z: 0)")]
    public Vector3 windDirection = new Vector3(1f, 0f, 0f);

    [Tooltip("Base force applied to moving projectiles")]
    public float windStrength = 10f;

    [Header("Gust Settings")]
    public float gustInterval = 6f;
    public float gustDuration = 2.5f;
    public float gustMultiplier = 1.8f;

    [Header("Visual Indicator (Optional)")]
    public ParticleSystem windParticles;

    private bool isGusting = false;
    private float gustTimer = 0f;

    private void Awake()
    {
        BoxCollider boxCol = GetComponent<BoxCollider>();
        boxCol.isTrigger = true;
    }

    private void Update()
    {
        HandleGustCycle();
    }

    private void HandleGustCycle()
    {
        gustTimer += Time.deltaTime;

        if (!isGusting && gustTimer >= gustInterval)
        {
            isGusting = true;
            gustTimer = 0f;
            if (windParticles != null && !windParticles.isPlaying)
            {
                windParticles.Play();
            }
        }
        else if (isGusting && gustTimer >= gustDuration)
        {
            isGusting = false;
            gustTimer = 0f;
            if (windParticles != null)
            {
                windParticles.Stop();
            }
        }
    }

    private void OnTriggerStay(Collider other)
    {
        // 1. HARD EXCLUSION: If the object or any parent has AmmoPickup, SKIP IT IMMEDIATELY
        if (other.GetComponentInParent<AmmoPickup>() != null || other.GetComponent<AmmoPickup>() != null)
        {
            return;
        }

        // 2. APPLY FORCE TO ANY ACTIVE RIGIDBODY (including shot rocks/bullets)
        Rigidbody rb = other.attachedRigidbody;
        if (rb != null && !rb.isKinematic)
        {
            float currentForce = isGusting ? (windStrength * gustMultiplier) : windStrength;
            Vector3 forceVector = windDirection.normalized * currentForce;

            rb.AddForce(forceVector, ForceMode.Acceleration);
        }
    }
}