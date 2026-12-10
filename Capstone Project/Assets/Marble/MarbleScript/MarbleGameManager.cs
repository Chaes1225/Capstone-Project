using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public class MarbleGameManager : MonoBehaviour
{
    public enum GamePhase { Pamano, MainGame, RoundOver }
    public enum TurnState { ReadyToAim, Aiming, MarblesMoving }

    [Header("Scene References")]
    public JolenCourtGenerator court;
    public GameObject jolenPrefab;
    public Camera mainCamera;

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
    [Tooltip("False: Hole 1 -> 2 -> 3 -> Killer. True: Hole 1 -> 2 -> 3 -> Back to Hole 1 -> Killer")]
    public bool returnToHole1Variant = false;

    [Header("Aim Visibility & Mouse Pull (Angry Birds Slingshot)")]
    public bool showAimPreviewBeforeSpace = false;
    public bool enableMousePullSlingshot = true;
    public float maxMouseDragPixels = 220f;
    public float mouseSlingshotYawRange = 55f;
    public bool invertSlingshotHorizontal = true;
    public bool showSlingshotPullLine = true;

    [Header("Keyboard Aiming & Manual Force Controls")]
    public float aimTurnSpeed = 75f;
    public float angleAdjustSpeed = 40f;
    public float manualForceAdjustSpeed = 0.65f;
    public float scrollWheelSensitivity = 0.08f;
    public float fineAimMultiplier = 0.35f;

    [Header("Mano / Tudla Toss (Angry Birds Arc)")]
    public float pamanoMinSpeed = 3.2f;
    public float pamanoMaxSpeed = 9.5f;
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
    public float mainGameMinForce = 1.0f;
    public float mainGameMaxForce = 7.2f;
    public float maxGroundAimLength = 2.6f;

    [Header("Rules & Camera")]
    public bool resetToStartLineAfterPamano = true;
    public Vector3 pamanoCameraOffset = new Vector3(0.45f, 1.85f, -2.35f);
    public Vector3 mainGameCameraOffset = new Vector3(0f, 1.45f, -1.85f);
    public float cameraSmoothSpeed = 6f;

    private List<JolenPlayerMarble> players = new List<JolenPlayerMarble>();
    private readonly List<JolenPlayerMarble> tayaMarbles = new List<JolenPlayerMarble>();
    private int currentTurnIndex = 0;
    private GamePhase currentPhase = GamePhase.Pamano;
    private TurnState turnState = TurnState.ReadyToAim;

    private float aimYaw = 0f;
    private float throwAngle = 32f;
    private float normalizedPower = 0.5f;
    private float currentPowerValue = 0f;

    // Input state for Hold-Space & Mouse-Pull
    private bool isSpaceHeld = false;
    private bool isMousePulling = false;
    private bool isTudlaThrowMode = false;
    private Vector3 dragStartMousePos;
    private float dragStartYaw = 0f;

    // Angry Birds dotted arc pool + landing ring
    private readonly List<Transform> trajectoryDots = new List<Transform>();
    private readonly List<Material> trajectoryDotMaterials = new List<Material>();
    private Transform landingRing;
    private Material landingRingMaterial;

    // Ground & Slingshot Pull visuals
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

        if (mainCamera == null) mainCamera = Camera.main;

        SetupAngryBirdsTrajectory();
        SetupGroundAimVisuals();
        SpawnPlayersAtStartLine();
        SpawnTayaPoolForActiveMode();

        isInitialized = true;
        BeginTurn(0);
    }

    private int[] GetTatlongHoleSequence()
    {
        return returnToHole1Variant
            ? new int[] { 0, 1, 2, 0 }
            : new int[] { 0, 1, 2 };
    }

    private int GetCurrentTargetHoleIndex(JolenPlayerMarble player)
    {
        int[] seq = GetTatlongHoleSequence();
        int idx = Mathf.Clamp(player.sequenceStepIndex, 0, seq.Length - 1);
        return seq[idx];
    }

    private string GetSequenceStepLabel(JolenPlayerMarble player)
    {
        if (player.isKiller) return "KILLER STATE (Hunt Opponents!)";
        int[] seq = GetTatlongHoleSequence();
        int step = Mathf.Min(player.sequenceStepIndex + 1, seq.Length);
        int holeNumber = seq[Mathf.Clamp(player.sequenceStepIndex, 0, seq.Length - 1)] + 1;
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

    private void SpawnPlayersAtStartLine()
    {
        float spacing = 0.45f;
        float startX = -((playerCount - 1) * spacing) * 0.5f;
        float localZ = court.startLineZ - 0.15f;
        float localY = 0.08f;

        for (int i = 0; i < playerCount; i++)
        {
            Vector3 localSpawn = new Vector3(startX + i * spacing, localY, localZ);
            Vector3 worldSpawn = court.transform.TransformPoint(localSpawn);

            GameObject obj = Instantiate(jolenPrefab, worldSpawn, Quaternion.identity);
            obj.name = $"Player_{i + 1}_Pamato";
            obj.transform.localScale *= pamatoScaleMultiplier;

            JolenPlayerMarble marble = obj.GetComponent<JolenPlayerMarble>();
            if (marble == null) marble = obj.AddComponent<JolenPlayerMarble>();

            marble.ConfigureAsTaya(false);
            marble.playerIndex = i;
            marble.playerName = $"Player {i + 1}";
            marble.capturedTayaCount = 0;
            marble.wasKulong = false;
            marble.sequenceStepIndex = 0;
            marble.isEliminated = false;
            marble.tayaStakesWon = 0;
            marble.SetKillerState(false);

            if (tintMarbleMaterials && i < playerColors.Length)
            {
                Renderer rend = obj.GetComponentInChildren<Renderer>();
                if (rend != null && rend.material != null)
                {
                    SetMaterialColor(rend.material, playerColors[i]);
                }
            }

            players.Add(marble);
        }
    }

    private void SpawnTayaPoolForActiveMode()
    {
        foreach (var t in tayaMarbles)
        {
            if (t != null) Destroy(t.gameObject);
        }
        tayaMarbles.Clear();

        int totalTaya = playerCount * tayaStakePerPlayer;

        if (court.gameMode == JolenCourtGenerator.GameMode.Mode1_BilogTatsing)
        {
            // Place Taya marbles inside the Bilog circle in concentric rings
            for (int i = 0; i < totalTaya; i++)
            {
                Vector3 localPos = GetSpiralSpotInsideBilog(i, totalTaya);
                SpawnSingleTayaMarble(localPos, i, false);
            }
        }
        else
        {
            // Mode 2 (Tatlong Butas): place wagered Taya marbles in a prize pool cluster beside the court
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
        tayaObj.name = $"Taya_Marble_{tayaMarbles.Count + 1}";
        tayaObj.transform.localScale *= 0.85f; // Regular-sized Taya marble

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
        Vector3 holeWorldPos = court.GetTatlongHoleWorldPosition(holeIndex);
        Vector2 marbleXZ = new Vector2(marble.transform.position.x, marble.transform.position.z);
        Vector2 holeXZ = new Vector2(holeWorldPos.x, holeWorldPos.z);
        return Vector2.Distance(marbleXZ, holeXZ) <= court.tatlongHoleRadius * 0.88f;
    }

    private JolenPlayerMarble GetNearestSurvivingOpponent(JolenPlayerMarble active)
    {
        JolenPlayerMarble nearest = null;
        float bestDist = float.MaxValue;

        foreach (var p in players)
        {
            if (p == active || p.isEliminated) continue;
            float d = Vector3.Distance(active.transform.position, p.transform.position);
            if (d < bestDist)
            {
                bestDist = d;
                nearest = p;
            }
        }
        return nearest;
    }

    private int GetNextSurvivingPlayerIndex(int fromIndex)
    {
        for (int step = 1; step <= players.Count; step++)
        {
            int candidate = (fromIndex + step) % players.Count;
            if (!players[candidate].isEliminated) return candidate;
        }
        return fromIndex;
    }

    private int CountSurvivingPlayers()
    {
        int count = 0;
        foreach (var p in players)
        {
            if (!p.isEliminated) count++;
        }
        return count;
    }

    private void ClaimStakeFromTatlongPool(JolenPlayerMarble winner, int count)
    {
        winner.tayaStakesWon += count;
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
        HideAllAimVisuals();

        JolenPlayerMarble active = players[currentTurnIndex];
        active.Rb.isKinematic = false;

        if (court.gameMode == JolenCourtGenerator.GameMode.Mode1_BilogTatsing)
        {
            court.SetBilogHighlight(false);

            // If player committed Kulong on their previous turn (or must shoot from Start Line), place outside ring
            if (currentPhase == GamePhase.MainGame &&
                (active.wasKulong || alwaysShootFromStartLineInBilog || IsInsideBilogCircle(active.transform.position)))
            {
                active.wasKulong = false;
                Vector3 resetSpot = court.transform.TransformPoint(new Vector3(0f, 0.08f, court.startLineZ - 0.15f));
                active.TeleportTo(resetSpot);
            }
        }
        else if (court.gameMode == JolenCourtGenerator.GameMode.Mode2_TatlongButas)
        {
            court.HighlightTargetHole(GetCurrentTargetHoleIndex(active), active.isKiller);
        }

        // Determine default aim target
        Vector3 activeLocal = court.transform.InverseTransformPoint(active.transform.position);
        Vector3 targetPoint;

        if (currentPhase == GamePhase.Pamano)
        {
            targetPoint = court.transform.TransformPoint(new Vector3(activeLocal.x, activeLocal.y, court.pamanoLineZ));
        }
        else if (court.gameMode == JolenCourtGenerator.GameMode.Mode1_BilogTatsing)
        {
            targetPoint = GetNearestActiveTayaOrCircleCenter();
        }
        else
        {
            if (active.isKiller)
            {
                JolenPlayerMarble prey = GetNearestSurvivingOpponent(active);
                targetPoint = prey != null ? prey.transform.position : court.GetTatlongHoleWorldPosition(1);
            }
            else
            {
                targetPoint = court.GetTatlongHoleWorldPosition(GetCurrentTargetHoleIndex(active));
            }
        }

        Vector3 toTarget = targetPoint - active.transform.position;
        toTarget.y = 0f;
        aimYaw = toTarget.sqrMagnitude > 0.001f ? Quaternion.LookRotation(toTarget).eulerAngles.y : 0f;
        throwAngle = Mathf.Clamp(defaultThrowAngle, minThrowAngle, maxThrowAngle);

        normalizedPower = 0.5f;
        UpdatePowerValueFromNormalized();

        if (showAimPreviewBeforeSpace)
        {
            RefreshCurrentPhaseVisuals(active);
        }

        UpdateTurnBanner(active);
    }

    private void UpdateTurnBanner(JolenPlayerMarble active)
    {
        if (currentPhase == GamePhase.Pamano)
        {
            statusBanner = $"MANO LAG - {active.playerName} | Hold SPACE or Drag Mouse Back to Toss Closest to Line";
        }
        else if (court.gameMode == JolenCourtGenerator.GameMode.Mode1_BilogTatsing)
        {
            string shotType = isTudlaThrowMode ? "TUDLA THROW" : "PITIK FLICK";
            string toggleHint = allowTudlaThrowInBilog ? " | T: Toggle Pitik/Tudla" : "";
            statusBanner = $"BILOG / TATSING ({shotType}) - {active.playerName} [Captured: {active.capturedTayaCount}] | Remaining: {CountActiveTayaInBilog()}{toggleHint}";
        }
        else
        {
            string goal = GetSequenceStepLabel(active);
            statusBanner = $"TATLONG BUTAS - {active.playerName} [{goal}] | Pitik: Hold SPACE or Drag Back";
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
        if (guiY <= 185f && Input.mousePosition.x <= 600f) return true;
        return false;
    }

    private void Update()
    {
        if (!isInitialized || currentPhase == GamePhase.RoundOver || players.Count == 0) return;

        JolenPlayerMarble active = players[currentTurnIndex];

        if (turnState == TurnState.ReadyToAim &&
            currentPhase == GamePhase.MainGame &&
            court.gameMode == JolenCourtGenerator.GameMode.Mode1_BilogTatsing &&
            allowTudlaThrowInBilog &&
            Input.GetKeyDown(KeyCode.T))
        {
            isTudlaThrowMode = !isTudlaThrowMode;
            UpdatePowerValueFromNormalized();
            if (showAimPreviewBeforeSpace) RefreshCurrentPhaseVisuals(active);
            UpdateTurnBanner(active);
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
            float pullBackPixels = Mathf.Max(0f, dragDelta.y);
            normalizedPower = Mathf.Clamp01(pullBackPixels / Mathf.Max(20f, maxMouseDragPixels));

            float horizontalNorm = Mathf.Clamp(dragDelta.x / Mathf.Max(20f, maxMouseDragPixels), -1f, 1f);
            float sign = invertSlingshotHorizontal ? 1f : -1f;
            aimYaw = dragStartYaw + horizontalNorm * mouseSlingshotYawRange * sign;
        }

        HandleKeyboardForceAndAim();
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

        if (Input.GetKey(KeyCode.E)) forceDelta += manualForceAdjustSpeed * precision * Time.deltaTime;
        if (Input.GetKey(KeyCode.Q)) forceDelta -= manualForceAdjustSpeed * precision * Time.deltaTime;

        float scroll = Input.mouseScrollDelta.y;
        if (Mathf.Abs(scroll) > 0.001f)
        {
            forceDelta += scroll * scrollWheelSensitivity * precision;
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

        foreach (var p in players)
        {
            p.ClearShotContacts();
        }

        active.Rb.isKinematic = false;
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

            foreach (var p in players)
            {
                if (!p.isEliminated && p.transform.position.y < court.transform.position.y - 2f)
                {
                    Vector3 safeWorldPos = court.transform.TransformPoint(new Vector3(0f, 0.08f, court.startLineZ - 0.15f));
                    p.TeleportTo(safeWorldPos);
                }
            }
            yield return null;
        }

        foreach (var p in players)
        {
            if (!p.isEliminated && !p.IsStopped()) p.ForceStop();
        }
        foreach (var t in tayaMarbles)
        {
            if (t != null && !t.isCaptured && !t.IsStopped()) t.ForceStop();
        }

        EvaluateEndOfTurn();
    }

    private bool AllMarblesStopped()
    {
        foreach (var p in players)
        {
            if (!p.isEliminated && !p.IsStopped()) return false;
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
            if (currentTurnIndex + 1 < players.Count)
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
        JolenPlayerMarble active = players[currentTurnIndex];

        // 1. Capture any Taya marble knocked completely outside the Bilog circle
        int knockedOutThisShot = 0;
        foreach (var t in tayaMarbles)
        {
            if (t != null && !t.isCaptured && t.gameObject.activeSelf)
            {
                if (!IsInsideBilogCircle(t.transform.position))
                {
                    t.isCaptured = true;
                    t.gameObject.SetActive(false);
                    active.capturedTayaCount++;
                    knockedOutThisShot++;
                }
            }
        }

        // 2. Check Penalty (Kulong): Did the shooter's Pamato stop INSIDE the circle?
        bool isKulong = IsInsideBilogCircle(active.transform.position);
        string kulongNote = "";

        if (isKulong)
        {
            active.wasKulong = true;
            court.SetBilogHighlight(true);

            if (strictKulongPenalty)
            {
                // Add a penalty Taya marble back into the circle
                Vector3 penaltyLocal = GetSpiralSpotInsideBilog(CountActiveTayaInBilog(), tayaMarbles.Count + 1);
                if (active.capturedTayaCount > 0)
                {
                    active.capturedTayaCount--;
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

        // 3. Win Condition: Play continues until the circle is completely empty
        if (CountActiveTayaInBilog() == 0)
        {
            currentPhase = GamePhase.RoundOver;
            int topScore = players.Max(p => p.capturedTayaCount);
            List<JolenPlayerMarble> leaders = players.Where(p => p.capturedTayaCount == topScore).ToList();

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

        // 4. Kulong ends turn immediately (even if marbles were knocked out)
        if (isKulong)
        {
            int nextAfterKulong = (currentTurnIndex + 1) % players.Count;
            BeginTurn(nextAfterKulong);
            statusBanner = $"KULONG! {active.playerName}'s pamato stopped inside the circle—turn over!{kulongNote}";
            return;
        }

        // 5. Capture & Streak: Knocking at least 1 marble out earns a Bonus Turn!
        if (knockedOutThisShot > 0)
        {
            BeginTurn(currentTurnIndex);
            statusBanner = $"STREAK! {active.playerName} knocked out {knockedOutThisShot} Taya (Total: {active.capturedTayaCount}) — BONUS TURN!";
            return;
        }

        // 6. Missed -> Pass turn to next player
        int nextIndex = (currentTurnIndex + 1) % players.Count;
        BeginTurn(nextIndex);
    }

    private void EvaluateTatlongButasTurn()
    {
        JolenPlayerMarble active = players[currentTurnIndex];

        if (active.isKiller)
        {
            int eliminatedThisShot = 0;
            string eliminatedNames = "";

            foreach (var target in active.hitMarblesThisShot)
            {
                if (target != active && !target.isEliminated)
                {
                    target.isEliminated = true;
                    target.gameObject.SetActive(false);
                    ClaimStakeFromTatlongPool(active, tayaStakePerPlayer);

                    eliminatedThisShot++;
                    eliminatedNames += (eliminatedNames.Length > 0 ? ", " : "") + target.playerName;
                }
            }

            if (CountSurvivingPlayers() <= 1)
            {
                currentPhase = GamePhase.RoundOver;
                ClaimStakeFromTatlongPool(active, tayaMarbles.Count);
                statusBanner = $"{active.playerName} ELIMINATED {eliminatedNames} AND WINS THE MATCH ({active.tayaStakesWon} TAYA)!";
                return;
            }

            if (eliminatedThisShot > 0)
            {
                BeginTurn(currentTurnIndex);
                statusBanner = $"KILLER HIT! {active.playerName} eliminated {eliminatedNames} (+Taya) and gets a BONUS TURN!";
                return;
            }

            int nextAfterKillerMiss = GetNextSurvivingPlayerIndex(currentTurnIndex);
            BeginTurn(nextAfterKillerMiss);
            return;
        }

        int targetHoleIdx = GetCurrentTargetHoleIndex(active);
        if (IsMarbleInTatlongHole(active, targetHoleIdx))
        {
            active.sequenceStepIndex++;
            int[] seq = GetTatlongHoleSequence();

            if (active.sequenceStepIndex >= seq.Length)
            {
                active.SetKillerState(true);
                BeginTurn(currentTurnIndex);
                statusBanner = $"{active.playerName} COMPLETED ALL HOLES! KILLER STATE ACTIVATED + BONUS TURN!";
            }
            else
            {
                int nextHoleNum = seq[active.sequenceStepIndex] + 1;
                BeginTurn(currentTurnIndex);
                statusBanner = $"{active.playerName} SANK HOLE {targetHoleIdx + 1}! BONUS TURN -> Aim for HOLE {nextHoleNum}!";
            }
            return;
        }

        int nextIndex = GetNextSurvivingPlayerIndex(currentTurnIndex);
        BeginTurn(nextIndex);
    }

    private void ResolvePamanoOrder()
    {
        foreach (var p in players)
        {
            float localZ = court.transform.InverseTransformPoint(p.transform.position).z;
            p.lastPamanoDistance = Mathf.Abs(localZ - court.pamanoLineZ);
        }

        players = players.OrderBy(p => p.lastPamanoDistance).ToList();

        if (resetToStartLineAfterPamano)
        {
            ResetMarblesToStartLine();
        }

        currentPhase = GamePhase.MainGame;
        BeginTurn(0);
        statusBanner = $"MANO WINNER: {players[0].playerName} ({players[0].lastPamanoDistance:F2}m from line) goes first!";
    }

    private void ResetMarblesToStartLine()
    {
        float spacing = 0.45f;
        float startX = -((players.Count - 1) * spacing) * 0.5f;
        float localZ = court.startLineZ - 0.15f;
        float localY = 0.08f;

        for (int i = 0; i < players.Count; i++)
        {
            players[i].gameObject.SetActive(true);
            players[i].isEliminated = false;
            players[i].wasKulong = false;
            players[i].sequenceStepIndex = 0;
            players[i].SetKillerState(false);

            Vector3 worldPos = court.transform.TransformPoint(new Vector3(startX + i * spacing, localY, localZ));
            players[i].TeleportTo(worldPos);
        }
    }

    public void RestartRound()
    {
        StopAllCoroutines();
        isSpaceHeld = false;
        isMousePulling = false;
        isTudlaThrowMode = false;

        players = players.OrderBy(p => p.playerIndex).ToList();
        foreach (var p in players)
        {
            p.capturedTayaCount = 0;
            p.tayaStakesWon = 0;
        }

        ResetMarblesToStartLine();
        SpawnTayaPoolForActiveMode();
        currentPhase = GamePhase.Pamano;
        BeginTurn(0);
    }

    private void LateUpdate()
    {
        if (!isInitialized || players.Count == 0 || mainCamera == null) return;

        JolenPlayerMarble active = players[currentTurnIndex];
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

    private void OnGUI()
    {
        if (!isInitialized) return;

        GUIStyle boxStyle = new GUIStyle(GUI.skin.box) { fontSize = 16, alignment = TextAnchor.MiddleCenter };
        GUI.Box(new Rect(20, 20, Screen.width - 40, 42), statusBanner, boxStyle);

        // Top-Right Scoreboard for the active mode
        float panelW = 290f;
        float panelX = Screen.width - panelW - 20f;
        float panelY = 72f;

        if (court.gameMode == JolenCourtGenerator.GameMode.Mode1_BilogTatsing)
        {
            GUI.Box(new Rect(panelX, panelY, panelW, 26f + players.Count * 24f), $"BILOG / TATSING (Pot: {CountActiveTayaInBilog()})");
            for (int i = 0; i < players.Count; i++)
            {
                JolenPlayerMarble p = players[i];
                string marker = (i == currentTurnIndex && currentPhase != GamePhase.RoundOver) ? "> " : "   ";
                string kulongTag = p.wasKulong ? " [KULONG]" : "";
                GUI.Label(new Rect(panelX + 10f, panelY + 24f + i * 24f, panelW - 20f, 22f),
                    $"{marker}{p.playerName}: {p.capturedTayaCount} Captured{kulongTag}");
            }
        }
        else
        {
            GUI.Box(new Rect(panelX, panelY, panelW, 26f + players.Count * 24f), "TATLONG BUTAS STANDINGS");
            for (int i = 0; i < players.Count; i++)
            {
                JolenPlayerMarble p = players[i];
                string state = p.isEliminated
                    ? "ELIMINATED"
                    : (p.isKiller ? $"KILLER | Taya: {p.tayaStakesWon}" : $"Target: Hole {GetCurrentTargetHoleIndex(p) + 1} | Taya: {p.tayaStakesWon}");

                string marker = (i == currentTurnIndex && currentPhase != GamePhase.RoundOver) ? "> " : "   ";
                GUI.Label(new Rect(panelX + 10f, panelY + 24f + i * 24f, panelW - 20f, 22f),
                    $"{marker}{p.playerName}: {state}");
            }
        }

        if (turnState == TurnState.ReadyToAim || turnState == TurnState.Aiming)
        {
            float barX = 20f;
            float barY = 72f;
            float barW = 290f;
            float barH = 26f;

            GUI.Box(new Rect(barX, barY, barW, barH), "");

            Color prevColor = GUI.color;
            GUI.color = normalizedPower < 0.5f
                ? Color.Lerp(Color.green, Color.yellow, normalizedPower * 2f)
                : Color.Lerp(Color.yellow, Color.red, (normalizedPower - 0.5f) * 2f);
            GUI.DrawTexture(new Rect(barX + 2f, barY + 2f, (barW - 4f) * normalizedPower, barH - 4f), Texture2D.whiteTexture);
            GUI.color = prevColor;

            string modePrefix = turnState == TurnState.Aiming ? "AIMING" : "FORCE";
            string stateLabel = $"{modePrefix}: {(normalizedPower * 100f):F0}% ({currentPowerValue:F1})";

            GUIStyle labelStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontStyle = FontStyle.Bold
            };
            GUI.Label(new Rect(barX, barY, barW, barH), stateLabel, labelStyle);

            normalizedPower = GUI.HorizontalSlider(new Rect(barX, barY + 30f, barW, 18f), normalizedPower, 0f, 1f);
            UpdatePowerValueFromNormalized();

            string controlsHint;
            if (currentPhase == GamePhase.Pamano || isTudlaThrowMode)
                controlsHint = $"Hold SPACE or Drag Mouse Back to Aim | Angle: {throwAngle:F0}° (W/S) | Right-Click: Cancel";
            else
                controlsHint = "Pitik: Hold SPACE or Drag Back | Force: Q/E or Scroll | Right-Click: Cancel";

            GUI.Box(new Rect(barX, barY + 52f, 575f, 26f), controlsHint);

            if (turnState == TurnState.ReadyToAim &&
                currentPhase == GamePhase.MainGame &&
                court.gameMode == JolenCourtGenerator.GameMode.Mode1_BilogTatsing &&
                allowTudlaThrowInBilog)
            {
                string toggleText = isTudlaThrowMode ? "Switch to Pitik Flick (T)" : "Switch to Tudla Throw (T)";
                if (GUI.Button(new Rect(barX, barY + 84f, 210f, 30f), toggleText))
                {
                    isTudlaThrowMode = !isTudlaThrowMode;
                    UpdatePowerValueFromNormalized();
                    if (showAimPreviewBeforeSpace) RefreshCurrentPhaseVisuals(players[currentTurnIndex]);
                    UpdateTurnBanner(players[currentTurnIndex]);
                }
            }
        }
        else if (currentPhase == GamePhase.RoundOver)
        {
            if (GUI.Button(new Rect(Screen.width * 0.5f - 90f, 75, 180, 36), "Play Again"))
            {
                RestartRound();
            }
        }
    }
}