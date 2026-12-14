using UnityEngine;

/// <summary>
/// Sound effects for Tirador. Assign a clip on the Tirador Sfx object to replace a sound.
/// Any slot left empty keeps the built-in default.
/// </summary>
public class TiradorSfx : MonoBehaviour
{
    public static TiradorSfx Instance { get; private set; }

    // ---------- Sound effects volume (the SFX slider in your settings) ----------
    private const string SfxKey = "TiradorSfxVolume";
    private static float sfxVolume = -1f;

    /// <summary>0 to 1. Saved between sessions. Scales every sound this script plays (not the music).</summary>
    public static float SfxVolume
    {
        get
        {
            if (sfxVolume < 0f) sfxVolume = PlayerPrefs.GetFloat(SfxKey, 1f);
            return sfxVolume;
        }
    }

    public static void SetSfxVolume(float value)
    {
        sfxVolume = Mathf.Clamp01(value);
        PlayerPrefs.SetFloat(SfxKey, sfxVolume);
        if (Instance != null) Instance.ApplyLiveSfxVolume();
    }

    private void ApplyLiveSfxVolume()
    {
        // The looping stretch creak is already playing, so it needs the new volume straight away
        if (drawSource != null) drawSource.volume = drawVolume * SfxVolume;
    }

    const int SampleRate = 44100;
    const int VoiceCount = 12;

    [Header("Slingshot feel")]
    [Tooltip("Pitch of the stretch creak at no pull / full pull (only for the built-in creak).")]
    [SerializeField] private float stretchMinPitch = 0.7f;
    [SerializeField] private float stretchMaxPitch = 1.7f;
    [Tooltip("Played when the aim is cancelled (right click). Empty uses the default slack-rubber flub.")]
    [SerializeField] private AudioClip cancelSound;
    [Range(0f, 1f)][SerializeField] private float cancelVolume = 0.6f;
    [Tooltip("Off = no sound at all when there is no rock to fire. Turn on for a dry click.")]
    [SerializeField] private bool playEmptyClick = false;
    [Tooltip("Same sound can not start twice within this many seconds (stops doubled sounds if two scripts ask for it).")]
    [SerializeField] private float duplicateGuardSeconds = 0.05f;

    [Header("Shooting")]
    [Tooltip("Looping stretch creak while the slingshot is pulled. Empty uses the default rubber creak.")]
    [SerializeField] private AudioClip drawSound;
    [Range(0f, 1f)][SerializeField] private float drawVolume = 0.45f;
    [Tooltip("Played when the force bar reaches a full pull. Empty uses the default tick.")]
    [SerializeField] private AudioClip fullPowerSound;
    [Range(0f, 1f)][SerializeField] private float fullPowerVolume = 0.35f;
    [Tooltip("Played when a rock is fired. Empty uses the default slingshot snap.")]
    [SerializeField] private AudioClip shotSound;
    [Range(0f, 1f)][SerializeField] private float shotVolume = 1f;
    [Tooltip("Played when firing with no rocks. Empty uses the default click.")]
    [SerializeField] private AudioClip emptySound;
    [Range(0f, 1f)][SerializeField] private float emptyVolume = 0.55f;

    [Header("Pickups and Hits")]
    [Tooltip("Played when a rock is picked up. Empty uses the default chime.")]
    [SerializeField] private AudioClip pickupSound;
    [Range(0f, 1f)][SerializeField] private float pickupVolume = 0.55f;
    [Tooltip("Played when a power-up is collected. Empty uses the default sting.")]
    [SerializeField] private AudioClip powerUpSound;
    [Range(0f, 1f)][SerializeField] private float powerUpVolume = 0.7f;
    [Tooltip("Played when a rock bounces off the world. Empty uses the default thud.")]
    [SerializeField] private AudioClip hitSound;
    [Range(0f, 1f)][SerializeField] private float hitVolume = 1f;
    [Tooltip("Played when a target breaks. Empty uses the default crack.")]
    [SerializeField] private AudioClip breakSound;
    [Range(0f, 1f)][SerializeField] private float breakVolume = 0.95f;
    [Tooltip("Played when a rock is too light for an armored target. Empty uses the default clang.")]
    [SerializeField] private AudioClip armorSound;
    [Range(0f, 1f)][SerializeField] private float armorVolume = 0.8f;
    [Tooltip("Played when a friendly target is hit. Empty uses the default penalty tone.")]
    [SerializeField] private AudioClip penaltySound;
    [Range(0f, 1f)][SerializeField] private float penaltyVolume = 0.85f;
    [Tooltip("Played with the hit marker when a target is counted. Empty uses the default tick-ding.")]
    [SerializeField] private AudioClip hitConfirmSound;
    [Range(0f, 1f)][SerializeField] private float hitConfirmVolume = 0.5f;
    [Tooltip("Played when the winning target breaks and the game goes into slow motion. Empty uses the default low whoosh.")]
    [SerializeField] private AudioClip finisherSound;
    [Range(0f, 1f)][SerializeField] private float finisherVolume = 0.85f;

    [Header("Round")]
    [Tooltip("Played when a level is cleared. Empty uses the default win phrase.")]
    [SerializeField] private AudioClip winSound;
    [Range(0f, 1f)][SerializeField] private float winVolume = 0.75f;
    [Tooltip("Played when a level is failed. Empty uses the default fail phrase.")]
    [SerializeField] private AudioClip failSound;
    [Range(0f, 1f)][SerializeField] private float failVolume = 0.7f;

    AudioSource[] voices;
    AudioSource drawSource;
    int nextVoice;
    readonly float[] lastPlayed = new float[16];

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
    AudioClip hitConfirmClip;
    AudioClip finisherClip;
    AudioClip winClip;
    AudioClip failClip;
    AudioClip cancelClip;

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

        drawSource = gameObject.AddComponent<AudioSource>();
        drawSource.playOnAwake = false;
        drawSource.loop = true;
        drawSource.spatialBlend = 0f;

        for (int i = 0; i < lastPlayed.Length; i++) lastPlayed[i] = -10f;

        drawClip = MakeDraw();
        cancelClip = MakeCancel();
        fullPowerClip = MakeToneTick(980f, 0.06f, 28f);
        shotClip = MakeShot();
        emptyClip = MakeEmpty();
        pickupClip = MakePickup();
        powerUpClip = MakePowerUp();
        impactClip = MakeImpact();
        breakClip = MakeBreak();
        clangClip = MakeClang();
        penaltyClip = MakePenalty();
        hitConfirmClip = MakeHitConfirm();
        finisherClip = MakeFinisher();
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
        hitConfirmSound = other.hitConfirmSound;
        hitConfirmVolume = other.hitConfirmVolume;
        finisherSound = other.finisherSound;
        finisherVolume = other.finisherVolume;
        winSound = other.winSound;
        winVolume = other.winVolume;
        failSound = other.failSound;
        failVolume = other.failVolume;
        cancelSound = other.cancelSound;
        cancelVolume = other.cancelVolume;
        stretchMinPitch = other.stretchMinPitch;
        stretchMaxPitch = other.stretchMaxPitch;
        playEmptyClick = other.playEmptyClick;
        duplicateGuardSeconds = other.duplicateGuardSeconds;
    }

    /// <summary>True if this sound may play now. Blocks the same sound being triggered twice in the same instant.</summary>
    bool Gate(int id, float gap)
    {
        float now = Time.unscaledTime;
        if (now - lastPlayed[id] < Mathf.Max(gap, duplicateGuardSeconds)) return false;
        lastPlayed[id] = now;
        return true;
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

    /// <summary>Starts the looping stretch creak (call when the player starts pulling back).</summary>
    public static void PlayDraw()
    {
        TiradorSfx sfx = Ensure();
        sfx.drawSource.clip = sfx.Choose(sfx.drawSound, sfx.drawClip);
        sfx.drawSource.volume = sfx.drawVolume * SfxVolume;
        sfx.drawSource.pitch = sfx.Pitch(sfx.drawSound, sfx.stretchMinPitch);
        if (!sfx.drawSource.isPlaying) sfx.drawSource.Play();
    }

    /// <summary>Raises the creak pitch while pulling. fill01 = 0 (no pull) to 1 (full pull).</summary>
    public static void UpdateDraw(float fill01)
    {
        TiradorSfx sfx = Ensure();
        if (!sfx.drawSource.isPlaying) PlayDraw();
        if (sfx.drawSound == null)
            sfx.drawSource.pitch = Mathf.Lerp(sfx.stretchMinPitch, sfx.stretchMaxPitch, Mathf.Clamp01(fill01));
    }

    /// <summary>Stops the creak (safe to call any time).</summary>
    public static void StopDraw()
    {
        if (Instance != null && Instance.drawSource != null && Instance.drawSource.isPlaying) Instance.drawSource.Stop();
    }

    /// <summary>Aim cancelled: stops the creak and plays a slack-rubber flub.</summary>
    public static void PlayCancel()
    {
        TiradorSfx sfx = Ensure();
        StopDraw();
        if (!sfx.Gate(12, 0.05f)) return;
        sfx.Play2D(sfx.Choose(sfx.cancelSound, sfx.cancelClip), sfx.cancelVolume, sfx.Pitch(sfx.cancelSound, Random.Range(0.94f, 1.06f)));
    }

    public static void PlayFullPower()
    {
        TiradorSfx sfx = Ensure();
        if (!sfx.Gate(1, 0.05f)) return;
        sfx.Play2D(sfx.Choose(sfx.fullPowerSound, sfx.fullPowerClip), sfx.fullPowerVolume, sfx.Pitch(sfx.fullPowerSound, 1f));
    }

    /// <param name="force01">0 at minimum slingshot pull, 1 at maximum.</param>
    public static void PlayShot(float force01, bool scatter)
    {
        TiradorSfx sfx = Ensure();
        if (!sfx.Gate(2, 0.08f)) return;
        StopDraw();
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
        if (!sfx.playEmptyClick) return;
        if (!sfx.Gate(3, 0.15f)) return;
        sfx.Play2D(sfx.Choose(sfx.emptySound, sfx.emptyClip), sfx.emptyVolume, sfx.Pitch(sfx.emptySound, Random.Range(0.94f, 1.06f)));
    }

    public static void PlayPickup()
    {
        TiradorSfx sfx = Ensure();
        if (!sfx.Gate(4, 0.05f)) return;
        sfx.Play2D(sfx.Choose(sfx.pickupSound, sfx.pickupClip), sfx.pickupVolume, sfx.Pitch(sfx.pickupSound, Random.Range(0.96f, 1.05f)));
    }

    public static void PlayPowerUp()
    {
        TiradorSfx sfx = Ensure();
        if (!sfx.Gate(5, 0.05f)) return;
        sfx.Play2D(sfx.Choose(sfx.powerUpSound, sfx.powerUpClip), sfx.powerUpVolume, sfx.Pitch(sfx.powerUpSound, 1f));
    }

    public static void PlayRockHit(Vector3 position, float speed)
    {
        TiradorSfx sfx = Ensure();
        if (!sfx.Gate(6, 0.04f)) return;
        float power = Mathf.InverseLerp(1.5f, 18f, speed);
        if (power <= 0.02f) return;

        float volume = Mathf.Lerp(0.25f, 0.85f, power) * sfx.hitVolume;
        float pitch = Mathf.Lerp(1.25f, 0.78f, power);
        sfx.Play3D(sfx.Choose(sfx.hitSound, sfx.impactClip), position, volume, sfx.Pitch(sfx.hitSound, pitch));
    }

    public static void PlayTargetBreak(Vector3 position)
    {
        TiradorSfx sfx = Ensure();
        if (!sfx.Gate(7, 0.03f)) return;
        float pitch = Random.Range(0.94f, 1.06f);
        sfx.Play3D(sfx.Choose(sfx.breakSound, sfx.breakClip), position, sfx.breakVolume, sfx.Pitch(sfx.breakSound, pitch));
    }

    public static void PlayArmorClang(Vector3 position)
    {
        TiradorSfx sfx = Ensure();
        if (!sfx.Gate(8, 0.05f)) return;
        float pitch = Random.Range(0.92f, 1.08f);
        sfx.Play3D(sfx.Choose(sfx.armorSound, sfx.clangClip), position, sfx.armorVolume, sfx.Pitch(sfx.armorSound, pitch));
    }

    public static void PlayPenalty(Vector3 position)
    {
        TiradorSfx sfx = Ensure();
        if (!sfx.Gate(9, 0.05f)) return;
        sfx.Play3D(sfx.Choose(sfx.penaltySound, sfx.penaltyClip), position, sfx.penaltyVolume, sfx.Pitch(sfx.penaltySound, 1f));
    }

    /// <summary>The short tick that pops with the hit marker when a target is counted.
    /// pitch shifts the built-in tick up as the combo grows (custom clips keep their own pitch).</summary>
    public static void PlayHitConfirm(float pitch = 1f)
    {
        TiradorSfx sfx = Ensure();
        if (!sfx.Gate(13, 0.04f)) return;
        sfx.Play2D(sfx.Choose(sfx.hitConfirmSound, sfx.hitConfirmClip), sfx.hitConfirmVolume, sfx.Pitch(sfx.hitConfirmSound, pitch));
    }

    /// <summary>The low whoosh under the finisher slow-motion on the winning hit.</summary>
    public static void PlayFinisher()
    {
        TiradorSfx sfx = Ensure();
        if (!sfx.Gate(14, 0.2f)) return;
        sfx.Play2D(sfx.Choose(sfx.finisherSound, sfx.finisherClip), sfx.finisherVolume, sfx.Pitch(sfx.finisherSound, 1f));
    }

    public static void PlayWin()
    {
        TiradorSfx sfx = Ensure();
        if (!sfx.Gate(10, 0.3f)) return;
        sfx.Play2D(sfx.Choose(sfx.winSound, sfx.winClip), sfx.winVolume, sfx.Pitch(sfx.winSound, 1f));
    }

    public static void PlayFail()
    {
        TiradorSfx sfx = Ensure();
        if (!sfx.Gate(11, 0.3f)) return;
        sfx.Play2D(sfx.Choose(sfx.failSound, sfx.failClip), sfx.failVolume, sfx.Pitch(sfx.failSound, 1f));
    }

    void Play2D(AudioClip clip, float volume, float pitch)
    {
        AudioSource source = NextVoice();
        source.spatialBlend = 0f;
        source.pitch = pitch;
        source.PlayOneShot(clip, volume * SfxVolume);
    }

    void Play3D(AudioClip clip, Vector3 position, float volume, float pitch)
    {
        AudioSource source = NextVoice();
        source.transform.position = position;
        source.spatialBlend = 1f;
        source.pitch = pitch;
        source.PlayOneShot(clip, volume * SfxVolume);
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

    // Looping rubber creak (exactly 1 second: every tone is a whole number of cycles, so it loops without a click).
    static AudioClip MakeDraw()
    {
        uint noise = 0x51A7u;
        float low = 0f;
        return MakeClip("Tirador Stretch", 1f, (time, duration) =>
        {
            noise = noise * 1664525u + 1013904223u;
            float white = ((noise >> 8) & 0xFFFF) / 32768f - 1f;
            low += (white - low) * 0.15f;

            float body = Sine(180f * time + 0.35f * Sine(7f * time))
                       + 0.5f * Sine(360f * time + 0.22f * Sine(11f * time));
            float gate = Mathf.Clamp01(Sine(3f * time) * 1.5f);
            float squeak = Sine(1100f * time + 0.9f * Sine(5f * time)) * gate * 0.22f;
            float rub = low * (0.5f + 0.5f * Sine(24f * time)) * 0.5f;

            float fade = Mathf.Clamp01(time / 0.004f) * Mathf.Clamp01((duration - time) / 0.004f);
            return (body * 0.3f + squeak + rub) * fade;
        });
    }

    // Slack rubber: a short falling "flub".
    static AudioClip MakeCancel()
    {
        uint noise = 0xCA9Cu;
        float phase = 0f;
        return MakeClip("Tirador Cancel", 0.3f, (time, duration) =>
        {
            noise = noise * 1664525u + 1013904223u;
            float white = ((noise >> 8) & 0xFFFF) / 32768f - 1f;
            float freq = (150f + 330f * Mathf.Exp(-time * 9f)) * (1f + 0.15f * Sine(18f * time));
            phase += freq / SampleRate;
            return Sine(phase) * Mathf.Exp(-time * 11f) * 0.55f + white * Mathf.Exp(-time * 90f) * 0.15f;
        });
    }

    static AudioClip MakeToneTick(float freq, float seconds, float decay)
    {
        return MakeClip("Tirador Tick", seconds, (time, duration) =>
        {
            return Sine(freq * time) * Mathf.Exp(-time * decay);
        });
    }

    // Cartoon "boing + thwip": a quickly falling, wobbling tone with a noise snap at the start.
    static AudioClip MakeShot()
    {
        uint noise = 0xC0FFEEu;
        float phase = 0f;

        return MakeClip("Tirador Shot", 0.6f, (time, duration) =>
        {
            noise = noise * 1664525u + 1013904223u;
            float white = ((noise >> 8) & 0xFFFF) / 32768f - 1f;

            float freq = (170f + 950f * Mathf.Exp(-16f * time))
                       * (1f + 0.22f * Sine(21f * time) * Mathf.Exp(-4f * time));
            phase += freq / SampleRate;

            float tone = (Sine(phase) + 0.35f * Sine(2f * phase)) * Mathf.Exp(-6.5f * time) * 0.6f;
            float snap = white * Mathf.Exp(-70f * time) * 0.55f;
            return tone + snap;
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

    // Metal soda can being hit: bright "tink" partials, a low "clunk" and a click.
    static AudioClip MakeBreak()
    {
        uint noise = 0xBEEFu;
        return MakeClip("Tirador Break", 0.6f, (time, duration) =>
        {
            noise = noise * 1664525u + 1013904223u;
            float white = ((noise >> 8) & 0xFFFF) / 32768f - 1f;

            float tink = Note(time, 0f, 1180f, 13f) * 0.5f
                       + Note(time, 0f, 1710f, 17f) * 0.35f
                       + Note(time, 0f, 2470f, 23f) * 0.25f
                       + Note(time, 0f, 3340f, 30f) * 0.15f;
            float clunk = Sine((150f - 40f * time) * time) * Mathf.Exp(-time * 26f) * 0.75f;
            float click = white * Mathf.Exp(-time * 130f) * 0.5f;
            return tink * 0.55f + clunk + click;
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

    // Hit marker: a quick two-tone "tick-ding".
    static AudioClip MakeHitConfirm()
    {
        return MakeClip("Tirador Hit Tick", 0.14f, (time, duration) =>
        {
            return Note(time, 0f, 1180f, 30f) * 0.8f + Note(time, 0.035f, 1760f, 26f) * 0.5f;
        });
    }

    // Finisher: a low descending whoosh (with a soft air tail) that hangs under the slow motion.
    static AudioClip MakeFinisher()
    {
        uint noise = 0x5EEDu;
        float low = 0f;
        return MakeClip("Tirador Finisher", 0.7f, (time, duration) =>
        {
            noise = noise * 1664525u + 1013904223u;
            float white = ((noise >> 8) & 0xFFFF) / 32768f - 1f;
            low += (white - low) * 0.08f;   // heavily filtered = a soft rush of air

            float sweep = Mathf.Lerp(400f, 70f, time / duration);
            float body = Sine(sweep * time) * 0.8f + Sine(sweep * 0.5f * time) * 0.45f;
            return body * Mathf.Exp(-time * 3f) + low * 0.35f * Mathf.Exp(-time * 2f);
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