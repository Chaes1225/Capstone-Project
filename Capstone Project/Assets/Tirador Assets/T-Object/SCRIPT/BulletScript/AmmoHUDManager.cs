using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;
using TMPro;
#if UNITY_EDITOR
using UnityEditor;
#endif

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

    [Header("Weight Labels (removed: the text was unreadable on the icon)")]
    [Tooltip("Was: show the weight of each rock on its icon. The label creation was removed - see CreateWeightLabel, which is kept for reference.")]
    [SerializeField] private float weightFontSize = 18f;
    [Tooltip("Optional. Assign the same font your other HUD text uses.")]
    [SerializeField] private TMP_FontAsset weightFont;
    [Tooltip("Color of the weight number on each rock icon. Dark brown, because the ammo panel is cream. Use white only if your panel is dark.")]
    [SerializeField] private Color weightTextColor = new Color(0.22f, 0.12f, 0.05f, 1f);
    [Tooltip("Thickness of a dark edge around the weight number (0 = none). The Chalk font is thin, so a thick edge eats the letters.")]
    [SerializeField, Range(0f, 0.4f)] private float weightEdgeWidth = 0f;
    [Tooltip("Bold makes the Chalk font messy at small sizes. Leave it off.")]
    [SerializeField] private bool weightBold = false;
    [Tooltip("Puts the weight on a small dark tag at the bottom of the rock icon. This is the most readable look. Turn it off to write the number straight on the picture.")]
    [SerializeField] private bool weightBackground = true;
    [SerializeField] private Color weightBackgroundColor = new Color(0.1f, 0.06f, 0.03f, 0.8f);

    [Header("Energy Panel (teaching)")]
    [Tooltip("Shows STORED ENERGY while you pull and MOTION ENERGY after you shoot, so the player sees energy change form.")]
    [SerializeField] private bool showEnergyPanel = true;
    [Tooltip("Where the panel sits, measured from the bottom-left corner of the screen.")]
    [SerializeField] private Vector2 energyPanelPosition = new Vector2(330f, 62f);
    [Tooltip("Size of the whole panel (battery bars + text).")]
    [SerializeField] private Vector2 panelSize = new Vector2(400f, 150f);
    [SerializeField] private float energyFontSize = 19f;
    [SerializeField] private Color energyPanelColor = new Color(0.1f, 0.08f, 0.06f, 0.55f);
    [SerializeField] private Color storedEnergyColor = new Color(1f, 0.55f, 0.1f, 1f);
    [SerializeField] private Color motionEnergyColor = new Color(0.35f, 0.85f, 1f, 1f);
    [Tooltip("How long the motion energy stays on screen after a shot (seconds).")]
    [SerializeField] private float motionEnergyHoldSeconds = 2.5f;
    [Tooltip("Optional. Leave empty to use the Weight Font, or the Chalk font if it is found.")]
    [SerializeField] private TMP_FontAsset energyFont;

    [Tooltip("How visible the empty battery panel is while the player is NOT pulling (0 = hidden, 0.4 = a faint empty battery always on screen).")]
    [SerializeField, Range(0f, 1f)] private float idleAlpha = 0f;
    [Tooltip("Optional. The panel you built in the scene (right-click this component > Build Energy Panel In Scene). Move and resize that object in the Scene window. Leave empty and the game builds one by itself.")]
    [SerializeField] private RectTransform energyPanelObject;
    private bool panelShown;
    private bool demoOn;
    private float demoTime;

    /// <summary>The battery panel's rectangle (the tutorial uses it to know when it is being pointed at).</summary>
    public RectTransform PanelRect { get { return energyPanelObject; } }

    /// <summary>Tutorial: show a slow demo fill so the player sees the battery before pulling. A real pull takes over.</summary>
    public void SetDemo(bool on)
    {
        if (demoOn == on) return;
        demoOn = on;
        demoTime = 0f;
        if (!on && !panelShown)
        {
            ClearBatteries();
            if (energyGroup != null) energyGroup.alpha = idleAlpha;
        }
    }
    private GameObject energyRoot;
    private CanvasGroup energyGroup;
    private Battery storedBattery, motionBattery;
    private TextMeshProUGUI storedLabel, motionLabel, infoLabel;

    [Header("Battery Bar (the power meter)")]
    [Tooltip("How many cells the battery has.")]
    [SerializeField, Range(8, 40)] private int batteryCells = 20;
    [Tooltip("Space between the cells (pixels).")]
    [SerializeField] private float cellGap = 3f;
    [Tooltip("Height of the STORED ENERGY battery (pixels).")]
    [SerializeField] private float storedBatteryHeight = 30f;
    [Tooltip("Height of the MOTION ENERGY battery (pixels).")]
    [SerializeField] private float motionBatteryHeight = 22f;
    [Tooltip("The first cells of a pull. The cells blend to the Stored Energy Color, then to the End Color at a full pull.")]
    [SerializeField] private Color storedStartColor = new Color(1f, 0.88f, 0.25f, 1f);
    [SerializeField] private Color storedEndColor = new Color(1f, 0.2f, 0.1f, 1f);
    [SerializeField] private Color batteryFrameColor = new Color(0.95f, 0.9f, 0.8f, 1f);
    [SerializeField] private Color batteryBodyColor = new Color(0.07f, 0.055f, 0.045f, 0.9f);
    [SerializeField] private Color emptyCellColor = new Color(1f, 1f, 1f, 0.07f);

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
    private bool pullLocked;       // teaching station: the pull is locked on a line

    // This list keeps track of all the UI icons currently on screen (same order as PlayerShoot's inventory)
    private List<GameObject> spawnedIcons = new List<GameObject>();
    private int selectedIndex = 0;

    void Start()
    {
        if (showEnergyPanel) BuildEnergyPanel();   // so the panel (and its place on screen) exists before the first pull
    }

    void Awake()
    {
        if (Instance == null) Instance = this;
        else Destroy(gameObject);
    }

    // ================= ENERGY PANEL =================

    /// <summary>Called every frame while pulling: shows the stored (potential) energy.</summary>
    public void ShowPull(float energy, float maxEnergy, float mass, float speed, float goal = 0f, bool locked = false)
    {
        if (!showEnergyPanel) return;
        BuildEnergyPanel();
        if (energyRoot == null) return;

        goalEnergy = goal;
        pullLocked = locked;
        pulling = true;
        energyMax = Mathf.Max(0.001f, maxEnergy);
        storedTarget = energy;
        motionTarget = 0f;
        motionShown = 0f;
        energyGroup.alpha = 1f;
        panelShown = true;
        infoLabel.text = "Rock " + PhysicsText.Mass(mass) + "    Speed " + speed.ToString("0.0") + " m/s";
    }

    /// <summary>Called when the rock is released: the stored energy turns into motion energy.</summary>
    public void ShowRelease(float energy, float maxEnergy, float mass, float speed)
    {
        if (!showEnergyPanel) return;
        BuildEnergyPanel();
        if (energyRoot == null) return;

        pulling = false;
        pullLocked = false;
        goalEnergy = 0f;
        energyMax = Mathf.Max(0.001f, maxEnergy);
        storedShown = energy;      // start from what was stored...
        storedTarget = 0f;         // ...and drain it
        motionShown = 0f;
        motionTarget = energy;     // ...into motion energy
        showUntil = Time.unscaledTime + motionEnergyHoldSeconds;
        energyGroup.alpha = 1f;
        panelShown = true;
        infoLabel.text = "Rock " + PhysicsText.Mass(mass) + "    Speed " + speed.ToString("0.0") + " m/s";
    }

    /// <summary>Hides the panel right away (shot cancelled, level ended, paused...).</summary>
    public void HideEnergyPanel()
    {
        pulling = false;
        storedShown = storedTarget = motionShown = motionTarget = 0f;
        showUntil = 0f;
        panelShown = false;
        if (energyGroup != null) energyGroup.alpha = idleAlpha;
        ClearBatteries();
    }

    void Update()
    {
        PulseEmptyHint();
        if (energyRoot == null) return;
        if (!panelShown)
        {
            if (demoOn && storedBattery != null)
            {
                demoTime += Time.unscaledDeltaTime;
                float f = 0.5f - 0.5f * Mathf.Cos(demoTime * 2.2f);          // slowly fills and empties
                energyGroup.alpha = 1f;
                storedBattery.Set(f * 0.85f, storedStartColor, storedEnergyColor, storedEndColor, 0f, emptyCellColor);
                if (storedLabel != null) storedLabel.text = "HOLD LEFT CLICK TO FILL IT";
                if (motionLabel != null) motionLabel.text = "MOTION ENERGY   0 J";
                if (infoLabel != null) infoLabel.text = "";
                return;
            }
            if (energyGroup != null) energyGroup.alpha = idleAlpha;   // live edits in the Inspector
            return;
        }

        float dt = Time.unscaledDeltaTime;
        storedShown = pulling ? storedTarget : Mathf.MoveTowards(storedShown, storedTarget, energyMax * 2.5f * dt);
        motionShown = Mathf.MoveTowards(motionShown, motionTarget, energyMax * 2.5f * dt);

        // The batteries: cells light up one by one. At a full pull the lit cells flash.
        float flash = (pulling && storedShown >= energyMax * 0.98f) ? 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 14f) : 0f;
        if (storedBattery != null) storedBattery.Set(storedShown / energyMax, storedStartColor, storedEnergyColor, storedEndColor, flash, emptyCellColor);
        if (motionBattery != null) motionBattery.Set(motionShown / energyMax, motionEnergyColor, motionEnergyColor, Color.Lerp(motionEnergyColor, Color.white, 0.4f), 0f, emptyCellColor);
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
            storedLabel.text = (pullLocked ? "LOCKED PULL " : "YOUR PULL ") + PhysicsText.Energy(storedShown) + "   /   NEEDS " + PhysicsText.Energy(goalEnergy) + (storedShown >= goalEnergy ? "  OK!" : "");
        else
            storedLabel.text = (pullLocked ? "PULL LOCKED   " : "STORED ENERGY   ") + PhysicsText.Energy(storedShown);
        motionLabel.text = "MOTION ENERGY   " + PhysicsText.Energy(motionShown);

        if (!pulling)
        {
            float left = showUntil - Time.unscaledTime;
            if (left <= 0f) { panelShown = false; energyGroup.alpha = idleAlpha; ClearBatteries(); }
            else energyGroup.alpha = Mathf.Clamp01(left / 0.6f);   // fades during the last 0.6 s
        }
    }

    private void BuildEnergyPanel()
    {
        if (energyRoot != null) return;
        if (hudPanelContainer == null) return;

        // A panel built in the scene (so you can place it in the Scene window): just use it
        if (energyPanelObject == null)
        {
            Canvas c0 = hudPanelContainer.GetComponentInParent<Canvas>();
            if (c0 != null)
            {
                Transform found = c0.rootCanvas.transform.Find("EnergyPanel");
                if (found != null) energyPanelObject = found as RectTransform;
            }
        }
        if (energyPanelObject != null)
        {
            BindPanel(energyPanelObject);
            return;
        }

        Canvas canvas = hudPanelContainer.GetComponentInParent<Canvas>();
        if (canvas == null) return;
        RectTransform made = ConstructPanel(canvas.rootCanvas.transform);
        BindPanel(made);
    }

    /// <summary>Builds the panel objects (frame, two batteries, labels) under a parent. Used by the game and by the editor button.</summary>
    private RectTransform ConstructPanel(Transform parent)
    {
        GameObject root = new GameObject("EnergyPanel", typeof(RectTransform), typeof(CanvasGroup));
        root.layer = parent.gameObject.layer;
        root.transform.SetParent(parent, false);
        CanvasGroup g = root.GetComponent<CanvasGroup>();
        g.blocksRaycasts = false;
        g.interactable = false;

        RectTransform rect = root.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = Vector2.zero;
        rect.pivot = Vector2.zero;
        rect.anchoredPosition = energyPanelPosition;
        rect.sizeDelta = panelSize;

        Image bg = root.AddComponent<Image>();
        bg.color = energyPanelColor;
        bg.raycastTarget = false;

        // top to bottom: stored label, stored battery, motion label, motion battery, rock info
        float y = 6f;
        TextMeshProUGUI sl = CreateEnergyText("StoredLabel", root.transform);
        PlaceLine(sl, y, 24f);
        y += 24f;
        Battery sb = CreateBattery(root.transform, "StoredBattery", y, storedBatteryHeight);
        y += storedBatteryHeight + 6f;
        TextMeshProUGUI ml = CreateEnergyText("MotionLabel", root.transform);
        PlaceLine(ml, y, 22f);
        y += 22f;
        CreateBattery(root.transform, "MotionBattery", y, motionBatteryHeight);
        y += motionBatteryHeight + 4f;
        TextMeshProUGUI il = CreateEnergyText("InfoLabel", root.transform);
        PlaceLine(il, y, 24f);

        sl.text = "STORED ENERGY   0 J";
        ml.text = "MOTION ENERGY   0 J";
        il.text = "Rock 30 g    Speed 0.0 m/s";

        // The goal marker: a thin line across the stored battery at the energy the aimed target needs
        GameObject markerGO = new GameObject("GoalMarker", typeof(RectTransform));
        markerGO.layer = root.layer;
        markerGO.transform.SetParent(sb.cellArea, false);
        RectTransform gm = markerGO.GetComponent<RectTransform>();
        gm.pivot = new Vector2(0.5f, 0.5f);
        gm.sizeDelta = new Vector2(goalMarkerWidth, 14f);   // a little taller than the cells
        gm.anchoredPosition = Vector2.zero;
        Image gi = markerGO.AddComponent<Image>();
        gi.color = goalMarkerColor;
        gi.raycastTarget = false;
        markerGO.SetActive(false);

        return rect;
    }

    /// <summary>Finds the panel's parts by name (works for a panel built in the scene or by the game).</summary>
    private void BindPanel(RectTransform root)
    {
        energyPanelObject = root;
        energyRoot = root.gameObject;
        energyGroup = energyRoot.GetComponent<CanvasGroup>();
        if (energyGroup == null) energyGroup = energyRoot.AddComponent<CanvasGroup>();
        energyGroup.blocksRaycasts = false;
        energyGroup.interactable = false;

        storedLabel = root.Find("StoredLabel").GetComponent<TextMeshProUGUI>();
        motionLabel = root.Find("MotionLabel").GetComponent<TextMeshProUGUI>();
        infoLabel = root.Find("InfoLabel").GetComponent<TextMeshProUGUI>();
        storedBattery = BindBattery(root.Find("StoredBattery"));
        motionBattery = BindBattery(root.Find("MotionBattery"));

        Transform gm = storedBattery.cellArea.Find("GoalMarker");
        if (gm != null)
        {
            goalMarker = gm as RectTransform;
            goalMarkerImage = gm.GetComponent<Image>();
        }

        panelShown = false;
        energyGroup.alpha = idleAlpha;
        ClearBatteries();
    }

    private static Battery BindBattery(Transform battery)
    {
        Battery b = new Battery();
        b.cellArea = battery.Find("Cells") as RectTransform;
        List<Image> cells = new List<Image>();
        List<Image> shines = new List<Image>();
        for (int i = 0; ; i++)
        {
            Transform c = b.cellArea.Find("Cell" + i);
            if (c == null) break;
            cells.Add(c.GetComponent<Image>());
            Transform sh = c.Find("Shine");
            shines.Add(sh != null ? sh.GetComponent<Image>() : null);
        }
        b.cells = cells.ToArray();
        b.shines = shines.ToArray();
        return b;
    }

    private void ClearBatteries()
    {
        if (storedBattery != null) storedBattery.Set(0f, storedStartColor, storedEnergyColor, storedEndColor, 0f, emptyCellColor);
        if (motionBattery != null) motionBattery.Set(0f, motionEnergyColor, motionEnergyColor, motionEnergyColor, 0f, emptyCellColor);
    }

#if UNITY_EDITOR
    /// <summary>Right-click this component's title > Build Energy Panel In Scene. Makes the panel a real object you can move and resize in the Scene window.</summary>
    [ContextMenu("Build Energy Panel In Scene")]
    private void BuildEnergyPanelInScene()
    {
        if (hudPanelContainer == null) { Debug.LogWarning("[AmmoHUDManager] Assign the Hud Panel Container first."); return; }
        Canvas canvas = hudPanelContainer.GetComponentInParent<Canvas>();
        if (canvas == null) { Debug.LogWarning("[AmmoHUDManager] The Hud Panel Container is not inside a Canvas."); return; }

        Transform existing = canvas.rootCanvas.transform.Find("EnergyPanel");
        if (existing != null)
        {
            Debug.LogWarning("[AmmoHUDManager] An 'EnergyPanel' already exists in the canvas, so nothing was changed. Delete it first to rebuild it.");
            Selection.activeGameObject = existing.gameObject;
            return;
        }

        RectTransform made = ConstructPanel(canvas.rootCanvas.transform);
        Undo.RegisterCreatedObjectUndo(made.gameObject, "Build Energy Panel");

        // show some energy so you can see how it looks
        Battery sb = BindBattery(made.Find("StoredBattery"));
        sb.Set(0.65f, storedStartColor, storedEnergyColor, storedEndColor, 0f, emptyCellColor);
        Battery mb = BindBattery(made.Find("MotionBattery"));
        mb.Set(0.3f, motionEnergyColor, motionEnergyColor, Color.Lerp(motionEnergyColor, Color.white, 0.4f), 0f, emptyCellColor);

        Undo.RecordObject(this, "Build Energy Panel");
        energyPanelObject = made;
        EditorUtility.SetDirty(this);
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(gameObject.scene);
        Selection.activeGameObject = made.gameObject;
        EditorGUIUtility.PingObject(made.gameObject);
    }
#endif

    // A line of text across the panel, 'top' pixels from the top
    private static void PlaceLine(TextMeshProUGUI label, float top, float height)
    {
        RectTransform r = label.rectTransform;
        r.anchorMin = new Vector2(0f, 1f);
        r.anchorMax = new Vector2(1f, 1f);
        r.pivot = new Vector2(0.5f, 1f);
        r.anchoredPosition = new Vector2(0f, -top);
        r.sizeDelta = new Vector2(-20f, height);
        label.alignment = TextAlignmentOptions.MidlineLeft;
    }

    // A battery: a light frame, a dark body, a little terminal on the right, and a row of separate cells inside
    private class Battery
    {
        public RectTransform cellArea;
        public Image[] cells;
        public Image[] shines;

        public void Set(float fraction, Color start, Color mid, Color end, float flash, Color empty)
        {
            int n = cells.Length;
            float f = Mathf.Clamp01(fraction);
            for (int i = 0; i < n; i++)
            {
                float lit = Mathf.Clamp01(f * n - i);
                float t = n > 1 ? i / (n - 1f) : 0f;
                Color c = t < 0.5f ? Color.Lerp(start, mid, t * 2f) : Color.Lerp(mid, end, (t - 0.5f) * 2f);
                if (flash > 0f) c = Color.Lerp(c, Color.white, 0.45f * flash);
                cells[i].color = Color.Lerp(empty, c, lit);
                if (shines[i] != null) shines[i].color = new Color(1f, 1f, 1f, 0.3f * lit);
            }
        }
    }

    private Battery CreateBattery(Transform parent, string objectName, float top, float height)
    {
        const float capWidth = 8f;
        const float sidePad = 8f;

        GameObject root = new GameObject(objectName, typeof(RectTransform));
        root.layer = parent.gameObject.layer;
        root.transform.SetParent(parent, false);
        RectTransform rt = (RectTransform)root.transform;
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = new Vector2((sidePad - (sidePad + capWidth + 2f)) * 0.5f, -top);
        rt.sizeDelta = new Vector2(-(sidePad + sidePad + capWidth + 2f), height);
        Image frame = root.AddComponent<Image>();
        frame.color = batteryFrameColor;
        frame.raycastTarget = false;

        // dark body inside the frame
        RectTransform body = NewRect("Body", rt, Vector2.zero, Vector2.one, new Vector2(2f, 2f), new Vector2(-2f, -2f));
        Image bodyImg = body.gameObject.AddComponent<Image>();
        bodyImg.color = batteryBodyColor;
        bodyImg.raycastTarget = false;

        // the little terminal on the right (like a real battery)
        RectTransform cap = NewRect("Terminal", rt, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), Vector2.zero, Vector2.zero);
        cap.pivot = new Vector2(0f, 0.5f);
        cap.anchoredPosition = new Vector2(1f, 0f);
        cap.sizeDelta = new Vector2(capWidth, height * 0.45f);
        Image capImg = cap.gameObject.AddComponent<Image>();
        capImg.color = batteryFrameColor;
        capImg.raycastTarget = false;

        Battery b = new Battery();
        b.cellArea = NewRect("Cells", rt, Vector2.zero, Vector2.one, new Vector2(5f, 5f), new Vector2(-5f, -5f));
        int n = Mathf.Max(2, batteryCells);
        b.cells = new Image[n];
        b.shines = new Image[n];
        for (int i = 0; i < n; i++)
        {
            RectTransform c = NewRect("Cell" + i, b.cellArea, new Vector2(i / (float)n, 0f), new Vector2((i + 1) / (float)n, 1f),
                                      new Vector2(cellGap * 0.5f, 0f), new Vector2(-cellGap * 0.5f, 0f));
            b.cells[i] = c.gameObject.AddComponent<Image>();
            b.cells[i].color = emptyCellColor;
            b.cells[i].raycastTarget = false;

            // a light strip along the top of every cell, so lit cells look glossy
            RectTransform sh = NewRect("Shine", c, new Vector2(0f, 0.55f), Vector2.one, Vector2.zero, Vector2.zero);
            b.shines[i] = sh.gameObject.AddComponent<Image>();
            b.shines[i].color = new Color(1f, 1f, 1f, 0f);
            b.shines[i].raycastTarget = false;
        }
        return b;
    }

    private static RectTransform NewRect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.layer = parent.gameObject.layer;
        go.transform.SetParent(parent, false);
        RectTransform r = (RectTransform)go.transform;
        r.anchorMin = anchorMin;
        r.anchorMax = anchorMax;
        r.offsetMin = offsetMin;
        r.offsetMax = offsetMax;
        return r;
    }

    private TextMeshProUGUI CreateEnergyText(string objectName, Transform parent)
    {
        GameObject go = new GameObject(objectName, typeof(RectTransform));
        go.layer = parent.gameObject.layer;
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

        // 3. Weight label: REMOVED - the number was unreadable on the small icon.
        //    CreateWeightLabel() is kept but no longer called, in case the label is ever wanted back.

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
        // A broken mass must never reach the label (it would print NaN)
        if (float.IsNaN(mass) || float.IsInfinity(mass) || mass <= 0f) return;

        // A small dark "tag" sits on the bottom of the rock icon and the weight is written on it.
        // The tag gives the text a plain, solid background, so it stays readable on any rock picture,
        // on the cream panel, and under glow / post-processing effects.
        float height = Mathf.Max(20f, weightFontSize * 1.35f);

        GameObject tag = new GameObject("WeightLabel", typeof(RectTransform));
        tag.layer = iconTransform.gameObject.layer;
        tag.transform.SetParent(iconTransform, false);

        RectTransform tagRect = tag.GetComponent<RectTransform>();
        tagRect.anchorMin = new Vector2(0.04f, 0f);
        tagRect.anchorMax = new Vector2(0.96f, 0f);
        tagRect.pivot = new Vector2(0.5f, 0f);
        tagRect.sizeDelta = new Vector2(0f, height);
        tagRect.anchoredPosition = new Vector2(0f, 1f);

        if (weightBackground)
        {
            Image bg = tag.AddComponent<Image>();
            // Fully opaque: the tag must hide the rock picture behind the number, or the text becomes unreadable
            Color bgc = weightBackgroundColor;
            bgc.a = 1f;
            bg.color = bgc;
            bg.raycastTarget = false;
        }

        // The text itself (own object, so the icon's tint / outline can never touch it)
        TextMeshProUGUI label = CreateEnergyText("Text", tag.transform);

        RectTransform rect = label.rectTransform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(2f, 0f);
        rect.offsetMax = new Vector2(-2f, 0f);

        // Use the Weight Font you picked
        if (weightFont != null) label.font = weightFont;

        label.fontStyle = (weightBold && !weightBackground) ? FontStyles.Bold : FontStyles.Normal;
        label.alignment = TextAlignmentOptions.Center;

        // Shrinks by itself so the weight always fits inside the tag, never chopped
        label.enableAutoSizing = true;
        label.fontSizeMax = weightFontSize;
        label.fontSizeMin = Mathf.Max(10f, weightFontSize * 0.55f);   // never let it shrink to unreadable
        label.fontSize = weightFontSize;
        label.overflowMode = TextOverflowModes.Overflow;
        label.enableWordWrapping = false;

        // On the dark tag the text must be light
        Color textColor = weightTextColor;
        if (weightBackground && (0.299f * textColor.r + 0.587f * textColor.g + 0.114f * textColor.b) < 0.5f) textColor = Color.white;
        label.color = textColor;

        // A thick outline wrecks small SDF text, so it is only used when there is no tag
        label.outlineWidth = weightBackground ? 0f : weightEdgeWidth;
        label.outlineColor = Color.black;
        label.text = PhysicsText.Grams(mass);   // the icon always shows grams, e.g. "30 g"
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