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

    [Header("Energy Panel (teaching)")]
    [Tooltip("Shows STORED ENERGY while you pull and MOTION ENERGY after you shoot, so the player sees energy change form.")]
    [SerializeField] private bool showEnergyPanel = true;
    [Tooltip("Where the panel sits, measured from the bottom-left corner of the screen.")]
    [SerializeField] private Vector2 energyPanelPosition = new Vector2(330f, 62f);
    [SerializeField] private Vector2 energyPanelSize = new Vector2(380f, 112f);
    [SerializeField] private float energyFontSize = 19f;
    [SerializeField] private Color energyPanelColor = new Color(0.1f, 0.08f, 0.06f, 0.55f);
    [SerializeField] private Color storedEnergyColor = new Color(1f, 0.55f, 0.1f, 1f);
    [SerializeField] private Color motionEnergyColor = new Color(0.35f, 0.85f, 1f, 1f);
    [Tooltip("How long the motion energy stays on screen after a shot (seconds).")]
    [SerializeField] private float motionEnergyHoldSeconds = 2.5f;
    [Tooltip("Optional. Leave empty to use the Weight Font, or the Chalk font if it is found.")]
    [SerializeField] private TMP_FontAsset energyFont;

    private GameObject energyRoot;
    private CanvasGroup energyGroup;
    private RectTransform storedFill, motionFill;
    private TextMeshProUGUI storedLabel, motionLabel, infoLabel;
    [Header("Out of Rocks Hint")]
    [Tooltip("Shown when the ammo panel is empty. The Game Manager decides when (Show Empty Hint).")]
    [SerializeField] private string emptyHintText = "Out of rocks!\nRoam around to find some.";
    [SerializeField] private float emptyHintFontSize = 42f;
    [SerializeField] private Color emptyHintColor = new Color(1f, 0.92f, 0.6f, 1f);
    [Tooltip("Where the hint sits, from the bottom-center of the screen (pixels).")]
    [SerializeField] private Vector2 emptyHintPosition = new Vector2(0f, 260f);
    [SerializeField] private Vector2 emptyHintSize = new Vector2(900f, 130f);
    private GameObject emptyHintRoot;
    private TextMeshProUGUI emptyHintLabel;

    public void SetEmptyHint(bool show)
    {
        if (show && emptyHintRoot == null) BuildEmptyHint();
        if (emptyHintRoot != null && emptyHintRoot.activeSelf != show) emptyHintRoot.SetActive(show);
    }

    private void BuildEmptyHint()
    {
        if (hudPanelContainer == null) return;
        Canvas canvas = hudPanelContainer.GetComponentInParent<Canvas>();
        if (canvas == null) return;

        emptyHintRoot = new GameObject("EmptyHint", typeof(RectTransform), typeof(CanvasGroup));
        emptyHintRoot.transform.SetParent(canvas.rootCanvas.transform, false);
        emptyHintRoot.GetComponent<CanvasGroup>().blocksRaycasts = false;
        RectTransform rt = (RectTransform)emptyHintRoot.transform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
        rt.pivot = new Vector2(0.5f, 0f);
        rt.anchoredPosition = emptyHintPosition;
        rt.sizeDelta = emptyHintSize;

        Image bg = emptyHintRoot.AddComponent<Image>();
        bg.color = new Color(0f, 0f, 0f, 0.45f);
        bg.raycastTarget = false;

        emptyHintLabel = CreateEnergyText("Label", emptyHintRoot.transform);
        emptyHintLabel.enableWordWrapping = true;
        emptyHintLabel.alignment = TextAlignmentOptions.Center;
        emptyHintLabel.fontSize = emptyHintFontSize;
        emptyHintLabel.color = emptyHintColor;
        emptyHintLabel.text = emptyHintText;
        RectTransform lr = emptyHintLabel.rectTransform;
        lr.anchorMin = Vector2.zero;
        lr.anchorMax = Vector2.one;
        lr.offsetMin = new Vector2(10f, 4f);
        lr.offsetMax = new Vector2(-10f, -4f);

        emptyHintRoot.SetActive(false);
    }

    private void PulseEmptyHint()
    {
        if (emptyHintRoot == null || !emptyHintRoot.activeSelf) return;
        CanvasGroup g = emptyHintRoot.GetComponent<CanvasGroup>();
        g.alpha = 0.75f + 0.25f * Mathf.Sin(Time.unscaledTime * 4f);
    }

    private RectTransform goalMarker;
    private Image goalMarkerImage;
    private float goalEnergy;      // energy the aimed armored target needs (0 = none)

    [Header("Energy Goal (armored targets)")]
    [Tooltip("The marker on the stored-energy bar that shows what the target you aim at needs.")]
    [SerializeField] private Color goalMarkerColor = new Color(1f, 1f, 1f, 1f);
    [Tooltip("The marker turns this color when your pull is enough.")]
    [SerializeField] private Color goalReachedColor = new Color(0.3f, 1f, 0.4f, 1f);
    [SerializeField] private float goalMarkerWidth = 5f;
    private float storedShown, storedTarget, motionShown, motionTarget, energyMax = 1f;
    private float showUntil;       // time (unscaled) until which the panel stays visible after a shot
    private bool pulling;

    // This list keeps track of all the UI icons currently on screen (same order as PlayerShoot's inventory)
    private List<GameObject> spawnedIcons = new List<GameObject>();
    private int selectedIndex = 0;

    void Awake()
    {
        if (Instance == null) Instance = this;
        else Destroy(gameObject);
    }

    // ================= ENERGY PANEL =================

    /// <summary>Called every frame while pulling: shows the stored (potential) energy.</summary>
    public void ShowPull(float energy, float maxEnergy, float mass, float speed, float goal = 0f)
    {
        if (!showEnergyPanel) return;
        BuildEnergyPanel();
        if (energyRoot == null) return;

        goalEnergy = goal;
        pulling = true;
        energyMax = Mathf.Max(0.01f, maxEnergy);
        storedTarget = energy;
        motionTarget = 0f;
        motionShown = 0f;
        energyGroup.alpha = 1f;
        energyRoot.SetActive(true);
        infoLabel.text = "Rock " + mass.ToString("0.0") + " kg    Speed " + speed.ToString("0.0") + " m/s";
    }

    /// <summary>Called when the rock is released: the stored energy turns into motion energy.</summary>
    public void ShowRelease(float energy, float maxEnergy, float mass, float speed)
    {
        if (!showEnergyPanel) return;
        BuildEnergyPanel();
        if (energyRoot == null) return;

        pulling = false;
        goalEnergy = 0f;
        energyMax = Mathf.Max(0.01f, maxEnergy);
        storedShown = energy;      // start from what was stored...
        storedTarget = 0f;         // ...and drain it
        motionShown = 0f;
        motionTarget = energy;     // ...into motion energy
        showUntil = Time.unscaledTime + motionEnergyHoldSeconds;
        energyGroup.alpha = 1f;
        energyRoot.SetActive(true);
        infoLabel.text = "Rock " + mass.ToString("0.0") + " kg    Speed " + speed.ToString("0.0") + " m/s";
    }

    /// <summary>Hides the panel right away (shot cancelled, level ended, paused...).</summary>
    public void HideEnergyPanel()
    {
        pulling = false;
        storedShown = storedTarget = motionShown = motionTarget = 0f;
        showUntil = 0f;
        if (energyRoot != null) energyRoot.SetActive(false);
    }

    void Update()
    {
        PulseEmptyHint();
        if (energyRoot == null || !energyRoot.activeSelf) return;

        float dt = Time.unscaledDeltaTime;
        storedShown = pulling ? storedTarget : Mathf.MoveTowards(storedShown, storedTarget, energyMax * 2.5f * dt);
        motionShown = Mathf.MoveTowards(motionShown, motionTarget, energyMax * 2.5f * dt);

        SetFill(storedFill, storedShown / energyMax);
        SetFill(motionFill, motionShown / energyMax);
        bool hasGoal = pulling && goalEnergy > 0f;
        if (goalMarker != null)
        {
            goalMarker.gameObject.SetActive(hasGoal);
            if (hasGoal)
            {
                float f = Mathf.Clamp01(goalEnergy / energyMax);
                goalMarker.anchorMin = new Vector2(f, 0f);
                goalMarker.anchorMax = new Vector2(f, 1f);
                goalMarkerImage.color = storedShown >= goalEnergy ? goalReachedColor : goalMarkerColor;
            }
        }
        if (hasGoal)
            storedLabel.text = "YOUR PULL " + Mathf.RoundToInt(storedShown) + " J   /   NEEDS " + Mathf.RoundToInt(goalEnergy) + " J" + (storedShown >= goalEnergy ? "  OK!" : "");
        else
            storedLabel.text = "STORED ENERGY   " + Mathf.RoundToInt(storedShown) + " J";
        motionLabel.text = "MOTION ENERGY   " + Mathf.RoundToInt(motionShown) + " J";

        if (!pulling)
        {
            float left = showUntil - Time.unscaledTime;
            if (left <= 0f) energyRoot.SetActive(false);
            else energyGroup.alpha = Mathf.Clamp01(left / 0.6f);   // fades during the last 0.6 s
        }
    }

    private static void SetFill(RectTransform fill, float fraction)
    {
        if (fill == null) return;
        fill.anchorMax = new Vector2(Mathf.Clamp01(fraction), 1f);
    }

    private void BuildEnergyPanel()
    {
        if (energyRoot != null) return;
        if (hudPanelContainer == null) return;

        Canvas canvas = hudPanelContainer.GetComponentInParent<Canvas>();
        if (canvas == null) return;
        Transform parent = canvas.rootCanvas.transform;

        energyRoot = new GameObject("EnergyPanel", typeof(RectTransform), typeof(CanvasGroup));
        energyRoot.transform.SetParent(parent, false);
        energyGroup = energyRoot.GetComponent<CanvasGroup>();
        energyGroup.blocksRaycasts = false;
        energyGroup.interactable = false;

        RectTransform rect = energyRoot.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = Vector2.zero;
        rect.pivot = Vector2.zero;
        rect.anchoredPosition = energyPanelPosition;
        rect.sizeDelta = energyPanelSize;

        Image bg = energyRoot.AddComponent<Image>();
        bg.color = energyPanelColor;
        bg.raycastTarget = false;

        // three rows, top to bottom: stored bar, motion bar, rock info
        CreateEnergyRow(energyRoot.transform, 0.64f, 1f, storedEnergyColor, out storedFill, out storedLabel);
        CreateEnergyRow(energyRoot.transform, 0.32f, 0.64f, motionEnergyColor, out motionFill, out motionLabel);

        // The goal marker: a thin line on the stored bar at the energy the aimed target needs
        GameObject markerGO = new GameObject("GoalMarker", typeof(RectTransform));
        markerGO.transform.SetParent(storedFill.parent, false);
        goalMarker = markerGO.GetComponent<RectTransform>();
        goalMarker.pivot = new Vector2(0.5f, 0.5f);
        goalMarker.sizeDelta = new Vector2(goalMarkerWidth, 0f);
        goalMarker.anchoredPosition = Vector2.zero;
        goalMarkerImage = markerGO.AddComponent<Image>();
        goalMarkerImage.color = goalMarkerColor;
        goalMarkerImage.raycastTarget = false;
        goalMarker.SetSiblingIndex(storedFill.GetSiblingIndex() + 1);   // above the fill, under the text
        markerGO.SetActive(false);

        infoLabel = CreateEnergyText("InfoLabel", energyRoot.transform);
        RectTransform ir = infoLabel.rectTransform;
        ir.anchorMin = new Vector2(0f, 0f);
        ir.anchorMax = new Vector2(1f, 0.32f);
        ir.offsetMin = new Vector2(10f, 2f);
        ir.offsetMax = new Vector2(-10f, 0f);
        infoLabel.alignment = TextAlignmentOptions.MidlineLeft;

        energyRoot.SetActive(false);
    }

    private void CreateEnergyRow(Transform parent, float yMin, float yMax, Color color, out RectTransform fill, out TextMeshProUGUI label)
    {
        GameObject row = new GameObject("EnergyRow", typeof(RectTransform));
        row.transform.SetParent(parent, false);
        RectTransform rr = row.GetComponent<RectTransform>();
        rr.anchorMin = new Vector2(0f, yMin);
        rr.anchorMax = new Vector2(1f, yMax);
        rr.offsetMin = new Vector2(8f, 3f);
        rr.offsetMax = new Vector2(-8f, -3f);

        Image track = row.AddComponent<Image>();
        track.color = new Color(0f, 0f, 0f, 0.35f);
        track.raycastTarget = false;

        GameObject fillGO = new GameObject("Fill", typeof(RectTransform));
        fillGO.transform.SetParent(row.transform, false);
        fill = fillGO.GetComponent<RectTransform>();
        fill.anchorMin = Vector2.zero;
        fill.anchorMax = new Vector2(0f, 1f);
        fill.offsetMin = fill.offsetMax = Vector2.zero;
        Image fillImg = fillGO.AddComponent<Image>();
        fillImg.color = color;
        fillImg.raycastTarget = false;

        label = CreateEnergyText("Label", row.transform);
        RectTransform lr = label.rectTransform;
        lr.anchorMin = Vector2.zero;
        lr.anchorMax = Vector2.one;
        lr.offsetMin = new Vector2(6f, 0f);
        lr.offsetMax = new Vector2(-6f, 0f);
        label.alignment = TextAlignmentOptions.MidlineLeft;
    }

    private TextMeshProUGUI CreateEnergyText(string objectName, Transform parent)
    {
        GameObject go = new GameObject(objectName, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        TextMeshProUGUI t = go.AddComponent<TextMeshProUGUI>();
        t.fontSize = energyFontSize;
        t.fontStyle = FontStyles.Bold;
        t.color = Color.white;
        t.raycastTarget = false;
        t.enableWordWrapping = false;
        t.outlineWidth = 0.25f;
        t.outlineColor = Color.black;

        TMP_FontAsset f = energyFont != null ? energyFont : weightFont;
        if (f == null)
        {
            // Use the Chalk font if it is loaded, so this panel matches the rest of the game
            TMP_FontAsset[] loaded = Resources.FindObjectsOfTypeAll<TMP_FontAsset>();
            for (int i = 0; i < loaded.Length; i++)
            {
                if (loaded[i] != null && loaded[i].name.ToLowerInvariant().Contains("chalk")) { f = loaded[i]; break; }
            }
        }
        if (f != null) t.font = f;
        return t;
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
        HideEnergyPanel();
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