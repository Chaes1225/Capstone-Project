using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

[System.Serializable]
public class JolenItem
{
    public int sourceIndex;          // which target jolen it came from (0 = your starting jolen)
    public JolenWeightClass weight;
    public Color color;
    public bool isStarter;           // true for the jolen you begin the round with
}

// Holds every jolen you own this round: your starting jolen plus each one you knock out of the circle.
// The Shoot script scrolls through it with the mouse wheel and equips the selected jolen.
public class JolenInventory : MonoBehaviour
{
    [Header("Hotbar UI")]
    [Tooltip("ON = the script builds its own hotbar at the bottom of the screen. Nothing else to set up")]
    [SerializeField] private bool useBuiltInUI = true;
    [SerializeField] private Vector2 slotSize = new Vector2(70f, 70f);
    [SerializeField] private float slotSpacing = 12f;
    [SerializeField] private float bottomMargin = 30f;
    [SerializeField] private int labelFontSize = 28;

    [Header("Custom Images (Built-In UI)")]
    [Tooltip("Image behind the whole hotbar (for example your paper panel). Leave empty for no background")]
    [SerializeField] private Sprite panelBackgroundSprite;
    [SerializeField] private Color panelBackgroundColor = Color.white;
    [Tooltip("Space between the slots and the edge of the background image")]
    [SerializeField] private float panelPadding = 16f;
    [Tooltip("Frame image used for every slot. Leave empty for a plain colored square")]
    [SerializeField] private Sprite slotSprite;
    [Tooltip("ON = the slot image is tinted with the jolen's color. OFF = the slot image keeps its own colors")]
    [SerializeField] private bool tintSlotSprite = true;
    [Tooltip("Picture of the jolen drawn inside each slot (tinted with the jolen's color). Leave empty to skip")]
    [SerializeField] private Sprite jolenIconSprite;
    [SerializeField] private float iconPadding = 8f;

    [Header("Custom UI (only when Use Built-In UI is OFF)")]
    [Tooltip("Parent with a Horizontal Layout Group. One slot is created per jolen")]
    [SerializeField] private Transform slotContainer;
    [Tooltip("Slot prefab with an Image and a TextMeshProUGUI inside")]
    [SerializeField] private GameObject slotPrefab;

    [Header("Selected Jolen Text (optional)")]
    [SerializeField] private TextMeshProUGUI selectedInfoText;

    [Header("Slot Look")]
    [SerializeField] private float selectedScale = 1.25f;
    [SerializeField] private float selectedAlpha = 1f;
    [SerializeField] private float unselectedAlpha = 0.55f;

    private readonly List<JolenItem> items = new List<JolenItem>();
    private readonly List<GameObject> slotObjects = new List<GameObject>();
    private int equippedIndex = 0;

    private GameObject builtInCanvas;
    private RectTransform builtInPanel;
    private Image backgroundImage;
    private bool uiVisible = true;

    public int Count => items.Count;
    public int StoredCount => Mathf.Max(0, items.Count - 1);

    public JolenItem Equipped
    {
        get
        {
            return (equippedIndex >= 0 && equippedIndex < items.Count) ? items[equippedIndex] : null;
        }
    }

    // New round: only your starting jolen
    public void ResetInventory(JolenWeightClass startWeight, Color startColor)
    {
        items.Clear();
        items.Add(new JolenItem
        {
            sourceIndex = 0,
            weight = startWeight,
            color = startColor,
            isStarter = true
        });
        equippedIndex = 0;

        RebuildUI();
    }

    // A jolen was knocked out of the circle: store it
    public void Add(int sourceIndex, JolenWeightClass weight, Color color)
    {
        items.Add(new JolenItem
        {
            sourceIndex = sourceIndex,
            weight = weight,
            color = color,
            isStarter = false
        });

        RebuildUI();
    }

    // Moves the selection (+1 = next, -1 = previous, wraps around) and returns the newly selected jolen
    public JolenItem Cycle(int direction)
    {
        if (items.Count <= 1) return null;

        equippedIndex = ((equippedIndex + direction) % items.Count + items.Count) % items.Count;
        RefreshUI();

        return Equipped;
    }

    // The GameManager hides the hotbar in menus and on the win / game over screens
    public void SetUIVisible(bool visible)
    {
        uiVisible = visible;
        if (builtInCanvas != null) builtInCanvas.SetActive(visible);
    }

    private void OnDestroy()
    {
        if (builtInCanvas != null) Destroy(builtInCanvas);
    }

    // ---------------------------------------------------------------
    //  UI
    // ---------------------------------------------------------------
    private void EnsureBuiltInUI()
    {
        if (builtInCanvas != null) return;

        builtInCanvas = new GameObject("JolenInventoryCanvas");
        builtInCanvas.transform.SetParent(transform, false);

        Canvas canvas = builtInCanvas.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 20;

        CanvasScaler scaler = builtInCanvas.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        GameObject panelObj = new GameObject("Hotbar", typeof(RectTransform));
        panelObj.transform.SetParent(builtInCanvas.transform, false);

        builtInPanel = panelObj.GetComponent<RectTransform>();
        builtInPanel.anchorMin = new Vector2(0.5f, 0f);
        builtInPanel.anchorMax = new Vector2(0.5f, 0f);
        builtInPanel.pivot = new Vector2(0.5f, 0f);
        builtInPanel.anchoredPosition = new Vector2(0f, bottomMargin);
        builtInPanel.sizeDelta = Vector2.zero;

        // Optional background image behind the slots
        GameObject bgObj = new GameObject("Background", typeof(RectTransform), typeof(Image));
        bgObj.transform.SetParent(builtInPanel, false);
        bgObj.transform.SetAsFirstSibling();

        RectTransform bgRt = bgObj.GetComponent<RectTransform>();
        bgRt.anchorMin = new Vector2(0.5f, 0f);
        bgRt.anchorMax = new Vector2(0.5f, 0f);
        bgRt.pivot = new Vector2(0.5f, 0f);

        backgroundImage = bgObj.GetComponent<Image>();
        backgroundImage.raycastTarget = false;
        backgroundImage.gameObject.SetActive(false);

        builtInCanvas.SetActive(uiVisible);
    }

    private GameObject CreateBuiltInSlot(int index, int totalCount)
    {
        GameObject slot = new GameObject("Slot_" + index, typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
        slot.transform.SetParent(builtInPanel, false);

        RectTransform rt = slot.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0f);
        rt.anchorMax = new Vector2(0.5f, 0f);
        rt.pivot = new Vector2(0.5f, 0f);
        rt.sizeDelta = slotSize;

        // Centered row
        float step = slotSize.x + slotSpacing;
        float x = (index - (totalCount - 1) * 0.5f) * step;
        rt.anchoredPosition = new Vector2(x, 0f);

        Image frame = slot.GetComponent<Image>();
        frame.raycastTarget = false;
        if (slotSprite != null)
        {
            frame.sprite = slotSprite;
            frame.type = (slotSprite.border != Vector4.zero) ? Image.Type.Sliced : Image.Type.Simple;
            frame.preserveAspect = false;
        }

        // Optional jolen picture drawn inside the frame
        if (jolenIconSprite != null)
        {
            GameObject iconObj = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            iconObj.transform.SetParent(slot.transform, false);

            RectTransform iconRt = iconObj.GetComponent<RectTransform>();
            iconRt.anchorMin = Vector2.zero;
            iconRt.anchorMax = Vector2.one;
            iconRt.offsetMin = new Vector2(iconPadding, iconPadding);
            iconRt.offsetMax = new Vector2(-iconPadding, -iconPadding);

            Image icon = iconObj.GetComponent<Image>();
            icon.sprite = jolenIconSprite;
            icon.preserveAspect = true;
            icon.raycastTarget = false;
        }

        GameObject labelObj = new GameObject("Label", typeof(RectTransform));
        labelObj.transform.SetParent(slot.transform, false);

        RectTransform labelRt = labelObj.GetComponent<RectTransform>();
        labelRt.anchorMin = Vector2.zero;
        labelRt.anchorMax = Vector2.one;
        labelRt.offsetMin = Vector2.zero;
        labelRt.offsetMax = Vector2.zero;

        TextMeshProUGUI label = labelObj.AddComponent<TextMeshProUGUI>();
        label.alignment = TextAlignmentOptions.Center;
        label.fontSize = labelFontSize;
        label.fontStyle = FontStyles.Bold;
        label.color = Color.white;
        label.raycastTarget = false;

        return slot;
    }

    private void RebuildUI()
    {
        foreach (GameObject slot in slotObjects)
        {
            if (slot != null) Destroy(slot);
        }
        slotObjects.Clear();

        bool custom = !useBuiltInUI && slotPrefab != null && slotContainer != null;

        if (!custom) EnsureBuiltInUI();

        for (int i = 0; i < items.Count; i++)
        {
            JolenItem item = items[i];

            GameObject slotObj = custom
                ? Instantiate(slotPrefab, slotContainer)
                : CreateBuiltInSlot(i, items.Count);

            slotObjects.Add(slotObj);

            Image img = slotObj.GetComponent<Image>();
            TextMeshProUGUI txt = slotObj.GetComponentInChildren<TextMeshProUGUI>();

            Color jolenColor = JolenWeightSettings.DisplayColor(item.color, item.weight);

            Transform iconTransform = slotObj.transform.Find("Icon");
            if (!custom && iconTransform != null)
            {
                // Frame keeps its own look, the jolen picture carries the jolen's color
                Image icon = iconTransform.GetComponent<Image>();
                if (icon != null) icon.color = jolenColor;
                if (img != null) img.color = (slotSprite != null) ? Color.white : new Color(0f, 0f, 0f, 0.45f);
            }
            else if (img != null)
            {
                bool keepSpriteColors = !custom && slotSprite != null && !tintSlotSprite;
                img.color = keepSpriteColors ? Color.white : jolenColor;
            }

            if (txt != null)
            {
                string label = item.isStarter ? "S" : i.ToString();
                txt.text = (item.weight == JolenWeightClass.Heavy) ? label + "H" : label;
            }
        }

        UpdateBackground();
        RefreshUI();
    }

    private void UpdateBackground()
    {
        if (backgroundImage == null) return;

        bool show = !(!useBuiltInUI && slotPrefab != null && slotContainer != null) && panelBackgroundSprite != null;
        backgroundImage.gameObject.SetActive(show);

        if (!show)
        {
            builtInPanel.anchoredPosition = new Vector2(0f, bottomMargin);
            return;
        }

        backgroundImage.sprite = panelBackgroundSprite;
        backgroundImage.color = panelBackgroundColor;
        backgroundImage.type = (panelBackgroundSprite.border != Vector4.zero) ? Image.Type.Sliced : Image.Type.Simple;

        int count = Mathf.Max(1, items.Count);
        float rowWidth = count * slotSize.x + (count - 1) * slotSpacing;
        float extraForSelected = slotSize.x * (selectedScale - 1f);
        float width = rowWidth + extraForSelected + panelPadding * 2f;
        float height = slotSize.y * selectedScale + panelPadding * 2f;

        RectTransform bgRt = backgroundImage.rectTransform;
        bgRt.sizeDelta = new Vector2(width, height);
        bgRt.anchoredPosition = new Vector2(0f, -panelPadding);

        // Lift the row so the background (which extends below it) stays above the bottom margin
        builtInPanel.anchoredPosition = new Vector2(0f, bottomMargin + panelPadding);
    }

    private void RefreshUI()
    {
        for (int i = 0; i < slotObjects.Count; i++)
        {
            if (slotObjects[i] == null) continue;

            bool selected = (i == equippedIndex);

            CanvasGroup cg = slotObjects[i].GetComponent<CanvasGroup>();
            if (cg == null) cg = slotObjects[i].AddComponent<CanvasGroup>();

            cg.alpha = selected ? selectedAlpha : unselectedAlpha;
            slotObjects[i].transform.localScale = Vector3.one * (selected ? selectedScale : 1f);
        }

        if (selectedInfoText != null)
        {
            JolenItem item = Equipped;
            if (item == null)
            {
                selectedInfoText.text = "";
            }
            else
            {
                string type = (item.weight == JolenWeightClass.Heavy) ? "Heavy" : "Normal";
                string source = item.isStarter ? "starting jolen" : $"knocked-out jolen #{item.sourceIndex}";
                selectedInfoText.text = $"Selected: {type} {source} ({equippedIndex + 1}/{items.Count})";
            }
        }
    }
}
