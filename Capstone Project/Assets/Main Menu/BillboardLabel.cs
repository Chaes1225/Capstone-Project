using UnityEngine;

public class BillboardLabel : MonoBehaviour
{
    [Tooltip("Iwanang bakante para kusang hanapin ang active camera.")]
    public Transform targetCamera;

    [Tooltip("Naka-lock sa Y-axis para hindi tumingala o yumuko ang banner.")]
    public bool lockVerticalTilt = true;

    void LateUpdate()
    {
        if (targetCamera == null)
        {
            if (Camera.main != null)
            {
                targetCamera = Camera.main.transform;
            }
            else
            {
                Camera activeCam = FindObjectOfType<Camera>();
                if (activeCam != null)
                    targetCamera = activeCam.transform;
            }
        }

        if (targetCamera == null) return;

        // Laging nakaharap ang front side ng UI sa camera (hindi mirrored)
        Vector3 lookDirection = transform.position - targetCamera.position;

        if (lockVerticalTilt)
        {
            lookDirection.y = 0f;
        }

        if (lookDirection.sqrMagnitude > 0.001f)
        {
            transform.rotation = Quaternion.LookRotation(lookDirection);
        }
    }
}