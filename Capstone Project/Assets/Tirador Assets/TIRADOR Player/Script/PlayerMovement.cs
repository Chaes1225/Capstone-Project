using UnityEngine;

public class PlayerMovement : MonoBehaviour
{
    [Header("Movement Settings")]
    [SerializeField] private float moveSpeed = 5f;

    [Header("Jump Settings")]
    [SerializeField] private KeyCode jumpKey = KeyCode.Space;
    [SerializeField] private float jumpHeight = 1.5f;
    [Tooltip("Extra gravity multiplier while falling, for a snappier jump feel (1 = normal gravity)")]
    [SerializeField] private float fallGravityMultiplier = 1.6f;
    [Tooltip("Small grace period after walking off a ledge where you can still jump")]
    [SerializeField] private float coyoteTime = 0.1f;
    [Tooltip("Remembers a jump press made just before landing")]
    [SerializeField] private float jumpBufferTime = 0.1f;

    [Header("Ground Check")]
    [Tooltip("Optional. If empty, the check starts at the bottom of the collider.")]
    [SerializeField] private Transform groundCheck;
    [SerializeField] private float groundCheckRadius = 0.25f;
    [SerializeField] private float groundCheckDistance = 0.15f;
    [SerializeField] private LayerMask groundMask = ~0;

    [Header("Camera Reference")]
    [SerializeField] private Transform playerCamera;

    [Header("Animation")]
    [SerializeField] private Animator animator;
    [Tooltip("Optional Animator bool parameter. Ignored if it doesn't exist.")]
    [SerializeField] private string groundedParam = "IsGrounded";
    [Tooltip("Optional Animator trigger parameter. Ignored if it doesn't exist.")]
    [SerializeField] private string jumpTrigger = "Jump";

    private float xInput;
    private float yInput;
    private Vector3 moveDirection;
    private Rigidbody rb;
    private Collider col;

    private bool isGrounded;
    private float coyoteTimer;
    private float jumpBufferTimer;
    private bool hasGroundedParam;
    private bool hasJumpTrigger;

    void Start()
    {
        InitializeComponents();
    }

    public void InitializeComponents()
    {
        // Dynamically find the animator in whatever child model is currently active
        RefreshAnimator();

        if (playerCamera == null && Camera.main != null)
        {
            playerCamera = Camera.main.transform;
        }

        rb = GetComponent<Rigidbody>();
        col = GetComponent<Collider>();
        if (rb != null)
        {
            rb.freezeRotation = true;
        }

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    /// <summary>
    /// Call this whenever a new character model is instantiated or swapped!
    /// </summary>
    public void RefreshAnimator()
    {
        animator = GetComponentInChildren<Animator>();
        CacheAnimatorParameters();
    }

    private void CacheAnimatorParameters()
    {
        hasGroundedParam = false;
        hasJumpTrigger = false;
        if (animator == null || animator.runtimeAnimatorController == null) return;

        foreach (AnimatorControllerParameter p in animator.parameters)
        {
            if (p.name == groundedParam && p.type == AnimatorControllerParameterType.Bool) hasGroundedParam = true;
            if (p.name == jumpTrigger && p.type == AnimatorControllerParameterType.Trigger) hasJumpTrigger = true;
        }
    }

    void Update()
    {
        // Ignore input while paused / in menus
        if (Time.timeScale <= 0f) return;

        xInput = Input.GetAxisRaw("Horizontal");
        yInput = Input.GetAxisRaw("Vertical");

        // 1. Snap player root to face camera yaw
        if (playerCamera != null)
        {
            transform.rotation = Quaternion.Euler(0f, playerCamera.eulerAngles.y, 0f);
        }

        // 2. Direction relative to current player rotation
        moveDirection = (transform.forward * yInput + transform.right * xInput).normalized;

        // 3. Jump input (buffered so early presses still count)
        if (Input.GetKeyDown(jumpKey))
        {
            jumpBufferTimer = jumpBufferTime;
        }
        else
        {
            jumpBufferTimer -= Time.deltaTime;
        }

        // 4. Drive the active character's animator
        if (animator != null && animator.gameObject.activeInHierarchy)
        {
            float inputMagnitude = new Vector2(xInput, yInput).sqrMagnitude;
            animator.SetFloat("Speed", inputMagnitude);

            if (hasGroundedParam) animator.SetBool(groundedParam, isGrounded);
        }
    }

    private void FixedUpdate()
    {
        if (rb == null) return;

        CheckGrounded();

        // Coyote time: stay "jumpable" briefly after leaving the ground
        if (isGrounded) coyoteTimer = coyoteTime;
        else coyoteTimer -= Time.fixedDeltaTime;

        Vector3 velocity = rb.velocity;
        velocity.x = moveDirection.x * moveSpeed;
        velocity.z = moveDirection.z * moveSpeed;

        // Jump: v = sqrt(2 * g * h) gives exactly jumpHeight
        if (jumpBufferTimer > 0f && coyoteTimer > 0f)
        {
            velocity.y = Mathf.Sqrt(2f * Mathf.Abs(Physics.gravity.y) * jumpHeight);
            jumpBufferTimer = 0f;
            coyoteTimer = 0f;
            isGrounded = false;

            if (animator != null && hasJumpTrigger) animator.SetTrigger(jumpTrigger);
        }

        rb.velocity = velocity;

        // Heavier gravity on the way down
        if (rb.velocity.y < 0f && !isGrounded)
        {
            rb.AddForce(Physics.gravity * (fallGravityMultiplier - 1f), ForceMode.Acceleration);
        }
    }

    private void CheckGrounded()
    {
        Vector3 origin;
        if (groundCheck != null)
        {
            origin = groundCheck.position;
        }
        else if (col != null)
        {
            origin = new Vector3(col.bounds.center.x, col.bounds.min.y + groundCheckRadius, col.bounds.center.z);
        }
        else
        {
            origin = transform.position + Vector3.up * groundCheckRadius;
        }

        // Don't count a rising player as grounded
        if (rb.velocity.y > 0.1f)
        {
            isGrounded = false;
            return;
        }

        RaycastHit[] hits = Physics.SphereCastAll(origin, groundCheckRadius, Vector3.down,
            groundCheckDistance, groundMask, QueryTriggerInteraction.Ignore);

        isGrounded = false;
        foreach (RaycastHit hit in hits)
        {
            // Ignore the player's own colliders
            if (hit.collider.transform.IsChildOf(transform)) continue;
            isGrounded = true;
            break;
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = isGrounded ? Color.green : Color.red;
        Vector3 origin = groundCheck != null ? groundCheck.position : transform.position + Vector3.up * groundCheckRadius;
        Gizmos.DrawWireSphere(origin + Vector3.down * groundCheckDistance, groundCheckRadius);
    }
}