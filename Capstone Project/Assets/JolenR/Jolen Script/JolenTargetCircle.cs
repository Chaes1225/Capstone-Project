using UnityEngine;

[RequireComponent(typeof(LineRenderer))]
public class JolenTargetCircle : MonoBehaviour
{
    [Header("Circle Settings")]
    [SerializeField] private int segments = 50;           // Dami ng points para maging smooth ang bilog
    [SerializeField] private float radius = 0.8f;          // Laki ng bilog sa paligid ng Jolen
    [SerializeField] private float groundYOffset = 0.05f;  // Bahagyang taas mula sa sahig para 'di mag-z-fight

    [Header("Animation Settings")]
    [SerializeField] private float pulseSpeed = 4f;        // Bilis ng pag-pulse/paglaki-pagliit
    [SerializeField] private float pulseAmount = 0.15f;     // Lakas ng pag-pulse

    private LineRenderer lineRenderer;
    private Transform currentTargetTransform;
    private Collider currentTargetCollider;

    private void Awake()
    {
        EnsureLineRenderer();
    }

    // Safe even if TrackTarget() is called before Awake (object started inactive)
    private void EnsureLineRenderer()
    {
        if (lineRenderer == null)
        {
            lineRenderer = GetComponent<LineRenderer>();
        }

        lineRenderer.useWorldSpace = true;
        lineRenderer.loop = true;
        lineRenderer.positionCount = segments;
    }

    private void Update()
    {
        if (currentTargetTransform == null)
        {
            gameObject.SetActive(false);
            return;
        }

        DrawCircle();
    }

    public void TrackTarget(Transform targetTransform, Color circleColor)
    {
        if (targetTransform == null)
        {
            gameObject.SetActive(false);
            return;
        }

        EnsureLineRenderer();

        currentTargetTransform = targetTransform;
        currentTargetCollider = targetTransform.GetComponentInChildren<Collider>();

        // Baguhin ang kulay ng ring base sa kulay ng target Jolen
        lineRenderer.startColor = circleColor;
        lineRenderer.endColor = circleColor;

        gameObject.SetActive(true);
    }

    public void HideCircle()
    {
        currentTargetTransform = null;
        currentTargetCollider = null;
        gameObject.SetActive(false);
    }

    private void DrawCircle()
    {
        Vector3 center = currentTargetTransform.position;

        // Sit the ring at the bottom of the target (the floor), not at the target's center
        float baseY = (currentTargetCollider != null) ? currentTargetCollider.bounds.min.y : center.y;
        center.y = baseY + groundYOffset;

        // Dynamic radius na may pulse animation
        float currentRadius = radius + (Mathf.Sin(Time.time * pulseSpeed) * pulseAmount);

        float deltaAngle = (2f * Mathf.PI) / segments;
        float angle = 0f;

        for (int i = 0; i < segments; i++)
        {
            float x = center.x + Mathf.Cos(angle) * currentRadius;
            float z = center.z + Mathf.Sin(angle) * currentRadius;

            lineRenderer.SetPosition(i, new Vector3(x, center.y, z));
            angle += deltaAngle;
        }
    }
}