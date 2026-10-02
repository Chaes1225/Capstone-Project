using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using System.Collections;

[System.Serializable]
public class LevelData
{
    public string levelName;
    public GameObject layoutParent;
    public int targetsNeededToWin = 3;

    [Header("Target Placement")]
    public Transform[] targetSpawnPoints;

    [Header("Ammo Spawning")]
    public Transform ammoSpawnAreaCenter;
    public float ammoSpawnRadius = 30f;
    public int amountOfAmmoToSpawn = 15;
}

public class GameManagerTirador : MonoBehaviour
{
    public static GameManagerTirador Instance;

    [Header("Level Configuration")]
    public LevelData[] levels;
    public int currentLevelIndex = 0;
    private int currentScore = 0;

    [Header("Level Progress")]
    public Button[] levelPlayButton;
    private int highestUnlockedLevel = 0;

    [Header("Level Selection UI")]
    public GameObject levelSelectionPanel;
    public GameObject playerObject;

    [Header("Tutorial System")]
    public TutorialManager level1Tutorial;


    [Header("Prefabs")]
    public GameObject targetPrefab;
    public GameObject[] ammoPrefabs;

    [Header("UI & Fancade Win Panel")]
    public GameObject winPanel;
    public Camera mainCamera;
    public RawImage snapshotRawImage;
    public int snapshotWidth = 1024;
    public int snapshotHeight = 768;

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

    void Start()
    {
        if (mainCamera == null) mainCamera = Camera.main;
        if (cameraFlashImage != null) cameraFlashImage.gameObject.SetActive(false);

        // Memorize the exact scale and rotation of your UI from the Inspector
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
        // 1. Show the menu UI
        levelSelectionPanel.SetActive(true);
        winPanel.SetActive(false);

        // 2. Turn off the player so they can't move/shoot in the background
        if (playerObject != null) playerObject.SetActive(false);

        // 3. Show the cursor so the player can click the buttons
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        Time.timeScale = 0f; // Pause the 3D world
        highestUnlockedLevel = PlayerPrefs.GetInt("TiradorUnlockedLevel", 0);
        
        for(int i = 0; i < levelPlayButton.Length; i++)
        {
            levelPlayButton[i].interactable = (i <= highestUnlockedLevel);
        }

    }

    public void PlayLevelButton(int levelIndex)
    {
        levelSelectionPanel.SetActive(false);   
        playerObject.SetActive(true);
        currentLevelIndex = levelIndex;

        // NEW: Check if they selected Level 1 (Index 0 is Level 1)
        if (currentLevelIndex == 0)
        {
            if (level1Tutorial != null)
            {
                level1Tutorial.StartTutorialSequence();
            }
        }

        LoadLevel(currentLevelIndex);
    }
    public void TargetHit()
    {
        currentScore++;

        if (currentScore >= levels[currentLevelIndex].targetsNeededToWin)
        {
            LevelComplete();
        }
        else
        {
            SpawnTarget();
            RespawnAmmo();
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
        // 1. Wait for 0.4 seconds to let the explosion particles expand for the photo!
        yield return new WaitForSeconds(0.4f);

        // 2. Hide the rock weight texts (Billboards) before the photo
        Billboard[] billboards = FindObjectsOfType<Billboard>();
        foreach (Billboard b in billboards)
        {
            if (b.canvasToHideOnWin != null)
                b.canvasToHideOnWin.SetActive(false);
        }

        // 3. TAKE THE SNAPSHOT (Notice we have NOT frozen time yet!)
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

        // 4. Clean up any OTHER un-hit targets
        GameObject[] targets = GameObject.FindGameObjectsWithTag("Target");
        foreach (GameObject t in targets) Destroy(t);

        // 5. NEW: WAIT FOR THE EXPLOSION TO FINISH!
        // We gave the particles a 2-second life. We already waited 0.4s. 
        // We will wait 1.6 more seconds so they completely finish and delete themselves.
        yield return new WaitForSeconds(1.6f);

        // 6. NOW FREEZE TIME (The air is clear now)
        Time.timeScale = 0f;

        // 7. DO THE FLASH AND UI ANIMATION
        if (cameraFlashImage != null)
        {
            cameraFlashImage.gameObject.SetActive(true);
            Color flashColor = cameraFlashImage.color;
            flashColor.a = 0f;
            cameraFlashImage.color = flashColor;

            // Flash in to pure white
            while (cameraFlashImage.color.a < 1f)
            {
                flashColor.a += Time.unscaledDeltaTime * (flashSpeed * 2f);
                cameraFlashImage.color = flashColor;
                yield return null;
            }

            // Setup the "Full Screen" starting point for the Polaroid
            if (polaroidContainer != null)
            {
                polaroidContainer.localScale = finalPolaroidScale * 4f;
                polaroidContainer.localRotation = Quaternion.Euler(0, 0, 0);
            }
            if (nextLevelButton != null) nextLevelButton.SetActive(false);

            winPanel.SetActive(true);
            yield return new WaitForSecondsRealtime(0.05f);

            // Fade out flash and shrink Polaroid
            float animProgress = 0f;
            while (animProgress < 1f)
            {
                animProgress += Time.unscaledDeltaTime * shrinkSpeed;
                float easeProgress = Mathf.SmoothStep(0f, 1f, animProgress);

                if (cameraFlashImage.color.a > 0f)
                {
                    flashColor.a = Mathf.Lerp(1f, 0f, easeProgress);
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
            winPanel.SetActive(true);
        }
    }

    public void Button_Continue()
    {
        Time.timeScale = 1f;
        currentLevelIndex++;
        if (currentLevelIndex >= levels.Length)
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

        foreach (LevelData level in levels)
        {
            if (level.layoutParent != null) level.layoutParent.SetActive(false);
        }

        levels[index].layoutParent.SetActive(true);

        currentScore = 0;
        winPanel.SetActive(false);
        if (cameraFlashImage != null) cameraFlashImage.gameObject.SetActive(false);

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        SpawnTarget();
        RespawnAmmo();
    }

    private void SpawnTarget()
    {
        if (targetPrefab == null) return;
        Transform[] points = levels[currentLevelIndex].targetSpawnPoints;
        if (points.Length == 0) return;
        Transform randomPoint = points[Random.Range(0, points.Length)];
        Instantiate(targetPrefab, randomPoint.position, randomPoint.rotation);
    }

    private void RespawnAmmo()
    {
        if (ammoPrefabs.Length == 0) return;

        GameObject[] oldAmmo = GameObject.FindGameObjectsWithTag("Ammo");
        foreach (GameObject ammo in oldAmmo) Destroy(ammo);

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