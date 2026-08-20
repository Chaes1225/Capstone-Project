using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class PlayerShoot : MonoBehaviour
{
    [Header("References")]
    public GameObject bullet; //[cite: 2]
    [SerializeField] public Transform firePoint; //[cite: 2]

    [Header("Slingshot Settings")]
    [SerializeField] private float minForce = 10f;    // The power if you just click and let go instantly
    [SerializeField] private float maxForce = 40f;    // The absolute maximum power limit
    [SerializeField] private float chargeSpeed = 15f; // How fast the power builds up while holding the button
    [SerializeField] private float upwardArc = 2f;    // The upward lob for the gravity curve

    // Variables to track the current state of the shot
    private float currentForce;
    private bool isCharging = false;

    void Update()
    {
        // 1. START CHARGING: When the left mouse button is first pressed down[cite: 2]
        if (Input.GetMouseButtonDown(0)) //[cite: 2]
        {
            isCharging = true;
            currentForce = minForce; // Reset the power to the minimum
        }

        // 2. BUILD POWER: While the left mouse button is being held down
        if (Input.GetMouseButton(0) && isCharging)
        {
            // Increase the force over time
            currentForce += chargeSpeed * Time.deltaTime;

            // Mathf.Clamp guarantees the force never goes below minForce or above maxForce
            currentForce = Mathf.Clamp(currentForce, minForce, maxForce);
        }

        // 3. SHOOT: When the left mouse button is finally released
        if (Input.GetMouseButtonUp(0) && isCharging)
        {
            Shoot(currentForce);
            isCharging = false; // Stop charging until the next click
        }
    }

    private void Shoot(float forceToApply)
    {
        // Spawn the bullet[cite: 2]
        GameObject newBullet = Instantiate(bullet, firePoint.position, firePoint.rotation); //[cite: 2]
        Rigidbody rb = newBullet.GetComponent<Rigidbody>();

        if (rb != null)
        {
            // Calculate direction using the charged-up force
            Vector3 forceDirection = (firePoint.forward * forceToApply) + (firePoint.up * upwardArc);

            // Apply the physics force
            rb.AddForce(forceDirection, ForceMode.Impulse);
        }
        else
        {
            Debug.LogWarning("Your bullet prefab is missing a Rigidbody!");
        }

        // Destroy the bullet after 5 seconds to clear memory[cite: 2]
        Destroy(newBullet, 5f);
    }
}