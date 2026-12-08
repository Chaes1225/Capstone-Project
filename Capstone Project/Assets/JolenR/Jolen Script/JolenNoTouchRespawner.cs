using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class JolenNoTouchRespawner : MonoBehaviour
{
    [Header("High Friction Stall Settings")]
    [Tooltip("ON = forces a slow/stuck jolen to stop completely in High Friction so Shoot.cs deducts it and loads the next jolen.")]
    [SerializeField] private bool stopStuckJolenInHighFriction = true;
    [Tooltip("Seconds the jolen can crawl/stall in High Friction before forcing a full stop.")]
    [SerializeField] private float stuckSecondsBeforeStop = 1.5f;
    [Tooltip("Speed below which the jolen is considered trapped by High Friction.")]
    [SerializeField] private float stuckSpeedThreshold = 0.22f;
    [Tooltip("Minimum flight time after launch before checking if High Friction trapped the jolen.")]
    [SerializeField] private float minFlightDuration = 0.35f;

    private Rigidbody rb;
    private bool isTrackingShot = false;
    private bool touchedTargetThisShot = false;
    private float shotLaunchTime = 0f;
    private float stuckTimer = 0f;

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
    }

    private void FixedUpdate()
    {
        if (!stopStuckJolenInHighFriction) return;

        if (JolenGameManager.Instance != null && JolenGameManager.Instance.IsRoundEnding)
        {
            ResetTracking();
            return;
        }

        float currentSpeed = GetVelocity().magnitude;

        // Start tracking once the player launches a shot
        if (!isTrackingShot)
        {
            if (!rb.isKinematic && currentSpeed > 1.2f)
            {
                isTrackingShot = true;
                touchedTargetThisShot = false;
                shotLaunchTime = Time.time;
                stuckTimer = 0f;
            }
            return;
        }

        // Wait until initial launch impulse clears
        if (Time.time - shotLaunchTime < minFlightDuration) return;

        // If a target jolen inside the circle was hit, let normal knockout/keep rules apply
        if (touchedTargetThisShot)
        {
            ResetTracking();
            return;
        }

        // Only force-stop early when Ground Friction is HIGH FRICTION
        if (!IsHighFrictionActive())
        {
            return;
        }

        if (rb.isKinematic || currentSpeed <= stuckSpeedThreshold)
        {
            stuckTimer += Time.fixedDeltaTime;
            if (stuckTimer >= stuckSecondsBeforeStop)
            {
                // Bring the jolen to a complete stop so Shoot.cs ends the turn,
                // deducts the jolen you just shot, and loads the NEXT jolen.
                SetVelocity(Vector3.zero);
                rb.angularVelocity = Vector3.zero;
                rb.Sleep();
                ResetTracking();
            }
        }
        else
        {
            stuckTimer = 0f;
        }
    }

    private bool IsHighFrictionActive()
    {
        return JolenGroundFriction.Instance != null &&
               JolenGroundFriction.Instance.CurrentMode == JolenFrictionMode.HighFriction;
    }

    private void ResetTracking()
    {
        isTrackingShot = false;
        stuckTimer = 0f;
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (!isTrackingShot) return;
        if (collision.collider != null && collision.collider.GetComponentInParent<TargetJolen>() != null)
        {
            touchedTargetThisShot = true;
            ResetTracking();
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!isTrackingShot) return;
        if (other != null && other.GetComponentInParent<TargetJolen>() != null)
        {
            touchedTargetThisShot = true;
            ResetTracking();
        }
    }

    private Vector3 GetVelocity()
    {
#if UNITY_6000_0_OR_NEWER
        return rb.linearVelocity;
#else
        return rb.velocity;
#endif
    }

    private void SetVelocity(Vector3 vel)
    {
#if UNITY_6000_0_OR_NEWER
        rb.linearVelocity = vel;
#else
        rb.velocity = vel;
#endif
    }
}