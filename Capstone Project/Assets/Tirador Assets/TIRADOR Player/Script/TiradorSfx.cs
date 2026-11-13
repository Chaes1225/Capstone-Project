using UnityEngine;

/// <summary>
/// Sound effects for Tirador. Assign a clip on the Tirador Sfx object to replace a sound.
/// Any slot left empty keeps the built-in default.
/// </summary>
public class TiradorSfx : MonoBehaviour
{
    public static TiradorSfx Instance { get; private set; }

    const int SampleRate = 44100;
    const int VoiceCount = 12;

    [Header("Shooting")]
    [Tooltip("Played when the slingshot is pulled. Empty uses the default draw.")]
    [SerializeField] private AudioClip drawSound;
    [Range(0f, 1f)] [SerializeField] private float drawVolume = 0.45f;
    [Tooltip("Played when the force bar reaches a full pull. Empty uses the default tick.")]
    [SerializeField] private AudioClip fullPowerSound;
    [Range(0f, 1f)] [SerializeField] private float fullPowerVolume = 0.35f;
    [Tooltip("Played when a rock is fired. Empty uses the default slingshot snap.")]
    [SerializeField] private AudioClip shotSound;
    [Range(0f, 1f)] [SerializeField] private float shotVolume = 1f;
    [Tooltip("Played when firing with no rocks. Empty uses the default click.")]
    [SerializeField] private AudioClip emptySound;
    [Range(0f, 1f)] [SerializeField] private float emptyVolume = 0.55f;

    [Header("Pickups and Hits")]
    [Tooltip("Played when a rock is picked up. Empty uses the default chime.")]
    [SerializeField] private AudioClip pickupSound;
    [Range(0f, 1f)] [SerializeField] private float pickupVolume = 0.55f;
    [Tooltip("Played when a power-up is collected. Empty uses the default sting.")]
    [SerializeField] private AudioClip powerUpSound;
    [Range(0f, 1f)] [SerializeField] private float powerUpVolume = 0.7f;
    [Tooltip("Played when a rock bounces off the world. Empty uses the default thud.")]
    [SerializeField] private AudioClip hitSound;
    [Range(0f, 1f)] [SerializeField] private float hitVolume = 1f;
    [Tooltip("Played when a target breaks. Empty uses the default crack.")]
    [SerializeField] private AudioClip breakSound;
    [Range(0f, 1f)] [SerializeField] private float breakVolume = 0.95f;
    [Tooltip("Played when a rock is too light for an armored target. Empty uses the default clang.")]
    [SerializeField] private AudioClip armorSound;
    [Range(0f, 1f)] [SerializeField] private float armorVolume = 0.8f;
    [Tooltip("Played when a friendly target is hit. Empty uses the default penalty tone.")]
    [SerializeField] private AudioClip penaltySound;
    [Range(0f, 1f)] [SerializeField] private float penaltyVolume = 0.85f;

    [Header("Round")]
    [Tooltip("Played when a level is cleared. Empty uses the default win phrase.")]
    [SerializeField] private AudioClip winSound;
    [Range(0f, 1f)] [SerializeField] private float winVolume = 0.75f;
    [Tooltip("Played when a level is failed. Empty uses the default fail phrase.")]
    [SerializeField] private AudioClip failSound;
    [Range(0f, 1f)] [SerializeField] private float failVolume = 0.7f;

    AudioSource[] voices;
    int nextVoice;

    AudioClip drawClip;
    AudioClip fullPowerClip;
    AudioClip shotClip;
    AudioClip emptyClip;
    AudioClip pickupClip;
    AudioClip powerUpClip;
    AudioClip impactClip;
    AudioClip breakClip;
    AudioClip clangClip;
    AudioClip penaltyClip;
    AudioClip winClip;
    AudioClip failClip;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AutoCreate()
    {
        Ensure();
    }

    public static TiradorSfx Ensure()
    {
        if (Instance != null) return Instance;

        TiradorSfx existing = FindObjectOfType<TiradorSfx>();
        if (existing != null) return existing;

        GameObject host = new GameObject("TiradorSfx");
        return host.AddComponent<TiradorSfx>();
    }

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            // A scene copy holds the clips assigned in the Inspector. Copy those onto the
            // object that is already playing, then remove the duplicate.
            Instance.CopySettingsFrom(this);
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);

        voices = new AudioSource[VoiceCount];
        for (int i = 0; i < VoiceCount; i++)
        {
            GameObject voiceObject = new GameObject("Voice " + i);
            voiceObject.transform.SetParent(transform, false);
            AudioSource source = voiceObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.dopplerLevel = 0f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 2f;
            source.maxDistance = 28f;
            voices[i] = source;
        }

        drawClip = MakeDraw();
        fullPowerClip = MakeToneTick(980f, 0.06f, 28f);
        shotClip = MakeShot();
        emptyClip = MakeEmpty();
        pickupClip = MakePickup();
        powerUpClip = MakePowerUp();
        impactClip = MakeImpact();
        breakClip = MakeBreak();
        clangClip = MakeClang();
        penaltyClip = MakePenalty();
        winClip = MakeWin();
        failClip = MakeFail();
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    void CopySettingsFrom(TiradorSfx other)
    {
        drawSound = other.drawSound;
        drawVolume = other.drawVolume;
        fullPowerSound = other.fullPowerSound;
        fullPowerVolume = other.fullPowerVolume;
        shotSound = other.shotSound;
        shotVolume = other.shotVolume;
        emptySound = other.emptySound;
        emptyVolume = other.emptyVolume;
        pickupSound = other.pickupSound;
        pickupVolume = other.pickupVolume;
        powerUpSound = other.powerUpSound;
        powerUpVolume = other.powerUpVolume;
        hitSound = other.hitSound;
        hitVolume = other.hitVolume;
        breakSound = other.breakSound;
        breakVolume = other.breakVolume;
        armorSound = other.armorSound;
        armorVolume = other.armorVolume;
        penaltySound = other.penaltySound;
        penaltyVolume = other.penaltyVolume;
        winSound = other.winSound;
        winVolume = other.winVolume;
        failSound = other.failSound;
        failVolume = other.failVolume;
    }

    AudioClip Choose(AudioClip custom, AudioClip fallback)
    {
        return custom != null ? custom : fallback;
    }

    /// <summary>Custom clips play at their recorded pitch. Defaults still shift with force.</summary>
    float Pitch(AudioClip custom, float defaultPitch)
    {
        return custom != null ? 1f : defaultPitch;
    }

    public static void PlayDraw()
    {
        TiradorSfx sfx = Ensure();
        sfx.Play2D(sfx.Choose(sfx.drawSound, sfx.drawClip), sfx.drawVolume, sfx.Pitch(sfx.drawSound, 1f));
    }

    public static void PlayFullPower()
    {
        TiradorSfx sfx = Ensure();
        sfx.Play2D(sfx.Choose(sfx.fullPowerSound, sfx.fullPowerClip), sfx.fullPowerVolume, sfx.Pitch(sfx.fullPowerSound, 1f));
    }

    /// <param name="force01">0 at minimum slingshot pull, 1 at maximum.</param>
    public static void PlayShot(float force01, bool scatter)
    {
        TiradorSfx sfx = Ensure();
        float power = Mathf.Clamp01(force01);
        float pitch = Mathf.Lerp(0.86f, 1.18f, power);
        float volume = Mathf.Lerp(0.62f, 1f, power);
        if (scatter)
        {
            pitch *= 0.92f;
            volume = 1f;
        }

        sfx.Play2D(sfx.Choose(sfx.shotSound, sfx.shotClip), volume * sfx.shotVolume, sfx.Pitch(sfx.shotSound, pitch));
    }

    public static void PlayEmpty()
    {
        TiradorSfx sfx = Ensure();
        sfx.Play2D(sfx.Choose(sfx.emptySound, sfx.emptyClip), sfx.emptyVolume, sfx.Pitch(sfx.emptySound, Random.Range(0.94f, 1.06f)));
    }

    public static void PlayPickup()
    {
        TiradorSfx sfx = Ensure();
        sfx.Play2D(sfx.Choose(sfx.pickupSound, sfx.pickupClip), sfx.pickupVolume, sfx.Pitch(sfx.pickupSound, Random.Range(0.96f, 1.05f)));
    }

    public static void PlayPowerUp()
    {
        TiradorSfx sfx = Ensure();
        sfx.Play2D(sfx.Choose(sfx.powerUpSound, sfx.powerUpClip), sfx.powerUpVolume, sfx.Pitch(sfx.powerUpSound, 1f));
    }

    public static void PlayRockHit(Vector3 position, float speed)
    {
        TiradorSfx sfx = Ensure();
        float power = Mathf.InverseLerp(1.5f, 18f, speed);
        if (power <= 0.02f) return;

        float volume = Mathf.Lerp(0.25f, 0.85f, power) * sfx.hitVolume;
        float pitch = Mathf.Lerp(1.25f, 0.78f, power);
        sfx.Play3D(sfx.Choose(sfx.hitSound, sfx.impactClip), position, volume, sfx.Pitch(sfx.hitSound, pitch));
    }

    public static void PlayTargetBreak(Vector3 position)
    {
        TiradorSfx sfx = Ensure();
        float pitch = Random.Range(0.94f, 1.06f);
        sfx.Play3D(sfx.Choose(sfx.breakSound, sfx.breakClip), position, sfx.breakVolume, sfx.Pitch(sfx.breakSound, pitch));
    }

    public static void PlayArmorClang(Vector3 position)
    {
        TiradorSfx sfx = Ensure();
        float pitch = Random.Range(0.92f, 1.08f);
        sfx.Play3D(sfx.Choose(sfx.armorSound, sfx.clangClip), position, sfx.armorVolume, sfx.Pitch(sfx.armorSound, pitch));
    }

    public static void PlayPenalty(Vector3 position)
    {
        TiradorSfx sfx = Ensure();
        sfx.Play3D(sfx.Choose(sfx.penaltySound, sfx.penaltyClip), position, sfx.penaltyVolume, sfx.Pitch(sfx.penaltySound, 1f));
    }

    public static void PlayWin()
    {
        TiradorSfx sfx = Ensure();
        sfx.Play2D(sfx.Choose(sfx.winSound, sfx.winClip), sfx.winVolume, sfx.Pitch(sfx.winSound, 1f));
    }

    public static void PlayFail()
    {
        TiradorSfx sfx = Ensure();
        sfx.Play2D(sfx.Choose(sfx.failSound, sfx.failClip), sfx.failVolume, sfx.Pitch(sfx.failSound, 1f));
    }

    void Play2D(AudioClip clip, float volume, float pitch)
    {
        AudioSource source = NextVoice();
        source.spatialBlend = 0f;
        source.pitch = pitch;
        source.PlayOneShot(clip, volume);
    }

    void Play3D(AudioClip clip, Vector3 position, float volume, float pitch)
    {
        AudioSource source = NextVoice();
        source.transform.position = position;
        source.spatialBlend = 1f;
        source.pitch = pitch;
        source.PlayOneShot(clip, volume);
    }

    AudioSource NextVoice()
    {
        for (int i = 0; i < VoiceCount; i++)
        {
            int index = (nextVoice + i) % VoiceCount;
            if (!voices[index].isPlaying)
            {
                nextVoice = index + 1;
                return voices[index];
            }
        }

        AudioSource stolen = voices[nextVoice % VoiceCount];
        nextVoice++;
        stolen.Stop();
        return stolen;
    }

    static AudioClip MakeClip(string name, float seconds, System.Func<float, float, float> sampleAt)
    {
        int count = Mathf.CeilToInt(seconds * SampleRate);
        float[] data = new float[count];
        float peak = 0.0001f;

        for (int i = 0; i < count; i++)
        {
            float time = i / (float)SampleRate;
            data[i] = sampleAt(time, seconds);
            peak = Mathf.Max(peak, Mathf.Abs(data[i]));
        }

        float gain = 0.9f / peak;
        for (int i = 0; i < count; i++)
        {
            data[i] = Mathf.Clamp(data[i] * gain, -1f, 1f);
        }

        AudioClip clip = AudioClip.Create(name, count, 1, SampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }

    static float Sine(float phase)
    {
        return Mathf.Sin(phase * Mathf.PI * 2f);
    }

    static float Note(float time, float start, float freq, float decay)
    {
        float local = time - start;
        if (local < 0f) return 0f;
        return Sine(freq * local) * Mathf.Exp(-local * decay);
    }

    static AudioClip MakeDraw()
    {
        uint noise = 0x51A7u;
        float low = 0f;
        return MakeClip("Tirador Draw", 0.16f, (time, duration) =>
        {
            noise = noise * 1664525u + 1013904223u;
            float white = ((noise >> 8) & 0xFFFF) / 32768f - 1f;
            float open = Mathf.Clamp01(time / 0.03f);
            float close = 1f - Mathf.Clamp01((time - 0.05f) / (duration - 0.05f));
            low += (white - low) * 0.18f;
            float freq = Mathf.Lerp(180f, 640f, time / duration);
            return (low * 0.65f + Sine(freq * time) * 0.2f) * open * close;
        });
    }

    static AudioClip MakeToneTick(float freq, float seconds, float decay)
    {
        return MakeClip("Tirador Tick", seconds, (time, duration) =>
        {
            return Sine(freq * time) * Mathf.Exp(-time * decay);
        });
    }

    static AudioClip MakeShot()
    {
        uint noise = 0xC0FFEEu;
        float low = 0f;
        float phase = 0f;

        return MakeClip("Tirador Shot", 0.34f, (time, duration) =>
        {
            noise = noise * 1664525u + 1013904223u;
            float white = ((noise >> 8) & 0xFFFF) / 32768f - 1f;
            low += (white - low) * 0.42f;

            float freq = Mathf.Lerp(460f, 95f, 1f - Mathf.Exp(-time * 16f));
            phase += freq / SampleRate;
            float body = Sine(phase) * Mathf.Exp(-time * 9f);
            float buzz = Sine(phase * 2.03f) * Mathf.Exp(-time * 14f) * 0.28f;
            float snap = low * Mathf.Exp(-time * 38f) * 0.85f;
            float thump = Sine(72f * time) * Mathf.Exp(-time * 20f) * 0.7f;
            return body * 0.7f + buzz + snap + thump;
        });
    }

    static AudioClip MakeEmpty()
    {
        uint noise = 0x1111u;
        return MakeClip("Tirador Empty", 0.07f, (time, duration) =>
        {
            noise = noise * 1664525u + 1013904223u;
            float white = ((noise >> 8) & 0xFFFF) / 32768f - 1f;
            return Sine(210f * time) * Mathf.Exp(-time * 55f) * 0.6f + white * Mathf.Exp(-time * 80f) * 0.25f;
        });
    }

    static AudioClip MakePickup()
    {
        return MakeClip("Tirador Pickup", 0.22f, (time, duration) =>
        {
            return Note(time, 0f, 740f, 18f) * 0.7f + Note(time, 0.07f, 1110f, 16f);
        });
    }

    static AudioClip MakePowerUp()
    {
        return MakeClip("Tirador Power Up", 0.42f, (time, duration) =>
        {
            return Note(time, 0f, 523f, 10f) * 0.7f
                + Note(time, 0.08f, 659f, 10f) * 0.75f
                + Note(time, 0.16f, 784f, 9f) * 0.85f
                + Note(time, 0.24f, 1046f, 8f);
        });
    }

    static AudioClip MakeImpact()
    {
        uint noise = 0xABCDu;
        float low = 0f;
        return MakeClip("Tirador Impact", 0.14f, (time, duration) =>
        {
            noise = noise * 1664525u + 1013904223u;
            float white = ((noise >> 8) & 0xFFFF) / 32768f - 1f;
            low += (white - low) * 0.55f;
            float thud = Sine(110f * time) * Mathf.Exp(-time * 22f);
            return thud * 0.8f + low * Mathf.Exp(-time * 40f);
        });
    }

    static AudioClip MakeBreak()
    {
        uint noise = 0xBEEFu;
        float low = 0f;
        return MakeClip("Tirador Break", 0.28f, (time, duration) =>
        {
            noise = noise * 1664525u + 1013904223u;
            float white = ((noise >> 8) & 0xFFFF) / 32768f - 1f;
            low += (white - low) * 0.7f;

            float crack = 0f;
            if (time < 0.015f) crack = white;
            if (time > 0.035f && time < 0.05f) crack += white * 0.6f;

            float ring = Sine(540f * time) * Mathf.Exp(-time * 12f) * 0.35f;
            float body = low * Mathf.Exp(-time * 9f);
            return crack * 0.8f + body * 0.7f + ring;
        });
    }

    static AudioClip MakeClang()
    {
        uint noise = 0xC1A6u;
        return MakeClip("Tirador Clang", 0.18f, (time, duration) =>
        {
            noise = noise * 1664525u + 1013904223u;
            float white = ((noise >> 8) & 0xFFFF) / 32768f - 1f;
            float ring = Sine(680f * time) * 0.5f + Sine(1040f * time) * 0.35f + Sine(1510f * time) * 0.2f;
            float hit = white * Mathf.Exp(-time * 70f) * 0.4f;
            return (ring + hit) * Mathf.Exp(-time * 14f);
        });
    }

    static AudioClip MakePenalty()
    {
        return MakeClip("Tirador Penalty", 0.32f, (time, duration) =>
        {
            float drop = Mathf.Lerp(220f, 90f, time / duration);
            float tone = Sine(drop * time) * 0.7f + Sine(drop * 1.06f * time) * 0.4f;
            return tone * Mathf.Exp(-time * 6f);
        });
    }

    static AudioClip MakeWin()
    {
        return MakeClip("Tirador Win", 0.7f, (time, duration) =>
        {
            return Note(time, 0f, 523f, 6f) * 0.55f
                + Note(time, 0.12f, 659f, 6f) * 0.6f
                + Note(time, 0.24f, 784f, 5.5f) * 0.7f
                + Note(time, 0.38f, 1046f, 4.5f);
        });
    }

    static AudioClip MakeFail()
    {
        return MakeClip("Tirador Fail", 0.55f, (time, duration) =>
        {
            return Note(time, 0f, 392f, 5f) * 0.7f
                + Note(time, 0.14f, 311f, 5f) * 0.75f
                + Note(time, 0.3f, 196f, 4f);
        });
    }
}
