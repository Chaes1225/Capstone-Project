using UnityEngine;

public class TrajectoryBeamPickup : MonoBehaviour
{
    [Header("Buff Settings")]
    public float duration = 10f;
    public float rotateSpeed = 60f;
    public GameObject pickupEffect;

    void Update()
    {
        transform.Rotate(Vector3.up, rotateSpeed * Time.deltaTime, Space.World);
    }

    private void OnTriggerEnter(Collider other)
    {
        PlayerShoot shooter = other.GetComponentInParent<PlayerShoot>();
        if (shooter != null)
        {
            shooter.ActivateTrajectoryBeam(duration);

            if (pickupEffect != null)
            {
                Instantiate(pickupEffect, transform.position, Quaternion.identity);
            }

            Destroy(gameObject);
        }
    }
}