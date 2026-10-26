using UnityEngine;

public class PlayerMovement : MonoBehaviour
{
    [Header("Movement Settings")]
    [SerializeField] private float moveSpeed = 5f;

    [Header("Camera Reference")]
    [SerializeField] private Transform playerCamera;

    [Header("Animation")]
    [SerializeField] private Animator animator;

    private float xInput;
    private float yInput;
    private Vector3 moveDirection;
    private Rigidbody rb;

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
    }

    void Update()
    {
        xInput = Input.GetAxisRaw("Horizontal");
        yInput = Input.GetAxisRaw("Vertical");

        // 1. Snap player root to face camera yaw
        if (playerCamera != null)
        {
            transform.rotation = Quaternion.Euler(0f, playerCamera.eulerAngles.y, 0f);
        }

        // 2. Direction relative to current player rotation
        moveDirection = (transform.forward * yInput + transform.right * xInput).normalized;

        // 3. Drive the active character's animator
        if (animator != null && animator.gameObject.activeInHierarchy)
        {
            float inputMagnitude = new Vector2(xInput, yInput).sqrMagnitude;
            animator.SetFloat("Speed", inputMagnitude);
        }
    }

    private void FixedUpdate()
    {
        if (rb != null)
        {
            rb.velocity = new Vector3(moveDirection.x * moveSpeed, rb.velocity.y, moveDirection.z * moveSpeed);
        }
    }
}