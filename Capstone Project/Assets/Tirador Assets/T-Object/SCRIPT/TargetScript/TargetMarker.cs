using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Visual cue that tells the player "THIS is a target". Put it on the ROOT of every target prefab
/// (soda can, rail target, pendulum target...). Do NOT put it on the friendly targets.
///
/// What the player sees (same ideas as Zelda lock-on, Overwatch outlines, Sims plumbob, Wii Sports archery):
///   1. A bobbing, pulsing arrow floating above the target.
///   2. A blinking red outline around the entire silhouette of the target.
///
/// Everything is drawn from code (no art needed), and it works in both the Built-in and the URP pipeline.
/// The markers are not children of the target, so the target's own scale and rotation never distort them.
/// </summary>
public class TargetMarker : MonoBehaviour
{
    [Header("Colors")]
    [SerializeField] private Color markerColor = new Color(1f, 0.82f, 0.15f, 1f);
    [Tooltip("Used instead when the target also has a TargetArmor (heavy target).")]
    [SerializeField] private Color armoredColor = new Color(0.45f, 0.75f, 1f, 1f);

    [Header("Arrow")]
    [SerializeField] private bool showArrow = true;
    [Tooltip("Gap in meters between the top of the target and the arrow.")]
    [SerializeField] private float heightAboveTarget = 0.5f;
    [SerializeField] private float bobHeight = 0.25f;
    [SerializeField] private float bobSpeed = 3f;
    [Tooltip("Size of the arrow at close range, in meters.")]
    [SerializeField] private float arrowSize = 0.7f;

    [Header("Keeps It Readable From Far Away")]
    [Tooltip("The marker grows with distance so it stays about the same size on screen. 0 = no growing.")]
    [SerializeField] private float screenSizeFactor = 0.05f;
    [SerializeField] private float maxDistanceScale = 5f;

    [Header("Outline Highlight")]
    [SerializeField] private bool showOutline = true;
    [SerializeField] private Color outlineColor = new Color(1f, 0.15f, 0.15f, 1f);
    [Tooltip("Thickness of the outline in meters at close range.")]
    [SerializeField] private float outlineWidth = 0.03f;
    [Tooltip("How fast the outline blinks (cycles per second). 0 = solid outline with no blink.")]
    [SerializeField] private float outlineBlinkSpeed = 4f;
    [Tooltip("Minimum opacity during a blink (0 = fully disappears, 0.2 = faint ghost).")]
    [Range(0f, 1f)]
    [SerializeField] private float outlineMinAlpha = 0.05f;

    [Header("When The Target Appears")]
    [Tooltip("For this many seconds the highlight blinks faster so the player spots the new target.")]
    [SerializeField] private float spawnPingSeconds = 2.5f;
    [SerializeField] private AudioClip spawnSound;

    [Header("Walls")]
    [Tooltip("ON: the marker is visible through walls (shows hidden targets). OFF: walls hide it, like the target itself.")]
    [SerializeField] private bool visibleThroughWalls = false;

    private struct OutlineEntry
    {
        public GameObject obj;
        public Transform targetTransform;
        public Bounds localBounds;
        public bool isReadableMesh;
        public Mesh baseExtrudedMesh;
        public Vector3[] baseVertices;
        public Vector3[] smoothDirs;
    }

    private Renderer[] renderers;
    private bool hasBounds;

    private Transform markerRoot;
    private SpriteRenderer arrowFill;
    private SpriteRenderer arrowShadow;

    private readonly List<OutlineEntry> outlines = new List<OutlineEntry>();
    private readonly List<Mesh> generatedOutlineMeshes = new List<Mesh>();
    private Material outlineMaterial;

    private float bobPhase;
    private float age;
    private Camera cam;
    private Color activeColor;
    private float lastAppliedOutlineWidth = -1f;

    private static Sprite arrowSprite;
    private static Material alwaysVisibleMaterial;

    private void Start()
    {
        CollectRenderers();

        activeColor = (GetComponent<TargetArmor>() != null) ? armoredColor : markerColor;
        bobPhase = Random.value * 6.28f;

        BuildMarkers();

        if (spawnSound != null)
        {
            AudioSource.PlayClipAtPoint(spawnSound, transform.position);
        }
    }

    private void OnDestroy()
    {
        if (markerRoot != null) Destroy(markerRoot.gameObject);

        for (int i = 0; i < outlines.Count; i++)
        {
            if (outlines[i].obj != null) Destroy(outlines[i].obj);
        }

        for (int i = 0; i < generatedOutlineMeshes.Count; i++)
        {
            if (generatedOutlineMeshes[i] != null) Destroy(generatedOutlineMeshes[i]);
        }

        if (outlineMaterial != null) Destroy(outlineMaterial);
    }

    private void CollectRenderers()
    {
        Renderer[] all = GetComponentsInChildren<Renderer>();
        List<Renderer> list = new List<Renderer>();

        for (int i = 0; i < all.Length; i++)
        {
            Renderer r = all[i];
            if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
            list.Add(r);
        }
        renderers = list.ToArray();
    }

    private Bounds GetBounds()
    {
        Bounds b = new Bounds(transform.position, Vector3.zero);
        bool first = true;

        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] == null) continue;
            if (first) { b = renderers[i].bounds; first = false; }
            else b.Encapsulate(renderers[i].bounds);
        }

        hasBounds = !first;
        return b;
    }

    // ------------------------------------------------------------
    // Building the markers
    // ------------------------------------------------------------
    private void BuildMarkers()
    {
        EnsureSprites();

        GameObject root = new GameObject("TargetMarker_" + gameObject.name);
        markerRoot = root.transform;

        if (showArrow)
        {
            arrowShadow = CreateSprite("ArrowShadow", arrowSprite, 100);
            arrowShadow.color = new Color(0f, 0f, 0f, 0.55f);

            arrowFill = CreateSprite("ArrowFill", arrowSprite, 101);
            arrowFill.color = activeColor;
        }

        if (showOutline)
        {
            BuildOutlines();
        }
    }

    private void BuildOutlines()
    {
        Shader shader = Shader.Find("Hidden/Internal-Colored");
        if (shader == null) shader = Shader.Find("Unlit/Color");

        outlineMaterial = new Material(shader);
        outlineMaterial.color = outlineColor;
        if (outlineMaterial.HasProperty("_Color")) outlineMaterial.SetColor("_Color", outlineColor);

        // Enable standard alpha blending so blinking (alpha fade) works cleanly
        if (outlineMaterial.HasProperty("_SrcBlend"))
            outlineMaterial.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
        if (outlineMaterial.HasProperty("_DstBlend"))
            outlineMaterial.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);

        // Cull FRONT faces so ONLY the expanded outer silhouette rim renders around the target
        if (outlineMaterial.HasProperty("_Cull"))
            outlineMaterial.SetInt("_Cull", (int)CullMode.Front);

        if (outlineMaterial.HasProperty("_ZTest"))
            outlineMaterial.SetInt("_ZTest", (int)(visibleThroughWalls ? CompareFunction.Always : CompareFunction.LessEqual));

        if (outlineMaterial.HasProperty("_ZWrite"))
            outlineMaterial.SetInt("_ZWrite", 0);

        outlineMaterial.renderQueue = visibleThroughWalls ? 4000 : 3000;

        // Static meshes (MeshFilter + MeshRenderer)
        MeshFilter[] meshFilters = GetComponentsInChildren<MeshFilter>();
        for (int i = 0; i < meshFilters.Length; i++)
        {
            MeshFilter mf = meshFilters[i];
            MeshRenderer mr = mf.GetComponent<MeshRenderer>();
            if (mr == null || mf.sharedMesh == null) continue;

            GameObject go = new GameObject("TargetOutline_" + mf.gameObject.name);
            go.transform.SetParent(mf.transform, false);
            go.layer = mf.gameObject.layer;

            MeshFilter outMf = go.AddComponent<MeshFilter>();
            OutlineEntry entry = new OutlineEntry
            {
                obj = go,
                targetTransform = mf.transform,
                localBounds = mf.sharedMesh.bounds,
                isReadableMesh = mf.sharedMesh.isReadable
            };

            if (mf.sharedMesh.isReadable)
            {
                PrepareExtrudedMesh(mf.sharedMesh, out entry);
                outMf.sharedMesh = entry.baseExtrudedMesh;
            }
            else
            {
                outMf.sharedMesh = mf.sharedMesh;
            }

            MeshRenderer outMr = go.AddComponent<MeshRenderer>();
            outMr.sharedMaterial = outlineMaterial;
            outMr.shadowCastingMode = ShadowCastingMode.Off;
            outMr.receiveShadows = false;

            outlines.Add(entry);
        }

        // Animated meshes (SkinnedMeshRenderer)
        SkinnedMeshRenderer[] skinnedRenderers = GetComponentsInChildren<SkinnedMeshRenderer>();
        for (int i = 0; i < skinnedRenderers.Length; i++)
        {
            SkinnedMeshRenderer smr = skinnedRenderers[i];
            if (smr.sharedMesh == null) continue;

            GameObject go = new GameObject("TargetOutline_" + smr.gameObject.name);
            go.transform.SetParent(smr.transform, false);
            go.layer = smr.gameObject.layer;

            SkinnedMeshRenderer outSmr = go.AddComponent<SkinnedMeshRenderer>();
            outSmr.bones = smr.bones;
            outSmr.rootBone = smr.rootBone;

            OutlineEntry entry = new OutlineEntry
            {
                obj = go,
                targetTransform = smr.transform,
                localBounds = smr.sharedMesh.bounds,
                isReadableMesh = smr.sharedMesh.isReadable
            };

            if (smr.sharedMesh.isReadable)
            {
                PrepareExtrudedMesh(smr.sharedMesh, out entry);
                outSmr.sharedMesh = entry.baseExtrudedMesh;
            }
            else
            {
                outSmr.sharedMesh = smr.sharedMesh;
            }

            outSmr.sharedMaterial = outlineMaterial;
            outSmr.shadowCastingMode = ShadowCastingMode.Off;
            outSmr.receiveShadows = false;

            outlines.Add(entry);
        }

        UpdateOutlineThickness(outlineWidth);
    }

    private void PrepareExtrudedMesh(Mesh source, out OutlineEntry entry)
    {
        Mesh mesh = Instantiate(source);
        mesh.name = source.name + "_Outline";
        generatedOutlineMeshes.Add(mesh);

        Vector3[] vertices = mesh.vertices;
        Vector3[] normals = mesh.normals;
        Vector3 center = mesh.bounds.center;

        if (normals == null || normals.Length != vertices.Length)
        {
            mesh.RecalculateNormals();
            normals = mesh.normals;
        }

        // Average normals for vertices sharing the same position so top, bottom, and side caps stay connected
        Dictionary<Vector3, Vector3> smoothNormals = new Dictionary<Vector3, Vector3>(vertices.Length);
        for (int i = 0; i < vertices.Length; i++)
        {
            Vector3 key = new Vector3(
                Mathf.Round(vertices[i].x * 10000f),
                Mathf.Round(vertices[i].y * 10000f),
                Mathf.Round(vertices[i].z * 10000f)
            );

            if (smoothNormals.TryGetValue(key, out Vector3 accum))
                smoothNormals[key] = accum + normals[i];
            else
                smoothNormals[key] = normals[i];
        }

        Vector3[] dirs = new Vector3[vertices.Length];
        for (int i = 0; i < vertices.Length; i++)
        {
            Vector3 key = new Vector3(
                Mathf.Round(vertices[i].x * 10000f),
                Mathf.Round(vertices[i].y * 10000f),
                Mathf.Round(vertices[i].z * 10000f)
            );

            Vector3 radialDir = (vertices[i] - center).normalized;
            Vector3 smoothDir = smoothNormals[key].normalized;
            if (smoothDir.sqrMagnitude < 0.001f) smoothDir = normals[i];

            // Blend smoothed surface normal with radial outward direction so flat top/bottom faces also expand cleanly
            dirs[i] = (smoothDir + radialDir * 0.35f).normalized;
        }

        entry = new OutlineEntry
        {
            baseExtrudedMesh = mesh,
            baseVertices = vertices,
            smoothDirs = dirs,
            localBounds = source.bounds,
            isReadableMesh = true
        };
    }

    private void UpdateOutlineThickness(float effectiveWidth)
    {
        if (Mathf.Abs(effectiveWidth - lastAppliedOutlineWidth) < 0.0005f) return;
        lastAppliedOutlineWidth = effectiveWidth;

        for (int i = 0; i < outlines.Count; i++)
        {
            OutlineEntry entry = outlines[i];
            if (entry.obj == null || entry.targetTransform == null) continue;

            Vector3 lossy = entry.targetTransform.lossyScale;
            float absX = Mathf.Max(0.0001f, Mathf.Abs(lossy.x));
            float absY = Mathf.Max(0.0001f, Mathf.Abs(lossy.y));
            float absZ = Mathf.Max(0.0001f, Mathf.Abs(lossy.z));

            if (entry.isReadableMesh && entry.baseExtrudedMesh != null)
            {
                // Compensate per-axis so non-uniformly scaled objects (like stretched cans) get equal top, bottom, and side thickness
                Vector3[] extruded = new Vector3[entry.baseVertices.Length];
                for (int v = 0; v < extruded.Length; v++)
                {
                    Vector3 d = entry.smoothDirs[v];
                    Vector3 offset = new Vector3(
                        (d.x * effectiveWidth) / absX,
                        (d.y * effectiveWidth) / absY,
                        (d.z * effectiveWidth) / absZ
                    );
                    extruded[v] = entry.baseVertices[v] + offset;
                }
                entry.baseExtrudedMesh.vertices = extruded;
                entry.baseExtrudedMesh.RecalculateBounds();
            }
            else
            {
                // Non-readable FBX fallback: uniform world-meter expansion on all 3 axes (X, Y, Z) around the mesh's bounds center
                Vector3 size = entry.localBounds.size;
                float worldX = Mathf.Max(0.001f, size.x * absX);
                float worldY = Mathf.Max(0.001f, size.y * absY);
                float worldZ = Mathf.Max(0.001f, size.z * absZ);

                // Use the smallest world dimension as a baseline so thin axes don't collapse and top/bottom caps match the sides
                Vector3 scaleFactor = new Vector3(
                    (worldX + effectiveWidth * 2f) / worldX,
                    (worldY + effectiveWidth * 2f) / worldY,
                    (worldZ + effectiveWidth * 2f) / worldZ
                );

                entry.obj.transform.localScale = scaleFactor;
                entry.obj.transform.localPosition = entry.localBounds.center - Vector3.Scale(entry.localBounds.center, scaleFactor);
            }
        }
    }

    private SpriteRenderer CreateSprite(string objectName, Sprite sprite, int order)
    {
        GameObject go = new GameObject(objectName);
        go.transform.SetParent(markerRoot, false);

        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sortingOrder = order;

        if (visibleThroughWalls)
        {
            sr.sharedMaterial = GetAlwaysVisibleMaterial();
        }

        return sr;
    }

    private static Material GetAlwaysVisibleMaterial()
    {
        if (alwaysVisibleMaterial == null)
        {
            // "UI/Default" has a depth-test setting we can switch to "Always", so the sprite is never hidden by walls.
            Shader shader = Shader.Find("UI/Default");
            alwaysVisibleMaterial = new Material(shader);
            alwaysVisibleMaterial.SetInt("unity_GUIZTestMode", (int)CompareFunction.Always);
            alwaysVisibleMaterial.renderQueue = 4000;
        }
        return alwaysVisibleMaterial;
    }

    // ------------------------------------------------------------
    // Every frame
    // ------------------------------------------------------------
    private void LateUpdate()
    {
        if (markerRoot == null) return;

        if (cam == null) cam = Camera.main;
        if (cam == null) return;

        Bounds b = GetBounds();
        if (!hasBounds) return;

        age += Time.deltaTime;

        Vector3 center = b.center;
        float distance = Vector3.Distance(cam.transform.position, center);
        float distanceScale = Mathf.Clamp(distance * screenSizeFactor, 1f, Mathf.Max(1f, maxDistanceScale));
        if (screenSizeFactor <= 0f) distanceScale = 1f;

        Quaternion faceCamera = cam.transform.rotation;
        bool pinging = age < spawnPingSeconds;

        // ---- Arrow ----
        if (showArrow && arrowFill != null)
        {
            float bob = Mathf.Sin((Time.time + bobPhase) * bobSpeed) * bobHeight * distanceScale;
            float size = arrowSize * distanceScale;

            // A quick "pop" when the target appears
            if (age < 0.35f) size *= Mathf.Lerp(0.2f, 1f, EaseOutBack(age / 0.35f));

            Vector3 arrowPos = new Vector3(center.x, b.max.y + heightAboveTarget * distanceScale + size * 0.5f + bob, center.z);

            arrowFill.transform.SetPositionAndRotation(arrowPos, faceCamera);
            arrowFill.transform.localScale = Vector3.one * size;

            arrowShadow.transform.SetPositionAndRotation(arrowPos, faceCamera);
            arrowShadow.transform.localScale = Vector3.one * size * 1.28f;

            // Soft pulse between the color and white, faster right after the target spawns
            float pulseSpeed = pinging ? 9f : 4f;
            float pulse = (Mathf.Sin(Time.time * pulseSpeed) + 1f) * 0.5f;
            Color c = Color.Lerp(activeColor, Color.white, pulse * 0.45f);
            arrowFill.color = c;
        }

        // ---- Blinking Outline Highlight ----
        if (outlineMaterial != null)
        {
            for (int i = 0; i < outlines.Count; i++)
            {
                if (outlines[i].obj != null && outlines[i].obj.activeSelf != showOutline)
                    outlines[i].obj.SetActive(showOutline);
            }

            if (showOutline)
            {
                // Scale outline thickness slightly with camera distance so it stays visible from afar
                float scaledWidth = outlineWidth * Mathf.Lerp(1f, distanceScale, 0.5f);
                UpdateOutlineThickness(scaledWidth);

                // Blinking wave: faster blink when target first appears, steady blink afterward
                float speed = pinging ? outlineBlinkSpeed * 2f : outlineBlinkSpeed;
                float blink = speed > 0f ? (Mathf.Sin((Time.time + bobPhase) * speed * Mathf.PI) + 1f) * 0.5f : 1f;

                Color c = Color.Lerp(outlineColor, Color.white, blink * 0.25f);
                c.a = Mathf.Lerp(outlineMinAlpha, outlineColor.a, blink);

                outlineMaterial.color = c;
                if (outlineMaterial.HasProperty("_Color")) outlineMaterial.SetColor("_Color", c);
            }
        }
    }

    private static float EaseOutBack(float x)
    {
        x = Mathf.Clamp01(x);
        const float c1 = 1.70158f;
        const float c3 = c1 + 1f;
        return 1f + c3 * Mathf.Pow(x - 1f, 3f) + c1 * Mathf.Pow(x - 1f, 2f);
    }

    // ------------------------------------------------------------
    // Sprites drawn from code
    // ------------------------------------------------------------
    private static void EnsureSprites()
    {
        if (arrowSprite == null) arrowSprite = MakeArrowSprite();
    }

    // A rounded triangle pointing DOWN, 1 x 1 unit.
    private static Sprite MakeArrowSprite()
    {
        const int size = 128;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;

        Vector2 a = new Vector2(0.12f, 0.80f);
        Vector2 b = new Vector2(0.88f, 0.80f);
        Vector2 c = new Vector2(0.50f, 0.12f);

        Color[] pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                Vector2 p = new Vector2((x + 0.5f) / size, (y + 0.5f) / size);

                float d = Mathf.Min(EdgeDistance(p, a, b), Mathf.Min(EdgeDistance(p, b, c), EdgeDistance(p, c, a)));
                float alpha = Mathf.Clamp01(d / 0.02f);
                pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
            }
        }

        tex.SetPixels(pixels);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
    }

    // Distance from a point to an edge line, positive on the inside of a triangle wound a -> b -> c.
    private static float EdgeDistance(Vector2 p, Vector2 e0, Vector2 e1)
    {
        Vector2 edge = e1 - e0;
        float cross = edge.x * (p.y - e0.y) - edge.y * (p.x - e0.x);
        // The triangle above is wound clockwise, so the inside is on the negative side of the cross product.
        return -cross / edge.magnitude;
    }
}