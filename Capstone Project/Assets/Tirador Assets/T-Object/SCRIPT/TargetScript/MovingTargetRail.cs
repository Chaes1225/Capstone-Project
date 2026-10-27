using UnityEngine;

[RequireComponent(typeof(Collider))]
public class MovingTargetRail : MonoBehaviour
{
    [Header("Rail Movement Settings")]
    [Tooltip("Total distance the target travels along its track")]
    [SerializeField] private float moveDistance = 4f;
    [Tooltip("Movement speed along the rail")]
    [SerializeField] private float speed = 2.5f;
    [Tooltip("If true, slides along local X (left/right). If false, slides along local Z (forward/backward)")]
    [SerializeField] private bool moveOnLocalX = true;

    [Header("Hit FX")]
    [SerializeField] private GameObject hitEffectPrefab;

    private Vector3 initialPosition;
    private bool isHit = false;

    void Start()
    {
        initialPosition = transform.position;

        // Ensure collider is present and tag is assigned
        if (!CompareTag("Target"))
        {
            gameObject.tag = "Target";
        }

        // Add kinematic rigidbody if missing to ensure accurate projectile collision detection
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

        // Smooth back-and-forth ping-pong centered around the spawn position
        float offset = Mathf.PingPong(Time.time * speed, moveDistance) - (moveDistance * 0.5f);

        Vector3 moveAxis = moveOnLocalX ? transform.right : transform.forward;
        transform.position = initialPosition + (moveAxis * offset);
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