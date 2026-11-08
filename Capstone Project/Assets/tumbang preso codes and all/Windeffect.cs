using UnityEngine;

// Gumagawa ng mga puting guhit na lumilipad sa hangin.
// Sumusunod sa direksyon at lakas ng windForce ng PlayerThrow.
public class WindEffect : MonoBehaviour
{
    [Header("References")]
    public PlayerThrow player;            // Kukunin dito ang windForce
    public Transform followTarget;        // Karaniwan ay Main Camera o Player (para laging nasa paligid mo ang hangin)

    [Header("Look")]
    public Material windMaterial;         // Optional. Kung blangko, gagamit ng simpleng puting material
    public Color color = new Color(1f, 1f, 1f, 0.6f);
    public float particleSize = 0.06f;
    public float streakLength = 3f;       // Haba ng guhit
    public Vector3 areaSize = new Vector3(40f, 12f, 40f);

    [Header("Strength")]
    public float speedMultiplier = 1f;    // Bilis ng particles = windForce.x * ito
    public float particlesPerWindUnit = 8f; // Dami ng particles bawat lakas ng hangin
    public float smoothing = 3f;          // Bilis ng pagbabago kapag nag-iiba ang hangin (level 6)

    private ParticleSystem ps;
    private float currentWind;

    void Awake()
    {
        ps = GetComponent<ParticleSystem>();
        if (ps == null) ps = gameObject.AddComponent<ParticleSystem>();

        ps.Stop();

        var main = ps.main;
        main.loop = true;
        main.playOnAwake = false;
        main.startLifetime = 2.5f;
        main.startSpeed = 0f;
        main.startSize = particleSize;
        main.startColor = color;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 800;

        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = areaSize;

        var emission = ps.emission;
        emission.enabled = true;
        emission.rateOverTime = 0f;

        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.World;
        vel.x = 0f;
        vel.y = 0f;
        vel.z = 0f;

        // Fade in/out para hindi biglang lumilitaw
        var col = ps.colorOverLifetime;
        col.enabled = true;
        Gradient g = new Gradient();
        g.SetKeys(
            new GradientColorKey[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new GradientAlphaKey[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(1f, 0.8f), new GradientAlphaKey(0f, 1f) }
        );
        col.color = g;

        var r = ps.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Stretch;
        r.velocityScale = 0f;
        r.lengthScale = streakLength;
        r.material = windMaterial != null ? windMaterial : new Material(Shader.Find("Sprites/Default"));

        ps.Play();
    }

    void Update()
    {
        if (player == null) return;

        // Smooth na pagbabago ng hangin
        currentWind = Mathf.Lerp(currentWind, player.windForce.x, Time.deltaTime * smoothing);

        float strength = Mathf.Abs(currentWind);

        var emission = ps.emission;
        emission.rateOverTime = strength < 0.1f ? 0f : strength * particlesPerWindUnit;

        var vel = ps.velocityOverLifetime;
        vel.x = currentWind * speedMultiplier;
    }

    void LateUpdate()
    {
        if (followTarget != null)
            transform.position = followTarget.position;
    }
}