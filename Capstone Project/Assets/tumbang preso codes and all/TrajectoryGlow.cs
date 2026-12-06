using UnityEngine;

[RequireComponent(typeof(LineRenderer))]
public class TrajectoryGlow : MonoBehaviour
{
    [Header("Direct Dot Glow (URP Bloom)")]
    public Color glowColor = new Color(1f, 0.85f, 0.15f, 1f);
    [Tooltip("Lakasan (3.5 - 6.5) para mag-bloom/umilaw mismo ang bawat bilog.")]
    public float glowIntensity = 4.5f;

    [Header("Pulse Animation")]
    public bool enablePulse = true;
    public float pulseSpeed = 5f;
    [Range(0f, 0.6f)]
    public float pulseAmount = 0.25f;

    [Header("Per-Dot Soft Halo (Gamit ang mismong Dot Texture)")]
    [Tooltip("Nagdadagdag ng soft glow sa paligid ng bawat bilog gamit ang parehong dot material.")]
    public bool enablePerDotHalo = true;
    [Range(1.1f, 2.5f)]
    public float haloDotSizeMultiplier = 1.55f;
    [Range(0.05f, 0.8f)]
    public float haloAlpha = 0.35f;

    [Header("Tip Fade")]
    public bool fadeTipAlpha = true;
    [Range(0.05f, 1f)]
    public float tipAlpha = 0.25f;

    private LineRenderer mainLine;
    private Material runtimeDotMat;

    private LineRenderer haloLine;
    private Material runtimeHaloMat;
    private Vector3[] cachedPositions = new Vector3[128];

    void Awake()
    {
        mainLine = GetComponent<LineRenderer>();

        // Linisin kung may naiwang lumang halo object
        Transform oldHalo = transform.Find("TrajectoryOuterHalo");
        if (oldHalo != null)
            Destroy(oldHalo.gameObject);

        if (mainLine != null && mainLine.sharedMaterial != null)
        {
            runtimeDotMat = new Material(mainLine.sharedMaterial);
            mainLine.material = runtimeDotMat;
        }

        SetupPerDotHalo();
    }

    void OnDisable()
    {
        if (haloLine != null)
            haloLine.enabled = false;
    }

    void OnDestroy()
    {
        if (runtimeDotMat != null) Destroy(runtimeDotMat);
        if (runtimeHaloMat != null) Destroy(runtimeHaloMat);
    }

    void SetupPerDotHalo()
    {
        if (!enablePerDotHalo || mainLine == null || mainLine.sharedMaterial == null || haloLine != null)
            return;

        GameObject haloObj = new GameObject("TrajectoryDotHalo");
        haloObj.transform.SetParent(transform, false);

        haloLine = haloObj.AddComponent<LineRenderer>();
        haloLine.useWorldSpace = mainLine.useWorldSpace;
        haloLine.alignment = mainLine.alignment;
        haloLine.textureMode = mainLine.textureMode;
        haloLine.numCapVertices = mainLine.numCapVertices;
        haloLine.numCornerVertices = mainLine.numCornerVertices;
        haloLine.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        haloLine.receiveShadows = false;

        runtimeHaloMat = new Material(mainLine.sharedMaterial);
        haloLine.material = runtimeHaloMat;
        haloLine.enabled = false;
    }

    void ApplyHdrColorToMaterial(Material mat, Color baseColor, float intensity, float alpha)
    {
        if (mat == null) return;

        Color hdr = baseColor * intensity;
        hdr.a = alpha;

        if (mat.HasProperty("_BaseColor"))
            mat.SetColor("_BaseColor", hdr);

        if (mat.HasProperty("_Color"))
            mat.SetColor("_Color", hdr);

        if (mat.HasProperty("_TintColor"))
            mat.SetColor("_TintColor", hdr);

        if (mat.HasProperty("_EmissionColor"))
        {
            mat.EnableKeyword("_EMISSION");
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            Color em = baseColor * intensity;
            em.a = 1f;
            mat.SetColor("_EmissionColor", em);
        }
    }

    void LateUpdate()
    {
        if (mainLine == null) return;

        bool isVisible = mainLine.enabled && mainLine.positionCount >= 2;
        if (!isVisible)
        {
            if (haloLine != null && haloLine.enabled)
                haloLine.enabled = false;
            return;
        }

        if (runtimeDotMat == null && mainLine.sharedMaterial != null)
        {
            runtimeDotMat = new Material(mainLine.sharedMaterial);
            mainLine.material = runtimeDotMat;
        }

        float wave = (Mathf.Sin(Time.unscaledTime * pulseSpeed) + 1f) * 0.5f;
        float activeIntensity = enablePulse
            ? Mathf.Lerp(glowIntensity * (1f - pulseAmount), glowIntensity * (1f + pulseAmount), wave)
            : glowIntensity;

        // 1. Pailawin mismo ang TsinelasLineMat (mismong bilog bilog ang magbo-bloom)
        ApplyHdrColorToMaterial(runtimeDotMat, glowColor, activeIntensity, 1f);

        Color startVertex = Color.white;
        Color endVertex = Color.white;
        endVertex.a = fadeTipAlpha ? tipAlpha : 1f;
        mainLine.startColor = startVertex;
        mainLine.endColor = endVertex;

        // 2. Optional: Soft halo sa paligid ng bawat bilog (gamit ang parehong dot texture)
        if (enablePerDotHalo)
        {
            if (haloLine == null)
                SetupPerDotHalo();

            if (haloLine != null && runtimeHaloMat != null)
            {
                int count = mainLine.positionCount;
                if (cachedPositions.Length < count)
                    cachedPositions = new Vector3[count * 2];

                mainLine.GetPositions(cachedPositions);

                haloLine.useWorldSpace = mainLine.useWorldSpace;
                haloLine.textureMode = mainLine.textureMode;
                haloLine.widthCurve = mainLine.widthCurve;
                haloLine.widthMultiplier = mainLine.widthMultiplier * haloDotSizeMultiplier;
                haloLine.positionCount = count;

                for (int i = 0; i < count; i++)
                {
                    haloLine.SetPosition(i, cachedPositions[i]);
                }

                ApplyHdrColorToMaterial(runtimeHaloMat, glowColor, activeIntensity * 0.75f, haloAlpha);

                Color haloStart = Color.white;
                haloStart.a = haloAlpha;
                Color haloEnd = Color.white;
                haloEnd.a = fadeTipAlpha ? (haloAlpha * tipAlpha) : haloAlpha;
                haloLine.startColor = haloStart;
                haloLine.endColor = haloEnd;

                haloLine.enabled = true;
            }
        }
        else if (haloLine != null && haloLine.enabled)
        {
            haloLine.enabled = false;
        }
    }
}