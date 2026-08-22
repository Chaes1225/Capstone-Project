using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class TPPCamera : MonoBehaviour
{
    [Header("Target Settings")]
    [SerializeField] private Transform playerTarget;
    [SerializeField] private float targetHeight = 1.5f; // Keep this at 1.5 so it pivots at the shoulders!

    [Header("3-Rig Offsets (X=Right, Y=Up, Z=Distance)")]
    // Used when looking DOWN at the player
    [SerializeField] private Vector3 topRigOffset = new Vector3(0.7f, 1.5f, -2f);

    // Used when looking STRAIGHT ahead
    [SerializeField] private Vector3 middleRigOffset = new Vector3(0.7f, 0f, -2.5f);

    // Used when looking UP at the player (Keep Y positive/zero and Z tight to avoid floor clipping)
    [SerializeField] private Vector3 bottomRigOffset = new Vector3(0.7f, 0.2f, -1.2f);

    [Header("Look Settings")]
    [SerializeField] private float mouseSensitivity = 3f;
    [SerializeField] private float minPitch = -40f; // The angle for the Bottom Rig
    [SerializeField] private float maxPitch = 70f;  // The angle for the Top Rig

    private float yaw = 0f;
    private float pitch = 0f;

    void Start()
    {
        if (playerTarget != null)
        {
            yaw = playerTarget.eulerAngles.y;
        }
    }

    void LateUpdate()
    {
        if (playerTarget == null) return;

        // 1. Gather Mouse Input
        yaw += Input.GetAxis("Mouse X") * mouseSensitivity;
        pitch -= Input.GetAxis("Mouse Y") * mouseSensitivity;

        // 2. Clamp the vertical angle so you don't flip upside down
        pitch = Mathf.Clamp(pitch, minPitch, maxPitch);
        Quaternion currentRotation = Quaternion.Euler(pitch, yaw, 0f);

        // 3. The 3-Rig Blending Logic
        Vector3 currentOffset;
        if (pitch < 0f)
        {
            // If looking up, blend smoothly between Middle and Bottom rigs
            float blendAmount = pitch / minPitch;
            currentOffset = Vector3.Lerp(middleRigOffset, bottomRigOffset, blendAmount);
        }
        else
        {
            // If looking down, blend smoothly between Middle and Top rigs
            float blendAmount = pitch / maxPitch;
            currentOffset = Vector3.Lerp(middleRigOffset, topRigOffset, blendAmount);
        }

        // 4. Calculate the actual pivot point (Player's Feet + Target Height)
        Vector3 pivotPosition = playerTarget.position + (Vector3.up * targetHeight);

        // 5. Calculate final position by pushing away from the pivot using the blended offset
        Vector3 finalPosition = pivotPosition + (currentRotation * currentOffset);

        // 6. Apply to camera
        transform.position = finalPosition;
        transform.rotation = currentRotation;
    }
}