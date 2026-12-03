using UnityEngine;

/// <summary>
/// Makes the trajectory LineRenderer look good: a glowing, tapering, fading, flowing-dash line
/// with a pulsing impact ring at the end, and a different look while the Trajectory Beam power-up is on.
///
/// SETUP: add this component to the SAME object that has the trajectory LineRenderer
/// (the one assigned to PlayerShoot > Trajectory Line). Nothing else to wire. PlayerShoot is not changed.
/// Every look setting is public below, so tweak it in the Inspector, even in Play mode.
/// Right-click the component header for ready-made presets.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(LineRenderer))]
public class TrajectoryLineStyle : MonoBehaviour
{
    [Header("Width")]
    [Tooltip("Line thickness in world units.")]
    public float width = 0.12f;
    [Tooltip("Thickness along the line: left = start (player), right = end (impact).")]
    public AnimationCurve widthCurve = new AnimationCurve(
        new Keyframe(0f, 0.35f), new Keyframe(0.5f, 0.9f), new Keyframe(1f, 0.6f));
    [Tooltip("How much the line breathes in and out. 0 = none.")]
    [Range(0f, 0.5f)] public float pulseAmount = 0.12f;
    public float pulseSpeed = 4f;

    [Header("Color (normal shot)")]
    [Tooltip("Color along the line. Use alpha to fade out toward the end.")]
    public Gradient normalGradient;
    [Header("Color (Trajectory Beam power-up active)")]
    public Gradient beamGradient;

    [Header("Dashes / Flow")]
    [Tooltip("Length of one dash + gap in world units.")]
    public float dashLength = 0.6f;
    [Tooltip("Share of each dash that is filled. 1 = solid line, 0.5 = half dash, half gap.")]
    [Range(0.1f, 1f)] public float dashFill = 0.6f;
    [Tooltip("How fast the dashes run from the player toward the target. Negative = backwards.")]
    public float flowSpeed = 3f;
    [Tooltip("Brightness of the line (more than 1 = brighter, glows more with Bloom).")]
    [Range(0.5f, 4f)] public float brightness = 1.6f;

    [Header("Shape")]
    [Range(0, 8)] public int roundedCaps = 4;
    [Range(0, 8)] public int smoothCorners = 4;

    [Header("Impact Marker (ring at the end of the line)")]
    public bool showImpactMarker = true;
    [Tooltip("Only show the ring while the Trajectory Beam power-up is on (normal shots only show a short guide line, so no landing spot).")]
    public bool markerOnlyWithBeam = true;
    [Tooltip("ON: the ring sits on the spot where the current rock will LAND (it changes with the rock's weight and the pull), for every shot. This is the ring players should aim with. OFF: the old behavior, a ring at the end of the line.")]
    public bool markerAtLandingSpot = true;
    [Tooltip("The ring gets bigger with distance so it stays easy to see on far targets.")]
    public bool markerGrowsWithDistance = true;
    [Tooltip("Largest the ring can grow (1 = never grows).")]
    public float markerMaxDistanceScale = 3f;
    public float markerSize = 0.5f;
    public float markerPulse = 0.2f;
    public float markerSpinSpeed = 90f;
    public Color markerColor = new Color(0.4f, 0.95f, 1f, 0.95f);
    public Color markerBeamColor = new Color(1f, 0.7f, 0.2f, 0.95f);

    [Header("Advanced (optional)")]
    [Tooltip("Filled in automatically from TrajectoryLine.shader. Leave it as it is.")]
    public Shader lineShader;
    [Tooltip("Leave empty to use the built-in material. You can assign your own one to override it.")]
    public Material customMaterial;

    private LineRenderer lr;
    private Material mat;
    private Texture2D dashTex;
    private Transform marker;
    private SpriteRenderer markerSr;
    private Sprite markerSprite;
    private PlayerShoot shooter;
    private Camera cam;
    private bool lastBeam;
    private bool appliedOnce;
    private bool hasGlow;
    private float scroll;

    // ---------- Presets (right-click the component title) ----------
    private void Reset() { PresetNeon(); }

    [ContextMenu("Preset: Neon (cyan)")]
    private void PresetNeon()
    {
        width = 0.12f; dashFill = 0.6f; dashLength = 0.6f; flowSpeed = 3f; brightness = 1.6f;
        normalGradient = MakeGradient(new Color(0.7f, 1f, 1f), new Color(0.1f, 0.6f, 1f), 1f, 0.1f);
        beamGradient = MakeGradient(new Color(1f, 0.95f, 0.6f), new Color(1f, 0.45f, 0.1f), 1f, 0.2f);
        markerColor = new Color(0.4f, 0.95f, 1f, 0.95f);
        markerBeamColor = new Color(1f, 0.7f, 0.2f, 0.95f);
        Refresh();
    }

    [ContextMenu("Preset: Laser (red solid)")]
    private void PresetLaser()
    {
        width = 0.07f; dashFill = 1f; dashLength = 2f; flowSpeed = 0f; brightness = 2.2f; pulseAmount = 0.05f;
        normalGradient = MakeGradient(new Color(1f, 0.6f, 0.6f), new Color(1f, 0.1f, 0.1f), 1f, 0.35f);
        beamGradient = MakeGradient(new Color(0.7f, 1f, 0.7f), new Color(0.1f, 1f, 0.3f), 1f, 0.35f);
        markerColor = new Color(1f, 0.25f, 0.2f, 0.95f);
        markerBeamColor = new Color(0.3f, 1f, 0.4f, 0.95f);
        Refresh();
    }

    [ContextMenu("Preset: Dotted (arcade)")]
    private void PresetDotted()
    {
        width = 0.16f; dashFill = 0.35f; dashLength = 0.4f; flowSpeed = 2f; brightness = 1.3f; pulseAmount = 0.1f;
        normalGradient = MakeGradient(Color.white, new Color(1f, 0.9f, 0.5f), 1f, 0.25f);
        beamGradient = MakeGradient(new Color(1f, 0.8f, 1f), new Color(0.8f, 0.3f, 1f), 1f, 0.25f);
        markerColor = new Color(1f, 0.95f, 0.6f, 0.95f);
        markerBeamColor = new Color(0.85f, 0.4f, 1f, 0.95f);
        Refresh();
    }

    [ContextMenu("Preset: Plasma (purple)")]
    private void PresetPlasma()
    {
        width = 0.15f; dashFill = 0.8f; dashLength = 1.1f; flowSpeed = 5f; brightness = 1.9f; pulseAmount = 0.2f;
        normalGradient = MakeGradient(new Color(0.95f, 0.7f, 1f), new Color(0.5f, 0.2f, 1f), 1f, 0.05f);
        beamGradient = MakeGradient(new Color(1f, 0.9f, 0.5f), new Color(1f, 0.3f, 0.2f), 1f, 0.1f);
        markerColor = new Color(0.8f, 0.5f, 1f, 0.95f);
        markerBeamColor = new Color(1f, 0.6f, 0.3f, 0.95f);
        Refresh();
    }

    private static Gradient MakeGradient(Color a, Color b, float startAlpha, float endAlpha)
    {
        Gradient g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(a, 0f), new GradientColorKey(b, 1f) },
            new[] { new GradientAlphaKey(startAlpha, 0f), new GradientAlphaKey(startAlpha, 0.2f), new GradientAlphaKey(endAlpha, 1f) });
        return g;
    }

    // ---------- Setup ----------
    private void Awake()
    {
        lr = GetComponent<LineRenderer>();
        if (normalGradient == null || beamGradient == null) PresetNeon();
        BuildMaterial();
        BuildMarker();
        ApplyStatic();
    }

    private void OnValidate()
    {
#if UNITY_EDITOR
        if (lineShader == null) lineShader = Shader.Find("Tirador/TrajectoryLine");
#endif
        if (!Application.isPlaying || lr == null) return;
        Refresh();
    }

    private void Refresh()
    {
        if (!Application.isPlaying || lr == null) return;
        BuildMaterial();
        ApplyStatic();
    }

    private void BuildMaterial()
    {
        if (dashTex != null) Destroy(dashTex);
        dashTex = MakeDashTexture(dashFill);

        if (customMaterial != null)
        {
            mat = new Material(customMaterial);
        }
        else
        {
            Shader sh = lineShader != null ? lineShader : Shader.Find("Tirador/TrajectoryLine");
            if (sh == null) sh = Shader.Find("Sprites/Default");
            if (sh == null) sh = Shader.Find("Universal Render Pipeline/Unlit");
            if (sh == null) sh = Shader.Find("Unlit/Transparent");
            mat = new Material(sh);
        }
        mat.mainTexture = dashTex;
        hasGlow = mat.HasProperty("_Glow");
        if (hasGlow) mat.SetFloat("_Glow", brightness);
        lr.sharedMaterial = mat;
    }

    private void ApplyStatic()
    {
        lr.textureMode = LineTextureMode.Tile;
        lr.alignment = LineAlignment.View;
        lr.numCapVertices = roundedCaps;
        lr.numCornerVertices = smoothCorners;
        lr.widthCurve = widthCurve;
        lr.widthMultiplier = width;
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        lr.receiveShadows = false;
        lr.generateLightingData = false;

        mat.mainTextureScale = new Vector2(1f / Mathf.Max(0.05f, dashLength), 1f);
        if (hasGlow) mat.SetFloat("_Glow", brightness);
        ApplyGradient(lastBeam);
        appliedOnce = true;
    }

    private void ApplyGradient(bool beam)
    {
        Gradient src = beam ? beamGradient : normalGradient;
        if (src == null) return;

        // Brighten the colors (clamped, since gradients are 0-1). Alpha is kept as set.
        GradientColorKey[] ck = src.colorKeys;
        for (int i = 0; i < ck.Length; i++)
        {
            Color c = ck[i].color * (hasGlow ? 1f : brightness);
            ck[i].color = new Color(Mathf.Min(c.r, 1f), Mathf.Min(c.g, 1f), Mathf.Min(c.b, 1f), 1f);
        }
        Gradient g = new Gradient();
        g.SetKeys(ck, src.alphaKeys);
        lr.colorGradient = g;
    }

    private void BuildMarker()
    {
        if (!showImpactMarker) return;

        GameObject go = new GameObject("TrajectoryImpactMarker");
        marker = go.transform;
        markerSr = go.AddComponent<SpriteRenderer>();
        markerSprite = MakeRingSprite();
        markerSr.sprite = markerSprite;
        markerSr.sortingOrder = 50;
        go.SetActive(false);
    }

    // ---------- Per-frame ----------
    private void LateUpdate()
    {
        if (lr == null) return;

        int count = lr.positionCount;
        bool visible = lr.enabled && count >= 2;

        if (!visible)
        {
            if (marker != null && marker.gameObject.activeSelf) marker.gameObject.SetActive(false);
            return;
        }

        if (!appliedOnce) ApplyStatic();

        if (shooter == null) shooter = FindObjectOfType<PlayerShoot>();
        bool beam = shooter != null && shooter.isTrajectoryBeamActive;
        if (beam != lastBeam)
        {
            lastBeam = beam;
            ApplyGradient(beam);
        }

        float t = Time.unscaledTime;
        scroll -= flowSpeed * Time.unscaledDeltaTime / Mathf.Max(0.05f, dashLength);
        mat.mainTextureOffset = new Vector2(scroll, 0f);
        lr.widthMultiplier = width * (1f + Mathf.Sin(t * pulseSpeed) * pulseAmount);

        bool markerOn = marker != null && (markerAtLandingSpot
            ? (shooter != null && shooter.LandingValid)
            : (!markerOnlyWithBeam || beam));
        if (marker != null && marker.gameObject.activeSelf != markerOn) marker.gameObject.SetActive(markerOn);
        if (markerOn) UpdateMarker(count, beam, t);
    }

    private void UpdateMarker(int count, bool beam, float t)
    {
        if (marker == null) return;

        if (cam == null) cam = Camera.main;

        Vector3 end = lr.GetPosition(count - 1);
        if (!lr.useWorldSpace) end = transform.TransformPoint(end);
        if (markerAtLandingSpot && shooter != null && shooter.LandingValid) end = shooter.LandingPoint;

        Vector3 pos = end;
        if (cam != null)
        {
            pos += (cam.transform.position - end).normalized * 0.04f;
            marker.rotation = cam.transform.rotation * Quaternion.Euler(0f, 0f, t * markerSpinSpeed);
        }
        marker.position = pos;
        float grow = 1f;
        if (markerGrowsWithDistance && cam != null)
            grow = Mathf.Clamp(Vector3.Distance(cam.transform.position, end) / 10f, 1f, Mathf.Max(1f, markerMaxDistanceScale));
        marker.localScale = Vector3.one * markerSize * grow * (1f + Mathf.Sin(t * pulseSpeed * 1.5f) * markerPulse);
        markerSr.color = beam ? markerBeamColor : markerColor;
    }

    private void OnDisable()
    {
        if (marker != null) marker.gameObject.SetActive(false);
    }

    private void OnDestroy()
    {
        if (marker != null) Destroy(marker.gameObject);
        if (dashTex != null) Destroy(dashTex);
        if (markerSprite != null) Destroy(markerSprite.texture);
    }

    // ---------- Procedural textures ----------
    // Tiles along the line: a soft capsule dash whose edges also fade across the width, so it looks like a glow.
    private static Texture2D MakeDashTexture(float fill)
    {
        const int w = 128, h = 32;
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Repeat;
        tex.filterMode = FilterMode.Bilinear;

        Color32[] px = new Color32[w * h];
        for (int y = 0; y < h; y++)
        {
            float v = Mathf.Abs((y + 0.5f) / h - 0.5f) * 2f;        // 0 centre, 1 edge
            float across = Mathf.Pow(1f - v, 0.8f);
            float core = Mathf.Clamp01(1f - v * 2.2f);               // bright hot centre

            for (int x = 0; x < w; x++)
            {
                float u = (x + 0.5f) / w;
                float along;
                if (fill >= 0.999f) along = 1f;
                else
                {
                    float c = Mathf.Abs(u - 0.5f) * 2f;               // 0 centre, 1 tile edge
                    float half = fill;
                    along = Mathf.Clamp01((half - c) / Mathf.Max(0.001f, half * 0.45f));
                    along = along * along * (3f - 2f * along);
                }

                float a = Mathf.Clamp01(across * along);
                float whiteMix = core * along * 0.6f;               // white-hot core
                byte rgb = (byte)Mathf.RoundToInt(Mathf.Lerp(190f, 255f, whiteMix));
                px[y * w + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                px[y * w + x].r = rgb; px[y * w + x].g = rgb; px[y * w + x].b = rgb;
            }
        }
        tex.SetPixels32(px);
        tex.Apply();
        return tex;
    }

    // Soft ring with a small centre dot and four tick marks.
    private static Sprite MakeRingSprite()
    {
        const int s = 128;
        Texture2D tex = new Texture2D(s, s, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;

        Color32[] px = new Color32[s * s];
        for (int y = 0; y < s; y++)
        {
            for (int x = 0; x < s; x++)
            {
                float dx = (x + 0.5f) / s * 2f - 1f;
                float dy = (y + 0.5f) / s * 2f - 1f;
                float r = Mathf.Sqrt(dx * dx + dy * dy);

                float ring = Mathf.Clamp01(1f - Mathf.Abs(r - 0.7f) / 0.07f);
                float dot = Mathf.Clamp01(1f - r / 0.1f);
                float ang = Mathf.Atan2(dy, dx);
                float tick = (Mathf.Abs(Mathf.Cos(ang * 2f)) > 0.985f && r > 0.5f && r < 0.9f) ? 1f : 0f;

                float a = Mathf.Clamp01(Mathf.Max(ring, Mathf.Max(dot, tick * 0.8f)));
                px[y * s + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
            }
        }
        tex.SetPixels32(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), s);
    }
}