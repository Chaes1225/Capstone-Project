using UnityEngine;

public class ScattershotPickup : MonoBehaviour
{
    [Header("Buff Settings")]
    public float duration = 5f;
    public GameObject pickupEffect;
    public float rotateSpeed = 60f;

    void Update()
    {
        transform.Rotate(Vector3.up, rotateSpeed * Time.deltaTime, Space.World);
    }

    private void OnTriggerEnter(Collider other)
    {
        PlayerShoot shooter = other.GetComponentInParent<PlayerShoot>();
        if (shooter != null)
        {
            shooter.ActivateScattershot(duration);

            if (pickupEffect != null)
            {
                Instantiate(pickupEffect, transform.position, Quaternion.identity);
            }

            Destroy(gameObject);
        }
    }
}