using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class JolenWind : MonoBehaviour
{
    public static JolenWind Instance { get; private set; }

    [Header("Built-In Wind Arrow HUD")]
    [SerializeField] private bool useBuiltInUI = true;
    [SerializeField] private Vector2 hudAnchoredPosition = new Vector2(0f, -115f);
    [SerializeField] private Vector2 arrowSize = new Vector2(96f, 48f);
    [Tooltip("Optional custom arrow sprite drawn pointing RIGHT at 0 degrees. Leave empty to auto-generate one.")]
    [SerializeField] private Sprite customArrowSprite;
    [SerializeField] private float spriteAngleOffset = 0f;

    [Header("3D World Wind Arrow (Optional / Anchor)")]
    [Tooltip("Optional 3D arrow in the scene that rotates to point where the wind comes from")]
    [SerializeField] private Transform worldWindArrow;
    [Tooltip("If no World Wind Arrow is assigned, auto-creates a 3D arrow at the SetWindAnchor position")]
    [SerializeField] private bool createWorldArrowAtAnchor = true;
    [SerializeField] private float worldArrowHeightOffset = 0.25f;
    [SerializeField] private float worldArrowScale = 1.0f;

    [Header("Wind Colors & Motion")]
    [SerializeField] private Color calmColor = new Color(0.8f, 0.8f, 0.8f, 0.45f);
    [SerializeField] private Color lightWindColor = new Color(0.35f, 0.85f, 1f, 1f);
    [SerializeField] private Color strongWindColor = new Color(1f, 0.45f, 0.2f, 1f);
    [SerializeField] private float strongWindReference = 3.0f;
    [SerializeField] private float swayAmplitude = 6f;
    [SerializeField] private float swaySpeed = 4f;

    [Header("Optional Custom UI References")]
    [SerializeField] private RectTransform customArrowRect;
    [SerializeField] private TextMeshProUGUI customWindLabel;
    [SerializeField] private Camera referenceCamera;

    private Vector3 windBlowDirection = Vector3.zero;
    private float currentStrength = 0f;
    private bool isActive = false;
    private bool uiVisible = true;

    private bool hasWindAnchor = false;
    private Vector3 windAnchorPosition = Vector3.zero;
    private float windAnchorRadiusOffset = 0f;
    private Transform windAnchorTransform;

    private GameObject builtInCanvas;
    private RectTransform builtInArrowRect;
    private Image builtInArrowImage;
    private TextMeshProUGUI builtInLabel;
    private Texture2D generatedTexture;
    private Sprite generatedSprite;
    private Material generatedWorldArrowMat;
    private bool spawnedWorldArrowInternally = false;

    public bool IsActive => isActive && currentStrength > 0.001f;
    public float CurrentStrength => currentStrength;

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
        if (generatedWorldArrowMat != null) Destroy(generatedWorldArrowMat);
        if (spawnedWorldArrowInternally && worldWindArrow != null) Destroy(worldWindArrow.gameObject);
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
    //  LEVEL & ANCHOR SETUP (called by TargetSpawner / GameManager)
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

    public void SetWindAnchor(Vector3 anchorWorldPosition)
    {
        windAnchorTransform = null;
        windAnchorPosition = anchorWorldPosition;
        windAnchorRadiusOffset = 0f;
        hasWindAnchor = true;

        EnsureWorldArrowIfNeeded();
        UpdateWorldArrowTransform();
    }

    public void SetWindAnchor(Vector3 anchorWorldPosition, float radiusOffset)
    {
        windAnchorTransform = null;
        windAnchorPosition = anchorWorldPosition;
        windAnchorRadiusOffset = Mathf.Max(0f, radiusOffset);
        hasWindAnchor = true;

        EnsureWorldArrowIfNeeded();
        UpdateWorldArrowTransform();
    }

    public void SetWindAnchor(Transform anchor)
    {
        windAnchorTransform = anchor;
        windAnchorPosition = (anchor != null) ? anchor.position : Vector3.zero;
        windAnchorRadiusOffset = 0f;
        hasWindAnchor = (anchor != null);

        EnsureWorldArrowIfNeeded();
        UpdateWorldArrowTransform();
    }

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
        if (worldWindArrow != null)
        {
            worldWindArrow.gameObject.SetActive(visible && IsActive);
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

        if (builtInArrowImage != null)
        {
            builtInArrowImage.gameObject.SetActive(IsActive);
            builtInArrowImage.color = activeColor;
        }

        if (builtInLabel != null)
        {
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
            customWindLabel.text = statusText;
        }

        if (generatedWorldArrowMat != null)
        {
            generatedWorldArrowMat.color = activeColor;
        }

        if (worldWindArrow != null)
        {
            worldWindArrow.gameObject.SetActive(uiVisible && IsActive);
        }

        UpdateArrowOrientation();
    }

    private void UpdateArrowOrientation()
    {
        if (!IsActive) return;

        UpdateWorldArrowTransform();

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

    private void UpdateWorldArrowTransform()
    {
        if (worldWindArrow == null) return;

        Vector3 sourceDir = IsActive ? WindSourceDirection : Vector3.forward;

        if (hasWindAnchor)
        {
            Vector3 basePos = (windAnchorTransform != null) ? windAnchorTransform.position : windAnchorPosition;
            Vector3 offsetPos = basePos + (sourceDir * windAnchorRadiusOffset) + (Vector3.up * worldArrowHeightOffset);
            worldWindArrow.position = offsetPos;
        }

        if (sourceDir.sqrMagnitude > 0.001f)
        {
            worldWindArrow.rotation = Quaternion.LookRotation(sourceDir, Vector3.up);
        }
    }

    private void EnsureWorldArrowIfNeeded()
    {
        if (worldWindArrow != null || !createWorldArrowAtAnchor) return;

        GameObject root = new GameObject("WorldWindSourceArrow");
        root.transform.SetParent(transform, false);
        root.transform.localScale = Vector3.one * worldArrowScale;

        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        generatedWorldArrowMat = new Material(shader);
        generatedWorldArrowMat.color = lightWindColor;

        // Shaft oriented along +Z
        GameObject shaft = GameObject.CreatePrimitive(PrimitiveType.Cube);
        shaft.name = "ArrowShaft";
        shaft.transform.SetParent(root.transform, false);
        shaft.transform.localPosition = new Vector3(0f, 0f, -0.25f);
        shaft.transform.localScale = new Vector3(0.16f, 0.06f, 0.7f);
        if (shaft.TryGetComponent<Collider>(out var shaftCol)) Destroy(shaftCol);
        if (shaft.TryGetComponent<Renderer>(out var shaftRend)) shaftRend.sharedMaterial = generatedWorldArrowMat;

        // Arrowhead tip pointing toward +Z (where wind comes from)
        GameObject head = GameObject.CreatePrimitive(PrimitiveType.Cube);
        head.name = "ArrowHead";
        head.transform.SetParent(root.transform, false);
        head.transform.localPosition = new Vector3(0f, 0f, 0.22f);
        head.transform.localRotation = Quaternion.Euler(0f, 45f, 0f);
        head.transform.localScale = new Vector3(0.36f, 0.06f, 0.36f);
        if (head.TryGetComponent<Collider>(out var headCol)) Destroy(headCol);
        if (head.TryGetComponent<Renderer>(out var headRend)) headRend.sharedMaterial = generatedWorldArrowMat;

        worldWindArrow = root.transform;
        spawnedWorldArrowInternally = true;
        worldWindArrow.gameObject.SetActive(uiVisible && IsActive);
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
        canvas.sortingOrder = 21;

        CanvasScaler scaler = builtInCanvas.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        GameObject container = new GameObject("WindIndicator", typeof(RectTransform));
        container.transform.SetParent(builtInCanvas.transform, false);

        RectTransform containerRt = container.GetComponent<RectTransform>();
        containerRt.anchorMin = new Vector2(0.5f, 1f);
        containerRt.anchorMax = new Vector2(0.5f, 1f);
        containerRt.pivot = new Vector2(0.5f, 1f);
        containerRt.anchoredPosition = hudAnchoredPosition;
        containerRt.sizeDelta = new Vector2(280f, 95f);

        GameObject labelObj = new GameObject("WindLabel", typeof(RectTransform));
        labelObj.transform.SetParent(container.transform, false);

        RectTransform labelRt = labelObj.GetComponent<RectTransform>();
        labelRt.anchorMin = new Vector2(0.5f, 1f);
        labelRt.anchorMax = new Vector2(0.5f, 1f);
        labelRt.pivot = new Vector2(0.5f, 1f);
        labelRt.anchoredPosition = Vector2.zero;
        labelRt.sizeDelta = new Vector2(280f, 34f);

        builtInLabel = labelObj.AddComponent<TextMeshProUGUI>();
        builtInLabel.fontSize = 22;
        builtInLabel.fontStyle = FontStyles.Bold;
        builtInLabel.alignment = TextAlignmentOptions.Center;
        builtInLabel.color = Color.white;
        builtInLabel.raycastTarget = false;

        GameObject arrowObj = new GameObject("WindSourceArrow", typeof(RectTransform), typeof(Image));
        arrowObj.transform.SetParent(container.transform, false);

        builtInArrowRect = arrowObj.GetComponent<RectTransform>();
        builtInArrowRect.anchorMin = new Vector2(0.5f, 1f);
        builtInArrowRect.anchorMax = new Vector2(0.5f, 1f);
        builtInArrowRect.pivot = new Vector2(0.5f, 0.5f);
        builtInArrowRect.anchoredPosition = new Vector2(0f, -60f);
        builtInArrowRect.sizeDelta = arrowSize;

        builtInArrowImage = arrowObj.GetComponent<Image>();
        builtInArrowImage.sprite = (customArrowSprite != null) ? customArrowSprite : CreateArrowSprite();
        builtInArrowImage.preserveAspect = true;
        builtInArrowImage.raycastTarget = false;

        builtInCanvas.SetActive(uiVisible);
    }

    private Sprite CreateArrowSprite()
    {
        if (generatedSprite != null) return generatedSprite;

        int width = 128;
        int height = 64;
        generatedTexture = new Texture2D(width, height, TextureFormat.RGBA32, false);
        generatedTexture.filterMode = FilterMode.Bilinear;

        Color clear = new Color(0f, 0f, 0f, 0f);
        Color fill = Color.white;

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                float dy = Mathf.Abs(y - (height * 0.5f));
                bool inShaft = (x >= 10 && x <= 78 && dy <= 10f);
                bool inHead = false;

                if (x > 74 && x <= 118)
                {
                    float progress = (x - 74f) / 44f;
                    float halfHeadHeight = Mathf.Lerp(26f, 0f, progress);
                    inHead = dy <= halfHeadHeight;
                }

                generatedTexture.SetPixel(x, y, (inShaft || inHead) ? fill : clear);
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