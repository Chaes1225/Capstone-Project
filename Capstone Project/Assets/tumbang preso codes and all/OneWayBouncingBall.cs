using UnityEngine;

public class OneWayBouncingBall : MonoBehaviour
{
    public enum Direction
    {
        LeftToRight,   // Kaliwa papuntang kanan
        RightToLeft    // Kanan papuntang kaliwa
    }

    public enum EndBehavior
    {
        Loop,     // Pagdating sa dulo, babalik sa simula (teleport) at uulitin sa parehong direksyon
        Stop,     // Titigil sa dulo
        Destroy   // Mawawala sa dulo
    }

    [Header("One-Way Movement")]
    public Direction direction = Direction.LeftToRight;   // Piliin dito kung pa-kanan o pa-kaliwa
    public float travelDistance = 10f;                    // Gaano kalayo ang tatakbuhin
    public float moveSpeed = 3f;
    public float startDelay = 0f;                         // Hintay bago magsimula (segundo)
    public EndBehavior atEnd = EndBehavior.Loop;

    [Header("Bounce")]
    public float bounceHeight = 1.5f;
    public float bounceSpeed = 1f;            // Ilang talbog bawat segundo
    public float groundOffset = 0f;

    [Header("Ground Snap")]
    public bool snapToGround = true;
    public LayerMask groundLayer = ~0;

    private Vector3 startPos;
    private Rigidbody rb;
    private float traveled;
    private float timer;
    private bool finished;

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        if (rb != null) rb.isKinematic = true;

        startPos = transform.position;
        if (snapToGround) SnapToGround();
    }

    Vector3 GetDirectionVector()
    {
        // World X axis: +X = kanan, -X = kaliwa
        return direction == Direction.LeftToRight ? Vector3.right : Vector3.left;
    }

    void SnapToGround()
    {
        Collider col = GetComponent<Collider>();
        float halfHeight = col != null ? col.bounds.extents.y : 0.5f;

        Vector3 origin = startPos + Vector3.up * 50f;
        RaycastHit[] hits = Physics.RaycastAll(origin, Vector3.down, 200f, groundLayer, QueryTriggerInteraction.Ignore);

        float bestDist = float.MaxValue;
        bool found = false;
        Vector3 groundPoint = Vector3.zero;

        foreach (var h in hits)
        {
            if (h.collider.transform == transform || h.collider.transform.IsChildOf(transform)) continue;

            if (h.point.y <= startPos.y + halfHeight + 0.01f)
            {
                float d = startPos.y - h.point.y;
                if (d < bestDist)
                {
                    bestDist = d;
                    groundPoint = h.point;
                    found = true;
                }
            }
        }

        if (found) startPos.y = groundPoint.y + halfHeight;
    }

    void FixedUpdate()
    {
        timer += Time.fixedDeltaTime;
        if (timer < startDelay) return;

        float bounce = 0f;

        if (!finished)
        {
            traveled += moveSpeed * Time.fixedDeltaTime;

            if (traveled >= travelDistance)
            {
                switch (atEnd)
                {
                    case EndBehavior.Loop:
                        traveled = 0f;
                        break;
                    case EndBehavior.Stop:
                        traveled = travelDistance;
                        finished = true;
                        break;
                    case EndBehavior.Destroy:
                        Destroy(gameObject);
                        return;
                }
            }

            // Parabolang talbog: eksaktong 0 sa floor
            float phase = Mathf.Repeat((timer - startDelay) * bounceSpeed, 1f);
            bounce = 4f * phase * (1f - phase) * bounceHeight;
        }

        Vector3 target = startPos + GetDirectionVector() * traveled + Vector3.up * (bounce + groundOffset);

        if (rb != null) rb.MovePosition(target);
        else transform.position = target;
    }

    // Guhit sa Scene view para makita ang daanan ng bola kapag naka-select
    void OnDrawGizmosSelected()
    {
        Vector3 from = Application.isPlaying ? startPos : transform.position;
        Vector3 dir = direction == Direction.LeftToRight ? Vector3.right : Vector3.left;
        Gizmos.color = Color.cyan;
        Gizmos.DrawLine(from, from + dir * travelDistance);
        Gizmos.DrawWireSphere(from + dir * travelDistance, 0.3f);
    }
}