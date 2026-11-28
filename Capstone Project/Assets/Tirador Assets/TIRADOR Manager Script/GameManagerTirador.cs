using UnityEngine;
using UnityEngine.SceneManagement;
using System.Collections;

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

    [Header("Core Entity References")]
    [SerializeField] private Camera mainCamera;
    [SerializeField] private GameObject playerObject;

    [Header("Level Configuration")]
    public LevelData[] levels;
    public int currentLevelIndex = 0;
    public int currentScore = 0;

    [Header("Prefabs")]
    public GameObject targetPrefab;
    public GameObject[] ammoPrefabs;

    [Header("Ammo Restock (when the player runs out)")]
    [Tooltip("When no rock is left (none carried, none on the ground, none flying), a new wave of rocks appears.")]
    [SerializeField] private bool restockWhenEmpty = true;
    [Tooltip("Seconds to wait after the last rock is used before the new wave appears.")]
    [SerializeField] private float restockDelay = 1.5f;
    [Tooltip("Place the new rocks outside what the camera sees, so the player never sees them appear.")]
    [SerializeField] private bool restockOutOfView = true;
    [Tooltip("How far outside the screen (0.15 = 15% of the screen) a rock must be to count as 'not seen'.")]
    [SerializeField, Range(0f, 0.5f)] private float restockViewMargin = 0.15f;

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
        if (levels != null && currentLevelIndex >= 0 && currentLevelIndex < levels.Length
            && levels[currentLevelIndex].rangeIgnoreHeight)
        {
            from.y = 0f;
            to.y = 0f;
        }
        return Vector3.Distance(from, to);
    }

    /// <summary>
    /// Call this when a target is hit and you know where the shot was fired from.
    /// On levels with a range mission, hits from closer than the minimum distance do not count.
    /// </summary>
    public void TargetHit(Vector3 shotOrigin, Vector3 targetPosition)
    {
        if (!TryGetRangeMission(out float minimumDistance))
        {
            TargetHit();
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
            TargetHit();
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

    public void TargetHit()
    {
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

            LevelComplete();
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
        LevelComplete();
    }
    public void FriendlyTargetHit(int penalty)
    {
        currentScore -= penalty;
        if (currentScore < 0) currentScore = 0;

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

    private void LevelComplete()
    {
        levelInPlay = false;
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
            Instantiate(chosenPrefab, randomPoint.position, upright * chosenPrefab.transform.rotation);
        }
    }

    /// <summary>
    /// Picks a target type (by weight) and one of ITS spawn points. Returns false if nothing could be spawned.
    /// - Only spawn points that are active are used, so points under a disabled zone are skipped.
    /// - The next target never uses the same spawn point as the previous one (if the type has another point).
    /// - The type that was just spawned is half as likely to come up again, so types alternate.
    /// </summary>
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
        Instantiate(chosenRule.targetPrefab, point.position, upright * chosenRule.targetPrefab.transform.rotation);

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

        int amount = stationRocks != null ? stationRocks.Length : currentLevel.amountOfAmmoToSpawn;
        bool hideFromCamera = restock && restockOutOfView;
        int attempts = hideFromCamera ? 40 : 1;

        for (int i = 0; i < amount; i++)
        {
            GameObject prefab = stationRocks != null ? stationRocks[i] : ammoPrefabs[Random.Range(0, ammoPrefabs.Length)];
            if (prefab == null) continue;

            bool placed = false;
            bool haveFallback = false;
            Vector3 fallback = Vector3.zero;

            for (int attempt = 0; attempt < attempts && !placed; attempt++)
            {
                // After 20 tries the search area grows, so a spot behind the camera can still be found
                float radius = currentLevel.ammoSpawnRadius * (attempt < 20 ? 1f : 1.6f);
                Vector2 randomCircle = Random.insideUnitCircle * radius;
                Vector3 rayStart = currentLevel.ammoSpawnAreaCenter.position + new Vector3(randomCircle.x, 50f, randomCircle.y);

                // QueryTriggerInteraction.Ignore: the ray must pass through trigger volumes such as the
                // wind zone. Otherwise it lands on top of the wind box and the pickup spawns high in the
                // air and takes seconds to fall.
                if (!Physics.Raycast(rayStart, Vector3.down, out RaycastHit hit, 100f, ammoGroundMask, QueryTriggerInteraction.Ignore))
                    continue;

                Vector3 safeSpawnLocation = hit.point + new Vector3(0f, ammoSpawnHeightOffset, 0f);

                if (hideFromCamera && IsInCameraView(safeSpawnLocation))
                {
                    fallback = safeSpawnLocation;
                    haveFallback = true;
                    continue;
                }

                Instantiate(prefab, safeSpawnLocation, Quaternion.identity);
                placed = true;
            }

            // No hidden spot found: better a visible rock than no rock
            if (!placed && haveFallback) Instantiate(prefab, fallback, Quaternion.identity);
        }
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

    // Called from Update: when the player is out of rocks and none are left anywhere, a new wave arrives out of sight
    private void CheckAmmoRestock()
    {
        if (!restockWhenEmpty || !levelInPlay || Time.timeScale <= 0f) { restockTimer = 0f; return; }

        restockCheckTimer += Time.deltaTime;
        if (restockCheckTimer < 0.25f) return;
        float step = restockCheckTimer;
        restockCheckTimer = 0f;

        if (UIManagerTirador.Instance != null &&
            (UIManagerTirador.Instance.IsLevelSelectActive() || UIManagerTirador.Instance.IsPauseMenuActive()))
        {
            restockTimer = 0f;
            return;
        }

        // Rocks the player is carrying
        PlayerShoot[] shooters = FindObjectsOfType<PlayerShoot>();
        for (int i = 0; i < shooters.Length; i++)
            if (shooters[i] != null && shooters[i].ammoCount > 0) { restockTimer = 0f; return; }

        // Rocks on the ground or flying in the air (both use the Ammo tag; a flying rock has a Bullet script)
        GameObject[] tagged = GameObject.FindGameObjectsWithTag("Ammo");
        if (tagged.Length > 0) { restockTimer = 0f; return; }

        restockTimer += step;
        if (restockTimer >= restockDelay)
        {
            restockTimer = 0f;
            RespawnAmmo(true);
        }
    }

    private void OnDrawGizmosSelected()
    {
        if (levels != null && levels.Length > currentLevelIndex && levels[currentLevelIndex].ammoSpawnAreaCenter != null)
        {
            Gizmos.color = Color.green;
            Gizmos.DrawWireSphere(levels[currentLevelIndex].ammoSpawnAreaCenter.position, levels[currentLevelIndex].ammoSpawnRadius);
        }
    }
}