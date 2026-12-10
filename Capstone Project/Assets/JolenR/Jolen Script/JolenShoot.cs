using System.Collections;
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
    [Tooltip("Optional. Shows the Q/E switch hint. If empty, the hint is added under the weight text")]
    [SerializeField] private TextMeshProUGUI jolenSwitchText;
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
    [SerializeField] private Color lowPowerColor = new Color(0.18f, 0.88f, 0.34f);
    [SerializeField] private Color highPowerColor = new Color(1.00f, 0.24f, 0.12f);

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
    [SerializeField] private float highFrictionRollDamping = 3.5f;
    [SerializeField] private float lowFrictionDrag = 0.01f;
    [SerializeField] private float lowFrictionAngularDrag = 0.01f;

    [Header("High Friction Stuck Detection")]
    [Tooltip("Speed below which a jolen on High Friction ground is considered stalling/stuck")]
    [SerializeField] private float highFrictionStuckSpeed = 0.45f;
    [Tooltip("Seconds spent below High Friction Stuck Speed before losing the jolen")]
    [SerializeField] private float highFrictionStuckDuration = 0.75f;

    [Header("Weight Classes & Penalty")]
    [Tooltip("Mass of a Normal jolen. Heavy jolens multiply this (see JolenWeightSettings)")]
    [SerializeField] private float baseMass = 1.0f;
    [SerializeField] private int maxPenaltyLevel = 4;
    [SerializeField] private Color normalColor = Color.green;
    [SerializeField] private Color maxHeavyColor = new Color(0.1f, 0.1f, 0.1f);

    [Header("Jolen Inventory (mouse wheel)")]
    [Tooltip("Stores the jolens you knock out. Auto-found in the scene if left empty")]
    [SerializeField] private JolenInventory inventory;
    [Tooltip("Scroll down = next jolen. Tick to reverse")]
    [SerializeField] private bool invertScroll = false;
    [SerializeField] private float scrollThreshold = 0.1f;
    [Tooltip("How many jolens you start a round with (a level can override this)")]
    [SerializeField] private int startingJolenCount = 2;
    [Tooltip("How many of the starting jolens are Heavy (the rest are Light). A level can override this")]
    [SerializeField] private int startingHeavyCount = 1;
    [Tooltip("When the ball stops on the ground, respawn at the start position if jolens remain")]
    [SerializeField] private bool returnToStartAfterShot = true;

    [Header("Wind")]
    [Tooltip("OFF = you must read the wind HUD and compensate yourself. ON = the preview shows the drift")]
    [SerializeField] private bool previewIncludesWind = false;
    [Tooltip("ON = wind only pushes your jolen while it is in the air. OFF = it also pushes it while rolling on the ground")]
    [SerializeField] private bool windOnlyInAir = false;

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
    private JolenBoundaryRespawn boundaryRespawn;
    private JolenPowerBarUI powerBarUI;
    private float currentForce;
    private float yaw = 0f;
    private float currentPitch;
    private bool isCharging = false;
    private bool isShot = false;
    private float stopTimer = 0f;
    private float highFrictionStuckTimer = 0f;
    private bool wasStuckInHighFriction = false;
    private float focusTargetTimer = 0f;
    private bool shouldFocusTarget = true;
    private float initialOverviewTimer = 0f;
    private bool isInitialOverview = true;
    private int mouseIgnoreFrames = 0;

    // Jolen identity
    private JolenWeightClass weightClass = JolenWeightClass.Normal;
    private Color baseColor = Color.green;
    private Vector3 ballBaseScale = Vector3.one;

    // Penalty / turn tracking
    private int currentPenaltyLevel = 0;
    private bool loseJolenOnMiss = true;
    private bool isResolvingShot = false;
    private Vector3 roundStartPosition;
    private float roundStartFloorY;
    private bool knockedOutThisTurn = false;
    private int turnId = 0;

    // Surface friction tracking
    private string currentSurfaceType = "Normal";
    private string triggerSurfaceType = "";
    private string collisionSurfaceType = "";
    private string raycastSurfaceType = "";

    private Vector3 lockedPosition;
    private Vector3 originalStartPosition;
    private Vector3 currentCalculatedVelocity;
    private TargetJolen currentTargetJolen;
    private Transform currentTarget;
    private Vector3 currentLookAtPoint;
    private bool hasPlayedShiftSound = false;

    // Trajectory preview helpers
    private readonly List<Vector3> previewPoints = new List<Vector3>();
    private readonly List<Transform> dotPool = new List<Transform>();
    private Transform dotRoot;
    private Material dotMaterial;
    private Color currentPowerColor = Color.green;

    public int JolensLeft => (inventory != null) ? inventory.Count : 0;

    public bool IsUsingKnockedOutJolen
    {
        get
        {
            return inventory != null && inventory.Equipped != null && !inventory.Equipped.isStarter;
        }
    }

    private void Awake()
    {
        lineRenderer = GetComponent<LineRenderer>();
        lineRenderer.useWorldSpace = true;
        lineRenderer.positionCount = 0;

        if (mainCamera == null) mainCamera = Camera.main;
        currentForce = minForce;
        currentPitch = Mathf.Clamp(defaultPitchAngle, minPitchAngle, maxPitchAngle);
        baseColor = normalColor;

        if (inventory == null) inventory = FindFirstObjectByType<JolenInventory>();
        if (inventory != null)
        {
            inventory.ResetInventory(startingJolenCount, startingHeavyCount, normalColor);
            if (inventory.Equipped != null) weightClass = inventory.Equipped.weight;
        }

        if (powerBarSlider != null)
        {
            powerBarUI = powerBarSlider.GetComponent<JolenPowerBarUI>();
            if (powerBarUI == null)
            {
                powerBarUI = powerBarSlider.gameObject.AddComponent<JolenPowerBarUI>();
            }

            powerBarUI.EnsureUpgradedVisuals();
            powerBarSlider.minValue = 0f;
            powerBarSlider.maxValue = maxForce;
            powerBarSlider.value = 0f;
            powerBarSlider.gameObject.SetActive(false);
        }

        if (ballRigidbody != null)
        {
            ballCollider = ballRigidbody.GetComponent<Collider>();
            ballRigidbody.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            ballRigidbody.interpolation = RigidbodyInterpolation.Interpolate;
            ballRigidbody.useGravity = true;

            ballBaseScale = ballRigidbody.transform.localScale;

            ballRigidbody.drag = defaultDrag;
            ballRigidbody.angularDrag = defaultAngularDrag;
            ballRigidbody.velocity = Vector3.zero;
            ballRigidbody.angularVelocity = Vector3.zero;
            ballRigidbody.isKinematic = true;
            ballRigidbody.constraints = RigidbodyConstraints.FreezeAll;
            lockedPosition = ballRigidbody.transform.position;

            originalStartPosition = lockedPosition;
            CaptureRoundStart();

            ApplyMass();

            if (ballRenderer == null) ballRenderer = ballRigidbody.GetComponent<MeshRenderer>();

            boundaryRespawn = ballRigidbody.GetComponent<JolenBoundaryRespawn>();
            if (boundaryRespawn == null) boundaryRespawn = GetComponent<JolenBoundaryRespawn>();

            UpdateWeightDisplay();
            UpdateFrictionDisplay();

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

    private bool cameraNeedsSnap = true;

    /// <summary>Where the Jolen was placed in the scene (the real start spot).</summary>
    public Vector3 SceneStartPosition => originalStartPosition;

    private void Start()
    {
        cameraNeedsSnap = true;
        FaceNearestTarget();
        UpdateAngleUI();
    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.Space))
        {
            Debug.Log("[JolenShoot DEBUG] SPACE pressed | ballRigidbody=" + (ballRigidbody != null) +
                      " | timeScale=" + Time.timeScale +
                      " | introActive=" + (JolenEnvironmentIntroManager.Instance != null && JolenEnvironmentIntroManager.Instance.IsIntroActive) +
                      " | isShot=" + isShot + " | isResolvingShot=" + isResolvingShot +
                      " | tutorialStep=" + (JolenTutorialManager.Instance != null ? JolenTutorialManager.Instance.CurrentStep.ToString() : "none") +
                      " | tutorialActive=" + (JolenTutorialManager.Instance != null && JolenTutorialManager.Instance.IsTutorialActive) +
                      " | enabled=" + enabled);
        }

        if (ballRigidbody == null) return;

        if (Time.timeScale <= 0f) return;

        if (JolenEnvironmentIntroManager.Instance != null && JolenEnvironmentIntroManager.Instance.IsIntroActive)
        {
            ballRigidbody.transform.position = lockedPosition;
            isInitialOverview = true;
            initialOverviewTimer = 0f;
            return;
        }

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
            UpdateGroundSurfaceFromRaycast();
            RefreshActiveSurfaceFriction();
            ApplyPreciseSideCurvePhysics();
            ApplyGroundedFrictionDamping();
            MonitorHighFrictionStuck();
            if (isShot)
            {
                CheckIfBallStopped();
            }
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

        if (!isCharging && !isResolvingShot)
        {
            HandleJolenSwitching();
        }

        if (Input.GetKeyDown(KeyCode.Space) && !isResolvingShot)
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
                currentForce = Mathf.Clamp(currentForce, minForce, maxForce);
            }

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

            float curveInput = Input.GetAxis("Horizontal");
            currentCurveAmount = Mathf.MoveTowards(currentCurveAmount, curveInput * maxCurveOffset, curveAdjustSpeed * Time.deltaTime);

            if (JolenTutorialManager.Instance != null)
            {
                if (JolenTutorialManager.Instance.CurrentStep == 1)
                {
                    if (Mathf.Abs(mouseX) > 0.1f || Mathf.Abs(mouseY) > 0.1f || Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.S))
                    {
                        JolenTutorialManager.Instance.TryAdvanceStep(1);
                    }
                }
                else if (JolenTutorialManager.Instance.CurrentStep == 2)
                {
                    if (Mathf.Abs(curveInput) > 0.1f)
                    {
                        JolenTutorialManager.Instance.TryAdvanceStep(2);
                    }
                }
            }

            UpdatePower(mouseY);

            currentCalculatedVelocity = CalculateLaunchVelocity(currentForce);

            UpdatePowerUI();
            UpdateAngleUI();
            DrawTrajectoryPreview();
        }

        if (isCharging && Input.GetKeyUp(KeyCode.Space))
        {
            if (JolenTutorialManager.Instance != null && JolenTutorialManager.Instance.CurrentStep == 3)
            {
                JolenTutorialManager.Instance.TryAdvanceStep(3);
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

    private void FixedUpdate()
    {
        if (!isShot || ballRigidbody == null || ballRigidbody.isKinematic) return;
        if (JolenWind.Instance == null || !JolenWind.Instance.IsActive) return;
        if (ballRigidbody.velocity.sqrMagnitude < 0.09f) return;
        if (windOnlyInAir && IsGrounded(out _)) return;

        ballRigidbody.AddForce(JolenWind.Instance.GetWindForce(), ForceMode.Force);
    }

    private void UpdatePower(float mouseY)
    {
        if (powerControlMode == PowerControlMode.ManualPull)
        {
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

        if (powerBarUI != null)
        {
            powerBarUI.UpdatePower(effectiveForce, maxForce);
        }
    }

    private void HandleJolenSwitching()
    {
        if (inventory == null || inventory.Count <= 1) return;

        float scroll = Input.mouseScrollDelta.y;
        if (Mathf.Abs(scroll) < scrollThreshold) return;

        int direction = (scroll < 0f) ? 1 : -1;
        if (invertScroll) direction = -direction;

        JolenItem item = inventory.Cycle(direction);
        if (item != null)
        {
            EquipItem(item);

            if (JolenTutorialManager.Instance != null && JolenTutorialManager.Instance.CurrentStep == 5)
            {
                JolenTutorialManager.Instance.TryAdvanceStep(5);
            }
        }
    }

    private void EquipItem(JolenItem item, bool notifyInventory = false)
    {
        float floorY = (ballCollider != null) ? ballCollider.bounds.min.y : lockedPosition.y;

        SetJolenIdentity(item.weight, item.color);
        PlaceBallAt(lockedPosition, floorY);

        if (notifyInventory && inventory != null)
        {
            inventory.NotifyCurrentSelection("Stuck in High Friction! Switched to:");
        }

        if (SoundManager.Instance != null) SoundManager.Instance.PlayShiftOverviewSound();
    }

    public void CollectJolen(int sourceIndex, JolenWeightClass weight, Color color)
    {
        if (inventory != null) inventory.Add(sourceIndex, weight, color);
        UpdateWeightDisplay();
    }

    private void SetJolenIdentity(JolenWeightClass newClass, Color newColor)
    {
        weightClass = newClass;
        baseColor = newColor;

        if (ballRigidbody != null)
        {
            ballRigidbody.transform.localScale = ballBaseScale * JolenWeightSettings.ScaleMultiplier(newClass);
        }

        ApplyMass();
        UpdateWeightDisplay();
    }

    private void PlaceBallAt(Vector3 center, float floorY)
    {
        Transform ballTransform = ballRigidbody.transform;
        ballTransform.position = center;
        Physics.SyncTransforms();

        if (ballCollider != null)
        {
            center.y += floorY - ballCollider.bounds.min.y;
        }

        lockedPosition = center;
        ballTransform.position = center;
        ballRigidbody.position = center;
        transform.position = center;

        if (boundaryRespawn != null) boundaryRespawn.SetNewSpawnOrigin(lockedPosition);
    }

    private void ApplyMass()
    {
        if (ballRigidbody == null) return;
        ballRigidbody.mass = baseMass * JolenWeightSettings.MassMultiplier(weightClass) * Mathf.Pow(2f, currentPenaltyLevel);
    }

    private void LateUpdate()
    {
        if (mainCamera == null || ballRigidbody == null) return;

        // Camera smoothing must never freeze: if the game was left paused (timeScale 0)
        // or the first frame is huge, use a safe step so the camera still arrives.
        float camDt = Time.deltaTime > 0f ? Time.deltaTime : Time.unscaledDeltaTime;
        camDt = Mathf.Min(camDt, 0.1f);

        // First frame of a round: jump straight to the shooter instead of sliding in from the
        // spot where the scene camera was saved (far from the map, so only orange fog is seen).
        if (cameraNeedsSnap)
        {
            cameraNeedsSnap = false;
            if (isInitialOverview)
            {
                mainCamera.transform.position = mapCenterPosition + new Vector3(0f, mapOverviewHeight, -mapOverviewDistance);
                currentLookAtPoint = mapCenterPosition;
            }
            else
            {
                Quaternion snapRot = Quaternion.Euler(0f, yaw, 0f);
                mainCamera.transform.position = lockedPosition - (snapRot * Vector3.forward * cameraDistance) + (Vector3.up * cameraHeight);
                currentLookAtPoint = lockedPosition + Vector3.up * 0.2f;
            }
            mainCamera.transform.LookAt(currentLookAtPoint);
        }

        bool isHoldingOverviewKey = Input.GetKey(mapOverviewKey);

        if (isHoldingOverviewKey)
        {
            if (!hasPlayedShiftSound)
            {
                if (SoundManager.Instance != null) SoundManager.Instance.PlayShiftOverviewSound();
                hasPlayedShiftSound = true;
            }

            if (JolenTutorialManager.Instance != null && JolenTutorialManager.Instance.CurrentStep == 4)
            {
                JolenTutorialManager.Instance.TryAdvanceStep(4);
            }
        }
        else
        {
            hasPlayedShiftSound = false;
        }

        if ((isInitialOverview || isHoldingOverviewKey) && !isCharging && !isShot)
        {
            Vector3 overviewCamPos = mapCenterPosition + new Vector3(0f, mapOverviewHeight, -mapOverviewDistance);
            mainCamera.transform.position = Vector3.Lerp(mainCamera.transform.position, overviewCamPos, 5f * camDt);

            mainCamera.fieldOfView = Mathf.Lerp(mainCamera.fieldOfView, overviewFOV, 5f * camDt);

            currentLookAtPoint = Vector3.Lerp(currentLookAtPoint, mapCenterPosition, 7f * camDt);
            mainCamera.transform.LookAt(currentLookAtPoint);
            return;
        }

        mainCamera.fieldOfView = Mathf.Lerp(mainCamera.fieldOfView, normalFOV, 6f * camDt);

        if (currentTargetJolen == null || currentTargetJolen.State != JolenState.InCircle)
        {
            currentTargetJolen = FindNearestJolenInCircle();
            currentTarget = (currentTargetJolen != null) ? currentTargetJolen.transform : null;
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
            mainCamera.transform.position = Vector3.Lerp(mainCamera.transform.position, targetCamPos, cameraSmoothSpeed * camDt);

            currentLookAtPoint = Vector3.Lerp(currentLookAtPoint, ballPos + Vector3.up * 0.2f, 12f * camDt);
            mainCamera.transform.LookAt(currentLookAtPoint);
            return;
        }

        Quaternion horizontalRot = Quaternion.Euler(0f, yaw, 0f);
        Vector3 desiredCamPos = lockedPosition - (horizontalRot * Vector3.forward * cameraDistance) + (Vector3.up * cameraHeight);
        mainCamera.transform.position = Vector3.Lerp(mainCamera.transform.position, desiredCamPos, cameraSmoothSpeed * camDt);

        if (isCharging)
        {
            Vector3 forwardAimPoint = lockedPosition + (horizontalRot * Vector3.forward * 10f) + (Vector3.up * 0.35f);
            currentLookAtPoint = Vector3.Lerp(currentLookAtPoint, forwardAimPoint, 10f * camDt);
            mainCamera.transform.LookAt(currentLookAtPoint);
        }
        else if (shouldFocusTarget && currentTarget != null)
        {
            Vector3 targetPoint = currentTarget.position + (Vector3.up * 0.35f);
            currentLookAtPoint = Vector3.Lerp(currentLookAtPoint, targetPoint, lookAtSmoothSpeed * camDt);
            mainCamera.transform.LookAt(currentLookAtPoint);
        }
        else
        {
            currentLookAtPoint = Vector3.Lerp(currentLookAtPoint, lockedPosition + Vector3.up * 0.2f, lookAtSmoothSpeed * camDt);
            mainCamera.transform.LookAt(currentLookAtPoint);
        }
    }

    // ---------------------------------------------------------------
    //  SURFACE FRICTION MECHANICS
    // ---------------------------------------------------------------
    private bool IsOnHighFrictionGround()
    {
        if (currentSurfaceType == "High Friction") return true;
        return JolenGroundFriction.Instance != null && JolenGroundFriction.Instance.IsHighFriction;
    }

    private void OnTriggerStay(Collider other)
    {
        if (other.CompareTag("HighFriction")) triggerSurfaceType = "High Friction";
        else if (other.CompareTag("LowFriction")) triggerSurfaceType = "Low Friction";
        RefreshActiveSurfaceFriction();
    }

    private void OnTriggerExit(Collider other)
    {
        if (other.CompareTag("HighFriction") || other.CompareTag("LowFriction"))
        {
            triggerSurfaceType = "";
            RefreshActiveSurfaceFriction();
        }
    }

    private void OnCollisionStay(Collision collision)
    {
        if (collision.gameObject.CompareTag("HighFriction")) collisionSurfaceType = "High Friction";
        else if (collision.gameObject.CompareTag("LowFriction")) collisionSurfaceType = "Low Friction";
        RefreshActiveSurfaceFriction();
    }

    private void OnCollisionExit(Collision collision)
    {
        if (collision.gameObject.CompareTag("HighFriction") || collision.gameObject.CompareTag("LowFriction"))
        {
            collisionSurfaceType = "";
            RefreshActiveSurfaceFriction();
        }
    }

    private void UpdateGroundSurfaceFromRaycast()
    {
        if (ballCollider == null) return;

        Bounds b = ballCollider.bounds;
        float reach = b.extents.y + groundCheckTolerance;

        if (Physics.Raycast(b.center, Vector3.down, out RaycastHit hit, reach,
                            groundCheckLayers, QueryTriggerInteraction.Collide))
        {
            if (hit.collider.CompareTag("HighFriction"))
            {
                raycastSurfaceType = "High Friction";
                return;
            }
            if (hit.collider.CompareTag("LowFriction"))
            {
                raycastSurfaceType = "Low Friction";
                return;
            }
        }

        raycastSurfaceType = "";
    }

    private void RefreshActiveSurfaceFriction()
    {
        string detected = "Normal";
        if (!string.IsNullOrEmpty(triggerSurfaceType))
            detected = triggerSurfaceType;
        else if (!string.IsNullOrEmpty(collisionSurfaceType))
            detected = collisionSurfaceType;
        else if (!string.IsNullOrEmpty(raycastSurfaceType))
            detected = raycastSurfaceType;

        if (detected != currentSurfaceType)
        {
            currentSurfaceType = detected;
            UpdateFrictionDisplay();
        }

        if (ballRigidbody != null && !ballRigidbody.isKinematic)
        {
            if (currentSurfaceType == "High Friction")
            {
                ballRigidbody.drag = highFrictionDrag;
                ballRigidbody.angularDrag = highFrictionAngularDrag;
            }
            else if (currentSurfaceType == "Low Friction")
            {
                ballRigidbody.drag = lowFrictionDrag;
                ballRigidbody.angularDrag = lowFrictionAngularDrag;
            }
            else
            {
                ballRigidbody.drag = defaultDrag;
                ballRigidbody.angularDrag = defaultAngularDrag;
            }
        }
    }

    private void ApplyGroundedFrictionDamping()
    {
        if (ballRigidbody == null || ballRigidbody.isKinematic) return;
        if (!IsOnHighFrictionGround()) return;
        if (!IsGrounded(out _)) return;

        Vector3 horizontalVel = new Vector3(ballRigidbody.velocity.x, 0f, ballRigidbody.velocity.z);
        Vector3 dampedHorizontal = Vector3.Lerp(horizontalVel, Vector3.zero, highFrictionRollDamping * Time.deltaTime);
        ballRigidbody.velocity = new Vector3(dampedHorizontal.x, ballRigidbody.velocity.y, dampedHorizontal.z);
        ballRigidbody.angularVelocity = Vector3.Lerp(ballRigidbody.angularVelocity, Vector3.zero, highFrictionRollDamping * Time.deltaTime);
    }

    private void MonitorHighFrictionStuck()
    {
        if (!isShot || ballRigidbody == null || ballRigidbody.isKinematic)
        {
            highFrictionStuckTimer = 0f;
            return;
        }

        if (!IsOnHighFrictionGround() || !IsGrounded(out float restY))
        {
            highFrictionStuckTimer = 0f;
            return;
        }

        if (ballRigidbody.velocity.magnitude <= highFrictionStuckSpeed)
        {
            highFrictionStuckTimer += Time.deltaTime;
            if (highFrictionStuckTimer >= highFrictionStuckDuration)
            {
                wasStuckInHighFriction = !knockedOutThisTurn;
                FinalizeStoppedBall(restY);
            }
        }
        else
        {
            highFrictionStuckTimer = 0f;
        }
    }

    private void ResetSurfaceFriction()
    {
        currentSurfaceType = "Normal";
        triggerSurfaceType = "";
        collisionSurfaceType = "";
        raycastSurfaceType = "";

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

        JolenFrictionMode mode = JolenFrictionMode.Normal;
        if (currentSurfaceType == "High Friction") mode = JolenFrictionMode.HighFriction;
        else if (currentSurfaceType == "Low Friction") mode = JolenFrictionMode.LowFriction;

        string hex = (JolenGroundFriction.Instance != null)
            ? JolenGroundFriction.Instance.GetHexForMode(mode, false)
            : "FFFFFF";

        frictionStatusText.text = $"<color=#{hex}>Surface: {currentSurfaceType}</color>";
    }

    public void FaceNearestTarget()
    {
        // Preserves current jolen orientation
    }

    private TargetJolen FindNearestJolenInCircle()
    {
        TargetJolen[] targets = Object.FindObjectsByType<TargetJolen>(FindObjectsSortMode.None);

        TargetJolen closest = null;
        float shortestDist = float.MaxValue;
        Vector3 origin = ballRigidbody != null ? ballRigidbody.transform.position : transform.position;

        foreach (TargetJolen t in targets)
        {
            if (t == null || !t.gameObject.activeInHierarchy || t.State != JolenState.InCircle) continue;

            float dist = Vector3.Distance(origin, t.transform.position);
            if (dist < shortestDist)
            {
                shortestDist = dist;
                closest = t;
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

    private bool IsGrounded(out float restY)
    {
        restY = ballRigidbody.transform.position.y;
        if (ballCollider == null) return true;

        Bounds b = ballCollider.bounds;
        float reach = b.extents.y + groundCheckTolerance;

        if (Physics.Raycast(b.center, Vector3.down, out RaycastHit hit, reach,
                            groundCheckLayers, QueryTriggerInteraction.Ignore))
        {
            restY += hit.point.y - b.min.y;
            return true;
        }
        return false;
    }

    private void CheckIfBallStopped()
    {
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
                if (!knockedOutThisTurn && IsOnHighFrictionGround())
                {
                    wasStuckInHighFriction = true;
                }
                FinalizeStoppedBall(restY);
            }
        }
        else
        {
            stopTimer = 0f;
        }
    }

    private void FinalizeStoppedBall(float restY)
    {
        if (SoundManager.Instance != null) SoundManager.Instance.StopRollingSound();

        lockedPosition = ballRigidbody.transform.position;
        lockedPosition.y = restY;

        ballRigidbody.velocity = Vector3.zero;
        ballRigidbody.angularVelocity = Vector3.zero;

        ballRigidbody.isKinematic = true;
        ballRigidbody.constraints = RigidbodyConstraints.FreezeAll;

        isShot = false;
        stopTimer = 0f;
        highFrictionStuckTimer = 0f;

        isResolvingShot = true;
        StartCoroutine(ResolveShotRoutine(turnId));

        shouldFocusTarget = false;
        focusTargetTimer = 0f;
    }

    private IEnumerator ResolveShotRoutine(int expectedTurn)
    {
        float waited = 0f;
        while (waited < 4f && TargetJolen.AnyMoving())
        {
            waited += 0.1f;
            yield return new WaitForSeconds(0.1f);
        }

        if (expectedTurn != turnId) yield break;

        if (JolenGameManager.Instance != null && JolenGameManager.Instance.IsRoundEnding)
        {
            isResolvingShot = false;
            yield break;
        }

        bool stuckInHighFriction = !knockedOutThisTurn && (wasStuckInHighFriction || IsOnHighFrictionGround());
        wasStuckInHighFriction = false;

        if (!knockedOutThisTurn && (loseJolenOnMiss || stuckInHighFriction))
        {
            LoseCurrentJolen(stuckInHighFriction);

            if (inventory == null || inventory.IsEmpty)
            {
                isResolvingShot = false;
                yield break;
            }
        }

        if (returnToStartAfterShot)
        {
            ReturnToStartPoint();
        }

        isResolvingShot = false;
    }

    private void LoseCurrentJolen(bool notifyStuckSwitch = false)
    {
        if (inventory == null) return;

        JolenItem next = inventory.RemoveEquipped();

        if (next != null)
        {
            EquipItem(next, notifyStuckSwitch);
        }
        else if (JolenGameManager.Instance != null)
        {
            JolenGameManager.Instance.OnOutOfJolens();
        }

        UpdateWeightDisplay();
    }

    private void ReturnToStartPoint()
    {
        ResetSurfaceFriction();
        PlaceBallAt(roundStartPosition, roundStartFloorY);
        shouldFocusTarget = true;
        FaceNearestTarget();
    }

    private void CaptureRoundStart()
    {
        Physics.SyncTransforms();
        roundStartPosition = lockedPosition;
        roundStartFloorY = (ballCollider != null) ? ballCollider.bounds.min.y : lockedPosition.y;
    }

    private float GetWeightDampening()
    {
        return JolenWeightSettings.LaunchMultiplier(weightClass) * Mathf.Pow(0.75f, currentPenaltyLevel);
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

        if (boundaryRespawn != null) boundaryRespawn.SetNewSpawnOrigin(roundStartPosition);

        ballRigidbody.constraints = RigidbodyConstraints.None;
        ballRigidbody.useGravity = true;
        ballRigidbody.isKinematic = false;
        ballRigidbody.transform.position = lockedPosition;
        ballRigidbody.velocity = velocity;

        UpdateGroundSurfaceFromRaycast();
        RefreshActiveSurfaceFriction();

        initialSideDir = Vector3.Cross(Vector3.up, velocity.normalized);
        shotCurveAmount = currentCurveAmount;
        shotStartTime = Time.time;
        isShotFinishedCurving = false;

        Vector3 rollAxis = Vector3.Cross(Vector3.up, velocity.normalized);
        ballRigidbody.angularVelocity = rollAxis * (velocity.magnitude / 0.5f);

        isShot = true;
        stopTimer = 0f;
        highFrictionStuckTimer = 0f;
        wasStuckInHighFriction = false;
        shouldFocusTarget = false;

        turnId++;
        knockedOutThisTurn = false;

        if (JolenGameManager.Instance != null) JolenGameManager.Instance.OnShotFired();
        if (SoundManager.Instance != null) SoundManager.Instance.StartRollingSound();
    }

    public void NotifyKnockOut()
    {
        knockedOutThisTurn = true;
        wasStuckInHighFriction = false;

        if (currentPenaltyLevel > 0)
        {
            ResetWeightPenaltyCompletely();
        }
        else
        {
            UpdateWeightDisplay();
        }
    }

    public void SetLoseJolenOnMiss(bool enabled)
    {
        loseJolenOnMiss = enabled;
    }

    public void SetStartingJolenCount(int count)
    {
        startingJolenCount = Mathf.Max(1, count);
    }

    public void SetStartingHeavyCount(int count)
    {
        startingHeavyCount = Mathf.Max(0, count);
    }

    public void IncreaseWeightPenalty()
    {
        if (currentPenaltyLevel < maxPenaltyLevel)
        {
            currentPenaltyLevel++;
        }

        ApplyMass();
        UpdateWeightDisplay();
    }

    public void ResetWeightPenaltyCompletely()
    {
        currentPenaltyLevel = 0;
        ApplyMass();
        UpdateWeightDisplay();
    }

    public void RefreshJolenInfo()
    {
        UpdateWeightDisplay();
    }

    private void UpdateWeightDisplay()
    {
        float massMultiplier = JolenWeightSettings.MassMultiplier(weightClass) * Mathf.Pow(2f, currentPenaltyLevel);

        if (ballRenderer != null)
        {
            float t = (maxPenaltyLevel > 0) ? (float)currentPenaltyLevel / maxPenaltyLevel : 0f;
            Color classColor = JolenWeightSettings.DisplayColor(baseColor, weightClass);
            ballRenderer.material.color = Color.Lerp(classColor, maxHeavyColor, t);
        }

        string classLabel = (weightClass == JolenWeightClass.Heavy)
            ? "<color=#FF8844>HEAVY</color>"
            : "<color=green>LIGHT</color>";

        string weightLine = $"Jolen: {classLabel} | Weight: {massMultiplier:0.#}x";
        if (currentPenaltyLevel > 0)
        {
            weightLine += " <color=red>(penalty)</color>";
        }

        if (inventory != null)
        {
            weightLine += $" | Jolens left: {inventory.Count}";
        }

        int stored = (inventory != null) ? inventory.StoredCount : 0;
        string switchLine = (stored > 0)
            ? $"Scroll: switch jolen ({stored} in inventory)"
            : "";

        if (weightStatusText != null)
        {
            if (jolenSwitchText == null && switchLine != "")
            {
                weightLine += "\n" + switchLine;
            }
            weightStatusText.text = weightLine;
        }

        if (jolenSwitchText != null)
        {
            jolenSwitchText.text = switchLine;
        }
    }

    // ---------------------------------------------------------------
    //  TRAJECTORY PREVIEW
    // ---------------------------------------------------------------
    private void SimulatePreview(Vector3 startPos, Vector3 startVelocity, float curve)
    {
        previewPoints.Clear();

        float dt = Time.fixedDeltaTime;
        int totalSteps = Mathf.Max(1, maxDots * Mathf.Max(1, simulationStepsPerDot));
        float drag = (ballRigidbody != null) ? ballRigidbody.drag : defaultDrag;
        float ballRadius = (ballCollider != null) ? ballCollider.bounds.extents.y : 0.25f;
        int mask = (collisionLayers.value != 0) ? collisionLayers.value : ~0;

        Vector3 windAccel = Vector3.zero;
        if (previewIncludesWind && JolenWind.Instance != null && JolenWind.Instance.IsActive)
        {
            float mass = (ballRigidbody != null) ? Mathf.Max(0.01f, ballRigidbody.mass) : 1f;
            windAccel = JolenWind.Instance.GetWindForce() / mass;
        }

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
            vel += windAccel * dt;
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
        string textValue = $"Angle: {currentPitch:F1}� | Power: {powerPercent:F0}% | Curve: {currentCurveAmount:F1}";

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

    // ---------------------------------------------------------------
    //  RESET / RESPAWN
    // ---------------------------------------------------------------
    private void ResetBallMotionAt(Vector3 targetPos)
    {
        transform.position = targetPos;
        lockedPosition = targetPos;

        if (ballRigidbody != null)
        {
            if (!ballRigidbody.isKinematic)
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
        }

        currentCurveAmount = 0f;
        shotCurveAmount = 0f;
        isShot = false;
        isCharging = false;
        isShotFinishedCurving = false;
        stopTimer = 0f;
        highFrictionStuckTimer = 0f;
        wasStuckInHighFriction = false;
        shouldFocusTarget = true;
        isResolvingShot = false;

        HideTrajectory();

        if (powerBarSlider != null) powerBarSlider.gameObject.SetActive(false);
        if (SoundManager.Instance != null) SoundManager.Instance.StopRollingSound();
    }

    public void ResetToOrigin(Vector3 resetPosition = default)
    {
        Vector3 targetPos = (resetPosition == default) ? originalStartPosition : resetPosition;

        turnId++;
        knockedOutThisTurn = false;
        currentPenaltyLevel = 0;

        if (inventory != null) inventory.ResetInventory(startingJolenCount, startingHeavyCount, normalColor);

        JolenItem firstJolen = (inventory != null) ? inventory.Equipped : null;
        SetJolenIdentity(firstJolen != null ? firstJolen.weight : JolenWeightClass.Normal, normalColor);
        ResetSurfaceFriction();
        ResetBallMotionAt(targetPos);

        if (boundaryRespawn != null) boundaryRespawn.SetNewSpawnOrigin(lockedPosition);

        currentForce = minForce;
        currentPitch = Mathf.Clamp(defaultPitchAngle, minPitchAngle, maxPitchAngle);
        cameraNeedsSnap = true;

        CaptureRoundStart();
        UpdateWeightDisplay();
    }

    public void ResetToFloorPoint(Vector3 floorPoint)
    {
        ResetToOrigin(floorPoint + Vector3.up * 0.5f);

        if (ballCollider == null || ballRigidbody == null) return;

        Physics.SyncTransforms();

        Vector3 pos = lockedPosition;
        pos.y += floorPoint.y - ballCollider.bounds.min.y;

        lockedPosition = pos;
        ballRigidbody.transform.position = pos;
        ballRigidbody.position = pos;
        transform.position = pos;

        if (boundaryRespawn != null) boundaryRespawn.SetNewSpawnOrigin(pos);

        CaptureRoundStart();
    }

    public void RespawnAfterOutOfBounds(Vector3 respawnPosition)
    {
        bool isMiss = loseJolenOnMiss && isShot && !knockedOutThisTurn;

        turnId++;
        ResetSurfaceFriction();
        ResetBallMotionAt(roundStartPosition);

        if (isMiss)
        {
            LoseCurrentJolen(false);
        }

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }
}