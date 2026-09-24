using System.Collections.Generic;
using UnityEngine;

public class TargetSpawner : MonoBehaviour
{
    [Header("Spawner Setup")]
    [SerializeField] private GameObject targetJolenPrefab;
    [SerializeField] private Transform playerBall;
    [SerializeField] private Camera mainCamera;

    [Header("Ground Reference (I-drag ang Ground dito)")]
    [SerializeField] private Collider groundCollider; // I-drag ang iyong Ground GameObject dito
    [SerializeField] private float spawnHeightOffset = 0.35f; // Taas sa ibabaw ng sahig
    [SerializeField] private float edgePadding = 2.0f; // Layong puwang mula sa bangin/gilid ng sahig

    [Header("Wave Sizing")]
    [SerializeField] private int minTargetsPerWave = 3;
    [SerializeField] private int maxTargetsPerWave = 5;

    [Header("Sequence Colors")]
    [SerializeField]
    private Color[] sequenceColors = new Color[]
    {
        Color.red,
        Color.yellow,
        Color.cyan,
        new Color(1f, 0.5f, 0f),
        Color.magenta
    };

    [Header("Clearance / Distances")]
    [SerializeField] private float minDistanceFromPlayer = 4.0f;
    [SerializeField] private float minDistanceBetweenTargets = 3.0f;
    [SerializeField] private LayerMask obstacleLayer; // Layer ng mga puting cylinder

    private readonly List<GameObject> activeTargets = new List<GameObject>();

    private void Start()
    {
        if (mainCamera == null) mainCamera = Camera.main;

        // Kung nakalimutang i-assign sa Inspector, kusang hahanapin ang may tag na "Floor"
        if (groundCollider == null)
        {
            GameObject groundObj = GameObject.FindWithTag("Floor");
            if (groundObj != null) groundCollider = groundObj.GetComponent<Collider>();
        }

        SpawnAllTargets();
    }

    public void SpawnAllTargets()
    {
        ClearTargets();

        int targetCount = Random.Range(minTargetsPerWave, maxTargetsPerWave + 1);

        for (int i = 0; i < targetCount; i++)
        {
            Vector3 randomPos = GetValidSpawnPosition();
            GameObject targetObj = Instantiate(targetJolenPrefab, randomPos, Quaternion.identity, transform);

            Color targetColor = (i < sequenceColors.Length) ? sequenceColors[i] : Random.ColorHSV();
            int orderNumber = i + 1;

            if (targetObj.TryGetComponent<TargetJolen>(out var targetScript))
            {
                targetScript.SetupTarget(playerBall, mainCamera, orderNumber, targetColor);
            }

            activeTargets.Add(targetObj);
        }
    }

    private Vector3 GetValidSpawnPosition()
    {
        Vector3 spawnPos = Vector3.zero;
        int maxAttempts = 150;
        int attempts = 0;

        // Kunin ang tunay na sukat ng sahig mula sa collider nito
        Bounds bounds;
        if (groundCollider != null)
        {
            bounds = groundCollider.bounds;
        }
        else
        {
            // Fallback base sa screenshot mo kung sakaling walang collider
            bounds = new Bounds(new Vector3(0f, 2.5f, 7.24f), new Vector3(36.5f, 1f, 36.5f));
        }

        float minX = bounds.min.x + edgePadding;
        float maxX = bounds.max.x - edgePadding;
        float minZ = bounds.min.z + edgePadding;
        float maxZ = bounds.max.z - edgePadding;
        float surfaceY = bounds.max.y + spawnHeightOffset;

        while (attempts < maxAttempts)
        {
            // Random saan man sa buong lawak ng sahig
            float randomX = Random.Range(minX, maxX);
            float randomZ = Random.Range(minZ, maxZ);
            spawnPos = new Vector3(randomX, surfaceY, randomZ);

            bool isValid = true;

            // 1. Huwag itapat sa mismong tabi ng jolen ng player
            if (playerBall != null && Vector3.Distance(spawnPos, playerBall.position) < minDistanceFromPlayer)
            {
                isValid = false;
            }

            // 2. Kalat at hindi magkakadikit sa ibang targets
            if (isValid)
            {
                foreach (var t in activeTargets)
                {
                    if (t != null && Vector3.Distance(spawnPos, t.transform.position) < minDistanceBetweenTargets)
                    {
                        isValid = false;
                        break;
                    }
                }
            }

            // 3. Huwag ilagay sa loob ng mga puting cylinder (obstacle)
            if (isValid && obstacleLayer != 0)
            {
                if (Physics.CheckSphere(spawnPos, 1.2f, obstacleLayer))
                {
                    isValid = false;
                }
            }

            if (isValid)
            {
                return spawnPos;
            }

            attempts++;
        }

        return spawnPos;
    }

    public void ClearTargets()
    {
        for (int i = activeTargets.Count - 1; i >= 0; i--)
        {
            if (activeTargets[i] != null)
            {
                Destroy(activeTargets[i]);
            }
        }
        activeTargets.Clear();
    }
}