using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class PlayerShoot : MonoBehaviour
{
    [Header("References")]
    [SerializeField] public Transform firePoint;
    [SerializeField] private Camera mainCamera;
    [SerializeField] private Slider forceBar;

    [Header("Slingshot Settings")]
    [SerializeField] private float minForce = 10f;
    [SerializeField] private float maxForce = 40f;
    [SerializeField] private float chargeSpeed = 15f;
    [SerializeField] private float upwardArc = 2f;

    [Header("Trajectory Visuals")]
    [SerializeField] private LineRenderer trajectoryLine;
    [SerializeField] private int trajectoryPointCount = 30;
    [SerializeField] private float timeBetweenPoints = 0.05f;
    [SerializeField] private LayerMask trajectoryCollisionMask;

    [Header("Inventory")]
    // NEW: Keeps track of what is currently loaded
    [SerializeField] private AmmoData currentAmmo;
    [SerializeField] private int ammoCount = 0; // Starts with 0 ammo

    private float currentForce;
    private bool isCharging = false;

    void Start()
    {
        if (mainCamera == null) mainCamera = Camera.main;

        if (forceBar != null)
        {
            forceBar.minValue = minForce;
            forceBar.maxValue = maxForce;
            forceBar.value = minForce;
            forceBar.gameObject.SetActive(false);
        }

        if (trajectoryLine != null) trajectoryLine.enabled = false;
    }

    // NEW: Called by the AmmoPickup script when you walk over an item
    public void LoadAmmo(AmmoData pickedUpAmmo)
    {
        currentAmmo = pickedUpAmmo;
        ammoCount++;
        Debug.Log("Picked up: " + currentAmmo.ammoName + " | Mass: " + currentAmmo.mass);
    }

    void Update()
    {
        // NEW: Don't allow shooting if there is no ammo
        if (ammoCount <= 0 || currentAmmo == null) return;

        AimFirePoint();

        if (Input.GetMouseButtonDown(0))
        {
            isCharging = true;
            currentForce = minForce;

            if (forceBar != null)
            {
                forceBar.gameObject.SetActive(true);
                forceBar.value = currentForce;
            }

            if (trajectoryLine != null) trajectoryLine.enabled = true;
        }

        if (Input.GetMouseButton(0) && isCharging)
        {
            currentForce += chargeSpeed * Time.deltaTime;
            currentForce = Mathf.Clamp(currentForce, minForce, maxForce);

            if (forceBar != null) forceBar.value = currentForce;

            DrawTrajectory(currentForce);
        }

        if (Input.GetMouseButtonUp(0) && isCharging)
        {
            Shoot(currentForce);
            isCharging = false;

            if (forceBar != null) forceBar.gameObject.SetActive(false);
            if (trajectoryLine != null) trajectoryLine.enabled = false;
        }
    }

    private void AimFirePoint()
    {
        // (Keep your existing AimFirePoint logic here)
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

    private void DrawTrajectory(float forceToApply)
    {
        if (trajectoryLine == null) return;

        Vector3 startPosition = firePoint.position;
        Vector3 forceVector = (firePoint.forward * forceToApply) + (firePoint.up * upwardArc);

        // UPDATED: Now divides force by the custom mass of the loaded ammo!
        Vector3 initialVelocity = forceVector / currentAmmo.mass;

        trajectoryLine.positionCount = trajectoryPointCount;
        Vector3 previousPosition = startPosition;
        trajectoryLine.SetPosition(0, previousPosition);

        for (int i = 1; i < trajectoryPointCount; i++)
        {
            float time = i * timeBetweenPoints;
            Vector3 currentPosition = startPosition + (initialVelocity * time) + (Physics.gravity * 0.5f * Mathf.Pow(time, 2));

            Vector3 direction = currentPosition - previousPosition;
            float distance = direction.magnitude;

            if (Physics.Raycast(previousPosition, direction.normalized, out RaycastHit hit, distance, trajectoryCollisionMask))
            {
                trajectoryLine.positionCount = i + 1;
                trajectoryLine.SetPosition(i, hit.point);
                break;
            }

            trajectoryLine.SetPosition(i, currentPosition);
            previousPosition = currentPosition;
        }
    }

    private void Shoot(float forceToApply)
    {
        // UPDATED: Spawns the specific prefab linked to the currently loaded ammo
        GameObject newBullet = Instantiate(currentAmmo.ammoPrefab, firePoint.position, firePoint.rotation);
        Rigidbody rb = newBullet.GetComponent<Rigidbody>();

        if (rb != null)
        {
            // IMPORTANT: Sync the Rigidbody's mass to our ScriptableObject's mass so they match perfectly
            rb.mass = currentAmmo.mass;

            Vector3 forceDirection = (firePoint.forward * forceToApply) + (firePoint.up * upwardArc);
            rb.AddForce(forceDirection, ForceMode.Impulse);
        }

        Destroy(newBullet, 5f);

        // NEW: Deduct ammo after shooting
        ammoCount--;

        if(AmmoHUDManager.Instance != null)
        {
            AmmoHUDManager.Instance.RemoveAmmoIcon();
        }

        if (ammoCount <= 0)
        {
            currentAmmo = null; // Clear the chamber if out of ammo
        }
    }
}