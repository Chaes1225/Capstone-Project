using UnityEngine;

/// <summary>
/// Gives a target a glowing outline (like the highlight on an item you can pick up), in red.
/// Put it on the ROOT of every target prefab. Do NOT put it on friendly targets.
///
/// How it works: for every mesh of the target it adds two hidden copies. One is a thin solid outline,
/// the other is a wider soft halo that pulses. The copies are children of the mesh, so they follow
/// moving, swinging and rotating parts exactly.
///
/// The "Outline Shader" slot is filled automatically when you add the script to a prefab in the Editor.
/// If it is ever empty, drag the "TargetOutline" shader into it.
/// For a stronger glow, turn on Bloom in the post-processing volume (the color is HDR).
/// </summary>
public class TargetOutline : MonoBehaviour
{
    [Header("Shader")]
    [SerializeField] private Shader outlineShader;

    [Header("Look")]
    [SerializeField] private Color outlineColor = new Color(1f, 0.08f, 0.08f, 1f);
    [Tooltip("Brightness of the outline. Above 1 it glows when Bloom is on.")]
    [SerializeField] private float glowIntensity = 2.5f;
    [Tooltip("Thickness of the solid outline, in screen pixels.")]
    [SerializeField] private float outlineWidth = 3f;

    [Header("Soft Halo")]
    [SerializeField] private bool showHalo = true;
    [Tooltip("Thickness of the halo around the object, in screen pixels.")]
    [SerializeField] private float haloWidth = 10f;
    [Range(0f, 1f)]
    [SerializeField] private float haloAlpha = 0.3f;

    [Header("Pulse")]
    [SerializeField] private float pulseSpeed = 3f;
    [Range(0f, 1f)]
    [Tooltip("How much the glow dims and brightens. 0 = steady.")]
    [SerializeField] private float pulseAmount = 0.35f;

    [Header("Switch")]
    [Tooltip("Glow as soon as the object appears. Turn OFF if something else (like the tutorial) decides when it glows.")]
    [SerializeField] private bool glowOnStart = true;

    [Header("Advanced")]
    [Tooltip("Helps models with flat (hard-edged) shading keep a clean outline. Lower it if the outline looks too puffy.")]
    [Range(0f, 1f)]
    [SerializeField] private float edgeSmoothing = 0.6f;

    private readonly System.Collections.Generic.List<Material> materials = new System.Collections.Generic.List<Material>();
    private Material outlineMaterial;
    private Material haloMaterial;
    private readonly System.Collections.Generic.List<GameObject> hulls = new System.Collections.Generic.List<GameObject>();
    private bool glowOn = true;

    /// <summary>Turns the glow on or off (used by the tutorial to point at things).</summary>
    public void SetGlow(bool on)
    {
        glowOn = on;
        for (int i = 0; i < hulls.Count; i++)
            if (hulls[i] != null) hulls[i].SetActive(on);
    }

#if UNITY_EDITOR
    // Runs when the script is added to an object in the Editor: fills the shader slot for you.
    private void Reset()
    {
        outlineShader = Shader.Find("Custom/TargetOutline");
    }
#endif

    private void Start()
    {
        if (outlineShader == null) outlineShader = Shader.Find("Custom/TargetOutline");
        if (outlineShader == null)
        {
            Debug.LogWarning("[TargetOutline] The 'Custom/TargetOutline' shader was not found. Drag it into the Outline Shader slot.", this);
            enabled = false;
            return;
        }

        outlineMaterial = new Material(outlineShader);
        outlineMaterial.name = "TargetOutline (Solid)";
        outlineMaterial.SetFloat("_Width", outlineWidth);
        outlineMaterial.SetFloat("_Smooth", edgeSmoothing);
        outlineMaterial.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.One);
        outlineMaterial.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.Zero);
        outlineMaterial.SetFloat("_ZWrite", 1f);
        outlineMaterial.renderQueue = 2001;

        if (showHalo)
        {
            haloMaterial = new Material(outlineShader);
            haloMaterial.name = "TargetOutline (Halo)";
            haloMaterial.SetFloat("_Width", haloWidth);
            haloMaterial.SetFloat("_Smooth", edgeSmoothing);
            haloMaterial.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            haloMaterial.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
            haloMaterial.SetFloat("_ZWrite", 0f);
            haloMaterial.renderQueue = 3000;
        }

        BuildHulls();
        UpdateColors();
        SetGlow(glowOnStart);
    }

    private void BuildHulls()
    {
        MeshFilter[] filters = GetComponentsInChildren<MeshFilter>();

        for (int i = 0; i < filters.Length; i++)
        {
            MeshFilter filter = filters[i];
            if (filter.sharedMesh == null) continue;
            if (filter.gameObject.name.StartsWith("OutlineHull")) continue;

            MeshRenderer source = filter.GetComponent<MeshRenderer>();
            if (source == null || !source.enabled) continue;

            Vector3 center = filter.sharedMesh.bounds.center;

            // One material instance per mesh, because the object center is different for every mesh.
            Material solid = new Material(outlineMaterial);
            solid.SetVector("_ObjCenter", center);
            materials.Add(solid);
            CreateHull(filter, "OutlineHull_Solid", solid);

            if (haloMaterial != null)
            {
                Material halo = new Material(haloMaterial);
                halo.SetVector("_ObjCenter", center);
                materials.Add(halo);
                CreateHull(filter, "OutlineHull_Halo", halo);
            }
        }
    }

    private void CreateHull(MeshFilter source, string hullName, Material material)
    {
        GameObject go = new GameObject(hullName);
        go.layer = source.gameObject.layer;
        go.transform.SetParent(source.transform, false);
        hulls.Add(go);

        MeshFilter mf = go.AddComponent<MeshFilter>();
        mf.sharedMesh = source.sharedMesh;

        MeshRenderer mr = go.AddComponent<MeshRenderer>();

        // One entry per sub-mesh, so every part of the model gets an outline.
        Material[] mats = new Material[source.sharedMesh.subMeshCount];
        for (int i = 0; i < mats.Length; i++) mats[i] = material;
        mr.sharedMaterials = mats;

        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
        mr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
        mr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
        mr.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
    }

    private void Update()
    {
        if (!glowOn) return;
        UpdateColors();
    }

    private void UpdateColors()
    {
        if (materials.Count == 0) return;

        float pulse = 1f - pulseAmount * (0.5f + 0.5f * Mathf.Sin(Time.time * pulseSpeed));

        Color solidColor = outlineColor * (glowIntensity * pulse);
        solidColor.a = 1f;

        Color haloColor = outlineColor * glowIntensity;
        haloColor.a = haloAlpha * pulse;

        for (int i = 0; i < materials.Count; i++)
        {
            Material m = materials[i];
            if (m == null) continue;

            // The halo is the blended one (SrcAlpha, One)
            bool isHalo = m.GetFloat("_ZWrite") < 0.5f;
            m.SetColor("_Color", isHalo ? haloColor : solidColor);
        }
    }

    private void OnDestroy()
    {
        for (int i = 0; i < materials.Count; i++)
        {
            if (materials[i] != null) Destroy(materials[i]);
        }
        materials.Clear();

        if (outlineMaterial != null) Destroy(outlineMaterial);
        if (haloMaterial != null) Destroy(haloMaterial);
    }
}