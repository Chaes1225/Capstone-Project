using UnityEngine;

public class ScattershotPickup : MonoBehaviour
{
    [Header("Buff Settings")]
    public float duration = 5f;
    public GameObject pickupEffect;
    public float rotateSpeed = 60f;

    [Header("Ammo Grant")]
    [Tooltip("Assign an AmmoData ScriptableObject here (e.g., standard rock) so the player gets ammo to fire")]
    public AmmoData ammoToGrant;
    public int ammoAmount = 3;
    void Update()
    {
        transform.Rotate(Vector3.up, rotateSpeed * Time.deltaTime, Space.World);
    }

    private void OnTriggerEnter(Collider other)
    {
        PlayerShoot shooter = other.GetComponentInParent<PlayerShoot>();
        if (shooter != null)
        {
            if (ammoToGrant != null)
            {
                for (int i = 0; i < ammoAmount; i++)
                {
                    shooter.LoadAmmo(ammoToGrant);
                }
            }

            shooter.ActivateScattershot(duration);

            if (pickupEffect != null)
            {
                Instantiate(pickupEffect, transform.position, Quaternion.identity);
            }

            Destroy(gameObject);
        }
    }
}