using UnityEngine;

public class GameAudioManager : MonoBehaviour
{
    public static GameAudioManager Instance { get; private set; }

    [Header("Audio Source (Optional - kusang gagawa kung blangko)")]
    public AudioSource sfxSource;

    [Header("SFX Audio Clips")]
    public AudioClip throwClip;
    public AudioClip buttonClickClip;
    public AudioClip inventoryTsinelasSelectClip;
    public AudioClip countdownClip;   // Isang buong "3, 2, 1, GO!" audio clip
    public AudioClip lataHitClip;     // Tunog kapag tinamaan/natumba ang lata

    [Header("Individual Volume")]
    [Range(0f, 1f)] public float throwVolume = 1f;
    [Range(0f, 1f)] public float buttonVolume = 0.85f;
    [Range(0f, 1f)] public float inventorySelectVolume = 1f;
    [Range(0f, 1f)] public float countdownVolume = 1f;
    [Range(0f, 1f)] public float lataHitVolume = 1f;

    [Header("Lata Hit Settings")]
    [Tooltip("Kusang ikakabit ang LataHitSFX sa lahat ng lata sa scene (pati inactive levels).")]
    public bool autoAttachLataHitSFX = true;
    public float lataHitCooldown = 0.12f;
    private float lastLataHitTime = -10f;

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        if (sfxSource == null)
        {
            sfxSource = GetComponent<AudioSource>();
            if (sfxSource == null)
                sfxSource = gameObject.AddComponent<AudioSource>();
        }

        sfxSource.playOnAwake = false;
    }

    void Start()
    {
        if (autoAttachLataHitSFX)
        {
            LataDetector[] allCans = FindObjectsOfType<LataDetector>(true);
            for (int i = 0; i < allCans.Length; i++)
            {
                if (allCans[i] != null && allCans[i].GetComponent<LataHitSFX>() == null)
                {
                    allCans[i].gameObject.AddComponent<LataHitSFX>();
                }
            }
        }
    }

    public void PlayThrow()
    {
        PlayOneShotSafe(throwClip, throwVolume);
    }

    public void PlayButtonClick()
    {
        PlayOneShotSafe(buttonClickClip, buttonVolume);
    }

    public void PlayInventoryTsinelasSelect()
    {
        PlayOneShotSafe(inventoryTsinelasSelectClip, inventorySelectVolume);
    }

    public void PlayCountdown()
    {
        PlayOneShotSafe(countdownClip, countdownVolume);
    }

    public void PlayLataHit()
    {
        if (Time.unscaledTime - lastLataHitTime < lataHitCooldown) return;
        lastLataHitTime = Time.unscaledTime;

        PlayOneShotSafe(lataHitClip, lataHitVolume);
    }

    void PlayOneShotSafe(AudioClip clip, float volume)
    {
        if (clip == null || sfxSource == null) return;
        sfxSource.PlayOneShot(clip, Mathf.Clamp01(volume));
    }
}