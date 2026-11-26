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

    [Header("UI & Ring References")]
    [SerializeField] private JolenTargetOrderUI targetOrderUI;
    [Tooltip("The ring object on the ground that marks the knock-out circle")]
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
    [Tooltip("Small gap above the floor so the ground itself is not counted as an overlap")]
    [SerializeField] private float groundClearance = 0.08f;
    [Tooltip("Colliders wider than this on BOTH X and Z are treated as ground/floor slabs and ignored")]
    [SerializeField] private float groundColliderMinSize = 8f;
    [Tooltip("Extra gap between the bottom of a jolen and the floor (0 = resting exactly on the floor)")]
    [SerializeField] private float targetYOffset = 0f;

    [Header("Circle Placement")]
    [Tooltip("Extra free space kept around the ring (from rocks, tires, the fence...)")]
    [SerializeField] private float circleEdgeMargin = 0.6f;
    [Tooltip("How tall the checked space above the ring is")]
    [SerializeField] private float circleClearHeight = 1.2f;
    [SerializeField] private int circleSampleAttempts = 80;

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
    private readonly List<Bounds> movingObstacleZones = new List<Bounds>();

    private string lastBlockerName = "";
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

        // ---- Obstacles ----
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

        // ---- Wind ----
        if (JolenWind.Instance != null)
        {
            if (currentData != null)
            {
                JolenWind.Instance.SetupForLevel(currentData.windStrength, currentData.randomizeWindDirection, currentData.fixedWindAngle);
            }
            else
            {
                JolenWind.Instance.Clear();
            }
        }

        int count = (currentData != null) ? Mathf.Max(1, currentData.targetCount) : 3;
        float circleRadius = (currentData != null) ? Mathf.Max(0.5f, currentData.circleRadius) : 2.5f;
        float spacing = (currentData != null) ? currentData.clusterSpacing : 1.2f;
        int heavyCount = (currentData != null) ? Mathf.Clamp(currentData.heavyTargetCount, 0, count) : 0;
        float minShooterDistance = (currentData != null) ? currentData.minDistanceFromShooter : 6f;

        // Tells you exactly which settings this level is really using
        if (currentData == null)
        {
            Debug.LogWarning($"TargetSpawner: Level {levelIndex} has NO valid Level Data (the 'Level Data List' is empty, has empty slots, or the assets have a missing script). " +
                             "Using built-in defaults, so your edits have no effect.");
        }
        else
        {
            Debug.Log($"TargetSpawner: Level {levelIndex} uses '{currentData.name}' (Level Number {currentData.levelNumber}): " +
                      $"{count} targets, {heavyCount} heavy, circle radius {circleRadius}, wind {currentData.windStrength}");

            if (currentData.levelNumber != levelIndex)
            {
                Debug.LogWarning($"TargetSpawner: no asset has Level Number {levelIndex}, so '{currentData.name}' was used instead. " +
                                 "Give each Level Data asset its own Level Number (1 to 5).");
            }
        }

        // ---- Shooter start: middle of the near edge of the area, resting on the floor ----
        GetSpawnBounds(out float sMinX, out float sMaxX, out float sMinZ, out _);
        Vector3 shooterFloor = GetFloorPoint((sMinX + sMaxX) / 2f, sMinZ, out _);

        if (playerShooter != null)
        {
            playerShooter.ResetToFloorPoint(shooterFloor);
        }

        // ---- Ring + jolen cluster ----
        Vector3 circleCenter = FindCircleCenter(circleRadius, minShooterDistance, shooterFloor);

        if (targetCircle != null)
        {
            targetCircle.ShowRing(circleCenter, circleRadius);
        }

        SpawnCluster(circleCenter, circleRadius, count, heavyCount, spacing);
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

            // Checks the whole column from the floor up to the hover height, and counts the player and jolens too
            if (!IsPositionFree(floorPoint, floorCollider, powerUpClearRadius, hoverHeight)) continue;

            position = floorPoint + Vector3.up * hoverHeight;
            return true;
        }

        return false;
    }

    private void OnDrawGizmosSelected()
    {
        GetSpawnBounds(out float minX, out float maxX, out float minZ, out float maxZ);
        Gizmos.color = Color.green;
        Vector3 center = new Vector3((minX + maxX) / 2f, groundFloorY, (minZ + maxZ) / 2f);
        Gizmos.DrawWireCube(center, new Vector3(maxX - minX, 0.2f, maxZ - minZ));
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
                             "Things will bunch together. Enlarge the Spawn Area Collider or lower Fence Padding.");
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

    // Is this collider a real obstacle (and not the floor, the spawn box or a huge ground slab)?
    private bool IsBlockingCollider(Collider c, Collider floorCollider)
    {
        if (c == null) return false;
        if (c == floorCollider) return false;
        if (spawnAreaCollider != null && c == spawnAreaCollider) return false;

        // Large flat slabs (grass plane, dirt floor, etc.) are ground, not obstacles
        Vector3 size = c.bounds.size;
        if (size.x > groundColliderMinSize && size.z > groundColliderMinSize) return false;

        return true;
    }

    private bool IsInsideMovingObstacleZone(Vector3 floorPoint, float margin)
    {
        for (int i = 0; i < movingObstacleZones.Count; i++)
        {
            Bounds zone = movingObstacleZones[i];
            zone.Expand(margin * 2f);
            if (zone.Contains(new Vector3(floorPoint.x, zone.center.y, floorPoint.z)))
            {
                lastBlockerName = "moving obstacle path";
                return true;
            }
        }
        return false;
    }

    // True when nothing solid is inside the column above this floor point (used for power-ups)
    private bool IsPositionFree(Vector3 floorPoint, Collider floorCollider, float radius, float height)
    {
        float bottomY = radius + groundClearance;
        float topY = Mathf.Max(bottomY, height);

        Vector3 p0 = floorPoint + Vector3.up * bottomY;
        Vector3 p1 = floorPoint + Vector3.up * topY;

        int count = Physics.OverlapCapsuleNonAlloc(p0, p1, radius, overlapBuffer, overlapLayers, QueryTriggerInteraction.Ignore);

        for (int i = 0; i < count; i++)
        {
            if (IsBlockingCollider(overlapBuffer[i], floorCollider))
            {
                lastBlockerName = overlapBuffer[i].name;
                return false;
            }
        }

        return !IsInsideMovingObstacleZone(floorPoint, radius);
    }

    // True when the whole square area around the ring center is clear of obstacles
    private bool IsAreaFree(Vector3 floorPoint, Collider floorCollider, float halfSize, float height)
    {
        Vector3 center = floorPoint + Vector3.up * (groundClearance + height * 0.5f);
        Vector3 halfExtents = new Vector3(halfSize, height * 0.5f, halfSize);

        int count = Physics.OverlapBoxNonAlloc(center, halfExtents, overlapBuffer, Quaternion.identity, overlapLayers, QueryTriggerInteraction.Ignore);

        for (int i = 0; i < count; i++)
        {
            if (IsBlockingCollider(overlapBuffer[i], floorCollider))
            {
                lastBlockerName = overlapBuffer[i].name;
                return false;
            }
        }

        return !IsInsideMovingObstacleZone(floorPoint, halfSize);
    }

    private static float FlatDistance(Vector3 a, Vector3 b)
    {
        a.y = 0f;
        b.y = 0f;
        return Vector3.Distance(a, b);
    }

    // Random ring position inside the fence: far enough from the shooter and clear of obstacles
    private Vector3 FindCircleCenter(float circleRadius, float minShooterDistance, Vector3 shooterFloor)
    {
        GetSpawnBounds(out float minX, out float maxX, out float minZ, out float maxZ);

        // Keep the whole ring inside the area when it fits
        float loX = minX + circleRadius;
        float hiX = maxX - circleRadius;
        float loZ = minZ + circleRadius;
        float hiZ = maxZ - circleRadius;
        if (loX > hiX) { loX = hiX = (minX + maxX) / 2f; }
        if (loZ > hiZ) { loZ = hiZ = (minZ + maxZ) / 2f; }

        float halfSize = circleRadius + circleEdgeMargin;

        Vector3 fallback = Vector3.zero;
        bool hasFallback = false;

        for (int attempt = 0; attempt < circleSampleAttempts; attempt++)
        {
            float x = Random.Range(loX, hiX);
            float z = Random.Range(loZ, hiZ);

            Vector3 floorPoint = GetFloorPoint(x, z, out Collider floorCollider);

            if (FlatDistance(floorPoint, shooterFloor) < circleRadius + minShooterDistance) continue;

            if (!hasFallback)
            {
                fallback = floorPoint; // first spot that is far enough, even if something is in the way
                hasFallback = true;
            }

            if (IsAreaFree(floorPoint, floorCollider, halfSize, circleClearHeight))
            {
                return floorPoint;
            }
        }

        if (hasFallback)
        {
            Debug.LogWarning($"TargetSpawner: no obstacle-free spot for the ring (last blocker: '{lastBlockerName}'). " +
                             "Lower Circle Edge Margin / circle radius, or enlarge the Spawn Area.");
            return fallback;
        }

        Debug.LogWarning("TargetSpawner: no spot far enough from the shooter. Lower Min Distance From Shooter or enlarge the Spawn Area.");
        return GetFloorPoint((loX + hiX) / 2f, (loZ + hiZ) / 2f, out _);
    }

    private float EstimatePrefabRadius()
    {
        if (targetPrefab == null) return 0.5f;

        MeshFilter mf = targetPrefab.GetComponentInChildren<MeshFilter>();
        if (mf != null && mf.sharedMesh != null)
        {
            Vector3 size = mf.sharedMesh.bounds.size;
            Vector3 scale = mf.transform.lossyScale;
            float diameter = Mathf.Max(size.x * Mathf.Abs(scale.x), size.y * Mathf.Abs(scale.y), size.z * Mathf.Abs(scale.z));
            return Mathf.Max(0.05f, diameter * 0.5f);
        }

        SphereCollider sc = targetPrefab.GetComponentInChildren<SphereCollider>();
        if (sc != null)
        {
            Vector3 s = sc.transform.lossyScale;
            float maxScale = Mathf.Max(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z));
            return Mathf.Max(0.05f, sc.radius * maxScale);
        }

        return 0.5f;
    }

    // A tight but random cluster: close to the center, never closer than minSpacing to another jolen
    private Vector3 PickClusterPosition(Vector3 center, float usableRadius, float minSpacing, List<Vector3> placed)
    {
        float spacing = minSpacing;
        Vector3 bestFallback = center;
        float bestFallbackScore = -1f;

        for (int round = 0; round < 5; round++)
        {
            Vector3 best = center;
            float bestScore = float.MaxValue;
            bool found = false;

            for (int c = 0; c < 60; c++)
            {
                Vector2 offset = Random.insideUnitCircle * usableRadius;
                Vector3 candidate = new Vector3(center.x + offset.x, center.y, center.z + offset.y);

                float nearest = float.MaxValue;
                foreach (Vector3 p in placed)
                {
                    nearest = Mathf.Min(nearest, FlatDistance(candidate, p));
                }

                if (nearest > bestFallbackScore)
                {
                    bestFallbackScore = nearest;
                    bestFallback = candidate;
                }

                if (placed.Count > 0 && nearest < spacing) continue;

                // Closer to the center wins, with some random jitter so it isn't a perfect pattern
                float score = FlatDistance(candidate, center) + Random.Range(0f, minSpacing);
                if (score < bestScore)
                {
                    bestScore = score;
                    best = candidate;
                    found = true;
                }
            }

            if (found) return best;

            spacing *= 0.85f; // crowded: allow a slightly tighter fit and try again
        }

        return bestFallback;
    }

    private void SpawnCluster(Vector3 circleCenter, float circleRadius, int count, int heavyCount, float spacing)
    {
        if (targetPrefab == null) return;
        if (mainCamera == null) mainCamera = Camera.main;

        float jolenRadius = EstimatePrefabRadius() * (heavyCount > 0 ? JolenWeightSettings.HeavyScaleMultiplier : 1f);
        float usableRadius = Mathf.Max(0.1f, circleRadius - jolenRadius - 0.1f);
        float minSpacing = Mathf.Max(spacing, jolenRadius * 2.1f);

        // Randomly choose which jolens are Heavy
        List<int> indices = new List<int>();
        for (int i = 0; i < count; i++) indices.Add(i);
        for (int i = indices.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            int temp = indices[i];
            indices[i] = indices[j];
            indices[j] = temp;
        }

        HashSet<int> heavySet = new HashSet<int>();
        for (int i = 0; i < heavyCount; i++) heavySet.Add(indices[i]);

        List<Vector3> placed = new List<Vector3>();
        List<TargetJolen> spawned = new List<TargetJolen>();
        Transform playerTransform = (playerShooter != null) ? playerShooter.transform : null;

        for (int i = 0; i < count; i++)
        {
            Vector3 flatPos = PickClusterPosition(circleCenter, usableRadius, minSpacing, placed);
            placed.Add(flatPos);

            Vector3 floorPoint = GetFloorPoint(flatPos.x, flatPos.z, out _);

            GameObject targetObj = Instantiate(targetPrefab, floorPoint, Quaternion.identity);
            activeSpawnedObjects.Add(targetObj);

            TargetJolen targetScript = targetObj.GetComponent<TargetJolen>();
            if (targetScript != null)
            {
                JolenWeightClass weight = heavySet.Contains(i) ? JolenWeightClass.Heavy : JolenWeightClass.Normal;
                Color col = targetColors[i % targetColors.Length];

                targetScript.SetupTarget(playerTransform, mainCamera, i + 1, col, weight, circleCenter, circleRadius);
                spawned.Add(targetScript);
            }

            // Size is applied by SetupTarget, so lift it onto the floor afterwards
            SnapBottomToFloor(targetObj, floorPoint.y);

            if (targetScript != null) targetScript.LockHome();
        }

        if (targetOrderUI != null)
        {
            targetOrderUI.SetupJolenDisplay(spawned);
        }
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
}