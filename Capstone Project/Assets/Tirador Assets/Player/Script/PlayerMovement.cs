using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class PlayerMovement : MonoBehaviour
{
    [Header("Movement Settings")]
    [SerializeField] private float moveSpeed = 5f;

    [Header("Camera Reference")]
    [SerializeField] private Transform playerCamera; // Drag your Main Camera here in the Inspector

    private float xInput;
    private float yInput;
    private Vector3 moveDirection;

    private Rigidbody rb;

    void Start()
    {
        rb = GetComponent<Rigidbody>(); //[cite: 1]

        // Prevents the player from tipping over
        rb.freezeRotation = true;

        // Locks the mouse cursor to the center of the screen for aiming
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    void Update()
    {
        // 1. Get raw input[cite: 1]
        xInput = Input.GetAxisRaw("Horizontal"); //[cite: 1]
        yInput = Input.GetAxisRaw("Vertical"); //[cite: 1]

        // 2. Rotate the player to match the camera's horizontal (Y-axis) rotation
        transform.rotation = Quaternion.Euler(0f, playerCamera.eulerAngles.y, 0f);

        // 3. Calculate movement relative to where the player is now facing
        moveDirection = (transform.forward * yInput + transform.right * xInput).normalized;
    }

    private void FixedUpdate()
    {
        // Apply the calculated movement to the Rigidbody[cite: 1]
        rb.velocity = new Vector3(moveDirection.x * moveSpeed, rb.velocity.y, moveDirection.z * moveSpeed); //[cite: 1]
    }
}