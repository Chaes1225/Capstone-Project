using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class PlayerShoot : MonoBehaviour
{
    [Header("References")]
    [SerializeField] public Transform firePoint;
    [SerializeField] private Camera mainCamera;
    [SerializeField] private Slider forceBar;

    [Header("HUD Elements")]
    public TextMeshProUGUI angleText;

    [Header("Slingshot Settings")]
    [SerializeField] private float minForce = 10f;
    [SerializeField] private float maxForce = 40f;
    [SerializeField] private float chargeSpeed = 2f; // Adjusted for PingPong (lower is better, e.g., 2 or 3)
    [SerializeField] private float upwardArc = 2f;

    [Header("Trajectory Visuals")]
    [SerializeField] private LineRenderer trajectoryLine;
    [SerializeField] private int trajectoryPointCount = 30;
    [SerializeField] private float timeBetweenPoints = 0.05f;
    [SerializeField] private LayerMask trajectoryCollisionMask;

    [Header("Inventory")]
    [SerializeField] private AmmoData currentAmmo;
    [SerializeField] public int ammoCount = 0;

    [Header("Level 1: Power-Up State")]
    public bool isScattershotActive = false;
    [SerializeField] private float spreadAngle = 12f;
    private Coroutine scattershotCoroutine;

    private float currentForce;
    private bool isCharging = false;
    private float chargeTimer = 0f; // NEW: Tracks the ping-pong timing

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

    public void LoadAmmo(AmmoData pickedUpAmmo)
    {
        currentAmmo = pickedUpAmmo;
        ammoCount++;
        Debug.Log("Picked up: " + currentAmmo.ammoName + " | Mass: " + currentAmmo.mass);
    }

    void Update()
    {
        if (ammoCount <= 0 || currentAmmo == null) return;

        AimFirePoint();

        if (angleText != null)
        {
            // Unity rotations go from 0 to 360. We convert this to a standard -90 to 90 format.
            float pitch = firePoint.eulerAngles.x;
            if (pitch > 180f) pitch -= 360f;

            // Invert it so aiming UP is a positive number, and DOWN is negative
            float displayAngle = -pitch;

            angleText.text = Mathf.RoundToInt(displayAngle) + "°";
        }

        if (Input.GetMouseButtonDown(0))
        {
            isCharging = true;
            chargeTimer = 0f; // Reset the timer on click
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
            // NEW: PingPong logic to make the bar fill up and then empty back out smoothly
            chargeTimer += Time.deltaTime * chargeSpeed;
            float fillPercentage = Mathf.PingPong(chargeTimer, 1f);

            // Map that percentage (0 to 1) to your actual shooting force (10 to 40)
            currentForce = Mathf.Lerp(minForce, maxForce, fillPercentage);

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
        if (isScattershotActive)
        {
            // Center shot, Left (-spreadAngle), Right (+spreadAngle)
            FireSingleBullet(forceToApply, 0f);
            FireSingleBullet(forceToApply, -spreadAngle);
            FireSingleBullet(forceToApply, spreadAngle);
        }
        else
        {
            FireSingleBullet(forceToApply, 0f);
        }

        ammoCount--;

        if (AmmoHUDManager.Instance != null)
        {
            AmmoHUDManager.Instance.RemoveAmmoIcon();
        }

        if (ammoCount <= 0)
        {
            currentAmmo = null;
        }
    }

    private void FireSingleBullet(float forceToApply, float angleOffset)
    {
        Quaternion bulletRotation = firePoint.rotation * Quaternion.Euler(0f, angleOffset, 0f);
        GameObject newBullet = Instantiate(currentAmmo.ammoPrefab, firePoint.position, bulletRotation);
        Rigidbody rb = newBullet.GetComponent<Rigidbody>();

        if (rb != null)
        {
            rb.mass = currentAmmo.mass;
            Vector3 fireDir = bulletRotation * Vector3.forward;
            Vector3 forceDirection = (fireDir * forceToApply) + (firePoint.up * upwardArc);
            rb.AddForce(forceDirection, ForceMode.Impulse);
        }

        Destroy(newBullet, 5f);
    }

    public void ActivateScattershot(float duration)
    {
        if (scattershotCoroutine != null) StopCoroutine(scattershotCoroutine);
        scattershotCoroutine = StartCoroutine(ScattershotRoutine(duration));
    }

    private IEnumerator ScattershotRoutine(float duration)
    {
        isScattershotActive = true;
        yield return new WaitForSeconds(duration);
        isScattershotActive = false;
    }
}