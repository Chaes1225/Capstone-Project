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

    [Header("Wall Collision")]
    [SerializeField] private bool enableCollision = true;
    [Tooltip("Layers the camera should not pass through. Exclude Player, Target, Ammo and UI layers if the camera gets pushed by them.")]
    [SerializeField] private LayerMask collisionMask = ~0;
    [SerializeField] private float cameraRadius = 0.2f;
    [Tooltip("How fast the camera eases back out after a wall is no longer in the way")]
    [SerializeField] private float zoomOutSpeed = 8f;

    private float yaw = 0f;
    private float pitch = 0f;

    // 1 = full distance, lower = pulled in by a wall
    private float currentDistanceFraction = 1f;

    void Start()
    {
        if (playerTarget != null)
        {
            yaw = playerTarget.eulerAngles.y;
        }
    }

    void LateUpdate()
    {
        if (playerTarget == null) return;

        // 1. Gather Mouse Input (only while the cursor is locked, so menus/pause don't spin the camera)
        bool inputActive = Cursor.lockState == CursorLockMode.Locked && Time.timeScale > 0f;
        if (inputActive)
        {
            yaw += Input.GetAxis("Mouse X") * mouseSensitivity;
            pitch -= Input.GetAxis("Mouse Y") * mouseSensitivity;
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