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

    [Header("Wind Speed & Visibility")]
    [Tooltip("Itago ang hangin VFX kapag 0 m/s (hal. sa 2-Player mode).")]
    public bool hideWhenZeroWind = true;
    [Tooltip("I-adjust ang bilis ng lipad ng particles base sa lakas ng hangin (m/s).")]
    public bool scaleSpeedWithWind = true;
    public float minPlaybackSpeed = 0.6f;
    public float maxPlaybackSpeed = 2.0f;
    public float referenceMaxWind = 12f;

    private ParticleSystem[] allParticles;
    private float lastWindX = float.NaN;
    private bool lastInvertState;

    void Awake()
    {
        if (playerThrow == null)
            playerThrow = FindObjectOfType<PlayerThrow>();

        allParticles = GetComponentsInChildren<ParticleSystem>(true);
        lastInvertState = invertDirection;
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
        bool hasWind = Mathf.Abs(windX) > 0.01f;

        if (hideWhenZeroWind)
        {
            SetParticlesPlaying(hasWind);
            if (!hasWind) return;
        }

        bool goingRight = windX > 0f;
        if (invertDirection) goingRight = !goingRight;

        Vector3 euler = transform.localEulerAngles;
        euler.y = goingRight ? rightYRotation : leftYRotation;
        transform.localEulerAngles = euler;

        if (scaleSpeedWithWind && allParticles != null)
        {
            float t = Mathf.Clamp01(Mathf.Abs(windX) / Mathf.Max(0.1f, referenceMaxWind));
            float simSpeed = Mathf.Lerp(minPlaybackSpeed, maxPlaybackSpeed, t);

            for (int i = 0; i < allParticles.Length; i++)
            {
                if (allParticles[i] == null) continue;
                var main = allParticles[i].main;
                main.simulationSpeed = simSpeed;
            }
        }
    }

    void SetParticlesPlaying(bool play)
    {
        if (allParticles == null) return;

        for (int i = 0; i < allParticles.Length; i++)
        {
            if (allParticles[i] == null) continue;

            if (play)
            {
                if (!allParticles[i].isPlaying)
                    allParticles[i].Play(true);
            }
            else
            {
                if (allParticles[i].isPlaying)
                    allParticles[i].Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
        }
    }
}