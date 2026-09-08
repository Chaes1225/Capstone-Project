using UnityEngine;
using UnityEngine.UI;
using TMPro; // TextMeshPro namespace

[RequireComponent(typeof(LineRenderer))]
public class Shoot : MonoBehaviour
{
    [Header("Shooting Setup")]
    [SerializeField] private Rigidbody ballRigidbody;
    [SerializeField] private Camera mainCamera;

    [Header("UI Display (Assign ONE of these)")]
    [SerializeField] private TextMeshProUGUI tmpAngleText; // For TextMeshPro
    [SerializeField] private Text legacyText;              // For legacy UI Text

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

    [Header("Trajectory Settings")]
    [SerializeField] private int trajectoryPoints = 35;
    [SerializeField] private float timeStep = 0.05f;
    [SerializeField] private LayerMask collisionLayers;

    private LineRenderer lineRenderer;
    private Collider ballCollider;
    private float currentForce;
    private float yaw = 0f;
    private float pitch = 15f;
    private bool isCharging = false;
    private bool isShot = false;

    private Vector3 lockedPosition;
    private Vector3 currentCalculatedVelocity;

    private void Awake()
    {
        lineRenderer = GetComponent<LineRenderer>();
        lineRenderer.useWorldSpace = true;
        lineRenderer.positionCount = 0;

        if (mainCamera == null) mainCamera = Camera.main;
        currentForce = minForce;

        if (mainCamera != null)
        {
            yaw = mainCamera.transform.eulerAngles.y;
        }

        if (ballRigidbody != null)
        {
            ballCollider = ballRigidbody.GetComponent<Collider>();
            ballRigidbody.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            ballRigidbody.interpolation = RigidbodyInterpolation.Interpolate;

            ballRigidbody.isKinematic = true;
            ballRigidbody.constraints = RigidbodyConstraints.FreezeAll;
            lockedPosition = ballRigidbody.transform.position;

            if (TryGetComponent<Collider>(out var shooterCollider) && ballCollider != null)
            {
                Physics.IgnoreCollision(ballCollider, shooterCollider, true);
            }
        }

        UpdateAngleUI();
    }

    private void Update()
    {
        if (isShot || ballRigidbody == null) return;

        ballRigidbody.transform.position = lockedPosition;

        if (Input.GetKeyDown(KeyCode.Space))
        {
            isCharging = true;
            currentForce = minForce;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        if (isCharging && Input.GetKey(KeyCode.Space))
        {
            float mouseX = Input.GetAxis("Mouse X") * mouseSensitivity;
            float mouseY = Input.GetAxis("Mouse Y") * mouseSensitivity;

            yaw += mouseX;
            pitch += mouseY;
            pitch = Mathf.Clamp(pitch, minPitchAngle, maxPitchAngle);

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

        Vector3 targetFocus = isShot ? ballRigidbody.transform.position : lockedPosition;

        if (isCharging)
        {
            Quaternion horizontalRotation = Quaternion.Euler(0f, yaw, 0f);
            Vector3 desiredPos = lockedPosition - (horizontalRotation * Vector3.forward * cameraDistance) + (Vector3.up * cameraHeight);

            mainCamera.transform.position = desiredPos;
            mainCamera.transform.LookAt(lockedPosition + Vector3.up * 0.2f);
        }
        else if (isShot)
        {
            Quaternion horizontalRotation = Quaternion.Euler(0f, yaw, 0f);
            Vector3 targetPos = targetFocus - (horizontalRotation * Vector3.forward * cameraDistance) + (Vector3.up * cameraHeight);
            mainCamera.transform.position = Vector3.Lerp(mainCamera.transform.position, targetPos, 12f * Time.deltaTime);
            mainCamera.transform.LookAt(targetFocus);
        }
    }

    private Vector3 CalculateLaunchVelocity(float force)
    {
        Quaternion aimRotation = Quaternion.Euler(-pitch, yaw, 0f);
        Vector3 forwardDir = aimRotation * Vector3.forward;
        return forwardDir * force;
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

    public void ResetBall()
    {
        if (ballRigidbody != null)
        {
            ballRigidbody.constraints = RigidbodyConstraints.FreezeAll;
            ballRigidbody.isKinematic = true;
            ballRigidbody.velocity = Vector3.zero;
            ballRigidbody.angularVelocity = Vector3.zero;
            ballRigidbody.transform.position = lockedPosition;

            currentForce = minForce;
            pitch = 15f;
            UpdateAngleUI();
            lineRenderer.positionCount = 0;
            isShot = false;
        }
    }
}