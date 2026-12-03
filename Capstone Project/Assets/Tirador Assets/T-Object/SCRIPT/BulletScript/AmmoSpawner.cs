using UnityEngine;
using UnityEngine.AI; // Required to read the baked NavMesh

public class AmmoSpawner : MonoBehaviour
{
    [Header("Ammo Prefabs")]
    [SerializeField] private GameObject[] ammoPickupPrefabs;

    [Header("Spawn Settings")]
    [SerializeField] private int amountToSpawn = 15;  // Total number of items to scatter
    [SerializeField] private float spawnRadius = 30f; // How far from this Spawner object they can appear

    void Start()
    {
        SpawnRandomAmmo();
    }

    private void SpawnRandomAmmo()
    {
        if (ammoPickupPrefabs.Length == 0) return;

        for (int i = 0; i < amountToSpawn; i++)
        {
            // 1. Pick a random 3D coordinate inside a mathematical sphere
            Vector3 randomPoint = transform.position + Random.insideUnitSphere * spawnRadius;

            // 2. Ask the NavMesh to find the closest valid ground point to that random coordinate
            NavMeshHit hit;
            // The 'out hit' stores the valid ground location. We search within the spawnRadius distance.
            if (NavMesh.SamplePosition(randomPoint, out hit, spawnRadius, NavMesh.AllAreas))
            {
                // 3. Pick a random prefab from your list (Rock, Wood, etc.)
                int randomIndex = Random.Range(0, ammoPickupPrefabs.Length);
                GameObject ammoToSpawn = ammoPickupPrefabs[randomIndex];

                // 4. Spawn the item at the exact coordinates provided by the baked map
                Instantiate(ammoToSpawn, hit.position, Quaternion.identity);
            }
        }
    }

    // Call this to wipe remaining unpicked ammo and spawn a fresh random batch
    public void RespawnAllAmmo()
    {
        // 1. Find all remaining ammo on the map using the tag
        GameObject[] remainingAmmo = GameObject.FindGameObjectsWithTag("Ammo");

        // 2. Delete them
        foreach (GameObject ammo in remainingAmmo)
        {
            Destroy(ammo);
        }

        // 3. Scatter a new batch
        SpawnRandomAmmo();
    }

    // This draws a visual red sphere in the Unity Editor so you can easily see the spawn area size!
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, spawnRadius);
    }
}