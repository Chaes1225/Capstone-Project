using UnityEngine;
using UnityEngine.SceneManagement;

[System.Serializable]
public class LevelData
{
    public string levelName;
    public GameObject layoutParent;
    public int targetsNeededToWin = 3;

    [Header("Target Placement")]
    public Transform[] targetSpawnPoints; // Exact specific spots for the target

    [Header("Ammo Spawning")]
    public Transform ammoSpawnAreaCenter; // Center point of the map
    public float ammoSpawnRadius = 30f;   // How far out to scatter ammo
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

    [Header("UI")]
    public GameObject winPanel;

    void Awake()
    {
        if (Instance == null) Instance = this;
        else Destroy(gameObject);
    }

    void Start()
    {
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
        winPanel.SetActive(true);
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        GameObject[] targets = GameObject.FindGameObjectsWithTag("Target");
        foreach (GameObject t in targets) Destroy(t);
    }

    public void Button_Continue()
    {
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
        LoadLevel(currentLevelIndex);
    }

    public void Button_MainMenu()
    {
        SceneManager.LoadScene("PLAZA HUB");
    }

    private void LoadLevel(int index)
    {
        foreach (LevelData level in levels)
        {
            if (level.layoutParent != null) level.layoutParent.SetActive(false);
        }

        levels[index].layoutParent.SetActive(true);

        currentScore = 0;
        winPanel.SetActive(false);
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
                // Tells you exactly what surface the raycast touched
                Debug.Log("Ammo Spawner hit: " + hit.collider.gameObject.name);

                GameObject randomAmmo = ammoPrefabs[Random.Range(0, ammoPrefabs.Length)];

                // Forces the bullet to spawn 1.5 units above the ground so it drops safely
                Vector3 safeSpawnLocation = hit.point + new Vector3(0f, 1.5f, 0f);
                Instantiate(randomAmmo, safeSpawnLocation, Quaternion.identity);
            }
            else
            {
                Debug.Log("Ammo Spawner missed! The raycast hit nothing.");
            }
        }
    }

    private void OnDrawGizmosSelected()
    {
        // Draws the ammo spawn radius visually in the editor for the active level
        if (levels != null && levels.Length > currentLevelIndex && levels[currentLevelIndex].ammoSpawnAreaCenter != null)
        {
            Gizmos.color = Color.green;
            Gizmos.DrawWireSphere(levels[currentLevelIndex].ammoSpawnAreaCenter.position, levels[currentLevelIndex].ammoSpawnRadius);
        }
    }
}