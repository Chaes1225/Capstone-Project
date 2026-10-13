using UnityEngine;

public class ChronosStopwatchPickup : MonoBehaviour
{
    [Header("Chronos Settings")]
    [SerializeField] private float duration = 5f;
    [SerializeField] private float slowScale = 0.3f;
    [SerializeField] private float rotateSpeed = 60f;
    [SerializeField] private GameObject pickupVFX;

    void Update()
    {
        transform.Rotate(Vector3.up, rotateSpeed * Time.unscaledDeltaTime, Space.World);
    }

    private void OnTriggerEnter(Collider other)
    {
        PlayerShoot shooter = other.GetComponentInParent<PlayerShoot>();
        if (shooter != null)
        {
            shooter.ActivateChronosStopwatch(duration, slowScale);

            if (pickupVFX != null)
            {
                Instantiate(pickupVFX, transform.position, Quaternion.identity);
            }

            Destroy(gameObject);
        }
    }
}