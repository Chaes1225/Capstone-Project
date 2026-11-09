using UnityEngine;
using UnityEngine.UI;
using TMPro;

[RequireComponent(typeof(LineRenderer))]
public class Shoot : MonoBehaviour
{
    [Header("Shooting Setup")]
    [SerializeField] private Rigidbody ballRigidbody;
    [SerializeField] private Camera mainCamera;
    [SerializeField] private MeshRenderer ballRenderer;

    [Header("UI Display")]
    [SerializeField] private TextMeshProUGUI tmpAngleText;
    [SerializeField] private Text legacyText;
    [SerializeField] private TextMeshProUGUI weightStatusText;
    [SerializeField] private Slider powerBarSlider; // UI Slider indicator para sa lakas ng tira

    [Header("Aim & Camera Orbit Controls")]
    [SerializeField] private float mouseSensitivity = 2.5f;
    [SerializeField] private float minPitchAngle = 0f;
    [SerializeField] private float maxPitchAngle = 55f;
    [SerializeField] private float cameraDistance = 4.5f;
    [SerializeField] private float cameraHeight = 1.8f;
    [SerializeField] private float cameraSmoothSpeed = 6f;
    [SerializeField] private float lookAtSmoothSpeed = 5f;

    [Header("Map Overview / Zoom Out Settings")]
    [SerializeField] private KeyCode mapOverviewKey = KeyCode.LeftShift;
    [SerializeField] private Vector3 mapCenterPosition = new Vector3(0f, 2.5f, 7.24f);
    [SerializeField] private float mapOverviewHeight = 27f;
    [SerializeField] private float mapOverviewDistance = 1f;
    [SerializeField] private float initialOverviewDuration = 2.5f;
    [SerializeField] private float normalFOV = 60f;
    [SerializeField] private float overviewFOV = 60f;

    [Header("Force & Ping-Pong Charge Settings")]
    [SerializeField] private float minForce = 5f;
    [SerializeField] private float maxForce = 25f;
    [SerializeField] private float chargeSpeed = 20f;
    private bool isChargingUpward = true; // Flag para sa Ping-Pong charge (taas-baba ng power)

    [Header("Turn / Fast Stop Detection")]
    [SerializeField] private float stopVelocityThreshold = 0.35f;
    [SerializeField] private float stopDuration = 0.2f;
    [SerializeField] private float brakingDamping = 2.5f;

    [Header("Progressive Weight Penalty Settings")]
    [SerializeField] private float baseMass = 1.0f;
    [SerializeField] private int maxPenaltyLevel = 4;
    [SerializeField] private Color normalColor = Color.green;
    [SerializeField] private Color maxHeavyColor = new Color(0.1f, 0.1f, 0.1f);

    [Header("Post-Shot Focus Delay")]
    [SerializeField] private float delayBeforeFocusTarget = 0.8f;

    [Header("Curved Trajectory Settings")]
    [SerializeField] private int trajectoryPoints = 40;
    [SerializeField] private float timeStep = 0.04f;
    [SerializeField] private LayerMask collisionLayers;

    private LineRenderer lineRenderer;
    private Collider ballCollider;
    private float currentForce;
    private float yaw = 0f;
    private float pitch = 15f;
    private bool isCharging = false;
    private bool isShot = false;
    private float stopTimer = 0f;
    private float focusTargetTimer = 0f;
    private bool shouldFocusTarget = true;
    private float initialOverviewTimer = 0f;
    private bool isInitialOverview = true;

    private int currentPenaltyLevel = 0;
    private bool hitCorrectTargetThisTurn = false;

    private Vector3 lockedPosition;
    private Vector3 currentCalculatedVelocity;
    private Transform currentTarget;
    private Vector3 currentLookAtPoint;

    private void Awake()
    {
        lineRenderer = GetComponent<LineRenderer>();
        lineRenderer.useWorldSpace = true;
        lineRenderer.positionCount = 0;

        if (mainCamera == null) mainCamera = Camera.main;
        currentForce = minForce;

        if (powerBarSlider != null)
        {
            powerBarSlider.minValue = minForce;
            powerBarSlider.maxValue = maxForce;
            powerBarSlider.value = minForce;
            powerBarSlider.gameObject.SetActive(false);
        }

        if (ballRigidbody != null)
        {
            ballCollider = ballRigidbody.GetComponent<Collider>();
            ballRigidbody.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            ballRigidbody.interpolation = RigidbodyInterpolation.Interpolate;

            ballRigidbody.mass = baseMass;
            ballRigidbody.velocity = Vector3.zero;
            ballRigidbody.angularVelocity = Vector3.zero;
            ballRigidbody.isKinematic = true;
            ballRigidbody.constraints = RigidbodyConstraints.FreezeAll;
            lockedPosition = ballRigidbody.transform.position;

            if (ballRenderer == null) ballRenderer = ballRigidbody.GetComponent<MeshRenderer>();
            UpdateWeightDisplay();

            if (TryGetComponent<Collider>(out var shooterCollider) && ballCollider != null)
            {
                Physics.IgnoreCollision(ballCollider, shooterCollider, true);
            }
        }

        currentLookAtPoint = lockedPosition;
    }

    private void Start()
    {
        FaceNearestTarget();
        UpdateAngleUI();
    }

    private void Update()
    {
        if (ballRigidbody == null) return;

        if (isInitialOverview)
        {
            initialOverviewTimer += Time.deltaTime;
            if (initialOverviewTimer >= initialOverviewDuration)
            {
                isInitialOverview = false;
            }
        }

        if (isShot)
        {
            CheckIfBallStopped();
            return;
        }

        if (!shouldFocusTarget)
        {
            focusTargetTimer += Time.deltaTime;
            if (focusTargetTimer >= delayBeforeFocusTarget)
            {
                shouldFocusTarget = true;
                FaceNearestTarget();
            }
        }

        ballRigidbody.transform.position = lockedPosition;

        // 1. SISIMULAN ANG CHARGING O PAG-AIM
        if (Input.GetKeyDown(KeyCode.Space))
        {
            isInitialOverview = false;
            isCharging = true;
            currentForce = minForce;
            isChargingUpward = true;

            if (powerBarSlider != null)
            {
                powerBarSlider.gameObject.SetActive(true);
                powerBarSlider.value = minForce;
            }

            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;

            shouldFocusTarget = true;
            FaceNearestTarget();
        }

        // 2. HABANG HAWAK ANG SPACE: ATRAS-ABANTE ANG CHARGE AT GUMUGUHIT NG PAKURBANG LINYA
        if (isCharging && Input.GetKey(KeyCode.Space))
        {
            float mouseX = Input.GetAxis("Mouse X") * mouseSensitivity;
            float mouseY = Input.GetAxis("Mouse Y") * mouseSensitivity;

            yaw += mouseX;
            pitch += mouseY;
            pitch = Mathf.Clamp(pitch, minPitchAngle, maxPitchAngle);

            ballRigidbody.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            UpdateAngleUI();

            // PING-PONG POWER CHARGE (Lalakas at hahina habang nakahawak sa Space)
            if (isChargingUpward)
            {
                currentForce += chargeSpeed * Time.deltaTime;
                if (currentForce >= maxForce)
                {
                    currentForce = maxForce;
                    isChargingUpward = false;
                }
            }
            else
            {
                currentForce -= chargeSpeed * Time.deltaTime;
                if (currentForce <= minForce)
                {
                    currentForce = minForce;
                    isChargingUpward = true;
                }
            }

            // Update UI Slider
            if (powerBarSlider != null)
            {
                powerBarSlider.value = currentForce;
            }

            // Iguhit ang pakurbang arko base sa velocity
            currentCalculatedVelocity = CalculateLaunchVelocity(currentForce);
            DrawCurvedTrajectory(lockedPosition, currentCalculatedVelocity);
        }

        // 3. PAG-RELEASE NG SPACE: PAPAPUTUKIN ANG JOLEN
        if (isCharging && Input.GetKeyUp(KeyCode.Space))
        {
            isCharging = false;

            if (powerBarSlider != null)
            {
                powerBarSlider.gameObject.SetActive(false);
            }

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            currentCalculatedVelocity = CalculateLaunchVelocity(currentForce);
            ShootBall(currentCalculatedVelocity);
        }
    }

    private void LateUpdate()
    {
        if (mainCamera == null || ballRigidbody == null) return;

        bool isHoldingOverviewKey = Input.GetKey(mapOverviewKey);
        if ((isInitialOverview || isHoldingOverviewKey) && !isCharging && !isShot)
        {
            Vector3 overviewCamPos = mapCenterPosition + new Vector3(0f, mapOverviewHeight, -mapOverviewDistance);
            mainCamera.transform.position = Vector3.Lerp(mainCamera.transform.position, overviewCamPos, 5f * Time.deltaTime);

            mainCamera.fieldOfView = Mathf.Lerp(mainCamera.fieldOfView, overviewFOV, 5f * Time.deltaTime);

            currentLookAtPoint = Vector3.Lerp(currentLookAtPoint, mapCenterPosition, 7f * Time.deltaTime);
            mainCamera.transform.LookAt(currentLookAtPoint);
            return;
        }

        mainCamera.fieldOfView = Mathf.Lerp(mainCamera.fieldOfView, normalFOV, 6f * Time.deltaTime);

        if (currentTarget == null || !currentTarget.gameObject.activeInHierarchy)
        {
            currentTarget = FindNearestTarget();
        }

        Vector3 ballPos = ballRigidbody.transform.position;

        if (isShot)
        {
            Vector3 followOffset = -ballRigidbody.velocity.normalized * cameraDistance;
            if (ballRigidbody.velocity.sqrMagnitude < 0.2f)
            {
                Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
                followOffset = -(rot * Vector3.forward * cameraDistance);
            }
            followOffset.y = cameraHeight;

            Vector3 targetCamPos = ballPos + followOffset;
            mainCamera.transform.position = Vector3.Lerp(mainCamera.transform.position, targetCamPos, cameraSmoothSpeed * Time.deltaTime);

            currentLookAtPoint = Vector3.Lerp(currentLookAtPoint, ballPos + Vector3.up * 0.2f, 12f * Time.deltaTime);
            mainCamera.transform.LookAt(currentLookAtPoint);
            return;
        }

        Quaternion horizontalRot = Quaternion.Euler(0f, yaw, 0f);
        Vector3 desiredCamPos = lockedPosition - (horizontalRot * Vector3.forward * cameraDistance) + (Vector3.up * cameraHeight);
        mainCamera.transform.position = Vector3.Lerp(mainCamera.transform.position, desiredCamPos, cameraSmoothSpeed * Time.deltaTime);

        if (isCharging)
        {
            Vector3 forwardAimPoint = lockedPosition + (horizontalRot * Vector3.forward * 10f) + (Vector3.up * 0.35f);
            currentLookAtPoint = Vector3.Lerp(currentLookAtPoint, forwardAimPoint, 10f * Time.deltaTime);
            mainCamera.transform.LookAt(currentLookAtPoint);
        }
        else if (shouldFocusTarget && currentTarget != null)
        {
            Vector3 targetPoint = currentTarget.position + (Vector3.up * 0.35f);
            currentLookAtPoint = Vector3.Lerp(currentLookAtPoint, targetPoint, lookAtSmoothSpeed * Time.deltaTime);
            mainCamera.transform.LookAt(currentLookAtPoint);
        }
        else
        {
            currentLookAtPoint = Vector3.Lerp(currentLookAtPoint, lockedPosition + Vector3.up * 0.2f, lookAtSmoothSpeed * Time.deltaTime);
            mainCamera.transform.LookAt(currentLookAtPoint);
        }
    }

    public void FaceNearestTarget()
    {
        TargetJolen[] targets = Object.FindObjectsByType<TargetJolen>(FindObjectsSortMode.None);
        int requiredOrder = (JolenGameManager.Instance != null) ? JolenGameManager.Instance.GetCurrentRequiredIndex() : 1;

        Transform targetTransform = null;

        foreach (var t in targets)
        {
            if (t != null && t.gameObject.activeInHierarchy && t.targetIndex == requiredOrder)
            {
                targetTransform = t.transform;
                break;
            }
        }

        if (targetTransform != null)
        {
            Vector3 targetDir = targetTransform.position - transform.position;
            targetDir.y = 0f;

            if (targetDir.sqrMagnitude > 0.01f)
            {
                transform.rotation = Quaternion.LookRotation(targetDir, Vector3.up);
            }
        }
    }

    private Transform FindNearestTarget()
    {
        TargetJolen[] targets = Object.FindObjectsByType<TargetJolen>(FindObjectsSortMode.None);
        int requiredOrder = (JolenGameManager.Instance != null) ? JolenGameManager.Instance.GetCurrentRequiredIndex() : 1;

        foreach (var t in targets)
        {
            if (t != null && t.gameObject.activeInHierarchy && t.targetIndex == requiredOrder)
            {
                return t.transform;
            }
        }

        Transform closest = null;
        float shortestDist = float.MaxValue;
        Vector3 origin = ballRigidbody != null ? ballRigidbody.transform.position : transform.position;

        foreach (var t in targets)
        {
            if (t == null || !t.gameObject.activeInHierarchy) continue;
            float dist = Vector3.Distance(origin, t.transform.position);
            if (dist < shortestDist)
            {
                shortestDist = dist;
                closest = t.transform;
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

                if (!hitCorrectTargetThisTurn)
                {
                    IncreaseWeightPenalty();
                }

                shouldFocusTarget = false;
                focusTargetTimer = 0f;
            }
        }
        else
        {
            stopTimer = 0f;
        }
    }

    private Vector3 CalculateLaunchVelocity(float force)
    {
        float weightDampening = Mathf.Pow(0.75f, currentPenaltyLevel);
        float effectiveForce = force * weightDampening;

        Quaternion aimRotation = Quaternion.Euler(-pitch, yaw, 0f);
        return (aimRotation * Vector3.forward) * effectiveForce;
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
        shouldFocusTarget = false;

        hitCorrectTargetThisTurn = false;
    }

    public void IncreaseWeightPenalty()
    {
        if (currentPenaltyLevel < maxPenaltyLevel)
        {
            currentPenaltyLevel++;
        }

        float multiplier = Mathf.Pow(2f, currentPenaltyLevel);
        ballRigidbody.mass = baseMass * multiplier;

        UpdateWeightDisplay();
        Debug.Log($"<color=red>Lalong bumigat ang jolen! Antas: {currentPenaltyLevel} ({multiplier}x Mass)</color>");
    }

    public void OnTargetHitSuccess()
    {
        hitCorrectTargetThisTurn = true;
        currentPenaltyLevel = 0;
        ballRigidbody.mass = baseMass;

        UpdateWeightDisplay();
        Debug.Log("<color=green>Natamaan ang tamang target! Bumalik sa normal ang bigat.</color>");
    }

    private void UpdateWeightDisplay()
    {
        float multiplier = Mathf.Pow(2f, currentPenaltyLevel);

        if (ballRenderer != null)
        {
            float t = (float)currentPenaltyLevel / maxPenaltyLevel;
            ballRenderer.material.color = Color.Lerp(normalColor, maxHeavyColor, t);
        }

        if (weightStatusText != null)
        {
            if (currentPenaltyLevel == 0)
            {
                weightStatusText.text = "<color=green>Weight: Normal (1x)</color>";
            }
            else
            {
                weightStatusText.text = $"<color=red>Weight: Heavy ({multiplier}x)</color>";
            }
        }
    }

    // PAKURBANG TRAJECTORY SIMULATOR (Physics Parabola)
    private void DrawCurvedTrajectory(Vector3 startPos, Vector3 startVelocity)
    {
        lineRenderer.positionCount = trajectoryPoints;
        Vector3 currentPos = startPos;
        Vector3 gravity = Physics.gravity;

        for (int i = 0; i < trajectoryPoints; i++)
        {
            float t = i * timeStep;
            // Physical Projectile Motion Equation: S = Ut + 1/2(a * t^2)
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

    public void TriggerRoundOverview()
    {
        isInitialOverview = true;
        initialOverviewTimer = 0f;
    }

    public void ResetToOrigin(Vector3 resetPosition)
    {
        transform.position = resetPosition;

        if (ballRigidbody != null)
        {
            ballRigidbody.velocity = Vector3.zero;
            ballRigidbody.angularVelocity = Vector3.zero;
            ballRigidbody.isKinematic = true;
            ballRigidbody.constraints = RigidbodyConstraints.FreezeAll;
            ballRigidbody.mass = baseMass;
        }

        currentPenaltyLevel = 0;
        currentForce = minForce;
        pitch = 15f;
        isShot = false;
        isCharging = false;

        if (powerBarSlider != null) powerBarSlider.gameObject.SetActive(false);

        UpdateWeightDisplay();
    }
}