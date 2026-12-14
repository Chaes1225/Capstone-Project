using UnityEngine;
using UnityEngine.SceneManagement;
using System.Collections;
#if UNITY_EDITOR
using UnityEditor;
#endif

public enum RangeFailMode
{
    HitDoesNotCount, // the target is destroyed but does not count; a fresh target and ammo appear
    FailLevel        // the level is failed immediately
}

/// <summary>
/// One kind of target with its OWN spawn points. Add one entry per target type
/// (e.g. one for the pendulum, one for the sliding rail, one for the static target).
/// The spawn points are normal empty GameObjects: drag them from the Hierarchy into 'Spawn Points'
/// and move them anywhere in the scene. Put each one under the Zone object it belongs to,
/// so it is only used while that zone is active.
/// </summary>
[System.Serializable]
public class TargetSpawnRule
{
    [Tooltip("Just a name so you can recognize this entry (e.g. 'Zone 2 - Pendulum').")]
    public string label = "Target Type";

    [Tooltip("The target prefab spawned at these points.")]
    public GameObject targetPrefab;

    [Tooltip("Where this target type can appear. Drag empty GameObjects here and move them freely in the Scene view.\n" +
             "The spawn point's Y rotation decides the direction of a rail track or the swing plane of a pendulum.")]
    public Transform[] spawnPoints;

    [Tooltip("How often this type is picked compared to the others. 2 = twice as often as 1. 0 = never.")]
    [Min(0)] public int weight = 1;

    [Tooltip("-1 = any zone. 0 = only in Zone 1, 1 = only in Zone 2, 2 = only in Zone 3.")]
    public int onlyInZone = -1;
}

/// <summary>
/// Optional settings for ONE zone of a level (a "teaching station"). Put one entry per zone, in the same order as 'Zones'.
/// </summary>
[System.Serializable]
public class ZoneSetup
{
    [Tooltip("Just a name so you can recognize this entry (e.g. 'Station B - same pull').")]
    public string label = "Station";

    [Tooltip("0 = the player controls the pull as usual. 70 = the pull is locked at 70% of the bar, so every rock gets the same energy.")]
    [Range(0f, 100f)] public float lockedPullPercent = 0f;

    [Tooltip("The rock pickups that appear in this zone, one pickup per entry (the same prefab can be listed twice). Empty = random rocks as usual.")]
    public GameObject[] rockPrefabs;

    [Tooltip("ON: the player's rocks are emptied when this zone starts, so only this zone's rocks are available.")]
    public bool clearRocksOnEnter = true;

    [Header("Lesson (optional)")]
    [Tooltip("A chalkboard question shown before the station starts. Leave empty for no question.")]
    [TextArea(1, 3)] public string predictQuestion = "";
    [Tooltip("Up to 3 answers the player can pick.")]
    public string[] predictChoices;
    [Tooltip("Which answer is right: 0 = the first, 1 = the second, 2 = the third.")]
    public int correctChoice = 0;
    [Tooltip("One sentence that names the idea. It appears on a card after the player has fired a few rocks.")]
    [TextArea(1, 3)] public string explainLine = "";
    [Tooltip("How many rocks must be fired before the explain card appears.")]
    public int explainAfterShots = 2;
}

[System.Serializable]
public class LevelData
{
    public string levelName;
    public GameObject layoutParent;
    public int targetsNeededToWin;
    public bool isTimedLevel;
    public float timeLimitInSeconds;
    public Transform[] targetSpawnPoints;

    [Header("Ammo Spawning")]
    public Transform ammoSpawnAreaCenter;
    public float ammoSpawnRadius = 5f;
    public int amountOfAmmoToSpawn = 5;

    [Header("Multi-Zone Progression")]
    [Tooltip("Leave empty if the level is a single arena")]
    public GameObject[] zones;
    [HideInInspector] public int currentZoneIndex = 0;

    [Header("Level Target Prefabs")]
    [Tooltip("Target prefabs specific to this level (e.g., Static, Rail, Pendulum)")]
    public GameObject[] levelTargetPrefabs;

    [Header("Target Spawn Rules (optional)")]
    [Tooltip("When this list is NOT empty it replaces 'Target Spawn Points' + 'Level Target Prefabs' above. " +
             "Each entry is one target type with its own spawn points.")]
    public TargetSpawnRule[] spawnRules;

    [Header("Zone Tactical Briefings / Environmental Tips")]
    public ZoneAnnouncement[] zoneAnnouncements;

    [Header("Physics Report (optional)")]
    [Tooltip("Short sentences shown under 'Remember' on the Physics Report when the level is won.")]
    [TextArea(1, 3)] public string[] takeaways;
    [Tooltip("One short line about the next level, e.g. 'Level 2 - Power and Weight'. Shown as 'Next: ...' at the bottom of the Physics Report. Leave empty for none.")]
    public string nextLevelTeaser;

    [Header("Shooting Spot (optional)")]
    [Tooltip("The marked circle the player must stand in to shoot. Its size is the circle's scale (a circle 2.4 wide = 1.2 m radius). Leave empty for no restriction.")]
    public Transform shootingSpot;

    [Header("Teaching Stations (optional)")]
    [Tooltip("One entry per zone (same order as Zones): locked pull and the rocks offered in that zone. Leave empty for a normal level.")]
    public ZoneSetup[] zoneSetups;

    [Header("Range Mission (optional)")]
    [Tooltip("ON: a target only counts if the shot was fired from at least 'Minimum Shot Distance' away from it.")]
    public bool useRangeMission = false;
    [Tooltip("Minimum distance in meters between where the shot is fired and the target it hits.")]
    public float minimumShotDistance = 15f;
    [Tooltip("What happens when a target is hit from closer than the minimum distance.")]
    public RangeFailMode rangeFailMode = RangeFailMode.FailLevel;
    [Tooltip("ON: measure distance along the ground only and ignore height differences.")]
    public bool rangeIgnoreHeight = false;
    [Tooltip("Optional. Your own mission text for the HUD. Leave empty for the automatic text.")]
    public string missionText = "";
}

public class GameManagerTirador : MonoBehaviour
{
    public static GameManagerTirador Instance { get; private set; }

    [Header("Real-World Distance Scale")]
    [Tooltip("ON: the game measures the player model and uses its real height to turn game units into real meters. Every distance in the game (HUD, signs, messages, wind) then uses real meters.")]
    [SerializeField] private bool autoMeterScale = true;
    [Tooltip("How tall the player character really is, in meters (a Grade 9 student is about 1.6).")]
    [SerializeField] private float playerRealHeightMeters = 1.6f;
    [Tooltip("Used when Auto Meter Scale is OFF. Real meters in ONE game unit (1 = Unity units are already meters).")]
    [SerializeField] private float manualMetersPerUnit = 1f;
    [Tooltip("Read-only: the scale being used right now (real meters per game unit).")]
    [SerializeField] private float currentMetersPerUnit = 1f;
    private bool scaleMeasured;

    [Header("Core Entity References")]
    [SerializeField] private Camera mainCamera;
    [SerializeField] private GameObject playerObject;

    [Header("Level Configuration")]
    public LevelData[] levels;
    public int currentLevelIndex = 0;
    public int currentScore = 0;

    [Header("Combo & Points (separate from the target count)")]
    [Tooltip("Points for the first hit of a streak. Every consecutive hit multiplies by the streak number: hit 1 = x1, hit 2 = x2, ...")]
    [SerializeField] private int baseHitPoints = 10;

    private int combo;
    private int currentPoints;
    private bool hitSinceLastShot;

    /// <summary>Current streak length (0 = no streak). Read-only, for UI and the win report.</summary>
    public int Combo => combo;

    /// <summary>Points earned this level (separate from currentScore, which stays the pure target count).</summary>
    public int CurrentPoints => currentPoints;

    [Header("Finisher Slow-Mo (the winning hit)")]
    [Tooltip("Time scale while the last target hangs in the air (1 = slow-mo off, 0.25 = quarter speed).")]
    [SerializeField] private float finisherTimeScale = 0.25f;
    [Tooltip("Seconds of real time the slow motion lasts before the win screen appears (0 = slow-mo off).")]
    [SerializeField] private float finisherDuration = 0.7f;
    private float finisherTimeLeft;   // counts down with unscaled time; 0 = not running

    [Header("Combo / Points HUD (built at runtime - tune it here)")]
    [Tooltip("Where the points/combo group sits, in pixels from the CENTER of the screen (x = right, y = up).")]
    [SerializeField] private Vector2 comboHudPosition = new Vector2(0f, -150f);
    [Tooltip("Overall size of the group box.")]
    [SerializeField] private Vector2 comboHudSize = new Vector2(700f, 130f);
    [SerializeField] private float comboHudPointsFontSize = 34f;
    [SerializeField] private Vector2 comboHudPointsOffset = new Vector2(0f, 22f);
    [SerializeField] private Color comboHudPointsColor = new Color(1f, 0.85f, 0.25f, 1f);
    [SerializeField] private float comboHudComboFontSize = 46f;
    [SerializeField] private Vector2 comboHudComboOffset = new Vector2(0f, -34f);
    [SerializeField] private Color comboHudComboColor = new Color(1f, 0.55f, 0.15f, 1f);
    [Tooltip("Seconds after the last hit before the text fades away. 0 = never fade.")]
    [SerializeField] private float comboHudHideAfterSeconds = 3f;
    [Tooltip("How long the fade-out itself takes, in seconds. 0 = vanish instantly.")]
    [SerializeField] private float comboHudFadeSeconds = 0.4f;

    [Header("Best Records (saved per level)")]
    [Tooltip("ON: winning a level saves the best time, best accuracy and high score for that level (PlayerPrefs). Only better results overwrite an old record.")]
    [SerializeField] private bool saveBestRecords = true;

    /// <summary>Seconds spent on the current level so far (runs for timed AND untimed levels).</summary>
    private float levelElapsedSeconds;
    /// <summary>Which records the last win set - Step 6 shows 'New best!' from these.</summary>
    private bool lastWinNewTime, lastWinNewAccuracy, lastWinNewScore;

    /// <summary>Time of the last win in seconds (read-only; for the win report / records display).</summary>
    public float LevelElapsedSeconds => levelElapsedSeconds;
    public bool LastWinNewTime => lastWinNewTime;
    public bool LastWinNewAccuracy => lastWinNewAccuracy;
    public bool LastWinNewScore => lastWinNewScore;

    [Header("Prefabs")]
    public GameObject targetPrefab;
    public GameObject[] ammoPrefabs;

    [Header("Ammo Restock (when the player runs out)")]
    [Tooltip("When the player has no rock and none is within reach (carried, flying, or on the ground nearby), a new wave of rocks appears near the player.")]
    [SerializeField] private bool restockWhenEmpty = true;
    [Tooltip("Seconds to wait after the last rock is used before the new wave appears.")]
    [SerializeField] private float restockDelay = 1.5f;
    [Tooltip("Place the new rocks outside what the camera sees, so the player never sees them appear.")]
    [SerializeField] private bool restockOutOfView = true;
    [Tooltip("How far outside the screen (0.15 = 15% of the screen) a rock must be to count as 'not seen'.")]
    [SerializeField, Range(0f, 0.5f)] private float restockViewMargin = 0.15f;

    [Header("Ammo Placement (rocks the player can reach)")]
    [Tooltip("Rocks never appear farther than this from the player (meters), so nobody has to run across the map for one.")]
    [SerializeField] private float ammoMaxDistanceFromPlayer = 10f;
    [Tooltip("Rocks never appear closer than this to the player (meters).")]
    [SerializeField] private float ammoMinDistanceFromPlayer = 3f;
    [Tooltip("A rock only lands on ground within this height of where the player stands (meters). This keeps rocks off planters, benches, walls and roofs.")]
    [SerializeField] private float ammoMaxStepHeight = 0.4f;
    [Tooltip("The steepest ground a rock can land on (degrees).")]
    [SerializeField, Range(0f, 60f)] private float ammoMaxSlope = 30f;
    [Tooltip("Rocks keep at least this much space between each other (meters).")]
    [SerializeField] private float ammoMinSpacing = 1.5f;
    [Tooltip("Free space needed around a rock (meters). A spot inside a wall or a box is rejected.")]
    [SerializeField] private float ammoClearRadius = 0.35f;
    [Tooltip("A rock farther than this from the player does not count as 'a rock to pick up'. If the player has none and no rock is this close, new rocks appear near the player.")]
    [SerializeField] private float restockReach = 12f;
    [Tooltip("When new rocks appear, remove the old rocks that are out of reach.")]
    [SerializeField] private bool removeFarRocksOnRestock = true;

    [Header("Out of Rocks Hint")]
    [Tooltip("Shows a message when the player has no rock in the ammo panel. The text and look are on the Ammo HUD Manager.")]
    [SerializeField] private bool showEmptyHint = true;
    [Tooltip("Seconds with no rock before the hint appears (so it does not flash while the last shot is still flying).")]
    [SerializeField] private float emptyHintDelay = 0.8f;
    private float emptyTimer = 0f;

    [Header("Ammo Drop (Pickup Spawn Height)")]
    [Tooltip("How far above the ground a pickup appears. Lower = it appears almost on the ground (no visible fall). The old value was 1.5.")]
    [SerializeField] private float ammoSpawnHeightOffset = 0.5f;
    [Tooltip("Layers that count as ground when placing pickups. Trigger volumes (like the wind zone) are ALWAYS ignored.")]
    [SerializeField] private LayerMask ammoGroundMask = ~0;

    [Header("Tutorial System")]
    public TutorialManagerTirador level1Tutorial;

    private float currentTimer;
    private Transform lastTargetSpawnPoint;
    private TargetSpawnRule lastSpawnRule;
    private bool isTimerRunning = false;
    private bool levelInPlay = false;
    private float restockTimer = 0f;
    private float restockCheckTimer = 0f;
    private int highestUnlockedLevel = 0;

    /// <summary>While true no target is spawned (the tutorial uses this to bring targets in only when it needs them).</summary>
    [HideInInspector] public bool holdTargetSpawns = false;

    private void Awake()
    {
        if (Instance == null) Instance = this;
        else
        {
            Destroy(gameObject);
            return;
        }
    }

    private void Start()
    {
        if (mainCamera == null) mainCamera = Camera.main;

        highestUnlockedLevel = PlayerPrefs.GetInt("TiradorUnlockedLevel", 0);
        Debug.Log("<color=green>SCENE LOADED: Fetched highest unlocked level: " + highestUnlockedLevel + "</color>");

        OpenLevelMenu();
    }

    private void Update()
    {
        CheckAmmoRestock();
        PushComboHudSettings();   // Inspector tweaks apply live, even while the HUD is on screen

        // 1. Pause Menu Input Handling
        if (UIManagerTirador.Instance != null && !UIManagerTirador.Instance.IsLevelSelectActive())
        {
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                // Esc is the strongest key: with Settings open it only closes Settings (back to the pause menu)
                if (SettingsPanelBinder.IsAnyOpen)
                    SettingsPanelBinder.CloseOpen();
                else if (PauseOptionsMenu.CloseOpenPage())
                { }   // the built-in settings page closed: back to the pause menu
                else if (UIManagerTirador.Instance.IsPauseMenuActive())
                    ResumeGame();
                else
                    PauseGame();
            }
        }

        // 2. Gameplay Timer Handling
        if (isTimerRunning && Time.timeScale > 0f)
        {
            currentTimer -= Time.deltaTime;

            if (UIManagerTirador.Instance != null)
            {
                UIManagerTirador.Instance.UpdateTimerDisplay(currentTimer, true);
            }

            if (currentTimer <= 0f)
            {
                currentTimer = 0f;
                if (UIManagerTirador.Instance != null)
                    UIManagerTirador.Instance.UpdateTimerDisplay(0f, true);

                LevelFailed();
            }
        }

        // 2b. Best-record clock: seconds spent on the level (timed AND untimed levels).
        //     Stops while paused (timeScale 0) and once the finisher starts (the win is already earned).
        if (levelInPlay && finisherTimeLeft <= 0f && Time.timeScale > 0f)
        {
            levelElapsedSeconds += Time.deltaTime;
        }

        // 3. Finisher slow-motion: the winning target hangs in the air, then the win screen appears.
        //    Counts real (unscaled) time and waits while the game is paused (timeScale 0).
        if (finisherTimeLeft > 0f && Time.timeScale > 0f)
        {
            finisherTimeLeft -= Time.unscaledDeltaTime;
            if (finisherTimeLeft <= 0f)
            {
                finisherTimeLeft = 0f;
                if (levelInPlay)   // not lost (or sent to a menu) while the slow motion was running
                {
                    Time.timeScale = 1f;
                    LevelComplete();
                }
            }
        }
    }

    // ==========================================
    // GAME FLOW & STATE CONTROL
    // ==========================================

    public void OpenLevelMenu()
    {
        if (LessonUI.Instance != null) LessonUI.Instance.ResetLesson();
        ResetPlayerAmmo();
        Time.timeScale = 0f;
        if (playerObject != null) playerObject.SetActive(false);

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        highestUnlockedLevel = PlayerPrefs.GetInt("TiradorUnlockedLevel", 0);
        holdTargetSpawns = false;
        levelInPlay = false;
        if (level1Tutorial != null) level1Tutorial.StopTutorial();   // leaving the tutorial gives the HUD back

        ClearRangeMission();

        if (UIManagerTirador.Instance != null)
        {
            UIManagerTirador.Instance.ShowLevelSelectionMenu(highestUnlockedLevel);
        }
    }

    public void PlayLevelButton(int levelIndex)
    {
        if (levels == null || levelIndex < 0 || levelIndex >= levels.Length)
        {
            Debug.LogError($"[GameManagerTirador] Invalid level index {levelIndex}.");
            return;
        }

        if (playerObject != null) playerObject.SetActive(true);

        currentLevelIndex = levelIndex;
        SnapshotPlayerStart();

        if (currentLevelIndex == 0 && level1Tutorial != null)
        {
            level1Tutorial.StartTutorialSequence();
        }
        else
        {
            holdTargetSpawns = false;
            if (level1Tutorial != null) level1Tutorial.StopTutorial();
        }

        if (UIManagerTirador.Instance != null)
        {
            UIManagerTirador.Instance.OnLevelStarted();
        }

        LoadLevel(currentLevelIndex);
    }

    private void LoadLevel(int index)
    {
        Time.timeScale = 1f;
        if (LessonUI.Instance != null) LessonUI.Instance.ResetLesson();
        ResetPlayerAmmo();
        lastTargetSpawnPoint = null;
        lastSpawnRule = null;
        if (levels == null || index < 0 || index >= levels.Length) return;

        // Manage layout parents
        foreach (LevelData lvl in levels)
        {
            if (lvl.layoutParent != null) lvl.layoutParent.SetActive(false);
        }

        LevelData currentLvl = levels[index];
        if (currentLvl.layoutParent != null) currentLvl.layoutParent.SetActive(true);

        // Reset multi-zone setups
        currentLvl.currentZoneIndex = 0;
        if (currentLvl.zones != null && currentLvl.zones.Length > 0)
        {
            for (int i = 0; i < currentLvl.zones.Length; i++)
            {
                if (currentLvl.zones[i] != null)
                    currentLvl.zones[i].SetActive(i == 0);
            }
        }

        ApplyZoneSetup(currentLvl, 0, false);

        currentScore = 0;
        combo = 0;
        currentPoints = 0;
        hitSinceLastShot = false;
        finisherTimeLeft = 0f;
        levelElapsedSeconds = 0f;
        lastWinNewTime = lastWinNewAccuracy = lastWinNewScore = false;
        ComboHUD.ResetAll();
        UpdateMissionTracker();
        SetupRangeMission(currentLvl);

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        SpawnTarget();
        RespawnAmmo();
        levelInPlay = true;
        restockTimer = 0f;

        if (currentLvl.isTimedLevel)
        {
            currentTimer = currentLvl.timeLimitInSeconds;
            isTimerRunning = true;
            if (UIManagerTirador.Instance != null)
                UIManagerTirador.Instance.UpdateTimerDisplay(currentTimer, true);
        }
        else
        {
            isTimerRunning = false;
            if (UIManagerTirador.Instance != null)
                UIManagerTirador.Instance.UpdateTimerDisplay(0f, false);
        }

        TriggerCurrentZoneAnnouncement(0);
    }

    // ==========================================
    // TIMER CONTROLS
    // ==========================================

    public void StartFestivalTimer(float seconds)
    {
        currentTimer = seconds;
        isTimerRunning = true;

        if (UIManagerTirador.Instance != null)
        {
            UIManagerTirador.Instance.UpdateTimerDisplay(currentTimer, true);
        }
    }

    public void PauseGame()
    {
        if (UIManagerTirador.Instance != null)
            UIManagerTirador.Instance.SetPauseMenuActive(true);

        // Only the pause menu is shown: the lesson panels hide until the player resumes
        if (LessonUI.Instance != null) LessonUI.Instance.SetSuspended(true);
        if (TutorialManagerTirador.Instance != null) TutorialManagerTirador.Instance.SetSuspended(true);

        Time.timeScale = 0f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    public void ResumeGame()
    {
        // Close settings first (it hands the pause panel back), then hide the pause panel
        if (SettingsPanelBinder.IsAnyOpen) SettingsPanelBinder.CloseOpen();

        if (UIManagerTirador.Instance != null)
            UIManagerTirador.Instance.SetPauseMenuActive(false);

        // The lesson panels come back. If a Predict question was waiting, the game stays paused for it.
        if (TutorialManagerTirador.Instance != null) TutorialManagerTirador.Instance.SetSuspended(false);
        bool questionWaiting = false;
        if (LessonUI.Instance != null)
        {
            LessonUI.Instance.SetSuspended(false);
            questionWaiting = LessonUI.Instance.IsBlocking;
        }

        Time.timeScale = questionWaiting ? 0f : 1f;
        Cursor.lockState = questionWaiting ? CursorLockMode.None : CursorLockMode.Locked;
        Cursor.visible = questionWaiting;
    }

    // ==========================================
    // SCORE & TARGET RESOLUTION
    // ==========================================

    // ==========================================
    // RANGE MISSION (minimum shot distance)
    // ==========================================

    /// <summary>True if the current level has a range mission, and how far (meters) the shot must be.</summary>
    public bool TryGetRangeMission(out float minimumDistance)
    {
        minimumDistance = 0f;
        if (levels == null || currentLevelIndex < 0 || currentLevelIndex >= levels.Length) return false;

        LevelData lvl = levels[currentLevelIndex];
        if (!lvl.useRangeMission) return false;

        minimumDistance = lvl.minimumShotDistance;
        return true;
    }

    /// <summary>Distance between two points, measured the way the current level's mission measures it.</summary>
    public float MeasureDistance(Vector3 from, Vector3 to)
    {
        // Always measured from where the player STANDS (the feet), not from the sling or hand,
        // so the number does not jump when the arm moves or the player aims.
        Transform stand = GetStandingTransform();
        if (stand != null) from = stand.position;

        if (levels != null && currentLevelIndex >= 0 && currentLevelIndex < levels.Length
            && levels[currentLevelIndex].rangeIgnoreHeight)
        {
            from.y = 0f;
            to.y = 0f;
        }
        return Vector3.Distance(from, to) * MetersPerUnit;
    }

    private Transform standingRef;

    // The object that really walks around (the one with the movement script), not just the reference stored for spawning
    private Transform GetStandingTransform()
    {
        if (standingRef != null && standingRef.gameObject.activeInHierarchy) return standingRef;

        PlayerMovement mv = FindObjectOfType<PlayerMovement>();
        if (mv != null && mv.gameObject.activeInHierarchy) { standingRef = mv.transform; return standingRef; }

        PlayerShoot ps = FindObjectOfType<PlayerShoot>();
        if (ps != null && ps.gameObject.activeInHierarchy) { standingRef = ps.transform; return standingRef; }

        if (playerObject != null && playerObject.activeInHierarchy) { standingRef = playerObject.transform; return standingRef; }
        return null;
    }

    /// <summary>Real meters in one game unit. Every distance shown to the player goes through this.</summary>
    public float MetersPerUnit
    {
        get
        {
            if (!autoMeterScale) return Mathf.Max(0.01f, manualMetersPerUnit);
            if (!scaleMeasured) MeasurePlayerScale();
            return currentMetersPerUnit;
        }
    }

    /// <summary>Converts a length in game units to real meters.</summary>
    public float ToMeters(float gameUnits) { return gameUnits * MetersPerUnit; }

    private void MeasurePlayerScale()
    {
        if (playerObject == null) return;

        // Height of the player model standing upright: the tallest renderer bounds on the player
        Renderer[] rs = playerObject.GetComponentsInChildren<Renderer>(true);
        bool any = false;
        Bounds b = new Bounds(playerObject.transform.position, Vector3.zero);
        for (int i = 0; i < rs.Length; i++)
        {
            if (rs[i] is ParticleSystemRenderer || rs[i] is TrailRenderer || rs[i] is LineRenderer) continue;
            if (!any) { b = rs[i].bounds; any = true; }
            else b.Encapsulate(rs[i].bounds);
        }

        if (!any || b.size.y < 0.1f) return;   // try again later

        currentMetersPerUnit = Mathf.Clamp(playerRealHeightMeters / b.size.y, 0.05f, 5f);
        scaleMeasured = true;
    }

    /// <summary>
    /// Call this when a target is hit and you know where the shot was fired from.
    /// On levels with a range mission, hits from closer than the minimum distance do not count.
    /// </summary>
    public void TargetHit(Vector3 shotOrigin, Vector3 targetPosition)
    {
        if (!TryGetRangeMission(out float minimumDistance))
        {
            TargetHitAt(targetPosition);
            return;
        }

        LevelData lvl = levels[currentLevelIndex];
        float distance = MeasureDistance(shotOrigin, targetPosition);
        bool farEnough = distance >= minimumDistance;
        bool failsLevel = lvl.rangeFailMode == RangeFailMode.FailLevel;

        if (MissionRangeHUD.Instance != null)
        {
            MissionRangeHUD.Instance.ShowHitResult(distance, minimumDistance, farEnough, failsLevel);
        }

        if (farEnough)
        {
            TargetHitAt(targetPosition);
            return;
        }

        if (failsLevel)
        {
            LevelFailed();
        }
        else
        {
            // The hit does not count: bring in a fresh target and ammo so the level can continue.
            SpawnTarget();
            RespawnAmmo();
        }
    }

    private void SetupRangeMission(LevelData lvl)
    {
        if (MissionRangeHUD.Instance == null) return;

        if (lvl.useRangeMission)
            MissionRangeHUD.Instance.SetMission(BuildMissionText(lvl), lvl.minimumShotDistance);
        else
            MissionRangeHUD.Instance.ClearMission();
    }

    private void ClearRangeMission()
    {
        if (MissionRangeHUD.Instance != null) MissionRangeHUD.Instance.ClearMission();
    }

    private string BuildMissionText(LevelData lvl)
    {
        if (!string.IsNullOrWhiteSpace(lvl.missionText)) return lvl.missionText;

        string rule = lvl.rangeFailMode == RangeFailMode.FailLevel
            ? "Closer shots fail the level."
            : "Closer hits don't count.";

        return "Hit targets from " + lvl.minimumShotDistance.ToString("0") + " m or farther.\n" + rule;
    }

    /// <summary>Counts a hit with no known world position (no floating "+1").</summary>
    public void TargetHit()
    {
        TargetHitAt(Vector3.zero);
    }

    /// <summary>Counts a hit and shows the hit feedback (marker, floating text, camera punch, tick) at the target.</summary>
    private void TargetHitAt(Vector3 hitPosition)
    {
        // Combo streak + separate points. The target count (currentScore) stays the win condition.
        combo++;
        hitSinceLastShot = true;
        int pointsGained = baseHitPoints * combo;
        currentPoints += pointsGained;

        HitConfirmFeedback.Play(hitPosition, "+" + pointsGained, ComboPitch());
        ComboHUD.Show(currentPoints, combo);
        currentScore++;
        if (LessonUI.Instance != null) LessonUI.Instance.RecordHit();
        UpdateMissionTracker();

        if (levels == null || currentLevelIndex >= levels.Length) return;
        LevelData currentLvl = levels[currentLevelIndex];

        // Multi-zone check
        if (currentLvl.zones != null && currentLvl.zones.Length > 1)
        {
            int targetsPerZone = currentLvl.targetsNeededToWin / currentLvl.zones.Length;
            int nextZoneThreshold = (currentLvl.currentZoneIndex + 1) * targetsPerZone;

            if (currentScore >= nextZoneThreshold && currentLvl.currentZoneIndex < currentLvl.zones.Length - 1)
            {
                AdvanceToNextZone();
            }
        }

        // Check if we hit the winning target count
        if (currentScore >= currentLvl.targetsNeededToWin)
        {
            // If Level 1 tutorial is running, do NOT show the win screen yet.
            // TutorialManagerTirador will handle its completion banner and call TriggerTutorialWin().
            if (currentLevelIndex == 0 && level1Tutorial != null && level1Tutorial.isTutorialRunning)
            {
                return;
            }

            StartFinisherSlowMo();   // the finisher plays first, the win screen follows
        }
        else
        {
            // Always spawn the next target and fresh ammo if the level isn't finished yet
            SpawnTarget();
            RespawnAmmo();
        }
    }

    /// <summary>
    /// Called directly by TutorialManagerTirador once CompletionPanel finishes its display duration and hides.
    /// </summary>
    public void TriggerTutorialWin()
    {
        StartFinisherSlowMo();   // same finisher moment as every other win
    }

    /// <summary>Called by PlayerShoot every time a rock is fired. A shot that does not break a target ends the combo.</summary>
    public void ShotFired()
    {
        if (combo > 0 && !hitSinceLastShot) BreakCombo();
        hitSinceLastShot = false;
    }

    /// <summary>Ends the streak (kept separate so a penalty or a bad shot can call it too).</summary>
    private void BreakCombo()
    {
        combo = 0;
        hitSinceLastShot = false;
        ComboHUD.Break(currentPoints);
    }

    /// <summary>The tick sound rises with the streak: x1 = normal, x5 = clearly higher. Capped so it never screeches.</summary>
    private float ComboPitch()
    {
        return Mathf.Min(1.6f, 1f + 0.06f * (combo - 1));
    }

    public void FriendlyTargetHit(int penalty)
    {
        currentScore -= penalty;
        if (currentScore < 0) currentScore = 0;

        BreakCombo();   // shooting a friendly target ends the streak

        UpdateMissionTracker();
        Debug.Log("<color=red>FRIENDLY HIT! Penalty deducted. Score: " + currentScore + "</color>");
    }

    private void UpdateMissionTracker()
    {
        if (levels != null && currentLevelIndex < levels.Length && UIManagerTirador.Instance != null)
        {
            UIManagerTirador.Instance.UpdateScoreDisplay(currentScore, levels[currentLevelIndex].targetsNeededToWin);
        }
    }

    private void AdvanceToNextZone()
    {
        if (levels == null || currentLevelIndex >= levels.Length) return;
        LevelData currentLvl = levels[currentLevelIndex];
        if (currentLvl.zones == null || currentLvl.zones.Length == 0) return;

        // Turn off finished zone
        if (currentLvl.currentZoneIndex >= 0 && currentLvl.currentZoneIndex < currentLvl.zones.Length)
        {
            if (currentLvl.zones[currentLvl.currentZoneIndex] != null)
                currentLvl.zones[currentLvl.currentZoneIndex].SetActive(false);
        }

        currentLvl.currentZoneIndex++;

        if (currentLvl.currentZoneIndex >= currentLvl.zones.Length) return;

        // Turn on next zone
        if (currentLvl.zones[currentLvl.currentZoneIndex] != null)
        {
            currentLvl.zones[currentLvl.currentZoneIndex].SetActive(true);
        }

        ApplyZoneSetup(currentLvl, currentLvl.currentZoneIndex, true);
        TriggerCurrentZoneAnnouncement(currentLvl.currentZoneIndex);
    }

    // ==========================================
    // TEACHING STATIONS (per-zone settings)
    // ==========================================

    /// <summary>True when the position is inside the level's shooting spot (or the level has none).</summary>
    public bool IsInShootingSpot(Vector3 position)
    {
        if (levels == null || currentLevelIndex < 0 || currentLevelIndex >= levels.Length) return true;

        Transform spot = levels[currentLevelIndex].shootingSpot;
        if (spot == null || !spot.gameObject.activeInHierarchy) return true;

        float radius = Mathf.Max(0.5f, spot.lossyScale.x * 0.5f);
        Vector3 flat = position - spot.position;
        flat.y = 0f;
        return flat.sqrMagnitude <= radius * radius;
    }

    /// <summary>The zone the player is in right now, counted from 1 (1 when the level has no zones).</summary>
    public int CurrentZoneNumber
    {
        get
        {
            if (levels == null || currentLevelIndex < 0 || currentLevelIndex >= levels.Length) return 1;
            return levels[currentLevelIndex].currentZoneIndex + 1;
        }
    }

    private ZoneSetup GetZoneSetup(LevelData lvl, int zone)
    {
        if (lvl == null || lvl.zoneSetups == null) return null;
        if (zone < 0 || zone >= lvl.zoneSetups.Length) return null;
        return lvl.zoneSetups[zone];
    }

    /// <summary>Applies the pull lock and (optionally) empties the rocks when a zone starts.</summary>
    private void ApplyZoneSetup(LevelData lvl, int zone, bool clearRocks)
    {
        ZoneSetup setup = GetZoneSetup(lvl, zone);
        if (setup != null && clearRocks && setup.clearRocksOnEnter) ResetPlayerAmmo();   // this also frees the pull

        // Lesson first: predict question (after a short delay) and explain card for this station
        if (setup != null) LessonUI.Get().BeginStation(setup);
        else if (LessonUI.Instance != null) LessonUI.Instance.BeginStation(null);

        SetPullLock(setup != null ? setup.lockedPullPercent / 100f : 0f);
    }

    private void SetPullLock(float fraction)
    {
        PlayerShoot[] shooters = FindObjectsOfType<PlayerShoot>(true);
        for (int i = 0; i < shooters.Length; i++) shooters[i].SetLockedPull(fraction);
    }

    private void TriggerCurrentZoneAnnouncement(int zoneIndex)
    {
        if (levels == null || currentLevelIndex >= levels.Length) return;
        LevelData currentLvl = levels[currentLevelIndex];

        if (currentLvl.zoneAnnouncements != null &&
            zoneIndex >= 0 &&
            zoneIndex < currentLvl.zoneAnnouncements.Length)
        {
            if (ZoneAnnouncementUI.Instance != null)
            {
                ZoneAnnouncementUI.Instance.ShowAnnouncement(currentLvl.zoneAnnouncements[zoneIndex]);
            }
        }
    }

    // ==========================================
    // WIN & LOSE SEQUENCES
    // ==========================================

    /// <summary>Hands the Inspector values to the runtime-built ComboHUD (cheap: only writes when a value changed).</summary>
    private void PushComboHudSettings()
    {
        ComboHUD.Configure(
            comboHudPosition, comboHudSize,
            comboHudPointsFontSize, comboHudPointsOffset, comboHudPointsColor,
            comboHudComboFontSize, comboHudComboOffset, comboHudComboColor,
            comboHudHideAfterSeconds, comboHudFadeSeconds);
    }

    /// <summary>Stores this win's time / accuracy / score as the level's bests (only better results
    /// overwrite). The newRecord flags stay available for the win report ("New best!", Step 6).</summary>
    private void SaveBestRecords()
    {
        lastWinNewTime = lastWinNewAccuracy = lastWinNewScore = false;
        if (!saveBestRecords) return;

        // Accuracy from the lesson counters (0 shots = nothing to compare, not recorded)
        float accuracy01 = 0f;
        if (LessonUI.Instance != null && LessonUI.Instance.ShotsFiredInLevel > 0)
            accuracy01 = Mathf.Min(LessonUI.Instance.HitsInLevel, LessonUI.Instance.ShotsFiredInLevel)
                         / (float)LessonUI.Instance.ShotsFiredInLevel;

        TiradorRecords.Submit(currentLevelIndex, levelElapsedSeconds, accuracy01, currentPoints,
            out lastWinNewTime, out lastWinNewAccuracy, out lastWinNewScore);
    }

    /// <summary>
    /// The winning hit hangs in the air: slow motion + a bigger camera kick + the finisher whoosh,
    /// then the win screen appears (LevelComplete is called when the slow motion ends).
    /// </summary>
    private void StartFinisherSlowMo()
    {
        // Slow-mo disabled, or the game is paused/frozen already: keep the old instant behaviour
        if (finisherDuration <= 0f || Time.timeScale <= 0f)
        {
            LevelComplete();
            return;
        }

        isTimerRunning = false;   // the level is already won; the clock must not fail it mid-slow-mo
        finisherTimeLeft = finisherDuration;
        Time.timeScale = Mathf.Clamp(finisherTimeScale, 0.02f, 1f);

        TPPCamera cam = FindObjectOfType<TPPCamera>();
        if (cam != null) cam.HitPunch(1.8f);   // bigger than the normal hit kick
        TiradorSfx.PlayFinisher();
    }

    private void LevelComplete()
    {
        levelInPlay = false;
        finisherTimeLeft = 0f;   // never run the win twice
        ComboHUD.ResetAll();   // the win panel must not be covered by the points/combo overlay
        ResetPlayerAmmo();

        // Physics report on the win screen (only for levels that have takeaways or lesson stations)
        if (LessonUI.Instance != null && levels != null && currentLevelIndex >= 0 && currentLevelIndex < levels.Length)
        {
            LevelData done = levels[currentLevelIndex];
            if ((done.takeaways != null && done.takeaways.Length > 0) || (done.zoneSetups != null && done.zoneSetups.Length > 0)
                || !string.IsNullOrWhiteSpace(done.nextLevelTeaser))
                LessonUI.Instance.ShowReport(done.takeaways, done.nextLevelTeaser);
            else
                LessonUI.Instance.HideAll();
        }

        if (currentLevelIndex >= highestUnlockedLevel)
        {
            highestUnlockedLevel = currentLevelIndex + 1;
            PlayerPrefs.SetInt("TiradorUnlockedLevel", highestUnlockedLevel);
            PlayerPrefs.Save();
        }

        SaveBestRecords();   // best time / accuracy / score for THIS level (only better results overwrite)

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        // Destroy leftover targets
        GameObject[] targets = GameObject.FindGameObjectsWithTag("Target");
        foreach (GameObject t in targets) Destroy(t);

        ClearRangeMission();

        if (UIManagerTirador.Instance != null)
        {
            UIManagerTirador.Instance.TriggerWinSequence(mainCamera);
        }
    }

    public void LevelFailed()
    {
        levelInPlay = false;
        finisherTimeLeft = 0f;   // no win screen can come out of a failed level
        ComboHUD.ResetAll();   // the fail panel must not be covered by the points/combo overlay
        if (LessonUI.Instance != null) LessonUI.Instance.HideAll();
        ResetPlayerAmmo();

        isTimerRunning = false;
        Time.timeScale = 0f;

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        if (UIManagerTirador.Instance != null)
        {
            UIManagerTirador.Instance.ShowFailedPanel();
        }
    }

    // ==========================================
    // MENU NAVIGATION BUTTON CALLBACKS
    // ==========================================

    public void Button_Continue()
    {
        Time.timeScale = 1f;
        currentLevelIndex++;
        if (levels == null || currentLevelIndex >= levels.Length)
        {
            Button_MainMenu();
            return;
        }

        SnapshotPlayerStart();

        if (UIManagerTirador.Instance != null)
            UIManagerTirador.Instance.OnLevelStarted();

        LoadLevel(currentLevelIndex);
    }

    // ---------- Restart ----------
    private Vector3 levelStartPosition;
    private Quaternion levelStartRotation = Quaternion.identity;
    private bool hasLevelStart;

    private void SnapshotPlayerStart()
    {
        if (playerObject == null) return;
        levelStartPosition = playerObject.transform.position;
        levelStartRotation = playerObject.transform.rotation;
        hasLevelStart = true;
    }

    private void RestorePlayerStart()
    {
        if (!hasLevelStart || playerObject == null) return;

        CharacterController cc = playerObject.GetComponent<CharacterController>();
        if (cc != null) cc.enabled = false;

        Rigidbody rb = playerObject.GetComponent<Rigidbody>();
        if (rb != null)
        {
            rb.velocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            rb.position = levelStartPosition;
            rb.rotation = levelStartRotation;
        }
        playerObject.transform.SetPositionAndRotation(levelStartPosition, levelStartRotation);
        Physics.SyncTransforms();

        if (cc != null) cc.enabled = true;
    }

    // Removes what is left of the old run: targets, rocks on the ground and rocks still flying
    private void ClearLeftovers()
    {
        string[] tags = { "Target", "Ammo" };
        for (int k = 0; k < tags.Length; k++)
        {
            GameObject[] found = GameObject.FindGameObjectsWithTag(tags[k]);
            for (int i = 0; i < found.Length; i++)
            {
                found[i].SetActive(false);   // so nothing counts it again this frame
                Destroy(found[i]);
            }
        }
    }

    /// <summary>
    /// RESTART: starts the level the player is in again from zero (score, zone, timer, ammo, targets, player position, lessons).
    /// Hook the pause menu's Restart button to this. The Failed panel's Retry button uses it too.
    /// </summary>
    public void Button_Retry()
    {
        // Close every menu that can be open: settings, pause, and the lesson and tutorial panels hidden behind them
        if (SettingsPanelBinder.IsAnyOpen) SettingsPanelBinder.CloseOpen();
        PauseOptionsMenu.CloseOpenPage();
        if (UIManagerTirador.Instance != null) UIManagerTirador.Instance.SetPauseMenuActive(false);
        if (TutorialManagerTirador.Instance != null) TutorialManagerTirador.Instance.SetSuspended(false);

        Time.timeScale = 1f;
        ClearLeftovers();
        RestorePlayerStart();

        // The tutorial (Level 1) starts over from step 1
        holdTargetSpawns = false;
        if (level1Tutorial != null) level1Tutorial.StopTutorial();
        if (currentLevelIndex == 0 && level1Tutorial != null) level1Tutorial.StartTutorialSequence();

        if (UIManagerTirador.Instance != null)
            UIManagerTirador.Instance.OnLevelStarted();

        LoadLevel(currentLevelIndex);   // score, zone, timer, ammo, targets and lessons are reset here
    }

    public void Button_MainMenu()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene("PLAZA HUB");
    }

    // ==========================================
    // SPAWNING MECHANICS
    // ==========================================

    public void SpawnTarget()
    {
        if (holdTargetSpawns) return;
        if (levels == null || currentLevelIndex >= levels.Length) return;
        LevelData currentLvl = levels[currentLevelIndex];

        // New system: every target type has its own spawn points.
        if (currentLvl.spawnRules != null && currentLvl.spawnRules.Length > 0)
        {
            if (SpawnFromRules(currentLvl)) return;
            Debug.LogWarning("[GameManagerTirador] Spawn Rules are set but none has an active spawn point in this zone. Falling back to the old spawn list.");
        }

        GameObject[] availableTargets = (currentLvl.levelTargetPrefabs != null && currentLvl.levelTargetPrefabs.Length > 0)
            ? currentLvl.levelTargetPrefabs
            : (targetPrefab != null ? new GameObject[] { targetPrefab } : null);

        if (availableTargets == null || availableTargets.Length == 0) return;

        Transform[] points = currentLvl.targetSpawnPoints;
        if (points == null || points.Length == 0) return;

        // Only use spawn points that are active, so points inside a disabled zone are skipped.
        // The same point listed twice is counted once.
        System.Collections.Generic.List<Transform> activePoints = new System.Collections.Generic.List<Transform>();
        for (int i = 0; i < points.Length; i++)
        {
            if (points[i] != null && points[i].gameObject.activeInHierarchy && !activePoints.Contains(points[i]))
                activePoints.Add(points[i]);
        }

        if (activePoints.Count == 0)
        {
            Debug.LogWarning("[GameManagerTirador] No active target spawn point in the current zone. Move the spawn points under the zone objects.");
            return;
        }

        // Never spawn at the same point as the previous target (unless it is the only point available).
        if (activePoints.Count > 1 && lastTargetSpawnPoint != null)
        {
            activePoints.Remove(lastTargetSpawnPoint);
        }

        Transform randomPoint = activePoints[Random.Range(0, activePoints.Count)];
        lastTargetSpawnPoint = randomPoint;
        GameObject chosenPrefab = availableTargets[Random.Range(0, availableTargets.Length)];

        if (randomPoint != null && chosenPrefab != null)
        {
            // Keep targets upright: use only the spawn point's left/right facing,
            // then apply the prefab's own rotation so its model correction is preserved.
            Quaternion upright = Quaternion.Euler(0f, randomPoint.eulerAngles.y, 0f);
            GameObject spawnedTarget = Instantiate(chosenPrefab, randomPoint.position, upright * chosenPrefab.transform.rotation);
            SnapBaseToPoint(spawnedTarget, randomPoint);
        }
    }

    /// <summary>
    /// Picks a target type (by weight) and one of ITS spawn points. Returns false if nothing could be spawned.
    /// - Only spawn points that are active are used, so points under a disabled zone are skipped.
    /// - The next target never uses the same spawn point as the previous one (if the type has another point).
    /// - The type that was just spawned is half as likely to come up again, so types alternate.
    /// </summary>
    // A spawn point with "Snap Target Base" on puts the BOTTOM of the target on the point (for a point on top of a stand)
    private void SnapBaseToPoint(GameObject spawned, Transform point)
    {
        if (spawned == null || point == null) return;
        TargetSpawnPointGizmo marker = point.GetComponent<TargetSpawnPointGizmo>();
        if (marker == null || !marker.ShouldSnapBase) return;

        Renderer[] renderers = spawned.GetComponentsInChildren<Renderer>();
        float lowest = float.MaxValue;
        bool found = false;
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer r = renderers[i];
            if (r is ParticleSystemRenderer || r.GetComponent<TMPro.TMP_Text>() != null) continue;   // only the real model counts
            lowest = Mathf.Min(lowest, r.bounds.min.y);
            found = true;
        }
        if (!found) return;

        spawned.transform.position += Vector3.up * (point.position.y + marker.BaseHeightOffset - lowest);
    }

    private bool SpawnFromRules(LevelData lvl)
    {
        var usableRules = new System.Collections.Generic.List<TargetSpawnRule>();
        var usablePoints = new System.Collections.Generic.List<System.Collections.Generic.List<Transform>>();
        var effectiveWeights = new System.Collections.Generic.List<float>();
        float totalWeight = 0f;

        for (int r = 0; r < lvl.spawnRules.Length; r++)
        {
            TargetSpawnRule rule = lvl.spawnRules[r];
            if (rule == null || rule.targetPrefab == null || rule.weight <= 0) continue;
            if (rule.onlyInZone >= 0 && rule.onlyInZone != lvl.currentZoneIndex) continue;
            if (rule.spawnPoints == null) continue;

            var points = new System.Collections.Generic.List<Transform>();
            for (int i = 0; i < rule.spawnPoints.Length; i++)
            {
                Transform p = rule.spawnPoints[i];
                if (p != null && p.gameObject.activeInHierarchy && !points.Contains(p)) points.Add(p);
            }

            if (points.Count > 1 && lastTargetSpawnPoint != null) points.Remove(lastTargetSpawnPoint);
            if (points.Count == 0) continue;

            float w = rule.weight * (rule == lastSpawnRule ? 0.5f : 1f);
            usableRules.Add(rule);
            usablePoints.Add(points);
            effectiveWeights.Add(w);
            totalWeight += w;
        }

        if (usableRules.Count == 0) return false;

        float roll = Random.value * totalWeight;
        int chosen = usableRules.Count - 1;
        for (int i = 0; i < usableRules.Count; i++)
        {
            if (roll < effectiveWeights[i]) { chosen = i; break; }
            roll -= effectiveWeights[i];
        }

        TargetSpawnRule chosenRule = usableRules[chosen];
        System.Collections.Generic.List<Transform> chosenPoints = usablePoints[chosen];
        Transform point = chosenPoints[Random.Range(0, chosenPoints.Count)];

        // Keep targets upright: only the spawn point's Y rotation is used (it sets the rail direction / pendulum swing plane),
        // then the prefab's own rotation is applied so its model correction is preserved.
        Quaternion upright = Quaternion.Euler(0f, point.eulerAngles.y, 0f);
        GameObject spawned = Instantiate(chosenRule.targetPrefab, point.position, upright * chosenRule.targetPrefab.transform.rotation);
        SnapBaseToPoint(spawned, point);

        lastTargetSpawnPoint = point;
        lastSpawnRule = chosenRule;
        return true;
    }

    /// <summary>
    /// Empties the player's ammo and the ammo panel, so nothing carries over from one level to the next.
    /// </summary>
    private void ResetPlayerAmmo()
    {
        // Clear EVERY shooter and EVERY ammo panel in the scene (including hidden ones), so the live one is never missed
        PlayerShoot[] shooters = FindObjectsOfType<PlayerShoot>(true);
        for (int i = 0; i < shooters.Length; i++)
        {
            shooters[i].ClearAmmo();
        }

        AmmoHUDManager[] huds = FindObjectsOfType<AmmoHUDManager>(true);
        for (int i = 0; i < huds.Length; i++)
        {
            huds[i].ClearAllIcons();
        }

        SetPullLock(0f);   // a locked pull never carries over to another level or zone

        Debug.Log("[GameManagerTirador] Ammo cleared (" + shooters.Length + " shooter, " + huds.Length + " ammo panel).");
    }

    private void RespawnAmmo(bool restock = false)
    {
        if (levels == null || currentLevelIndex >= levels.Length) return;
        LevelData currentLevel = levels[currentLevelIndex];

        // A teaching station can offer its own rocks (one pickup per entry); otherwise rocks are random as before
        ZoneSetup setup = GetZoneSetup(currentLevel, currentLevel.currentZoneIndex);
        GameObject[] stationRocks = (setup != null && setup.rockPrefabs != null && setup.rockPrefabs.Length > 0) ? setup.rockPrefabs : null;

        if (stationRocks == null && (ammoPrefabs == null || ammoPrefabs.Length == 0)) return;

        if (!restock)
        {
            GameObject[] oldAmmo = GameObject.FindGameObjectsWithTag("Ammo");
            foreach (GameObject ammo in oldAmmo) Destroy(ammo);
        }

        if (currentLevel.ammoSpawnAreaCenter == null) return;

        // Rocks already lying around: they keep their space, and the ones out of reach are cleaned up on a restock
        System.Collections.Generic.List<Vector3> used = new System.Collections.Generic.List<Vector3>();
        Vector3 playerPos = playerObject != null ? playerObject.transform.position : currentLevel.ammoSpawnAreaCenter.position;
        if (restock)
        {
            GameObject[] lying = GameObject.FindGameObjectsWithTag("Ammo");
            for (int i = 0; i < lying.Length; i++)
            {
                if (lying[i] == null || lying[i].GetComponent<Bullet>() != null) continue;
                if (removeFarRocksOnRestock && FlatDistance(lying[i].transform.position, playerPos) > restockReach)
                {
                    lying[i].SetActive(false);
                    Destroy(lying[i]);
                    continue;
                }
                used.Add(lying[i].transform.position);
            }
        }

        int amount = stationRocks != null ? stationRocks.Length : currentLevel.amountOfAmmoToSpawn;
        bool hideFromCamera = restock && restockOutOfView;

        for (int i = 0; i < amount; i++)
        {
            GameObject prefab = stationRocks != null ? stationRocks[i] : ammoPrefabs[Random.Range(0, ammoPrefabs.Length)];
            if (prefab == null) continue;

            Vector3 spot;
            if (!TryFindAmmoSpot(currentLevel, restock, hideFromCamera, used, out spot))
                spot = AmmoSpotNearPlayer(playerPos, i);   // last resort: a rock always appears, close to the player

            Instantiate(prefab, spot, Quaternion.identity);
            used.Add(spot);
        }
    }

    private static float FlatDistance(Vector3 a, Vector3 b)
    {
        a.y = 0f; b.y = 0f;
        return Vector3.Distance(a, b);
    }

    private float PlayerGroundY(Vector3 playerPos)
    {
        if (playerObject != null)
        {
            Collider c = playerObject.GetComponent<Collider>();
            if (c != null && c.enabled) return c.bounds.min.y;
        }
        return playerPos.y;
    }

    // Looks for a place a player can really walk to: flat ground at the player's level, with free space, near the player
    private bool TryFindAmmoSpot(LevelData lvl, bool restock, bool hideFromCamera,
        System.Collections.Generic.List<Vector3> used, out Vector3 spot)
    {
        spot = Vector3.zero;
        Vector3 playerPos = playerObject != null ? playerObject.transform.position : lvl.ammoSpawnAreaCenter.position;
        float groundY = PlayerGroundY(playerPos);
        float minNormalY = Mathf.Cos(ammoMaxSlope * Mathf.Deg2Rad);

        bool haveFallback = false;
        Vector3 fallback = Vector3.zero;

        const int attempts = 60;
        for (int a = 0; a < attempts; a++)
        {
            // A restock picks around the PLAYER; the first drop of a level or zone picks around the ammo area.
            // After 20 tries the search ring grows a little, so a spot is still found in a tight corner.
            float grow = a < 20 ? 1f : 1.5f;
            Vector3 center = restock ? playerPos : lvl.ammoSpawnAreaCenter.position;
            float rMax = (restock ? ammoMaxDistanceFromPlayer : lvl.ammoSpawnRadius) * grow;
            float rMin = restock ? ammoMinDistanceFromPlayer : 0f;

            float angle = Random.value * Mathf.PI * 2f;
            float dist = Mathf.Sqrt(Random.Range(rMin * rMin, Mathf.Max(rMin * rMin, rMax * rMax)));
            Vector3 origin = new Vector3(center.x + Mathf.Cos(angle) * dist, groundY + 30f, center.z + Mathf.Sin(angle) * dist);

            // Trigger volumes (like the wind zone) are ignored. Of everything the ray crosses, take the surface closest to the player's level,
            // so a roof or a treetop above the court does not hide the ground below it.
            RaycastHit[] hits = Physics.RaycastAll(origin, Vector3.down, 80f, ammoGroundMask, QueryTriggerInteraction.Ignore);
            bool haveHit = false;
            RaycastHit best = default;
            float bestDelta = float.MaxValue;
            for (int h = 0; h < hits.Length; h++)
            {
                float dy = hits[h].point.y - groundY;
                if (dy > ammoMaxStepHeight || dy < -1f) continue;           // planter, bench, wall top, roof, or a pit
                if (hits[h].normal.y < minNormalY) continue;                // too steep
                float delta = Mathf.Abs(dy);
                if (delta < bestDelta) { bestDelta = delta; best = hits[h]; haveHit = true; }
            }
            if (!haveHit) continue;

            Vector3 ground = best.point;

            // Always within reach of the player (the last tries relax this)
            float fromPlayer = FlatDistance(ground, playerPos);
            if (a < 40 && (fromPlayer > ammoMaxDistanceFromPlayer || fromPlayer < ammoMinDistanceFromPlayer)) continue;

            // Free space: not inside a wall, a box or a prop
            if (Physics.CheckSphere(ground + Vector3.up * (ammoClearRadius + 0.1f), ammoClearRadius, ~0, QueryTriggerInteraction.Ignore)) continue;

            // Not on top of another rock
            bool crowded = false;
            for (int u = 0; u < used.Count; u++)
            {
                if (FlatDistance(used[u], ground) < ammoMinSpacing) { crowded = true; break; }
            }
            if (crowded) continue;

            Vector3 candidate = ground + new Vector3(0f, ammoSpawnHeightOffset, 0f);

            if (hideFromCamera && a < 40 && IsInCameraView(candidate))
            {
                fallback = candidate;
                haveFallback = true;
                continue;
            }

            spot = candidate;
            return true;
        }

        if (haveFallback) { spot = fallback; return true; }
        return false;
    }

    // Last resort so the player is never left without a rock: next to the player, on whatever ground is there
    private Vector3 AmmoSpotNearPlayer(Vector3 playerPos, int index)
    {
        Vector3 side = playerObject != null ? playerObject.transform.right : Vector3.right;
        Vector3 forward = playerObject != null ? playerObject.transform.forward : Vector3.forward;
        Vector3 offset = forward * 2f + side * (index % 2 == 0 ? 1.2f : -1.2f) * (1 + index / 2);
        Vector3 origin = playerPos + offset + Vector3.up * 3f;
        if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit, 10f, ~0, QueryTriggerInteraction.Ignore))
            return hit.point + new Vector3(0f, ammoSpawnHeightOffset, 0f);
        return playerPos + offset;
    }

    // True when the point is on the player's screen (plus a margin)
    private bool IsInCameraView(Vector3 point)
    {
        Camera cam = Camera.main;
        if (cam == null) return false;
        Vector3 v = cam.WorldToViewportPoint(point);
        float m = restockViewMargin;
        return v.z > 0f && v.x > -m && v.x < 1f + m && v.y > -m && v.y < 1f + m;
    }

    // Called from Update: tells the player when there is no rock in the ammo panel, and brings new rocks near the player
    // when none is within reach (so one rock stuck far away or out of reach can never leave the game dead)
    private void CheckAmmoRestock()
    {
        bool active = levelInPlay && Time.timeScale > 0f;
        if (active && UIManagerTirador.Instance != null &&
            (UIManagerTirador.Instance.IsLevelSelectActive() || UIManagerTirador.Instance.IsPauseMenuActive()))
            active = false;

        if (!active)
        {
            restockTimer = 0f;
            emptyTimer = 0f;
            SetEmptyHint(false);
            return;
        }

        restockCheckTimer += Time.deltaTime;
        if (restockCheckTimer < 0.25f) return;
        float step = restockCheckTimer;
        restockCheckTimer = 0f;

        // Rocks the player is carrying
        PlayerShoot[] shooters = FindObjectsOfType<PlayerShoot>();
        for (int i = 0; i < shooters.Length; i++)
        {
            if (shooters[i] != null && shooters[i].ammoCount > 0)
            {
                restockTimer = 0f;
                emptyTimer = 0f;
                SetEmptyHint(false);
                return;
            }
        }

        // Rocks flying in the air (they have a Bullet script) and rocks on the ground within reach
        Vector3 playerPos = playerObject != null ? playerObject.transform.position : Vector3.zero;
        bool flying = false, nearby = false;
        GameObject[] tagged = GameObject.FindGameObjectsWithTag("Ammo");
        for (int i = 0; i < tagged.Length; i++)
        {
            if (tagged[i] == null) continue;
            if (tagged[i].GetComponent<Bullet>() != null) { flying = true; continue; }
            if (playerObject == null || FlatDistance(tagged[i].transform.position, playerPos) <= restockReach) nearby = true;
        }

        if (flying) { restockTimer = 0f; emptyTimer = 0f; return; }   // the last shot is still in the air

        // No rock in the panel: tell the player what to do
        emptyTimer += step;
        if (showEmptyHint && emptyTimer >= emptyHintDelay) SetEmptyHint(true);

        if (!restockWhenEmpty) return;
        if (nearby) { restockTimer = 0f; return; }   // a rock to pick up is close: no new rocks needed

        restockTimer += step;
        if (restockTimer >= restockDelay)
        {
            restockTimer = 0f;
            RespawnAmmo(true);
        }
    }

    private void SetEmptyHint(bool show)
    {
        if (AmmoHUDManager.Instance != null) AmmoHUDManager.Instance.SetEmptyHint(show);
    }

    private void OnDrawGizmosSelected()
    {
        if (levels != null && levels.Length > currentLevelIndex && levels[currentLevelIndex].ammoSpawnAreaCenter != null)
        {
            Gizmos.color = Color.green;
            Gizmos.DrawWireSphere(levels[currentLevelIndex].ammoSpawnAreaCenter.position, levels[currentLevelIndex].ammoSpawnRadius);
        }

#if UNITY_EDITOR
        DrawComboHudPreview();
#endif
    }

#if UNITY_EDITOR
    // =====================================================================
    // Layout preview for the runtime-built combo/points panel (edit mode).
    // Select this GameManager in the Hierarchy: a magenta outline + three
    // green drag dots appear in the Scene view, drawn as if the screen were
    // the 1920x1080 canvas. Dragging writes the SAME Inspector fields the
    // panel uses, so the layout is saved with the scene - no Play needed.
    // During Play the real panel shows its own gizmo (ComboHUD/Group).
    // =====================================================================

    /// <summary>How far in front of the camera the preview is drawn (world units).</summary>
    private const float ComboHudPreviewDepth = 10f;

    private void DrawComboHudPreview()
    {
        Camera cam = Camera.current != null ? Camera.current : Camera.main;
        if (cam == null) return;

        const float refW = 1920f;   // matches the CanvasScaler reference resolution
        const float refH = 1080f;

        // Screen pixels (center-origin) -> world point in front of the camera
        Vector3 ToWorld(Vector2 px)
        {
            return cam.ViewportToWorldPoint(new Vector3(0.5f + px.x / refW, 0.5f + px.y / refH, ComboHudPreviewDepth));
        }

        // World point -> screen pixels (center-origin)
        Vector2 ToPixels(Vector3 world)
        {
            Vector3 v = cam.WorldToViewportPoint(world);
            return new Vector2((v.x - 0.5f) * refW, (v.y - 0.5f) * refH);
        }

        // --- panel outline (magenta) ---
        Vector2 half = comboHudSize * 0.5f;
        Vector3 tl = ToWorld(comboHudPosition + new Vector2(-half.x, half.y));
        Vector3 tr = ToWorld(comboHudPosition + new Vector2(half.x, half.y));
        Vector3 br = ToWorld(comboHudPosition + new Vector2(half.x, -half.y));
        Vector3 bl = ToWorld(comboHudPosition + new Vector2(-half.x, -half.y));

        Gizmos.color = new Color(1f, 0.45f, 0.95f, 0.9f);
        Gizmos.DrawLine(tl, tr);
        Gizmos.DrawLine(tr, br);
        Gizmos.DrawLine(br, bl);
        Gizmos.DrawLine(bl, tl);

        // --- sample text, so you can see what sits where ---
        Handles.Label(ToWorld(comboHudPosition + comboHudPointsOffset), "POINTS  0");
        Handles.Label(ToWorld(comboHudPosition + comboHudComboOffset), "COMBO  x2");

        // --- drag dots ---
        Handles.color = new Color(0.35f, 1f, 0.6f, 1f);

        void HandleDot(string label, Vector2 px, System.Action<Vector2> apply)
        {
            Vector3 world = ToWorld(px);
            float h = HandleUtility.GetHandleSize(world) * 0.13f;

            EditorGUI.BeginChangeCheck();
            Vector3 moved = Handles.FreeMoveHandle(world, h, Vector3.zero, Handles.DotHandleCap);
            Handles.Label(world + Vector3.up * h * 2f, label);
            if (!EditorGUI.EndChangeCheck()) return;

            Undo.RecordObject(this, "Move Combo HUD");
            apply(ToPixels(moved));
            EditorUtility.SetDirty(this);
        }

        HandleDot("panel", comboHudPosition, v => comboHudPosition = v);
        HandleDot("points", comboHudPosition + comboHudPointsOffset, v => comboHudPointsOffset = v - comboHudPosition);
        HandleDot("combo", comboHudPosition + comboHudComboOffset, v => comboHudComboOffset = v - comboHudPosition);
    }
#endif
}