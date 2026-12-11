using UnityEngine;
using UnityEngine.Rendering;

public class FloatingTargetIndicator : MonoBehaviour
{
    [Header("Auto-Spawn Mode (Para sa Maraming Lata)")]
    [Tooltip("Kapag naka-check at blangko ang Target Lata, kusang lalagyan ng indicator ang LAHAT ng lata sa buong scene.")]
    public bool autoSpawnForAllLata = true;

    [Header("Target Lata (Iwang blangko kung naka-Auto Spawn)")]
    public Transform targetLata;
    [Tooltip("Taas ng indicator mula sa center ng lata.")]
    public Vector3 hoverOffset = new Vector3(0f, 1.15f, 0f);
    [Tooltip("Kusang itatago ang indicator kapag natumba na ang lata.")]
    public bool hideWhenLataFalls = true;
    [Range(15f, 80f)]
    public float knockedDownAngle = 45f;

    [Header("Spin & Bob Animation")]
    public float spinSpeed = 120f;
    public float bobHeight = 0.14f;
    public float bobSpeed = 3.5f;
    public float indicatorScale = 1f;

    [Header("Yellow HDR Glow (URP Bloom)")]
    public Color glowColor = new Color(1f, 0.85f, 0.1f, 1f);
    [Tooltip("Lakasan (2.5 - 5.0) para mag-bloom/umilaw sa URP.")]
    public float glowIntensity = 3.5f;

    [Header("Auto-Build V-Chevron Shape")]
    [Tooltip("Kusang gagawa ng 3D yellow V-arrow kung walang child mesh ang object na ito.")]
    public bool autoCreateChevronMesh = true;

    private static bool hasSpawnedAll = false;

    private Transform visualRoot;
    private Material runtimeGlowMat;
    private Vector3 initialPos;
    private float randomPhase;
    private bool isSpawnerManager = false;

    void Awake()
    {
        initialPos = transform.position;
        randomPhase = Random.Range(0f, Mathf.PI * 2f);

        // Kung walang naka-assign na targetLata at naka-check ang autoSpawnForAllLata,
        // gagawa ito ng indicator para sa lahat ng LataDetector sa buong scene.
        if (targetLata == null && autoSpawnForAllLata)
        {
            isSpawnerManager = true;
            if (!hasSpawnedAll)
            {
                hasSpawnedAll = true;
                SpawnForAllCans();
            }
            return;
        }

        // Kung naka-parent sa lata, ihiwalay sa root para hindi sumama sa pagtumba/pag-ikot ng lata
        if (targetLata != null && transform.IsChildOf(targetLata))
        {
            transform.SetParent(null, true);
        }

        SetupVisuals();
    }

    void SpawnForAllCans()
    {
        LataDetector[] allCans = FindObjectsOfType<LataDetector>(true);
        for (int i = 0; i < allCans.Length; i++)
        {
            if (allCans[i] == null) continue;

            GameObject indObj = new GameObject("LataIndicator_" + allCans[i].name);
            indObj.SetActive(false);

            FloatingTargetIndicator indicator = indObj.AddComponent<FloatingTargetIndicator>();
            indicator.autoSpawnForAllLata = false;
            indicator.targetLata = allCans[i].transform;
            indicator.hoverOffset = hoverOffset;
            indicator.hideWhenLataFalls = hideWhenLataFalls;
            indicator.knockedDownAngle = knockedDownAngle;
            indicator.spinSpeed = spinSpeed;
            indicator.bobHeight = bobHeight;
            indicator.bobSpeed = bobSpeed;
            indicator.indicatorScale = indicatorScale;
            indicator.glowColor = glowColor;
            indicator.glowIntensity = glowIntensity;
            indicator.autoCreateChevronMesh = autoCreateChevronMesh;

            indObj.SetActive(true);
        }
    }

    void OnDestroy()
    {
        if (isSpawnerManager)
            hasSpawnedAll = false;

        if (runtimeGlowMat != null)
            Destroy(runtimeGlowMat);
    }

    void SetupVisuals()
    {
        if (visualRoot != null) return;

        Renderer existingRenderer = GetComponentInChildren<Renderer>();

        if (existingRenderer == null && autoCreateChevronMesh)
        {
            GameObject root = new GameObject("ChevronVisualRoot");
            root.transform.SetParent(transform, false);
            visualRoot = root.transform;

            CreateChevronArm("LeftArm", new Vector3(-0.15f, 0.08f, 0f), -38f);
            CreateChevronArm("RightArm", new Vector3(0.15f, 0.08f, 0f), 38f);
        }
        else
        {
            visualRoot = transform;
        }

        ApplyGlowMaterial();
    }

    void CreateChevronArm(string armName, Vector3 localPos, float zAngle)
    {
        GameObject arm = GameObject.CreatePrimitive(PrimitiveType.Cube);
        arm.name = armName;
        arm.transform.SetParent(visualRoot, false);
        arm.transform.localPosition = localPos;
        arm.transform.localRotation = Quaternion.Euler(0f, 0f, zAngle);
        arm.transform.localScale = new Vector3(0.4f, 0.11f, 0.11f);

        Collider col = arm.GetComponent<Collider>();
        if (col != null)
            Destroy(col);

        MeshRenderer mr = arm.GetComponent<MeshRenderer>();
        if (mr != null)
        {
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }
    }

    void ApplyGlowMaterial()
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null)
            shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null)
            shader = Shader.Find("Standard");

        if (shader == null) return;

        runtimeGlowMat = new Material(shader);
        Color hdr = glowColor * glowIntensity;
        hdr.a = 1f;

        if (runtimeGlowMat.HasProperty("_BaseColor"))
            runtimeGlowMat.SetColor("_BaseColor", hdr);

        if (runtimeGlowMat.HasProperty("_Color"))
            runtimeGlowMat.SetColor("_Color", hdr);

        if (runtimeGlowMat.HasProperty("_EmissionColor"))
        {
            runtimeGlowMat.EnableKeyword("_EMISSION");
            runtimeGlowMat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            runtimeGlowMat.SetColor("_EmissionColor", hdr);
        }

        foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
        {
            r.sharedMaterial = runtimeGlowMat;
        }
    }

    void LateUpdate()
    {
        if (isSpawnerManager) return;

        bool shouldShow = true;
        Vector3 anchorPos = initialPos;

        if (targetLata != null)
        {
            if (!targetLata.gameObject.activeInHierarchy)
            {
                shouldShow = false;
            }
            else
            {
                anchorPos = targetLata.position + hoverOffset;

                if (hideWhenLataFalls)
                {
                    float tiltAngle = Vector3.Angle(targetLata.up, Vector3.up);
                    if (tiltAngle > knockedDownAngle)
                        shouldShow = false;
                }
            }
        }

        SetVisualsActive(shouldShow);
        if (!shouldShow) return;

        float bob = Mathf.Sin((Time.time * bobSpeed) + randomPhase) * bobHeight;
        transform.position = anchorPos + (Vector3.up * bob);
        transform.Rotate(0f, spinSpeed * Time.deltaTime, 0f, Space.World);
        transform.localScale = Vector3.one * indicatorScale;
    }

    void SetVisualsActive(bool active)
    {
        if (visualRoot == null) return;

        if (visualRoot == transform)
        {
            foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
            {
                if (r.enabled != active)
                    r.enabled = active;
            }
        }
        else if (visualRoot.gameObject.activeSelf != active)
        {
            visualRoot.gameObject.SetActive(active);
        }
    }
}