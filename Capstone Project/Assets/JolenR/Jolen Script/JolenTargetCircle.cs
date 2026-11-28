using UnityEngine;

// The ring on the ground. Jolens must be knocked outside this line to count.
[RequireComponent(typeof(LineRenderer))]
public class JolenTargetCircle : MonoBehaviour
{
    [Header("Ring Settings")]
    [SerializeField] private int segments = 80;            // Dami ng points para maging smooth ang bilog
    [SerializeField] private float groundYOffset = 0.06f;  // Bahagyang taas mula sa sahig para 'di mag-z-fight
    [SerializeField] private Color ringColor = Color.white;
    [SerializeField] private float ringWidth = 0.12f;

    [Header("Animation Settings")]
    [SerializeField] private float pulseSpeed = 3f;        // Bilis ng pag-pulse ng kapal ng linya
    [SerializeField] private float pulseAmount = 0.25f;    // Lakas ng pag-pulse (porsyento ng kapal)

    private LineRenderer lineRenderer;

    private void Awake()
    {
        EnsureLineRenderer();
    }

    // Safe even if ShowRing() is called before Awake (object started inactive)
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
        if (lineRenderer == null) return;

        // The line thickness breathes a little; the ring size stays exact so the rule is clear
        float width = ringWidth * (1f + Mathf.Sin(Time.time * pulseSpeed) * pulseAmount);
        lineRenderer.startWidth = width;
        lineRenderer.endWidth = width;
    }

    // center = a point on the floor in the middle of the ring
    public void ShowRing(Vector3 center, float radius)
    {
        EnsureLineRenderer();

        lineRenderer.startColor = ringColor;
        lineRenderer.endColor = ringColor;

        float deltaAngle = (2f * Mathf.PI) / segments;
        float angle = 0f;

        for (int i = 0; i < segments; i++)
        {
            float x = center.x + Mathf.Cos(angle) * radius;
            float z = center.z + Mathf.Sin(angle) * radius;

            lineRenderer.SetPosition(i, new Vector3(x, center.y + groundYOffset, z));
            angle += deltaAngle;
        }

        gameObject.SetActive(true);
    }

    public void HideCircle()
    {
        gameObject.SetActive(false);
    }
}