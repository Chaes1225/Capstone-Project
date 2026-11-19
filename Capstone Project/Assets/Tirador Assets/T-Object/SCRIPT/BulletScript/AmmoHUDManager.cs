using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;
using TMPro;

public class AmmoHUDManager : MonoBehaviour
{
    public static AmmoHUDManager Instance;

    [Header("HUD Setup")]
    [Tooltip("Drag the HUD Panel here (the one with the Vertical Layout Group)")]
    public Transform hudPanelContainer;

    [Tooltip("Drag your new AmmoIconPrefab from the Project folder here")]
    public GameObject ammoIconPrefab;

    [Header("Icon Sizing")]
    [Tooltip("Icons are this size when there is plenty of room.")]
    [SerializeField] private float maxIconSize = 80f;
    [Tooltip("Icons never shrink below this, even with many ammo.")]
    [SerializeField] private float minIconSize = 30f;

    [Header("Selected Rock Highlight")]
    [Tooltip("Outline drawn around the rock that will be fired next.")]
    [SerializeField] private Color selectedOutlineColor = new Color(1f, 0.85f, 0.2f, 1f);
    [SerializeField] private float selectedOutlineSize = 4f;
    [Tooltip("The selected icon is drawn this much bigger.")]
    [SerializeField] private float selectedScale = 1.12f;
    [Tooltip("Rocks that are NOT selected are tinted with this color.")]
    [SerializeField] private Color unselectedTint = new Color(0.62f, 0.62f, 0.62f, 1f);

    [Header("Weight Labels")]
    [Tooltip("Show the weight of each rock on its icon, so the player can tell small, medium and big apart.")]
    [SerializeField] private bool showWeightLabels = true;
    [SerializeField] private float weightFontSize = 18f;
    [Tooltip("Optional. Assign the same font your other HUD text uses.")]
    [SerializeField] private TMP_FontAsset weightFont;

    // This list keeps track of all the UI icons currently on screen (same order as PlayerShoot's inventory)
    private List<GameObject> spawnedIcons = new List<GameObject>();
    private int selectedIndex = 0;

    void Awake()
    {
        if (Instance == null) Instance = this;
        else Destroy(gameObject);
    }

    // Called when the player picks up ammo
    public void AddAmmoIcon(Sprite rockSprite, float mass = -1f)
    {
        if (ammoIconPrefab == null || hudPanelContainer == null)
        {
            Debug.LogWarning("[AmmoHUDManager] Missing Ammo Icon Prefab or HUD Panel Container.", this);
            return;
        }

        // 1. Spawn a new icon UI element inside the HUD Panel container
        GameObject newIcon = Instantiate(ammoIconPrefab, hudPanelContainer);

        // 2. Change its picture to match the ammo we just picked up
        Image iconImage = newIcon.GetComponent<Image>();
        if (iconImage != null)
        {
            iconImage.sprite = rockSprite;
            iconImage.preserveAspect = true;

            // Outline used to highlight the selected rock (switched on/off in ApplySelection)
            Outline outline = newIcon.GetComponent<Outline>();
            if (outline == null) outline = newIcon.AddComponent<Outline>();
            outline.effectColor = selectedOutlineColor;
            outline.effectDistance = new Vector2(selectedOutlineSize, -selectedOutlineSize);
            outline.enabled = false;
        }

        // 3. Weight label (e.g. "1.2 kg")
        if (showWeightLabels && mass > 0f)
        {
            CreateWeightLabel(newIcon.transform, mass);
        }

        // 4. Add it to our list so we remember it is there
        spawnedIcons.Add(newIcon);

        UpdateIconSizes();
        ApplySelection();
    }

    // Called when the player fires the slingshot (removes the oldest icon)
    public void RemoveAmmoIcon()
    {
        RemoveAmmoIcon(0);
    }

    // Removes the icon at the given slot (the rock that was just fired)
    public void RemoveAmmoIcon(int index)
    {
        if (index >= 0 && index < spawnedIcons.Count)
        {
            GameObject iconToRemove = spawnedIcons[index];
            spawnedIcons.RemoveAt(index);
            if (iconToRemove != null) Destroy(iconToRemove);
        }

        UpdateIconSizes();
        ApplySelection();
    }

    /// <summary>Removes every icon from the panel (used when the player's ammo is reset between levels).</summary>
    public void ClearAllIcons()
    {
        for (int i = 0; i < spawnedIcons.Count; i++)
        {
            if (spawnedIcons[i] != null)
            {
                spawnedIcons[i].SetActive(false);   // disappears right away
                Destroy(spawnedIcons[i]);
            }
        }
        spawnedIcons.Clear();

        // Also remove any icon the list lost track of: every child of the panel that was made from the icon prefab
        if (hudPanelContainer != null && ammoIconPrefab != null)
        {
            string prefabName = ammoIconPrefab.name;
            for (int i = hudPanelContainer.childCount - 1; i >= 0; i--)
            {
                Transform child = hudPanelContainer.GetChild(i);
                if (child.name.StartsWith(prefabName))
                {
                    child.gameObject.SetActive(false);
                    Destroy(child.gameObject);
                }
            }
        }

        selectedIndex = 0;
    }

    /// <summary>Highlights the icon at this slot. Pass -1 for no selection.</summary>
    public void SetSelectedIndex(int index)
    {
        selectedIndex = index;
        ApplySelection();
    }

    private void ApplySelection()
    {
        for (int i = 0; i < spawnedIcons.Count; i++)
        {
            GameObject icon = spawnedIcons[i];
            if (icon == null) continue;

            bool selected = (i == selectedIndex);

            Image image = icon.GetComponent<Image>();
            if (image != null) image.color = selected ? Color.white : unselectedTint;

            Outline outline = icon.GetComponent<Outline>();
            if (outline != null) outline.enabled = selected;

            icon.transform.localScale = selected ? Vector3.one * selectedScale : Vector3.one;
        }
    }

    private void CreateWeightLabel(Transform iconTransform, float mass)
    {
        GameObject labelGO = new GameObject("WeightLabel", typeof(RectTransform));
        labelGO.transform.SetParent(iconTransform, false);

        RectTransform rect = labelGO.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0f, 0f);
        rect.anchorMax = new Vector2(1f, 0f);
        rect.pivot = new Vector2(0.5f, 0f);
        rect.sizeDelta = new Vector2(0f, weightFontSize + 8f);
        rect.anchoredPosition = new Vector2(0f, 2f);

        TextMeshProUGUI label = labelGO.AddComponent<TextMeshProUGUI>();
        label.text = mass.ToString("0.0") + " kg";
        label.fontSize = weightFontSize;
        label.fontStyle = FontStyles.Bold;
        label.alignment = TextAlignmentOptions.Center;
        label.color = Color.white;
        label.raycastTarget = false;
        label.enableWordWrapping = false;
        label.outlineWidth = 0.3f;
        label.outlineColor = Color.black;
        if (weightFont != null) label.font = weightFont;
    }

    /// <summary>
    /// Sizes every icon so they always fit inside the panel. One icon stays at maxIconSize
    /// (no stretching), and the icons shrink only as needed when more are added.
    /// Requires "Control Child Size" and "Child Force Expand" to be OFF on the layout group.
    /// </summary>
    private void UpdateIconSizes()
    {
        if (hudPanelContainer == null || spawnedIcons.Count == 0) return;

        RectTransform panelRect = hudPanelContainer as RectTransform;
        if (panelRect == null) return;

        float spacing = 0f;
        float padding = 0f;

        HorizontalOrVerticalLayoutGroup layout = hudPanelContainer.GetComponent<HorizontalOrVerticalLayoutGroup>();
        if (layout != null)
        {
            spacing = layout.spacing;
            padding = layout.padding.top + layout.padding.bottom;
        }

        int count = spawnedIcons.Count;
        float availableHeight = panelRect.rect.height - padding - (spacing * (count - 1));
        float size = Mathf.Clamp(availableHeight / count, minIconSize, maxIconSize);

        for (int i = 0; i < spawnedIcons.Count; i++)
        {
            if (spawnedIcons[i] == null) continue;

            RectTransform iconRect = spawnedIcons[i].transform as RectTransform;
            if (iconRect != null) iconRect.sizeDelta = new Vector2(size, size);
        }
    }
}