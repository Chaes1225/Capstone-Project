using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

[System.Serializable]
public class JolenItem
{
    public int sourceIndex;
    public JolenWeightClass weight;
    public Color color;
    public bool isStarter;

    public JolenItem(int sourceIndex, JolenWeightClass weight, Color color, bool isStarter)
    {
        this.sourceIndex = sourceIndex;
        this.weight = weight;
        this.color = color;
        this.isStarter = isStarter;
    }
}

public class JolenInventory : MonoBehaviour
{
    public static JolenInventory Instance { get; private set; }

    [Header("Built-In Inventory HUD")]
    [SerializeField] private bool useBuiltInUI = true;
    [Tooltip("Optional: assign your TextMeshPro Font Asset so the built-in labels match your game font")]
    [SerializeField] private TMP_FontAsset uiFont;
    [SerializeField] private Vector2 boxAnchoredPosition = new Vector2(0f, 22f);
    [SerializeField] private Vector2 slotSize = new Vector2(64f, 64f);
    [SerializeField] private float slotSpacing = 10f;
    [SerializeField] private Vector2 boxPadding = new Vector2(16f, 12f);
    [SerializeField] private Color boxBackgroundColor = new Color(0.84f, 0.73f, 0.57f, 0.94f);
    [SerializeField] private Color boxBorderColor = new Color(0.12f, 0.09f, 0.06f, 1f);

    [Header("Slot Selection Styling")]
    [SerializeField] private float selectedSlotScale = 1.12f;
    [SerializeField] private float unselectedSlotScale = 0.90f;
    [SerializeField] private Color selectedCardColor = new Color(0.20f, 0.16f, 0.12f, 0.34f);
    [SerializeField] private Color unselectedCardColor = new Color(0.20f, 0.16f, 0.12f, 0.14f);

    [Header("Optional Custom Slot Sprites")]
    [SerializeField] private Sprite starterLightSprite;
    [SerializeField] private Sprite starterHeavySprite;
    [SerializeField] private Sprite collectedLightSprite;
    [SerializeField] private Sprite collectedHeavySprite;

    [Header("Selection Popup Text (Shows on Switch, Then Fades)")]
    [SerializeField] private Vector2 selectionTextPosition = new Vector2(28f, 28f);
    [SerializeField] private float selectionTextFontSize = 24f;
    [Tooltip("How long (seconds) the selection text stays visible after switching")]
    [SerializeField] private float textVisibleDuration = 1.6f;
    [Tooltip("How long (seconds) the selection text takes to fade out")]
    [SerializeField] private float textFadeDuration = 0.5f;

    [Header("Optional Custom UI Overrides (Leave Empty to Use Built-In UI)")]
    [SerializeField] private RectTransform customSlotContainer;
    [SerializeField] private GameObject customSlotPrefab;
    [SerializeField] private TextMeshProUGUI customSelectedText;

    private readonly List<JolenItem> items = new List<JolenItem>();
    private readonly List<SlotView> builtInSlots = new List<SlotView>();
    private readonly List<GameObject> customSlots = new List<GameObject>();

    private int currentIndex = 0;
    private bool uiVisible = true;
    private Coroutine fadeRoutine;

    // Built-in UI objects
    private GameObject builtInCanvas;
    private RectTransform builtInBoxRect;
    private TextMeshProUGUI builtInSelectedText;

    // Auto-generated sprites when no custom sprites are assigned
    private Texture2D starTexture;
    private Sprite starSprite;
    private Texture2D heartTexture;
    private Sprite heartSprite;
    private Texture2D marbleTexture;
    private Sprite marbleSprite;

    private class SlotView
    {
        public GameObject root;
        public RectTransform rect;
        public Image cardImage;
        public Image iconImage;
        public TextMeshProUGUI label;
    }

    public JolenItem Equipped => (items.Count > 0 && currentIndex >= 0 && currentIndex < items.Count) ? items[currentIndex] : null;
    public int Count => items.Count;
    public int StoredCount => Mathf.Max(0, items.Count - 1);
    public bool IsEmpty => items.Count == 0;
    public RectTransform InventoryBoxRect => (customSlotContainer != null) ? customSlotContainer : builtInBoxRect;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;

        if (useBuiltInUI)
        {
            EnsureBuiltInUI();
        }

        HideSelectionTextImmediate();
    }

    private void OnDestroy()
    {
        if (builtInCanvas != null) Destroy(builtInCanvas);
        if (starSprite != null) Destroy(starSprite);
        if (starTexture != null) Destroy(starTexture);
        if (heartSprite != null) Destroy(heartSprite);
        if (heartTexture != null) Destroy(heartTexture);
        if (marbleSprite != null) Destroy(marbleSprite);
        if (marbleTexture != null) Destroy(marbleTexture);
    }

    public void ResetInventory(int startingCount, int heavyCount, Color starterColor)
    {
        if (useBuiltInUI) EnsureBuiltInUI();

        items.Clear();
        currentIndex = 0;

        int total = Mathf.Max(1, startingCount);
        int heavies = Mathf.Clamp(heavyCount, 0, total);
        int lights = total - heavies;

        for (int i = 0; i < lights; i++)
        {
            items.Add(new JolenItem(-(i + 1), JolenWeightClass.Normal, starterColor, true));
        }

        for (int i = 0; i < heavies; i++)
        {
            Color heavyTint = JolenWeightSettings.DisplayColor(starterColor, JolenWeightClass.Heavy);
            items.Add(new JolenItem(-(lights + i + 1), JolenWeightClass.Heavy, heavyTint, true));
        }

        RefreshUI();
        HideSelectionTextImmediate();
    }

    public void EnsureTutorialSampleJolens(Color starterColor)
    {
        if (items.Count < 2)
        {
            ResetInventory(2, 1, starterColor);
        }
        SetUIVisible(true);
        RefreshUI();
    }

    public JolenItem Cycle(int direction)
    {
        if (items.Count == 0) return null;

        currentIndex = (currentIndex + direction) % items.Count;
        if (currentIndex < 0) currentIndex += items.Count;

        RefreshUI();
        TriggerSelectionText();

        return Equipped;
    }

    public void Add(int sourceIndex, JolenWeightClass weight, Color color)
    {
        if (useBuiltInUI) EnsureBuiltInUI();

        items.Add(new JolenItem(sourceIndex, weight, color, false));
        RefreshUI();
    }

    public JolenItem RemoveEquipped()
    {
        if (items.Count == 0) return null;

        items.RemoveAt(currentIndex);

        if (items.Count == 0)
        {
            currentIndex = 0;
            RefreshUI();
            HideSelectionTextImmediate();
            return null;
        }

        if (currentIndex >= items.Count)
        {
            currentIndex = 0;
        }

        RefreshUI();
        return Equipped;
    }

    public void SetUIVisible(bool visible)
    {
        if (useBuiltInUI) EnsureBuiltInUI();

        uiVisible = visible;

        if (builtInCanvas != null)
        {
            builtInCanvas.SetActive(visible);
        }

        if (customSlotContainer != null)
        {
            customSlotContainer.gameObject.SetActive(visible);
        }

        if (!visible)
        {
            HideSelectionTextImmediate();
        }
    }

    // ---------------------------------------------------------------
    //  REFRESH & CENTER SLOTS INSIDE THE INVENTORY BOX
    // ---------------------------------------------------------------
    private void RefreshUI()
    {
        if (useBuiltInUI)
        {
            EnsureBuiltInUI();
            RefreshBuiltInSlots();
        }

        if (customSlotContainer != null)
        {
            RefreshCustomSlots();
        }
    }

    private void RefreshBuiltInSlots()
    {
        if (builtInBoxRect == null) return;

        while (builtInSlots.Count < items.Count)
        {
            builtInSlots.Add(CreateBuiltInSlot());
        }

        int count = items.Count;
        builtInBoxRect.gameObject.SetActive(uiVisible && count > 0);
        if (count == 0) return;

        float[] effectiveWidths = new float[count];
        float totalContentWidth = 0f;
        float maxContentHeight = 0f;

        for (int i = 0; i < count; i++)
        {
            bool isSelected = (i == currentIndex);
            float scale = isSelected ? selectedSlotScale : unselectedSlotScale;
            effectiveWidths[i] = slotSize.x * scale;
            totalContentWidth += effectiveWidths[i];
            maxContentHeight = Mathf.Max(maxContentHeight, slotSize.y * scale);
        }

        totalContentWidth += slotSpacing * (count - 1);

        float boxWidth = totalContentWidth + (boxPadding.x * 2f);
        float boxHeight = maxContentHeight + (boxPadding.y * 2f);
        builtInBoxRect.anchoredPosition = boxAnchoredPosition;
        builtInBoxRect.sizeDelta = new Vector2(boxWidth, boxHeight);

        float cursorX = -totalContentWidth * 0.5f;

        for (int i = 0; i < builtInSlots.Count; i++)
        {
            SlotView slot = builtInSlots[i];
            bool active = i < count;
            slot.root.SetActive(active);

            if (!active) continue;

            JolenItem item = items[i];
            bool isSelected = (i == currentIndex);
            float scale = isSelected ? selectedSlotScale : unselectedSlotScale;

            slot.rect.sizeDelta = slotSize;
            slot.rect.localScale = new Vector3(scale, scale, 1f);
            slot.rect.anchoredPosition = new Vector2(cursorX + (effectiveWidths[i] * 0.5f), 0f);
            cursorX += effectiveWidths[i] + slotSpacing;

            slot.cardImage.color = isSelected ? selectedCardColor : unselectedCardColor;

            Sprite sprite = GetSpriteForItem(item);
            slot.iconImage.sprite = sprite;
            slot.iconImage.color = UsesTintedMarble(item)
                ? Color.Lerp(item.color, Color.white, 0.15f)
                : (isSelected ? Color.white : new Color(0.85f, 0.85f, 0.85f, 0.85f));

            if (uiFont != null) slot.label.font = uiFont;
            slot.label.text = GetSlotShortLabel(item);
            slot.label.color = isSelected ? Color.white : new Color(0.9f, 0.9f, 0.9f, 0.85f);
        }
    }

    private void RefreshCustomSlots()
    {
        while (customSlots.Count < items.Count)
        {
            GameObject slotObj = (customSlotPrefab != null)
                ? Instantiate(customSlotPrefab, customSlotContainer, false)
                : new GameObject("JolenSlot", typeof(RectTransform), typeof(Image));

            if (customSlotPrefab == null)
            {
                slotObj.transform.SetParent(customSlotContainer, false);
            }
            customSlots.Add(slotObj);
        }

        for (int i = 0; i < customSlots.Count; i++)
        {
            bool active = i < items.Count;
            customSlots[i].SetActive(active);
            if (!active) continue;

            JolenItem item = items[i];
            bool isSelected = (i == currentIndex);

            RectTransform rt = customSlots[i].GetComponent<RectTransform>();
            if (rt != null)
            {
                float scale = isSelected ? selectedSlotScale : unselectedSlotScale;
                rt.localScale = new Vector3(scale, scale, 1f);
            }

            TextMeshProUGUI label = customSlots[i].GetComponentInChildren<TextMeshProUGUI>(true);
            if (label != null)
            {
                if (uiFont != null) label.font = uiFont;
                label.text = GetSlotShortLabel(item);
            }
        }

        if (customSlotContainer.TryGetComponent<HorizontalLayoutGroup>(out var layout))
        {
            layout.childAlignment = TextAnchor.MiddleCenter;
            LayoutRebuilder.ForceRebuildLayoutImmediate(customSlotContainer);
        }
    }

    private string GetSlotShortLabel(JolenItem item)
    {
        if (item.isStarter)
        {
            return (item.weight == JolenWeightClass.Heavy) ? "SH" : "S";
        }
        return (item.weight == JolenWeightClass.Heavy) ? $"H{item.sourceIndex + 1}" : $"#{item.sourceIndex + 1}";
    }

    private bool UsesTintedMarble(JolenItem item)
    {
        if (!item.isStarter)
        {
            return (item.weight == JolenWeightClass.Heavy && collectedHeavySprite == null) ||
                   (item.weight != JolenWeightClass.Heavy && collectedLightSprite == null);
        }
        return false;
    }

    private Sprite GetSpriteForItem(JolenItem item)
    {
        if (item.isStarter)
        {
            if (item.weight == JolenWeightClass.Heavy)
            {
                return (starterHeavySprite != null) ? starterHeavySprite : GetOrCreateHeartSprite();
            }
            return (starterLightSprite != null) ? starterLightSprite : GetOrCreateStarSprite();
        }

        if (item.weight == JolenWeightClass.Heavy)
        {
            return (collectedHeavySprite != null) ? collectedHeavySprite : GetOrCreateMarbleSprite();
        }
        return (collectedLightSprite != null) ? collectedLightSprite : GetOrCreateMarbleSprite();
    }

    // ---------------------------------------------------------------
    //  SELECTION TEXT (APPEARS ONLY WHEN CHANGING, THEN FADES OUT)
    // ---------------------------------------------------------------
    private void TriggerSelectionText()
    {
        if (!uiVisible || items.Count == 0) return;

        JolenItem current = Equipped;
        if (current == null) return;

        string weightStr = (current.weight == JolenWeightClass.Heavy) ? "Heavy" : "Light";
        string typeStr = current.isStarter
            ? "starting jolen"
            : $"knocked-out jolen #{current.sourceIndex + 1}";

        string message = $"Selected: {weightStr} {typeStr} ({currentIndex + 1}/{items.Count})";

        TextMeshProUGUI activeText = (customSelectedText != null) ? customSelectedText : builtInSelectedText;
        if (activeText == null) return;

        if (uiFont != null) activeText.font = uiFont;
        activeText.text = message;

        Color c = activeText.color;
        c.a = 1f;
        activeText.color = c;
        activeText.gameObject.SetActive(true);

        if (fadeRoutine != null)
        {
            StopCoroutine(fadeRoutine);
        }
        fadeRoutine = StartCoroutine(FadeOutSelectionTextRoutine(activeText));
    }

    private IEnumerator FadeOutSelectionTextRoutine(TextMeshProUGUI targetText)
    {
        float visibleTimer = 0f;
        while (visibleTimer < textVisibleDuration)
        {
            if (Time.timeScale > 0f)
            {
                visibleTimer += Time.deltaTime;
            }
            yield return null;
        }

        float fadeTimer = 0f;
        float duration = Mathf.Max(0.05f, textFadeDuration);
        Color startColor = targetText.color;

        while (fadeTimer < duration)
        {
            if (Time.timeScale > 0f)
            {
                fadeTimer += Time.deltaTime;
                float alpha = Mathf.Lerp(1f, 0f, fadeTimer / duration);
                targetText.color = new Color(startColor.r, startColor.g, startColor.b, alpha);
            }
            yield return null;
        }

        HideSelectionTextImmediate();
    }

    private void HideSelectionTextImmediate()
    {
        if (fadeRoutine != null)
        {
            StopCoroutine(fadeRoutine);
            fadeRoutine = null;
        }

        if (builtInSelectedText != null)
        {
            Color c = builtInSelectedText.color;
            c.a = 0f;
            builtInSelectedText.color = c;
            builtInSelectedText.gameObject.SetActive(false);
        }

        if (customSelectedText != null)
        {
            Color c = customSelectedText.color;
            c.a = 0f;
            customSelectedText.color = c;
            customSelectedText.gameObject.SetActive(false);
        }
    }

    // ---------------------------------------------------------------
    //  BUILT-IN CANVAS & PROCEDURAL ICON GENERATION
    // ---------------------------------------------------------------
    private void EnsureBuiltInUI()
    {
        if (builtInCanvas != null) return;

        builtInCanvas = new GameObject("JolenInventoryCanvas");
        builtInCanvas.transform.SetParent(transform, false);

        Canvas canvas = builtInCanvas.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 22;

        CanvasScaler scaler = builtInCanvas.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        GameObject boxObj = new GameObject("InventoryBox", typeof(RectTransform), typeof(Image));
        boxObj.transform.SetParent(builtInCanvas.transform, false);

        builtInBoxRect = boxObj.GetComponent<RectTransform>();
        builtInBoxRect.anchorMin = new Vector2(0.5f, 0f);
        builtInBoxRect.anchorMax = new Vector2(0.5f, 0f);
        builtInBoxRect.pivot = new Vector2(0.5f, 0f);
        builtInBoxRect.anchoredPosition = boxAnchoredPosition;
        builtInBoxRect.sizeDelta = new Vector2(180f, 88f);

        Image boxBg = boxObj.GetComponent<Image>();
        boxBg.color = boxBackgroundColor;
        boxBg.raycastTarget = false;

        Outline boxBorder = boxObj.AddComponent<Outline>();
        boxBorder.effectColor = boxBorderColor;
        boxBorder.effectDistance = new Vector2(2.5f, -2.5f);

        GameObject textObj = new GameObject("SelectedJolenText", typeof(RectTransform));
        textObj.transform.SetParent(builtInCanvas.transform, false);

        RectTransform textRt = textObj.GetComponent<RectTransform>();
        textRt.anchorMin = new Vector2(0f, 0f);
        textRt.anchorMax = new Vector2(0f, 0f);
        textRt.pivot = new Vector2(0f, 0f);
        textRt.anchoredPosition = selectionTextPosition;
        textRt.sizeDelta = new Vector2(540f, 70f);

        builtInSelectedText = textObj.AddComponent<TextMeshProUGUI>();
        if (uiFont != null) builtInSelectedText.font = uiFont;
        builtInSelectedText.fontSize = selectionTextFontSize;
        builtInSelectedText.fontStyle = FontStyles.Bold;
        builtInSelectedText.alignment = TextAlignmentOptions.BottomLeft;
        builtInSelectedText.color = Color.white;
        builtInSelectedText.outlineWidth = 0.28f;
        builtInSelectedText.outlineColor = Color.black;
        builtInSelectedText.raycastTarget = false;
        textObj.SetActive(false);

        builtInCanvas.SetActive(uiVisible);
    }

    private SlotView CreateBuiltInSlot()
    {
        GameObject slotObj = new GameObject("BuiltInJolenSlot", typeof(RectTransform), typeof(Image));
        slotObj.transform.SetParent(builtInBoxRect, false);

        RectTransform rt = slotObj.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = slotSize;

        Image cardImg = slotObj.GetComponent<Image>();
        cardImg.color = unselectedCardColor;
        cardImg.raycastTarget = false;

        GameObject iconObj = new GameObject("Icon", typeof(RectTransform), typeof(Image));
        iconObj.transform.SetParent(slotObj.transform, false);

        RectTransform iconRt = iconObj.GetComponent<RectTransform>();
        iconRt.anchorMin = new Vector2(0.5f, 0.5f);
        iconRt.anchorMax = new Vector2(0.5f, 0.5f);
        iconRt.pivot = new Vector2(0.5f, 0.5f);
        iconRt.anchoredPosition = new Vector2(0f, 4f);
        iconRt.sizeDelta = new Vector2(slotSize.x * 0.68f, slotSize.y * 0.68f);

        Image iconImg = iconObj.GetComponent<Image>();
        iconImg.preserveAspect = true;
        iconImg.raycastTarget = false;

        GameObject labelObj = new GameObject("CodeLabel", typeof(RectTransform));
        labelObj.transform.SetParent(slotObj.transform, false);

        RectTransform labelRt = labelObj.GetComponent<RectTransform>();
        labelRt.anchorMin = new Vector2(0f, 0f);
        labelRt.anchorMax = new Vector2(1f, 0f);
        labelRt.pivot = new Vector2(0.5f, 0f);
        labelRt.anchoredPosition = new Vector2(0f, 2f);
        labelRt.sizeDelta = new Vector2(0f, 22f);

        TextMeshProUGUI tmp = labelObj.AddComponent<TextMeshProUGUI>();
        if (uiFont != null) tmp.font = uiFont;
        tmp.fontSize = 18f;
        tmp.fontStyle = FontStyles.Bold;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = Color.white;
        tmp.outlineWidth = 0.3f;
        tmp.outlineColor = Color.black;
        tmp.raycastTarget = false;

        return new SlotView
        {
            root = slotObj,
            rect = rt,
            cardImage = cardImg,
            iconImage = iconImg,
            label = tmp
        };
    }

    private Sprite GetOrCreateStarSprite()
    {
        if (starSprite != null) return starSprite;

        int size = 128;
        starTexture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        starTexture.filterMode = FilterMode.Bilinear;

        Vector2 center = new Vector2(size * 0.5f, size * 0.5f);
        float outerCoinR = size * 0.44f;
        float borderR = size * 0.48f;

        Color clear = new Color(0f, 0f, 0f, 0f);
        Color darkRim = new Color(0.28f, 0.20f, 0.05f, 1f);
        Color goldBase = new Color(0.95f, 0.76f, 0.22f, 1f);
        Color goldHighlight = new Color(1f, 0.93f, 0.55f, 1f);
        Color starFill = new Color(0.76f, 0.56f, 0.10f, 1f);

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                Vector2 p = new Vector2(x + 0.5f, y + 0.5f) - center;
                float dist = p.magnitude;

                if (dist > borderR)
                {
                    starTexture.SetPixel(x, y, clear);
                }
                else if (dist > outerCoinR)
                {
                    starTexture.SetPixel(x, y, darkRim);
                }
                else
                {
                    float angle = Mathf.Atan2(p.y, p.x) - (Mathf.PI * 0.5f);
                    float sector = Mathf.Repeat(angle, Mathf.PI * 0.4f) - (Mathf.PI * 0.2f);
                    float starEdge = Mathf.Lerp(size * 0.34f, size * 0.14f, Mathf.Abs(sector) / (Mathf.PI * 0.2f));

                    if (dist <= starEdge)
                    {
                        starTexture.SetPixel(x, y, starFill);
                    }
                    else
                    {
                        float grad = Mathf.Clamp01((p.y / outerCoinR) * 0.5f + 0.5f);
                        starTexture.SetPixel(x, y, Color.Lerp(goldBase, goldHighlight, grad));
                    }
                }
            }
        }

        starTexture.Apply();
        starSprite = Sprite.Create(starTexture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
        return starSprite;
    }

    private Sprite GetOrCreateHeartSprite()
    {
        if (heartSprite != null) return heartSprite;

        int size = 128;
        heartTexture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        heartTexture.filterMode = FilterMode.Bilinear;

        Color clear = new Color(0f, 0f, 0f, 0f);
        Color fill = new Color(0.62f, 0.46f, 0.42f, 1f);
        Color rim = new Color(0.32f, 0.22f, 0.20f, 1f);

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float nx = ((x + 0.5f) / size - 0.5f) * 2.5f;
                float ny = ((y + 0.5f) / size - 0.45f) * 2.5f;

                float a = nx * nx + ny * ny - 1f;
                float val = a * a * a - nx * nx * ny * ny * ny;

                if (val <= 0f)
                {
                    heartTexture.SetPixel(x, y, val > -0.18f ? rim : fill);
                }
                else
                {
                    heartTexture.SetPixel(x, y, clear);
                }
            }
        }

        heartTexture.Apply();
        heartSprite = Sprite.Create(heartTexture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
        return heartSprite;
    }

    private Sprite GetOrCreateMarbleSprite()
    {
        if (marbleSprite != null) return marbleSprite;

        int size = 128;
        marbleTexture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        marbleTexture.filterMode = FilterMode.Bilinear;

        Vector2 center = new Vector2(size * 0.5f, size * 0.5f);
        float radius = size * 0.43f;
        float borderR = size * 0.47f;
        Vector2 gleamPos = new Vector2(size * 0.36f, size * 0.66f);

        Color clear = new Color(0f, 0f, 0f, 0f);
        Color rim = new Color(0.12f, 0.12f, 0.14f, 1f);

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                Vector2 p = new Vector2(x + 0.5f, y + 0.5f);
                float dist = Vector2.Distance(p, center);

                if (dist > borderR)
                {
                    marbleTexture.SetPixel(x, y, clear);
                }
                else if (dist > radius)
                {
                    marbleTexture.SetPixel(x, y, rim);
                }
                else
                {
                    float shade = Mathf.Lerp(1f, 0.62f, dist / radius);
                    float gleam = Mathf.Clamp01(1f - (Vector2.Distance(p, gleamPos) / (size * 0.14f)));
                    Color c = Color.Lerp(new Color(shade, shade, shade, 1f), Color.white, gleam * 0.75f);
                    marbleTexture.SetPixel(x, y, c);
                }
            }
        }

        marbleTexture.Apply();
        marbleSprite = Sprite.Create(marbleTexture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
        return marbleSprite;
    }
}