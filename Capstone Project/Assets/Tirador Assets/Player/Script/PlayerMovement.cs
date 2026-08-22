using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class PlayerMovement : MonoBehaviour
{
    [Header("Movement Settings")]
    [SerializeField] private float moveSpeed = 5f;

    [Header("Camera Reference")]
    [SerializeField] private Transform playerCamera; // Drag your Main Camera here

    private float xInput;
    private float yInput;
    private Vector3 moveDirection;
    private Rigidbody rb;

    void Start()
    {
        rb = GetComponent<Rigidbody>();
        rb.freezeRotation = true;

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    void Update()
    {
        xInput = Input.GetAxisRaw("Horizontal");
        yInput = Input.GetAxisRaw("Vertical");

        // 1. Snap the player's body to match the camera's horizontal spin (yaw)
        transform.rotation = Quaternion.Euler(0f, playerCamera.eulerAngles.y, 0f);

        // 2. Calculate strafing relative to the player's new rotation
        moveDirection = (transform.forward * yInput + transform.right * xInput).normalized;
    }

    private void FixedUpdate()
    {
        // 3. Apply physics velocity
        rb.velocity = new Vector3(moveDirection.x * moveSpeed, rb.velocity.y, moveDirection.z * moveSpeed);
    }
}