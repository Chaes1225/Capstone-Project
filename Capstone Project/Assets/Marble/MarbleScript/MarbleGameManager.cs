using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public enum HudAnchor { TopLeft, TopCenter, TopRight, BottomLeft, BottomCenter, BottomRight }

[System.Serializable]
public class HudElementLayout
{
    [Tooltip("Which screen corner/edge the offset is measured from")]
    public HudAnchor anchor = HudAnchor.TopLeft;
    [Tooltip("Pixels from the anchor (positive moves toward the screen center)")]
    public Vector2 offset;
    [Tooltip("Width/Height in pixels. 0 = automatic")]
    public Vector2 size;
    public int fontSize = 14;
    [Tooltip("Text alignment inside the panel (also editable live in HUD Edit Mode)")]
    public TextAnchor textAlign = TextAnchor.MiddleCenter;
    [Tooltip("Tilt of the whole panel in degrees (also editable live in HUD Edit Mode)")]
    [Range(-90f, 90f)] public float rotation = 0f;

    [Tooltip("Nudges the text inside the panel. Use this when your background image has transparent margins")]
    public int padLeft, padTop, padRight, padBottom;

    public HudElementLayout() { }

    public void CopyFrom(HudElementLayout other)
    {
        if (other == null) return;
        anchor = other.anchor;
        offset = other.offset;
        size = other.size;
        fontSize = other.fontSize;
        textAlign = other.textAlign;
        rotation = other.rotation;
        padLeft = other.padLeft; padTop = other.padTop; padRight = other.padRight; padBottom = other.padBottom;
    }

    public HudElementLayout(HudAnchor anchor, Vector2 offset, Vector2 size, int fontSize, TextAnchor textAlign = TextAnchor.MiddleCenter)
    {
        this.textAlign = textAlign;
        this.anchor = anchor;
        this.offset = offset;
        this.size = size;
        this.fontSize = fontSize;
    }
}

[System.Serializable]
public class HudLayoutSave
{
    public HudElementLayout banner, standings, forceBar, hint, buttons;

    // Editable texts
    public string manoBanner, tatlongBanner, bilogBanner;
    public string standingsTitle, standingsRow, standingsKiller, standingsWaiting, standingsEliminated;
    public string forceLabel, aimingLabel, hintToss, hintFlick;
    public string changeMode, switchToFlick, switchToToss, changeTarget;
}

public class MarbleGameManager : MonoBehaviour
{
    public enum GamePhase { Pamano, MainGame, RoundOver }
    public enum TurnState { ReadyToAim, Aiming, MarblesMoving }

    private class PlayerSlot
    {
        public int originalIndex;
        public string playerName;
        public Color playerColor;
        public JolenPlayerMarble marble;
        public float lastPamanoDistance = float.MaxValue;
        public int capturedTayaCount = 0;
        public int tayaStakesWon = 0;
        public bool wasKulong = false;
        public int sequenceStepIndex = 0;
        public bool isKiller = false;
        public bool isEliminated = false;
    }

    [Header("Scene References")]
    public JolenCourtGenerator court;
    public GameObject jolenPrefab;
    public Camera mainCamera;

    [Header("Mode Selection Panel — Size & Frame Margins")]
    [Tooltip("Show the Mode 1 / Mode 2 selection panel automatically when Play starts")]
    public bool showModePanelOnStart = true;
    [Range(0.55f, 0.95f)] public float panelWidthRatio = 0.78f;
    [Range(0.55f, 0.94f)] public float panelHeightRatio = 0.82f;
    public float minPanelWidth = 920f;
    public float maxPanelWidth = 1280f;
    public float minPanelHeight = 560f;
    public float maxPanelHeight = 760f;
    [Tooltip("Horizontal inset from the outer panel edge so text stays inside your frame border")]
    public float outerFrameMarginX = 48f;
    [Tooltip("Top inset from the outer panel edge so the header sits cleanly below the top border")]
    public float outerFrameMarginTop = 34f;
    [Tooltip("Bottom inset from the outer panel edge")]
    public float outerFrameMarginBottom = 34f;

    [Header("In-Game HUD — Custom Background & Font")]
    [Tooltip("Font for the in-game text (turn banner, standings, force bar, controls hint). Falls back to Body Font, then Unity's default")]
    public Font hudFont;
    [Tooltip("Background image behind the top turn/status banner (stretches; set Border for 9-slice corners)")]
    public Texture2D hudBannerBackground;
    [Tooltip("Background image behind the standings panel (top right)")]
    public Texture2D hudStandingsBackground;
    [Tooltip("Background image behind the force bar (top left)")]
    public Texture2D hudForceBarBackground;
    [Tooltip("Background image behind the controls hint line")]
    public Texture2D hudHintBackground;
    [Tooltip("Pixels kept un-stretched at each edge of the HUD backgrounds (9-slice). 0 = plain stretch")]
    [Range(0, 64)] public int hudBackgroundBorder = 12;
    [Tooltip("Shrinks text automatically so it never overflows its box (works with dynamic fonts)")]
    public bool hudAutoShrinkText = true;

    [Header("In-Game HUD — Layout (edit live while playing!)")]
    [Tooltip("Press this key while playing to drag/resize the HUD panels with the mouse")]
    public KeyCode hudEditKey = KeyCode.F2;
    [Tooltip("Load the layout you saved with the HUD Edit 'Save' button when the game starts")]
    public bool hudLoadSavedLayout = true;
    public HudElementLayout hudBanner = new HudElementLayout(HudAnchor.TopCenter, new Vector2(0f, 20f), new Vector2(0f, 42f), 16);
    public HudElementLayout hudStandings = new HudElementLayout(HudAnchor.TopRight, new Vector2(20f, 72f), new Vector2(300f, 0f), 14, TextAnchor.MiddleCenter);
    public HudElementLayout hudForceBar = new HudElementLayout(HudAnchor.TopLeft, new Vector2(20f, 72f), new Vector2(290f, 26f), 14);
    public HudElementLayout hudHint = new HudElementLayout(HudAnchor.TopLeft, new Vector2(20f, 124f), new Vector2(595f, 26f), 13);
    [Tooltip("Position of the button row (Change Mode / Toss / Target). Size = first button")]
    public HudElementLayout hudButtons = new HudElementLayout(HudAnchor.TopLeft, new Vector2(20f, 156f), new Vector2(140f, 34f), 14);

    [Header("In-Game HUD — Editable Text")]
    [Tooltip("Placeholders: {player}")]
    public string manoBannerFormat = "MANO LAG - {player} | Hold SPACE (charges force) or Drag Mouse to Toss";
    [Tooltip("Placeholders: {player} {goal} {hint}")]
    public string tatlongBannerFormat = "TATLONG BUTAS - {player} [{goal}] | Hold SPACE or Drag Mouse to Pitik{hint}";
    [Tooltip("Placeholders: {shot} {player} {captured} {remaining} {hint}")]
    public string bilogBannerFormat = "BILOG / TATSING ({shot}) - {player} [Captured: {captured}] | Remaining: {remaining}{hint}";
    public string standingsTitleText = "TATLONG BUTAS STANDINGS";
    [Tooltip("Placeholders: {marker} {player} {hole} {taya}")]
    public string standingsRowFormat = "{marker}{player}: Target: Hole {hole} | Taya: {taya}";
    [Tooltip("Placeholders: {marker} {player} {taya}")]
    public string standingsKillerFormat = "{marker}{player}: KILLER | Taya: {taya}";
    [Tooltip("Placeholders: {marker} {player}")]
    public string standingsWaitingFormat = "{marker}{player}: Waiting for turn...";
    [Tooltip("Placeholders: {marker} {player}")]
    public string standingsEliminatedFormat = "{marker}{player}: ELIMINATED";
    [Tooltip("Placeholders: {percent} {value}")]
    public string forceLabelFormat = "FORCE: {percent}% ({value})";
    [Tooltip("Placeholders: {percent} {value}")]
    public string aimingLabelFormat = "AIMING: {percent}% ({value})";
    [Tooltip("Placeholders: {angle}")]
    public string hintTossFormat = "Hold SPACE (Charges Force) or Drag Mouse | Angle: {angle}° (W/S) | Right-Click: Cancel";
    public string hintFlickText = "Hold SPACE (Charges Force) or Drag Mouse | Force: Q/E or Scroll | Right-Click: Cancel";
    public string changeModeButtonText = "Change Mode";
    public string switchToFlickButtonText = "Switch to Pitik Flick (T)";
    public string switchToTossButtonText = "Switch to Tudla Throw (T)";
    public string changeTargetButtonText = "Change Target (TAB)";
    public Color hudTextColor = Color.white;
    [Tooltip("Adds a thin dark outline/shadow so text stays readable on any background")]
    public bool hudTextShadow = true;

    [Header("Mode Selection Panel — Font & Text Styling")]
    [Tooltip("Font used for main header, mode titles, and Play buttons")]
    public Font titleFont;
    [Tooltip("Font used for mode rules and setup labels")]
    public Font bodyFont;
    public int mainTitleFontSize = 28;
    public int cardTitleFontSize = 22;
    public int subtitleFontSize = 15;
    public int bodyFontSize = 16;
    public int buttonFontSize = 19;
    [Tooltip("Dark ink color for text on the light cream/parchment panel")]
    public Color panelInkColor = new Color(0.15f, 0.10f, 0.07f, 1f);
    public Color subtitleInkColor = new Color(0.36f, 0.23f, 0.14f, 1f);
    public Color buttonTextColor = Color.white;
    [Tooltip("Subtle shadow only on button labels (keeps body text sharp on light panels)")]
    public bool drawButtonTextShadow = true;

    [Header("Mode Selection Panel — Custom Images & Button Hover")]
    [Tooltip("Static background image for the outer Mode Selection Panel (no hover)")]
    public Texture2D panelBackgroundImage;
    [Tooltip("Static background image for each Mode Card box (no hover)")]
    public Texture2D modeCardBackgroundImage;
    [Tooltip("Normal image for the Play Mode 1 button")]
    public Texture2D mode1ButtonImage;
    [Tooltip("Hover image for the Play Mode 1 button (optional)")]
    public Texture2D mode1ButtonHoverImage;
    [Tooltip("Normal image for the Play Mode 2 button")]
    public Texture2D mode2ButtonImage;
    [Tooltip("Hover image for the Play Mode 2 button (optional)")]
    public Texture2D mode2ButtonHoverImage;
    [Tooltip("Normal image for Players / Taya Stake number buttons")]
    public Texture2D setupButtonImage;
    [Tooltip("Selected/Hover image for Players / Taya Stake number buttons")]
    public Texture2D setupButtonSelectedImage;
    [Tooltip("Only buttons scale and brighten slightly when hovered")]
    public float buttonHoverScalePixels = 3f;
    public Color buttonHoverTint = new Color(1.14f, 1.14f, 1.14f, 1f);

    [Header("Multiplayer & Pamato / Taya Setup")]
    [Range(2, 6)] public int playerCount = 2;
    [Tooltip("Pamato shooter is larger and heavier than regular Taya marbles")]
    public float pamatoScaleMultiplier = 1.18f;
    [Tooltip("Number of Taya (wagered marbles) each player stakes into the pot")]
    [Range(1, 6)] public int tayaStakePerPlayer = 3;
    public bool tintMarbleMaterials = true;
    public Color[] playerColors = new Color[]
    {
        new Color(0.15f, 0.55f, 0.95f), // Player 1 Blue
        new Color(0.95f, 0.25f, 0.25f), // Player 2 Red
        new Color(0.20f, 0.80f, 0.35f), // Player 3 Green
        new Color(0.95f, 0.75f, 0.15f)  // Player 4 Yellow
    };

    [Header("Mode 1: Bilog / Tatsing Rules")]
    [Tooltip("Strict house rule: stopping inside the circle (Kulong) also adds a penalty marble to the pot")]
    public bool strictKulongPenalty = true;
    [Tooltip("False: shoot from where your Pamato lands outside the ring. True: always return to Start Line")]
    public bool alwaysShootFromStartLineInBilog = false;
    [Tooltip("Allow Tudla (high-arc throw) from outside the ring in Bilog/Tatsing (T key)")]
    public bool allowTudlaThrowInBilog = true;

    [Header("Mode 2: Tatlong Butas Rules")]
    [Tooltip("True: sinking the final hole (Hole 3, then back into Hole 1) wins the match. False: it activates Killer State instead")]
    public bool winOnSequenceComplete = true;
    [Tooltip("Hitting another player's marble (even one resting inside a hole) sends that marble back to the Start Line")]
    public bool hitSendsVictimToStartLine = true;
    [Tooltip("Hitter gets another shot after hitting an opponent")]
    public bool hitGrantsBonusTurn = true;
    [Tooltip("Hitting another player's Jolen lets you skip a hole: your progress advances one step (you can never win by a skip - the last hole must be sunk)")]
    public bool hitSkipsNextHole = true;
    [Tooltip("Show a glowing pulsing marker on the hole the active player must shoot at")]
    public bool showTargetHoleHighlight = true;
    [Tooltip("Thickness of the hollow highlight ring around the hole rim (the middle stays open)")]
    [Range(0.03f, 0.4f)] public float holeHighlightRingWidth = 0.1f;
    [Tooltip("Hit victim also loses their hole progress and restarts at Hole 1")]
    public bool hitVictimLosesProgress = false;
    [Tooltip("Mano: players toss their Jolen toward Hole 1 and the NEAREST to Hole 1 shoots first (instead of nearest to the yellow line)")]
    public bool manoTargetsHole1InTatlong = true;
    [Tooltip("Until a player sinks Hole 1 they may toss (T) or shoot from the yellow line (Y)")]
    public bool allowFirstHoleTossAndYellowLine = true;
    [Tooltip("Mano: if a toss lands INSIDE Hole 1, that player wins the Mano on the spot, keeps credit for Hole 1, and shoots again at Hole 2")]
    public bool manoSinkInHole1WinsInstantly = true;
    [Tooltip("After Hole 1 the player chooses each turn: Flick (pitik) or Toss (T), and can aim at the hole or at an opponent's Jolen (TAB)")]
    public bool allowChoiceAfterHole1 = true;
    [Tooltip("A Jolen resting within (Hole Radius x this) of a hole's center counts as sunk. 1.0 = anywhere inside the hole rim")]
    [Range(0.5f, 1.5f)] public float holeCaptureTolerance = 1.0f;

    [Header("Aim Visibility & Mouse Pull (Angry Birds Slingshot)")]
    public bool showAimPreviewBeforeSpace = false;
    public bool enableMousePullSlingshot = true;
    public float maxMouseDragPixels = 200f;
    public float mouseSlingshotYawRange = 55f;
    public bool invertSlingshotHorizontal = true;
    public bool showSlingshotPullLine = true;

    [Header("Keyboard Aiming & Force Charging")]
    [Tooltip("Automatically sweep the force bar up and down while holding Spacebar")]
    public bool chargePowerWhileHoldingSpace = true;
    public float spaceChargeSpeed = 0.85f;
    public float aimTurnSpeed = 75f;
    public float angleAdjustSpeed = 40f;
    public float manualForceAdjustSpeed = 0.65f;
    public float scrollWheelSensitivity = 0.08f;
    public float fineAimMultiplier = 0.35f;

    [Header("Mano / Tudla Toss (Angry Birds Arc)")]
    public float pamanoMinSpeed = 4.5f;
    public float pamanoMaxSpeed = 12.5f;
    [Range(5f, 75f)] public float defaultThrowAngle = 32f;
    public float minThrowAngle = 10f;
    public float maxThrowAngle = 65f;

    [Header("Angry Birds Trajectory Visuals")]
    [Range(8, 45)] public int trajectoryDotCount = 26;
    public float dotTimeInterval = 0.042f;
    public float startDotSize = 0.075f;
    public float endDotSize = 0.032f;
    public Color arcLowPowerColor = Color.white;
    public Color arcHighPowerColor = new Color(1f, 0.35f, 0.2f, 1f);

    [Header("Pitik (Ground Flick) Settings")]
    public float mainGameMinForce = 1.5f;
    public float mainGameMaxForce = 8.5f;
    public float maxGroundAimLength = 2.6f;

    [Header("Rules & Camera")]
    public bool resetToStartLineAfterPamano = true;
    public Vector3 pamanoCameraOffset = new Vector3(0.45f, 1.85f, -2.35f);
    public Vector3 mainGameCameraOffset = new Vector3(0f, 1.45f, -1.85f);
    public float cameraSmoothSpeed = 6f;

    private List<PlayerSlot> playerSlots = new List<PlayerSlot>();
    private readonly List<JolenPlayerMarble> tayaMarbles = new List<JolenPlayerMarble>();
    private int currentTurnIndex = 0;
    private GamePhase currentPhase = GamePhase.Pamano;
    private TurnState turnState = TurnState.ReadyToAim;

    private bool isModePanelOpen = false;
    private float aimYaw = 0f;
    private float throwAngle = 32f;
    private float normalizedPower = 0.55f;
    private float currentPowerValue = 0f;

    private bool isSpaceHeld = false;
    private int spaceChargeDirection = 1;
    private bool manualForceOverrideThisTurn = false;
    private bool isMousePulling = false;
    private bool isTudlaThrowMode = false;
    private Vector3 dragStartMousePos;
    private float dragStartYaw = 0f;

    private readonly List<Transform> trajectoryDots = new List<Transform>();
    private readonly List<Material> trajectoryDotMaterials = new List<Material>();
    private Transform landingRing;
    private Material landingRingMaterial;

    private LineRenderer groundAimLine;
    private LineRenderer slingshotPullLine;
    private Transform groundTargetDot;
    private Material groundDotMaterial;

    private string statusBanner = "";
    private bool isInitialized = false;

    private void Start()
    {
        if (court == null)
        {
            court = FindObjectOfType<JolenCourtGenerator>();
            if (court == null)
            {
                Debug.LogError("[MarbleGameManager] Missing 'Court' reference. Assign JolenCourt in the Inspector.");
                return;
            }
        }

        if (jolenPrefab == null)
        {
            Debug.LogError("[MarbleGameManager] Missing 'Jolen Prefab' reference. Assign your Jolen prefab in the Inspector.");
            return;
        }

        if (jolenPrefab.scene.IsValid())
        {
            jolenPrefab.SetActive(false);
        }

        if (mainCamera == null) mainCamera = Camera.main;

        SetupAngryBirdsTrajectory();
        SetupGroundAimVisuals();
        InitializePlayerSlots();
        SpawnTayaPoolForActiveMode();

        isInitialized = true;
        isModePanelOpen = showModePanelOnStart;

        if (!isModePanelOpen)
        {
            BeginTurn(0);
        }
        else
        {
            court.SetPamanoLineVisible(true);
            HideAllAimVisuals();
        }
    }

    public void SelectAndStartMode(JolenCourtGenerator.GameMode selectedMode)
    {
        StopAllCoroutines();
        isSpaceHeld = false;
        isMousePulling = false;
        isTudlaThrowMode = false;
        isModePanelOpen = false;

        court.SetGameMode(selectedMode);
        court.SetPamanoLineVisible(true);
        InitializePlayerSlots();
        SpawnTayaPoolForActiveMode();

        currentPhase = GamePhase.Pamano;
        BeginTurn(0);
    }

    public void OpenModeSelectionPanel()
    {
        StopAllCoroutines();
        isSpaceHeld = false;
        isMousePulling = false;
        isTudlaThrowMode = false;
        HideAllAimVisuals();
        isModePanelOpen = true;
    }

    private void InitializePlayerSlots()
    {
        ClearAllPlayerMarbles();
        playerSlots.Clear();

        for (int i = 0; i < playerCount; i++)
        {
            Color chosenColor = (i < playerColors.Length)
                ? playerColors[i]
                : Color.HSVToRGB((i * 0.27f) % 1f, 0.8f, 0.95f);

            playerSlots.Add(new PlayerSlot
            {
                originalIndex = i,
                playerName = $"Player {i + 1}",
                playerColor = chosenColor,
                marble = null
            });
        }
    }

    private void ClearAllPlayerMarbles()
    {
        foreach (var slot in playerSlots)
        {
            if (slot.marble != null)
            {
                slot.marble.gameObject.SetActive(false);
                Destroy(slot.marble.gameObject);
                slot.marble = null;
            }
        }
    }

    private Vector3 GetStartLineSpawnWorldPos(int slotOrderIndex)
    {
        float spacing = 0.45f;
        float startX = -((playerCount - 1) * spacing) * 0.5f;
        float localZ = court.startLineZ - 0.15f;
        float localY = 0.08f;

        Vector3 localSpawn = new Vector3(startX + slotOrderIndex * spacing, localY, localZ);
        return court.transform.TransformPoint(localSpawn);
    }

    private void EnsureMarbleSpawnedForSlot(PlayerSlot slot, int slotOrderIndex)
    {
        if (slot.marble != null) return;

        Vector3 worldSpawn = GetStartLineSpawnWorldPos(slotOrderIndex);
        GameObject obj = Instantiate(jolenPrefab, worldSpawn, Quaternion.identity);
        obj.SetActive(true);
        obj.name = $"{slot.playerName.Replace(" ", "_")}_Pamato";
        obj.transform.localScale *= pamatoScaleMultiplier;

        JolenPlayerMarble marble = obj.GetComponent<JolenPlayerMarble>();
        if (marble == null) marble = obj.AddComponent<JolenPlayerMarble>();

        marble.ConfigureAsTaya(false);
        marble.Rb.isKinematic = false;
        marble.Rb.constraints = RigidbodyConstraints.None;
        marble.playerIndex = slot.originalIndex;
        marble.playerName = slot.playerName;
        marble.capturedTayaCount = slot.capturedTayaCount;
        marble.wasKulong = slot.wasKulong;
        marble.sequenceStepIndex = slot.sequenceStepIndex;
        marble.isEliminated = slot.isEliminated;
        marble.tayaStakesWon = slot.tayaStakesWon;
        marble.SetKillerState(slot.isKiller);

        if (tintMarbleMaterials)
        {
            Renderer rend = obj.GetComponentInChildren<Renderer>();
            if (rend != null && rend.material != null)
            {
                SetMaterialColor(rend.material, slot.playerColor);
            }
        }

        slot.marble = marble;
    }

    // Fixed course: Hole 1 -> 2 -> 3 -> back to 2 -> back to 1 (then the player wins).
    private static readonly int[] TatlongCourse = { 0, 1, 2, 1, 0 };

    private int[] GetTatlongHoleSequence()
    {
        return TatlongCourse;
    }

    private int GetCurrentTargetHoleIndex(PlayerSlot slot)
    {
        int[] seq = GetTatlongHoleSequence();
        int idx = Mathf.Clamp(slot.sequenceStepIndex, 0, seq.Length - 1);
        return seq[idx];
    }

    private string GetSequenceStepLabel(PlayerSlot slot)
    {
        if (slot.isKiller) return "KILLER STATE (Hunt Opponents!)";
        int[] seq = GetTatlongHoleSequence();
        int step = Mathf.Min(slot.sequenceStepIndex + 1, seq.Length);
        int holeNumber = seq[Mathf.Clamp(slot.sequenceStepIndex, 0, seq.Length - 1)] + 1;
        return $"Hole {holeNumber} ({step}/{seq.Length})";
    }

    private Material CreateUnlitMaterial(Color color)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        Material mat = new Material(shader);
        SetMaterialColor(mat, color);
        return mat;
    }

    private void SetMaterialColor(Material mat, Color color)
    {
        if (mat == null) return;
        mat.color = color;
        if (mat.HasProperty("_BaseColor"))
        {
            mat.SetColor("_BaseColor", color);
        }
    }

    private void SetupAngryBirdsTrajectory()
    {
        GameObject container = new GameObject("AngryBirdsTrajectory");
        container.transform.SetParent(transform);

        for (int i = 0; i < trajectoryDotCount; i++)
        {
            GameObject dot = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            dot.name = $"ArcDot_{i}";
            dot.transform.SetParent(container.transform);
            Destroy(dot.GetComponent<Collider>());

            Material mat = CreateUnlitMaterial(arcLowPowerColor);
            dot.GetComponent<Renderer>().material = mat;
            dot.SetActive(false);

            trajectoryDots.Add(dot.transform);
            trajectoryDotMaterials.Add(mat);
        }

        GameObject ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        ring.name = "PamanoLandingMarker";
        ring.transform.SetParent(container.transform);
        ring.transform.localScale = new Vector3(0.24f, 0.004f, 0.24f);
        Destroy(ring.GetComponent<Collider>());

        landingRingMaterial = CreateUnlitMaterial(arcLowPowerColor);
        ring.GetComponent<Renderer>().material = landingRingMaterial;
        ring.SetActive(false);
        landingRing = ring.transform;
    }

    private void SetupGroundAimVisuals()
    {
        GameObject lineObj = new GameObject("GroundAimIndicator");
        lineObj.transform.SetParent(transform);
        groundAimLine = lineObj.AddComponent<LineRenderer>();
        groundAimLine.positionCount = 2;
        groundAimLine.startWidth = 0.045f;
        groundAimLine.endWidth = 0.015f;
        groundAimLine.material = CreateUnlitMaterial(Color.green);
        groundAimLine.enabled = false;

        GameObject pullObj = new GameObject("SlingshotPullBand");
        pullObj.transform.SetParent(transform);
        slingshotPullLine = pullObj.AddComponent<LineRenderer>();
        slingshotPullLine.positionCount = 2;
        slingshotPullLine.startWidth = 0.05f;
        slingshotPullLine.endWidth = 0.025f;
        slingshotPullLine.material = CreateUnlitMaterial(new Color(1f, 0.85f, 0.2f, 1f));
        slingshotPullLine.enabled = false;

        GameObject dotObj = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        dotObj.name = "GroundTargetDot";
        dotObj.transform.SetParent(transform);
        dotObj.transform.localScale = new Vector3(0.09f, 0.02f, 0.09f);
        Destroy(dotObj.GetComponent<Collider>());

        groundDotMaterial = CreateUnlitMaterial(Color.green);
        dotObj.GetComponent<Renderer>().material = groundDotMaterial;
        dotObj.SetActive(false);
        groundTargetDot = dotObj.transform;
    }

    private void HideAllAimVisuals()
    {
        for (int i = 0; i < trajectoryDots.Count; i++)
        {
            if (trajectoryDots[i] != null) trajectoryDots[i].gameObject.SetActive(false);
        }
        if (landingRing != null) landingRing.gameObject.SetActive(false);
        if (groundAimLine != null) groundAimLine.enabled = false;
        if (slingshotPullLine != null) slingshotPullLine.enabled = false;
        if (groundTargetDot != null) groundTargetDot.gameObject.SetActive(false);
    }

    private void SpawnTayaPoolForActiveMode()
    {
        foreach (var t in tayaMarbles)
        {
            if (t != null)
            {
                t.gameObject.SetActive(false);
                Destroy(t.gameObject);
            }
        }
        tayaMarbles.Clear();

        int totalTaya = playerCount * tayaStakePerPlayer;

        if (court.gameMode == JolenCourtGenerator.GameMode.Mode1_BilogTatsing)
        {
            for (int i = 0; i < totalTaya; i++)
            {
                Vector3 localPos = GetSpiralSpotInsideBilog(i, totalTaya);
                SpawnSingleTayaMarble(localPos, i, false);
            }
        }
        else
        {
            float poolLocalX = -(court.courtWidth * 0.5f) + 0.45f;
            for (int i = 0; i < totalTaya; i++)
            {
                int row = i / 2;
                int col = i % 2;
                Vector3 localPos = new Vector3(poolLocalX + col * 0.16f, 0.065f, (row - totalTaya * 0.25f) * 0.16f);
                SpawnSingleTayaMarble(localPos, i, true);
            }
        }
    }

    private Vector3 GetSpiralSpotInsideBilog(int index, int totalCount)
    {
        if (index == 0)
        {
            return new Vector3(court.bilogCenter.x, 0.065f, court.bilogCenter.y);
        }

        float maxClusterRadius = court.bilogRadius * 0.62f;
        float goldenAngle = 2.3999632f;
        float r = maxClusterRadius * Mathf.Sqrt((float)index / Mathf.Max(1, totalCount));
        float theta = index * goldenAngle;

        return new Vector3(
            court.bilogCenter.x + Mathf.Cos(theta) * r,
            0.065f,
            court.bilogCenter.y + Mathf.Sin(theta) * r
        );
    }

    private void SpawnSingleTayaMarble(Vector3 localPos, int colorSeed, bool kinematic)
    {
        Vector3 worldPos = court.transform.TransformPoint(localPos);
        GameObject tayaObj = Instantiate(jolenPrefab, worldPos, Quaternion.identity);
        tayaObj.SetActive(true);
        tayaObj.name = $"Taya_Marble_{tayaMarbles.Count + 1}";
        tayaObj.transform.localScale *= 0.85f;

        JolenPlayerMarble taya = tayaObj.GetComponent<JolenPlayerMarble>();
        if (taya == null) taya = tayaObj.AddComponent<JolenPlayerMarble>();

        taya.ConfigureAsTaya(true);
        taya.isCaptured = false;
        taya.Rb.isKinematic = kinematic;

        Renderer rend = tayaObj.GetComponentInChildren<Renderer>();
        if (rend != null && rend.material != null)
        {
            Color c = Color.HSVToRGB((colorSeed * 0.17f) % 1f, 0.8f, 0.95f);
            SetMaterialColor(rend.material, c);
        }

        tayaMarbles.Add(taya);
    }

    private int CountActiveTayaInBilog()
    {
        int count = 0;
        foreach (var t in tayaMarbles)
        {
            if (t != null && !t.isCaptured && t.gameObject.activeSelf) count++;
        }
        return count;
    }

    private bool IsInsideBilogCircle(Vector3 worldPos)
    {
        Vector3 bilogWorld = court.GetBilogWorldCenter();
        Vector2 posXZ = new Vector2(worldPos.x, worldPos.z);
        Vector2 centerXZ = new Vector2(bilogWorld.x, bilogWorld.z);
        return Vector2.Distance(posXZ, centerXZ) <= court.bilogRadius;
    }

    private Vector3 GetNearestActiveTayaOrCircleCenter()
    {
        Vector3 center = court.GetBilogWorldCenter();
        JolenPlayerMarble best = null;
        float bestDist = float.MaxValue;

        foreach (var t in tayaMarbles)
        {
            if (t == null || t.isCaptured || !t.gameObject.activeSelf) continue;
            float d = Vector3.Distance(center, t.transform.position);
            if (d < bestDist)
            {
                bestDist = d;
                best = t;
            }
        }

        return best != null ? best.transform.position : center;
    }

    private bool IsMarbleInTatlongHole(JolenPlayerMarble marble, int holeIndex)
    {
        // Measured in the court's LOCAL space so court scale/rotation cannot break the check.
        Vector3 local = court.transform.InverseTransformPoint(marble.transform.position);
        Vector2 holeXZ = court.GetTatlongHoleLocalXZ(holeIndex);
        float dist = Vector2.Distance(new Vector2(local.x, local.z), holeXZ);
        float limit = court.tatlongHoleRadius * holeCaptureTolerance;
        bool inside = dist <= limit;
        Debug.Log($"[Tatlong] {marble.playerName} hole {holeIndex + 1}: dist={dist:F3} limit={limit:F3} -> {(inside ? "SANK" : "missed")}");
        return inside;
    }

    private JolenPlayerMarble GetNearestSurvivingOpponent(PlayerSlot activeSlot)
    {
        if (activeSlot.marble == null) return null;

        JolenPlayerMarble nearest = null;
        float bestDist = float.MaxValue;

        foreach (var slot in playerSlots)
        {
            if (slot == activeSlot || slot.isEliminated || slot.marble == null) continue;
            float d = Vector3.Distance(activeSlot.marble.transform.position, slot.marble.transform.position);
            if (d < bestDist)
            {
                bestDist = d;
                nearest = slot.marble;
            }
        }
        return nearest;
    }

    private int GetNextSurvivingPlayerIndex(int fromIndex)
    {
        for (int step = 1; step <= playerSlots.Count; step++)
        {
            int candidate = (fromIndex + step) % playerSlots.Count;
            if (!playerSlots[candidate].isEliminated) return candidate;
        }
        return fromIndex;
    }

    private int CountSurvivingPlayers()
    {
        int count = 0;
        foreach (var slot in playerSlots)
        {
            if (!slot.isEliminated) count++;
        }
        return count;
    }

    private void ClaimStakeFromTatlongPool(PlayerSlot winnerSlot, int count)
    {
        winnerSlot.tayaStakesWon += count;
        if (winnerSlot.marble != null) winnerSlot.marble.tayaStakesWon = winnerSlot.tayaStakesWon;

        int removed = 0;
        for (int i = tayaMarbles.Count - 1; i >= 0 && removed < count; i--)
        {
            if (tayaMarbles[i] != null && !tayaMarbles[i].isCaptured)
            {
                tayaMarbles[i].isCaptured = true;
                tayaMarbles[i].gameObject.SetActive(false);
                removed++;
            }
        }
    }

    private void BeginTurn(int index)
    {
        currentTurnIndex = index;
        turnState = TurnState.ReadyToAim;
        isSpaceHeld = false;
        isMousePulling = false;
        isTudlaThrowMode = false;
        aimTargetIndex = 0;
        manualForceOverrideThisTurn = false;
        spaceChargeDirection = 1;
        HideAllAimVisuals();

        PlayerSlot activeSlot = playerSlots[currentTurnIndex];
        court.SetPamanoLineVisible(currentPhase == GamePhase.Pamano ||
            (currentPhase == GamePhase.MainGame && IsTatlongFirstHoleAttempt(activeSlot)));
        EnsureMarbleSpawnedForSlot(activeSlot, currentTurnIndex);
        JolenPlayerMarble active = activeSlot.marble;
        active.Rb.isKinematic = false;
        active.Rb.constraints = RigidbodyConstraints.None;

        if (court.gameMode == JolenCourtGenerator.GameMode.Mode1_BilogTatsing)
        {
            court.SetBilogHighlight(false);

            if (currentPhase == GamePhase.MainGame &&
                (activeSlot.wasKulong || alwaysShootFromStartLineInBilog || IsInsideBilogCircle(active.transform.position)))
            {
                activeSlot.wasKulong = false;
                active.wasKulong = false;
                Vector3 resetSpot = court.transform.TransformPoint(new Vector3(0f, 0.08f, court.startLineZ - 0.15f));
                active.TeleportTo(resetSpot);
            }
        }
        else if (court.gameMode == JolenCourtGenerator.GameMode.Mode2_TatlongButas)
        {
            court.HighlightTargetHole(GetCurrentTargetHoleIndex(activeSlot), activeSlot.isKiller);
        }

        Vector3 activeLocal = court.transform.InverseTransformPoint(active.transform.position);
        Vector3 targetPoint;

        if (currentPhase == GamePhase.Pamano)
        {
            if (manoTargetsHole1InTatlong && court.gameMode == JolenCourtGenerator.GameMode.Mode2_TatlongButas)
                targetPoint = court.GetTatlongHoleWorldPosition(0);
            else
                targetPoint = court.transform.TransformPoint(new Vector3(activeLocal.x, activeLocal.y, court.pamanoLineZ));
        }
        else if (court.gameMode == JolenCourtGenerator.GameMode.Mode1_BilogTatsing)
        {
            targetPoint = GetNearestActiveTayaOrCircleCenter();
        }
        else
        {
            if (activeSlot.isKiller)
            {
                JolenPlayerMarble prey = GetNearestSurvivingOpponent(activeSlot);
                targetPoint = prey != null ? prey.transform.position : court.GetTatlongHoleWorldPosition(1);
            }
            else
            {
                targetPoint = court.GetTatlongHoleWorldPosition(GetCurrentTargetHoleIndex(activeSlot));
            }
        }

        Vector3 toTarget = targetPoint - active.transform.position;
        toTarget.y = 0f;
        aimYaw = toTarget.sqrMagnitude > 0.001f ? Quaternion.LookRotation(toTarget).eulerAngles.y : 0f;
        throwAngle = Mathf.Clamp(defaultThrowAngle, minThrowAngle, maxThrowAngle);

        normalizedPower = 0.55f;
        UpdatePowerValueFromNormalized();

        if (showAimPreviewBeforeSpace)
        {
            RefreshCurrentPhaseVisuals(active);
        }

        UpdateTurnBanner(activeSlot);
        RefreshTargetHoleHighlight(activeSlot);
    }

    private bool IsTatlongFirstHoleAttempt(PlayerSlot slot)
    {
        return allowFirstHoleTossAndYellowLine &&
               currentPhase == GamePhase.MainGame &&
               court.gameMode == JolenCourtGenerator.GameMode.Mode2_TatlongButas &&
               !slot.isKiller && slot.sequenceStepIndex == 0;
    }

    private int aimTargetIndex = 0;

    // ---------- Target hole highlight (glowing ring + bobbing marker) ----------
    private GameObject holeHighlightRoot;
    private Transform holeHighlightRing;
    private Transform holeHighlightArrow;
    private Material holeHighlightMat;
    private Vector3 holeHighlightBasePos;
    private float holeHighlightRingScale = 1f;

    private void SetHighlightColor(Color c)
    {
        if (holeHighlightMat == null) return;
        holeHighlightMat.color = c;
        if (holeHighlightMat.HasProperty("_BaseColor")) holeHighlightMat.SetColor("_BaseColor", c);
    }

    private Mesh BuildHollowRingMesh(float innerRadius, float width)
    {
        const int segments = 48;
        float outerRadius = innerRadius + width;
        Vector3[] verts = new Vector3[segments * 2];
        Vector2[] uvs = new Vector2[segments * 2];
        int[] tris = new int[segments * 12];

        for (int i = 0; i < segments; i++)
        {
            float a = (i / (float)segments) * Mathf.PI * 2f;
            float cos = Mathf.Cos(a), sin = Mathf.Sin(a);
            verts[i * 2] = new Vector3(cos * innerRadius, 0f, sin * innerRadius);
            verts[i * 2 + 1] = new Vector3(cos * outerRadius, 0f, sin * outerRadius);
            uvs[i * 2] = new Vector2(i / (float)segments, 0f);
            uvs[i * 2 + 1] = new Vector2(i / (float)segments, 1f);
        }

        int t = 0;
        for (int i = 0; i < segments; i++)
        {
            int next = (i + 1) % segments;
            int i0 = i * 2, o0 = i * 2 + 1, i1 = next * 2, o1 = next * 2 + 1;

            // top face
            tris[t++] = i0; tris[t++] = o0; tris[t++] = o1;
            tris[t++] = i0; tris[t++] = o1; tris[t++] = i1;
            // bottom face (so it is visible from any side)
            tris[t++] = i0; tris[t++] = o1; tris[t++] = o0;
            tris[t++] = i0; tris[t++] = i1; tris[t++] = o1;
        }

        Mesh mesh = new Mesh { name = "HollowHoleRing" };
        mesh.vertices = verts;
        mesh.uv = uvs;
        mesh.triangles = tris;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    private void HideTargetHoleHighlight()
    {
        if (holeHighlightRoot != null) holeHighlightRoot.SetActive(false);
    }

    private void RefreshTargetHoleHighlight(PlayerSlot slot)
    {
        bool isMode2 = court != null && court.gameMode == JolenCourtGenerator.GameMode.Mode2_TatlongButas;
        bool show = showTargetHoleHighlight && isMode2 && currentPhase != GamePhase.RoundOver && !slot.isKiller &&
                    (currentPhase == GamePhase.MainGame || (currentPhase == GamePhase.Pamano && manoTargetsHole1InTatlong));
        if (!show) { HideTargetHoleHighlight(); return; }

        int[] seq = GetTatlongHoleSequence();
        int holeIdx = currentPhase == GamePhase.Pamano ? 0 : GetCurrentTargetHoleIndex(slot);

        if (holeHighlightRoot == null)
        {
            holeHighlightRoot = new GameObject("TargetHoleHighlight");
            holeHighlightMat = CreateUnlitMaterial(Color.cyan);

            // Hollow ring (annulus) so the hole stays visible through the middle.
            GameObject ring = new GameObject("HighlightRing");
            ring.transform.SetParent(holeHighlightRoot.transform, false);
            ring.AddComponent<MeshFilter>().sharedMesh = BuildHollowRingMesh(court.tatlongHoleRadius, holeHighlightRingWidth);
            MeshRenderer ringRenderer = ring.AddComponent<MeshRenderer>();
            ringRenderer.sharedMaterial = holeHighlightMat;
            ringRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ringRenderer.receiveShadows = false;
            holeHighlightRing = ring.transform;

            GameObject arrow = GameObject.CreatePrimitive(PrimitiveType.Cube);
            arrow.name = "HighlightArrow";
            arrow.transform.SetParent(holeHighlightRoot.transform, false);
            Destroy(arrow.GetComponent<Collider>());
            arrow.GetComponent<Renderer>().sharedMaterial = holeHighlightMat;
            holeHighlightArrow = arrow.transform;
        }

        // Forward legs (hole 1 -> 3) are cyan, return legs (back to 2, back to 1) are orange.
        const int peak = 2; // last step on the way out (Hole 3)
        bool returning = currentPhase == GamePhase.MainGame && slot.sequenceStepIndex > peak;
        SetHighlightColor(returning ? new Color(1f, 0.62f, 0.1f, 0.95f) : new Color(0.1f, 0.95f, 1f, 0.95f));

        Vector2 localXZ = court.GetTatlongHoleLocalXZ(holeIdx);
        float scale = court.transform.lossyScale.x;
        holeHighlightBasePos = court.transform.TransformPoint(new Vector3(localXZ.x, 0.03f, localXZ.y));

        holeHighlightRoot.transform.position = holeHighlightBasePos;
        holeHighlightRoot.transform.rotation = court.transform.rotation;

        holeHighlightRingScale = scale;
        holeHighlightRing.localPosition = Vector3.zero;
        holeHighlightRing.localScale = new Vector3(holeHighlightRingScale, 1f, holeHighlightRingScale);

        holeHighlightArrow.localScale = Vector3.one * 0.2f * scale;
        holeHighlightArrow.localRotation = Quaternion.Euler(45f, 0f, 45f);
        holeHighlightArrow.localPosition = new Vector3(0f, 0.9f * scale, 0f);

        holeHighlightRoot.SetActive(true);
    }

    private void AnimateTargetHoleHighlight()
    {
        if (holeHighlightRoot == null || !holeHighlightRoot.activeSelf) return;
        if (currentPhase == GamePhase.RoundOver || isModePanelOpen) { holeHighlightRoot.SetActive(false); return; }

        float t = Time.time;
        float pulse = 1f + 0.12f * Mathf.Sin(t * 4f);
        holeHighlightRing.localScale = new Vector3(holeHighlightRingScale * pulse, 1f, holeHighlightRingScale * pulse);

        float scale = court.transform.lossyScale.x;
        holeHighlightArrow.localPosition = new Vector3(0f, (0.9f + 0.12f * Mathf.Sin(t * 3f)) * scale, 0f);
        holeHighlightRoot.transform.rotation = court.transform.rotation * Quaternion.Euler(0f, t * 90f, 0f);
    }

    private bool IsTatlongChoiceStage(PlayerSlot slot)
    {
        return allowChoiceAfterHole1 &&
               currentPhase == GamePhase.MainGame &&
               court.gameMode == JolenCourtGenerator.GameMode.Mode2_TatlongButas &&
               !slot.isKiller && slot.sequenceStepIndex >= 1;
    }

    private bool CanUseTudlaNow(PlayerSlot slot)
    {
        if (currentPhase != GamePhase.MainGame || slot.marble == null) return false;
        if (court.gameMode == JolenCourtGenerator.GameMode.Mode1_BilogTatsing) return allowTudlaThrowInBilog;
        return IsTatlongFirstHoleAttempt(slot) || IsTatlongChoiceStage(slot);
    }

    private List<PlayerSlot> GetShootableOpponents(PlayerSlot slot)
    {
        return playerSlots.Where(o => o != slot && !o.isEliminated && o.marble != null &&
                                      o.marble.gameObject.activeInHierarchy).ToList();
    }

    private void CycleAimTarget(PlayerSlot slot)
    {
        var opponents = GetShootableOpponents(slot);
        aimTargetIndex = (aimTargetIndex + 1) % (opponents.Count + 1);

        Vector3 targetPoint;
        string label;
        if (aimTargetIndex == 0)
        {
            targetPoint = court.GetTatlongHoleWorldPosition(GetCurrentTargetHoleIndex(slot));
            label = $"HOLE {GetCurrentTargetHoleIndex(slot) + 1}";
        }
        else
        {
            PlayerSlot prey = opponents[aimTargetIndex - 1];
            targetPoint = prey.marble.transform.position;
            label = $"{prey.playerName}'s Jolen";
        }

        Vector3 dir = targetPoint - slot.marble.transform.position;
        dir.y = 0f;
        if (dir.sqrMagnitude > 0.001f) aimYaw = Quaternion.LookRotation(dir).eulerAngles.y;
        statusBanner = $"AIMING AT {label} | TAB: change target | T: Toss/Flick";
    }

    private void ToggleYellowLineStart(PlayerSlot slot)
    {
        JolenPlayerMarble m = slot.marble;
        Vector3 local = court.transform.InverseTransformPoint(m.transform.position);
        bool onYellow = local.z > court.startLineZ + 0.5f;
        float z = onYellow ? court.startLineZ - 0.15f : court.pamanoLineZ - 0.12f;
        m.TeleportTo(court.transform.TransformPoint(new Vector3(local.x, 0.08f, z)));

        Vector3 toHole = court.GetTatlongHoleWorldPosition(0) - m.transform.position;
        toHole.y = 0f;
        if (toHole.sqrMagnitude > 0.001f) aimYaw = Quaternion.LookRotation(toHole).eulerAngles.y;
        statusBanner = onYellow ? "Back at the START LINE." : "Shooting from the YELLOW LINE.";
    }

    private void UpdateTurnBanner(PlayerSlot activeSlot)
    {
        if (currentPhase == GamePhase.Pamano)
        {
            statusBanner = manoBannerFormat.Replace("{player}", activeSlot.playerName);
        }
        else if (court.gameMode == JolenCourtGenerator.GameMode.Mode1_BilogTatsing)
        {
            string shotType = isTudlaThrowMode ? "TUDLA THROW" : "PITIK FLICK";
            string toggleHint = allowTudlaThrowInBilog ? " | T: Toggle Pitik/Tudla" : "";
            statusBanner = bilogBannerFormat
                .Replace("{shot}", shotType).Replace("{player}", activeSlot.playerName)
                .Replace("{captured}", activeSlot.capturedTayaCount.ToString())
                .Replace("{remaining}", CountActiveTayaInBilog().ToString()).Replace("{hint}", toggleHint);
        }
        else
        {
            string goal = GetSequenceStepLabel(activeSlot);
            string firstHoleHint = IsTatlongFirstHoleAttempt(activeSlot)
                ? (isTudlaThrowMode ? " | TOSS mode (T: Pitik, Y: yellow line)" : " | T: Toss into hole, Y: shoot from yellow line")
                : IsTatlongChoiceStage(activeSlot)
                    ? (isTudlaThrowMode ? " | TOSS mode (T: Flick, TAB: pick target)" : " | T: Toss again, TAB: aim at hole / opponent")
                    : "";
            statusBanner = tatlongBannerFormat
                .Replace("{player}", activeSlot.playerName).Replace("{goal}", goal).Replace("{hint}", firstHoleHint);
        }
    }

    private void UpdatePowerValueFromNormalized()
    {
        normalizedPower = Mathf.Clamp01(normalizedPower);

        if (currentPhase == GamePhase.Pamano || isTudlaThrowMode)
        {
            currentPowerValue = Mathf.Lerp(pamanoMinSpeed, pamanoMaxSpeed, normalizedPower);
        }
        else
        {
            currentPowerValue = Mathf.Lerp(mainGameMinForce, mainGameMaxForce, normalizedPower);
        }
    }

    private bool IsPointerOverHudControls()
    {
        float guiY = Screen.height - Input.mousePosition.y;
        if (guiY <= 68f) return true;
        if (guiY <= 200f && Input.mousePosition.x <= 600f) return true;
        return false;
    }

    private void Update()
    {
        AnimateTargetHoleHighlight();

        if (Input.GetKeyDown(hudEditKey) && !isModePanelOpen) hudEditMode = !hudEditMode;
        if (hudEditMode) return; // freeze game input while arranging the HUD

        if (!isInitialized || isModePanelOpen || currentPhase == GamePhase.RoundOver || playerSlots.Count == 0) return;

        PlayerSlot activeSlot = playerSlots[currentTurnIndex];
        if (activeSlot.marble == null) return;
        JolenPlayerMarble active = activeSlot.marble;

        if (turnState == TurnState.ReadyToAim && IsTatlongChoiceStage(activeSlot) && Input.GetKeyDown(KeyCode.Tab))
        {
            CycleAimTarget(activeSlot);
            if (showAimPreviewBeforeSpace) RefreshCurrentPhaseVisuals(active);
            return;
        }

        if (turnState == TurnState.ReadyToAim && IsTatlongFirstHoleAttempt(activeSlot) && Input.GetKeyDown(KeyCode.Y))
        {
            ToggleYellowLineStart(activeSlot);
            if (showAimPreviewBeforeSpace) RefreshCurrentPhaseVisuals(active);
            return;
        }

        if (turnState == TurnState.ReadyToAim &&
            CanUseTudlaNow(activeSlot) &&
            Input.GetKeyDown(KeyCode.T))
        {
            isTudlaThrowMode = !isTudlaThrowMode;
            UpdatePowerValueFromNormalized();
            if (showAimPreviewBeforeSpace) RefreshCurrentPhaseVisuals(active);
            UpdateTurnBanner(activeSlot);
            return;
        }

        if (turnState == TurnState.ReadyToAim || turnState == TurnState.Aiming)
        {
            HandleAimAndLaunchInputs(active);
        }
    }

    private void HandleAimAndLaunchInputs(JolenPlayerMarble active)
    {
        if (turnState == TurnState.Aiming && (Input.GetMouseButtonDown(1) || Input.GetKeyDown(KeyCode.Escape)))
        {
            isSpaceHeld = false;
            isMousePulling = false;
            turnState = TurnState.ReadyToAim;
            if (!showAimPreviewBeforeSpace) HideAllAimVisuals();
            return;
        }

        if (Input.GetKeyDown(KeyCode.Space))
        {
            isSpaceHeld = true;
            turnState = TurnState.Aiming;
            manualForceOverrideThisTurn = false;
            spaceChargeDirection = 1;
        }

        if (enableMousePullSlingshot && Input.GetMouseButtonDown(0) && !IsPointerOverHudControls())
        {
            isMousePulling = true;
            turnState = TurnState.Aiming;
            dragStartMousePos = Input.mousePosition;
            dragStartYaw = aimYaw;
        }

        if (isMousePulling && Input.GetMouseButton(0))
        {
            Vector3 dragDelta = dragStartMousePos - Input.mousePosition;

            float verticalDragPixels = Mathf.Abs(dragDelta.y);
            if (verticalDragPixels > 8f)
            {
                normalizedPower = Mathf.Clamp01(verticalDragPixels / Mathf.Max(20f, maxMouseDragPixels));
            }

            float horizontalNorm = Mathf.Clamp(dragDelta.x / Mathf.Max(20f, maxMouseDragPixels), -1f, 1f);
            float sign = invertSlingshotHorizontal ? 1f : -1f;
            aimYaw = dragStartYaw + horizontalNorm * mouseSlingshotYawRange * sign;
        }

        HandleKeyboardForceAndAim();

        if (isSpaceHeld && !isMousePulling && chargePowerWhileHoldingSpace && !manualForceOverrideThisTurn)
        {
            float precision = Input.GetKey(KeyCode.LeftShift) ? fineAimMultiplier : 1f;
            normalizedPower += spaceChargeDirection * spaceChargeSpeed * precision * Time.deltaTime;
            if (normalizedPower >= 1f)
            {
                normalizedPower = 1f;
                spaceChargeDirection = -1;
            }
            else if (normalizedPower <= 0.12f)
            {
                normalizedPower = 0.12f;
                spaceChargeDirection = 1;
            }
        }

        UpdatePowerValueFromNormalized();

        if (turnState == TurnState.Aiming || showAimPreviewBeforeSpace)
        {
            RefreshCurrentPhaseVisuals(active);
            UpdateSlingshotPullBand(active.transform.position);
        }
        else
        {
            HideAllAimVisuals();
        }

        if (isMousePulling && Input.GetMouseButtonUp(0))
        {
            isMousePulling = false;
            if (slingshotPullLine != null) slingshotPullLine.enabled = false;

            if (!isSpaceHeld)
            {
                if (normalizedPower > 0.03f)
                {
                    ExecuteLaunch(active);
                }
                else
                {
                    turnState = TurnState.ReadyToAim;
                    if (!showAimPreviewBeforeSpace) HideAllAimVisuals();
                }
                return;
            }
        }

        if (isSpaceHeld && Input.GetKeyUp(KeyCode.Space))
        {
            isSpaceHeld = false;
            isMousePulling = false;
            ExecuteLaunch(active);
        }
    }

    private void HandleKeyboardForceAndAim()
    {
        float precision = Input.GetKey(KeyCode.LeftShift) ? fineAimMultiplier : 1f;
        float forceDelta = 0f;

        if (Input.GetKey(KeyCode.E))
        {
            forceDelta += manualForceAdjustSpeed * precision * Time.deltaTime;
            manualForceOverrideThisTurn = true;
        }
        if (Input.GetKey(KeyCode.Q))
        {
            forceDelta -= manualForceAdjustSpeed * precision * Time.deltaTime;
            manualForceOverrideThisTurn = true;
        }

        float scroll = Input.mouseScrollDelta.y;
        if (Mathf.Abs(scroll) > 0.001f)
        {
            forceDelta += scroll * scrollWheelSensitivity * precision;
            manualForceOverrideThisTurn = true;
        }

        float horizontal = Input.GetAxis("Horizontal");
        aimYaw += horizontal * aimTurnSpeed * precision * Time.deltaTime;

        float vertical = Input.GetAxis("Vertical");
        if (currentPhase == GamePhase.Pamano || isTudlaThrowMode)
        {
            throwAngle = Mathf.Clamp(
                throwAngle + vertical * angleAdjustSpeed * precision * Time.deltaTime,
                minThrowAngle,
                maxThrowAngle
            );
        }
        else if (Mathf.Abs(vertical) > 0.01f)
        {
            forceDelta += vertical * manualForceAdjustSpeed * precision * Time.deltaTime;
            manualForceOverrideThisTurn = true;
        }

        if (Mathf.Abs(forceDelta) > 0f)
        {
            normalizedPower = Mathf.Clamp01(normalizedPower + forceDelta);
        }
    }

    private void UpdateSlingshotPullBand(Vector3 marblePos)
    {
        if (slingshotPullLine == null) return;

        if (!showSlingshotPullLine || !isMousePulling || normalizedPower <= 0.01f)
        {
            slingshotPullLine.enabled = false;
            return;
        }

        slingshotPullLine.enabled = true;
        Vector3 backDir = -(Quaternion.Euler(0f, aimYaw, 0f) * Vector3.forward);
        float pullLen = Mathf.Lerp(0.1f, 0.85f, normalizedPower);

        slingshotPullLine.SetPosition(0, marblePos);
        slingshotPullLine.SetPosition(1, marblePos + backDir * pullLen + Vector3.up * 0.04f);

        Color bandColor = Color.Lerp(Color.yellow, Color.red, normalizedPower);
        slingshotPullLine.startColor = bandColor;
        slingshotPullLine.endColor = bandColor;
    }

    private Vector3 GetArcLaunchVelocity()
    {
        Quaternion yawRot = Quaternion.Euler(0f, aimYaw, 0f);
        Vector3 forward = yawRot * Vector3.forward;
        float rad = throwAngle * Mathf.Deg2Rad;

        Vector3 launchDir = (forward * Mathf.Cos(rad) + Vector3.up * Mathf.Sin(rad)).normalized;
        return launchDir * currentPowerValue;
    }

    private void RefreshCurrentPhaseVisuals(JolenPlayerMarble active)
    {
        if (currentPhase == GamePhase.Pamano || isTudlaThrowMode)
        {
            UpdateAngryBirdsArcVisual(active);
        }
        else
        {
            UpdateGroundAimVisual(active.transform.position);
        }
    }

    private void UpdateAngryBirdsArcVisual(JolenPlayerMarble active)
    {
        if (groundAimLine != null) groundAimLine.enabled = false;
        if (groundTargetDot != null) groundTargetDot.gameObject.SetActive(false);

        Vector3 simPos = active.transform.position;
        Vector3 simVel = GetArcLaunchVelocity();
        float drag = active.Rb != null ? active.Rb.drag : 0.25f;
        float fixedDt = Time.fixedDeltaTime;
        float groundY = court.transform.position.y + 0.05f;

        Color arcColor = Color.Lerp(arcLowPowerColor, arcHighPowerColor, normalizedPower);

        int stepsPerDot = Mathf.Max(1, Mathf.RoundToInt(dotTimeInterval / fixedDt));
        int totalSteps = trajectoryDotCount * stepsPerDot;
        int placedDots = 0;
        Vector3 landingPos = simPos;
        bool foundLanding = false;

        for (int step = 1; step <= totalSteps; step++)
        {
            Vector3 prevPos = simPos;

            simVel += Physics.gravity * fixedDt;
            simVel *= Mathf.Clamp01(1f - drag * fixedDt);
            simPos += simVel * fixedDt;

            if (simVel.y < 0f && simPos.y <= groundY)
            {
                float t = Mathf.InverseLerp(prevPos.y, simPos.y, groundY);
                landingPos = Vector3.Lerp(prevPos, simPos, t);
                landingPos.y = court.transform.position.y + 0.012f;
                foundLanding = true;
                break;
            }

            if (step % stepsPerDot == 0 && placedDots < trajectoryDots.Count)
            {
                float progress = (float)placedDots / Mathf.Max(1, trajectoryDotCount - 1);
                float dotScale = Mathf.Lerp(startDotSize, endDotSize, progress);

                Transform dot = trajectoryDots[placedDots];
                dot.gameObject.SetActive(true);
                dot.position = simPos;
                dot.localScale = Vector3.one * dotScale;

                Color fadedColor = arcColor;
                fadedColor.a = Mathf.Lerp(1f, 0.45f, progress);
                SetMaterialColor(trajectoryDotMaterials[placedDots], fadedColor);

                placedDots++;
            }
        }

        for (int i = placedDots; i < trajectoryDots.Count; i++)
        {
            trajectoryDots[i].gameObject.SetActive(false);
        }

        if (landingRing != null)
        {
            landingRing.gameObject.SetActive(foundLanding);
            if (foundLanding)
            {
                landingRing.position = landingPos;
                SetMaterialColor(landingRingMaterial, arcColor);
            }
        }
    }

    private void UpdateGroundAimVisual(Vector3 marblePos)
    {
        for (int i = 0; i < trajectoryDots.Count; i++)
        {
            if (trajectoryDots[i] != null) trajectoryDots[i].gameObject.SetActive(false);
        }
        if (landingRing != null) landingRing.gameObject.SetActive(false);

        groundAimLine.enabled = true;
        groundTargetDot.gameObject.SetActive(true);

        Vector3 dir = Quaternion.Euler(0f, aimYaw, 0f) * Vector3.forward;
        float lineLen = Mathf.Lerp(0.55f, maxGroundAimLength, normalizedPower);

        Vector3 start = marblePos + Vector3.up * 0.02f;
        Vector3 end = start + dir * lineLen;

        groundAimLine.SetPosition(0, start);
        groundAimLine.SetPosition(1, end);

        Color powerColor = normalizedPower < 0.5f
            ? Color.Lerp(Color.green, Color.yellow, normalizedPower * 2f)
            : Color.Lerp(Color.yellow, Color.red, (normalizedPower - 0.5f) * 2f);

        groundAimLine.startColor = powerColor;
        groundAimLine.endColor = powerColor;

        groundTargetDot.position = new Vector3(end.x, court.transform.position.y + 0.015f, end.z);
        SetMaterialColor(groundDotMaterial, powerColor);
    }

    private void ExecuteLaunch(JolenPlayerMarble active)
    {
        turnState = TurnState.MarblesMoving;
        isSpaceHeld = false;
        isMousePulling = false;
        HideAllAimVisuals();

        foreach (var slot in playerSlots)
        {
            if (slot.marble != null) slot.marble.ClearShotContacts();
        }

        active.Rb.isKinematic = false;
        active.Rb.constraints = RigidbodyConstraints.None;
        active.Rb.WakeUp();

        if (currentPhase == GamePhase.Pamano || isTudlaThrowMode)
        {
            Vector3 launchVelocity = GetArcLaunchVelocity();
            active.Rb.AddForce(launchVelocity, ForceMode.VelocityChange);
        }
        else
        {
            Vector3 shootDir = Quaternion.Euler(0f, aimYaw, 0f) * Vector3.forward;
            active.Rb.AddForce(shootDir * currentPowerValue, ForceMode.Impulse);
        }

        StartCoroutine(WaitForMarblesToSettle());
    }

    private IEnumerator WaitForMarblesToSettle()
    {
        yield return new WaitForSeconds(0.25f);

        float elapsed = 0f;
        float maxSettleTime = 8f;

        while (!AllMarblesStopped() && elapsed < maxSettleTime)
        {
            elapsed += Time.deltaTime;

            for (int i = 0; i < playerSlots.Count; i++)
            {
                PlayerSlot slot = playerSlots[i];
                if (slot.marble != null && !slot.isEliminated && slot.marble.transform.position.y < court.transform.position.y - 2f)
                {
                    slot.marble.TeleportTo(GetStartLineSpawnWorldPos(i));
                }
            }
            yield return null;
        }

        foreach (var slot in playerSlots)
        {
            if (slot.marble != null && !slot.isEliminated && !slot.marble.IsStopped())
            {
                slot.marble.ForceStop();
            }
        }
        foreach (var t in tayaMarbles)
        {
            if (t != null && !t.isCaptured && !t.IsStopped()) t.ForceStop();
        }

        EvaluateEndOfTurn();
    }

    private bool AllMarblesStopped()
    {
        foreach (var slot in playerSlots)
        {
            if (slot.marble != null && !slot.isEliminated && !slot.marble.IsStopped()) return false;
        }
        foreach (var t in tayaMarbles)
        {
            if (t != null && !t.isCaptured && !t.IsStopped()) return false;
        }
        return true;
    }

    private void EvaluateEndOfTurn()
    {
        if (currentPhase == GamePhase.Pamano)
        {
            PlayerSlot tosser = playerSlots[currentTurnIndex];
            if (manoSinkInHole1WinsInstantly &&
                court.gameMode == JolenCourtGenerator.GameMode.Mode2_TatlongButas &&
                tosser.marble != null && IsMarbleInTatlongHole(tosser.marble, 0))
            {
                ResolvePamanoOrder(tosser);
                return;
            }

            if (currentTurnIndex + 1 < playerSlots.Count)
            {
                BeginTurn(currentTurnIndex + 1);
            }
            else
            {
                ResolvePamanoOrder();
            }
            return;
        }

        if (court.gameMode == JolenCourtGenerator.GameMode.Mode1_BilogTatsing)
        {
            EvaluateBilogTatsingTurn();
        }
        else
        {
            EvaluateTatlongButasTurn();
        }
    }

    private void EvaluateBilogTatsingTurn()
    {
        PlayerSlot activeSlot = playerSlots[currentTurnIndex];
        JolenPlayerMarble active = activeSlot.marble;

        int knockedOutThisShot = 0;
        foreach (var t in tayaMarbles)
        {
            if (t != null && !t.isCaptured && t.gameObject.activeSelf)
            {
                if (!IsInsideBilogCircle(t.transform.position))
                {
                    t.isCaptured = true;
                    t.gameObject.SetActive(false);
                    activeSlot.capturedTayaCount++;
                    active.capturedTayaCount = activeSlot.capturedTayaCount;
                    knockedOutThisShot++;
                }
            }
        }

        bool isKulong = IsInsideBilogCircle(active.transform.position);
        string kulongNote = "";

        if (isKulong)
        {
            activeSlot.wasKulong = true;
            active.wasKulong = true;
            court.SetBilogHighlight(true);

            if (strictKulongPenalty)
            {
                Vector3 penaltyLocal = GetSpiralSpotInsideBilog(CountActiveTayaInBilog(), tayaMarbles.Count + 1);
                if (activeSlot.capturedTayaCount > 0)
                {
                    activeSlot.capturedTayaCount--;
                    active.capturedTayaCount = activeSlot.capturedTayaCount;
                    JolenPlayerMarble returnedTaya = tayaMarbles.FirstOrDefault(m => m != null && m.isCaptured);
                    if (returnedTaya != null)
                    {
                        returnedTaya.isCaptured = false;
                        returnedTaya.gameObject.SetActive(true);
                        returnedTaya.TeleportTo(court.transform.TransformPoint(penaltyLocal));
                    }
                    kulongNote = " +1 Penalty Taya returned to pot!";
                }
                else
                {
                    SpawnSingleTayaMarble(penaltyLocal, tayaMarbles.Count, false);
                    kulongNote = " +1 Penalty Taya added to pot!";
                }
            }
        }

        if (CountActiveTayaInBilog() == 0)
        {
            currentPhase = GamePhase.RoundOver;
            int topScore = playerSlots.Max(p => p.capturedTayaCount);
            List<PlayerSlot> leaders = playerSlots.Where(p => p.capturedTayaCount == topScore).ToList();

            if (leaders.Count == 1)
            {
                statusBanner = $"CIRCLE EMPTY! {leaders[0].playerName} WINS WITH {topScore} CAPTURED TAYA!";
            }
            else
            {
                string tiedNames = string.Join(" & ", leaders.Select(l => l.playerName));
                statusBanner = $"CIRCLE EMPTY! TIE BETWEEN {tiedNames} ({topScore} TAYA EACH)!";
            }
            return;
        }

        if (isKulong)
        {
            int nextAfterKulong = (currentTurnIndex + 1) % playerSlots.Count;
            BeginTurn(nextAfterKulong);
            statusBanner = $"KULONG! {activeSlot.playerName}'s pamato stopped inside the circle—turn over!{kulongNote}";
            return;
        }

        if (knockedOutThisShot > 0)
        {
            BeginTurn(currentTurnIndex);
            statusBanner = $"STREAK! {activeSlot.playerName} knocked out {knockedOutThisShot} Taya (Total: {activeSlot.capturedTayaCount}) — BONUS TURN!";
            return;
        }

        int nextIndex = (currentTurnIndex + 1) % playerSlots.Count;
        BeginTurn(nextIndex);
    }

    private void EvaluateTatlongButasTurn()
    {
        PlayerSlot activeSlot = playerSlots[currentTurnIndex];
        JolenPlayerMarble active = activeSlot.marble;

        if (activeSlot.isKiller)
        {
            int eliminatedThisShot = 0;
            string eliminatedNames = "";

            foreach (var hitMarble in active.hitMarblesThisShot)
            {
                PlayerSlot targetSlot = playerSlots.FirstOrDefault(s => s.marble == hitMarble);
                if (targetSlot != null && targetSlot != activeSlot && !targetSlot.isEliminated)
                {
                    targetSlot.isEliminated = true;
                    targetSlot.marble.isEliminated = true;
                    targetSlot.marble.gameObject.SetActive(false);
                    ClaimStakeFromTatlongPool(activeSlot, tayaStakePerPlayer);

                    eliminatedThisShot++;
                    eliminatedNames += (eliminatedNames.Length > 0 ? ", " : "") + targetSlot.playerName;
                }
            }

            if (CountSurvivingPlayers() <= 1)
            {
                currentPhase = GamePhase.RoundOver;
                ClaimStakeFromTatlongPool(activeSlot, tayaMarbles.Count);
                statusBanner = $"{activeSlot.playerName} ELIMINATED {eliminatedNames} AND WINS THE MATCH ({activeSlot.tayaStakesWon} TAYA)!";
                return;
            }

            if (eliminatedThisShot > 0)
            {
                BeginTurn(currentTurnIndex);
                statusBanner = $"KILLER HIT! {activeSlot.playerName} eliminated {eliminatedNames} (+Taya) and gets a BONUS TURN!";
                return;
            }

            int nextAfterKillerMiss = GetNextSurvivingPlayerIndex(currentTurnIndex);
            BeginTurn(nextAfterKillerMiss);
            return;
        }

        // Rule: hitting an opponent's marble (including one resting inside a hole)
        // sends the victim back to the Start Line to shoot again on their next turn.
        string hitNames = "";
        if (hitSendsVictimToStartLine)
        {
            int slotCount = playerSlots.Count;
            foreach (var hitMarble in active.hitMarblesThisShot)
            {
                PlayerSlot victim = playerSlots.FirstOrDefault(s => s.marble == hitMarble);
                if (victim == null || victim == activeSlot || victim.isEliminated) continue;

                int vi = playerSlots.IndexOf(victim);
                float xOffset = (vi - (slotCount - 1) * 0.5f) * 0.3f;
                Vector3 startSpot = court.transform.TransformPoint(new Vector3(xOffset, 0.08f, court.startLineZ - 0.15f));
                victim.marble.TeleportTo(startSpot);

                if (hitVictimLosesProgress)
                {
                    victim.sequenceStepIndex = 0;
                    victim.marble.sequenceStepIndex = 0;
                }
                hitNames += (hitNames.Length > 0 ? ", " : "") + victim.playerName;
            }
        }

        int[] seq = GetTatlongHoleSequence();
        int targetHoleIdx = GetCurrentTargetHoleIndex(activeSlot);
        bool sankTarget = IsMarbleInTatlongHole(active, targetHoleIdx);
        bool progressed = false;
        string skipNote = "";

        if (sankTarget)
        {
            activeSlot.sequenceStepIndex++;
            progressed = true;

            if (activeSlot.sequenceStepIndex >= seq.Length)
            {
                active.sequenceStepIndex = activeSlot.sequenceStepIndex;
                if (winOnSequenceComplete)
                {
                    currentPhase = GamePhase.RoundOver;
                    ClaimStakeFromTatlongPool(activeSlot, tayaMarbles.Count);
                    statusBanner = $"{activeSlot.playerName} COMPLETED THE WHOLE COURSE AND WINS THE MATCH ({activeSlot.tayaStakesWon} TAYA)!";
                    return;
                }

                activeSlot.isKiller = true;
                active.SetKillerState(true);
                BeginTurn(currentTurnIndex);
                statusBanner = $"{activeSlot.playerName} COMPLETED ALL HOLES! KILLER STATE ACTIVATED + BONUS TURN!";
                return;
            }
        }

        // Hit rule: hitting another player lets you skip the next hole (never the final one).
        if (hitNames.Length > 0 && hitSkipsNextHole && activeSlot.sequenceStepIndex < seq.Length - 1)
        {
            int skippedHole = seq[activeSlot.sequenceStepIndex] + 1;
            activeSlot.sequenceStepIndex++;
            progressed = true;
            skipNote = $" SKIPPED HOLE {skippedHole}!";
        }

        active.sequenceStepIndex = activeSlot.sequenceStepIndex;

        if (progressed || (hitNames.Length > 0 && hitGrantsBonusTurn))
        {
            int nextHoleNum = seq[Mathf.Clamp(activeSlot.sequenceStepIndex, 0, seq.Length - 1)] + 1;
            BeginTurn(currentTurnIndex);

            string head = sankTarget ? $"{activeSlot.playerName} SANK HOLE {targetHoleIdx + 1}!" : $"{activeSlot.playerName} HIT {hitNames}!";
            if (sankTarget && hitNames.Length > 0) head += $" Also hit {hitNames}!";
            statusBanner = $"{head}{skipNote} BONUS TURN -> Aim for HOLE {nextHoleNum}!";
            return;
        }

        int nextIndex = GetNextSurvivingPlayerIndex(currentTurnIndex);
        BeginTurn(nextIndex);
        if (hitNames.Length > 0) statusBanner = $"{activeSlot.playerName} hit {hitNames} - sent back to the Start Line.";
    }

    private void ResolvePamanoOrder(PlayerSlot instantWinner = null)
    {
        foreach (var slot in playerSlots)
        {
            if (slot == instantWinner)
            {
                slot.lastPamanoDistance = 0f;
            }
            else if (instantWinner != null && slot.marble == null)
            {
                slot.lastPamanoDistance = float.MaxValue;
            }
            else if (slot.marble != null)
            {
                Vector3 localPos = court.transform.InverseTransformPoint(slot.marble.transform.position);
                if (manoTargetsHole1InTatlong && court.gameMode == JolenCourtGenerator.GameMode.Mode2_TatlongButas)
                {
                    Vector2 hole1 = court.GetTatlongHoleLocalXZ(0);
                    slot.lastPamanoDistance = Vector2.Distance(new Vector2(localPos.x, localPos.z), hole1);
                }
                else
                {
                    slot.lastPamanoDistance = Mathf.Abs(localPos.z - court.pamanoLineZ);
                }
            }
        }

        playerSlots = playerSlots.OrderBy(s => s.lastPamanoDistance).ToList();

        court.SetPamanoLineVisible(false);

        if (instantWinner != null)
        {
            foreach (var slot in playerSlots)
            {
                if (slot == instantWinner) continue;
                if (slot.marble != null)
                {
                    slot.marble.gameObject.SetActive(false);
                    Destroy(slot.marble.gameObject);
                    slot.marble = null;
                }
                slot.isEliminated = false;
                slot.wasKulong = false;
                slot.sequenceStepIndex = 0;
                slot.isKiller = false;
            }
            instantWinner.sequenceStepIndex = 1;
            instantWinner.isKiller = false;
            instantWinner.marble.sequenceStepIndex = 1;
        }
        else if (resetToStartLineAfterPamano)
        {
            ClearAllPlayerMarbles();
            foreach (var slot in playerSlots)
            {
                slot.isEliminated = false;
                slot.wasKulong = false;
                slot.sequenceStepIndex = 0;
                slot.isKiller = false;
            }
        }

        currentPhase = GamePhase.MainGame;
        BeginTurn(0);
        if (instantWinner != null)
        {
            statusBanner = $"{instantWinner.playerName} SANK HOLE 1 ON THE MANO! Goes first and shoots again at HOLE 2!";
            return;
        }
        statusBanner = $"MANO WINNER: {playerSlots[0].playerName} ({playerSlots[0].lastPamanoDistance:F2}m from {(manoTargetsHole1InTatlong && court.gameMode == JolenCourtGenerator.GameMode.Mode2_TatlongButas ? "Hole 1" : "line")}) goes first!";
    }

    public void RestartRound()
    {
        StopAllCoroutines();
        isSpaceHeld = false;
        isMousePulling = false;
        isTudlaThrowMode = false;

        court.SetPamanoLineVisible(true);
        InitializePlayerSlots();
        SpawnTayaPoolForActiveMode();
        currentPhase = GamePhase.Pamano;
        BeginTurn(0);
    }

    private void LateUpdate()
    {
        if (!isInitialized || playerSlots.Count == 0 || mainCamera == null) return;

        if (isModePanelOpen || playerSlots[currentTurnIndex].marble == null)
        {
            Vector3 overviewPos = court.transform.TransformPoint(new Vector3(0f, 3.6f, court.startLineZ - 1.9f));
            Vector3 overviewTarget = court.transform.position + Vector3.up * 0.1f;

            mainCamera.transform.position = Vector3.Lerp(
                mainCamera.transform.position,
                overviewPos,
                Time.deltaTime * cameraSmoothSpeed
            );
            mainCamera.transform.LookAt(overviewTarget);
            return;
        }

        JolenPlayerMarble active = playerSlots[currentTurnIndex].marble;
        Quaternion aimRot = Quaternion.Euler(0f, aimYaw, 0f);

        Vector3 offset = (currentPhase == GamePhase.Pamano || isTudlaThrowMode)
            ? pamanoCameraOffset
            : mainGameCameraOffset;

        Vector3 desiredCamPos = active.transform.position + aimRot * offset;
        desiredCamPos.y = Mathf.Max(desiredCamPos.y, court.transform.position.y + 0.65f);

        mainCamera.transform.position = Vector3.Lerp(
            mainCamera.transform.position,
            desiredCamPos,
            Time.deltaTime * cameraSmoothSpeed
        );

        float lookUpBoost = (currentPhase == GamePhase.Pamano || isTudlaThrowMode)
            ? Mathf.Lerp(0.15f, 0.75f, Mathf.InverseLerp(minThrowAngle, maxThrowAngle, throwAngle))
            : 0f;

        Vector3 lookTarget = active.transform.position + (aimRot * Vector3.forward) * 1.4f + Vector3.up * lookUpBoost;
        mainCamera.transform.LookAt(lookTarget);
    }

    private Font GetHudFont()
    {
        return hudFont != null ? hudFont : bodyFont;
    }

    private GUIStyle MakeHudBoxStyle(Texture2D background, int fontSize, TextAnchor anchor)
    {
        GUIStyle style = new GUIStyle(GUI.skin.box)
        {
            fontSize = fontSize,
            alignment = anchor,
            richText = false,
            padding = new RectOffset(10, 10, 6, 6)
        };
        Font f = GetHudFont();
        if (f != null) style.font = f;

        if (background != null)
        {
            style.normal.background = background;
            style.hover.background = background;
            style.active.background = background;
            style.focused.background = background;
            style.border = new RectOffset(hudBackgroundBorder, hudBackgroundBorder, hudBackgroundBorder, hudBackgroundBorder);
        }

        style.normal.textColor = hudTextColor;
        style.hover.textColor = hudTextColor;
        style.active.textColor = hudTextColor;
        style.focused.textColor = hudTextColor;
        return style;
    }

    private GUIStyle MakeHudLabelStyle(int fontSize, TextAnchor anchor, FontStyle fontStyle = FontStyle.Normal)
    {
        return CreateStaticLabelStyle(fontSize, GetHudFont(), hudTextColor, anchor, fontStyle);
    }

    // Draws text with an optional dark shadow so it stays readable on any background.
    private void DrawHudLabel(Rect rect, string text, GUIStyle style)
    {
        if (hudTextShadow)
        {
            Color original = style.normal.textColor;
            style.normal.textColor = new Color(0f, 0f, 0f, 0.8f);
            GUI.Label(new Rect(rect.x + 1.5f, rect.y + 1.5f, rect.width, rect.height), text, style);
            style.normal.textColor = original;
        }
        GUI.Label(rect, text, style);
    }

    private void OnGUI()
    {
        if (!isInitialized) return;

        if (isModePanelOpen)
        {
            DrawModeSelectionPanel();
            return;
        }

        if (!hudLayoutLoaded) LoadHudLayout();

        bool controlsVisible = turnState == TurnState.ReadyToAim || turnState == TurnState.Aiming || hudEditMode;

        // Element rectangles (computed once so edit mode and drawing always agree)
        Rect bannerRect = GetHudRect(hudBanner, Screen.width - 40f, hudBanner.size.y > 0f ? hudBanner.size.y : 42f);
        float standingsH = hudStandings.size.y > 0f ? hudStandings.size.y : 30f + playerSlots.Count * 24f;
        Rect standingsRect = GetHudRect(hudStandings, 300f, standingsH);
        Rect forceRect = GetHudRect(hudForceBar, 290f, 26f);
        Rect hintRect = GetHudRect(hudHint, 595f, 26f);
        Rect buttonsRect = GetHudRect(hudButtons, 140f, 34f);

        if (hudEditMode) HandleHudEditInput(bannerRect, standingsRect, forceRect, hintRect, buttonsRect, controlsVisible);

        // ---- Banner ----
        Matrix4x4 mBanner = BeginHudRotation(bannerRect, hudBanner.rotation);
        GUIStyle bannerBoxStyle = MakeHudBoxStyle(hudBannerBackground, hudBanner.fontSize, TextAnchor.MiddleCenter);
        GUI.Box(bannerRect, GUIContent.none, bannerBoxStyle);
        GUIStyle bannerLabel = MakeHudLabelStyle(hudBanner.fontSize, hudBanner.textAlign, FontStyle.Bold);
        FitHudText(bannerLabel, statusBanner, bannerRect.width - 24f);
        Rect bannerText = PadRect(bannerRect, hudBanner);
        bannerText.x += 12f; bannerText.width -= 24f;
        DrawHudLabel(bannerText, statusBanner, bannerLabel);
        EndHudRotation(mBanner);

        // ---- Standings ----
        Matrix4x4 mStandings = BeginHudRotation(standingsRect, hudStandings.rotation);
        GUIStyle panelBoxStyle = MakeHudBoxStyle(hudStandingsBackground, hudStandings.fontSize, TextAnchor.UpperCenter);
        GUI.Box(standingsRect, GUIContent.none, panelBoxStyle);

        string standingsTitle = court.gameMode == JolenCourtGenerator.GameMode.Mode1_BilogTatsing
            ? $"BILOG / TATSING (Pot: {CountActiveTayaInBilog()})"
            : standingsTitleText;
        GUIStyle titleStyle = MakeHudLabelStyle(hudStandings.fontSize, hudStandings.textAlign, FontStyle.Bold);
        Rect standingsInner = PadRect(standingsRect, hudStandings);
        standingsInner.x += 14f; standingsInner.width -= 28f;
        float standingsContentH = 28f + playerSlots.Count * 24f;
        int standingsV = (int)hudStandings.textAlign / 3; // 0 top, 1 middle, 2 bottom
        float standingsTop = standingsV == 0 ? standingsInner.y + 4f
            : standingsV == 1 ? standingsInner.y + (standingsInner.height - standingsContentH) * 0.5f
            : standingsInner.yMax - standingsContentH - 4f;

        FitHudText(titleStyle, standingsTitle, standingsInner.width);
        DrawHudLabel(new Rect(standingsInner.x, standingsTop, standingsInner.width, 22f), standingsTitle, titleStyle);

        for (int i = 0; i < playerSlots.Count; i++)
        {
            PlayerSlot s = playerSlots[i];
            string marker = (i == currentTurnIndex && currentPhase != GamePhase.RoundOver) ? "> " : "   ";
            string row;

            if (court.gameMode == JolenCourtGenerator.GameMode.Mode1_BilogTatsing)
            {
                string statusTag = s.marble == null ? " (Waiting turn)" : (s.wasKulong ? " [KULONG]" : "");
                row = $"{marker}{s.playerName}: {s.capturedTayaCount} Captured{statusTag}";
            }
            else if (s.isEliminated)
                row = standingsEliminatedFormat.Replace("{marker}", marker).Replace("{player}", s.playerName);
            else if (s.marble == null)
                row = standingsWaitingFormat.Replace("{marker}", marker).Replace("{player}", s.playerName);
            else if (s.isKiller)
                row = standingsKillerFormat.Replace("{marker}", marker).Replace("{player}", s.playerName)
                    .Replace("{taya}", s.tayaStakesWon.ToString());
            else
                row = standingsRowFormat.Replace("{marker}", marker).Replace("{player}", s.playerName)
                    .Replace("{hole}", (GetCurrentTargetHoleIndex(s) + 1).ToString())
                    .Replace("{taya}", s.tayaStakesWon.ToString());

            GUIStyle rowStyle = MakeHudLabelStyle(hudStandings.fontSize, hudStandings.textAlign);
            FitHudText(rowStyle, row, standingsInner.width);
            DrawHudLabel(new Rect(standingsInner.x, standingsTop + 28f + i * 24f, standingsInner.width, 22f), row, rowStyle);
        }
        EndHudRotation(mStandings);

        if (controlsVisible)
        {
            // ---- Force bar ----
            Matrix4x4 mForce = BeginHudRotation(forceRect, hudForceBar.rotation);
            GUI.Box(forceRect, GUIContent.none, MakeHudBoxStyle(hudForceBarBackground, hudForceBar.fontSize, TextAnchor.MiddleCenter));

            Color prevColor = GUI.color;
            GUI.color = normalizedPower < 0.5f
                ? Color.Lerp(Color.green, Color.yellow, normalizedPower * 2f)
                : Color.Lerp(Color.yellow, Color.red, (normalizedPower - 0.5f) * 2f);
            GUI.DrawTexture(new Rect(forceRect.x + 2f, forceRect.y + 2f, (forceRect.width - 4f) * normalizedPower, forceRect.height - 4f), Texture2D.whiteTexture);
            GUI.color = prevColor;

            string forceFormat = turnState == TurnState.Aiming ? aimingLabelFormat : forceLabelFormat;
            string stateLabel = forceFormat
                .Replace("{percent}", (normalizedPower * 100f).ToString("F0"))
                .Replace("{value}", currentPowerValue.ToString("F1"));

            GUIStyle forceLabel = MakeHudLabelStyle(hudForceBar.fontSize, hudForceBar.textAlign, FontStyle.Bold);
            FitHudText(forceLabel, stateLabel, forceRect.width - 12f);
            Rect forceText = PadRect(forceRect, hudForceBar);
            forceText.x += 6f; forceText.width -= 12f;
            DrawHudLabel(forceText, stateLabel, forceLabel);

            float sliderVal = GUI.HorizontalSlider(new Rect(forceRect.x, forceRect.yMax + 4f, forceRect.width, 18f), normalizedPower, 0f, 1f);
            if (!Mathf.Approximately(sliderVal, normalizedPower))
            {
                normalizedPower = sliderVal;
                manualForceOverrideThisTurn = true;
            }
            UpdatePowerValueFromNormalized();
            EndHudRotation(mForce);

            // ---- Controls hint ----
            Matrix4x4 mHint = BeginHudRotation(hintRect, hudHint.rotation);
            string controlsHint = (currentPhase == GamePhase.Pamano || isTudlaThrowMode)
                ? hintTossFormat.Replace("{angle}", throwAngle.ToString("F0"))
                : hintFlickText;

            GUI.Box(hintRect, GUIContent.none, MakeHudBoxStyle(hudHintBackground, hudHint.fontSize, TextAnchor.MiddleCenter));
            GUIStyle hintLabel = MakeHudLabelStyle(hudHint.fontSize, hudHint.textAlign);
            FitHudText(hintLabel, controlsHint, hintRect.width - 20f);
            Rect hintText = PadRect(hintRect, hudHint);
            hintText.x += 10f; hintText.width -= 20f;
            DrawHudLabel(hintText, controlsHint, hintLabel);
            EndHudRotation(mHint);

            // ---- Buttons ----
            Matrix4x4 mButtons = BeginHudRotation(buttonsRect, hudButtons.rotation);
            float buttonX = buttonsRect.x;
            float buttonY = buttonsRect.y;
            float buttonH = buttonsRect.height;
            Color buttonFallback = new Color(0.22f, 0.24f, 0.28f, 0.95f);

            if (DrawHoverImageButton(new Rect(buttonX, buttonY, buttonsRect.width, buttonH), changeModeButtonText,
                setupButtonImage, setupButtonSelectedImage, hudButtons.fontSize, buttonTextColor, buttonFallback) && !hudEditMode)
            {
                EndHudRotation(mButtons);
                OpenModeSelectionPanel();
                return;
            }
            buttonX += buttonsRect.width + 8f;

            if (!hudEditMode && playerSlots[currentTurnIndex].marble != null)
            {
                PlayerSlot cur = playerSlots[currentTurnIndex];

                if (turnState == TurnState.ReadyToAim && CanUseTudlaNow(cur))
                {
                    string toggleText = isTudlaThrowMode ? switchToFlickButtonText : switchToTossButtonText;
                    if (DrawHoverImageButton(new Rect(buttonX, buttonY, 220f, buttonH), toggleText,
                        setupButtonImage, setupButtonSelectedImage, hudButtons.fontSize, buttonTextColor, buttonFallback))
                    {
                        isTudlaThrowMode = !isTudlaThrowMode;
                        UpdatePowerValueFromNormalized();
                        if (showAimPreviewBeforeSpace) RefreshCurrentPhaseVisuals(cur.marble);
                        UpdateTurnBanner(cur);
                    }
                    buttonX += 228f;
                }

                if (turnState == TurnState.ReadyToAim && IsTatlongChoiceStage(cur))
                {
                    if (DrawHoverImageButton(new Rect(buttonX, buttonY, 220f, buttonH), changeTargetButtonText,
                        setupButtonImage, setupButtonSelectedImage, hudButtons.fontSize, buttonTextColor, buttonFallback))
                    {
                        CycleAimTarget(cur);
                        if (showAimPreviewBeforeSpace) RefreshCurrentPhaseVisuals(cur.marble);
                    }
                }
            }
            EndHudRotation(mButtons);
        }
        else if (currentPhase == GamePhase.RoundOver)
        {
            if (DrawHoverImageButton(new Rect(Screen.width * 0.5f - 205f, 75, 195, 46), "Play Again",
                mode1ButtonImage, mode1ButtonHoverImage, 17, buttonTextColor, new Color(0.18f, 0.65f, 0.32f, 1f)))
            {
                RestartRound();
            }
            if (DrawHoverImageButton(new Rect(Screen.width * 0.5f + 10f, 75, 195, 46), "Change Mode",
                mode2ButtonImage, mode2ButtonHoverImage, 17, buttonTextColor, new Color(0.75f, 0.20f, 0.20f, 1f)))
            {
                OpenModeSelectionPanel();
            }
        }

        if (hudEditMode) DrawHudEditOverlay(bannerRect, standingsRect, forceRect, hintRect, buttonsRect);
    }

    // ================= HUD layout helpers & live edit mode =================
    private bool hudEditMode = false;
    private bool hudLayoutLoaded = false;
    private string hudDefaultLayoutJson;
    private HudElementLayout hudDragTarget;
    private bool hudDragResizing;
    private Rect hudDragStartRect;
    private const string HudPrefsKey = "JolenHudLayout_v1";

    private Rect GetHudRect(HudElementLayout l, float defaultW, float defaultH)
    {
        float w = l.size.x > 0f ? l.size.x : defaultW;
        float h = l.size.y > 0f ? l.size.y : defaultH;
        float x, y;

        switch (l.anchor)
        {
            case HudAnchor.TopCenter:
            case HudAnchor.BottomCenter:
                x = (Screen.width - w) * 0.5f + l.offset.x; break;
            case HudAnchor.TopRight:
            case HudAnchor.BottomRight:
                x = Screen.width - w - l.offset.x; break;
            default:
                x = l.offset.x; break;
        }

        if (l.anchor == HudAnchor.BottomLeft || l.anchor == HudAnchor.BottomCenter || l.anchor == HudAnchor.BottomRight)
            y = Screen.height - h - l.offset.y;
        else
            y = l.offset.y;

        return new Rect(x, y, w, h);
    }

    private void MoveHudElement(HudElementLayout l, Vector2 delta)
    {
        bool right = l.anchor == HudAnchor.TopRight || l.anchor == HudAnchor.BottomRight;
        bool bottom = l.anchor == HudAnchor.BottomLeft || l.anchor == HudAnchor.BottomCenter || l.anchor == HudAnchor.BottomRight;
        l.offset.x += right ? -delta.x : delta.x;
        l.offset.y += bottom ? -delta.y : delta.y;
    }

    private void FitHudText(GUIStyle style, string text, float maxWidth)
    {
        if (!hudAutoShrinkText) return;
        GUIContent content = new GUIContent(text);
        while (style.fontSize > 8 && style.CalcSize(content).x > maxWidth) style.fontSize--;
    }

    private void HandleHudEditInput(Rect banner, Rect standings, Rect force, Rect hint, Rect buttons, bool controlsVisible)
    {
        Event e = Event.current;

        if (e.type == EventType.MouseDown && e.button == 0 && hudDragTarget == null && !GetHudEditPanelRect().Contains(e.mousePosition))
        {
            var items = new List<KeyValuePair<HudElementLayout, Rect>>
            {
                new KeyValuePair<HudElementLayout, Rect>(hudBanner, banner),
                new KeyValuePair<HudElementLayout, Rect>(hudStandings, standings),
                new KeyValuePair<HudElementLayout, Rect>(hudForceBar, force),
                new KeyValuePair<HudElementLayout, Rect>(hudHint, hint),
                new KeyValuePair<HudElementLayout, Rect>(hudButtons, buttons)
            };

            // Resize handles win over moving
            for (int idx = 0; idx < items.Count; idx++)
            {
                var kv = items[idx];
                Rect handle = new Rect(kv.Value.xMax - 16f, kv.Value.yMax - 16f, 16f, 16f);
                if (handle.Contains(e.mousePosition))
                {
                    hudSelectedId = idx;
                    hudDragTarget = kv.Key; hudDragResizing = true; hudDragStartRect = kv.Value;
                    if (kv.Key.size.x <= 0f) kv.Key.size.x = kv.Value.width;
                    if (kv.Key.size.y <= 0f) kv.Key.size.y = kv.Value.height;
                    e.Use();
                    return;
                }
            }
            for (int idx = 0; idx < items.Count; idx++)
            {
                var kv = items[idx];
                if (kv.Value.Contains(e.mousePosition))
                {
                    hudSelectedId = idx;
                    hudDragTarget = kv.Key; hudDragResizing = false; hudDragStartRect = kv.Value;
                    e.Use();
                    return;
                }
            }
        }
        else if (e.type == EventType.MouseDrag && hudDragTarget != null)
        {
            if (hudDragResizing)
            {
                hudDragTarget.size.x = Mathf.Max(40f, hudDragTarget.size.x + e.delta.x);
                hudDragTarget.size.y = Mathf.Max(18f, hudDragTarget.size.y + e.delta.y);
            }
            else
            {
                MoveHudElement(hudDragTarget, e.delta);
            }
            e.Use();
        }
        else if (e.type == EventType.MouseUp && hudDragTarget != null)
        {
            hudDragTarget = null;
            e.Use();
        }
    }

    private void DrawHudOutline(Rect r, string label, Color c)
    {
        Color prev = GUI.color;
        GUI.color = c;
        GUI.DrawTexture(new Rect(r.x, r.y, r.width, 2f), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(r.x, r.yMax - 2f, r.width, 2f), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(r.x, r.y, 2f, r.height), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(r.xMax - 2f, r.y, 2f, r.height), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(r.xMax - 16f, r.yMax - 16f, 16f, 16f), Texture2D.whiteTexture);
        GUI.color = prev;

        GUIStyle tag = new GUIStyle(GUI.skin.label) { fontSize = 11, fontStyle = FontStyle.Bold };
        tag.normal.textColor = Color.black;
        GUI.color = c;
        GUI.DrawTexture(new Rect(r.x, r.y - 16f, label.Length * 7f + 10f, 16f), Texture2D.whiteTexture);
        GUI.color = prev;
        GUI.Label(new Rect(r.x + 4f, r.y - 17f, 200f, 18f), label, tag);
    }

    private void DrawHudEditOverlay(Rect banner, Rect standings, Rect force, Rect hint, Rect buttons)
    {
        Color c = new Color(1f, 0.85f, 0.1f, 0.95f);
        Color sel = new Color(0.2f, 1f, 0.4f, 1f);
        DrawHudOutline(banner, "BANNER", hudSelectedId == 0 ? sel : c);
        DrawHudOutline(standings, "STANDINGS", hudSelectedId == 1 ? sel : c);
        DrawHudOutline(force, "FORCE BAR", hudSelectedId == 2 ? sel : c);
        DrawHudOutline(hint, "CONTROLS HINT", hudSelectedId == 3 ? sel : c);
        DrawHudOutline(buttons, "BUTTONS", hudSelectedId == 4 ? sel : c);
        DrawHudEditPanel();

        float w = 560f, h = 62f;
        Rect bar = new Rect((Screen.width - w) * 0.5f, Screen.height - h - 16f, w, h);
        GUI.Box(bar, GUIContent.none);
        GUIStyle info = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 12 };
        GUI.Label(new Rect(bar.x, bar.y + 2f, bar.width, 20f),
            $"HUD EDIT MODE  |  drag to move, corner square to resize, click to edit text  |  {hudEditKey} to exit", info);

        if (GUI.Button(new Rect(bar.x + 20f, bar.y + 26f, 160f, 28f), "Save Layout")) SaveHudLayout();
        if (GUI.Button(new Rect(bar.x + 200f, bar.y + 26f, 160f, 28f), "Reset to Default")) ResetHudLayout();
        if (GUI.Button(new Rect(bar.x + 380f, bar.y + 26f, 160f, 28f), "Close Edit Mode")) hudEditMode = false;
    }

    private Rect PadRect(Rect r, HudElementLayout l)
    {
        return new Rect(r.x + l.padLeft, r.y + l.padTop,
            Mathf.Max(10f, r.width - l.padLeft - l.padRight), Mathf.Max(10f, r.height - l.padTop - l.padBottom));
    }

    private Matrix4x4 BeginHudRotation(Rect r, float degrees)
    {
        Matrix4x4 saved = GUI.matrix;
        if (Mathf.Abs(degrees) > 0.01f) GUIUtility.RotateAroundPivot(degrees, r.center);
        return saved;
    }

    private void EndHudRotation(Matrix4x4 saved)
    {
        GUI.matrix = saved;
    }

    // ---------- Live text / orientation editor ----------
    private int hudSelectedId = 0; // 0 banner, 1 standings, 2 force bar, 3 hint, 4 buttons

    private HudElementLayout GetHudLayoutById(int id)
    {
        switch (id)
        {
            case 1: return hudStandings;
            case 2: return hudForceBar;
            case 3: return hudHint;
            case 4: return hudButtons;
            default: return hudBanner;
        }
    }

    private Rect GetHudEditPanelRect()
    {
        if (!hudEditMode) return new Rect(-1000f, -1000f, 0f, 0f);
        float w = 420f, h = 560f;
        return new Rect(Screen.width - w - 16f, Screen.height - h - 16f, w, h);
    }

    private bool HudTextField(string label, ref string value, bool multiline, ref float y, Rect p)
    {
        GUIStyle small = new GUIStyle(GUI.skin.label) { fontSize = 11 };
        GUI.Label(new Rect(p.x + 10f, y, p.width - 20f, 18f), label, small);
        y += 18f;
        float h = multiline ? 46f : 22f;
        Rect r = new Rect(p.x + 10f, y, p.width - 20f, h);
        string v = multiline ? GUI.TextArea(r, value ?? "") : GUI.TextField(r, value ?? "");
        y += h + 6f;
        if (v == value) return false;
        value = v;
        return true;
    }

    private int HudPadSlider(Rect r, string label, int value)
    {
        GUI.Label(new Rect(r.x, r.y, 44f, r.height), label);
        return Mathf.RoundToInt(GUI.HorizontalSlider(new Rect(r.x + 46f, r.y + 5f, r.width - 76f, 16f), value, -40f, 120f));
    }

    private void DrawHudEditPanel()
    {
        Rect p = GetHudEditPanelRect();
        GUI.Box(p, GUIContent.none);
        HudElementLayout l = GetHudLayoutById(hudSelectedId);
        string[] names = { "BANNER", "STANDINGS", "FORCE BAR", "CONTROLS HINT", "BUTTONS" };

        GUIStyle head = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, fontSize = 13 };
        GUI.Label(new Rect(p.x + 10f, p.y + 6f, p.width - 20f, 22f), $"EDITING: {names[hudSelectedId]}  (click a panel to select)", head);

        float y = p.y + 32f;
        bool changed = false;

        switch (hudSelectedId)
        {
            case 0:
                if (currentPhase == GamePhase.Pamano)
                    changed |= HudTextField("Banner text (Mano)  {player}", ref manoBannerFormat, true, ref y, p);
                else if (court.gameMode == JolenCourtGenerator.GameMode.Mode1_BilogTatsing)
                    changed |= HudTextField("Banner text (Bilog)  {shot} {player} {captured} {remaining} {hint}", ref bilogBannerFormat, true, ref y, p);
                else
                    changed |= HudTextField("Banner text (Tatlong)  {player} {goal} {hint}", ref tatlongBannerFormat, true, ref y, p);
                break;
            case 1:
                HudTextField("Panel title (Tatlong)", ref standingsTitleText, false, ref y, p);
                HudTextField("Row  {marker} {player} {hole} {taya}", ref standingsRowFormat, false, ref y, p);
                HudTextField("Killer row  {marker} {player} {taya}", ref standingsKillerFormat, false, ref y, p);
                HudTextField("Waiting row  {marker} {player}", ref standingsWaitingFormat, false, ref y, p);
                break;
            case 2:
                HudTextField("Force label  {percent} {value}", ref forceLabelFormat, false, ref y, p);
                HudTextField("Aiming label  {percent} {value}", ref aimingLabelFormat, false, ref y, p);
                break;
            case 3:
                HudTextField("Toss hint  {angle}", ref hintTossFormat, true, ref y, p);
                HudTextField("Flick hint", ref hintFlickText, true, ref y, p);
                break;
            case 4:
                HudTextField("Change Mode button", ref changeModeButtonText, false, ref y, p);
                HudTextField("Switch to Flick button", ref switchToFlickButtonText, false, ref y, p);
                HudTextField("Switch to Toss button", ref switchToTossButtonText, false, ref y, p);
                HudTextField("Change Target button", ref changeTargetButtonText, false, ref y, p);
                break;
        }

        // Banner text is rebuilt right away so the change is visible immediately
        if (changed && playerSlots.Count > 0 && currentPhase != GamePhase.RoundOver)
            UpdateTurnBanner(playerSlots[currentTurnIndex]);

        y += 4f;
        GUI.Label(new Rect(p.x + 10f, y, 120f, 20f), $"Font size: {l.fontSize}");
        l.fontSize = Mathf.RoundToInt(GUI.HorizontalSlider(new Rect(p.x + 130f, y + 5f, p.width - 145f, 16f), l.fontSize, 8f, 64f));
        y += 28f;

        if (hudSelectedId != 4)
        {
            int hAlign = (int)l.textAlign % 3;   // 0 left, 1 center, 2 right
            int vAlign = (int)l.textAlign / 3;   // 0 top, 1 middle, 2 bottom
            string[] hNames = { "Left", "Center", "Right" };
            string[] vNames = { "Top", "Middle", "Bottom" };

            GUI.Label(new Rect(p.x + 10f, y, 80f, 22f), "Align:");
            for (int i = 0; i < 3; i++)
            {
                bool on = GUI.Toggle(new Rect(p.x + 70f + i * 112f, y, 108f, 24f), hAlign == i, hNames[i], GUI.skin.button);
                if (on && hAlign != i) hAlign = i;
            }
            y += 28f;
            GUI.Label(new Rect(p.x + 10f, y, 80f, 22f), "Vertical:");
            for (int i = 0; i < 3; i++)
            {
                bool on = GUI.Toggle(new Rect(p.x + 70f + i * 112f, y, 108f, 24f), vAlign == i, vNames[i], GUI.skin.button);
                if (on && vAlign != i) vAlign = i;
            }
            l.textAlign = (TextAnchor)(vAlign * 3 + hAlign);
            y += 32f;
        }

        if (hudSelectedId != 4)
        {
            GUI.Label(new Rect(p.x + 10f, y, p.width - 20f, 20f), "Text padding (nudge text inside the image):");
            y += 22f;
            float half = (p.width - 30f) * 0.5f;
            l.padLeft = HudPadSlider(new Rect(p.x + 10f, y, half, 20f), "Left", l.padLeft);
            l.padRight = HudPadSlider(new Rect(p.x + 20f + half, y, half, 20f), "Right", l.padRight);
            y += 24f;
            l.padTop = HudPadSlider(new Rect(p.x + 10f, y, half, 20f), "Top", l.padTop);
            l.padBottom = HudPadSlider(new Rect(p.x + 20f + half, y, half, 20f), "Bottom", l.padBottom);
            y += 30f;
        }

        GUI.Label(new Rect(p.x + 10f, y, 130f, 20f), $"Tilt: {l.rotation:F0}°");
        l.rotation = GUI.HorizontalSlider(new Rect(p.x + 100f, y + 5f, p.width - 190f, 16f), l.rotation, -90f, 90f);
        if (Mathf.Abs(l.rotation) < 2f) l.rotation = 0f; // snap to level
        if (GUI.Button(new Rect(p.xMax - 80f, y - 2f, 70f, 22f), "Level")) l.rotation = 0f;
        y += 30f;

        GUIStyle note = new GUIStyle(GUI.skin.label) { fontSize = 11, wordWrap = true };
        GUI.Label(new Rect(p.x + 10f, y, p.width - 20f, 40f),
            "Tip: move/resize by dragging on the screen. Press Save Layout below to keep text, position, size, alignment and tilt.", note);
    }

    private HudLayoutSave CaptureHudLayout()
    {
        return new HudLayoutSave
        {
            banner = hudBanner,
            standings = hudStandings,
            forceBar = hudForceBar,
            hint = hudHint,
            buttons = hudButtons,
            manoBanner = manoBannerFormat,
            tatlongBanner = tatlongBannerFormat,
            bilogBanner = bilogBannerFormat,
            standingsTitle = standingsTitleText,
            standingsRow = standingsRowFormat,
            standingsKiller = standingsKillerFormat,
            standingsWaiting = standingsWaitingFormat,
            standingsEliminated = standingsEliminatedFormat,
            forceLabel = forceLabelFormat,
            aimingLabel = aimingLabelFormat,
            hintToss = hintTossFormat,
            hintFlick = hintFlickText,
            changeMode = changeModeButtonText,
            switchToFlick = switchToFlickButtonText,
            switchToToss = switchToTossButtonText,
            changeTarget = changeTargetButtonText
        };
    }

    private void SaveHudLayout()
    {
        PlayerPrefs.SetString(HudPrefsKey, JsonUtility.ToJson(CaptureHudLayout()));
        PlayerPrefs.Save();
        statusBanner = "HUD layout saved!";
    }

    private void LoadHudLayout()
    {
        hudLayoutLoaded = true;
        hudDefaultLayoutJson = JsonUtility.ToJson(CaptureHudLayout());

        if (hudLoadSavedLayout && PlayerPrefs.HasKey(HudPrefsKey))
            ApplyHudLayoutJson(PlayerPrefs.GetString(HudPrefsKey));
    }

    private void ApplyHudLayoutJson(string json)
    {
        HudLayoutSave data = JsonUtility.FromJson<HudLayoutSave>(json);
        if (data == null) return;
        hudBanner.CopyFrom(data.banner);
        hudStandings.CopyFrom(data.standings);
        hudForceBar.CopyFrom(data.forceBar);
        hudHint.CopyFrom(data.hint);
        hudButtons.CopyFrom(data.buttons);

        if (!string.IsNullOrEmpty(data.manoBanner)) manoBannerFormat = data.manoBanner;
        if (!string.IsNullOrEmpty(data.tatlongBanner)) tatlongBannerFormat = data.tatlongBanner;
        if (!string.IsNullOrEmpty(data.bilogBanner)) bilogBannerFormat = data.bilogBanner;
        if (!string.IsNullOrEmpty(data.standingsTitle)) standingsTitleText = data.standingsTitle;
        if (!string.IsNullOrEmpty(data.standingsRow)) standingsRowFormat = data.standingsRow;
        if (!string.IsNullOrEmpty(data.standingsKiller)) standingsKillerFormat = data.standingsKiller;
        if (!string.IsNullOrEmpty(data.standingsWaiting)) standingsWaitingFormat = data.standingsWaiting;
        if (!string.IsNullOrEmpty(data.standingsEliminated)) standingsEliminatedFormat = data.standingsEliminated;
        if (!string.IsNullOrEmpty(data.forceLabel)) forceLabelFormat = data.forceLabel;
        if (!string.IsNullOrEmpty(data.aimingLabel)) aimingLabelFormat = data.aimingLabel;
        if (!string.IsNullOrEmpty(data.hintToss)) hintTossFormat = data.hintToss;
        if (!string.IsNullOrEmpty(data.hintFlick)) hintFlickText = data.hintFlick;
        if (!string.IsNullOrEmpty(data.changeMode)) changeModeButtonText = data.changeMode;
        if (!string.IsNullOrEmpty(data.switchToFlick)) switchToFlickButtonText = data.switchToFlick;
        if (!string.IsNullOrEmpty(data.switchToToss)) switchToTossButtonText = data.switchToToss;
        if (!string.IsNullOrEmpty(data.changeTarget)) changeTargetButtonText = data.changeTarget;
    }

    private void ResetHudLayout()
    {
        if (!string.IsNullOrEmpty(hudDefaultLayoutJson))
            ApplyHudLayoutJson(hudDefaultLayoutJson);
        PlayerPrefs.DeleteKey(HudPrefsKey);
        statusBanner = "HUD layout reset.";
    }

    private GUIStyle CreateStaticLabelStyle(
        int fontSize,
        Font fontAsset,
        Color inkColor,
        TextAnchor alignment,
        FontStyle fontStyle = FontStyle.Normal,
        bool wordWrap = false)
    {
        GUIStyle style = new GUIStyle(GUIStyle.none)
        {
            font = fontAsset != null ? fontAsset : GUI.skin.font,
            fontSize = fontSize,
            fontStyle = fontStyle,
            alignment = alignment,
            wordWrap = wordWrap,
            richText = false
        };

        style.normal.textColor = inkColor;
        style.hover.textColor = inkColor;
        style.active.textColor = inkColor;
        style.focused.textColor = inkColor;
        style.onNormal.textColor = inkColor;
        style.onHover.textColor = inkColor;
        style.onActive.textColor = inkColor;
        style.onFocused.textColor = inkColor;

        return style;
    }

    private bool DrawHoverImageButton(
        Rect rect,
        string label,
        Texture2D normalTex,
        Texture2D hoverTex,
        int fontSize,
        Color textColor,
        Color fallbackColor,
        bool isSelected = false,
        Color? selectedTint = null)
    {
        bool isHovered = rect.Contains(Event.current.mousePosition);
        Rect imageRect = rect;

        if (isHovered && buttonHoverScalePixels > 0f)
        {
            float s = buttonHoverScalePixels;
            imageRect = new Rect(rect.x - s, rect.y - s * 0.65f, rect.width + s * 2f, rect.height + s * 1.3f);
        }

        Color prevColor = GUI.color;
        Texture2D texToDraw = (isHovered && hoverTex != null) ? hoverTex : normalTex;

        Color activeTint = selectedTint ?? new Color(1.0f, 0.78f, 0.25f, 1f);
        Color baseTint = isSelected ? activeTint : new Color(0.86f, 0.84f, 0.80f, 1f);
        Color finalTint = isHovered ? (baseTint * buttonHoverTint) : baseTint;

        if (texToDraw != null)
        {
            GUI.color = finalTint;
            GUI.DrawTexture(imageRect, texToDraw, ScaleMode.StretchToFill);
        }
        else
        {
            GUI.color = isHovered ? (fallbackColor * buttonHoverTint) : fallbackColor;
            GUI.DrawTexture(imageRect, Texture2D.whiteTexture);
        }

        if (isSelected)
        {
            GUI.color = new Color(0.95f, 0.55f, 0.08f, 1f);
            GUI.DrawTexture(new Rect(rect.x + 4f, rect.yMax - 7f, rect.width - 8f, 4f), Texture2D.whiteTexture);
        }
        GUI.color = prevColor;

        Font chosenFont = titleFont != null ? titleFont : bodyFont;
        if (drawButtonTextShadow)
        {
            GUIStyle shadowStyle = CreateStaticLabelStyle(fontSize, chosenFont, new Color(0f, 0f, 0f, 0.85f), TextAnchor.MiddleCenter, FontStyle.Bold);
            GUI.Label(new Rect(rect.x + 1.5f, rect.y + 1.5f, rect.width, rect.height), label, shadowStyle);
        }

        GUIStyle labelStyle = CreateStaticLabelStyle(fontSize, chosenFont, textColor, TextAnchor.MiddleCenter, FontStyle.Bold);
        GUI.Label(rect, label, labelStyle);

        return GUI.Button(rect, GUIContent.none, GUIStyle.none);
    }

    private void DrawModeSelectionPanel()
    {
        Color prevColor = GUI.color;
        GUI.color = new Color(0f, 0f, 0f, 0.65f);
        GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
        GUI.color = prevColor;

        float panelW = Mathf.Clamp(Screen.width * panelWidthRatio, Mathf.Min(minPanelWidth, Screen.width - 40f), maxPanelWidth);
        float panelH = Mathf.Clamp(Screen.height * panelHeightRatio, Mathf.Min(minPanelHeight, Screen.height - 40f), maxPanelHeight);
        float panelX = (Screen.width - panelW) * 0.5f;
        float panelY = (Screen.height - panelH) * 0.5f;
        Rect panelRect = new Rect(panelX, panelY, panelW, panelH);

        if (panelBackgroundImage != null)
        {
            GUI.DrawTexture(panelRect, panelBackgroundImage, ScaleMode.StretchToFill);
        }
        else
        {
            GUI.color = new Color(0.95f, 0.90f, 0.80f, 1f);
            GUI.DrawTexture(panelRect, Texture2D.whiteTexture);
            GUI.color = prevColor;
        }

        float contentLeft = panelX + outerFrameMarginX;
        float contentW = panelW - outerFrameMarginX * 2f;

        GUIStyle titleStyle = CreateStaticLabelStyle(mainTitleFontSize, titleFont, panelInkColor, TextAnchor.MiddleCenter, FontStyle.Bold);
        Rect headerRect = new Rect(contentLeft, panelY + outerFrameMarginTop, contentW, 40f);
        GUI.Label(headerRect, "LARONG JOLEN — SELECT GAME MODE", titleStyle);

        float setupY = headerRect.yMax + 14f;
        GUIStyle setupLabelStyle = CreateStaticLabelStyle(bodyFontSize + 1, bodyFont, panelInkColor, TextAnchor.MiddleLeft, FontStyle.Bold);

        float btnW = 48f;
        float btnH = 38f;
        float btnStep = 54f;

        float cardGap = 24f;
        float cardW = (contentW - cardGap) * 0.5f;
        float card1X = contentLeft;
        float card2X = card1X + cardW + cardGap;

        // Left Setup Group: Players + Selected Indicator
        GUI.Label(new Rect(card1X + 8f, setupY, 132f, btnH), $"Players ({playerCount}):", setupLabelStyle);
        for (int count = 2; count <= 4; count++)
        {
            bool selected = (playerCount == count);
            Rect numRect = new Rect(card1X + 138f + (count - 2) * btnStep, setupY, btnW, btnH);
            Color fallback = selected ? new Color(0.16f, 0.56f, 0.85f, 1f) : new Color(0.32f, 0.27f, 0.23f, 0.9f);
            Texture2D tex = selected && setupButtonSelectedImage != null ? setupButtonSelectedImage : setupButtonImage;
            Texture2D hoverTex = setupButtonSelectedImage != null ? setupButtonSelectedImage : setupButtonImage;
            string btnText = selected ? $"[{count}]" : count.ToString();

            if (DrawHoverImageButton(numRect, btnText, tex, hoverTex, bodyFontSize, panelInkColor, fallback, selected, new Color(0.55f, 0.85f, 1.0f, 1f)))
            {
                playerCount = count;
                SpawnTayaPoolForActiveMode();
            }
        }

        // Right Setup Group: Taya Stake + Total Pot Indicator
        int totalPot = playerCount * tayaStakePerPlayer;
        GUI.Label(new Rect(card2X + 8f, setupY, 215f, btnH), $"Taya Stake ({tayaStakePerPlayer} · Pot {totalPot}):", setupLabelStyle);
        for (int stake = 2; stake <= 5; stake++)
        {
            bool selected = (tayaStakePerPlayer == stake);
            Rect stakeRect = new Rect(card2X + 220f + (stake - 2) * btnStep, setupY, btnW, btnH);
            Color fallback = selected ? new Color(0.85f, 0.58f, 0.12f, 1f) : new Color(0.32f, 0.27f, 0.23f, 0.9f);
            Texture2D tex = selected && setupButtonSelectedImage != null ? setupButtonSelectedImage : setupButtonImage;
            Texture2D hoverTex = setupButtonSelectedImage != null ? setupButtonSelectedImage : setupButtonImage;
            string btnText = selected ? $"[{stake}]" : stake.ToString();

            if (DrawHoverImageButton(stakeRect, btnText, tex, hoverTex, bodyFontSize, panelInkColor, fallback, selected, new Color(1.0f, 0.78f, 0.25f, 1f)))
            {
                tayaStakePerPlayer = stake;
                SpawnTayaPoolForActiveMode();
            }
        }

        float cardY = setupY + btnH + 16f;
        float cardH = (panelY + panelH - outerFrameMarginBottom) - cardY;

        GUIStyle cardTitleStyle = CreateStaticLabelStyle(cardTitleFontSize, titleFont, panelInkColor, TextAnchor.MiddleCenter, FontStyle.Bold);
        GUIStyle cardSubStyle = CreateStaticLabelStyle(subtitleFontSize, bodyFont, subtitleInkColor, TextAnchor.MiddleCenter, FontStyle.Italic);
        GUIStyle rulesBodyStyle = CreateStaticLabelStyle(bodyFontSize, bodyFont, panelInkColor, TextAnchor.UpperLeft, FontStyle.Normal, true);

        float cardInnerPadX = 28f;
        float playBtnH = 56f;
        float playBtnBottomMargin = 22f;

        Rect card1Rect = new Rect(card1X, cardY, cardW, cardH);
        if (modeCardBackgroundImage != null)
        {
            GUI.DrawTexture(card1Rect, modeCardBackgroundImage, ScaleMode.StretchToFill);
        }
        else
        {
            GUI.color = new Color(0.90f, 0.84f, 0.72f, 1f);
            GUI.DrawTexture(card1Rect, Texture2D.whiteTexture);
            GUI.color = prevColor;
        }

        GUI.Label(new Rect(card1X + 16f, cardY + 26f, cardW - 32f, 32f), "MODE 1: BILOG / TATSING", cardTitleStyle);
        GUI.Label(new Rect(card1X + 16f, cardY + 58f, cardW - 32f, 24f), "Circle Knockout", cardSubStyle);

        string mode1Rules =
            "• Toss Pamato closest to Mano line for turn order.\n\n" +
            "• Shoot from outside the circle to knock Taya marbles out.\n\n" +
            "• Capture & Streak: Knockouts earn an extra turn.\n\n" +
            "• Kulong Penalty: Stopping inside the circle ends your turn.";
        float rulesTopY = cardY + 94f;
        float rulesH = cardH - 94f - playBtnH - playBtnBottomMargin - 12f;
        GUI.Label(new Rect(card1X + cardInnerPadX, rulesTopY, cardW - cardInnerPadX * 2f, rulesH), mode1Rules, rulesBodyStyle);

        Rect play1Rect = new Rect(card1X + cardInnerPadX, cardY + cardH - playBtnH - playBtnBottomMargin, cardW - cardInnerPadX * 2f, playBtnH);
        if (DrawHoverImageButton(play1Rect, "PLAY MODE 1: BILOG",
            mode1ButtonImage, mode1ButtonHoverImage, buttonFontSize, buttonTextColor, new Color(0.18f, 0.65f, 0.32f, 1f)))
        {
            SelectAndStartMode(JolenCourtGenerator.GameMode.Mode1_BilogTatsing);
        }

        Rect card2Rect = new Rect(card2X, cardY, cardW, cardH);
        if (modeCardBackgroundImage != null)
        {
            GUI.DrawTexture(card2Rect, modeCardBackgroundImage, ScaleMode.StretchToFill);
        }
        else
        {
            GUI.color = new Color(0.90f, 0.84f, 0.72f, 1f);
            GUI.DrawTexture(card2Rect, Texture2D.whiteTexture);
            GUI.color = prevColor;
        }

        GUI.Label(new Rect(card2X + 16f, cardY + 26f, cardW - 32f, 32f), "MODE 2: TATLONG BUTAS", cardTitleStyle);
        GUI.Label(new Rect(card2X + 16f, cardY + 58f, cardW - 32f, 24f), "Three-Hole Course", cardSubStyle);

        string mode2Rules =
            "• Flick (Pitik) sequentially into Hole 1 -> Hole 2 -> Hole 3.\n\n" +
            "• Sinking your target hole grants a Bonus Turn.\n\n" +
            "• Killer State: Completing all holes unlocks attack mode.\n\n" +
            "• Strike opponents' Pamato to eliminate & win.";
        GUI.Label(new Rect(card2X + cardInnerPadX, rulesTopY, cardW - cardInnerPadX * 2f, rulesH), mode2Rules, rulesBodyStyle);

        Rect play2Rect = new Rect(card2X + cardInnerPadX, cardY + cardH - playBtnH - playBtnBottomMargin, cardW - cardInnerPadX * 2f, playBtnH);
        if (DrawHoverImageButton(play2Rect, "PLAY MODE 2: TATLONG BUTAS",
            mode2ButtonImage, mode2ButtonHoverImage, buttonFontSize, buttonTextColor, new Color(0.80f, 0.18f, 0.18f, 1f)))
        {
            SelectAndStartMode(JolenCourtGenerator.GameMode.Mode2_TatlongButas);
        }
    }
}