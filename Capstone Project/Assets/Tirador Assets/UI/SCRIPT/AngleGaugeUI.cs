using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The aim-angle gauge: a curved bar next to the player with a moving marker and the angle as a number.
/// It only shows while the player holds the pull (aiming), and fades away after the shot.
/// It replaces the old angle text at the bottom of the screen.
///
/// Everything is a normal object in the HUD canvas, so you can move and resize it in the Scene window (the Rect Tool) or in the Inspector.
/// While the game is NOT playing the gauge is always visible, showing 'Preview Angle', so you can place it. At play time it hides itself.
/// Build it with:  Tools > Tirador > Add Angle Gauge
/// </summary>
[ExecuteAlways]
[RequireComponent(typeof(CanvasGroup))]
public class AngleGaugeUI : MonoBehaviour
{
    [Header("Parts (set by the builder)")]
    [SerializeField] private Image arcBackground;
    [SerializeField] private Image arcFill;
    [SerializeField] private RectTransform marker;
    [SerializeField] private RectTransform zeroTick;
    [SerializeField] private TextMeshProUGUI angleLabel;

    [Header("Angle Range")]
    [Tooltip("The angle at the LOW end of the curve (degrees, negative = aiming down).")]
    [SerializeField] private float minAngle = -30f;
    [Tooltip("The angle at the HIGH end of the curve (degrees, positive = aiming up).")]
    [SerializeField] private float maxAngle = 60f;

    [Header("Look")]
    [SerializeField] private Color backgroundColor = new Color(0f, 0f, 0f, 0.45f);
    [SerializeField] private Color fillColor = new Color(0.95f, 0.90f, 0.82f, 1f);
    [SerializeField] private Color markerColor = new Color(0.55f, 1f, 0.35f, 1f);
    [Tooltip("Where the marker sits across the width of the curve: 0 = inner edge, 1 = outer edge.")]
    [SerializeField, Range(0f, 1f)] private float markerOnBand = 0.5f;
    [Tooltip("The curve is a ring cut out of its picture. This is the ring's inner size compared to the outer size (0.86 for the picture the builder makes).")]
    [SerializeField, Range(0.3f, 0.98f)] private float ringInnerRatio = 0.86f;
    [Tooltip("The text after the number. The chalk font has no degree sign, so 'deg' is safe.")]
    [SerializeField] private string unitText = " deg";
    [Tooltip("Show a plus sign for angles above level.")]
    [SerializeField] private bool showPlusSign = false;

    [Header("Behaviour")]
    [Tooltip("How fast the gauge fades in and out (1 = a second).")]
    [SerializeField] private float fadeSpeed = 8f;
    [Tooltip("How quickly the marker follows the aim. Higher = snappier.")]
    [SerializeField] private float followSpeed = 18f;

    [Header("Preview (not playing)")]
    [Tooltip("The angle shown while the game is not playing, so you can see and place the gauge in the Scene window.")]
    [SerializeField] private float previewAngle = 20f;

    private CanvasGroup group;
    private PlayerShoot shooter;
    private float shooterSearch;
    private float shownAngle;

    private void Awake()
    {
        group = GetComponent<CanvasGroup>();
        if (Application.isPlaying) group.alpha = 0f;
    }

    private void OnEnable()
    {
        if (group == null) group = GetComponent<CanvasGroup>();
        shownAngle = Application.isPlaying ? 0f : previewAngle;
        Apply(shownAngle);
    }

    private void OnValidate()
    {
        if (!Application.isPlaying)
        {
            if (group == null) group = GetComponent<CanvasGroup>();
            Apply(previewAngle);
        }
    }

    private void Update()
    {
        if (group == null) group = GetComponent<CanvasGroup>();

        if (!Application.isPlaying)
        {
            group.alpha = 1f;
            Apply(previewAngle);
            return;
        }

        if (shooter == null)
        {
            shooterSearch -= Time.unscaledDeltaTime;
            if (shooterSearch <= 0f)
            {
                shooter = FindObjectOfType<PlayerShoot>();
                shooterSearch = 1f;
            }
        }

        bool show = shooter != null && shooter.IsPulling && Time.timeScale > 0f;
        group.alpha = Mathf.MoveTowards(group.alpha, show ? 1f : 0f, fadeSpeed * Time.unscaledDeltaTime);
        if (group.alpha <= 0.001f) return;

        float target = shooter != null ? shooter.CurrentAimAngle : 0f;
        if (show) shownAngle = Mathf.Lerp(shownAngle, target, 1f - Mathf.Exp(-followSpeed * Time.unscaledDeltaTime));
        Apply(shownAngle);
    }

    // Draws the curve, the marker and the number for this angle
    private void Apply(float angle)
    {
        float lo = Mathf.Min(minAngle, maxAngle - 1f);
        float hi = Mathf.Max(maxAngle, lo + 1f);
        float clamped = Mathf.Clamp(angle, lo, hi);
        float span = hi - lo;
        float t = (clamped - lo) / span;

        // The curve: a ring picture filled round like a clock. Turned so that it starts at the low angle.
        if (arcBackground != null)
        {
            arcBackground.color = backgroundColor;
            SetupArc(arcBackground, span / 360f, lo);
        }
        if (arcFill != null)
        {
            arcFill.color = fillColor;
            SetupArc(arcFill, t * span / 360f, lo);
        }

        // The marker rides on the curve
        float outer = 0.5f * (arcBackground != null ? Mathf.Min(arcBackground.rectTransform.rect.width, arcBackground.rectTransform.rect.height) : 200f);
        float radius = outer * Mathf.Lerp(ringInnerRatio, 1f, markerOnBand);
        if (marker != null)
        {
            float rad = clamped * Mathf.Deg2Rad;
            marker.anchoredPosition = CenterOffset() + new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)) * radius;
            marker.localRotation = Quaternion.Euler(0f, 0f, clamped);
            Image mi = marker.GetComponent<Image>();
            if (mi != null) mi.color = markerColor;
        }

        // A small tick at level (0 degrees), if the curve passes through it
        if (zeroTick != null)
        {
            bool has = lo <= 0f && hi >= 0f;
            zeroTick.gameObject.SetActive(has);
            if (has)
            {
                zeroTick.anchoredPosition = CenterOffset() + new Vector2(outer * 1.08f, 0f);
                zeroTick.localRotation = Quaternion.identity;
            }
        }

        if (angleLabel != null)
        {
            int whole = Mathf.RoundToInt(angle);
            string sign = (showPlusSign && whole > 0) ? "+" : "";
            angleLabel.text = sign + whole + unitText;
        }
    }

    // The middle of the curve's circle, in the gauge's own space (the curve pictures are centered on it)
    private Vector2 CenterOffset()
    {
        return arcBackground != null ? arcBackground.rectTransform.anchoredPosition : Vector2.zero;
    }

    private static void SetupArc(Image img, float fillAmount, float startAngle)
    {
        img.type = Image.Type.Filled;
        img.fillMethod = Image.FillMethod.Radial360;
        img.fillOrigin = (int)Image.Origin360.Right;   // starts at 3 o'clock...
        img.fillClockwise = false;                      // ...and fills upward
        img.fillAmount = Mathf.Clamp01(fillAmount);
        img.raycastTarget = false;
        img.rectTransform.localRotation = Quaternion.Euler(0f, 0f, startAngle);
    }
}