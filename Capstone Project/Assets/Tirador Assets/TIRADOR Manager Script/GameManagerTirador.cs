using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;
using System.Collections;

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
    [Tooltip("Leave empty if the level is a single arena (like Level 5 & 6)")]
    public GameObject[] zones;
    [HideInInspector] public int currentZoneIndex = 0;

    [Header("Level Target Prefabs")]
    [Tooltip("Target prefabs specific to this level (e.g., Static, Rail, Pendulum)")]
    public GameObject[] levelTargetPrefabs;

    [Header("Zone Tactical Briefings / Environmental Tips")]
    [Tooltip("Briefing shown when the player enters each zone (Element 0 = Zone 1, Element 1 = Zone 2, etc.)")]
    public ZoneAnnouncement[] zoneAnnouncements;
}

public class GameManagerTirador : MonoBehaviour
{
    public static GameManagerTirador Instance;

    public TextMeshProUGUI timerText;
    private float currentTimer;
    private bool isTimerRunning = false;

    [Header("Level Configuration")]
    public LevelData[] levels;
    public int currentLevelIndex = 0;
    public int currentScore = 0;

    [Header("Level Progress")]
    public Button[] levelPlayButton;
    private int highestUnlockedLevel = 0;

    [Header("Level Selection UI")]
    public GameObject levelSelectionPanel;
    public GameObject playerObject;

    [Header("Tutorial System")]
    public TutorialManagerTirador level1Tutorial;

    [Header("Prefabs")]
    public GameObject targetPrefab;
    public GameObject[] ammoPrefabs;

    [Header("HUD Elements")]
    public TextMeshProUGUI missionTrackerText;

    [Header("UI & Fancade Win Panel")]
    public GameObject winPanel;
    public Camera mainCamera;
    public RawImage snapshotRawImage;
    public int snapshotWidth = 1024;
    public int snapshotHeight = 768;

    [Header("Failure UI")]
    public GameObject failedPanel;

    [Header("Pause Menu")]
    public GameObject pausePanel;

    [Header("Flash & Animation Effect")]
    public Image cameraFlashImage;
    public float flashSpeed = 5f;

    [Tooltip("Drag the Polaroid_Container here")]
    public RectTransform polaroidContainer;
    [Tooltip("Drag the NextLVL_BTN here so it hides during the animation")]
    public GameObject nextLevelButton;
    public float shrinkSpeed = 4f;

    // Variables to memorize your editor layout
    private Vector3 finalPolaroidScale;
    private Quaternion finalPolaroidRotation;

    void Awake()
    {
        if (Instance == null) Instance = this;
        else Destroy(gameObject);
    }

    private void Update()
    {
        if (levelSelectionPanel != null && !levelSelectionPanel.activeSelf)
        {
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (pausePanel != null && pausePanel.activeSelf)
                {
                    ResumeGame();
                }
                else
                {
                    PauseGame();
                }
            }
        }
        else if (levelSelectionPanel != null && levelSelectionPanel.activeSelf)
        {
            if (pausePanel != null) pausePanel.SetActive(false);
        }

        if (isTimerRunning && Time.timeScale > 0)
        {
            currentTimer -= Time.deltaTime;
            if (timerText != null)
            {
                timerText.text = Mathf.CeilToInt(currentTimer).ToString("00") + "s";
            }

            if (currentTimer <= 0)
            {
                currentTimer = 0;
                if (timerText != null) timerText.text = "00s";
                LevelFailed();
            }
        }
    }

    void Start()
    {
        if (mainCamera == null) mainCamera = Camera.main;
        if (cameraFlashImage != null) cameraFlashImage.gameObject.SetActive(false);

        if (polaroidContainer != null)
        {
            finalPolaroidScale = polaroidContainer.localScale;
            finalPolaroidRotation = polaroidContainer.localRotation;
        }

        highestUnlockedLevel = PlayerPrefs.GetInt("TiradorUnlockedLevel", 0);
        Debug.Log("<color=green>SCENE LOADED: Fetched highest unlocked level from save file: " + highestUnlockedLevel + "</color>");
        OpenLevelMenu();
    }

    public void OpenLevelMenu()
    {
        if (levelSelectionPanel != null) levelSelectionPanel.SetActive(true);
        if (winPanel != null) winPanel.SetActive(false);
        if (failedPanel != null) failedPanel.SetActive(false);
        if (pausePanel != null) pausePanel.SetActive(false);

        if (playerObject != null) playerObject.SetActive(false);

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        Time.timeScale = 0f;
        highestUnlockedLevel = PlayerPrefs.GetInt("TiradorUnlockedLevel", 0);

        if (levelPlayButton != null)
        {
            for (int i = 0; i < levelPlayButton.Length; i++)
            {
                if (levelPlayButton[i] != null)
                {
                    levelPlayButton[i].interactable = (i <= highestUnlockedLevel);
                }
            }
        }
    }

    public void PlayLevelButton(int levelIndex)
    {
        if (levels == null || levelIndex < 0 || levelIndex >= levels.Length)
        {
            Debug.LogError($"[GameManagerTirador] Cannot load level index {levelIndex}. Valid range is 0 to {(levels != null ? levels.Length - 1 : 0)}.");
            return;
        }

        if (levelSelectionPanel != null) levelSelectionPanel.SetActive(false);
        if (playerObject != null) playerObject.SetActive(true);

        currentLevelIndex = levelIndex;

        if (currentLevelIndex == 0)
        {
            if (level1Tutorial != null)
            {
                level1Tutorial.StartTutorialSequence();
            }
        }

        LoadLevel(currentLevelIndex);
    }

    private void UpdateMissionTracker()
    {
        if (missionTrackerText != null && levels != null && currentLevelIndex < levels.Length)
        {
            int targetsNeeded = levels[currentLevelIndex].targetsNeededToWin;
            missionTrackerText.text = "Targets: " + currentScore + " / " + targetsNeeded;
        }
    }

    public void StartFestivalTimer(float seconds)
    {
        currentTimer = seconds;
        isTimerRunning = true;
        if (timerText != null) timerText.gameObject.SetActive(true);
    }

    public void PauseGame()
    {
        if (pausePanel != null) pausePanel.SetActive(true);
        Time.timeScale = 0f;

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    public void ResumeGame()
    {
        if (pausePanel != null) pausePanel.SetActive(false);
        Time.timeScale = 1f;

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    public void TargetHit()
    {
        currentScore++;
        UpdateMissionTracker();

        if (levels == null || currentLevelIndex >= levels.Length) return;

        LevelData currentLvl = levels[currentLevelIndex];

        // Multi-zone progression logic (for levels with 2 or more sub-zones)
        if (currentLvl.zones != null && currentLvl.zones.Length > 1)
        {
            int targetsPerZone = currentLvl.targetsNeededToWin / currentLvl.zones.Length;
            int nextZoneThreshold = (currentLvl.currentZoneIndex + 1) * targetsPerZone;

            if (currentScore >= nextZoneThreshold && currentLvl.currentZoneIndex < currentLvl.zones.Length - 1)
            {
                AdvanceToNextZone();
            }
        }

        if (currentScore >= currentLvl.targetsNeededToWin)
        {
            LevelComplete();
        }
        else
        {
            SpawnTarget();
            RespawnAmmo();
        }
    }

    private void AdvanceToNextZone()
    {
        if (levels == null || currentLevelIndex >= levels.Length) return;

        LevelData currentLvl = levels[currentLevelIndex];

        if (currentLvl.zones == null || currentLvl.zones.Length == 0) return;

        // Deactivate current active zone
        if (currentLvl.currentZoneIndex >= 0 && currentLvl.currentZoneIndex < currentLvl.zones.Length)
        {
            if (currentLvl.zones[currentLvl.currentZoneIndex] != null)
            {
                currentLvl.zones[currentLvl.currentZoneIndex].SetActive(false);
            }
        }

        currentLvl.currentZoneIndex++;

        if (currentLvl.currentZoneIndex >= currentLvl.zones.Length)
        {
            Debug.Log("<color=yellow>All zones completed for " + currentLvl.levelName + "!</color>");
            return;
        }

        if (currentLvl.zones[currentLvl.currentZoneIndex] != null)
        {
            currentLvl.zones[currentLvl.currentZoneIndex].SetActive(true);
        }

        TriggerCurrentZoneAnnouncement(currentLvl.currentZoneIndex);

        Debug.Log("<color=cyan>ADVANCED ZONE: Switched to Zone " + (currentLvl.currentZoneIndex + 1) + " for " + currentLvl.levelName + "</color>");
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

    private void LevelComplete()
    {
        Debug.Log("<color=yellow>LEVEL COMPLETE! Current Level Index: " + currentLevelIndex + " | Highest Unlocked Before Save: " + highestUnlockedLevel + "</color>");
        if (currentLevelIndex >= highestUnlockedLevel)
        {
            highestUnlockedLevel = currentLevelIndex + 1;
            PlayerPrefs.SetInt("TiradorUnlockedLevel", highestUnlockedLevel);
            PlayerPrefs.Save();
            Debug.Log("<color=cyan>NEW PROGRESS SAVED! We successfully wrote Level " + highestUnlockedLevel + " to PlayerPrefs.</color>");
        }
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        GameObject[] targets = GameObject.FindGameObjectsWithTag("Target");
        foreach (GameObject t in targets) Destroy(t);

        StartCoroutine(CaptureEnvironmentAndShowWinPanel());
    }

    private IEnumerator CaptureEnvironmentAndShowWinPanel()
    {
        yield return new WaitForSeconds(0.4f);

        Billboard[] billboards = FindObjectsOfType<Billboard>();
        foreach (Billboard b in billboards)
        {
            if (b.canvasToHideOnWin != null)
                b.canvasToHideOnWin.SetActive(false);
        }

        RenderTexture renderTexture = new RenderTexture(snapshotWidth, snapshotHeight, 24);
        mainCamera.targetTexture = renderTexture;
        mainCamera.Render();

        RenderTexture.active = renderTexture;
        Texture2D finalTexture = new Texture2D(snapshotWidth, snapshotHeight, TextureFormat.RGB24, false);
        finalTexture.ReadPixels(new Rect(0, 0, snapshotWidth, snapshotHeight), 0, 0);
        finalTexture.Apply();

        if (snapshotRawImage != null)
        {
            snapshotRawImage.texture = finalTexture;
        }

        mainCamera.targetTexture = null;
        RenderTexture.active = null;
        Destroy(renderTexture);

        GameObject[] targets = GameObject.FindGameObjectsWithTag("Target");
        foreach (GameObject t in targets) Destroy(t);

        yield return new WaitForSeconds(1.6f);

        Time.timeScale = 0f;

        if (cameraFlashImage != null)
        {
            cameraFlashImage.gameObject.SetActive(true);
            Color flashColor = cameraFlashImage.color;
            flashColor.a = 0f;
            cameraFlashImage.color = flashColor;

            while (cameraFlashImage.color.a < 1f)
            {
                flashColor.a += Time.unscaledDeltaTime * (flashSpeed * 2f);
                cameraFlashImage.color = flashColor;
                yield return null;
            }

            if (polaroidContainer != null)
            {
                polaroidContainer.localScale = finalPolaroidScale * 4f;
                polaroidContainer.localRotation = Quaternion.Euler(0, 0, 0);
            }
            if (nextLevelButton != null) nextLevelButton.SetActive(false);

            if (winPanel != null) winPanel.SetActive(true);
            yield return new WaitForSecondsRealtime(0.05f);

            float animProgress = 0f;
            while (animProgress < 1f)
            {
                animProgress += Time.unscaledDeltaTime * shrinkSpeed;
                float easeProgress = Mathf.SmoothStep(0f, 1f, animProgress);

                if (cameraFlashImage.color.a > 0f)
                {
                    flashColor.a += Mathf.Lerp(1f, 0f, easeProgress);
                    cameraFlashImage.color = flashColor;
                }

                if (polaroidContainer != null)
                {
                    polaroidContainer.localScale = Vector3.Lerp(finalPolaroidScale * 4f, finalPolaroidScale, easeProgress);
                    polaroidContainer.localRotation = Quaternion.Lerp(Quaternion.identity, finalPolaroidRotation, easeProgress);
                }

                yield return null;
            }

            cameraFlashImage.gameObject.SetActive(false);
            if (nextLevelButton != null) nextLevelButton.SetActive(true);
        }
        else
        {
            if (winPanel != null) winPanel.SetActive(true);
        }
    }

    public void LevelFailed()
    {
        isTimerRunning = false;
        if (failedPanel != null) failedPanel.SetActive(true);
        Time.timeScale = 0f;

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    public void Button_Continue()
    {
        Time.timeScale = 1f;
        currentLevelIndex++;
        if (levels == null || currentLevelIndex >= levels.Length)
        {
            Button_MainMenu();
            return;
        }
        LoadLevel(currentLevelIndex);
    }

    public void Button_Retry()
    {
        Time.timeScale = 1f;
        LoadLevel(currentLevelIndex);
    }

    public void Button_MainMenu()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene("PLAZA HUB");
    }

    private void LoadLevel(int index)
    {
        Time.timeScale = 1f;

        if (levels == null || index < 0 || index >= levels.Length) return;

        // Hide all level layout parents
        foreach (LevelData level in levels)
        {
            if (level.layoutParent != null) level.layoutParent.SetActive(false);
        }

        // Activate the selected level layout
        LevelData currentLvl = levels[index];
        if (currentLvl.layoutParent != null) currentLvl.layoutParent.SetActive(true);

        // Reset zone progression
        currentLvl.currentZoneIndex = 0;
        if (currentLvl.zones != null && currentLvl.zones.Length > 0)
        {
            for (int i = 0; i < currentLvl.zones.Length; i++)
            {
                if (currentLvl.zones[i] != null)
                {
                    currentLvl.zones[i].SetActive(i == 0);
                }
            }
        }

        currentScore = 0;

        UpdateMissionTracker();
        if (winPanel != null) winPanel.SetActive(false);
        if (failedPanel != null) failedPanel.SetActive(false);
        if (cameraFlashImage != null) cameraFlashImage.gameObject.SetActive(false);

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        SpawnTarget();
        RespawnAmmo();

        if (currentLvl.isTimedLevel)
        {
            currentTimer = currentLvl.timeLimitInSeconds;
            if (timerText != null) timerText.gameObject.SetActive(true);
            isTimerRunning = true;
        }
        else
        {
            if (timerText != null) timerText.gameObject.SetActive(false);
            isTimerRunning = false;
        }

        TriggerCurrentZoneAnnouncement(0);
    }

    private void SpawnTarget()
    {
        if (levels == null || currentLevelIndex >= levels.Length) return;

        LevelData currentLvl = levels[currentLevelIndex];

        // 1. Determine which prefab array to draw from (Level-specific or fallback)
        GameObject[] availableTargets = null;
        if (currentLvl.levelTargetPrefabs != null && currentLvl.levelTargetPrefabs.Length > 0)
        {
            availableTargets = currentLvl.levelTargetPrefabs;
        }
        else if (targetPrefab != null)
        {
            availableTargets = new GameObject[] { targetPrefab };
        }

        if (availableTargets == null || availableTargets.Length == 0) return;

        // 2. Validate spawn points
        Transform[] points = currentLvl.targetSpawnPoints;
        if (points == null || points.Length == 0) return;

        // 3. Pick a random spawn point and a random target type for this level
        Transform randomPoint = points[Random.Range(0, points.Length)];
        GameObject chosenPrefab = availableTargets[Random.Range(0, availableTargets.Length)];

        if (randomPoint != null && chosenPrefab != null)
        {
            Instantiate(chosenPrefab, randomPoint.position, randomPoint.rotation);
        }
    }

    public void FriendlyTargetHit(int penalty)
    {
        currentScore -= penalty;
        if (currentScore < 0) currentScore = 0;

        UpdateMissionTracker();
        Debug.Log("<color=red>FRIENDLY HIT! Penalty deducted. Score: " + currentScore + "</color>");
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

            if (Physics.Raycast(rayStart, Vector3.down, out RaycastHit hit, 100f))
            {
                Vector3 safeSpawnLocation = hit.point + new Vector3(0f, 1.5f, 0f);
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