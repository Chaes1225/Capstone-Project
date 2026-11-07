using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;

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

    // This list keeps track of all the UI icons currently on screen
    private List<GameObject> spawnedIcons = new List<GameObject>();

    void Awake()
    {
        if (Instance == null) Instance = this;
        else Destroy(gameObject);
    }

    // Called when the player picks up ammo
    public void AddAmmoIcon(Sprite rockSprite)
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
        }

        // 3. Add it to our list so we remember it is there
        spawnedIcons.Add(newIcon);

        UpdateIconSizes();
    }

    // Called when the player fires the slingshot
    public void RemoveAmmoIcon()
    {
        if (spawnedIcons.Count > 0)
        {
            // Remove the first icon in the list (index 0) = the oldest ammo, matching PlayerShoot's "Fire Oldest First"
            GameObject iconToRemove = spawnedIcons[0];
            spawnedIcons.RemoveAt(0);
            Destroy(iconToRemove);
        }

        UpdateIconSizes();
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