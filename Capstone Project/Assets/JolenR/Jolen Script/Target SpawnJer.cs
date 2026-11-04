using System.Collections.Generic;
using UnityEngine;

public class TargetSpawner : MonoBehaviour
{
    [Header("Prefabs")]
    [SerializeField] private GameObject targetPrefab;

    [Header("Scene Obstacle Reference")]
    [Tooltip("I-drag dito ang parent 'Obstacle' object mula sa Hierarchy")]
    [SerializeField] private GameObject sceneObstacleGroup;

    [Header("Map & Fence Boundaries")]
    [Tooltip("Center position ng iyong Grass Ground Plane")]
    [SerializeField] private Vector3 mapCenter = new Vector3(0f, -2.5f, 0f);

    [Tooltip("Lapad ng Grass Area (X Axis) sa loob ng bakod")]
    [SerializeField] private float spawnAreaWidth = 16f;

    [Tooltip("Haba ng Grass Area (Z Axis) sa loob ng bakod")]
    [SerializeField] private float spawnAreaLength = 16f;

    [Tooltip("Ligtas na allowance mula sa bakod para hindi dumikit sa bakod ang bola")]
    [SerializeField] private float fencePadding = 2.5f;

    [Tooltip("Minimum distance sa pagitan ng bawat target ball")]
    [SerializeField] private float minDistanceBetweenTargets = 5.0f;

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
    }

    public void SetupLevel(int level)
    {
        Random.InitState((int)(System.DateTime.Now.Ticks & 0x0000FFFF));

        ClearCurrentMap();

        // Toggle obstacle group (Nakatago sa Level 1, lalabas sa Level 2+)
        if (sceneObstacleGroup != null)
        {
            sceneObstacleGroup.SetActive(level > 1);
        }

        int targetCount = 3;
        Vector3 playerStartPos = new Vector3(mapCenter.x, groundFloorY, mapCenter.z - (spawnAreaLength / 2f) + fencePadding);

        switch (level)
        {
            case 1: targetCount = 3; break;
            case 2: targetCount = 3; break;
            case 3: targetCount = 4; break;
            case 4: targetCount = 4; break;
            case 5: targetCount = 5; break;
            default: targetCount = 3; break;
        }

        if (playerShooter != null)
        {
            playerShooter.ResetToOrigin(playerStartPos);
            occupiedPositions.Add(playerStartPos);
        }

        SpawnTargetsRandomlyInsideSquare(targetCount);
    }

    private void SpawnTargetsRandomlyInsideSquare(int count)
    {
        if (targetPrefab == null) return;
        if (mainCamera == null) mainCamera = Camera.main;

        // Kalkulahin ang exact inner boundary limits sa loob ng bakod
        float minX = mapCenter.x - (spawnAreaWidth / 2f) + fencePadding;
        float maxX = mapCenter.x + (spawnAreaWidth / 2f) - fencePadding;
        float minZ = mapCenter.z - (spawnAreaLength / 2f) + fencePadding;
        float maxZ = mapCenter.z + (spawnAreaLength / 2f) - fencePadding;

        for (int i = 0; i < count; i++)
        {
            Vector3 spawnPos = Vector3.zero;
            bool validPosFound = false;

            // Mag-sample ng random point sa buong square area
            for (int attempt = 0; attempt < 300; attempt++)
            {
                float randomX = Random.Range(minX, maxX);
                float randomZ = Random.Range(minZ, maxZ);
                Vector3 candidate = new Vector3(randomX, groundFloorY, randomZ);

                bool isFarEnoughFromOthers = true;
                foreach (Vector3 pos in occupiedPositions)
                {
                    if (Vector3.Distance(candidate, pos) < minDistanceBetweenTargets)
                    {
                        isFarEnoughFromOthers = false;
                        break;
                    }
                }

                if (isFarEnoughFromOthers)
                {
                    spawnPos = candidate;
                    validPosFound = true;
                    break;
                }
            }

            // Fallback kung masikip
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
    }
}