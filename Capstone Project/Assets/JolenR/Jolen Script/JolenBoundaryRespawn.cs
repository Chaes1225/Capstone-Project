using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class JolenBoundaryRespawn : MonoBehaviour
{
    [Header("Boundary Settings")]
    [SerializeField] private string boundaryTag = "OutOfBounds";
    [SerializeField] private float respawnYOffset = 0.05f;

    [Header("Optional References")]
    [SerializeField] private Shoot shootScript;

    private Vector3 initialPosition;
    private Quaternion initialRotation;
    private Rigidbody rb;
    private bool hasCapturedInitial = false;

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();

        if (shootScript == null)
        {
            shootScript = GetComponent<Shoot>();
        }

        if (shootScript == null && GetComponentInParent<Shoot>() != null)
        {
            shootScript = GetComponentInParent<Shoot>();
        }
    }

    private void Start()
    {
        CaptureInitialTransform();
    }

    private void LateUpdate()
    {
        if (!hasCapturedInitial)
        {
            CaptureInitialTransform();
        }
    }

    public void CaptureInitialTransform()
    {
        initialPosition = transform.position + Vector3.up * respawnYOffset;
        initialRotation = transform.rotation;
        hasCapturedInitial = true;
    }

    // The Shoot script calls this every time a shot is taken (and when a round starts),
    // so going out of bounds returns the jolen to the spot it was shot from.
    public void SetNewSpawnOrigin(Vector3 newOrigin)
    {
        initialPosition = newOrigin;
        initialRotation = transform.rotation;
        hasCapturedInitial = true;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag(boundaryTag))
        {
            RespawnAtOrigin();
        }
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (collision.gameObject.CompareTag(boundaryTag))
        {
            RespawnAtOrigin();
        }
    }

    public void RespawnAtOrigin()
    {
        if (!hasCapturedInitial)
        {
            CaptureInitialTransform();
        }

        // Shoot handles everything: position, velocity, flags, UI and the out-of-bounds penalty
        if (shootScript != null)
        {
            shootScript.RespawnAfterOutOfBounds(initialPosition);
            return;
        }

        if (rb != null)
        {
            bool wasKinematic = rb.isKinematic;

            if (!wasKinematic)
            {
                rb.velocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }

            rb.isKinematic = true;
            rb.useGravity = true;

            transform.position = initialPosition;
            transform.rotation = initialRotation;
            rb.position = initialPosition;
            rb.rotation = initialRotation;

            rb.isKinematic = wasKinematic;
        }
        else
        {
            transform.position = initialPosition;
            transform.rotation = initialRotation;
        }
    }
}
