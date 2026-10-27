using UnityEngine;

[RequireComponent(typeof(Collider))]
public class MovingTargetPendulum : MonoBehaviour
{
    [Header("Pendulum Settings")]
    [SerializeField] private float swingAngle = 45f;
    [SerializeField] private float swingSpeed = 2f;
    [SerializeField] private Vector3 swingAxis = Vector3.forward;

    [Header("Hit FX")]
    [SerializeField] private GameObject hitEffectPrefab;

    private Quaternion initialLocalRotation;
    private bool isHit = false;

    void Start()
    {
        initialLocalRotation = transform.localRotation;

        if (!CompareTag("Target"))
        {
            gameObject.tag = "Target";
        }

        Rigidbody rb = GetComponent<Rigidbody>();
        if (rb == null)
        {
            rb = gameObject.AddComponent<Rigidbody>();
        }
        rb.isKinematic = true;
    }

    void Update()
    {
        if (isHit) return;

        float angle = Mathf.Sin(Time.time * swingSpeed) * swingAngle;
        transform.localRotation = initialLocalRotation * Quaternion.AngleAxis(angle, swingAxis);
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (isHit) return;

        if (collision.gameObject.CompareTag("Ammo"))
        {
            OnTargetHit(collision.contacts[0].point);
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (isHit) return;

        if (other.CompareTag("Ammo"))
        {
            OnTargetHit(transform.position);
        }
    }

    private void OnTargetHit(Vector3 contactPoint)
    {
        isHit = true;

        if (hitEffectPrefab != null)
        {
            Instantiate(hitEffectPrefab, contactPoint, Quaternion.identity);
        }

        if (GameManagerTirador.Instance != null)
        {
            GameManagerTirador.Instance.TargetHit();
        }

        Destroy(gameObject);
    }
}