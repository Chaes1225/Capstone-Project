using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

[RequireComponent(typeof(LineRenderer))]
public class Shoot : MonoBehaviour
{
    public enum PowerControlMode
    {
        ManualPull,   // Mouse Y (pull back) / scroll wheel sets the power, like a slingshot
        Oscillate     // Old behaviour: power bounces between min and max while Space is held
    }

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
    [SerializeField] private float defaultPitchAngle = 20f;
    [SerializeField] private float minPitchAngle = 0f;
    [SerializeField] private float maxPitchAngle = 60f;
    [SerializeField] private float pitchAdjustSpeed = 45f;
    [SerializeField] private float cameraDistance = 4.5f;
    [SerializeField] private float cameraHeight = 1.8f;
    [SerializeField] private float cameraSmoothSpeed = 6f;
    [SerializeField] private float lookAtSmoothSpeed = 5f;

    [Header("W / S Vertical Control")]
    [SerializeField] private bool allowInFlightVerticalControl = true;
    [SerializeField] private float verticalLiftForce = 40f;

    [Header("Map Overview / Zoom Out Settings")]
    [SerializeField] private KeyCode mapOverviewKey = KeyCode.LeftShift;
    [SerializeField] private Vector3 mapCenterPosition = new Vector3(0f, 2.5f, 7.24f);
    [SerializeField] private float mapOverviewHeight = 27f;
    [SerializeField] private float mapOverviewDistance = 1f;
    [SerializeField] private float initialOverviewDuration = 2.5f;
    [SerializeField] private float normalFOV = 60f;
    [SerializeField] private float overviewFOV = 60f;

    [Header("Power Control (synced with Power Slider)")]
    [SerializeField] private PowerControlMode powerControlMode = PowerControlMode.ManualPull;
    [Tooltip("Power gained per unit of Mouse Y movement. Pull the mouse toward you = more power")]
    [SerializeField] private float pullSensitivity = 6f;
    [Tooltip("Extra fine control with the mouse wheel")]
    [SerializeField] private float scrollPowerStep = 1.5f;
    [SerializeField] private Color lowPowerColor = new Color(0.3f, 0.85f, 0.2f);
    [SerializeField] private Color highPowerColor = new Color(1f, 0.25f, 0.1f);

    [Header("Space Charge Settings")]
    [SerializeField] private float minForce = 5f;
    [SerializeField] private float maxForce = 30f;
    [Tooltip("Only used in Oscillate mode")]
    [SerializeField] private float chargeSpeed = 15f;
    private bool isChargingUpward = true;

    [Header("Precise Side Curve Settings")]
    [SerializeField] private float maxCurveOffset = 3.0f;
    [SerializeField] private float curveAdjustSpeed = 5.0f;
    [Tooltip("How long (seconds) the side curve is applied after launch")]
    [SerializeField] private float curveDuration = 1.75f;
    [Tooltip("Sideways speed per unit of curve")]
    [SerializeField] private float curveSpeedMultiplier = 2.5f;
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
    [SerializeField] private LayerMask groundCheckLayers = ~0;
    [SerializeField] private float groundCheckTolerance = 0.15f;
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

    [Header("Trajectory Preview (Angry Birds style)")]
    [SerializeField] private bool showDots = true;
    [SerializeField] private bool showLine = false;
    [Tooltip("Optional. Leave empty to use a small sphere")]
    [SerializeField] private GameObject dotPrefab;
    [SerializeField] private int maxDots = 30;
    [Tooltip("Physics steps between each dot. Higher = dots further apart")]
    [SerializeField] private int simulationStepsPerDot = 3;
    [SerializeField] private float dotSize = 0.18f;
    [Range(0.1f, 1f)]
    [SerializeField] private float endDotScale = 0.5f;
    [SerializeField] private float previewHeightOffset = 0.02f;
    [SerializeField] private LayerMask collisionLayers = ~0;
    [SerializeField] private bool showPitchOnTrajectory = true;

    private LineRenderer lineRenderer;
    private Collider ballCollider;
    private float currentForce;
    private float yaw = 0f;
    private float currentPitch;
    private bool isCharging = false;
    private bool isShot = false;
    private float stopTimer = 0f;
    private float focusTargetTimer = 0f;
    private bool shouldFocusTarget = true;
    private float initialOverviewTimer = 0f;
    private bool isInitialOverview = true;
    private int mouseIgnoreFrames = 0;

    private int currentPenaltyLevel = 0;
    private bool hitCorrectTargetThisTurn = false;
    private string currentSurfaceType = "Normal";

    private Vector3 lockedPosition;
    private Vector3 originalStartPosition;
    private Vector3 currentCalculatedVelocity;
    private Transform currentTarget;
    private Vector3 currentLookAtPoint;
    private bool hasPlayedShiftSound = false;

    // Trajectory preview helpers
    private readonly List<Vector3> previewPoints = new List<Vector3>();
    private readonly List<Transform> dotPool = new List<Transform>();
    private Transform dotRoot;
    private Material dotMaterial;
    private Image powerFillImage;
    private Color currentPowerColor = Color.green;

    private void Awake()
    {
        lineRenderer = GetComponent<LineRenderer>();
        lineRenderer.useWorldSpace = true;
        lineRenderer.positionCount = 0;

        if (mainCamera == null) mainCamera = Camera.main;
        currentForce = minForce;
        currentPitch = Mathf.Clamp(defaultPitchAngle, minPitchAngle, maxPitchAngle);

        if (powerBarSlider != null)
        {
            // The slider shows the ACTUAL launch power (after weight penalty), 0 to maxForce
            powerBarSlider.minValue = 0f;
            powerBarSlider.maxValue = maxForce;
            powerBarSlider.value = 0f;
            if (powerBarSlider.fillRect != null)
            {
                powerFillImage = powerBarSlider.fillRect.GetComponent<Image>();
            }
            powerBarSlider.gameObject.SetActive(false);
        }

        if (ballRigidbody != null)
        {
            ballCollider = ballRigidbody.GetComponent<Collider>();
            ballRigidbody.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            ballRigidbody.interpolation = RigidbodyInterpolation.Interpolate;
            ballRigidbody.useGravity = true;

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

            // Only ignore collision when the shooter is a DIFFERENT collider than the ball
            if (TryGetComponent<Collider>(out var shooterCollider) && ballCollider != null && shooterCollider != ballCollider)
            {
                Physics.IgnoreCollision(ballCollider, shooterCollider, true);
            }
        }

        currentLookAtPoint = lockedPosition;
    }

    private void OnDestroy()
    {
        if (dotRoot != null) Destroy(dotRoot.gameObject);
        if (dotMaterial != null) Destroy(dotMaterial);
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
            ApplyInFlightVerticalControl();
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
            currentCurveAmount = 0f;

            if (powerControlMode == PowerControlMode.Oscillate)
            {
                currentForce = minForce;
                isChargingUpward = true;
            }
            else
            {
                // Manual mode keeps your last power so you can fine-tune between shots
                currentForce = Mathf.Clamp(currentForce, minForce, maxForce);
            }

            // Cursor lock causes a mouse-delta spike, so ignore the first frames
            mouseIgnoreFrames = 2;

            if (powerBarSlider != null)
            {
                powerBarSlider.gameObject.SetActive(true);
            }
            UpdatePowerUI();

            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        if (isCharging && Input.GetKey(KeyCode.Space))
        {
            float mouseX = Input.GetAxis("Mouse X") * mouseSensitivity;
            float mouseY = Input.GetAxis("Mouse Y");

            if (mouseIgnoreFrames > 0)
            {
                mouseIgnoreFrames--;
                mouseX = 0f;
                mouseY = 0f;
            }

            yaw += mouseX;

            if (Input.GetKey(KeyCode.W))
            {
                currentPitch += pitchAdjustSpeed * Time.deltaTime;
            }
            if (Input.GetKey(KeyCode.S))
            {
                currentPitch -= pitchAdjustSpeed * Time.deltaTime;
            }

            currentPitch = Mathf.Clamp(currentPitch, minPitchAngle, maxPitchAngle);

            if (JolenTutorialManager.Instance != null && JolenTutorialManager.Instance.CurrentStep == 1)
            {
                if (Mathf.Abs(mouseX) > 0.1f || Mathf.Abs(mouseY) > 0.1f || Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.S) || Mathf.Abs(Input.GetAxis("Horizontal")) > 0.1f)
                {
                    JolenTutorialManager.Instance.TryAdvanceStep(1);
                }
            }

            UpdatePower(mouseY);

            float curveInput = Input.GetAxis("Horizontal");
            currentCurveAmount = Mathf.MoveTowards(currentCurveAmount, curveInput * maxCurveOffset, curveAdjustSpeed * Time.deltaTime);

            // One velocity drives BOTH the slider and the preview, so they always agree
            currentCalculatedVelocity = CalculateLaunchVelocity(currentForce);

            UpdatePowerUI();
            UpdateAngleUI();
            DrawTrajectoryPreview();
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

    private void UpdatePower(float mouseY)
    {
        if (powerControlMode == PowerControlMode.ManualPull)
        {
            // Pull the mouse toward you (negative Y) to build power, push away to reduce
            currentForce -= mouseY * pullSensitivity;
            currentForce += Input.mouseScrollDelta.y * scrollPowerStep;
            currentForce = Mathf.Clamp(currentForce, minForce, maxForce);
        }
        else
        {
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
        }
    }

    private void UpdatePowerUI()
    {
        float effectiveForce = currentForce * GetWeightDampening();
        float t = Mathf.InverseLerp(0f, maxForce, effectiveForce);
        currentPowerColor = Color.Lerp(lowPowerColor, highPowerColor, t);

        if (powerBarSlider != null)
        {
            powerBarSlider.value = effectiveForce;
        }

        if (powerFillImage != null)
        {
            powerFillImage.color = currentPowerColor;
        }
    }

    private void ApplyInFlightVerticalControl()
    {
        if (!allowInFlightVerticalControl || ballRigidbody == null || ballRigidbody.isKinematic) return;

        bool pressingW = Input.GetKey(KeyCode.W);
        bool pressingS = Input.GetKey(KeyCode.S);

        if (pressingW)
        {
            ballRigidbody.AddForce(Vector3.up * verticalLiftForce, ForceMode.Acceleration);
        }
        if (pressingS)
        {
            ballRigidbody.AddForce(Vector3.down * verticalLiftForce, ForceMode.Acceleration);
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
        // Hindi binabago ang Y rotation ng jolen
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

            if (elapsedTime <= curveDuration)
            {
                float progress = elapsedTime / curveDuration;
                float curveMultiplier = Mathf.Sin(progress * Mathf.PI);
                Vector3 desiredSidewaysVelocity = initialSideDir * (shotCurveAmount * curveMultiplier * curveSpeedMultiplier);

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

    // Returns true when the ball is touching (or almost touching) a surface below it
    private bool IsGrounded(out float restY)
    {
        restY = ballRigidbody.transform.position.y;
        if (ballCollider == null) return true;

        Bounds b = ballCollider.bounds;
        float reach = b.extents.y + groundCheckTolerance;

        if (Physics.Raycast(b.center, Vector3.down, out RaycastHit hit, reach,
                            groundCheckLayers, QueryTriggerInteraction.Ignore))
        {
            // Shift the pivot so the bottom of the ball sits on the surface
            restY += hit.point.y - b.min.y;
            return true;
        }
        return false;
    }

    private void CheckIfBallStopped()
    {
        if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.S))
        {
            stopTimer = 0f;
            return;
        }

        // Never brake or freeze while the ball is still in the air
        if (!IsGrounded(out float restY))
        {
            stopTimer = 0f;
            return;
        }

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

                lockedPosition = ballRigidbody.transform.position;
                lockedPosition.y = restY; // sit exactly on the surface, no floating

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

    private float GetWeightDampening()
    {
        return Mathf.Pow(0.75f, currentPenaltyLevel);
    }

    private Vector3 CalculateLaunchVelocity(float force)
    {
        float effectiveForce = force * GetWeightDampening();

        Quaternion aimRotation = Quaternion.Euler(-currentPitch, yaw, 0f);
        return (aimRotation * Vector3.forward) * effectiveForce;
    }

    private void ShootBall(Vector3 velocity)
    {
        HideTrajectory();

        ballRigidbody.constraints = RigidbodyConstraints.None;
        ballRigidbody.useGravity = true;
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

    // ---------------------------------------------------------------
    //  TRAJECTORY PREVIEW
    //  Simulates the shot with the same gravity, drag and side-curve
    //  rules the real ball uses, so the dots show where it will go.
    // ---------------------------------------------------------------
    private void SimulatePreview(Vector3 startPos, Vector3 startVelocity, float curve)
    {
        previewPoints.Clear();

        float dt = Time.fixedDeltaTime;
        int totalSteps = Mathf.Max(1, maxDots * Mathf.Max(1, simulationStepsPerDot));
        float drag = (ballRigidbody != null) ? ballRigidbody.drag : defaultDrag;
        float ballRadius = (ballCollider != null) ? ballCollider.bounds.extents.y : 0.25f;
        int mask = (collisionLayers.value != 0) ? collisionLayers.value : ~0;

        bool applyCurve = Mathf.Abs(curve) > 0.01f;
        Vector3 sideDir = Vector3.Cross(Vector3.up, startVelocity.normalized);

        Vector3 pos = startPos + Vector3.up * previewHeightOffset;
        Vector3 vel = startVelocity;
        if (!showPitchOnTrajectory) vel.y = 0f;

        previewPoints.Add(pos);

        for (int i = 1; i <= totalSteps; i++)
        {
            float t = i * dt;

            if (showPitchOnTrajectory)
            {
                vel += Physics.gravity * dt;
            }
            vel *= Mathf.Clamp01(1f - drag * dt);

            if (applyCurve && t <= curveDuration)
            {
                float envelope = Mathf.Sin((t / curveDuration) * Mathf.PI);
                vel = vel - Vector3.Project(vel, sideDir) + sideDir * (curve * envelope * curveSpeedMultiplier);
            }

            Vector3 next = pos + vel * dt;
            Vector3 delta = next - pos;
            float dist = delta.magnitude;

            if (dist > 0.0001f &&
                Physics.Raycast(pos, delta / dist, out RaycastHit hit, dist + ballRadius, mask, QueryTriggerInteraction.Ignore))
            {
                // End the preview where the ball would touch the surface
                previewPoints.Add(hit.point + hit.normal * ballRadius);
                break;
            }

            previewPoints.Add(next);
            pos = next;
        }
    }

    private void DrawTrajectoryPreview()
    {
        SimulatePreview(lockedPosition, currentCalculatedVelocity, currentCurveAmount);

        if (showLine)
        {
            lineRenderer.startColor = currentPowerColor;
            lineRenderer.endColor = currentPowerColor;
            lineRenderer.positionCount = previewPoints.Count;
            for (int i = 0; i < previewPoints.Count; i++)
            {
                lineRenderer.SetPosition(i, previewPoints[i]);
            }
        }
        else
        {
            lineRenderer.positionCount = 0;
        }

        if (showDots)
        {
            UpdateDots();
        }
        else
        {
            HideDots();
        }
    }

    private void UpdateDots()
    {
        EnsureDotPool();

        if (dotMaterial != null)
        {
            dotMaterial.color = currentPowerColor;
        }

        int step = Mathf.Max(1, simulationStepsPerDot);
        int lastIndex = previewPoints.Count - 1;
        int used = 0;

        for (int i = step; i <= lastIndex && used < dotPool.Count; i += step)
        {
            PlaceDot(used, previewPoints[i]);
            used++;
        }

        // Always mark where the shot ends (e.g. where it hits the ground)
        if (lastIndex > 0 && lastIndex % step != 0 && used < dotPool.Count)
        {
            PlaceDot(used, previewPoints[lastIndex]);
            used++;
        }

        for (int i = used; i < dotPool.Count; i++)
        {
            if (dotPool[i].gameObject.activeSelf) dotPool[i].gameObject.SetActive(false);
        }
    }

    private void PlaceDot(int index, Vector3 position)
    {
        Transform dot = dotPool[index];
        if (!dot.gameObject.activeSelf) dot.gameObject.SetActive(true);

        float k = (dotPool.Count > 1) ? (float)index / (dotPool.Count - 1) : 0f;
        float size = Mathf.Lerp(dotSize, dotSize * endDotScale, k);

        dot.position = position;
        dot.localScale = Vector3.one * size;
    }

    private void EnsureDotPool()
    {
        if (dotRoot == null)
        {
            dotRoot = new GameObject("TrajectoryDots").transform;
        }

        while (dotPool.Count < maxDots)
        {
            GameObject dot = (dotPrefab != null)
                ? Instantiate(dotPrefab)
                : GameObject.CreatePrimitive(PrimitiveType.Sphere);

            dot.name = "TrajectoryDot";
            dot.transform.SetParent(dotRoot, false);

            Collider col = dot.GetComponent<Collider>();
            if (col != null) Destroy(col);

            Renderer r = dot.GetComponent<Renderer>();
            if (r != null)
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;

                if (dotMaterial == null) dotMaterial = new Material(r.sharedMaterial);
                r.sharedMaterial = dotMaterial;
            }

            dot.SetActive(false);
            dotPool.Add(dot.transform);
        }
    }

    private void HideDots()
    {
        for (int i = 0; i < dotPool.Count; i++)
        {
            if (dotPool[i] != null && dotPool[i].gameObject.activeSelf)
            {
                dotPool[i].gameObject.SetActive(false);
            }
        }
    }

    private void HideTrajectory()
    {
        if (lineRenderer != null) lineRenderer.positionCount = 0;
        HideDots();
    }

    private void UpdateAngleUI()
    {
        float powerPercent = Mathf.InverseLerp(0f, maxForce, currentForce * GetWeightDampening()) * 100f;
        string textValue = $"Angle: {currentPitch:F1}° | Power: {powerPercent:F0}% | Curve: {currentCurveAmount:F1}";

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

    public void ResetToOrigin(Vector3 resetPosition = default)
    {
        Vector3 targetPos = (resetPosition == default) ? originalStartPosition : resetPosition;

        transform.position = targetPos;
        lockedPosition = targetPos;

        if (ballRigidbody != null)
        {
            bool wasKinematic = ballRigidbody.isKinematic;

            // Velocities can only be set on a non-kinematic body
            if (!wasKinematic)
            {
                ballRigidbody.velocity = Vector3.zero;
                ballRigidbody.angularVelocity = Vector3.zero;
            }

            ballRigidbody.isKinematic = true;
            ballRigidbody.useGravity = true;
            ballRigidbody.position = targetPos;
            ballRigidbody.transform.position = targetPos;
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
        currentPitch = Mathf.Clamp(defaultPitchAngle, minPitchAngle, maxPitchAngle);
        isShot = false;
        isCharging = false;
        isShotFinishedCurving = false;

        HideTrajectory();

        if (powerBarSlider != null) powerBarSlider.gameObject.SetActive(false);
    }
}