using UnityEngine;
using UnityEngine.UI;
using TMPro;

[RequireComponent(typeof(LineRenderer))]
public class Shoot : MonoBehaviour
{
    [Header("Shooting Setup")]
    [SerializeField] private Rigidbody ballRigidbody;
    [SerializeField] private Camera mainCamera;

    [Header("UI Display (Assign ONE of these)")]
    [SerializeField] private TextMeshProUGUI tmpAngleText;
    [SerializeField] private Text legacyText;

    [Header("Aim & Camera Orbit Controls")]
    [SerializeField] private float mouseSensitivity = 2.5f;
    [SerializeField] private float minPitchAngle = 0f;
    [SerializeField] private float maxPitchAngle = 55f;
    [SerializeField] private float cameraDistance = 4.5f;
    [SerializeField] private float cameraHeight = 1.6f;

    [Header("Force & Charge Settings")]
    [SerializeField] private float minForce = 5f;
    [SerializeField] private float maxForce = 25f;
    [SerializeField] private float chargeSpeed = 15f;

    [Header("Turn / Fast Stop Detection")]
    [SerializeField] private float stopVelocityThreshold = 0.35f;
    [SerializeField] private float stopDuration = 0.15f;
    [SerializeField] private float brakingDamping = 2f;

    [Header("Trajectory Settings")]
    [SerializeField] private int trajectoryPoints = 35;
    [SerializeField] private float timeStep = 0.05f;
    [SerializeField] private LayerMask collisionLayers;

    [Header("Target Auto-Alignment")]
    [SerializeField] private string targetTag = "Target";

    private LineRenderer lineRenderer;
    private Collider ballCollider;
    private float currentForce;
    private float yaw = 0f;
    private float pitch = 15f;
    private bool isCharging = false;
    private bool isShot = false;
    private float stopTimer = 0f;

    private Vector3 lockedPosition;
    private Vector3 currentCalculatedVelocity;
    private Transform currentTarget; // Single declaration

    private void Awake()
    {
        lineRenderer = GetComponent<LineRenderer>();
        lineRenderer.useWorldSpace = true;
        lineRenderer.positionCount = 0;

        if (mainCamera == null) mainCamera = Camera.main;
        currentForce = minForce;

        if (ballRigidbody != null)
        {
            ballCollider = ballRigidbody.GetComponent<Collider>();
            ballRigidbody.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            ballRigidbody.interpolation = RigidbodyInterpolation.Interpolate;

            ballRigidbody.velocity = Vector3.zero;
            ballRigidbody.angularVelocity = Vector3.zero;
            ballRigidbody.isKinematic = true;
            ballRigidbody.constraints = RigidbodyConstraints.FreezeAll;
            lockedPosition = ballRigidbody.transform.position;

            if (TryGetComponent<Collider>(out var shooterCollider) && ballCollider != null)
            {
                Physics.IgnoreCollision(ballCollider, shooterCollider, true);
            }
        }
    }

    private void Start()
    {
        FaceNearestTarget();
        UpdateAngleUI();
    }

    private void Update()
    {
        if (ballRigidbody == null) return;

        if (isShot)
        {
            CheckIfBallStopped();
            return;
        }

        ballRigidbody.transform.position = lockedPosition;

        if (Input.GetKeyDown(KeyCode.Space))
        {
            isCharging = true;
            currentForce = minForce;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;

            FaceNearestTarget();
        }

        if (isCharging && Input.GetKey(KeyCode.Space))
        {
            float mouseX = Input.GetAxis("Mouse X") * mouseSensitivity;
            float mouseY = Input.GetAxis("Mouse Y") * mouseSensitivity;

            yaw += mouseX;
            pitch += mouseY;
            pitch = Mathf.Clamp(pitch, minPitchAngle, maxPitchAngle);

            ballRigidbody.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            UpdateAngleUI();

            currentForce = Mathf.MoveTowards(currentForce, maxForce, chargeSpeed * Time.deltaTime);

            currentCalculatedVelocity = CalculateLaunchVelocity(currentForce);
            DrawTrajectory(lockedPosition, currentCalculatedVelocity);
        }

        if (isCharging && Input.GetKeyUp(KeyCode.Space))
        {
            isCharging = false;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            currentCalculatedVelocity = CalculateLaunchVelocity(currentForce);
            ShootBall(currentCalculatedVelocity);
        }
    }

    private void LateUpdate()
    {
        if (mainCamera == null || ballRigidbody == null) return;

        Vector3 ballPos = isShot ? ballRigidbody.transform.position : lockedPosition;

        if (isShot)
        {
            Quaternion flightRot = Quaternion.Euler(0f, yaw, 0f);
            Vector3 targetCamPos = ballPos - (flightRot * Vector3.forward * cameraDistance) + (Vector3.up * cameraHeight);
            mainCamera.transform.position = Vector3.Lerp(mainCamera.transform.position, targetCamPos, 12f * Time.deltaTime);
            mainCamera.transform.LookAt(ballPos);
            return;
        }

        if (currentTarget != null)
        {
            Vector3 directionToTarget = (currentTarget.position - ballPos);
            directionToTarget.y = 0f;

            if (directionToTarget.sqrMagnitude > 0.001f)
            {
                Vector3 forwardNormalized = directionToTarget.normalized;
                Quaternion mouseOffset = Quaternion.Euler(0f, yaw - (Mathf.Atan2(forwardNormalized.x, forwardNormalized.z) * Mathf.Rad2Deg), 0f);
                Vector3 aimDirection = mouseOffset * forwardNormalized;

                Vector3 desiredCamPos = ballPos - (aimDirection * cameraDistance) + (Vector3.up * cameraHeight);
                mainCamera.transform.position = desiredCamPos;

                Vector3 targetLookPoint = currentTarget.position + (Vector3.up * 0.3f);
                mainCamera.transform.LookAt(targetLookPoint);
            }
        }
        else
        {
            Quaternion horizontalRotation = Quaternion.Euler(0f, yaw, 0f);
            Vector3 fallbackPos = ballPos - (horizontalRotation * Vector3.forward * cameraDistance) + (Vector3.up * cameraHeight);
            mainCamera.transform.position = fallbackPos;
            mainCamera.transform.LookAt(ballPos + Vector3.up * 0.5f);
        }
    }

    public void FaceNearestTarget()
    {
        currentTarget = FindNearestTarget();

        if (currentTarget != null && ballRigidbody != null)
        {
            Vector3 directionToTarget = currentTarget.position - lockedPosition;
            directionToTarget.y = 0f;

            if (directionToTarget.sqrMagnitude > 0.001f)
            {
                yaw = Mathf.Atan2(directionToTarget.x, directionToTarget.z) * Mathf.Rad2Deg;
                ballRigidbody.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            }
        }
        else if (mainCamera != null)
        {
            yaw = mainCamera.transform.eulerAngles.y;
        }
    }

    private Transform FindNearestTarget()
    {
        TargetJolen[] targets = Object.FindObjectsByType<TargetJolen>(FindObjectsSortMode.None);
        Transform closest = null;
        float shortestDist = float.MaxValue;
        Vector3 origin = ballRigidbody != null ? ballRigidbody.transform.position : transform.position;

        foreach (var t in targets)
        {
            if (t == null) continue;
            float dist = Vector3.Distance(origin, t.transform.position);
            if (dist < shortestDist)
            {
                shortestDist = dist;
                closest = t.transform;
            }
        }

        if (closest == null)
        {
            GameObject[] tagged = GameObject.FindGameObjectsWithTag(targetTag);
            foreach (var go in tagged)
            {
                if (go == null) continue;
                float dist = Vector3.Distance(origin, go.transform.position);
                if (dist < shortestDist)
                {
                    shortestDist = dist;
                    closest = go.transform;
                }
            }
        }

        return closest;
    }

    private void CheckIfBallStopped()
    {
        if (ballRigidbody.velocity.magnitude < 2f)
        {
            ballRigidbody.velocity = Vector3.Lerp(ballRigidbody.velocity, Vector3.zero, brakingDamping * Time.deltaTime);
            ballRigidbody.angularVelocity = Vector3.Lerp(ballRigidbody.angularVelocity, Vector3.zero, brakingDamping * Time.deltaTime);
        }

        if (ballRigidbody.velocity.magnitude < stopVelocityThreshold &&
            ballRigidbody.angularVelocity.magnitude < stopVelocityThreshold)
        {
            stopTimer += Time.deltaTime;

            if (stopTimer >= stopDuration)
            {
                lockedPosition = ballRigidbody.transform.position;

                ballRigidbody.velocity = Vector3.zero;
                ballRigidbody.angularVelocity = Vector3.zero;

                ballRigidbody.isKinematic = true;
                ballRigidbody.constraints = RigidbodyConstraints.FreezeAll;

                isShot = false;
                stopTimer = 0f;

                FaceNearestTarget();
            }
        }
        else
        {
            stopTimer = 0f;
        }
    }

    private Vector3 CalculateLaunchVelocity(float force)
    {
        Quaternion aimRotation = Quaternion.Euler(-pitch, yaw, 0f);
        return (aimRotation * Vector3.forward) * force;
    }

    private void ShootBall(Vector3 velocity)
    {
        ballRigidbody.constraints = RigidbodyConstraints.None;
        ballRigidbody.isKinematic = false;
        ballRigidbody.transform.position = lockedPosition;
        ballRigidbody.velocity = velocity;

        Vector3 rollAxis = Vector3.Cross(Vector3.up, velocity.normalized);
        ballRigidbody.angularVelocity = rollAxis * (velocity.magnitude / 0.5f);

        lineRenderer.positionCount = 0;
        isShot = true;
        stopTimer = 0f;
    }

    private void DrawTrajectory(Vector3 startPos, Vector3 startVelocity)
    {
        lineRenderer.positionCount = trajectoryPoints;
        Vector3 currentPos = startPos;
        Vector3 gravity = Physics.gravity;

        for (int i = 0; i < trajectoryPoints; i++)
        {
            float t = i * timeStep;
            Vector3 point = startPos + startVelocity * t + 0.5f * gravity * (t * t);

            if (i > 0)
            {
                if (Physics.Linecast(currentPos, point, out RaycastHit hit, collisionLayers))
                {
                    lineRenderer.positionCount = i + 1;
                    lineRenderer.SetPosition(i, hit.point);
                    break;
                }
            }

            lineRenderer.SetPosition(i, point);
            currentPos = point;
        }
    }

    private void UpdateAngleUI()
    {
        string textValue = $"Angle: {pitch:F1}°";

        if (tmpAngleText != null)
        {
            tmpAngleText.text = textValue;
        }
        else if (legacyText != null)
        {
            legacyText.text = textValue;
        }
    }

    public void ResetToOrigin(Vector3 resetPosition)
    {
        if (ballRigidbody != null)
        {
            lockedPosition = resetPosition;

            ballRigidbody.velocity = Vector3.zero;
            ballRigidbody.angularVelocity = Vector3.zero;

            ballRigidbody.isKinematic = true;
            ballRigidbody.constraints = RigidbodyConstraints.FreezeAll;
            ballRigidbody.transform.position = lockedPosition;

            currentForce = minForce;
            pitch = 15f;
            FaceNearestTarget();
            UpdateAngleUI();
            lineRenderer.positionCount = 0;
            isShot = false;
            stopTimer = 0f;
        }
    }
}