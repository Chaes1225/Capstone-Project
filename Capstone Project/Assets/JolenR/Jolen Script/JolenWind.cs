using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class JolenWind : MonoBehaviour
{
    public static JolenWind Instance { get; private set; }

    [Header("Built-In Wind Arrow HUD (Top Center)")]
    [SerializeField] private bool useBuiltInUI = true;
    [Tooltip("Assign your TextMeshPro Font Asset here to change the wind text font")]
    [SerializeField] private TMP_FontAsset windLabelFont;
    [SerializeField] private float windLabelFontSize = 26f;
    [SerializeField] private Vector2 hudAnchoredPosition = new Vector2(0f, -16f);
    [SerializeField] private Vector2 arrowSize = new Vector2(145f, 68f);
    [SerializeField] private bool showDarkBackdrop = true;
    [SerializeField] private Color backdropColor = new Color(0.05f, 0.07f, 0.12f, 0.68f);
    [Tooltip("Optional custom arrow sprite drawn pointing RIGHT at 0 degrees. Leave empty to auto-generate a high-contrast outlined arrow.")]
    [SerializeField] private Sprite customArrowSprite;
    [SerializeField] private float spriteAngleOffset = 0f;

    [Header("Wind Colors & Motion")]
    [SerializeField] private Color calmColor = new Color(0.85f, 0.85f, 0.85f, 0.7f);
    [SerializeField] private Color lightWindColor = new Color(0.15f, 0.92f, 1f, 1f);
    [SerializeField] private Color strongWindColor = new Color(1f, 0.35f, 0.1f, 1f);
    [SerializeField] private float strongWindReference = 3.0f;
    [SerializeField] private float swayAmplitude = 5f;
    [SerializeField] private float swaySpeed = 4f;

    [Header("Optional Custom UI References")]
    [SerializeField] private RectTransform customArrowRect;
    [SerializeField] private TextMeshProUGUI customWindLabel;
    [SerializeField] private Camera referenceCamera;

    private Vector3 windBlowDirection = Vector3.zero;
    private float currentStrength = 0f;
    private bool isActive = false;
    private bool uiVisible = true;

    private GameObject builtInCanvas;
    private RectTransform builtInContainerRect;
    private RectTransform builtInArrowRect;
    private Image builtInArrowImage;
    private TextMeshProUGUI builtInLabel;
    private Texture2D generatedTexture;
    private Sprite generatedSprite;

    public bool IsActive => isActive && currentStrength > 0.001f;
    public float CurrentStrength => currentStrength;
    public RectTransform IndicatorRect => (customWindLabel != null) ? customWindLabel.rectTransform : builtInContainerRect;

    // Direction the wind pushes the jolen
    public Vector3 WindBlowDirection => IsActive ? windBlowDirection : Vector3.zero;

    // Direction where the wind is coming FROM (opposite of blow direction)
    public Vector3 WindSourceDirection => IsActive ? -windBlowDirection : Vector3.zero;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;

        if (referenceCamera == null)
        {
            referenceCamera = Camera.main;
        }

        if (useBuiltInUI)
        {
            EnsureBuiltInUI();
        }

        RefreshVisuals();
    }

    private void OnDestroy()
    {
        if (builtInCanvas != null) Destroy(builtInCanvas);
        if (generatedSprite != null) Destroy(generatedSprite);
        if (generatedTexture != null) Destroy(generatedTexture);
    }

    private void LateUpdate()
    {
        if (!uiVisible) return;

        if (referenceCamera == null)
        {
            referenceCamera = Camera.main;
        }

        UpdateArrowOrientation();
    }

    // ---------------------------------------------------------------
    //  LEVEL & ANCHOR SETUP (kept compatible with TargetSpawnJer)
    // ---------------------------------------------------------------
    public void SetupForLevel(JolenLevelData levelData)
    {
        SetWind(levelData);
    }

    public void SetupForLevel(float strength, JolenWindSide side)
    {
        SetWind(strength, side);
    }

    public void SetupForLevel(float strength, Vector3 blowDirection)
    {
        SetWindVector(blowDirection, strength);
    }

    // No-op anchor methods so TargetSpawnJer compiles cleanly without spawning an arrow under the circle
    public void SetWindAnchor(Vector3 anchorWorldPosition) { }
    public void SetWindAnchor(Vector3 anchorWorldPosition, float radiusOffset) { }
    public void SetWindAnchor(Transform anchor) { }

    // ---------------------------------------------------------------
    //  WIND CONFIGURATION
    // ---------------------------------------------------------------
    public void SetWind(JolenLevelData levelData)
    {
        if (levelData == null)
        {
            Clear();
            return;
        }

        SetWind(levelData.windStrength, levelData.windSide);
    }

    public void SetupWind(JolenLevelData levelData) => SetWind(levelData);
    public void SetupWind(float strength, JolenWindSide side) => SetWind(strength, side);

    public void SetWind(float strength, JolenWindSide side)
    {
        currentStrength = Mathf.Max(0f, strength);

        if (currentStrength <= 0.001f)
        {
            windBlowDirection = Vector3.zero;
            isActive = false;
            RefreshVisuals();
            return;
        }

        JolenWindSide resolvedSide = side;
        if (resolvedSide == JolenWindSide.Random)
        {
            resolvedSide = (Random.value < 0.5f) ? JolenWindSide.Left : JolenWindSide.Right;
        }

        // JolenWindSide defines where the wind blows; source is the opposite side
        windBlowDirection = (resolvedSide == JolenWindSide.Left) ? Vector3.left : Vector3.right;
        isActive = true;

        RefreshVisuals();
    }

    public void SetWindVector(Vector3 blowDirection, float strength)
    {
        currentStrength = Mathf.Max(0f, strength);
        blowDirection.y = 0f;

        if (currentStrength <= 0.001f || blowDirection.sqrMagnitude < 0.0001f)
        {
            windBlowDirection = Vector3.zero;
            isActive = false;
        }
        else
        {
            windBlowDirection = blowDirection.normalized;
            isActive = true;
        }

        RefreshVisuals();
    }

    public Vector3 GetWindForce()
    {
        return IsActive ? windBlowDirection * currentStrength : Vector3.zero;
    }

    public void Clear()
    {
        currentStrength = 0f;
        windBlowDirection = Vector3.zero;
        isActive = false;
        RefreshVisuals();
    }

    public void SetUIVisible(bool visible)
    {
        uiVisible = visible;
        if (builtInCanvas != null)
        {
            builtInCanvas.SetActive(visible);
        }
        if (customArrowRect != null)
        {
            customArrowRect.gameObject.SetActive(visible && IsActive);
        }
        if (customWindLabel != null)
        {
            customWindLabel.gameObject.SetActive(visible);
        }
    }

    // ---------------------------------------------------------------
    //  VISUALS & ORIENTATION (points toward where wind comes from)
    // ---------------------------------------------------------------
    private void RefreshVisuals()
    {
        float t = Mathf.Clamp01(currentStrength / Mathf.Max(0.1f, strongWindReference));
        Color activeColor = IsActive ? Color.Lerp(lightWindColor, strongWindColor, t) : calmColor;

        string statusText = GetWindOriginDescription();

        if (builtInContainerRect != null)
        {
            builtInContainerRect.anchoredPosition = hudAnchoredPosition;
        }

        if (builtInArrowImage != null)
        {
            builtInArrowImage.gameObject.SetActive(IsActive);
            builtInArrowImage.color = activeColor;
        }

        if (builtInLabel != null)
        {
            if (windLabelFont != null)
            {
                builtInLabel.font = windLabelFont;
            }
            builtInLabel.fontSize = windLabelFontSize;
            builtInLabel.text = statusText;
            builtInLabel.color = IsActive ? Color.white : calmColor;
        }

        if (customArrowRect != null)
        {
            customArrowRect.gameObject.SetActive(uiVisible && IsActive);
            if (customArrowRect.TryGetComponent<Image>(out var img))
            {
                img.color = activeColor;
            }
        }

        if (customWindLabel != null)
        {
            if (windLabelFont != null)
            {
                customWindLabel.font = windLabelFont;
            }
            customWindLabel.text = statusText;
        }

        UpdateArrowOrientation();
    }

    private void UpdateArrowOrientation()
    {
        if (!IsActive) return;

        Vector3 sourceDir = WindSourceDirection;
        float screenAngle = 0f;

        if (referenceCamera != null)
        {
            Vector3 camRight = referenceCamera.transform.right;
            camRight.y = 0f;
            camRight.Normalize();

            Vector3 camForward = referenceCamera.transform.forward;
            camForward.y = 0f;
            camForward.Normalize();

            float x = Vector3.Dot(sourceDir, camRight);
            float y = Vector3.Dot(sourceDir, camForward);
            screenAngle = Mathf.Atan2(y, x) * Mathf.Rad2Deg;
        }
        else
        {
            screenAngle = Mathf.Atan2(sourceDir.z, sourceDir.x) * Mathf.Rad2Deg;
        }

        float sway = Mathf.Sin(Time.time * swaySpeed) * swayAmplitude;
        Quaternion uiRotation = Quaternion.Euler(0f, 0f, screenAngle + spriteAngleOffset + sway);

        if (builtInArrowRect != null)
        {
            builtInArrowRect.localRotation = uiRotation;
        }

        if (customArrowRect != null)
        {
            customArrowRect.localRotation = uiRotation;
        }
    }

    private string GetWindOriginDescription()
    {
        if (!IsActive) return "Wind: Calm";

        Vector3 sourceDir = WindSourceDirection;
        string originSide;

        if (Mathf.Abs(sourceDir.x) >= Mathf.Abs(sourceDir.z))
        {
            originSide = (sourceDir.x < 0f) ? "Left" : "Right";
        }
        else
        {
            originSide = (sourceDir.z > 0f) ? "Front" : "Back";
        }

        return $"Wind from {originSide} ({currentStrength:0.0})";
    }

    private void EnsureBuiltInUI()
    {
        if (builtInCanvas != null) return;

        builtInCanvas = new GameObject("JolenWindCanvas");
        builtInCanvas.transform.SetParent(transform, false);

        Canvas canvas = builtInCanvas.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 25;

        CanvasScaler scaler = builtInCanvas.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        Vector2 effectiveArrowSize = new Vector2(
            Mathf.Max(130f, arrowSize.x),
            Mathf.Max(60f, arrowSize.y)
        );

        float containerWidth = Mathf.Max(310f, effectiveArrowSize.x + 120f);
        float containerHeight = effectiveArrowSize.y + 54f;

        GameObject container = new GameObject("WindIndicator", typeof(RectTransform));
        container.transform.SetParent(builtInCanvas.transform, false);

        // Anchored directly to Top-Center of the screen
        builtInContainerRect = container.GetComponent<RectTransform>();
        builtInContainerRect.anchorMin = new Vector2(0.5f, 1f);
        builtInContainerRect.anchorMax = new Vector2(0.5f, 1f);
        builtInContainerRect.pivot = new Vector2(0.5f, 1f);
        builtInContainerRect.anchoredPosition = hudAnchoredPosition;
        builtInContainerRect.sizeDelta = new Vector2(containerWidth, containerHeight);

        if (showDarkBackdrop)
        {
            Image bg = container.AddComponent<Image>();
            bg.color = backdropColor;
            bg.raycastTarget = false;
        }

        // Bold outlined text label at top of container
        GameObject labelObj = new GameObject("WindLabel", typeof(RectTransform));
        labelObj.transform.SetParent(container.transform, false);

        RectTransform labelRt = labelObj.GetComponent<RectTransform>();
        labelRt.anchorMin = new Vector2(0.5f, 1f);
        labelRt.anchorMax = new Vector2(0.5f, 1f);
        labelRt.pivot = new Vector2(0.5f, 1f);
        labelRt.anchoredPosition = new Vector2(0f, -6f);
        labelRt.sizeDelta = new Vector2(containerWidth - 16f, 36f);

        builtInLabel = labelObj.AddComponent<TextMeshProUGUI>();
        if (windLabelFont != null)
        {
            builtInLabel.font = windLabelFont;
        }
        builtInLabel.fontSize = windLabelFontSize;
        builtInLabel.fontStyle = FontStyles.Bold;
        builtInLabel.alignment = TextAlignmentOptions.Center;
        builtInLabel.color = Color.white;
        builtInLabel.outlineWidth = 0.25f;
        builtInLabel.outlineColor = Color.black;
        builtInLabel.raycastTarget = false;

        // Large high-contrast arrow below the text
        GameObject arrowObj = new GameObject("WindSourceArrow", typeof(RectTransform), typeof(Image));
        arrowObj.transform.SetParent(container.transform, false);

        builtInArrowRect = arrowObj.GetComponent<RectTransform>();
        builtInArrowRect.anchorMin = new Vector2(0.5f, 1f);
        builtInArrowRect.anchorMax = new Vector2(0.5f, 1f);
        builtInArrowRect.pivot = new Vector2(0.5f, 0.5f);
        builtInArrowRect.anchoredPosition = new Vector2(0f, -(42f + effectiveArrowSize.y * 0.5f));
        builtInArrowRect.sizeDelta = effectiveArrowSize;

        builtInArrowImage = arrowObj.GetComponent<Image>();
        builtInArrowImage.sprite = (customArrowSprite != null) ? customArrowSprite : CreateArrowSprite();
        builtInArrowImage.preserveAspect = true;
        builtInArrowImage.raycastTarget = false;

        Outline arrowOutline = arrowObj.AddComponent<Outline>();
        arrowOutline.effectColor = new Color(0f, 0f, 0f, 0.95f);
        arrowOutline.effectDistance = new Vector2(3f, -3f);

        Shadow arrowShadow = arrowObj.AddComponent<Shadow>();
        arrowShadow.effectColor = new Color(0f, 0f, 0f, 0.8f);
        arrowShadow.effectDistance = new Vector2(0f, -5f);

        builtInCanvas.SetActive(uiVisible);
    }

    // Generates a crisp 256x128 right-pointing arrow with a thick black border baked into the texture
    private Sprite CreateArrowSprite()
    {
        if (generatedSprite != null) return generatedSprite;

        int width = 256;
        int height = 128;
        generatedTexture = new Texture2D(width, height, TextureFormat.RGBA32, false);
        generatedTexture.filterMode = FilterMode.Bilinear;

        Color clear = new Color(0f, 0f, 0f, 0f);
        Color border = new Color(0.04f, 0.04f, 0.06f, 1f);
        Color fill = Color.white;

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                float dy = Mathf.Abs(y - (height * 0.5f));

                // Outer black silhouette
                bool inOuterShaft = (x >= 12 && x <= 158 && dy <= 24f);
                bool inOuterHead = false;
                if (x > 144 && x <= 244)
                {
                    float progress = (x - 144f) / 100f;
                    float halfHeadHeight = Mathf.Lerp(58f, 0f, progress);
                    inOuterHead = dy <= halfHeadHeight;
                }

                // Inner white fill (tinted by Image.color at runtime)
                bool inInnerShaft = (x >= 18 && x <= 156 && dy <= 18f);
                bool inInnerHead = false;
                if (x > 150 && x <= 234)
                {
                    float progress = (x - 150f) / 84f;
                    float halfHeadHeight = Mathf.Lerp(48f, 0f, progress);
                    inInnerHead = dy <= halfHeadHeight;
                }

                if (inInnerShaft || inInnerHead)
                {
                    generatedTexture.SetPixel(x, y, fill);
                }
                else if (inOuterShaft || inOuterHead)
                {
                    generatedTexture.SetPixel(x, y, border);
                }
                else
                {
                    generatedTexture.SetPixel(x, y, clear);
                }
            }
        }

        generatedTexture.Apply();
        generatedSprite = Sprite.Create(
            generatedTexture,
            new Rect(0f, 0f, width, height),
            new Vector2(0.5f, 0.5f),
            100f
        );

        return generatedSprite;
    }
}