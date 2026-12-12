using System.Collections.Generic;
using UnityEngine;

public class WindVFXController : MonoBehaviour
{
    [Header("References")]
    [Tooltip("I-drag dito ang Player object na may PlayerThrow script.")]
    public PlayerThrow playerThrow;

    [Header("Direction Angles (Y-Axis Rotation)")]
    [Tooltip("Y rotation kapag papuntang KANAN (+X) ang hangin.")]
    public float rightYRotation = 90f;
    [Tooltip("Y rotation kapag papuntang KALIWA (-X) ang hangin.")]
    public float leftYRotation = -90f;
    [Tooltip("I-check ito kung baliktad ang lipad ng hangin kumpara sa Arrow UI.")]
    public bool invertDirection = false;

    [Header("Wind Speed Sync (m/s)")]
    [Tooltip("Itago ang hangin VFX kapag 0 m/s (hal. sa 2-Player mode).")]
    public bool hideWhenZeroWind = true;
    [Tooltip("Itugma ito sa pinakamataas na m/s sa laro mo (hal. 8 o 10 m/s).")]
    public float referenceMaxWind = 8f;

    [Header("Playback Speed Scaling")]
    public bool scaleSpeedWithWind = true;
    [Tooltip("Bilis ng galaw kapag mahina pa lang ang hangin (1 m/s).")]
    public float minPlaybackSpeed = 0.22f;
    [Tooltip("Bilis ng galaw kapag sagad na ang hangin.")]
    public float maxPlaybackSpeed = 1.35f;

    [Header("Particle Density / Emission Scaling")]
    [Tooltip("Binabawasan ang dami ng lumilipad na particles kapag mahina pa ang hangin.")]
    public bool scaleEmissionWithWind = true;
    [Range(0.05f, 1f)]
    public float minEmissionMultiplier = 0.15f;
    [Range(0.1f, 2f)]
    public float maxEmissionMultiplier = 1.0f;

    [Header("Wind Intensity Tiers (Para hindi mukhang bagyo sa simula)")]
    [Tooltip("Kapag naka-check, unti-unting bubukas ang dahon, petals, at fast trails habang lumalakas ang m/s.")]
    public bool useWindTiers = true;
    [Tooltip("Simula ng katamtamang hangin (m/s): bubukas ang grass blades at konting dahon/petals.")]
    public float moderateWindThreshold = 2.5f;
    [Tooltip("Simula ng malakas na hangin (m/s): bubukas lahat ng dahon at _Fast wind trails.")]
    public float strongWindThreshold = 5.0f;

    private struct ParticleEntry
    {
        public ParticleSystem ps;
        public float baseRateOverTime;
        public float baseRateOverDistance;
        public int tier; // 0 = Light Breeze, 1 = Moderate Wind, 2 = Strong Wind
    }

    private readonly List<ParticleEntry> entries = new List<ParticleEntry>();
    private float lastWindX = float.NaN;
    private bool lastInvertState;

    void Awake()
    {
        if (playerThrow == null)
            playerThrow = FindObjectOfType<PlayerThrow>();

        CacheAndClassifyParticles();
        lastInvertState = invertDirection;
    }

    void CacheAndClassifyParticles()
    {
        entries.Clear();
        ParticleSystem[] found = GetComponentsInChildren<ParticleSystem>(true);

        int leafCounter = 0;
        int petalCounter = 0;

        for (int i = 0; i < found.Length; i++)
        {
            ParticleSystem ps = found[i];
            if (ps == null) continue;

            var emission = ps.emission;
            string lowerName = ps.gameObject.name.ToLowerInvariant();

            int tier = 0;
            if (lowerName.Contains("fast"))
            {
                // _02_Fast flows at trails: lalabas lang kapag malakas na talaga ang hangin
                tier = 2;
            }
            else if (lowerName.Contains("leaf") || lowerName.Contains("leaves"))
            {
                // Unang 2 leaf emitters sa moderate wind; natitirang 4 sa strong wind
                tier = (leafCounter < 2) ? 1 : 2;
                leafCounter++;
            }
            else if (lowerName.Contains("petal"))
            {
                // Unang petal emitter sa moderate wind; natitira sa strong wind
                tier = (petalCounter < 1) ? 1 : 2;
                petalCounter++;
            }
            else if (lowerName.Contains("grass"))
            {
                tier = 1;
            }

            entries.Add(new ParticleEntry
            {
                ps = ps,
                baseRateOverTime = emission.rateOverTimeMultiplier,
                baseRateOverDistance = emission.rateOverDistanceMultiplier,
                tier = tier
            });
        }
    }

    void Update()
    {
        if (playerThrow == null) return;

        float currentWindX = playerThrow.windForce.x;

        if (!Mathf.Approximately(currentWindX, lastWindX) || invertDirection != lastInvertState)
        {
            lastWindX = currentWindX;
            lastInvertState = invertDirection;
            ApplyWindToVFX(currentWindX);
        }
    }

    public void ApplyWindToVFX(float windX)
    {
        float absWind = Mathf.Abs(windX);
        bool hasWind = absWind > 0.01f;

        if (!hasWind && hideWhenZeroWind)
        {
            StopAllParticles(true);
            return;
        }

        bool goingRight = windX > 0f;
        if (invertDirection) goingRight = !goingRight;

        Vector3 euler = transform.localEulerAngles;
        euler.y = goingRight ? rightYRotation : leftYRotation;
        transform.localEulerAngles = euler;

        float rawT = Mathf.Clamp01(absWind / Mathf.Max(0.1f, referenceMaxWind));
        float smoothT = Mathf.SmoothStep(0f, 1f, rawT);

        float simSpeed = Mathf.Lerp(minPlaybackSpeed, maxPlaybackSpeed, smoothT);
        float emissionMult = Mathf.Lerp(minEmissionMultiplier, maxEmissionMultiplier, smoothT);

        for (int i = 0; i < entries.Count; i++)
        {
            ParticleEntry entry = entries[i];
            if (entry.ps == null) continue;

            bool tierAllowed = IsTierAllowed(entry.tier, absWind, hasWind);

            if (!tierAllowed)
            {
                if (entry.ps.isPlaying)
                    entry.ps.Stop(false, ParticleSystemStopBehavior.StopEmitting);
                continue;
            }

            if (scaleSpeedWithWind)
            {
                var main = entry.ps.main;
                main.simulationSpeed = simSpeed;
            }

            if (scaleEmissionWithWind)
            {
                var emission = entry.ps.emission;
                emission.rateOverTimeMultiplier = entry.baseRateOverTime * emissionMult;
                emission.rateOverDistanceMultiplier = entry.baseRateOverDistance * emissionMult;
            }

            if (!entry.ps.isPlaying)
                entry.ps.Play(false);
        }
    }

    bool IsTierAllowed(int tier, float absWind, bool hasWind)
    {
        if (!useWindTiers)
            return hasWind || !hideWhenZeroWind;

        switch (tier)
        {
            case 0: return hasWind || !hideWhenZeroWind;
            case 1: return absWind >= moderateWindThreshold;
            case 2: return absWind >= strongWindThreshold;
            default: return hasWind;
        }
    }

    void StopAllParticles(bool clearExisting)
    {
        ParticleSystemStopBehavior behavior = clearExisting
            ? ParticleSystemStopBehavior.StopEmittingAndClear
            : ParticleSystemStopBehavior.StopEmitting;

        for (int i = 0; i < entries.Count; i++)
        {
            if (entries[i].ps != null && entries[i].ps.isPlaying)
                entries[i].ps.Stop(false, behavior);
        }
    }
}