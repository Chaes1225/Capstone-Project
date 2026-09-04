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
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        GameObject[] targets = GameObject.FindGameObjectsWithTag("Target");
        foreach (GameObject t in targets) Destroy(t);

        StartCoroutine(CaptureEnvironmentAndShowWinPanel());
    }

    private IEnumerator CaptureEnvironmentAndShowWinPanel()
    {
        yield return new WaitForEndOfFrame();

        Billboard[] billboards = FindObjectsOfType<Billboard>();
        foreach (Billboard b in billboards)
        {
            if (b.canvasToHideOnWin != null)
                b.canvasToHideOnWin.SetActive(false);
        }

        Time.timeScale = 0f;

        // Take Snapshot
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

        if (cameraFlashImage != null)
        {
            cameraFlashImage.gameObject.SetActive(true);
            Color flashColor = cameraFlashImage.color;
            flashColor.a = 0f;
            cameraFlashImage.color = flashColor;

            // 1. Flash in to pure white
            while (cameraFlashImage.color.a < 1f)
            {
                flashColor.a += Time.unscaledDeltaTime * (flashSpeed * 2f);
                cameraFlashImage.color = flashColor;
                yield return null;
            }

            // 2. Setup the "Full Screen" starting point for the Polaroid
            if (polaroidContainer != null)
            {
                // Make it huge (e.g., 4x its normal size) and perfectly straight
                polaroidContainer.localScale = finalPolaroidScale * 4f;
                polaroidContainer.localRotation = Quaternion.Euler(0, 0, 0);
            }
            if (nextLevelButton != null) nextLevelButton.SetActive(false); // Hide button temporarily

            winPanel.SetActive(true);
            yield return new WaitForSecondsRealtime(0.05f);

            // 3. Simultaneously fade out the flash and shrink/tilt the Polaroid
            float animProgress = 0f;
            while (animProgress < 1f)
            {
                animProgress += Time.unscaledDeltaTime * shrinkSpeed;

                // Creates a smooth slow-down effect at the end of the animation
                float easeProgress = Mathf.SmoothStep(0f, 1f, animProgress);

                // Fade flash
                if (cameraFlashImage.color.a > 0f)
                {
                    flashColor.a = Mathf.Lerp(1f, 0f, easeProgress);
                    cameraFlashImage.color = flashColor;
                }

                // Shrink and tilt polaroid to final position
                if (polaroidContainer != null)
                {
                    polaroidContainer.localScale = Vector3.Lerp(finalPolaroidScale * 4f, finalPolaroidScale, easeProgress);
                    polaroidContainer.localRotation = Quaternion.Lerp(Quaternion.identity, finalPolaroidRotation, easeProgress);
                }

                yield return null;
            }

            cameraFlashImage.gameObject.SetActive(false);

            // Show the next level button after the photo finishes dropping in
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