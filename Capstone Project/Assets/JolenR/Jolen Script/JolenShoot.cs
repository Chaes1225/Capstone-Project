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
    [SerializeField] private TextMeshProUGUI frictionStatusText;
    [SerializeField] private Slider powerBarSlider;

    [Header("Aim & Camera Orbit Controls")]
    [SerializeField] private float mouseSensitivity = 2.5f;
    [SerializeField] private float minPitchAngle = 5f;
    [SerializeField] private float maxPitchAngle = 60f;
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

    [Header("Space Charge Settings")]
    [SerializeField] private float minForce = 5f;
    [SerializeField] private float maxForce = 30f;
    [SerializeField] private float chargeSpeed = 15f;
    private bool isChargingUpward = true;

    [Header("Precise Side Curve Settings")]
    [SerializeField] private float maxCurveOffset = 3.0f;
    [SerializeField] private float curveAdjustSpeed = 5.0f;
    private float currentCurveAmount = 0f;

    private float shotStartTime = 0f;
    private Vector3 initialLaunchVelocity = Vector3.zero;
    private Vector3 initialPosition = Vector3.zero;
    private Vector3 initialSideDir = Vector3.zero;
    private float shotCurveAmount = 0f;
    private bool isShotFinishedCurving = false;

    [Header("Turn / Fast Stop & Friction Settings")]
    [SerializeField] private float stopVelocityThreshold = 0.35f;
    [SerializeField] private float stopDuration = 0.2f;
    [SerializeField] private float brakingDamping = 2.5f;
    [SerializeField] private float defaultDrag = 0.05f;
    [SerializeField] private float defaultAngularDrag = 0.05f;
    [SerializeField] private float highFrictionDrag = 2.5f;
    [SerializeField] private float highFrictionAngularDrag = 2.5f;
    [SerializeField] private float lowFrictionDrag = 0.01f;
    [SerializeField] private float lowFrictionAngularDrag = 0.01f;

    [Header("Progressive Weight Penalty Settings")]
    [SerializeField] private float baseMass = 1.0f;
    [SerializeField] private int maxPenaltyLevel = 4;
    [SerializeField] private Color normalColor = Color.green;
    [SerializeField] private Color maxHeavyColor = new Color(0.1f, 0.1f, 0.1f);

    [Header("Post-Shot Focus Delay")]
    [SerializeField] private float delayBeforeFocusTarget = 0.8f;

    [Header("Curved Trajectory Settings")]
    [SerializeField] private int trajectoryPoints = 50;
    [SerializeField] private float timeStep = 0.035f;
    [SerializeField] private LayerMask collisionLayers;

    private LineRenderer lineRenderer;
    private Collider ballCollider;
    private float currentForce;
    private float yaw = 0f;
    private float pitch = 20f;
    private bool isCharging = false;
    private bool isShot = false;
    private float stopTimer = 0f;
    private float focusTargetTimer = 0f;
    private bool shouldFocusTarget = true;
    private float initialOverviewTimer = 0f;
    private bool isInitialOverview = true;

    private int currentPenaltyLevel = 0;
    private bool hitCorrectTargetThisTurn = false;
    private string currentSurfaceType = "Normal";

    private Vector3 lockedPosition;
    private Vector3 originalStartPosition;
    private Vector3 currentCalculatedVelocity;
    private Transform currentTarget;
    private Vector3 currentLookAtPoint;
    private bool hasPlayedShiftSound = false;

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
            ballRigidbody.drag = defaultDrag;
            ballRigidbody.angularDrag = defaultAngularDrag;
            ballRigidbody.velocity = Vector3.zero;
            ballRigidbody.angularVelocity = Vector3.zero;
            ballRigidbody.isKinematic = true;
            ballRigidbody.constraints = RigidbodyConstraints.FreezeAll;
            lockedPosition = ballRigidbody.transform.position;

            originalStartPosition = lockedPosition;

            if (ballRenderer == null) ballRenderer = ballRigidbody.GetComponent<MeshRenderer>();
            UpdateWeightDisplay();
            UpdateFrictionDisplay();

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
            ApplyPreciseSideCurvePhysics();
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

        if (Input.GetKeyDown(KeyCode.Space))
        {
            if (JolenTutorialManager.Instance != null && JolenTutorialManager.Instance.CurrentStep == 0)
            {
                JolenTutorialManager.Instance.TryAdvanceStep(0);
            }

            if (SoundManager.Instance != null) SoundManager.Instance.PlayChargeSound();

            isInitialOverview = false;
            isCharging = true;
            currentForce = minForce;
            isChargingUpward = true;
            currentCurveAmount = 0f;

            if (powerBarSlider != null)
            {
                powerBarSlider.gameObject.SetActive(true);
                powerBarSlider.value = currentForce;
            }

            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        if (isCharging && Input.GetKey(KeyCode.Space))
        {
            float mouseX = Input.GetAxis("Mouse X") * mouseSensitivity;
            float mouseY = Input.GetAxis("Mouse Y") * mouseSensitivity;

            yaw += mouseX;
            pitch += mouseY * 0.5f;
            pitch = Mathf.Clamp(pitch, minPitchAngle, maxPitchAngle);
            ballRigidbody.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            if (JolenTutorialManager.Instance != null && JolenTutorialManager.Instance.CurrentStep == 1)
            {
                if (Mathf.Abs(mouseX) > 0.1f || Mathf.Abs(mouseY) > 0.1f || Mathf.Abs(Input.GetAxis("Horizontal")) > 0.1f)
                {
                    JolenTutorialManager.Instance.TryAdvanceStep(1);
                }
            }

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

            float curveInput = Input.GetAxis("Horizontal");
            currentCurveAmount = Mathf.MoveTowards(currentCurveAmount, curveInput * maxCurveOffset, curveAdjustSpeed * Time.deltaTime);

            UpdateAngleUI();

            if (powerBarSlider != null)
            {
                powerBarSlider.value = currentForce;
            }

            currentCalculatedVelocity = CalculateLaunchVelocity(currentForce);
            DrawPreciseCurvedTrajectory(lockedPosition, currentCalculatedVelocity, currentCurveAmount);
        }

        if (isCharging && Input.GetKeyUp(KeyCode.Space))
        {
            if (JolenTutorialManager.Instance != null && JolenTutorialManager.Instance.CurrentStep == 2)
            {
                JolenTutorialManager.Instance.TryAdvanceStep(2);
            }

            if (SoundManager.Instance != null) SoundManager.Instance.PlayShootSound();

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

        if (isHoldingOverviewKey)
        {
            if (!hasPlayedShiftSound)
            {
                if (SoundManager.Instance != null) SoundManager.Instance.PlayShiftOverviewSound();
                hasPlayedShiftSound = true;
            }

            if (JolenTutorialManager.Instance != null && JolenTutorialManager.Instance.CurrentStep == 3)
            {
                JolenTutorialManager.Instance.TryAdvanceStep(3);
            }
        }
        else
        {
            hasPlayedShiftSound = false;
        }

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

    private void OnTriggerStay(Collider other)
    {
        ApplySurfaceFrictionFromTag(other.gameObject.tag);
    }

    private void OnTriggerExit(Collider other)
    {
        if (other.CompareTag("HighFriction") || other.CompareTag("LowFriction"))
        {
            ResetSurfaceFriction();
        }
    }

    private void OnCollisionStay(Collision collision)
    {
        ApplySurfaceFrictionFromTag(collision.gameObject.tag);
    }

    private void OnCollisionExit(Collision collision)
    {
        if (collision.gameObject.CompareTag("HighFriction") || collision.gameObject.CompareTag("LowFriction"))
        {
            ResetSurfaceFriction();
        }
    }

    private void ApplySurfaceFrictionFromTag(string tagName)
    {
        if (ballRigidbody == null) return;

        if (tagName == "HighFriction")
        {
            currentSurfaceType = "High Friction";
            if (!ballRigidbody.isKinematic)
            {
                ballRigidbody.drag = highFrictionDrag;
                ballRigidbody.angularDrag = highFrictionAngularDrag;
            }
            UpdateFrictionDisplay();
        }
        else if (tagName == "LowFriction")
        {
            currentSurfaceType = "Low Friction";
            if (!ballRigidbody.isKinematic)
            {
                ballRigidbody.drag = lowFrictionDrag;
                ballRigidbody.angularDrag = lowFrictionAngularDrag;
            }
            UpdateFrictionDisplay();
        }
    }

    private void ResetSurfaceFriction()
    {
        currentSurfaceType = "Normal";
        if (ballRigidbody != null)
        {
            ballRigidbody.drag = defaultDrag;
            ballRigidbody.angularDrag = defaultAngularDrag;
        }
        UpdateFrictionDisplay();
    }

    private void UpdateFrictionDisplay()
    {
        if (frictionStatusText == null) return;

        if (currentSurfaceType == "High Friction")
        {
            frictionStatusText.text = "<color=orange>Surface: High Friction</color>";
        }
        else if (currentSurfaceType == "Low Friction")
        {
            frictionStatusText.text = "<color=cyan>Surface: Low Friction</color>";
        }
        else
        {
            frictionStatusText.text = "Surface: Normal";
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

    private void ApplyPreciseSideCurvePhysics()
    {
        if (Mathf.Abs(shotCurveAmount) > 0.01f && !isShotFinishedCurving)
        {
            float elapsedTime = Time.time - shotStartTime;
            float maxDuration = trajectoryPoints * timeStep;

            if (elapsedTime <= maxDuration)
            {
                float progress = elapsedTime / maxDuration;
                float curveMultiplier = Mathf.Sin(progress * Mathf.PI);
                Vector3 desiredSidewaysVelocity = initialSideDir * (shotCurveAmount * curveMultiplier * 2.5f);

                Vector3 currentVel = ballRigidbody.velocity;
                Vector3 forwardAndVerticalVel = currentVel - Vector3.Project(currentVel, initialSideDir);
                ballRigidbody.velocity = forwardAndVerticalVel + desiredSidewaysVelocity;
            }
            else
            {
                isShotFinishedCurving = true;
            }
        }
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
                if (SoundManager.Instance != null) SoundManager.Instance.StopRollingSound();

                Vector3 stoppedPos = ballRigidbody.transform.position;
                if (stoppedPos.y < originalStartPosition.y)
                {
                    stoppedPos.y = originalStartPosition.y;
                }

                lockedPosition = stoppedPos;

                ballRigidbody.velocity = Vector3.zero;
                ballRigidbody.angularVelocity = Vector3.zero;

                ballRigidbody.isKinematic = true;
                ballRigidbody.constraints = RigidbodyConstraints.FreezeAll;
                ballRigidbody.transform.position = lockedPosition;
                transform.position = lockedPosition;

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

    public void ResetToOrigin(Vector3 resetPosition = default)
    {
        Vector3 targetPos = (resetPosition == default) ? originalStartPosition : resetPosition;
        if (targetPos.y < originalStartPosition.y)
        {
            targetPos.y = originalStartPosition.y;
        }

        transform.position = targetPos;
        lockedPosition = targetPos;

        if (ballRigidbody != null)
        {
            bool wasKinematic = ballRigidbody.isKinematic;
            ballRigidbody.isKinematic = true;
            ballRigidbody.position = targetPos;
            ballRigidbody.transform.position = targetPos;
            ballRigidbody.velocity = Vector3.zero;
            ballRigidbody.angularVelocity = Vector3.zero;
            ballRigidbody.drag = defaultDrag;
            ballRigidbody.angularDrag = defaultAngularDrag;
            ballRigidbody.constraints = RigidbodyConstraints.FreezeAll;
            ballRigidbody.isKinematic = wasKinematic;
        }

        ResetWeightPenaltyCompletely();
        ResetSurfaceFriction();

        currentForce = minForce;
        currentCurveAmount = 0f;
        shotCurveAmount = 0f;
        pitch = 20f;
        isShot = false;
        isCharging = false;
        isShotFinishedCurving = false;

        if (powerBarSlider != null) powerBarSlider.gameObject.SetActive(false);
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

        initialPosition = lockedPosition;
        initialLaunchVelocity = velocity;
        initialSideDir = Vector3.Cross(Vector3.up, velocity.normalized);
        shotCurveAmount = currentCurveAmount;
        shotStartTime = Time.time;
        isShotFinishedCurving = false;

        Vector3 rollAxis = Vector3.Cross(Vector3.up, velocity.normalized);
        ballRigidbody.angularVelocity = rollAxis * (velocity.magnitude / 0.5f);

        lineRenderer.positionCount = 0;
        isShot = true;
        stopTimer = 0f;
        shouldFocusTarget = false;

        hitCorrectTargetThisTurn = false;

        if (SoundManager.Instance != null) SoundManager.Instance.StartRollingSound();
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
    }

    public void OnTargetHitSuccess()
    {
        hitCorrectTargetThisTurn = true;
        currentPenaltyLevel = 0;
        ballRigidbody.mass = baseMass;

        UpdateWeightDisplay();
    }

    public void ResetWeightPenaltyCompletely()
    {
        currentPenaltyLevel = 0;

        if (ballRigidbody != null)
        {
            ballRigidbody.mass = baseMass;
        }

        UpdateWeightDisplay();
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

    private void DrawPreciseCurvedTrajectory(Vector3 startPos, Vector3 startVelocity, float curveOffset)
    {
        lineRenderer.positionCount = trajectoryPoints;
        Vector3 currentPos = startPos;
        Vector3 gravity = Physics.gravity;

        Vector3 sideDir = Vector3.Cross(Vector3.up, startVelocity.normalized);

        for (int i = 0; i < trajectoryPoints; i++)
        {
            float t = i * timeStep;
            Vector3 point = startPos + startVelocity * t + 0.5f * gravity * (t * t);

            float progress = (float)i / trajectoryPoints;
            float curveFactor = Mathf.Sin(progress * Mathf.PI);
            point += sideDir * (curveOffset * curveFactor);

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
        string textValue = $"Angle: {pitch:F1}° | Curve: {currentCurveAmount:F1}";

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

    
}