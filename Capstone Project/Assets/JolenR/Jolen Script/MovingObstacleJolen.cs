using UnityEngine;

public class JolenMovingObstacle : MonoBehaviour
{
    [Header("Movement Settings")]
    [SerializeField] private Vector3 moveDirection = Vector3.right; // Direksyon (hal. X: 1, Y: 0, Z: 0)
    [SerializeField] private float moveDistance = 4f;               // Gaano kalayo ang lalakbayin
    [SerializeField] private float moveSpeed = 2f;                  // Bilis ng paggalaw

    private Vector3 startPosition;
    private bool startCaptured = false;
    private bool isMoving = false;

    private void Start()
    {
        EnsureStartCaptured();
    }

    // Captured lazily so it is correct even if SetMoving() is called before Start()
    // (for example when the obstacle group begins disabled in the scene)
    private void EnsureStartCaptured()
    {
        if (startCaptured) return;
        startPosition = transform.position;
        startCaptured = true;
    }

    private void Update()
    {
        if (!isMoving) return;

        // Tuluy-tuloy na Ping-Pong movement
        float pingPongValue = Mathf.PingPong(Time.time * moveSpeed, moveDistance);
        transform.position = startPosition + (moveDirection.normalized * pingPongValue);
    }

    public void SetMoving(bool enable)
    {
        EnsureStartCaptured();
        isMoving = enable;

        if (!enable)
        {
            // Babalik sa orihinal na pwesto kapag hindi naka-activate ang paggalaw
            transform.position = startPosition;
        }
    }

    // The whole area this obstacle sweeps through, so spawners can keep targets out of its path
    public Bounds GetSweptBounds()
    {
        EnsureStartCaptured();

        bool hasBounds = false;
        Bounds combined = new Bounds(transform.position, Vector3.zero);

        foreach (Collider c in GetComponentsInChildren<Collider>())
        {
            if (c.isTrigger) continue;

            if (!hasBounds)
            {
                combined = c.bounds;
                hasBounds = true;
            }
            else
            {
                combined.Encapsulate(c.bounds);
            }
        }

        if (!hasBounds)
        {
            foreach (Renderer r in GetComponentsInChildren<Renderer>())
            {
                if (!hasBounds)
                {
                    combined = r.bounds;
                    hasBounds = true;
                }
                else
                {
                    combined.Encapsulate(r.bounds);
                }
            }
        }

        // Shift to the resting position, then stretch to the far end of the movement
        combined.center += startPosition - transform.position;

        Bounds farEnd = combined;
        farEnd.center += moveDirection.normalized * moveDistance;
        combined.Encapsulate(farEnd);

        return combined;
    }
}