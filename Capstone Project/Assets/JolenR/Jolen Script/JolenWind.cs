using UnityEngine;
using TMPro;

public class JolenWind : MonoBehaviour
{
    public static JolenWind Instance { get; private set; }

    [Header("Wind Force")]
    [Tooltip("Multiplies the level's wind strength into a real push on moving jolens")]
    [SerializeField] private float forceScale = 1f;

    [Header("Optional Wind HUD")]
    [Tooltip("Parent object of the wind HUD. Hidden when there is no wind")]
    [SerializeField] private GameObject windHudRoot;
    [Tooltip("An arrow image that points up by default. It rotates to show where the wind pushes relative to your view")]
    [SerializeField] private RectTransform windArrow;
    [SerializeField] private TextMeshProUGUI windText;
    [SerializeField] private Camera viewCamera;

    private Vector3 windDirection = Vector3.forward;
    private float windStrength = 0f;

    public bool IsActive => windStrength > 0.01f;
    public float Strength => windStrength;
    public Vector3 Direction => windDirection;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    public void SetupForLevel(float strength, bool randomDirection, float fixedAngleDegrees)
    {
        windStrength = Mathf.Max(0f, strength);

        float angle = randomDirection ? Random.Range(0f, 360f) : fixedAngleDegrees;
        windDirection = Quaternion.Euler(0f, angle, 0f) * Vector3.forward;

        if (windHudRoot != null) windHudRoot.SetActive(IsActive);
        UpdateHud();
    }

    public void Clear()
    {
        windStrength = 0f;
        if (windHudRoot != null) windHudRoot.SetActive(false);
    }

    // Horizontal push applied to moving jolens (as a Force, so Heavy jolens resist it more)
    public Vector3 GetWindForce()
    {
        return IsActive ? windDirection * (windStrength * forceScale) : Vector3.zero;
    }

    private void LateUpdate()
    {
        if (IsActive) UpdateHud();
    }

    private void UpdateHud()
    {
        if (windText != null)
        {
            string label = windStrength < 1.5f ? "Light" : (windStrength < 3.5f ? "Moderate" : "Strong");
            windText.text = IsActive ? $"Wind: {label} ({windStrength:F1})" : "Wind: Calm";
        }

        if (windArrow != null)
        {
            Camera cam = (viewCamera != null) ? viewCamera : Camera.main;
            if (cam == null) return;

            Vector3 camForward = cam.transform.forward;
            camForward.y = 0f;
            if (camForward.sqrMagnitude < 0.0001f) return;

            // Angle of the wind relative to where you are looking (positive = pushes to your right)
            float angle = Vector3.SignedAngle(camForward.normalized, windDirection, Vector3.up);
            windArrow.localEulerAngles = new Vector3(0f, 0f, -angle);
        }
    }
}