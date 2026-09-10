using System.Collections.Generic;
using UnityEngine;

public class TargetSpawner : MonoBehaviour
{
    [Header("Spawner Setup")]
    [SerializeField] private GameObject targetJolenPrefab;
    [SerializeField] private Transform playerBall;
    [SerializeField] private Camera mainCamera;
    [SerializeField] private int targetCount = 5;

    [Header("Map Spawn Bounds")]
    [SerializeField] private Vector2 mapMinBounds = new Vector2(-8f, -8f); // X Min, Z Min
    [SerializeField] private Vector2 mapMaxBounds = new Vector2(8f, 8f);   // X Max, Z Max
    [SerializeField] private float spawnHeight = 0.2f;
    [SerializeField] private float minDistanceFromPlayer = 2.5f;

    private readonly List<GameObject> activeTargets = new List<GameObject>();

    private void Start()
    {
        if (mainCamera == null) mainCamera = Camera.main;
        SpawnAllTargets();
    }

    public void SpawnAllTargets()
    {
        ClearTargets();

        for (int i = 0; i < targetCount; i++)
        {
            Vector3 randomPos = GetValidSpawnPosition();
            GameObject targetObj = Instantiate(targetJolenPrefab, randomPos, Quaternion.identity, transform);

            if (targetObj.TryGetComponent<TargetJolen>(out var targetScript))
            {
                targetScript.SetupTarget(playerBall, mainCamera);
            }

            activeTargets.Add(targetObj);
        }
    }

    private Vector3 GetValidSpawnPosition()
    {
        Vector3 spawnPos = Vector3.zero;
        int attempts = 0;

        while (attempts < 50)
        {
            float randomX = Random.Range(mapMinBounds.x, mapMaxBounds.x);
            float randomZ = Random.Range(mapMinBounds.y, mapMaxBounds.y);
            spawnPos = new Vector3(randomX, spawnHeight, randomZ);

            if (playerBall == null || Vector3.Distance(spawnPos, playerBall.position) >= minDistanceFromPlayer)
            {
                break;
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