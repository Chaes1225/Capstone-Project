using UnityEngine;

/// <summary>
/// Fixes a model whose pivot is NOT at its bottom (the soda can hangs below its spawn point).
/// Put this on the ROOT of the target prefab. When the target spawns it is moved so the
/// lowest point of its mesh sits exactly on the spawn point's position.
///
/// If it still looks off, use 'Extra Height Offset' to nudge it up (+) or down (-).
/// </summary>
public class TargetPivotFix : MonoBehaviour
{
    [Tooltip("Extra height in meters added after snapping. Use if the can sinks into or floats above the floor.")]
    [SerializeField] private float extraHeightOffset = 0f;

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

        // Distance from the lowest point of the mesh up to the pivot. The model's bottom is moved onto the spawn point.
        float bottomToPivot = transform.position.y - bounds.min.y;
        Vector3 pos = transform.position;
        pos.y += bottomToPivot + extraHeightOffset;
        transform.position = pos;
    }
}