using System.Collections.Generic;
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

    [Header("What The Wind Affects")]
    [Tooltip("ON: only fired projectiles (objects with a Bullet script) are pushed. " +
             "OFF: any other loose Rigidbody is pushed too. Ammo pickups and the player are NEVER pushed.")]
    [SerializeField] private bool affectOnlyBullets = true;

    [Header("Spawn Protection")]
    [Tooltip("Seconds after a projectile enters the zone (e.g. when it is fired) with NO wind, so it leaves the fire point cleanly.")]
    [SerializeField] private float noWindSeconds = 0.15f;
    [Tooltip("Seconds over which the wind fades in from 0 to full strength after the no-wind period.")]
    [SerializeField] private float rampInSeconds = 0.4f;

    [Header("Visual Indicator (Optional)")]
    public ParticleSystem windParticles;

    private bool isGusting = false;
    private float gustTimer = 0f;

    // Remembers when each Rigidbody was first seen, so wind can ramp in and be applied once per physics step.
    private class Tracked
    {
        public float firstSeen;
        public float lastSeen;
        public float lastForceStep = -1f;
        public bool eligible;
    }

    private readonly Dictionary<Rigidbody, Tracked> tracked = new Dictionary<Rigidbody, Tracked>();
    private readonly List<Rigidbody> pruneBuffer = new List<Rigidbody>();
    private float pruneTimer = 0f;
    private BoxCollider boxCollider;

    // ==========================================
    // PUBLIC API (used by the wind HUD indicator)
    // ==========================================

    /// <summary>Every WindZoneTirador that is currently active and enabled in the scene.</summary>
    public static readonly List<WindZoneTirador> ActiveZones = new List<WindZoneTirador>();

    /// <summary>Unit vector the wind blows toward (world space).</summary>
    public Vector3 WindDirectionNormalized => windDirection.sqrMagnitude > 0.0001f ? windDirection.normalized : Vector3.zero;

    /// <summary>Current wind strength, including the gust multiplier while a gust is active.</summary>
    public float CurrentStrength => isGusting ? windStrength * gustMultiplier : windStrength;

    public float BaseStrength => windStrength;
    public float PeakStrength => windStrength * Mathf.Max(1f, gustMultiplier);
    public bool IsGusting => isGusting;

    /// <summary>Seconds until the next gust starts (0 while a gust is happening).</summary>
    public float SecondsUntilGust => isGusting ? 0f : Mathf.Max(0f, gustInterval - gustTimer);

    /// <summary>True if the world position is inside this wind zone's box.</summary>
    public bool Contains(Vector3 worldPosition)
    {
        if (boxCollider == null) boxCollider = GetComponent<BoxCollider>();
        return boxCollider != null && boxCollider.bounds.Contains(worldPosition);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        ActiveZones.Clear();
    }

    private void Awake()
    {
        boxCollider = GetComponent<BoxCollider>();
        boxCollider.isTrigger = true;
    }

    private void OnEnable()
    {
        if (!ActiveZones.Contains(this)) ActiveZones.Add(this);
    }

    private void OnDisable()
    {
        ActiveZones.Remove(this);
        tracked.Clear();
    }

    private void Update()
    {
        HandleGustCycle();
        PruneTracked();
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

    // Forget destroyed bullets and anything that left the zone, so the list never grows.
    private void PruneTracked()
    {
        pruneTimer += Time.unscaledDeltaTime;
        if (pruneTimer < 1f) return;
        pruneTimer = 0f;

        pruneBuffer.Clear();
        foreach (KeyValuePair<Rigidbody, Tracked> pair in tracked)
        {
            if (pair.Key == null || Time.time - pair.Value.lastSeen > 1f)
            {
                pruneBuffer.Add(pair.Key);
            }
        }

        for (int i = 0; i < pruneBuffer.Count; i++)
        {
            tracked.Remove(pruneBuffer[i]);
        }
    }

    // Decided once per Rigidbody when it first enters the zone.
    private bool IsEligible(Rigidbody rb)
    {
        // Never push ammo lying on the ground or the player.
        if (rb.GetComponentInParent<AmmoPickup>() != null) return false;
        if (rb.GetComponentInParent<PlayerShoot>() != null) return false;

        if (affectOnlyBullets) return rb.GetComponentInParent<Bullet>() != null;
        return true;
    }

    private void OnTriggerStay(Collider other)
    {
        Rigidbody rb = other.attachedRigidbody;
        if (rb == null || rb.isKinematic) return;

        if (!tracked.TryGetValue(rb, out Tracked t))
        {
            t = new Tracked { firstSeen = Time.time, eligible = IsEligible(rb) };
            tracked[rb] = t;
        }

        t.lastSeen = Time.time;
        if (!t.eligible) return;

        // A Rigidbody with several colliders triggers this once per collider.
        // Apply the wind only once per physics step so it is not doubled.
        if (Mathf.Approximately(t.lastForceStep, Time.fixedTime)) return;
        t.lastForceStep = Time.fixedTime;

        // Spawn protection: no wind at first, then fade it in.
        float age = Time.time - t.firstSeen;
        if (age < noWindSeconds) return;

        float ramp = rampInSeconds <= 0f ? 1f : Mathf.Clamp01((age - noWindSeconds) / rampInSeconds);
        float currentForce = (isGusting ? (windStrength * gustMultiplier) : windStrength) * ramp;

        rb.AddForce(windDirection.normalized * currentForce, ForceMode.Acceleration);
    }

    private void OnDrawGizmosSelected()
    {
        BoxCollider box = GetComponent<BoxCollider>();
        if (box == null) return;

        Gizmos.color = new Color(0.3f, 0.8f, 1f, 0.9f);
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.DrawWireCube(box.center, box.size);
    }
}