using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class JolenBoundaryRespawn : MonoBehaviour
{
    [Header("Boundary Settings")]
    [SerializeField] private string boundaryTag = "OutOfBounds";
    [SerializeField] private float respawnYOffset = 0.05f;
    [SerializeField] private bool preventSinkingBelowInitialY = true;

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

        if (preventSinkingBelowInitialY && transform.position.y < initialPosition.y - 0.02f)
        {
            Vector3 clampedPos = transform.position;
            clampedPos.y = initialPosition.y;
            transform.position = clampedPos;

            if (rb != null)
            {
                rb.position = clampedPos;
            }
        }
    }

    public void CaptureInitialTransform()
    {
        initialPosition = transform.position + Vector3.up * respawnYOffset;
        initialRotation = transform.rotation;
        hasCapturedInitial = true;
    }

    public void SetNewSpawnOrigin(Vector3 newOrigin)
    {
        initialPosition = newOrigin + Vector3.up * respawnYOffset;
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

        if (rb != null)
        {
            bool wasKinematic = rb.isKinematic;
            rb.isKinematic = true;

            transform.position = initialPosition;
            transform.rotation = initialRotation;
            rb.position = initialPosition;
            rb.rotation = initialRotation;

            rb.isKinematic = wasKinematic;

            if (!rb.isKinematic)
            {
                rb.velocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }
        }
        else
        {
            transform.position = initialPosition;
            transform.rotation = initialRotation;
        }

        if (shootScript != null)
        {
            shootScript.ResetToOrigin(initialPosition);
        }
    }
}