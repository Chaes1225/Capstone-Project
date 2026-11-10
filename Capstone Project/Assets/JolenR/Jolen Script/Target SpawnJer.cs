using System.Collections.Generic;
using UnityEngine;

public class TargetSpawner : MonoBehaviour
{
    [Header("Prefabs")]
    [SerializeField] private GameObject targetPrefab;

    [Header("Level Configurations")]
    [Tooltip("I-drag dito ang Level_1, Level_2, atbp. JolenLevelData assets")]
    [SerializeField] private JolenLevelData[] levelDataList;

    [Header("Scene Obstacle Reference")]
    [Tooltip("I-drag dito ang parent 'Obstacle' group mula sa Hierarchy")]
    [SerializeField] private GameObject sceneObstacleGroup;

    [Header("UI Order Display Reference")]
    [SerializeField] private JolenTargetOrderUI targetOrderUI;

    [Header("World Space Circle Indicator Reference")]
    [SerializeField] private JolenTargetCircle targetCircle;

    [Header("Map & Fence Boundaries")]
    [Tooltip("Center position ng iyong Grass Ground Plane")]
    [SerializeField] private Vector3 mapCenter = new Vector3(0f, -2.5f, 0f);

    [Tooltip("Lapad ng Grass Area (X Axis) sa loob ng bakod")]
    [SerializeField] private float spawnAreaWidth = 16f;

    [Tooltip("Haba ng Grass Area (Z Axis) sa loob ng bakod")]
    [SerializeField] private float spawnAreaLength = 16f;

    [Tooltip("Ligtas na allowance mula sa bakod para hindi dumikit sa bakod ang bola")]
    [SerializeField] private float fencePadding = 2.5f;

    [Tooltip("Eksaktong Y height/level ng sahig")]
    [SerializeField] private float groundFloorY = -2.5f;

    [Header("Target Colors")]
    [SerializeField]
    private Color[] targetColors = new Color[]
    {
        Color.red,                      // #1
        Color.blue,                     // #2
        Color.yellow,                   // #3
        new Color(1f, 0.5f, 0f),        // #4 (Orange)
        Color.magenta                   // #5 (Violet)
    };

    [Header("References")]
    [SerializeField] private Shoot playerShooter;
    [SerializeField] private Camera mainCamera;

    private List<GameObject> activeSpawnedObjects = new List<GameObject>();
    private List<Vector3> occupiedPositions = new List<Vector3>();

    public void ClearCurrentMap()
    {
        for (int i = activeSpawnedObjects.Count - 1; i >= 0; i--)
        {
            if (activeSpawnedObjects[i] != null)
            {
                Destroy(activeSpawnedObjects[i]);
            }
        }
        activeSpawnedObjects.Clear();
        occupiedPositions.Clear();

        TargetJolen[] existingTargets = Object.FindObjectsByType<TargetJolen>(FindObjectsSortMode.None);
        foreach (var t in existingTargets)
        {
            if (t != null)
            {
                Destroy(t.gameObject);
            }
        }

        if (targetOrderUI != null)
        {
            targetOrderUI.ClearIcons();
        }

        if (targetCircle != null)
        {
            targetCircle.HideCircle();
        }
    }

    public void SetupLevel(int levelIndex)
    {
        Random.InitState((int)(System.DateTime.Now.Ticks & 0x0000FFFF));

        ClearCurrentMap();

        JolenLevelData currentData = GetLevelData(levelIndex);

        if (sceneObstacleGroup != null && currentData != null)
        {
            sceneObstacleGroup.SetActive(currentData.showObstacles);

            JolenMovingObstacle[] movingObstacles = sceneObstacleGroup.GetComponentsInChildren<JolenMovingObstacle>(true);
            foreach (var obstacle in movingObstacles)
            {
                if (obstacle != null)
                {
                    obstacle.SetMoving(currentData.enableMovingObstacles);
                }
            }
        }

        Vector3 playerStartPos = new Vector3(mapCenter.x, groundFloorY, mapCenter.z - (spawnAreaLength / 2f) + fencePadding);

        if (playerShooter != null)
        {
            playerShooter.ResetToOrigin(playerStartPos);
            occupiedPositions.Add(playerStartPos);
        }

        int countToSpawn = (currentData != null) ? currentData.targetCount : 3;
        float spacing = (currentData != null) ? currentData.minDistanceBetweenTargets : 5.5f;

        SpawnTargetsRandomlyInsideSquare(countToSpawn, spacing);
    }

    public int GetTotalLevelCount()
    {
        return (levelDataList != null) ? levelDataList.Length : 0;
    }

    public JolenLevelData GetCurrentLevelData(int levelNumber)
    {
        return GetLevelData(levelNumber);
    }

    // UPDATE TARGET INDICATOR (WALANG GETORDERNUMBER DEPENDENCY)
    public void UpdateWorldTargetIndicator(int requiredIndex)
    {
        if (targetCircle == null) return;

        TargetJolen currentTarget = null;
        int targetArrayIndex = requiredIndex - 1; // 0-based index

        // Kunin ang active target object sa spawned list
        if (activeSpawnedObjects != null && targetArrayIndex >= 0 && targetArrayIndex < activeSpawnedObjects.Count)
        {
            GameObject targetObj = activeSpawnedObjects[targetArrayIndex];
            if (targetObj != null)
            {
                currentTarget = targetObj.GetComponent<TargetJolen>();
            }
        }

        if (currentTarget != null)
        {
            Color targetColor = (targetColors != null && targetArrayIndex < targetColors.Length)
                ? targetColors[targetArrayIndex]
                : Color.red;

            targetCircle.TrackTarget(currentTarget.transform, targetColor);
        }
        else
        {
            targetCircle.HideCircle();
        }
    }

    private JolenLevelData GetLevelData(int levelNumber)
    {
        if (levelDataList == null || levelDataList.Length == 0) return null;

        foreach (var data in levelDataList)
        {
            if (data != null && data.levelNumber == levelNumber)
            {
                return data;
            }
        }
        return levelDataList[0];
    }

    private void SpawnTargetsRandomlyInsideSquare(int count, float minDistance)
    {
        if (targetPrefab == null) return;
        if (mainCamera == null) mainCamera = Camera.main;

        float minX = mapCenter.x - (spawnAreaWidth / 2f) + fencePadding;
        float maxX = mapCenter.x + (spawnAreaWidth / 2f) - fencePadding;
        float minZ = mapCenter.z - (spawnAreaLength / 2f) + fencePadding;
        float maxZ = mapCenter.z + (spawnAreaLength / 2f) - fencePadding;

        for (int i = 0; i < count; i++)
        {
            Vector3 spawnPos = Vector3.zero;
            bool validPosFound = false;

            for (int attempt = 0; attempt < 300; attempt++)
            {
                float rx = Random.Range(minX, maxX);
                float rz = Random.Range(minZ, maxZ);
                Vector3 candidate = new Vector3(rx, groundFloorY, rz);

                bool isFarEnough = true;
                foreach (Vector3 pos in occupiedPositions)
                {
                    if (Vector3.Distance(candidate, pos) < minDistance)
                    {
                        isFarEnough = false;
                        break;
                    }
                }

                if (isFarEnough)
                {
                    spawnPos = candidate;
                    validPosFound = true;
                    break;
                }
            }

            if (!validPosFound)
            {
                spawnPos = new Vector3(Random.Range(minX, maxX), groundFloorY, Random.Range(minZ, maxZ));
            }

            GameObject targetObj = Instantiate(targetPrefab, spawnPos, Quaternion.identity);
            activeSpawnedObjects.Add(targetObj);
            occupiedPositions.Add(spawnPos);

            TargetJolen targetScript = targetObj.GetComponent<TargetJolen>();
            if (targetScript != null)
            {
                int orderNumber = i + 1;
                Color col = targetColors[i % targetColors.Length];
                Transform playerTransform = (playerShooter != null) ? playerShooter.transform : null;

                targetScript.SetupTarget(playerTransform, mainCamera, orderNumber, col);
            }
        }

        if (targetOrderUI != null)
        {
            targetOrderUI.SetupOrderDisplay(count, targetColors);
        }

        UpdateWorldTargetIndicator(1);
    }
}