using UnityEngine;

[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class JolenCenterHoleArena : MonoBehaviour
{
    [Header("Hole Position & Dimensions")]
    [Tooltip("Optional: drag TargetCircle here to center the hole on it. Leave empty to use this object's center.")]
    [SerializeField] private Transform holeCenterTarget;
    [SerializeField] private Vector3 localHoleOffset = Vector3.zero;
    [SerializeField] private float holeRadius = 1.15f;
    [SerializeField] private float holeDepth = 0.28f;

    [Header("Arena Size & Mesh Resolution")]
    [Tooltip("Auto-detects size from existing BoxCollider/MeshRenderer if enabled.")]
    [SerializeField] private bool autoDetectSize = true;
    [SerializeField] private Vector2 manualSize = new Vector2(12f, 18f);
    [Range(24, 160)]
    [SerializeField] private int gridResolutionX = 80;
    [Range(24, 160)]
    [SerializeField] private int gridResolutionZ = 100;

    [Header("Hole Detection Trigger")]
    [SerializeField] private bool createHoleTrigger = true;
    [SerializeField] private float triggerRadiusMultiplier = 0.65f;

    public Vector3 WorldHoleCenter
    {
        get
        {
            if (holeCenterTarget != null)
            {
                return new Vector3(holeCenterTarget.position.x, transform.position.y, holeCenterTarget.position.z);
            }
            return transform.TransformPoint(localHoleOffset);
        }
    }

    public float HoleRadius => holeRadius;
    public float HoleDepth => holeDepth;

    private void Awake()
    {
        BuildConcaveGroundMesh();
    }

    [ContextMenu("Rebuild Concave Ground Mesh")]
    public void BuildConcaveGroundMesh()
    {
        MeshFilter meshFilter = GetComponent<MeshFilter>();
        MeshRenderer meshRenderer = GetComponent<MeshRenderer>();

        Vector2 size = manualSize;
        PhysicMaterial preservedPhysMat = null;

        BoxCollider oldBox = GetComponent<BoxCollider>();
        if (oldBox != null)
        {
            preservedPhysMat = oldBox.sharedMaterial;
            if (autoDetectSize)
            {
                size = new Vector2(
                    Mathf.Abs(oldBox.size.x * transform.lossyScale.x),
                    Mathf.Abs(oldBox.size.z * transform.lossyScale.z));
            }
            oldBox.enabled = false;
        }
        else if (autoDetectSize && meshFilter.sharedMesh != null)
        {
            Bounds b = meshFilter.sharedMesh.bounds;
            size = new Vector2(
                Mathf.Abs(b.size.x * transform.lossyScale.x),
                Mathf.Abs(b.size.z * transform.lossyScale.z));
        }

        if (size.x < 1f) size.x = 12f;
        if (size.y < 1f) size.y = 18f;

        Vector3 holeWorld = WorldHoleCenter;
        float surfaceY = transform.position.y;

        int vertCountX = gridResolutionX + 1;
        int vertCountZ = gridResolutionZ + 1;
        Vector3[] vertices = new Vector3[vertCountX * vertCountZ];
        Vector2[] uvs = new Vector2[vertices.Length];
        int[] triangles = new int[gridResolutionX * gridResolutionZ * 6];

        float halfW = size.x * 0.5f;
        float halfL = size.y * 0.5f;

        for (int z = 0; z < vertCountZ; z++)
        {
            float tz = (float)z / gridResolutionZ;
            float worldZ = Mathf.Lerp(-halfL, halfL, tz) + transform.position.z;

            for (int x = 0; x < vertCountX; x++)
            {
                float tx = (float)x / gridResolutionX;
                float worldX = Mathf.Lerp(-halfW, halfW, tx) + transform.position.x;

                float dx = worldX - holeWorld.x;
                float dz = worldZ - holeWorld.z;
                float dist = Mathf.Sqrt(dx * dx + dz * dz);

                float yOffset = 0f;
                if (dist < holeRadius && holeRadius > 0.001f)
                {
                    // Smooth cosine bowl so marbles roll in without catching on a sharp rim
                    float normalized = dist / holeRadius;
                    yOffset = -holeDepth * 0.5f * (1f + Mathf.Cos(Mathf.PI * normalized));
                }

                Vector3 worldPos = new Vector3(worldX, surfaceY + yOffset, worldZ);
                int idx = z * vertCountX + x;
                vertices[idx] = transform.InverseTransformPoint(worldPos);
                uvs[idx] = new Vector2(tx, tz);
            }
        }

        int triIndex = 0;
        for (int z = 0; z < gridResolutionZ; z++)
        {
            for (int x = 0; x < gridResolutionX; x++)
            {
                int bottomLeft = z * vertCountX + x;
                int bottomRight = bottomLeft + 1;
                int topLeft = (z + 1) * vertCountX + x;
                int topRight = topLeft + 1;

                triangles[triIndex++] = bottomLeft;
                triangles[triIndex++] = topLeft;
                triangles[triIndex++] = bottomRight;

                triangles[triIndex++] = bottomRight;
                triangles[triIndex++] = topLeft;
                triangles[triIndex++] = topRight;
            }
        }

        Mesh arenaMesh = new Mesh { name = "ConcaveJolenGround" };
        if (vertices.Length > 65000)
        {
            arenaMesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        }

        arenaMesh.vertices = vertices;
        arenaMesh.uv = uvs;
        arenaMesh.triangles = triangles;
        arenaMesh.RecalculateNormals();
        arenaMesh.RecalculateBounds();

        meshFilter.sharedMesh = arenaMesh;

        MeshCollider meshCollider = GetComponent<MeshCollider>();
        if (meshCollider == null)
        {
            meshCollider = gameObject.AddComponent<MeshCollider>();
        }
        meshCollider.convex = false;
        meshCollider.sharedMesh = null;
        meshCollider.sharedMesh = arenaMesh;
        if (preservedPhysMat != null)
        {
            meshCollider.sharedMaterial = preservedPhysMat;
        }

        if (createHoleTrigger)
        {
            SetupHoleTrigger(holeWorld, surfaceY);
        }
    }

    private void SetupHoleTrigger(Vector3 holeWorld, float surfaceY)
    {
        Transform existing = transform.Find("CenterHolePitTrigger");
        GameObject triggerObj = existing != null ? existing.gameObject : new GameObject("CenterHolePitTrigger");
        triggerObj.transform.SetParent(transform, true);
        triggerObj.transform.position = new Vector3(holeWorld.x, surfaceY - holeDepth * 0.5f, holeWorld.z);

        SphereCollider sphere = triggerObj.GetComponent<SphereCollider>();
        if (sphere == null) sphere = triggerObj.AddComponent<SphereCollider>();
        sphere.isTrigger = true;
        sphere.radius = Mathf.Max(0.15f, holeRadius * triggerRadiusMultiplier);

        if (triggerObj.GetComponent<JolenHolePitTrigger>() == null)
        {
            triggerObj.AddComponent<JolenHolePitTrigger>();
        }
    }
}

public class JolenHolePitTrigger : MonoBehaviour
{
    public static event System.Action<GameObject> OnJolenEnteredPit;

    private void OnTriggerEnter(Collider other)
    {
        if (other.GetComponentInParent<TargetJolen>() != null || other.GetComponentInParent<Shoot>() != null)
        {
            OnJolenEnteredPit?.Invoke(other.attachedRigidbody != null ? other.attachedRigidbody.gameObject : other.gameObject);
        }
    }
}