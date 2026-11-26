using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class JolenWind : MonoBehaviour
{
    public static JolenWind Instance { get; private set; }

    public enum ArrowCorner { Center, TopLeft, TopCenter, TopRight, BottomLeft, BottomRight }

    [Header("Wind Force")]
    [Tooltip("Multiplies the level's wind strength into a real push on your shot jolen")]
    [SerializeField] private float forceScale = 1f;

    [Header("Your Wind Prefab")]
    [Tooltip("Your own wind prefab. A particle / 3D prefab is placed in the world and turned to face the wind. A UI prefab (has a RectTransform) is shown on screen and rotated like an arrow")]
    [SerializeField] private GameObject windPrefab;
    [Tooltip("World prefab only: ON = it stays around the camera so you always see it")]
    [SerializeField] private bool windPrefabFollowsCamera = true;
    [Tooltip("World prefab only: used when it does not follow the camera. Empty = the center of the circle")]
    [SerializeField] private Transform windPrefabAnchor;
    [Tooltip("World prefab only: offset from the camera / anchor")]
    [SerializeField] private Vector3 windPrefabOffset = new Vector3(0f, 2f, 0f);
    [Tooltip("Fixes a prefab that faces the wrong way. Rotates it around the vertical axis (degrees). UI prefabs: rotates the arrow")]
    [SerializeField] private float prefabRotationOffset = 0f;
    [Tooltip("World prefab only: stronger wind = more particles")]
    [SerializeField] private bool scaleParticlesWithStrength = true;

    [Header("Screen Arrow (flat arrow on the HUD)")]
    [Tooltip("ON = draws an arrow on the screen that points the way the wind pushes, as seen from your camera")]
    [SerializeField] private bool useBuiltInArrow = true;
    [Tooltip("Optional. Your own arrow picture that points UP. Leave empty to use the generated arrow")]
    [SerializeField] private Sprite arrowSprite;
    [SerializeField] private float arrowSize = 110f;
    [SerializeField] private ArrowCorner arrowCorner = ArrowCorner.Center;
    [Tooltip("Distance from the screen edge (X = sideways, Y = from top/bottom)")]
    [SerializeField] private Vector2 screenMargin = new Vector2(40f, 40f);
    [SerializeField] private Color lightWindColor = new Color(0.6f, 1f, 0.6f);
    [SerializeField] private Color strongWindColor = new Color(1f, 0.35f, 0.2f);
    [Tooltip("Wind strength that counts as the strongest (full red, biggest arrow)")]
    [SerializeField] private float strongWindStrength = 5f;
    [Tooltip("ON = stronger wind draws a bigger arrow")]
    [SerializeField] private bool scaleArrowWithStrength = true;
    [SerializeField] private bool showLabel = true;
    [SerializeField] private int labelFontSize = 26;

    [Header("Custom Wind HUD (optional, use instead of the built-in screen arrow)")]
    [Tooltip("Parent object of your own wind HUD. Hidden when there is no wind")]
    [SerializeField] private GameObject windHudRoot;
    [Tooltip("Your own arrow image that points up by default. It rotates to show where the wind pushes relative to your view")]
    [SerializeField] private RectTransform windArrow;
    [SerializeField] private TextMeshProUGUI windText;
    [SerializeField] private Camera viewCamera;

    private Vector3 windDirection = Vector3.forward;
    private float windStrength = 0f;
    private bool uiVisible = true;

    // World wind prefab
    private GameObject windInstance;
    private ParticleSystem[] windSystems;
    private float[] windBaseRates;
    private Vector3 windAnchorPoint;
    private bool hasWindAnchorPoint = false;

    // Screen HUD
    private GameObject builtInCanvas;
    private RectTransform hudRoot;
    private Image builtInArrowImage;
    private RectTransform uiPrefabArrow;
    private TextMeshProUGUI builtInLabel;
    private Texture2D generatedTexture;
    private Sprite generatedSprite;

    public bool IsActive => windStrength > 0.01f;
    public float Strength => windStrength;
    public Vector3 Direction => windDirection;

    private bool PrefabIsUI => windPrefab != null && windPrefab.GetComponent<RectTransform>() != null;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        EnsureWorldPrefab();
        EnsureHud();
        ApplyVisibility();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;

        if (windInstance != null) Destroy(windInstance);
        if (builtInCanvas != null) Destroy(builtInCanvas);
        if (generatedSprite != null) Destroy(generatedSprite);
        if (generatedTexture != null) Destroy(generatedTexture);
    }

    public void SetupForLevel(float strength, bool randomDirection, float fixedAngleDegrees)
    {
        windStrength = Mathf.Max(0f, strength);

        float angle = randomDirection ? Random.Range(0f, 360f) : fixedAngleDegrees;
        windDirection = Quaternion.Euler(0f, angle, 0f) * Vector3.forward;

        ApplyParticleIntensity();
        ApplyVisibility();
        UpdateHud();
        UpdateWorldPrefab();
    }

    public void Clear()
    {
        windStrength = 0f;
        ApplyVisibility();
    }

    // The spawner tells the wind where the center of the circle is
    public void SetWindAnchor(Vector3 floorPoint)
    {
        windAnchorPoint = floorPoint;
        hasWindAnchorPoint = true;

        ApplyVisibility();
        UpdateWorldPrefab();
    }

    // The GameManager hides the wind visuals in menus and on the win / game over screens
    public void SetUIVisible(bool visible)
    {
        uiVisible = visible;
        ApplyVisibility();
    }

    // Horizontal push applied to the jolen you shoot (as a Force, so Heavy jolens resist it more)
    public Vector3 GetWindForce()
    {
        return IsActive ? windDirection * (windStrength * forceScale) : Vector3.zero;
    }

    private void LateUpdate()
    {
        if (!IsActive || !uiVisible) return;

        UpdateWorldPrefab();
        UpdateHud();
    }

    private void ApplyVisibility()
    {
        bool show = uiVisible && IsActive;

        if (builtInCanvas != null) builtInCanvas.SetActive(show);
        if (windHudRoot != null) windHudRoot.SetActive(IsActive);

        if (windInstance != null)
        {
            bool hasPosition = windPrefabFollowsCamera || windPrefabAnchor != null || hasWindAnchorPoint;
            windInstance.SetActive(show && hasPosition);
        }
    }

    // ---------------------------------------------------------------
    //  YOUR WIND PREFAB (particles / 3D): placed in the world, facing the wind
    // ---------------------------------------------------------------
    private void EnsureWorldPrefab()
    {
        if (windPrefab == null || PrefabIsUI || windInstance != null) return;

        windInstance = Instantiate(windPrefab);
        windInstance.name = "WindEffect";

        windSystems = windInstance.GetComponentsInChildren<ParticleSystem>(true);
        windBaseRates = new float[windSystems.Length];
        for (int i = 0; i < windSystems.Length; i++)
        {
            windBaseRates[i] = windSystems[i].emission.rateOverTimeMultiplier;
        }

        windInstance.SetActive(false);
    }

    private void ApplyParticleIntensity()
    {
        if (windSystems == null || !scaleParticlesWithStrength) return;

        float strength01 = Mathf.Clamp01(windStrength / Mathf.Max(0.01f, strongWindStrength));
        float factor = Mathf.Lerp(0.5f, 1.5f, strength01);

        for (int i = 0; i < windSystems.Length; i++)
        {
            if (windSystems[i] == null) continue;

            ParticleSystem.EmissionModule emission = windSystems[i].emission;
            emission.rateOverTimeMultiplier = windBaseRates[i] * factor;
        }
    }

    private void UpdateWorldPrefab()
    {
        if (windInstance == null || !windInstance.activeSelf) return;

        Vector3 basePoint;

        if (windPrefabFollowsCamera)
        {
            Camera cam = (viewCamera != null) ? viewCamera : Camera.main;
            basePoint = (cam != null) ? cam.transform.position : transform.position;
        }
        else
        {
            basePoint = (windPrefabAnchor != null) ? windPrefabAnchor.position : windAnchorPoint;
        }

        // The prefab's forward (+Z) points the way the wind blows
        Quaternion rotation = Quaternion.LookRotation(windDirection, Vector3.up) * Quaternion.Euler(0f, prefabRotationOffset, 0f);
        windInstance.transform.SetPositionAndRotation(basePoint + windPrefabOffset, rotation);
    }

    // ---------------------------------------------------------------
    //  SCREEN HUD
    // ---------------------------------------------------------------
    private RectTransform ActiveArrow
    {
        get
        {
            if (windArrow != null) return windArrow;
            if (uiPrefabArrow != null) return uiPrefabArrow;
            return (builtInArrowImage != null) ? builtInArrowImage.rectTransform : null;
        }
    }

    // Angle between where the camera looks and where the wind blows (positive = wind pushes to the right)
    private float GetWindAngleFromCamera(Camera cam)
    {
        Vector3 forward = cam.transform.forward;
        forward.y = 0f;

        // Looking (almost) straight down, e.g. the map overview: use the top of the screen as "forward"
        if (forward.sqrMagnitude < 0.04f)
        {
            forward = cam.transform.up;
            forward.y = 0f;
        }

        if (forward.sqrMagnitude < 0.0001f) return 0f;

        return Vector3.SignedAngle(forward.normalized, windDirection, Vector3.up);
    }

    private void UpdateHud()
    {
        string strengthLabel = windStrength < 1.5f ? "Light" : (windStrength < 3.5f ? "Moderate" : "Strong");
        string text = IsActive ? $"Wind: {strengthLabel} ({windStrength:F1})" : "Wind: Calm";

        if (windText != null) windText.text = text;
        if (builtInLabel != null) builtInLabel.text = text;

        RectTransform arrow = ActiveArrow;
        if (arrow == null) return;

        float strength01 = Mathf.Clamp01(windStrength / Mathf.Max(0.01f, strongWindStrength));

        Camera cam = (viewCamera != null) ? viewCamera : Camera.main;
        if (cam != null)
        {
            float angle = GetWindAngleFromCamera(cam);
            arrow.localEulerAngles = new Vector3(0f, 0f, -angle + prefabRotationOffset);
        }

        // Built-in arrow only: color and size follow the strength
        if (builtInArrowImage != null)
        {
            builtInArrowImage.color = Color.Lerp(lightWindColor, strongWindColor, strength01);

            float scale = scaleArrowWithStrength ? Mathf.Lerp(0.7f, 1.2f, strength01) : 1f;
            arrow.localScale = Vector3.one * scale;
        }
    }

    private void EnsureHud()
    {
        if (builtInCanvas != null) return;
        if (windArrow != null) return; // you use your own HUD

        bool wantUiPrefab = PrefabIsUI;
        if (!useBuiltInArrow && !wantUiPrefab) return;

        builtInCanvas = new GameObject("JolenWindCanvas");
        builtInCanvas.transform.SetParent(transform, false);

        Canvas canvas = builtInCanvas.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 15;

        CanvasScaler scaler = builtInCanvas.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        float labelHeight = showLabel ? labelFontSize * 1.6f : 0f;

        GameObject rootObj = new GameObject("WindHud", typeof(RectTransform));
        rootObj.transform.SetParent(builtInCanvas.transform, false);

        hudRoot = rootObj.GetComponent<RectTransform>();
        Vector2 anchor;
        Vector2 position;

        switch (arrowCorner)
        {
            case ArrowCorner.TopLeft:
                anchor = new Vector2(0f, 1f);
                position = new Vector2(screenMargin.x, -screenMargin.y);
                break;
            case ArrowCorner.TopCenter:
                anchor = new Vector2(0.5f, 1f);
                position = new Vector2(0f, -screenMargin.y);
                break;
            case ArrowCorner.TopRight:
                anchor = new Vector2(1f, 1f);
                position = new Vector2(-screenMargin.x, -screenMargin.y);
                break;
            case ArrowCorner.BottomLeft:
                anchor = new Vector2(0f, 0f);
                position = new Vector2(screenMargin.x, screenMargin.y);
                break;
            case ArrowCorner.BottomRight:
                anchor = new Vector2(1f, 0f);
                position = new Vector2(-screenMargin.x, screenMargin.y);
                break;
            default: // Center of the screen
                anchor = new Vector2(0.5f, 0.5f);
                position = Vector2.zero;
                break;
        }

        hudRoot.anchorMin = anchor;
        hudRoot.anchorMax = anchor;
        hudRoot.pivot = anchor;
        hudRoot.anchoredPosition = position;
        hudRoot.sizeDelta = new Vector2(Mathf.Max(arrowSize * 1.3f, 260f), arrowSize * 1.25f + labelHeight);

        if (wantUiPrefab)
        {
            // Your own UI prefab acts as the arrow: it is rotated to face the wind
            GameObject instance = Instantiate(windPrefab, hudRoot);
            instance.name = "WindPrefabArrow";

            uiPrefabArrow = instance.GetComponent<RectTransform>();
            uiPrefabArrow.anchorMin = new Vector2(0.5f, 1f);
            uiPrefabArrow.anchorMax = new Vector2(0.5f, 1f);
            uiPrefabArrow.pivot = new Vector2(0.5f, 0.5f);
            uiPrefabArrow.anchoredPosition = new Vector2(0f, -arrowSize * 0.65f);
        }
        else
        {
            GameObject arrowObj = new GameObject("Arrow", typeof(RectTransform), typeof(Image));
            arrowObj.transform.SetParent(hudRoot, false);

            RectTransform arrowRt = arrowObj.GetComponent<RectTransform>();
            arrowRt.anchorMin = new Vector2(0.5f, 1f);
            arrowRt.anchorMax = new Vector2(0.5f, 1f);
            arrowRt.pivot = new Vector2(0.5f, 0.5f);
            arrowRt.sizeDelta = new Vector2(arrowSize, arrowSize);
            arrowRt.anchoredPosition = new Vector2(0f, -arrowSize * 0.65f);

            builtInArrowImage = arrowObj.GetComponent<Image>();
            builtInArrowImage.sprite = (arrowSprite != null) ? arrowSprite : GetGeneratedArrowSprite();
            builtInArrowImage.preserveAspect = true;
            builtInArrowImage.raycastTarget = false;

            Outline outline = arrowObj.AddComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.85f);
            outline.effectDistance = new Vector2(3f, -3f);
        }

        // The text under the arrow
        if (showLabel && windText == null)
        {
            GameObject labelObj = new GameObject("Label", typeof(RectTransform));
            labelObj.transform.SetParent(hudRoot, false);

            RectTransform labelRt = labelObj.GetComponent<RectTransform>();
            labelRt.anchorMin = new Vector2(0f, 0f);
            labelRt.anchorMax = new Vector2(1f, 0f);
            labelRt.pivot = new Vector2(0.5f, 0f);
            labelRt.sizeDelta = new Vector2(0f, labelHeight);
            labelRt.anchoredPosition = Vector2.zero;

            builtInLabel = labelObj.AddComponent<TextMeshProUGUI>();
            builtInLabel.alignment = TextAlignmentOptions.Center;
            builtInLabel.fontSize = labelFontSize;
            builtInLabel.fontStyle = FontStyles.Bold;
            builtInLabel.color = Color.white;
            builtInLabel.outlineWidth = 0.25f;
            builtInLabel.outlineColor = new Color32(0, 0, 0, 255);
            builtInLabel.raycastTarget = false;
        }
    }

    // A simple white arrow that points up, drawn in code so you don't need any picture
    private Sprite GetGeneratedArrowSprite()
    {
        if (generatedSprite != null) return generatedSprite;

        const int size = 128;
        generatedTexture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        generatedTexture.filterMode = FilterMode.Bilinear;
        generatedTexture.wrapMode = TextureWrapMode.Clamp;

        Color clear = new Color(1f, 1f, 1f, 0f);
        Color[] pixels = new Color[size * size];

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                bool inShaft = x >= 50 && x <= 78 && y >= 8 && y <= 74;

                bool inHead = false;
                if (y >= 70 && y <= 122)
                {
                    float t = (y - 70f) / (122f - 70f);
                    float halfWidth = Mathf.Lerp(46f, 0f, t);
                    inHead = Mathf.Abs(x - 63.5f) <= halfWidth;
                }

                pixels[y * size + x] = (inShaft || inHead) ? Color.white : clear;
            }
        }

        generatedTexture.SetPixels(pixels);
        generatedTexture.Apply();

        generatedSprite = Sprite.Create(generatedTexture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
        return generatedSprite;
    }
}