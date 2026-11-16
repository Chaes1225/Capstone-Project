using TMPro;
using UnityEngine;

/// <summary>
/// Makes a target "heavy": rocks lighter than 'Minimum Bullet Mass' bounce off it and do NOT break it or score.
///
/// SETUP: open a target prefab (or make a Prefab Variant of one), put this script on the ROOT object, and set
/// the minimum mass. Rock weights: small 1.2, medium 1.8, big 2.5.
///     2.0 = only the big rock breaks it     1.5 = medium or big rock
/// Add the heavy version to a level's "Level Target Prefabs" list so heavy and normal targets mix at random.
/// </summary>
public class TargetArmor : MonoBehaviour
{
    [Header("Armor")]
    [Tooltip("Rocks lighter than this (kg) bounce off. Small rock 1.2, medium 1.8, big 2.5. 2.0 = big rock only.")]
    [SerializeField] private float minimumBulletMass = 2f;

    [Header("Look")]
    [Tooltip("Tints the target so the player can tell it is armored.")]
    [SerializeField] private bool tintTarget = true;
    [SerializeField] private Color armorTint = new Color(0.55f, 0.62f, 0.75f, 1f);

    [Header("When A Rock Is Too Light")]
    [SerializeField] private string blockedMessage = "TOO LIGHT!";
    [SerializeField] private Color blockedMessageColor = new Color(1f, 0.45f, 0.35f, 1f);
    [Tooltip("Optional. Spawned where the rock bounces off (sparks, dust...).")]
    [SerializeField] private GameObject blockedEffectPrefab;
    [Tooltip("Optional. Played where the rock bounces off (a clang).")]
    [SerializeField] private AudioClip blockedSound;
    [Tooltip("Seconds before another message can appear, so scattershot pellets do not spam the screen.")]
    [SerializeField] private float messageCooldown = 0.4f;

    private float nextMessageTime;

    public float MinimumBulletMass => minimumBulletMass;

    /// <summary>True if a rock of this mass is heavy enough to break the target.</summary>
    public bool CanBreak(float bulletMass)
    {
        return bulletMass >= minimumBulletMass - 0.001f;
    }

    private void Start()
    {
        if (tintTarget) ApplyTint();
    }

    /// <summary>Called when a rock that is too light hits the target.</summary>
    public void OnBlocked(Vector3 hitPoint, float bulletMass)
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

        string text = blockedMessage + "\nNeeds " + minimumBulletMass.ToString("0.0") + " kg or more";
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