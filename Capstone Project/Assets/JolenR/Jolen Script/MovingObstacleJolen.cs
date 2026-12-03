using UnityEngine;

public class JolenMovingObstacle : MonoBehaviour
{
    [Header("Movement Settings")]
    [SerializeField] private Vector3 moveDirection = Vector3.right; // Direksyon (hal. X: 1, Y: 0, Z: 0)
    [SerializeField] private float moveDistance = 4f;               // Gaano kalayo ang lalakbayin
    [SerializeField] private float moveSpeed = 2f;                  // Bilis ng paggalaw

    [Header("Rolling (for tires / wheels)")]
    [SerializeField] private bool rollWhileMoving = true;
    [Tooltip("0 = detect automatically from the model size")]
    [SerializeField] private float wheelRadius = 0f;
    [Tooltip("Tick this if the tire spins the wrong way")]
    [SerializeField] private bool reverseRollDirection = false;
    [Tooltip("Leave at 0,0,0 to roll around the axis sideways to the move direction. Otherwise set the tire's axle in world space")]
    [SerializeField] private Vector3 customRollAxis = Vector3.zero;

    private Vector3 startPosition;
    private Quaternion startRotation;
    private Bounds startBounds;
    private Vector3 pivotToCenter;
    private float resolvedRadius = 0.5f;
    private Vector3 rollAxis = Vector3.zero;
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
        startRotation = transform.rotation;
        startBounds = ComputeWorldBounds();
        pivotToCenter = startBounds.center - startPosition;

        if (wheelRadius > 0.01f)
        {
            resolvedRadius = wheelRadius;
        }
        else
        {
            Vector3 size = startBounds.size;
            resolvedRadius = Mathf.Max(0.05f, Mathf.Max(size.x, size.y, size.z) * 0.5f);
        }

        Vector3 dir = moveDirection.normalized;
        rollAxis = (customRollAxis.sqrMagnitude > 0.0001f) ? customRollAxis.normalized : Vector3.Cross(Vector3.up, dir);
        if (reverseRollDirection) rollAxis = -rollAxis;

        startCaptured = true;
    }

    // Works even when the object is disabled (uses mesh data, not renderer bounds)
    private Bounds ComputeWorldBounds()
    {
        bool hasBounds = false;
        Bounds result = new Bounds(transform.position, Vector3.zero);

        foreach (MeshFilter mf in GetComponentsInChildren<MeshFilter>(true))
        {
            if (mf.sharedMesh == null) continue;

            Bounds local = mf.sharedMesh.bounds;
            Vector3 c = local.center;
            Vector3 e = local.extents;

            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = c + new Vector3(
                    (i & 1) == 0 ? -e.x : e.x,
                    (i & 2) == 0 ? -e.y : e.y,
                    (i & 4) == 0 ? -e.z : e.z);

                Vector3 world = mf.transform.TransformPoint(corner);

                if (!hasBounds)
                {
                    result = new Bounds(world, Vector3.zero);
                    hasBounds = true;
                }
                else
                {
                    result.Encapsulate(world);
                }
            }
        }

        if (!hasBounds)
        {
            foreach (Collider col in GetComponentsInChildren<Collider>(true))
            {
                if (!hasBounds)
                {
                    result = col.bounds;
                    hasBounds = true;
                }
                else
                {
                    result.Encapsulate(col.bounds);
                }
            }
        }

        return result;
    }

    private void Update()
    {
        if (!isMoving) return;

        // Tuluy-tuloy na Ping-Pong movement
        float distance = Mathf.PingPong(Time.time * moveSpeed, moveDistance);
        ApplyPose(distance);
    }

    private void ApplyPose(float distance)
    {
        Vector3 dir = moveDirection.normalized;

        if (!rollWhileMoving || rollAxis.sqrMagnitude < 0.0001f)
        {
            transform.position = startPosition + dir * distance;
            return;
        }

        // Rolling without slipping: angle = distance / radius.
        // It is based on position, so the tire automatically rolls back when it changes direction.
        float angle = (distance / resolvedRadius) * Mathf.Rad2Deg;
        Quaternion roll = Quaternion.AngleAxis(angle, rollAxis);

        transform.rotation = roll * startRotation;

        // Spin around the model's visual center, even if the pivot is off-center
        Vector3 centerPosition = startPosition + pivotToCenter + dir * distance;
        transform.position = centerPosition - (roll * pivotToCenter);
    }

    public void SetMoving(bool enable)
    {
        EnsureStartCaptured();
        isMoving = enable;

        if (!enable)
        {
            // Babalik sa orihinal na pwesto kapag hindi naka-activate ang paggalaw
            transform.position = startPosition;
            transform.rotation = startRotation;
        }
    }

    // The whole area this obstacle sweeps through, so spawners can keep targets out of its path
    public Bounds GetSweptBounds()
    {
        EnsureStartCaptured();

        Bounds swept = startBounds;
        Bounds farEnd = startBounds;
        farEnd.center += moveDirection.normalized * moveDistance;
        swept.Encapsulate(farEnd);

        return swept;
    }
}