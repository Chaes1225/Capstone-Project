using UnityEngine;
using UnityEngine.EventSystems;

[RequireComponent(typeof(Animator))]
public class AutoFlickHand : MonoBehaviour
{
    [Header("Animator Settings")]
    public Animator animator;
    public string flickTriggerName = "Flick";
    public string flickStateName = "Armature|ArmatureAction";
    public string idleStateName = "New State";

    [Header("Target Detection (Leave Empty for Auto-Detect)")]
    public Rigidbody manualTargetMarble;
    public float stationarySpeedThreshold = 0.2f;
    public float launchSpeedThreshold = 0.45f;

    [Header("Hand Position & Facing Direction")]
    [Tooltip("X = left/right, Y = height above ground, Z = behind (-) or in front (+) of marble.")]
    public Vector3 localOffset = new Vector3(0f, 0.02f, -0.22f);

    [Tooltip("Blender hand models point +X by default; Y = -90 aligns fingers forward.")]
    public Vector3 modelRotationOffset = new Vector3(0f, -90f, 0f);

    [Tooltip("How far backward the hand pulls while holding Space or dragging the mouse.")]
    public float chargePullbackDistance = 0.04f;

    [Header("Release Animation Timing")]
    [Tooltip("Maximum time (seconds) to keep the hand visible after release while the flick plays.")]
    public float maxFlickDisplayDuration = 2.0f;

    private Renderer[] _handRenderers;
    private Rigidbody _activeMarble;
    private bool _wasMarbleStationary;
    private float _currentYaw;
    private bool _isCharging;
    private float _chargeAmount;

    private bool _isPlayingFlick;
    private float _flickElapsed;
    private Vector3 _launchMarblePos;
    private float _launchYaw;

    private bool _hasValidTrigger;
    private int _flickStateHash;

    private void Awake()
    {
        if (animator == null)
        {
            animator = GetComponent<Animator>();
        }

        if (animator != null)
        {
            animator.applyRootMotion = false;
        }

        _handRenderers = GetComponentsInChildren<Renderer>(true);
        _hasValidTrigger = HasAnimatorParameter(flickTriggerName);
        _flickStateHash = Animator.StringToHash(flickStateName);
    }

    private void Update()
    {
        // 1. If the flick animation is currently playing, keep the hand visible until the clip finishes
        if (_isPlayingFlick)
        {
            _flickElapsed += Time.deltaTime;
            SetHandVisible(true);

            bool finishedClip = false;
            if (animator != null && animator.runtimeAnimatorController != null && _flickElapsed > 0.2f)
            {
                AnimatorStateInfo stateInfo = animator.GetCurrentAnimatorStateInfo(0);
                if (!animator.IsInTransition(0) && stateInfo.IsName(idleStateName))
                {
                    finishedClip = true;
                }
            }

            if (finishedClip || _flickElapsed >= maxFlickDisplayDuration)
            {
                _isPlayingFlick = false;
                _flickElapsed = 0f;
                _activeMarble = null;
                _wasMarbleStationary = false;
                SetHandVisible(false);
            }
            return;
        }

        // 2. Detect if our tracked marble just launched (velocity jumped above threshold)
        if (_activeMarble != null && _wasMarbleStationary && _activeMarble.velocity.magnitude > launchSpeedThreshold)
        {
            _isCharging = false;
            _chargeAmount = 0f;
            _wasMarbleStationary = false;
            TriggerFlickAnimation();
            return;
        }

        // 3. Check release input BEFORE clearing _activeMarble so Space/Mouse release is never missed
        if (_activeMarble != null)
        {
            HandleChargeAndReleaseInput();
            if (_isPlayingFlick)
            {
                return;
            }
        }

        // 4. Wait until all marbles stop moving before acquiring the next player's marble
        if (AreAnyMarblesMoving())
        {
            _activeMarble = null;
            _wasMarbleStationary = false;
            _isCharging = false;
            _chargeAmount = 0f;
            SetHandVisible(false);
            return;
        }

        // 5. Find the current turn's stationary marble and aim direction
        _activeMarble = FindActiveStationaryMarble();
        if (_activeMarble == null)
        {
            _wasMarbleStationary = false;
            _isCharging = false;
            _chargeAmount = 0f;
            SetHandVisible(false);
            return;
        }

        _wasMarbleStationary = true;
        SetHandVisible(true);
        _currentYaw = DetermineAimYaw(_activeMarble.position);
    }

    private void LateUpdate()
    {
        if (!AreRenderersVisible())
        {
            return;
        }

        if (_isPlayingFlick)
        {
            Quaternion launchRot = Quaternion.Euler(0f, _launchYaw, 0f);
            transform.position = _launchMarblePos + (launchRot * localOffset);
            transform.rotation = launchRot * Quaternion.Euler(modelRotationOffset);
            return;
        }

        if (_activeMarble == null)
        {
            return;
        }

        Quaternion yawRot = Quaternion.Euler(0f, _currentYaw, 0f);
        Vector3 dynamicOffset = localOffset + new Vector3(0f, 0f, -_chargeAmount * chargePullbackDistance);

        transform.position = _activeMarble.position + (yawRot * dynamicOffset);
        transform.rotation = yawRot * Quaternion.Euler(modelRotationOffset);
    }

    private void HandleChargeAndReleaseInput()
    {
        if (Input.GetMouseButtonDown(1))
        {
            _isCharging = false;
            _chargeAmount = 0f;
            return;
        }

        bool pointerOverUI = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();

        if (Input.GetKeyDown(KeyCode.Space) || (Input.GetMouseButtonDown(0) && !pointerOverUI))
        {
            _isCharging = true;
            _chargeAmount = 0f;
        }

        if (_isCharging && (Input.GetKey(KeyCode.Space) || Input.GetMouseButton(0)))
        {
            _chargeAmount = Mathf.MoveTowards(_chargeAmount, 1f, Time.deltaTime * 1.2f);
        }

        if (_isCharging && (Input.GetKeyUp(KeyCode.Space) || Input.GetMouseButtonUp(0)))
        {
            _isCharging = false;
            _chargeAmount = 0f;
            TriggerFlickAnimation();
        }
    }

    public void TriggerFlickAnimation()
    {
        if (_activeMarble != null)
        {
            _launchMarblePos = _activeMarble.position;
            _launchYaw = _currentYaw;
        }
        else
        {
            _launchMarblePos = transform.position;
            _launchYaw = transform.eulerAngles.y;
        }

        _isPlayingFlick = true;
        _flickElapsed = 0f;
        SetHandVisible(true);

        if (animator != null && animator.runtimeAnimatorController != null)
        {
            if (_hasValidTrigger)
            {
                animator.ResetTrigger(flickTriggerName);
                animator.SetTrigger(flickTriggerName);
            }

            if (animator.HasState(0, _flickStateHash))
            {
                animator.CrossFadeInFixedTime(_flickStateHash, 0.05f, 0, 0f);
            }
        }
    }

    private bool AreAnyMarblesMoving()
    {
        Rigidbody[] allBodies = FindObjectsOfType<Rigidbody>();
        for (int i = 0; i < allBodies.Length; i++)
        {
            Rigidbody rb = allBodies[i];
            if (rb == null || rb.isKinematic || rb.GetComponent<SphereCollider>() == null)
            {
                continue;
            }

            if (rb.velocity.magnitude > stationarySpeedThreshold)
            {
                return true;
            }
        }
        return false;
    }

    private Rigidbody FindActiveStationaryMarble()
    {
        if (manualTargetMarble != null)
        {
            return manualTargetMarble.velocity.magnitude <= stationarySpeedThreshold ? manualTargetMarble : null;
        }

        Rigidbody[] allBodies = FindObjectsOfType<Rigidbody>();
        Camera cam = Camera.main;

        // First check if a trajectory LineRenderer starts right at one of the marbles
        LineRenderer[] lines = FindObjectsOfType<LineRenderer>();
        for (int i = 0; i < allBodies.Length; i++)
        {
            Rigidbody rb = allBodies[i];
            if (rb == null || rb.isKinematic || rb.GetComponent<SphereCollider>() == null)
            {
                continue;
            }

            for (int j = 0; j < lines.Length; j++)
            {
                LineRenderer lr = lines[j];
                if (lr == null || !lr.enabled || !lr.gameObject.activeInHierarchy || lr.positionCount < 2)
                {
                    continue;
                }

                Vector3 p0 = lr.useWorldSpace ? lr.GetPosition(0) : lr.transform.TransformPoint(lr.GetPosition(0));
                if (Vector2.Distance(new Vector2(p0.x, p0.z), new Vector2(rb.position.x, rb.position.z)) <= 0.45f)
                {
                    return rb;
                }
            }
        }

        // Otherwise pick the stationary marble closest to the camera's forward aim view
        Rigidbody bestMarble = null;
        float bestScore = float.MaxValue;

        for (int i = 0; i < allBodies.Length; i++)
        {
            Rigidbody rb = allBodies[i];
            if (rb == null || rb.isKinematic || rb.GetComponent<SphereCollider>() == null)
            {
                continue;
            }

            if (cam != null)
            {
                Vector3 toMarble = rb.position - cam.transform.position;
                float forwardDot = Vector3.Dot(cam.transform.forward, toMarble.normalized);
                if (forwardDot > 0.5f)
                {
                    float dist = toMarble.sqrMagnitude;
                    if (dist < bestScore)
                    {
                        bestScore = dist;
                        bestMarble = rb;
                    }
                }
            }
        }

        return bestMarble;
    }

    private float DetermineAimYaw(Vector3 marblePos)
    {
        // 1. Check for a trajectory LineRenderer starting right at the active marble
        LineRenderer[] lines = FindObjectsOfType<LineRenderer>();
        for (int i = 0; i < lines.Length; i++)
        {
            LineRenderer lr = lines[i];
            if (lr == null || !lr.enabled || !lr.gameObject.activeInHierarchy || lr.positionCount < 2)
            {
                continue;
            }

            Vector3 p0 = lr.useWorldSpace ? lr.GetPosition(0) : lr.transform.TransformPoint(lr.GetPosition(0));
            Vector3 p1 = lr.useWorldSpace ? lr.GetPosition(1) : lr.transform.TransformPoint(lr.GetPosition(1));

            if (Vector2.Distance(new Vector2(p0.x, p0.z), new Vector2(marblePos.x, marblePos.z)) <= 0.45f)
            {
                Vector3 dir = p1 - p0;
                dir.y = 0f;
                if (dir.sqrMagnitude > 0.0001f)
                {
                    return Quaternion.LookRotation(dir.normalized, Vector3.up).eulerAngles.y;
                }
            }
        }

        // 2. Check for the green 3D aim arrow spawned right next to the marble (< 0.8m)
        Transform[] allTransforms = FindObjectsOfType<Transform>();
        for (int i = 0; i < allTransforms.Length; i++)
        {
            Transform t = allTransforms[i];
            if (t == null || t == transform || t.IsChildOf(transform) || !t.gameObject.activeInHierarchy)
            {
                continue;
            }

            string lowerName = t.name.ToLowerInvariant();
            if ((lowerName.Contains("arrow") || lowerName.Contains("aim") || lowerName.Contains("indicator")) &&
                Vector3.Distance(t.position, marblePos) < 0.8f)
            {
                Vector3 fwd = t.forward;
                fwd.y = 0f;
                if (fwd.sqrMagnitude > 0.0001f)
                {
                    return Quaternion.LookRotation(fwd.normalized, Vector3.up).eulerAngles.y;
                }
            }
        }

        // 3. Fallback to Camera horizontal forward (aligned with shot direction)
        if (Camera.main != null)
        {
            Vector3 camForward = Camera.main.transform.forward;
            camForward.y = 0f;
            if (camForward.sqrMagnitude > 0.0001f)
            {
                return Quaternion.LookRotation(camForward.normalized, Vector3.up).eulerAngles.y;
            }
        }

        return transform.eulerAngles.y;
    }

    private void SetHandVisible(bool visible)
    {
        if (_handRenderers == null)
        {
            return;
        }

        for (int i = 0; i < _handRenderers.Length; i++)
        {
            if (_handRenderers[i] != null && _handRenderers[i].enabled != visible)
            {
                _handRenderers[i].enabled = visible;
            }
        }
    }

    private bool AreRenderersVisible()
    {
        if (_handRenderers == null || _handRenderers.Length == 0)
        {
            return false;
        }

        for (int i = 0; i < _handRenderers.Length; i++)
        {
            if (_handRenderers[i] != null && _handRenderers[i].enabled)
            {
                return true;
            }
        }
        return false;
    }

    private bool HasAnimatorParameter(string paramName)
    {
        if (animator == null || animator.runtimeAnimatorController == null || string.IsNullOrEmpty(paramName))
        {
            return false;
        }

        foreach (AnimatorControllerParameter param in animator.parameters)
        {
            if (param.name == paramName && param.type == AnimatorControllerParameterType.Trigger)
            {
                return true;
            }
        }
        return false;
    }
}