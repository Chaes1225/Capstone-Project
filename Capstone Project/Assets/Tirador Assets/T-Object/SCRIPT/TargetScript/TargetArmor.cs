using TMPro;
using UnityEngine;

/// <summary>
/// Makes a target "armored": a shot that is too weak bounces off it and does NOT break it or score.
///
/// ENERGY MODE (default, Tough Targets level): the target needs 'Required Energy' (joules). The shot's energy
/// comes from the PULL only (E = 1/2 k x^2), so every rock gives the same energy at the same pull. The target
/// shows its requirement above it, so the player learns to choose the pull.
///     100 J = about a third of the bar     225 J = about two thirds     324 J = nearly full
/// MASS MODE (untick Use Energy): the old rule, rocks lighter than 'Minimum Bullet Mass' bounce off.
///
/// SETUP: put this script on the ROOT of a target prefab (or a Prefab Variant) and add it to a level's
/// "Level Target Prefabs" list so armored and normal targets mix at random.
/// </summary>
public class TargetArmor : MonoBehaviour
{
    [Header("Armor")]
    [Tooltip("ON: the target needs enough ENERGY (the pull decides it). OFF: the old rule, the rock must be heavy enough.")]
    [SerializeField] private bool useEnergy = true;
    [Tooltip("Energy (joules) the shot needs to break this target. The full bar gives the Max Pull Energy set on the player (400 by default). 100 = about a third of the bar, 225 = about two thirds.")]
    [SerializeField] private float requiredEnergy = 3f;
    [Tooltip("Mass mode only. Rocks lighter than this (kg) bounce off. Small rock 0.03, medium 0.05, big 0.08.")]
    [SerializeField] private float minimumBulletMass = 0.06f;

    [Header("Requirement Label")]
    [Tooltip("Shows what the target needs (for example '150 J') above it. It always faces the player.")]
    [SerializeField] private bool showRequirementLabel = true;
    [SerializeField] private float labelHeightAboveTarget = 0.6f;
    [Tooltip("Text size. Lower it if the label looks too big.")]
    [SerializeField] private float labelFontSize = 4f;
    [Tooltip("Multiplies the label's final size in the world. 1 = normal, 0.5 = half. This ignores how big the target itself is scaled.")]
    [SerializeField] private float labelScale = 1f;
    [Tooltip("Makes the label bigger the farther the player is, so it stays readable. Turn off to keep one fixed size.")]
    [SerializeField] private bool labelGrowsWithDistance = true;
    [Tooltip("The most the label can grow with distance (1 = never grows).")]
    [SerializeField] private float labelMaxDistanceScale = 2f;
    [Tooltip("Text before the number in Energy mode. 'Needs ' gives 'Needs 324 J'. Leave empty for just '324 J'.")]
    [SerializeField] private string labelPrefix = "Needs ";
    [SerializeField] private Color labelColor = new Color(1f, 0.92f, 0.6f, 1f);

    [Header("Look")]
    [Tooltip("Tints the target so the player can tell it is armored.")]
    [SerializeField] private bool tintTarget = true;
    [SerializeField] private Color armorTint = new Color(0.55f, 0.62f, 0.75f, 1f);

    [Header("When A Rock Is Too Light")]
    [Tooltip("Mass mode text. In Energy mode the message is 'NOT ENOUGH ENERGY!'.")]
    [SerializeField] private string blockedMessage = "TOO LIGHT!";
    [SerializeField] private Color blockedMessageColor = new Color(1f, 0.45f, 0.35f, 1f);
    [Tooltip("Optional. Spawned where the rock bounces off (sparks, dust...).")]
    [SerializeField] private GameObject blockedEffectPrefab;
    [Tooltip("Optional. Played where the rock bounces off (a clang).")]
    [SerializeField] private AudioClip blockedSound;
    [Tooltip("Seconds before another message can appear, so scattershot pellets do not spam the screen.")]
    [SerializeField] private float messageCooldown = 0.4f;

    private float nextMessageTime;
    private Transform labelTransform;

    public float MinimumBulletMass => minimumBulletMass;
    public float RequiredEnergy => requiredEnergy;
    public bool UsesEnergy => useEnergy;

    /// <summary>True if this shot (rock mass and launch energy in joules) is strong enough to break the target.</summary>
    public bool CanBreak(float bulletMass, float launchEnergy)
    {
        if (useEnergy) return launchEnergy >= requiredEnergy - 0.01f;
        return bulletMass >= minimumBulletMass - 0.001f;
    }

    private void Start()
    {
        if (tintTarget) ApplyTint();
        if (showRequirementLabel) BuildRequirementLabel();
    }

    private void LateUpdate()
    {
        // The label always faces the player and keeps a readable size at any distance
        if (labelTransform == null) return;
        Camera cam = Camera.main;
        if (cam == null) return;
        labelTransform.rotation = cam.transform.rotation;
        float distance = Vector3.Distance(cam.transform.position, labelTransform.position);
        float s = labelScale;
        if (labelGrowsWithDistance) s *= Mathf.Clamp(distance / 10f, 1f, Mathf.Max(1f, labelMaxDistanceScale));

        // The label is a child of the target, so cancel the target's own scale. Then its size is the same on every target.
        Vector3 parentScale = transform.lossyScale;
        labelTransform.localScale = new Vector3(s / Mathf.Max(0.0001f, Mathf.Abs(parentScale.x)),
                                                s / Mathf.Max(0.0001f, Mathf.Abs(parentScale.y)),
                                                s / Mathf.Max(0.0001f, Mathf.Abs(parentScale.z)));
    }

    private void BuildRequirementLabel()
    {
        // Place it above the highest point of the target
        Bounds bounds = new Bounds(transform.position, Vector3.zero);
        bool any = false;
        Renderer[] renderers = GetComponentsInChildren<Renderer>();
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer r = renderers[i];
            if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
            if (!any) { bounds = r.bounds; any = true; }
            else bounds.Encapsulate(r.bounds);
        }

        GameObject go = new GameObject("RequirementLabel");
        go.transform.SetParent(transform, true);
        go.transform.position = new Vector3(bounds.center.x, bounds.max.y + labelHeightAboveTarget, bounds.center.z);

        TextMeshPro tmp = go.AddComponent<TextMeshPro>();
        tmp.text = useEnergy ? labelPrefix + PhysicsText.Energy(requiredEnergy) : PhysicsText.Mass(minimumBulletMass) + "+";
        tmp.fontSize = labelFontSize;
        tmp.fontStyle = FontStyles.Bold;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.enableWordWrapping = false;
        tmp.color = labelColor;
        tmp.outlineWidth = 0.25f;
        tmp.outlineColor = Color.black;
        TMP_FontAsset chalk = LessonUI.FindChalkFont();
        if (chalk != null) tmp.font = chalk;

        labelTransform = go.transform;
    }

    /// <summary>Called when a shot that is too weak hits the target.</summary>
    public void OnBlocked(Vector3 hitPoint, float bulletMass, float launchEnergy)
    {
        if (blockedEffectPrefab != null)
        {
            GameObject fx = Instantiate(blockedEffectPrefab, hitPoint, Quaternion.identity);
            Destroy(fx, 3f);
        }

        if (blockedSound != null)
        {
            AudioSource.PlayClipAtPoint(blockedSound, hitPoint);
        }
        else
        {
            TiradorSfx.PlayArmorClang(hitPoint);
        }

        if (Time.unscaledTime < nextMessageTime) return;
        nextMessageTime = Time.unscaledTime + messageCooldown;

        string text = useEnergy
            ? "NOT ENOUGH ENERGY!\nNeeds " + PhysicsText.Energy(requiredEnergy) + ", you gave " + PhysicsText.Energy(launchEnergy)
            : blockedMessage + "\nNeeds " + PhysicsText.Mass(minimumBulletMass) + " or more";
        FloatingWorldText.Spawn(hitPoint + Vector3.up * 0.6f, text, blockedMessageColor);
    }

    private void ApplyTint()
    {
        // Property block: tints without creating new materials. Both names cover the Built-in and URP shaders.
        MaterialPropertyBlock block = new MaterialPropertyBlock();
        Renderer[] renderers = GetComponentsInChildren<Renderer>();

        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer r = renderers[i];
            if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;

            r.GetPropertyBlock(block);
            block.SetColor("_Color", armorTint);
            block.SetColor("_BaseColor", armorTint);
            r.SetPropertyBlock(block);
        }
    }
}

/// <summary>A short text that floats up in the world, faces the camera and fades out. Used for "TOO LIGHT!".</summary>
public class FloatingWorldText : MonoBehaviour
{
    private TextMeshPro label;
    private float lifetime = 1.4f;
    private float age;
    private float riseSpeed = 1.2f;
    private Color baseColor;

    public static void Spawn(Vector3 position, string text, Color color)
    {
        GameObject go = new GameObject("FloatingWorldText");
        go.transform.position = position;

        TextMeshPro tmp = go.AddComponent<TextMeshPro>();
        TMP_FontAsset chalk = LessonUI.FindChalkFont();
        if (chalk != null) tmp.font = chalk;
        tmp.text = text;
        tmp.fontSize = 5f;
        tmp.fontStyle = FontStyles.Bold;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.enableWordWrapping = false;
        tmp.color = color;
        tmp.outlineWidth = 0.25f;
        tmp.outlineColor = Color.black;

        FloatingWorldText floating = go.AddComponent<FloatingWorldText>();
        floating.label = tmp;
        floating.baseColor = color;
    }

    private void Update()
    {
        age += Time.unscaledDeltaTime;
        transform.position += Vector3.up * riseSpeed * Time.unscaledDeltaTime;

        Camera cam = Camera.main;
        if (cam != null)
        {
            // Face the camera and grow with distance so it stays readable across the map
            transform.rotation = cam.transform.rotation;
            float distance = Vector3.Distance(cam.transform.position, transform.position);
            transform.localScale = Vector3.one * Mathf.Clamp(distance / 10f, 1f, 4f);
        }

        float fade = Mathf.Clamp01(1f - (age / lifetime));
        Color c = baseColor;
        c.a = fade;
        label.color = c;

        if (age >= lifetime) Destroy(gameObject);
    }
}