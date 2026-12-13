using UnityEngine;

[DisallowMultipleComponent]
public class FlickHandController : MonoBehaviour
{
    [Header("Animation")]
    [Tooltip("Animator on Hand Rig - AnimationV2 using HandController.")]
    public Animator animator;

    [Tooltip("Exact Trigger parameter name in HandController.")]
    public string flickTriggerName = "Flick";

    [Header("Positioning")]
    [Tooltip("Local offset relative to the active marble and aim yaw.")]
    public Vector3 localOffset = new Vector3(0.06f, 0.04f, -0.12f);

    [Tooltip("Extra Euler rotation applied on top of the aim yaw.")]
    public Vector3 extraLocalEulerAngles = Vector3.zero;

    [Tooltip("Smoothly follow the marble while aiming.")]
    public bool smoothFollow = true;

    [Tooltip("Follow interpolation speed when smoothFollow is enabled.")]
    public float followSpeed = 20f;

    [Header("Visibility & Auto-Hide")]
    [Tooltip("Child or mesh root to toggle visibility. Leave null to toggle this GameObject.")]
    public GameObject visualRoot;

    [Tooltip("Automatically hide the hand shortly after PlayFlick() is called.")]
    public bool autoHideAfterFlick = false;

    [Tooltip("Delay in seconds before auto-hiding after PlayFlick() (if autoHideAfterFlick is true).")]
    public float hideAfterDelay = 0.6f;

    private Transform _targetMarble;
    private float _aimYaw;
    private bool _hasTarget;
    private float _hideTimer = -1f;

    private void Awake()
    {
        if (animator == null)
        {
            animator = GetComponent<Animator>();
        }

        if (visualRoot == null)
        {
            visualRoot = gameObject;
        }
    }

    private void Update()
    {
        if (_hideTimer > 0f)
        {
            _hideTimer -= Time.deltaTime;
            if (_hideTimer <= 0f)
            {
                _hideTimer = -1f;
                SetVisible(false);
            }
        }
    }

    private void LateUpdate()
    {
        if (!_hasTarget || _targetMarble == null || !IsVisible())
        {
            return;
        }

        Quaternion yawRotation = Quaternion.Euler(0f, _aimYaw, 0f);
        Vector3 desiredPosition = _targetMarble.position + (yawRotation * localOffset);
        Quaternion desiredRotation = yawRotation * Quaternion.Euler(extraLocalEulerAngles);

        if (smoothFollow)
        {
            float t = 1f - Mathf.Exp(-followSpeed * Time.deltaTime);
            transform.position = Vector3.Lerp(transform.position, desiredPosition, t);
            transform.rotation = Quaternion.Slerp(transform.rotation, desiredRotation, t);
        }
        else
        {
            transform.SetPositionAndRotation(desiredPosition, desiredRotation);
        }
    }

    public bool IsVisible()
    {
        return visualRoot != null && visualRoot.activeSelf;
    }

    public void SetVisible(bool visible)
    {
        if (visualRoot != null && visualRoot.activeSelf != visible)
        {
            visualRoot.SetActive(visible);
        }
    }

    /// <summary>
    /// Call this while the player is taking/aiming a Flick so the hand shows and tracks the marble.
    /// </summary>
    public void ShowForFlick(Transform marble, float aimYawDegrees)
    {
        _targetMarble = marble;
        _aimYaw = aimYawDegrees;
        _hasTarget = marble != null;
        _hideTimer = -1f;

        SetVisible(true);

        if (_hasTarget && !smoothFollow)
        {
            Quaternion yawRotation = Quaternion.Euler(0f, _aimYaw, 0f);
            transform.SetPositionAndRotation(
                _targetMarble.position + (yawRotation * localOffset),
                yawRotation * Quaternion.Euler(extraLocalEulerAngles)
            );
        }
    }

    /// <summary>
    /// Call this when hiding the hand (e.g., throw mode, marbles moving, menu open, or turn ended).
    /// </summary>
    public void Hide()
    {
        _hasTarget = false;
        _hideTimer = -1f;
        SetVisible(false);
    }

    /// <summary>
    /// Call this when the player executes/releases the Flick shot to play the Flick animation.
    /// </summary>
    public void PlayFlick()
    {
        SetVisible(true);

        if (animator != null && !string.IsNullOrEmpty(flickTriggerName))
        {
            animator.ResetTrigger(flickTriggerName);
            animator.SetTrigger(flickTriggerName);
        }

        if (autoHideAfterFlick)
        {
            _hideTimer = Mathf.Max(0.05f, hideAfterDelay);
        }
    }
}