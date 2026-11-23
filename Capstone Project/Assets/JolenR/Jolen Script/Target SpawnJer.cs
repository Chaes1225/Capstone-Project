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

    [Header("Spawn Area (BoxCollider overrides the manual values below)")]
    [Tooltip("Empty GameObject with a BoxCollider (Is Trigger) covering the whole grass area INSIDE the fence")]
    [SerializeField] private BoxCollider spawnAreaCollider;

    [Header("Manual Map & Fence Boundaries (used only if no Spawn Area Collider)")]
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

    [Header("Ground Detection")]
    [Tooltip("Layers that count as ground when finding the floor under a spawn point")]
    [SerializeField] private LayerMask groundLayers = ~0;
    [SerializeField] private float floorRayStartHeight = 4f;
    [SerializeField] private float floorRayDepth = 3f;

    [Header("Overlap Avoidance")]
    [Tooltip("Layers checked for objects a spawn point must not overlap (rocks, tires, logs, fence...)")]
    [SerializeField] private LayerMask overlapLayers = ~0;
    [Tooltip("Free space needed around a target (radius). Increase if targets still touch things")]
    [SerializeField] private float clearRadius = 0.9f;
    [Tooltip("Small gap above the floor so the ground itself is not counted as an overlap")]
    [SerializeField] private float groundClearance = 0.08f;
    [Tooltip("Colliders wider than this on BOTH X and Z are treated as ground/floor slabs and ignored")]
    [SerializeField] private float groundColliderMinSize = 8f;
    [Tooltip("Extra gap between the bottom of the target and the floor (0 = resting exactly on the floor)")]
    [SerializeField] private float targetYOffset = 0f;
    [Tooltip("Random positions tried per target. The best (most spread out) free one is used")]
    [SerializeField] private int candidatesPerTarget = 60;

    [Header("Power-Up Placement")]
    [SerializeField] private float powerUpClearRadius = 0.8f;
    [SerializeField] private int powerUpSampleAttempts = 60;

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
    private readonly List<Bounds> movingObstacleZones = new List<Bounds>();

    private string lastBlockerName = "";
    private bool lastPlacementIgnoredOverlap = false;
    private bool warnedAboutSmallArea = false;

    private readonly Collider[] overlapBuffer = new Collider[48];
    private readonly RaycastHit[] floorHitBuffer = new RaycastHit[32];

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
        movingObstacleZones.Clear();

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
        ClearCurrentMap();
        warnedAboutSmallArea = false;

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

            // Make sure the physics world knows where everything is before we test for overlaps
            Physics.SyncTransforms();

            // Remember the path of every moving obstacle so nothing spawns in its way
            if (currentData.showObstacles && currentData.enableMovingObstacles)
            {
                foreach (var obstacle in movingObstacles)
                {
                    if (obstacle != null && obstacle.gameObject.activeInHierarchy)
                    {
                        movingObstacleZones.Add(obstacle.GetSweptBounds());
                    }
                }
            }
        }

        // Player starts at the middle of the near edge of the spawn area
        GetSpawnBounds(out float sMinX, out float sMaxX, out float sMinZ, out _);
        Vector3 playerStartPos = new Vector3((sMinX + sMaxX) / 2f, groundFloorY, sMinZ);

        if (playerShooter != null)
        {
            playerShooter.ResetToOrigin(playerStartPos);
            occupiedPositions.Add(playerStartPos);
        }

        int countToSpawn = (currentData != null) ? currentData.targetCount : 3;
        float spacing = (currentData != null) ? currentData.minDistanceBetweenTargets : 5.5f;

        SpawnTargetsRandomlyInsideSquare(countToSpawn, spacing);
    }

    private void OnDrawGizmosSelected()
    {
        GetSpawnBounds(out float minX, out float maxX, out float minZ, out float maxZ);
        Gizmos.color = Color.green;
        Vector3 center = new Vector3((minX + maxX) / 2f, groundFloorY, (minZ + maxZ) / 2f);
        Gizmos.DrawWireCube(center, new Vector3(maxX - minX, 0.2f, maxZ - minZ));
    }

    public int GetTotalLevelCount()
    {
        return (levelDataList != null) ? levelDataList.Length : 0;
    }

    public JolenLevelData GetCurrentLevelData(int levelNumber)
    {
        return GetLevelData(levelNumber);
    }

    // Used by the GameManager: a free spot inside the fence, floating above the ground
    public bool TryGetPowerUpPosition(float hoverHeight, out Vector3 position)
    {
        position = Vector3.zero;
        GetSpawnBounds(out float minX, out float maxX, out float minZ, out float maxZ);

        for (int attempt = 0; attempt < powerUpSampleAttempts; attempt++)
        {
            float rx = Random.Range(minX, maxX);
            float rz = Random.Range(minZ, maxZ);

            Vector3 floorPoint = GetFloorPoint(rx, rz, out Collider floorCollider);

            // Checks the whole column from the floor up to the hover height, and counts the player and targets too
            if (!IsPositionFree(floorPoint, floorCollider, powerUpClearRadius, hoverHeight, false)) continue;

            position = floorPoint + Vector3.up * hoverHeight;
            return true;
        }

        return false;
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

    // Spawn bounds come from the BoxCollider if assigned, otherwise from the manual values
    private void GetSpawnBounds(out float minX, out float maxX, out float minZ, out float maxZ)
    {
        if (spawnAreaCollider != null)
        {
            Bounds b = spawnAreaCollider.bounds;
            minX = b.min.x + fencePadding;
            maxX = b.max.x - fencePadding;
            minZ = b.min.z + fencePadding;
            maxZ = b.max.z - fencePadding;
        }
        else
        {
            minX = mapCenter.x - (spawnAreaWidth / 2f) + fencePadding;
            maxX = mapCenter.x + (spawnAreaWidth / 2f) - fencePadding;
            minZ = mapCenter.z - (spawnAreaLength / 2f) + fencePadding;
            maxZ = mapCenter.z + (spawnAreaLength / 2f) - fencePadding;
        }

        // Safety: never let padding invert the area
        if (minX > maxX) { float mid = (minX + maxX) / 2f; minX = maxX = mid; }
        if (minZ > maxZ) { float mid = (minZ + maxZ) / 2f; minZ = maxZ = mid; }

        if (!warnedAboutSmallArea && (maxX - minX < 1f || maxZ - minZ < 1f))
        {
            warnedAboutSmallArea = true;
            Debug.LogWarning($"TargetSpawner: usable spawn area is only {maxX - minX:F1} x {maxZ - minZ:F1} after Fence Padding ({fencePadding}). " +
                             "Targets will bunch together. Enlarge the Spawn Area Collider or lower Fence Padding.");
        }
    }

    // The floor is the LOWEST solid surface under the point, so rocks, tires and logs
    // sitting on the grass are never mistaken for the ground
    private Vector3 GetFloorPoint(float x, float z, out Collider floorCollider)
    {
        floorCollider = null;
        Vector3 floorPoint = new Vector3(x, groundFloorY, z);

        Vector3 origin = new Vector3(x, groundFloorY + floorRayStartHeight, z);
        int hitCount = Physics.RaycastNonAlloc(origin, Vector3.down, floorHitBuffer,
                                               floorRayStartHeight + floorRayDepth,
                                               groundLayers, QueryTriggerInteraction.Ignore);

        float lowestY = float.MaxValue;
        for (int i = 0; i < hitCount; i++)
        {
            if (floorHitBuffer[i].point.y < lowestY)
            {
                lowestY = floorHitBuffer[i].point.y;
                floorPoint = floorHitBuffer[i].point;
                floorCollider = floorHitBuffer[i].collider;
            }
        }

        return floorPoint;
    }

    // True when nothing solid is inside the column above this floor point
    private bool IsPositionFree(Vector3 floorPoint, Collider floorCollider, float radius, float height, bool ignorePlayerAndTargets)
    {
        float bottomY = radius + groundClearance;
        float topY = Mathf.Max(bottomY, height);

        Vector3 p0 = floorPoint + Vector3.up * bottomY;
        Vector3 p1 = floorPoint + Vector3.up * topY;

        int count = Physics.OverlapCapsuleNonAlloc(p0, p1, radius, overlapBuffer, overlapLayers, QueryTriggerInteraction.Ignore);

        for (int i = 0; i < count; i++)
        {
            Collider c = overlapBuffer[i];
            if (c == null) continue;
            if (c == floorCollider) continue;
            if (spawnAreaCollider != null && c == spawnAreaCollider) continue;

            // Large flat slabs (grass plane, dirt floor, etc.) are ground, not obstacles
            Vector3 size = c.bounds.size;
            if (size.x > groundColliderMinSize && size.z > groundColliderMinSize) continue;

            if (ignorePlayerAndTargets)
            {
                if (c.GetComponentInParent<Shoot>() != null) continue;
                if (c.GetComponentInParent<TargetJolen>() != null) continue;
            }

            lastBlockerName = c.name;
            return false; // touching some other object
        }

        // Keep out of the path of moving obstacles
        for (int i = 0; i < movingObstacleZones.Count; i++)
        {
            Bounds zone = movingObstacleZones[i];
            zone.Expand(radius * 2f);
            if (zone.Contains(new Vector3(floorPoint.x, zone.center.y, floorPoint.z)))
            {
                lastBlockerName = "moving obstacle path";
                return false;
            }
        }

        return true;
    }

    // The prefab pivot is usually at its center, so lift it until its lowest point rests on the floor
    private void SnapBottomToFloor(GameObject obj, float floorY)
    {
        Physics.SyncTransforms();

        bool hasBounds = false;
        Bounds bounds = new Bounds(obj.transform.position, Vector3.zero);

        foreach (Collider c in obj.GetComponentsInChildren<Collider>())
        {
            if (c.isTrigger) continue;
            if (!hasBounds) { bounds = c.bounds; hasBounds = true; }
            else bounds.Encapsulate(c.bounds);
        }

        if (!hasBounds)
        {
            foreach (Renderer r in obj.GetComponentsInChildren<Renderer>())
            {
                if (!hasBounds) { bounds = r.bounds; hasBounds = true; }
                else bounds.Encapsulate(r.bounds);
            }
        }

        if (!hasBounds) return;

        float lift = (floorY - bounds.min.y) + targetYOffset;
        obj.transform.position += Vector3.up * lift;
        Physics.SyncTransforms();
    }

    private static float FlatDistance(Vector3 a, Vector3 b)
    {
        a.y = 0f;
        b.y = 0f;
        return Vector3.Distance(a, b);
    }

    // Picks the free spot that is farthest from everything already placed
    private bool TryFindTargetPosition(out Vector3 result, out float nearestDistance)
    {
        result = Vector3.zero;
        nearestDistance = 0f;

        GetSpawnBounds(out float minX, out float maxX, out float minZ, out float maxZ);

        // If the map is crowded, retry with progressively smaller clearance before giving up
        // The final 0 pass ignores overlap entirely but still spreads targets across the area
        float[] radiusScales = { 1f, 0.6f, 0.3f, 0f };
        lastPlacementIgnoredOverlap = false;

        foreach (float scale in radiusScales)
        {
            bool found = false;
            float bestScore = -1f;
            Vector3 bestPos = Vector3.zero;

            for (int c = 0; c < candidatesPerTarget; c++)
            {
                float rx = Random.Range(minX, maxX);
                float rz = Random.Range(minZ, maxZ);

                Vector3 floorPoint = GetFloorPoint(rx, rz, out Collider floorCollider);

                if (scale > 0f && !IsPositionFree(floorPoint, floorCollider, clearRadius * scale, 0f, true)) continue;

                Vector3 candidate = floorPoint; // floor surface point; the target is lifted onto it after spawning

                float nearest = float.MaxValue;
                foreach (Vector3 p in occupiedPositions)
                {
                    nearest = Mathf.Min(nearest, FlatDistance(candidate, p));
                }

                if (nearest > bestScore)
                {
                    bestScore = nearest;
                    bestPos = candidate;
                    found = true;
                }
            }

            if (found)
            {
                lastPlacementIgnoredOverlap = (scale <= 0f);
                result = bestPos;
                nearestDistance = bestScore;
                return true;
            }
        }

        return false;
    }

    private void SpawnTargetsRandomlyInsideSquare(int count, float minDistance)
    {
        if (targetPrefab == null) return;
        if (mainCamera == null) mainCamera = Camera.main;

        for (int i = 0; i < count; i++)
        {
            Vector3 spawnPos;

            if (TryFindTargetPosition(out spawnPos, out float nearestDistance))
            {
                if (lastPlacementIgnoredOverlap)
                {
                    Debug.LogWarning($"Target {i + 1}: no free spot found, placed without overlap check. Last thing blocking spawns: '{lastBlockerName}'. " +
                                     "Lower Clear Radius, enlarge the Spawn Area, or fix that object's collider.");
                }

                if (nearestDistance < minDistance)
                {
                    Debug.LogWarning($"Target {i + 1}: could not keep {minDistance}m spacing. Enlarge the spawn area or lower minDistanceBetweenTargets.");
                }
            }
            else
            {
                // No free spot at all: place at the area center so the level is still playable
                GetSpawnBounds(out float minX, out float maxX, out float minZ, out float maxZ);
                spawnPos = GetFloorPoint((minX + maxX) / 2f, (minZ + maxZ) / 2f, out _);
                Debug.LogWarning($"Target {i + 1}: no free spot found. Enlarge the Spawn Area or lower Clear Radius.");
            }

            GameObject targetObj = Instantiate(targetPrefab, spawnPos, Quaternion.identity);
            SnapBottomToFloor(targetObj, spawnPos.y);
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