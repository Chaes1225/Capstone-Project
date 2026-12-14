using UnityEngine;

public class TPPCamera : MonoBehaviour
{
    [Header("Target Settings")]
    [SerializeField] private Transform playerTarget;
    [SerializeField] private float targetHeight = 1.5f; // Keep this at 1.5 so it pivots at the shoulders!

    [Header("3-Rig Offsets (X=Right, Y=Up, Z=Distance)")]
    // Used when looking DOWN at the player
    [SerializeField] private Vector3 topRigOffset = new Vector3(0.7f, 1.5f, -2f);

    // Used when looking STRAIGHT ahead
    [SerializeField] private Vector3 middleRigOffset = new Vector3(0.7f, 0f, -2.5f);

    // Used when looking UP at the player (Keep Y positive/zero and Z tight to avoid floor clipping)
    [SerializeField] private Vector3 bottomRigOffset = new Vector3(0.7f, 0.2f, -1.2f);

    [Header("Look Settings")]
    [SerializeField] private float mouseSensitivity = 3f;
    [SerializeField] private float minPitch = -40f; // The angle for the Bottom Rig
    [SerializeField] private float maxPitch = 70f;  // The angle for the Top Rig

    [Header("Aim Zoom")]
    [Tooltip("The camera zooms in a little while the player holds the pull (aims), like aiming in a shooting game.")]
    [SerializeField] private bool zoomWhileAiming = true;
    [Tooltip("How much it zooms. 1 = no zoom, 1.3 = a little, 2 = a lot.")]
    [SerializeField, Range(1f, 3f)] private float aimZoom = 1.3f;
    [Tooltip("How fast it zooms in.")]
    [SerializeField] private float zoomInSpeed = 10f;
    [Tooltip("How fast it zooms back out after the shot.")]
    [SerializeField] private float zoomOutBackSpeed = 7f;
    [Tooltip("Mouse sensitivity while zoomed, as a fraction of normal (1 = same). Lower is steadier for far targets.")]
    [SerializeField, Range(0.2f, 1f)] private float aimSensitivityScale = 0.7f;

    [Header("Wall Collision")]
    [SerializeField] private bool enableCollision = true;
    [Tooltip("Layers the camera should not pass through. Exclude Player, Target, Ammo and UI layers if the camera gets pushed by them.")]
    [SerializeField] private LayerMask collisionMask = ~0;
    [SerializeField] private float cameraRadius = 0.2f;
    [Tooltip("How fast the camera eases back out after a wall is no longer in the way")]
    [SerializeField] private float zoomOutSpeed = 8f;

    [Header("Hit Punch (hit feedback)")]
    [Tooltip("Extra field of view (degrees) kicked out for a moment when a target is counted.")]
    [SerializeField] private float hitFovKick = 2.5f;
    [Tooltip("Seconds the kick takes to ease back to normal.")]
    [SerializeField] private float hitKickDuration = 0.16f;
    [Tooltip("How far the camera wobbles when a target is counted (meters). 0 = no wobble.")]
    [SerializeField] private float hitShakeAmount = 0.05f;
    [Tooltip("Seconds the wobble takes to die out.")]
    [SerializeField] private float hitShakeDuration = 0.14f;

    private float kickT = 0f;
    private float shakeT = 0f;

    private float yaw = 0f;
    private float pitch = 0f;

    // 1 = full distance, lower = pulled in by a wall
    private float currentDistanceFraction = 1f;

    private Camera cam;
    private PlayerShoot shooter;
    private float baseFov = 60f;
    private float zoomT = 0f;          // 0 = normal view, 1 = fully zoomed
    private float shooterSearchTimer = 0f;

    void Start()
    {
        if (playerTarget != null)
        {
            yaw = playerTarget.eulerAngles.y;
        }

        cam = GetComponent<Camera>();
        if (cam == null) cam = Camera.main;
        if (cam != null) baseFov = cam.fieldOfView;
    }

    void OnDisable()
    {
        if (cam != null) cam.fieldOfView = baseFov;
        zoomT = 0f;
        kickT = 0f;
        shakeT = 0f;
    }

    /// <summary>A short kick + wobble. HitConfirmFeedback calls this when a target is counted.
    /// The finisher (winning hit) passes more than 1 for a bigger kick; capped at 2.</summary>
    public void HitPunch(float strength = 1f)
    {
        float s = Mathf.Clamp(strength, 0f, 2f);
        if (s > kickT) kickT = s;
        if (s > shakeT) shakeT = s;
    }

    // Eases the zoom toward "in" while the player is pulling, and back out after
    private void UpdateAimZoom()
    {
        if (cam == null) return;

        if (shooter == null)
        {
            shooterSearchTimer -= Time.unscaledDeltaTime;
            if (shooterSearchTimer <= 0f)
            {
                shooter = FindObjectOfType<PlayerShoot>();
                shooterSearchTimer = 1f;
            }
        }

        bool aiming = zoomWhileAiming && shooter != null && shooter.IsPulling && Time.timeScale > 0f;
        float speed = aiming ? zoomInSpeed : zoomOutBackSpeed;
        zoomT = Mathf.MoveTowards(zoomT, aiming ? 1f : 0f, speed * Time.unscaledDeltaTime);

        float smooth = Mathf.SmoothStep(0f, 1f, zoomT);

        // The hit kick eases back out with unscaled time, so it also works while time is slowed
        if (kickT > 0f) kickT = Mathf.Max(0f, kickT - Time.unscaledDeltaTime / Mathf.Max(0.01f, hitKickDuration));

        cam.fieldOfView = baseFov / Mathf.Lerp(1f, Mathf.Max(1f, aimZoom), smooth) + hitFovKick * kickT;
    }

    void LateUpdate()
    {
        if (playerTarget == null) return;

        // 1. Gather Mouse Input (only while the cursor is locked, so menus/pause don't spin the camera)
        UpdateAimZoom();
        bool inputActive = Cursor.lockState == CursorLockMode.Locked && Time.timeScale > 0f;
        if (inputActive)
        {
            float sens = mouseSensitivity * Mathf.Lerp(1f, aimSensitivityScale, zoomT);
            yaw += Input.GetAxis("Mouse X") * sens;
            pitch -= Input.GetAxis("Mouse Y") * sens;
        }

        // 2. Clamp the vertical angle so you don't flip upside down
        pitch = Mathf.Clamp(pitch, minPitch, maxPitch);
        Quaternion currentRotation = Quaternion.Euler(pitch, yaw, 0f);

        // 3. The 3-Rig Blending Logic
        Vector3 currentOffset;
        if (pitch < 0f)
        {
            // If looking up, blend smoothly between Middle and Bottom rigs
            float blendAmount = pitch / minPitch;
            currentOffset = Vector3.Lerp(middleRigOffset, bottomRigOffset, blendAmount);
        }
        else
        {
            // If looking down, blend smoothly between Middle and Top rigs
            float blendAmount = pitch / maxPitch;
            currentOffset = Vector3.Lerp(middleRigOffset, topRigOffset, blendAmount);
        }

        // 4. Calculate the actual pivot point (Player's Feet + Target Height)
        Vector3 pivotPosition = playerTarget.position + (Vector3.up * targetHeight);

        // 5. Calculate the desired camera position using the blended offset
        Vector3 desiredPosition = pivotPosition + (currentRotation * currentOffset);

        // 6. Pull the camera in if a wall is between the pivot and the camera
        Vector3 finalPosition = enableCollision
            ? ResolveCollision(pivotPosition, desiredPosition)
            : desiredPosition;

        // 7. Apply to camera
        transform.position = finalPosition;
        transform.rotation = currentRotation;

        // 8. Tiny wobble when a target is counted (hit feedback). Applied after the rig so it is never overwritten.
        if (shakeT > 0f)
        {
            shakeT = Mathf.Max(0f, shakeT - Time.unscaledDeltaTime / Mathf.Max(0.01f, hitShakeDuration));
            float wobble = hitShakeAmount * shakeT;
            transform.position += (transform.right * Random.Range(-1f, 1f) + transform.up * Random.Range(-1f, 1f)) * wobble;
        }
    }

    private Vector3 ResolveCollision(Vector3 pivot, Vector3 desired)
    {
        Vector3 toCamera = desired - pivot;
        float fullDistance = toCamera.magnitude;
        if (fullDistance < 0.01f) return desired;

        Vector3 direction = toCamera / fullDistance;

        // Find the closest solid hit, ignoring the player and trigger volumes
        float closest = fullDistance;
        RaycastHit[] hits = Physics.SphereCastAll(pivot, cameraRadius, direction, fullDistance,
            collisionMask, QueryTriggerInteraction.Ignore);

        for (int i = 0; i < hits.Length; i++)
        {
            if (hits[i].collider.transform.IsChildOf(playerTarget)) continue;
            if (hits[i].distance < closest) closest = hits[i].distance;
        }

        float targetFraction = Mathf.Clamp01(closest / fullDistance);

        // Snap in instantly (never show the inside of a wall), ease back out smoothly
        if (targetFraction < currentDistanceFraction)
            currentDistanceFraction = targetFraction;
        else
            currentDistanceFraction = Mathf.MoveTowards(currentDistanceFraction, targetFraction, zoomOutSpeed * Time.unscaledDeltaTime);

        return pivot + direction * (fullDistance * currentDistanceFraction);
    }
}