using UnityEngine;
using UnityEngine.UI;
using TMPro;

[RequireComponent(typeof(MeshRenderer))]
public class JolenGroundFriction : MonoBehaviour
{
    public static JolenGroundFriction Instance { get; private set; }

    [Header("Fallback Randomization Settings")]
    [SerializeField] private bool randomizeIfNoLevelData = true;
    [Range(0f, 1f)]
    [Tooltip("Chance (0 to 1) of picking High Friction when Random is chosen. 0.5 = 50/50 split")]
    [SerializeField] private float highFrictionChance = 0.5f;
    [SerializeField] private bool randomizeOnInterval = false;
    [SerializeField] private float changeIntervalSeconds = 12f;

    [Header("Ground Colors")]
    [SerializeField] private Color highFrictionColor = new Color(0.78f, 0.42f, 0.20f, 1f);
    [SerializeField] private Color lowFrictionColor = new Color(0.32f, 0.78f, 0.92f, 1f);
    [SerializeField] private float colorTransitionSpeed = 6f;

    [Header("Physics Tag Integration")]
    [SerializeField] private string highFrictionTag = "HighFriction";
    [SerializeField] private string lowFrictionTag = "LowFriction";
    [Tooltip("ON = keeps Ground's 'Floor' tag intact and uses a child trigger collider for friction tags")]
    [SerializeField] private bool preserveFloorTagWithChildTrigger = true;
    [SerializeField] private float triggerHeight = 0.5f;

    [Header("UI Visibility & Text Settings (Upper Left)")]
    [SerializeField] private bool useBuiltInUI = true;
    [Tooltip("Starts hidden until a level starts so it never overlaps the Level Select menu")]
    [SerializeField] private bool startHiddenUntilGameplay = true;
    [Tooltip("Automatically hides the label whenever the game is paused or in a menu (Time.timeScale == 0)")]
    [SerializeField] private bool hideWhenMenuOrPaused = true;
    [Tooltip("Assign your TextMeshPro Font Asset here to change the friction label font")]
    [SerializeField] private TMP_FontAsset frictionLabelFont;
    [SerializeField] private float fontSize = 26f;
    [SerializeField] private Vector2 hudAnchoredPosition = new Vector2(24f, -24f);
    [SerializeField] private Vector2 badgeSize = new Vector2(360f, 54f);
    [SerializeField] private bool showDarkBackdrop = true;
    [SerializeField] private Color backdropColor = new Color(0.05f, 0.07f, 0.12f, 0.72f);
    [Tooltip("Optional: assign your own TextMeshProUGUI instead of (or in addition to) the built-in HUD text")]
    [SerializeField] private TextMeshProUGUI customFrictionText;

    private MeshRenderer groundRenderer;
    private Material groundMaterialInstance;
    private BoxCollider childFrictionTrigger;
    private JolenFrictionMode currentMode = JolenFrictionMode.Normal;
    private Color defaultNormalColor = Color.white;
    private Color targetGroundColor = Color.white;
    private float intervalTimer = 0f;
    private bool uiVisible = false;
    private bool hasStartedGameplay = false;
    private bool hasLevelOverride = false;

    private GameObject builtInCanvas;
    private RectTransform builtInBadgeRect;
    private TextMeshProUGUI builtInText;

    public JolenFrictionMode CurrentMode => currentMode;
    public bool IsHighFriction => currentMode == JolenFrictionMode.HighFriction;
    public bool IsLowFriction => currentMode == JolenFrictionMode.LowFriction;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }

        Instance = this;
        uiVisible = !startHiddenUntilGameplay;

        groundRenderer = GetComponent<MeshRenderer>();
        if (groundRenderer != null)
        {
            groundMaterialInstance = groundRenderer.material;
            defaultNormalColor = groundMaterialInstance.color;
            targetGroundColor = defaultNormalColor;
        }

        if (preserveFloorTagWithChildTrigger)
        {
            EnsureChildFrictionTrigger();
        }

        if (useBuiltInUI)
        {
            EnsureBuiltInUI();
        }

        ApplyEffectiveUIVisibility();
    }

    private void Start()
    {
        if (!hasLevelOverride)
        {
            if (randomizeIfNoLevelData)
            {
                RandomizeFriction();
            }
            else
            {
                ApplyFrictionMode(JolenFrictionMode.Normal, true);
            }
        }

        ApplyEffectiveUIVisibility();
    }

    private void Update()
    {
        if (!hasStartedGameplay && Time.timeScale > 0f)
        {
            hasStartedGameplay = true;
            uiVisible = true;
        }

        ApplyEffectiveUIVisibility();

        if (groundMaterialInstance != null)
        {
            Color current = groundMaterialInstance.color;
            Color next = Color.Lerp(current, targetGroundColor, colorTransitionSpeed * Time.deltaTime);
            groundMaterialInstance.color = next;
            if (groundMaterialInstance.HasProperty("_BaseColor"))
            {
                groundMaterialInstance.SetColor("_BaseColor", next);
            }
        }

        if (randomizeOnInterval && Time.timeScale > 0f)
        {
            intervalTimer += Time.deltaTime;
            if (intervalTimer >= changeIntervalSeconds)
            {
                intervalTimer = 0f;
                RandomizeFriction();
            }
        }
    }

    private void OnValidate()
    {
        if (builtInBadgeRect != null)
        {
            builtInBadgeRect.anchoredPosition = new Vector2(Mathf.Abs(hudAnchoredPosition.x), hudAnchoredPosition.y);
            builtInBadgeRect.sizeDelta = badgeSize;
        }

        if (builtInText != null)
        {
            if (frictionLabelFont != null) builtInText.font = frictionLabelFont;
            builtInText.fontSize = fontSize;
        }

        if (customFrictionText != null && frictionLabelFont != null)
        {
            customFrictionText.font = frictionLabelFont;
        }
    }

    private void OnDestroy()
    {
        if (builtInCanvas != null) Destroy(builtInCanvas);
        if (groundMaterialInstance != null) Destroy(groundMaterialInstance);
    }

    public void SetupForLevel(JolenLevelData levelData)
    {
        hasLevelOverride = true;
        intervalTimer = 0f;

        if (levelData == null || levelData.groundFrictionMode == JolenFrictionMode.Random)
        {
            RandomizeFriction();
            return;
        }

        ApplyFrictionMode(levelData.groundFrictionMode, false);
    }

    public void RandomizeFriction()
    {
        intervalTimer = 0f;
        JolenFrictionMode chosen = (Random.value < highFrictionChance)
            ? JolenFrictionMode.HighFriction
            : JolenFrictionMode.LowFriction;

        ApplyFrictionMode(chosen, false);
    }

    public void SetNormalFriction()
    {
        ApplyFrictionMode(JolenFrictionMode.Normal, false);
    }

    public void SetHighFriction()
    {
        ApplyFrictionMode(JolenFrictionMode.HighFriction, false);
    }

    public void SetLowFriction()
    {
        ApplyFrictionMode(JolenFrictionMode.LowFriction, false);
    }

    public void ApplyFrictionMode(JolenFrictionMode mode, bool instantColor)
    {
        if (mode == JolenFrictionMode.Random)
        {
            RandomizeFriction();
            return;
        }

        currentMode = mode;

        string activeTag = "Untagged";
        if (mode == JolenFrictionMode.HighFriction)
        {
            activeTag = highFrictionTag;
            targetGroundColor = highFrictionColor;
        }
        else if (mode == JolenFrictionMode.LowFriction)
        {
            activeTag = lowFrictionTag;
            targetGroundColor = lowFrictionColor;
        }
        else
        {
            activeTag = preserveFloorTagWithChildTrigger ? "Untagged" : "Floor";
            targetGroundColor = defaultNormalColor;
        }

        if (instantColor && groundMaterialInstance != null)
        {
            groundMaterialInstance.color = targetGroundColor;
            if (groundMaterialInstance.HasProperty("_BaseColor"))
            {
                groundMaterialInstance.SetColor("_BaseColor", targetGroundColor);
            }
        }

        if (preserveFloorTagWithChildTrigger)
        {
            EnsureChildFrictionTrigger();
            if (childFrictionTrigger != null)
            {
                childFrictionTrigger.enabled = (mode != JolenFrictionMode.Normal);
                TryAssignTag(childFrictionTrigger.gameObject, activeTag);
            }
        }
        else
        {
            TryAssignTag(gameObject, activeTag);
        }

        UpdateFrictionText();
    }

    public void SetUIVisible(bool visible)
    {
        uiVisible = visible;
        if (visible) hasStartedGameplay = true;
        ApplyEffectiveUIVisibility();
    }

    private void ApplyEffectiveUIVisibility()
    {
        bool shouldShow = uiVisible && (!hideWhenMenuOrPaused || Time.timeScale > 0f);

        if (builtInCanvas != null && builtInCanvas.activeSelf != shouldShow)
        {
            builtInCanvas.SetActive(shouldShow);
        }

        if (customFrictionText != null && customFrictionText.gameObject.activeSelf != shouldShow)
        {
            customFrictionText.gameObject.SetActive(shouldShow);
        }
    }

    private void UpdateFrictionText()
    {
        string formatted;
        if (currentMode == JolenFrictionMode.HighFriction)
        {
            formatted = "Ground: <color=#FF9E44>HIGH FRICTION</color>";
        }
        else if (currentMode == JolenFrictionMode.LowFriction)
        {
            formatted = "Ground: <color=#4CE8FF>LOW FRICTION</color>";
        }
        else
        {
            formatted = "Ground: <color=#9EFF8A>NORMAL</color>";
        }

        if (builtInBadgeRect != null)
        {
            builtInBadgeRect.anchoredPosition = new Vector2(Mathf.Abs(hudAnchoredPosition.x), hudAnchoredPosition.y);
            builtInBadgeRect.sizeDelta = badgeSize;
        }

        if (builtInText != null)
        {
            if (frictionLabelFont != null) builtInText.font = frictionLabelFont;
            builtInText.fontSize = fontSize;
            builtInText.text = formatted;
        }

        if (customFrictionText != null)
        {
            if (frictionLabelFont != null) customFrictionText.font = frictionLabelFont;
            customFrictionText.text = formatted;
        }
    }

    private void EnsureChildFrictionTrigger()
    {
        if (childFrictionTrigger != null) return;

        Transform existing = transform.Find("GroundFrictionZone");
        GameObject zoneObj = (existing != null) ? existing.gameObject : new GameObject("GroundFrictionZone");
        zoneObj.transform.SetParent(transform, false);
        zoneObj.transform.localPosition = Vector3.zero;
        zoneObj.transform.localRotation = Quaternion.identity;
        zoneObj.transform.localScale = Vector3.one;

        childFrictionTrigger = zoneObj.GetComponent<BoxCollider>();
        if (childFrictionTrigger == null)
        {
            childFrictionTrigger = zoneObj.AddComponent<BoxCollider>();
        }

        childFrictionTrigger.isTrigger = true;

        if (TryGetComponent<BoxCollider>(out var baseBox))
        {
            float localTriggerHeight = triggerHeight / Mathf.Max(0.01f, transform.lossyScale.y);
            childFrictionTrigger.size = new Vector3(
                baseBox.size.x,
                baseBox.size.y + localTriggerHeight,
                baseBox.size.z
            );
            childFrictionTrigger.center = new Vector3(
                baseBox.center.x,
                baseBox.center.y + (localTriggerHeight * 0.5f),
                baseBox.center.z
            );
        }
    }

    private void TryAssignTag(GameObject targetObj, string tagToAssign)
    {
        if (targetObj == null || string.IsNullOrEmpty(tagToAssign)) return;

        try
        {
            targetObj.tag = tagToAssign;
        }
        catch (UnityException)
        {
            Debug.LogWarning($"JolenGroundFriction: Tag '{tagToAssign}' does not exist in Tags & Layers. Please add '{tagToAssign}' in Edit > Project Settings > Tags and Layers.");
        }
    }

    private void EnsureBuiltInUI()
    {
        if (builtInCanvas != null) return;

        builtInCanvas = new GameObject("JolenGroundFrictionCanvas");
        builtInCanvas.transform.SetParent(transform, false);

        Canvas canvas = builtInCanvas.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 24;

        CanvasScaler scaler = builtInCanvas.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        GameObject badgeObj = new GameObject("GroundFrictionBadge", typeof(RectTransform));
        badgeObj.transform.SetParent(builtInCanvas.transform, false);

        builtInBadgeRect = badgeObj.GetComponent<RectTransform>();
        builtInBadgeRect.anchorMin = new Vector2(0f, 1f);
        builtInBadgeRect.anchorMax = new Vector2(0f, 1f);
        builtInBadgeRect.pivot = new Vector2(0f, 1f);
        builtInBadgeRect.anchoredPosition = new Vector2(Mathf.Abs(hudAnchoredPosition.x), hudAnchoredPosition.y);
        builtInBadgeRect.sizeDelta = badgeSize;

        if (showDarkBackdrop)
        {
            Image bg = badgeObj.AddComponent<Image>();
            bg.color = backdropColor;
            bg.raycastTarget = false;
        }

        GameObject textObj = new GameObject("FrictionLabel", typeof(RectTransform));
        textObj.transform.SetParent(badgeObj.transform, false);

        RectTransform textRt = textObj.GetComponent<RectTransform>();
        textRt.anchorMin = Vector2.zero;
        textRt.anchorMax = Vector2.one;
        textRt.offsetMin = new Vector2(12f, 4f);
        textRt.offsetMax = new Vector2(-12f, -4f);

        builtInText = textObj.AddComponent<TextMeshProUGUI>();
        if (frictionLabelFont != null) builtInText.font = frictionLabelFont;
        builtInText.fontSize = fontSize;
        builtInText.fontStyle = FontStyles.Bold;
        builtInText.alignment = TextAlignmentOptions.Center;
        builtInText.color = Color.white;
        builtInText.outlineWidth = 0.25f;
        builtInText.outlineColor = Color.black;
        builtInText.raycastTarget = false;

        builtInCanvas.SetActive(uiVisible);
    }
}