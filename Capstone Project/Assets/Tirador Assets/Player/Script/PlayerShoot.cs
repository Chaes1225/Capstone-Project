using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI; // Required to control UI elements like the Slider

public class PlayerShoot : MonoBehaviour
{
    [Header("References")]
    public GameObject bullet;
    [SerializeField] public Transform firePoint;
    [SerializeField] private Camera mainCamera;

    [Header("UI References")]
    [SerializeField] private Slider forceBar; // Drag your UI Slider here

    [Header("Slingshot Settings")]
    [SerializeField] private float minForce = 10f;
    [SerializeField] private float maxForce = 40f;
    [SerializeField] private float chargeSpeed = 15f;
    [SerializeField] private float upwardArc = 2f;

    private float currentForce;
    private bool isCharging = false;

    void Start()
    {
        if (mainCamera == null) mainCamera = Camera.main;

        // Sync the UI Slider's limits to match your force settings
        if (forceBar != null)
        {
            forceBar.minValue = minForce;
            forceBar.maxValue = maxForce;
            forceBar.value = minForce;
            forceBar.gameObject.SetActive(false); // Hide the bar when not aiming
        }
    }

    void Update()
    {
        AimFirePoint();

        if (Input.GetMouseButtonDown(0))
        {
            isCharging = true;
            currentForce = minForce;

            // Show the bar and reset its fill amount
            if (forceBar != null)
            {
                forceBar.gameObject.SetActive(true);
                forceBar.value = currentForce;
            }
        }

        if (Input.GetMouseButton(0) && isCharging)
        {
            currentForce += chargeSpeed * Time.deltaTime;
            currentForce = Mathf.Clamp(currentForce, minForce, maxForce);

            // Update the visible bar to match the exact mathematical force
            if (forceBar != null)
            {
                forceBar.value = currentForce;
            }
        }

        if (Input.GetMouseButtonUp(0) && isCharging)
        {
            Shoot(currentForce);
            isCharging = false;

            // Hide the bar after the shot is fired
            if (forceBar != null)
            {
                forceBar.gameObject.SetActive(false);
            }
        }
    }

    private void AimFirePoint()
    {
        Ray ray = mainCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        Vector3 targetPoint;

        if (Physics.Raycast(ray, out RaycastHit hit))
        {
            targetPoint = hit.point;
        }
        else
        {
            targetPoint = ray.GetPoint(75f);
        }

        firePoint.LookAt(targetPoint);
    }

    private void Shoot(float forceToApply)
    {
        GameObject newBullet = Instantiate(bullet, firePoint.position, firePoint.rotation);
        Rigidbody rb = newBullet.GetComponent<Rigidbody>();

        if (rb != null)
        {
            Vector3 forceDirection = (firePoint.forward * forceToApply) + (firePoint.up * upwardArc);
            rb.AddForce(forceDirection, ForceMode.Impulse);
        }

        Destroy(newBullet, 5f);
    }
}