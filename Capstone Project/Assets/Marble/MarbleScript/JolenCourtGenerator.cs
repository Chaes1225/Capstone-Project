using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer), typeof(MeshCollider))]
public class JolenCourtGenerator : MonoBehaviour
{
    public enum GameMode
    {
        Mode1_BilogTatsing,
        Mode2_TatlongButas
    }

    [Header("Active Game Mode")]
    public GameMode gameMode = GameMode.Mode2_TatlongButas;

    [Header("Court Dimensions (Match Your Fenced Area)")]
    public float courtWidth = 12.64f;
    public float courtLength = 9f;
    [Range(40, 180)] public int segmentsX = 120;
    [Range(40, 200)] public int segmentsZ = 160;

    [Header("Mode 1: Bilog / Tatsing (Circle Knockout)")]
    public Vector2 bilogCenter = Vector2.zero;
    [Tooltip("Radius of the drawn circle on the ground in meters")]
    public float bilogRadius = 1.15f;
    public float bilogRingThickness = 0.055f;
    public Color bilogRingColor = new Color(1f, 0.95f, 0.85f, 0.95f);

    [Header("Mode 2: Tatlong Butas (Three-Hole Course)")]
    [Tooltip("Local X alignment of the 3 holes")]
    public float tatlongLineX = 0f;
    [Tooltip("Local Z position of Hole 1 (closest to Start Line)")]
    public float hole1Z = -1.6f;
    [Tooltip("Distance between Hole 1 -> Hole 2 -> Hole 3 in meters (1.0m to 2.0m)")]
    [Range(0.8f, 2.5f)] public float holeSpacing = 1.6f;
    [Tooltip("Radius of each dug hole in meters")]
    public float tatlongHoleRadius = 0.30f;
    [Tooltip("Physical depth of each hole in meters")]
    [Range(0.05f, 0.50f)] public float tatlongHoleDepth = 0.22f;
    [Tooltip("Lower values (0.55 - 0.75) create steeper walls and a wider flat bottom")]
    [Range(0.4f, 1.2f)] public float holeWallSteepness = 0.65f;
    public float holeRimThickness = 0.045f;
    public bool showHoleTargetRings = true;
    public bool showHoleDepthShadow = true;

    [Header("Start Line & Mano (Pamano) Line")]
    [Tooltip("Z offset from center where players start and shoot")]
    public float startLineZ = -3.4f;
    public Color startLineColor = new Color(0.25f, 0.65f, 1f, 1f);

    [Tooltip("Z offset from center for the Mano / Pamano lag line")]
    public float pamanoLineZ = 3.2f;
    public Color pamanoLineColor = new Color(1f, 0.9f, 0.15f, 1f);

    public float lineWidth = 5.5f;
    public float lineThickness = 0.12f;
    public Material customLineMaterial;

    [Header("Scene View Gizmos")]
    public bool showGizmos = true;
    public bool drawOnlyWhenSelected = false;

    [HideInInspector] public Transform startLineTransform;
    [HideInInspector] public Transform pamanoLineTransform;

    private readonly List<Renderer> holeRingRenderers = new List<Renderer>();
    private Renderer bilogRingRenderer;
    private bool isPamanoLineVisible = true;

    private void Awake()
    {
        RebuildCourtForCurrentMode();
    }

    public void SetGameMode(GameMode newMode)
    {
        gameMode = newMode;
        RebuildCourtForCurrentMode();
    }

    public void SetPamanoLineVisible(bool isVisible)
    {
        isPamanoLineVisible = isVisible;

        if (pamanoLineTransform != null)
        {
            pamanoLineTransform.gameObject.SetActive(isVisible);
        }

        for (int i = 0; i < transform.childCount; i++)
        {
            Transform child = transform.GetChild(i);
            if (child.name == "PamanoLine")
            {
                child.gameObject.SetActive(isVisible);
            }
        }
    }

    [ContextMenu("Rebuild Court Now")]
    public void RebuildCourtForCurrentMode()
    {
        GenerateCourtMesh();
        CreateCourtLines();
        CreateModeVisualMarkers();
    }

    public Vector3 GetBilogWorldCenter()
    {
        return transform.TransformPoint(new Vector3(bilogCenter.x, 0f, bilogCenter.y));
    }

    public Vector2 GetTatlongHoleLocalXZ(int holeIndex)
    {
        int clamped = Mathf.Clamp(holeIndex, 0, 2);
        return new Vector2(tatlongLineX, hole1Z + clamped * holeSpacing);
    }

    public Vector3 GetTatlongHoleWorldPosition(int holeIndex)
    {
        Vector2 localXZ = GetTatlongHoleLocalXZ(holeIndex);
        return transform.TransformPoint(new Vector3(localXZ.x, -tatlongHoleDepth, localXZ.y));
    }

    private float EvaluateHoleDepthAtDistance(float dist)
    {
        if (tatlongHoleRadius <= 0.0001f || dist >= tatlongHoleRadius) return 0f;

        float normalized = Mathf.Clamp01(dist / tatlongHoleRadius);
        float baseBowl = 0.5f * (1f + Mathf.Cos(Mathf.PI * normalized));
        float shapedBowl = Mathf.Pow(baseBowl, holeWallSteepness);
        return -tatlongHoleDepth * shapedBowl;
    }

    public void GenerateCourtMesh()
    {
        Mesh mesh = new Mesh { name = "JolenCourtMesh" };

        int vertCountX = segmentsX + 1;
        int vertCountZ = segmentsZ + 1;
        Vector3[] vertices = new Vector3[vertCountX * vertCountZ];
        Vector2[] uvs = new Vector2[vertices.Length];

        float halfW = courtWidth * 0.5f;
        float halfL = courtLength * 0.5f;

        bool carveHoles = (gameMode == GameMode.Mode2_TatlongButas);
        Vector2[] holes = new Vector2[3];
        if (carveHoles)
        {
            for (int h = 0; h < 3; h++)
            {
                holes[h] = GetTatlongHoleLocalXZ(h);
            }
        }

        for (int z = 0; z < vertCountZ; z++)
        {
            float tz = (float)z / segmentsZ;
            float posZ = Mathf.Lerp(-halfL, halfL, tz);

            for (int x = 0; x < vertCountX; x++)
            {
                float tx = (float)x / segmentsX;
                float posX = Mathf.Lerp(-halfW, halfW, tx);

                float posY = 0f;
                if (carveHoles)
                {
                    for (int h = 0; h < 3; h++)
                    {
                        float dx = posX - holes[h].x;
                        float dz = posZ - holes[h].y;
                        float dist = Mathf.Sqrt(dx * dx + dz * dz);

                        if (dist < tatlongHoleRadius)
                        {
                            float holeY = EvaluateHoleDepthAtDistance(dist);
                            posY = Mathf.Min(posY, holeY);
                        }
                    }
                }

                int index = z * vertCountX + x;
                vertices[index] = new Vector3(posX, posY, posZ);
                uvs[index] = new Vector2(tx, tz);
            }
        }

        int[] triangles = new int[segmentsX * segmentsZ * 6];
        int triIndex = 0;
        for (int z = 0; z < segmentsZ; z++)
        {
            for (int x = 0; x < segmentsX; x++)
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

        mesh.vertices = vertices;
        mesh.uv = uvs;
        mesh.triangles = triangles;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();

        GetComponent<MeshFilter>().sharedMesh = mesh;

        MeshCollider col = GetComponent<MeshCollider>();
        col.sharedMesh = null;
        col.sharedMesh = mesh;
    }

    public void CreateModeVisualMarkers()
    {
        holeRingRenderers.Clear();
        for (int i = 0; i < 3; i++)
        {
            Transform oldHole = transform.Find($"HoleTargetRing_{i}");
            while (oldHole != null)
            {
                oldHole.name += "_Destroyed";
                if (Application.isPlaying) Destroy(oldHole.gameObject);
                else DestroyImmediate(oldHole.gameObject);
                oldHole = transform.Find($"HoleTargetRing_{i}");
            }

            Transform oldShadow = transform.Find($"HoleDepthShadow_{i}");
            while (oldShadow != null)
            {
                oldShadow.name += "_Destroyed";
                if (Application.isPlaying) Destroy(oldShadow.gameObject);
                else DestroyImmediate(oldShadow.gameObject);
                oldShadow = transform.Find($"HoleDepthShadow_{i}");
            }
        }

        Transform oldBilog = transform.Find("BilogCircleBoundary");
        while (oldBilog != null)
        {
            oldBilog.name += "_Destroyed";
            if (Application.isPlaying) Destroy(oldBilog.gameObject);
            else DestroyImmediate(oldBilog.gameObject);
            oldBilog = transform.Find("BilogCircleBoundary");
        }

        if (gameMode == GameMode.Mode1_BilogTatsing)
        {
            CreateBilogCircleBoundary();
        }
        else if (gameMode == GameMode.Mode2_TatlongButas)
        {
            for (int i = 0; i < 3; i++)
            {
                Vector2 localXZ = GetTatlongHoleLocalXZ(i);

                // Dark bottom disc inside the pit so depth reads clearly
                if (showHoleDepthShadow)
                {
                    GameObject shadowDisc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    shadowDisc.name = $"HoleDepthShadow_{i}";
                    shadowDisc.transform.SetParent(transform, false);
                    shadowDisc.transform.localPosition = new Vector3(localXZ.x, -tatlongHoleDepth * 0.92f, localXZ.y);
                    shadowDisc.transform.localScale = new Vector3(tatlongHoleRadius * 1.25f, 0.002f, tatlongHoleRadius * 1.25f);

                    Collider shadowCol = shadowDisc.GetComponent<Collider>();
                    if (shadowCol != null)
                    {
                        if (Application.isPlaying) Destroy(shadowCol);
                        else DestroyImmediate(shadowCol);
                    }

                    Renderer shadowRend = shadowDisc.GetComponent<Renderer>();
                    shadowRend.material = CreateLineMaterial(new Color(0.10f, 0.08f, 0.04f, 1f));
                }

                // Hollow rim ring around the outside edge of the hole (never covers the opening)
                if (showHoleTargetRings)
                {
                    GameObject ringObj = new GameObject($"HoleTargetRing_{i}");
                    ringObj.transform.SetParent(transform, false);
                    ringObj.transform.localPosition = new Vector3(localXZ.x, 0.004f, localXZ.y);

                    MeshFilter mf = ringObj.AddComponent<MeshFilter>();
                    MeshRenderer rend = ringObj.AddComponent<MeshRenderer>();
                    rend.material = CreateLineMaterial(new Color(0.85f, 0.85f, 0.85f, 0.65f));

                    mf.sharedMesh = CreateHollowRingMesh(
                        $"HoleRimMesh_{i}",
                        tatlongHoleRadius,
                        tatlongHoleRadius + holeRimThickness,
                        48
                    );

                    holeRingRenderers.Add(rend);
                }
            }
        }
    }

    private void CreateBilogCircleBoundary()
    {
        GameObject ringObj = new GameObject("BilogCircleBoundary");
        ringObj.transform.SetParent(transform, false);
        ringObj.transform.localPosition = new Vector3(bilogCenter.x, 0.005f, bilogCenter.y);

        MeshFilter mf = ringObj.AddComponent<MeshFilter>();
        bilogRingRenderer = ringObj.AddComponent<MeshRenderer>();
        bilogRingRenderer.material = CreateLineMaterial(bilogRingColor);

        float innerR = Mathf.Max(0.05f, bilogRadius - bilogRingThickness * 0.5f);
        float outerR = bilogRadius + bilogRingThickness * 0.5f;
        mf.sharedMesh = CreateHollowRingMesh("BilogRingMesh", innerR, outerR, 72);
    }

    private Mesh CreateHollowRingMesh(string meshName, float innerRadius, float outerRadius, int segments)
    {
        float innerR = Mathf.Max(0.02f, innerRadius);
        float outerR = Mathf.Max(innerR + 0.01f, outerRadius);

        Vector3[] verts = new Vector3[(segments + 1) * 2];
        int[] tris = new int[segments * 6];

        for (int i = 0; i <= segments; i++)
        {
            float angle = ((float)i / segments) * Mathf.PI * 2f;
            float cos = Mathf.Cos(angle);
            float sin = Mathf.Sin(angle);

            verts[i * 2] = new Vector3(cos * innerR, 0f, sin * innerR);
            verts[i * 2 + 1] = new Vector3(cos * outerR, 0f, sin * outerR);

            if (i < segments)
            {
                int baseVert = i * 2;
                int baseTri = i * 6;

                tris[baseTri] = baseVert;
                tris[baseTri + 1] = baseVert + 1;
                tris[baseTri + 2] = baseVert + 2;

                tris[baseTri + 3] = baseVert + 1;
                tris[baseTri + 4] = baseVert + 3;
                tris[baseTri + 5] = baseVert + 2;
            }
        }

        Mesh ringMesh = new Mesh { name = meshName, vertices = verts, triangles = tris };
        ringMesh.RecalculateNormals();
        return ringMesh;
    }

    public void SetBilogHighlight(bool kulongAlert)
    {
        if (bilogRingRenderer == null) return;
        Color c = kulongAlert ? new Color(1f, 0.25f, 0.2f, 1f) : bilogRingColor;
        bilogRingRenderer.material.color = c;
        if (bilogRingRenderer.material.HasProperty("_BaseColor"))
            bilogRingRenderer.material.SetColor("_BaseColor", c);
    }

    public void HighlightTargetHole(int activeHoleIndex, bool isKillerState)
    {
        if (holeRingRenderers.Count == 0) return;

        for (int i = 0; i < holeRingRenderers.Count; i++)
        {
            if (holeRingRenderers[i] == null) continue;

            Color c;
            if (isKillerState)
                c = new Color(1f, 0.2f, 0.2f, 0.75f);
            else if (i == activeHoleIndex)
                c = new Color(0.15f, 0.95f, 1f, 0.95f);
            else if (i < activeHoleIndex)
                c = new Color(0.25f, 0.85f, 0.35f, 0.65f);
            else
                c = new Color(0.75f, 0.75f, 0.75f, 0.45f);

            holeRingRenderers[i].material.color = c;
            if (holeRingRenderers[i].material.HasProperty("_BaseColor"))
                holeRingRenderers[i].material.SetColor("_BaseColor", c);
        }
    }

    private void CreateCourtLines()
    {
        startLineTransform = CreateLineStrip("StartLine", startLineZ, startLineColor);
        pamanoLineTransform = CreateLineStrip("PamanoLine", pamanoLineZ, pamanoLineColor);
        SetPamanoLineVisible(isPamanoLineVisible);
    }

    private Transform CreateLineStrip(string lineName, float localZ, Color chosenColor)
    {
        Transform existing = transform.Find(lineName);
        while (existing != null)
        {
            existing.name = lineName + "_Destroyed";
            if (Application.isPlaying) Destroy(existing.gameObject);
            else DestroyImmediate(existing.gameObject);
            existing = transform.Find(lineName);
        }

        GameObject lineObj = GameObject.CreatePrimitive(PrimitiveType.Cube);
        lineObj.name = lineName;
        lineObj.transform.SetParent(transform, false);
        lineObj.transform.localPosition = new Vector3(0f, 0.004f, localZ);
        lineObj.transform.localScale = new Vector3(
            Mathf.Max(0.05f, lineWidth),
            0.006f,
            Mathf.Max(0.01f, lineThickness)
        );

        Collider col = lineObj.GetComponent<Collider>();
        if (col != null)
        {
            if (Application.isPlaying) Destroy(col);
            else DestroyImmediate(col);
        }

        Renderer rend = lineObj.GetComponent<Renderer>();
        rend.material = CreateLineMaterial(chosenColor);

        return lineObj.transform;
    }

    private Material CreateLineMaterial(Color chosenColor)
    {
        Material mat;
        if (customLineMaterial != null)
        {
            mat = new Material(customLineMaterial);
        }
        else
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) shader = Shader.Find("Standard");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            mat = new Material(shader);
        }

        mat.color = chosenColor;
        if (mat.HasProperty("_BaseColor"))
        {
            mat.SetColor("_BaseColor", chosenColor);
        }

        return mat;
    }

    private void OnDrawGizmos()
    {
        if (!showGizmos || drawOnlyWhenSelected) return;
        DrawCourtGizmos();
    }

    private void OnDrawGizmosSelected()
    {
        if (!showGizmos || !drawOnlyWhenSelected) return;
        DrawCourtGizmos();
    }

    private void DrawCourtGizmos()
    {
        Matrix4x4 prevMatrix = Gizmos.matrix;
        Gizmos.matrix = transform.localToWorldMatrix;

        float halfW = courtWidth * 0.5f;
        float halfL = courtLength * 0.5f;

        Gizmos.color = new Color(0.2f, 0.95f, 0.35f, 0.95f);
        Gizmos.DrawWireCube(Vector3.zero, new Vector3(courtWidth, 0.02f, courtLength));

        if (gameMode == GameMode.Mode1_BilogTatsing)
        {
            bool isInsideCourt = (Mathf.Abs(bilogCenter.x) + bilogRadius <= halfW) &&
                                 (Mathf.Abs(bilogCenter.y) + bilogRadius <= halfL);
            Gizmos.color = isInsideCourt ? bilogRingColor : Color.red;
            DrawCircleXZ(new Vector3(bilogCenter.x, 0.008f, bilogCenter.y), bilogRadius, 56);
        }
        else
        {
            Color[] holeColors = { Color.cyan, new Color(0.3f, 0.95f, 0.5f), new Color(1f, 0.45f, 0.85f) };

            for (int h = 0; h < 3; h++)
            {
                Vector2 holeXZ = GetTatlongHoleLocalXZ(h);
                bool isInsideCourt = (Mathf.Abs(holeXZ.x) + tatlongHoleRadius <= halfW) &&
                                     (Mathf.Abs(holeXZ.y) + tatlongHoleRadius <= halfL);

                Vector3 holeCenter = new Vector3(holeXZ.x, 0f, holeXZ.y);
                Gizmos.color = isInsideCourt ? holeColors[h % holeColors.Length] : Color.red;
                DrawCircleXZ(holeCenter, tatlongHoleRadius, 36);

                Gizmos.color = isInsideCourt ? new Color(1f, 0.55f, 0.1f, 0.95f) : Color.red;
                DrawHoleBowlProfile(holeCenter, tatlongHoleRadius, 32);

                if (h > 0)
                {
                    Vector2 prevXZ = GetTatlongHoleLocalXZ(h - 1);
                    Gizmos.color = new Color(1f, 1f, 1f, 0.45f);
                    Gizmos.DrawLine(new Vector3(prevXZ.x, 0.008f, prevXZ.y), new Vector3(holeXZ.x, 0.008f, holeXZ.y));
                }
            }
        }

        DrawLineGizmo(startLineZ, halfL, startLineColor);
        if (!Application.isPlaying || isPamanoLineVisible)
        {
            DrawLineGizmo(pamanoLineZ, halfL, pamanoLineColor);
        }

        Gizmos.matrix = prevMatrix;
    }

    private void DrawLineGizmo(float zPos, float halfCourtLength, Color validColor)
    {
        bool isInsideCourt = Mathf.Abs(zPos) <= halfCourtLength && lineWidth <= courtWidth;
        Gizmos.color = isInsideCourt ? validColor : Color.red;

        Vector3 center = new Vector3(0f, 0.006f, zPos);
        Vector3 size = new Vector3(Mathf.Max(0.05f, lineWidth), 0.01f, Mathf.Max(0.01f, lineThickness));

        Gizmos.DrawCube(center, size);
        Gizmos.DrawWireCube(center, size);
    }

    private void DrawCircleXZ(Vector3 center, float radius, int segments)
    {
        float step = (Mathf.PI * 2f) / segments;
        Vector3 prevPoint = center + new Vector3(radius, 0f, 0f);

        for (int i = 1; i <= segments; i++)
        {
            float angle = i * step;
            Vector3 nextPoint = center + new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
            Gizmos.DrawLine(prevPoint, nextPoint);
            prevPoint = nextPoint;
        }
    }

    private void DrawHoleBowlProfile(Vector3 center, float radius, int segments)
    {
        Vector3 prevX = center + new Vector3(-radius, 0f, 0f);
        Vector3 prevZ = center + new Vector3(0f, 0f, -radius);

        for (int i = 1; i <= segments; i++)
        {
            float t = Mathf.Lerp(-1f, 1f, (float)i / segments);
            float dist = Mathf.Abs(t) * radius;
            float y = EvaluateHoleDepthAtDistance(dist);

            Vector3 nextX = center + new Vector3(t * radius, y, 0f);
            Vector3 nextZ = center + new Vector3(0f, y, t * radius);

            Gizmos.DrawLine(prevX, nextX);
            Gizmos.DrawLine(prevZ, nextZ);

            prevX = nextX;
            prevZ = nextZ;
        }
    }
}