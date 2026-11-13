using UnityEngine;
using UnityEngine.SceneManagement;
using System.Collections;

public enum RangeFailMode
{
    HitDoesNotCount, // the target is destroyed but does not count; a fresh target and ammo appear
    FailLevel        // the level is failed immediately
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

    [Header("Zone Tactical Briefings / Environmental Tips")]
    public ZoneAnnouncement[] zoneAnnouncements;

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

    [Header("Ammo Drop (Pickup Spawn Height)")]
    [Tooltip("How far above the ground a pickup appears. Lower = it appears almost on the ground (no visible fall). The old value was 1.5.")]
    [SerializeField] private float ammoSpawnHeightOffset = 0.5f;
    [Tooltip("Layers that count as ground when placing pickups. Trigger volumes (like the wind zone) are ALWAYS ignored.")]
    [SerializeField] private LayerMask ammoGroundMask = ~0;

    [Header("Tutorial System")]
    public TutorialManagerTirador level1Tutorial;

    private float currentTimer;
    private Transform lastTargetSpawnPoint;
    private bool isTimerRunning = false;
    private int highestUnlockedLevel = 0;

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
        // 1. Pause Menu Input Handling
        if (UIManagerTirador.Instance != null && !UIManagerTirador.Instance.IsLevelSelectActive())
        {
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (UIManagerTirador.Instance.IsPauseMenuActive())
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
        ResetPlayerAmmo();
        Time.timeScale = 0f;
        if (playerObject != null) playerObject.SetActive(false);

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        highestUnlockedLevel = PlayerPrefs.GetInt("TiradorUnlockedLevel", 0);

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

        if (currentLevelIndex == 0 && level1Tutorial != null)
        {
            level1Tutorial.StartTutorialSequence();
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
        ResetPlayerAmmo();
        lastTargetSpawnPoint = null;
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

        currentScore = 0;
        UpdateMissionTracker();
        SetupRangeMission(currentLvl);

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        SpawnTarget();
        RespawnAmmo();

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

        Time.timeScale = 0f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    public void ResumeGame()
    {
        if (UIManagerTirador.Instance != null)
            UIManagerTirador.Instance.SetPauseMenuActive(false);

        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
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

        TriggerCurrentZoneAnnouncement(currentLvl.currentZoneIndex);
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
        TiradorSfx.PlayWin();
        ResetPlayerAmmo();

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
        TiradorSfx.PlayFail();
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

        if (UIManagerTirador.Instance != null)
            UIManagerTirador.Instance.OnLevelStarted();

        LoadLevel(currentLevelIndex);
    }

    public void Button_Retry()
    {
        Time.timeScale = 1f;
        if (UIManagerTirador.Instance != null)
            UIManagerTirador.Instance.OnLevelStarted();

        LoadLevel(currentLevelIndex);
    }

    public void Button_MainMenu()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene("PLAZA HUB");
    }

    // ==========================================
    // SPAWNING MECHANICS
    // ==========================================

    private void SpawnTarget()
    {
        if (levels == null || currentLevelIndex >= levels.Length) return;
        LevelData currentLvl = levels[currentLevelIndex];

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
    /// Empties the player's ammo and the ammo panel, so nothing carries over from one level to the next.
    /// </summary>
    private void ResetPlayerAmmo()
    {
        PlayerShoot shooter = FindObjectOfType<PlayerShoot>(true);
        if (shooter != null)
        {
            shooter.ClearAmmo();
        }
        else if (AmmoHUDManager.Instance != null)
        {
            AmmoHUDManager.Instance.ClearAllIcons();
        }
    }

    private void RespawnAmmo()
    {
        if (ammoPrefabs == null || ammoPrefabs.Length == 0) return;

        GameObject[] oldAmmo = GameObject.FindGameObjectsWithTag("Ammo");
        foreach (GameObject ammo in oldAmmo) Destroy(ammo);

        if (levels == null || currentLevelIndex >= levels.Length) return;
        LevelData currentLevel = levels[currentLevelIndex];
        if (currentLevel.ammoSpawnAreaCenter == null) return;

        for (int i = 0; i < currentLevel.amountOfAmmoToSpawn; i++)
        {
            Vector2 randomCircle = Random.insideUnitCircle * currentLevel.ammoSpawnRadius;
            Vector3 rayStart = currentLevel.ammoSpawnAreaCenter.position + new Vector3(randomCircle.x, 50f, randomCircle.y);

            // QueryTriggerInteraction.Ignore: the ray must pass through trigger volumes such as the
            // wind zone. Otherwise it lands on top of the wind box and the pickup spawns high in the
            // air and takes seconds to fall.
            if (Physics.Raycast(rayStart, Vector3.down, out RaycastHit hit, 100f, ammoGroundMask, QueryTriggerInteraction.Ignore))
            {
                Vector3 safeSpawnLocation = hit.point + new Vector3(0f, ammoSpawnHeightOffset, 0f);
                Instantiate(ammoPrefabs[Random.Range(0, ammoPrefabs.Length)], safeSpawnLocation, Quaternion.identity);
            }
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