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
    [SerializeField] private TextMeshProUGUI weightStatusText; // Magpapakita ng: "Weight: 1x", "Weight: 2x", "Weight: 4x"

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

    [Header("Force & Charge Settings")]
    [SerializeField] private float minForce = 5f;
    [SerializeField] private float maxForce = 25f;
    [SerializeField] private float chargeSpeed = 15f;

    [Header("Turn / Fast Stop Detection")]
    [SerializeField] private float stopVelocityThreshold = 0.35f;
    [SerializeField] private float stopDuration = 0.2f;
    [SerializeField] private float brakingDamping = 2.5f;

    [Header("Progressive Weight Penalty Settings")]
    [SerializeField] private float baseMass = 1.0f;
    [SerializeField] private int maxPenaltyLevel = 4; // Hanggang 16x mass lang para hindi maging imposible
    [SerializeField] private Color normalColor = Color.green;
    [SerializeField] private Color maxHeavyColor = new Color(0.1f, 0.1f, 0.1f); // Nangingitim kapag sobrang bigat

    [Header("Post-Shot Focus Delay")]
    [SerializeField] private float delayBeforeFocusTarget = 0.8f;

    [Header("Trajectory Settings")]
    [SerializeField] private int trajectoryPoints = 35;
    [SerializeField] private float timeStep = 0.05f;
    [SerializeField] private LayerMask collisionLayers;

   /* [Header("Target Auto-Alignment")]
    [SerializeField] private string targetTag = "Target";*/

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

    // Stackable Penalty Variables
    private int currentPenaltyLevel = 0; // 0 = 1x, 1 = 2x, 2 = 4x, 3 = 8x, etc.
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

        if (Input.GetKeyDown(KeyCode.Space))
        {
            isInitialOverview = false;
            isCharging = true;
            currentForce = minForce;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;

            shouldFocusTarget = true;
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
            targetDir.y = 0f; // Tiyaking horizontal plane lang ang titingnan (walang Y-tilt)

            if (targetDir.sqrMagnitude > 0.01f)
            {
                // Baguhin ang rotation nang pantay sa Y-axis lamang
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

                // KUNG HUMINTO NANG HINDI NATATAMAAN ANG TAMANG TARGET: LALONG PABIGATIN!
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
        // Habang tumataas ang penalty level, mas bumabagal ang bugso ng velocity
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

        // Reset flag sa bawat bagong bitaw ng tira
        hitCorrectTargetThisTurn = false;
    }

    // TATAWAGIN KAPAG NAGMINTIS O MALING KULAY (Patong-patong ang bigat)
    public void IncreaseWeightPenalty()
    {
        if (currentPenaltyLevel < maxPenaltyLevel)
        {
            currentPenaltyLevel++;
        }

        // Formula ng mass: Base Mass * 2^(level) -> (1kg, 2kg, 4kg, 8kg, 16kg)
        float multiplier = Mathf.Pow(2f, currentPenaltyLevel);
        ballRigidbody.mass = baseMass * multiplier;

        UpdateWeightDisplay();
        Debug.Log($"<color=red>Lalong bumigat ang jolen! Antas: {currentPenaltyLevel} ({multiplier}x Mass)</color>");
    }

    // TATAWAGIN LAMANG KAPAG NATAMAAN ANG TAMANG TARGET (I-reset sa 1x)
    public void OnTargetHitSuccess()
    {
        hitCorrectTargetThisTurn = true;
        currentPenaltyLevel = 0; // Balik sa normal!
        ballRigidbody.mass = baseMass;

        UpdateWeightDisplay();
        Debug.Log("<color=green>Natamaan ang tamang target! Bumalik sa normal ang bigat.</color>");
    }

    private void UpdateWeightDisplay()
    {
        float multiplier = Mathf.Pow(2f, currentPenaltyLevel);

        // Biswal: Habang lumalaki ang penalty, lalong umiitim ang kulay ng jolen
        if (ballRenderer != null)
        {
            float t = (float)currentPenaltyLevel / maxPenaltyLevel;
            ballRenderer.material.color = Color.Lerp(normalColor, maxHeavyColor, t);
        }

        // Text Indicator sa UI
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

    public void TriggerRoundOverview()
    {
        isInitialOverview = true;
        initialOverviewTimer = 0f;
    }


    // TATAWAGIN NG TARGET SPAWNER KAPAG NAGPAPALIT NG LEVEL
    public void ResetToOrigin(Vector3 resetPosition)
    {
        // 1. I-teleport sa eksaktong start position
        transform.position = resetPosition;

        // 2. I-reset ang Rigidbody Physics (Tanggalin ang anumang tira o ikot)
        if (ballRigidbody != null)
        {
            ballRigidbody.velocity = Vector3.zero;
            ballRigidbody.angularVelocity = Vector3.zero;
            ballRigidbody.isKinematic = true;
            ballRigidbody.constraints = RigidbodyConstraints.FreezeAll;
            ballRigidbody.mass = baseMass;
        }

        // 3. I-reset ang Shoot Variables
        currentPenaltyLevel = 0;
        currentForce = minForce;
        pitch = 15f;
        isShot = false;
        isCharging = false;

        UpdateWeightDisplay();
    }

    private void ResetBallStateAfterShot()
    {
        isShot = false;
        stopTimer = 0f;

        if (ballRigidbody != null)
        {
            // 1. I-hinto nang tuluyan ang lahat ng galaw at ikot
            ballRigidbody.velocity = Vector3.zero;
            ballRigidbody.angularVelocity = Vector3.zero;
            ballRigidbody.isKinematic = true;
        }

        // 2. Pantayin ang rotation (Alisin ang anumang tilt/tagilid mula sa unang tira)
        Vector3 currentEuler = transform.eulerAngles;
        transform.rotation = Quaternion.Euler(0f, currentEuler.y, 0f);

        // 3. I-align muli ang paningin sa kasunod na target
        FaceNearestTarget();
        UpdateAngleUI();
    }
}