using UnityEngine;

public class WindArrowPulse : MonoBehaviour
{
    [Header("Breathing Scale (Lumiliit at Lumalaki)")]
    [Tooltip("Bilis ng pulse animation ng arrow.")]
    public float pulseSpeed = 4f;
    [Tooltip("Pinakamaliit na scale (hal. 0.9 = 90% ng original size).")]
    [Range(0.5f, 1f)]
    public float minScaleMultiplier = 0.9f;
    [Tooltip("Pinakamalaking scale (hal. 1.12 = 112% ng original size).")]
    [Range(1f, 1.5f)]
    public float maxScaleMultiplier = 1.12f;

    [Header("Subtle Wind Sway (Optional Galaw)")]
    [Tooltip("Bahagyang nagpapagalaw sa arrow paharap-paatras sa direksyon kung saan ito nakaturo.")]
    public bool enableWindNudge = true;
    public float nudgeDistance = 4f;
    [Tooltip("Naka-check dahil nakaturo pakaliwa ang default arrow sprite mo.")]
    public bool defaultPointsLeft = true;

    private RectTransform rectTransform;
    private Vector3 baseScaleMagnitude;
    private Vector2 baseAnchoredPos;
    private bool initialized = false;

    void Awake()
    {
        CacheDefaults();
    }

    void OnEnable()
    {
        CacheDefaults();
    }

    void OnDisable()
    {
        if (!initialized) return;

        Vector3 currentScale = transform.localScale;
        float signX = currentScale.x < 0f ? -1f : 1f;
        float signY = currentScale.y < 0f ? -1f : 1f;
        float signZ = currentScale.z < 0f ? -1f : 1f;

        transform.localScale = new Vector3(
            baseScaleMagnitude.x * signX,
            baseScaleMagnitude.y * signY,
            baseScaleMagnitude.z * signZ
        );

        if (rectTransform != null)
            rectTransform.anchoredPosition = baseAnchoredPos;
    }

    void CacheDefaults()
    {
        if (initialized) return;

        rectTransform = GetComponent<RectTransform>();
        Vector3 s = transform.localScale;
        baseScaleMagnitude = new Vector3(
            Mathf.Max(0.001f, Mathf.Abs(s.x)),
            Mathf.Max(0.001f, Mathf.Abs(s.y)),
            Mathf.Max(0.001f, Mathf.Abs(s.z))
        );

        if (rectTransform != null)
            baseAnchoredPos = rectTransform.anchoredPosition;

        initialized = true;
    }

    void LateUpdate()
    {
        if (!initialized) CacheDefaults();

        float wave = (Mathf.Sin(Time.unscaledTime * pulseSpeed) + 1f) * 0.5f;
        float mult = Mathf.Lerp(minScaleMultiplier, maxScaleMultiplier, wave);

        // Iniingatan ang -1/+1 sign kung ini-flip ng wind script ang arrow pakaliwa o pakanan
        Vector3 currentScale = transform.localScale;
        float signX = currentScale.x < 0f ? -1f : 1f;
        float signY = currentScale.y < 0f ? -1f : 1f;
        float signZ = currentScale.z < 0f ? -1f : 1f;

        transform.localScale = new Vector3(
            baseScaleMagnitude.x * mult * signX,
            baseScaleMagnitude.y * mult * signY,
            baseScaleMagnitude.z * mult * signZ
        );

        if (enableWindNudge && rectTransform != null)
        {
            Vector3 localDir = defaultPointsLeft ? Vector3.left : Vector3.right;
            Vector3 rotatedDir = transform.localRotation * localDir;
            Vector2 swayDir = new Vector2(rotatedDir.x * signX, rotatedDir.y * signY);
            float swayWave = Mathf.Sin(Time.unscaledTime * pulseSpeed);

            rectTransform.anchoredPosition = baseAnchoredPos + (swayDir * (swayWave * nudgeDistance));
        }
    }
}