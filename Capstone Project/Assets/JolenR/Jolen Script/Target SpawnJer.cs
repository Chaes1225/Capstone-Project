using System.Collections.Generic;
using UnityEngine;

public class TargetSpawner : MonoBehaviour
{
    [Header("Prefabs")]
    [SerializeField] private GameObject targetPrefab;

    [Header("Scene Obstacle Reference")]
    [Tooltip("I-drag dito ang parent 'Obstacle' object mula sa Hierarchy")]
    [SerializeField] private GameObject sceneObstacleGroup;

    [Header("Ground & Boundaries Settings")]
    [Tooltip("Pwesto ng Center ng Ground Plane")]
    [SerializeField] private Vector3 mapCenter = new Vector3(0f, -2.5f, 0f);

    [Tooltip("Lapad ng Mapa sa Inspector")]
    [SerializeField] private float spawnAreaWidth = 18f;

    [Tooltip("Haba ng Mapa sa Inspector")]
    [SerializeField] private float spawnAreaLength = 18f;

    [Tooltip("Ligtas na allowance mula sa dulo ng sahig")]
    [SerializeField] private float edgePadding = 2.5f;

    [Tooltip("MALAKING AGWAT: Minimum na layo ng bawat target sa isa't isa")]
    [SerializeField] private float minDistanceBetweenTargets = 6.5f;

    [Tooltip("Eksaktong Y height ng sahig")]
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
        // Baguhin ang Seed para laging random at nakakalat ang TARGETS
        Random.InitState((int)(System.DateTime.Now.Ticks & 0x0000FFFF));

        ClearCurrentMap();

        // TOGGLE OBSTACLES VISIBILITY:
        // Nakatago sa Level 1 (Tutorial), lalabas sa Level 2 pataas
        if (sceneObstacleGroup != null)
        {
            sceneObstacleGroup.SetActive(level > 1);
        }

        int targetCount = 3;

        Vector3 playerStartPos = new Vector3(mapCenter.x, groundFloorY, mapCenter.z - (spawnAreaLength / 2f) + edgePadding);

        switch (level)
        {
            case 1:
                targetCount = 3;
                break;
            case 2:
                targetCount = 3;
                break;
            case 3:
                targetCount = 4;
                break;
            case 4:
                targetCount = 4;
                break;
            case 5:
                targetCount = 5;
                break;
            default:
                targetCount = 3;
                break;
        }

        if (playerShooter != null)
        {
            playerShooter.ResetToOrigin(playerStartPos);
            occupiedPositions.Add(playerStartPos);
        }

        // I-spawn lang ang Targets na may malaking agwat sa isa't isa
        SpawnTargetsWithFarSpacing(targetCount);
    }

    private void SpawnTargetsWithFarSpacing(int count)
    {
        if (targetPrefab == null) return;
        if (mainCamera == null) mainCamera = Camera.main;

        for (int i = 0; i < count; i++)
        {
            Vector3 spawnPos = GetStrictFarPosition(minDistanceBetweenTargets);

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

    private Vector3 GetStrictFarPosition(float requiredDistance)
    {
        float minX = mapCenter.x - (spawnAreaWidth / 2f) + edgePadding;
        float maxX = mapCenter.x + (spawnAreaWidth / 2f) - edgePadding;
        float minZ = mapCenter.z - (spawnAreaLength / 2f) + edgePadding;
        float maxZ = mapCenter.z + (spawnAreaLength / 2f) - edgePadding;

        for (int attempt = 0; attempt < 250; attempt++)
        {
            float rx = Random.Range(minX, maxX);
            float rz = Random.Range(minZ, maxZ);
            Vector3 candidate = new Vector3(rx, groundFloorY, rz);

            bool isFarEnough = true;

            // Tiyaking malayo sa Player at sa iba pang Targets
            foreach (Vector3 pos in occupiedPositions)
            {
                if (Vector3.Distance(candidate, pos) < requiredDistance)
                {
                    isFarEnough = false;
                    break;
                }
            }

            if (isFarEnough)
            {
                return candidate;
            }
        }

        return new Vector3(Random.Range(minX, maxX), groundFloorY, Random.Range(minZ, maxZ));
    }
}