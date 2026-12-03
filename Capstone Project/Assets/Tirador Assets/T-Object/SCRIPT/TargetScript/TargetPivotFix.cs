using UnityEngine;

/// <summary>
/// Fixes a model whose pivot is NOT at the middle of its bottom (the soda can hangs below and beside its spawn point).
/// Put this on the ROOT of the target prefab. When the target spawns it is moved so that
///   - the CENTER of its mesh is above the spawn point (left/right and front/back), and
///   - the LOWEST point of its mesh sits exactly on the spawn point's height.
///
/// 'Extra Height Offset' nudges it up (+) or down (-) after that.
/// </summary>
public class TargetPivotFix : MonoBehaviour
{
    [Tooltip("Extra height in meters added after snapping. Use if the can sinks into or floats above the floor.")]
    [SerializeField] private float extraHeightOffset = 0f;

    [Tooltip("Also center the mesh sideways on the spawn point (the can's pivot is off to one side too).")]
    [SerializeField] private bool centerHorizontally = true;

    private void Awake()
    {
        Renderer[] renderers = GetComponentsInChildren<Renderer>();
        bool found = false;
        Bounds bounds = new Bounds(transform.position, Vector3.zero);

        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer r = renderers[i];
            if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;

            if (!found)
            {
                bounds = r.bounds;
                found = true;
            }
            else
            {
                bounds.Encapsulate(r.bounds);
            }
        }

        if (!found) return;

        Vector3 spawnPoint = transform.position;

        Vector3 delta = Vector3.zero;
        delta.y = (spawnPoint.y - bounds.min.y) + extraHeightOffset;
        if (centerHorizontally)
        {
            delta.x = spawnPoint.x - bounds.center.x;
            delta.z = spawnPoint.z - bounds.center.z;
        }

        Vector3 newPosition = spawnPoint + delta;
        transform.position = newPosition;

        // Make sure physics and interpolation do not pull the object back to where it was spawned.
        Rigidbody rb = GetComponent<Rigidbody>();
        if (rb != null)
        {
            rb.interpolation = RigidbodyInterpolation.None;
            rb.position = newPosition;
        }
        Physics.SyncTransforms();
    }
}