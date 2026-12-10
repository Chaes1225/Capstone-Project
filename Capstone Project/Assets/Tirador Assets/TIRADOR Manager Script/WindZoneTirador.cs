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

    [Header("Mass And Force (F = ma)")]
    [Tooltip("ON: the wind is a FORCE, so a light rock speeds up sideways more than a heavy one (a = F / m). OFF: every rock gets the same push, whatever its mass.")]
    [SerializeField] private bool massAffectsWind = true;
    [Tooltip("The rock mass (kg) that gets exactly 'Wind Strength' as its sideways push. Lighter rocks get more, heavier rocks get less.")]
    [SerializeField] private float referenceMass = 0.04f;

    [Header("Changing Wind (optional)")]
    [Tooltip("Gusts only start from this zone number of the level (1 = from the start, 2 = from the second zone). Levels without zones always have gusts.")]
    [SerializeField] private int gustsFromZone = 1;
    [Tooltip("ON: the wind direction turns during the level.")]
    [SerializeField] private bool changeDirection = false;
    [Tooltip("The direction only changes from this zone number of the level (1 = from the start).")]
    [SerializeField] private int directionShiftFromZone = 1;
    [Tooltip("The wind turns through these angles in turn (degrees around the up axis, from the Wind Direction above). Empty = flips between 0 and 180 (the opposite direction).")]
    [SerializeField] private float[] directionAngles = new float[0];
    [Tooltip("Seconds between direction changes.")]
    [SerializeField] private float directionShiftInterval = 12f;
    [Tooltip("The HUD warns 'Wind turning' this many seconds before it changes.")]
    [SerializeField] private float directionWarningSeconds = 2f;
    [Tooltip("Seconds the arrow and the wind take to swing around.")]
    [SerializeField] private float directionTurnSeconds = 1f;

    [Header("Miss Hints (shown after a rock lands without hitting)")]
    [Tooltip("After a rock lands, the wind HUD says in one short line how the wind changed the shot, and what to do next time.")]
    [SerializeField] private bool showMissHints = true;
    [Tooltip("A rock counts as 'landed' when it slows down below this speed (m/s).")]
    [SerializeField] private float landedSpeed = 3f;
    [Tooltip("No hint if the wind pushed that rock less than this (m/s^2), or if the rock flew less than 'Min Flight For Hint'.")]
    [SerializeField] private float minWindForHint = 0.5f;
    [SerializeField] private float minFlightForHint = 4f;

    /// <summary>Raised with a short sentence when a rock lands after being pushed by the wind. The wind HUD shows it.</summary>
    public static event System.Action<string> MissHint;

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

    [Header("Wind Visuals In The World (your VFX)")]
    [Tooltip("Drag your wind VFX objects here (wind trails, leaves, a flag). Each one is turned by this script to blow the SAME way as the real wind, and it swings around when the wind turns. Place them wherever you like in the map; do not rotate them by hand.")]
    [SerializeField] private Transform[] windVisuals = new Transform[0];
    [Tooltip("If your VFX blows along its own forward (blue arrow), leave 0. If it blows along its right (red arrow) use -90, along its left use 90, backwards use 180.")]
    [SerializeField] private float visualYawOffset = 0f;
    [Tooltip("How fast the visuals swing around when the wind turns (degrees per second).")]
    [SerializeField] private float visualTurnSpeed = 180f;

    private bool isGusting = false;
    private float gustTimer = 0f;
    private float shiftTimer = 0f;
    private int shiftIndex = 0;
    private float currentAngle = 0f;

    // Remembers when each Rigidbody was first seen, so wind can ramp in and be applied once per physics step.
    private class Tracked
    {
        public float firstSeen;
        public float lastSeen;
        public float lastForceStep = -1f;
        public bool eligible;
        public Vector3 shotDir;      // flat direction of the shot when it entered the zone
        public Vector3 startPos;
        public bool reported;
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
    public Vector3 WindDirectionNormalized
    {
        get
        {
            if (windDirection.sqrMagnitude <= 0.0001f) return Vector3.zero;
            return (Quaternion.AngleAxis(currentAngle, Vector3.up) * windDirection).normalized;
        }
    }

    /// <summary>True while gusts are switched on for the current zone.</summary>
    public bool GustsEnabled => ZoneAllows(gustsFromZone);

    /// <summary>True while the wind direction is allowed to change in the current zone.</summary>
    public bool DirectionChangeEnabled => changeDirection && ZoneAllows(directionShiftFromZone);

    /// <summary>Seconds until the wind turns (large when it does not turn).</summary>
    public float SecondsUntilTurn => DirectionChangeEnabled ? Mathf.Max(0f, directionShiftInterval - shiftTimer) : 999f;

    /// <summary>True during the last seconds before the wind turns.</summary>
    public bool TurningSoon => DirectionChangeEnabled && SecondsUntilTurn <= directionWarningSeconds;

    /// <summary>Sideways acceleration (m/s^2) the current wind gives a rock of this mass: a = F / m.</summary>
    public float AccelerationFor(float mass)
    {
        float factor = massAffectsWind ? referenceMass / Mathf.Max(0.001f, mass) : 1f;
        return CurrentStrength * factor;
    }

    private static bool ZoneAllows(int fromZone)
    {
        if (fromZone <= 1) return true;
        GameManagerTirador gm = GameManagerTirador.Instance;
        return gm == null || gm.CurrentZoneNumber >= fromZone;
    }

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
        MissHint = null;
    }

    private void Awake()
    {
        boxCollider = GetComponent<BoxCollider>();
        boxCollider.isTrigger = true;
    }

    private void OnEnable()
    {
        if (!ActiveZones.Contains(this)) ActiveZones.Add(this);

        // A fresh start every time the level is entered
        isGusting = false;
        gustTimer = 0f;
        shiftTimer = 0f;
        shiftIndex = 0;
        currentAngle = 0f;
    }

    private void OnDisable()
    {
        ActiveZones.Remove(this);
        tracked.Clear();
    }

    private void Update()
    {
        HandleDirectionCycle();
        TurnVisuals();
        HandleGustCycle();
        CheckLandings();
        PruneTracked();
    }

    // Points every wind visual the way the wind blows (flat on the ground), so the world shows the real direction
    private void TurnVisuals()
    {
        if (windVisuals == null || windVisuals.Length == 0) return;

        Vector3 dir = WindDirectionNormalized;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.0001f) return;

        Quaternion target = Quaternion.LookRotation(dir.normalized, Vector3.up) * Quaternion.Euler(0f, visualYawOffset, 0f);
        for (int i = 0; i < windVisuals.Length; i++)
        {
            Transform v = windVisuals[i];
            if (v == null) continue;
            v.rotation = Quaternion.RotateTowards(v.rotation, target, visualTurnSpeed * Time.deltaTime);
        }
    }

    // A rock that slows down to a stop inside the zone has missed (a rock that hits a target is destroyed). Say how the wind changed the shot.
    private void CheckLandings()
    {
        if (!showMissHints || MissHint == null) return;

        foreach (KeyValuePair<Rigidbody, Tracked> pair in tracked)
        {
            Rigidbody rb = pair.Key;
            Tracked t = pair.Value;
            if (rb == null || t == null || !t.eligible || t.reported) continue;
            if (Time.time - t.firstSeen < 0.6f) continue;
            if (rb.velocity.sqrMagnitude > landedSpeed * landedSpeed) continue;

            t.reported = true;
            ReportMiss(rb, t);
        }
    }

    private void ReportMiss(Rigidbody rb, Tracked t)
    {
        Vector3 wind = WindDirectionNormalized;
        wind.y = 0f;
        if (wind.sqrMagnitude < 0.0001f) return;
        wind.Normalize();

        if (AccelerationFor(rb.mass) < minWindForHint) return;

        Vector3 moved = rb.position - t.startPos;
        moved.y = 0f;
        if (moved.magnitude < minFlightForHint || t.shotDir.sqrMagnitude < 0.0001f) return;

        // Wind seen from the shot: sideways part (right of the shot) and the part along the shot
        Vector3 right = Vector3.Cross(Vector3.up, t.shotDir);
        float side = Vector3.Dot(wind, right);
        float along = Vector3.Dot(wind, t.shotDir);

        string msg;
        if (Mathf.Abs(side) >= Mathf.Abs(along))
            msg = "Wind pushed your rock " + (side > 0f ? "RIGHT" : "LEFT") + ". Aim more " + (side > 0f ? "LEFT" : "RIGHT") + ".";
        else if (along > 0f)
            msg = "Wind was behind you and carried the rock farther. Use less pull.";
        else
            msg = "Wind was against you and slowed the rock. Pull more.";

        MissHint?.Invoke(msg);
    }

    private float AngleAt(int index)
    {
        if (directionAngles == null || directionAngles.Length == 0) return (index % 2 == 0) ? 0f : 180f;
        return directionAngles[index % directionAngles.Length];
    }

    private void HandleDirectionCycle()
    {
        float target;
        if (DirectionChangeEnabled)
        {
            shiftTimer += Time.deltaTime;
            if (shiftTimer >= directionShiftInterval)
            {
                shiftTimer = 0f;
                shiftIndex++;
            }
            target = AngleAt(shiftIndex);
        }
        else
        {
            shiftTimer = 0f;
            shiftIndex = 0;
            target = 0f;
        }

        float speed = 180f / Mathf.Max(0.05f, directionTurnSeconds);
        currentAngle = Mathf.MoveTowardsAngle(currentAngle, target, speed * Time.deltaTime);
    }

    private void HandleGustCycle()
    {
        if (!GustsEnabled)
        {
            if (isGusting && windParticles != null) windParticles.Stop();
            isGusting = false;
            gustTimer = 0f;
            return;
        }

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
            Vector3 flatVel = rb.velocity; flatVel.y = 0f;
            t = new Tracked { firstSeen = Time.time, eligible = IsEligible(rb), shotDir = flatVel.normalized, startPos = rb.position };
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

        // F = ma: the wind is a force, so the push (acceleration) is smaller for a heavier rock
        float massFactor = massAffectsWind ? referenceMass / Mathf.Max(0.001f, rb.mass) : 1f;
        rb.AddForce(WindDirectionNormalized * (currentForce * massFactor), ForceMode.Acceleration);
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