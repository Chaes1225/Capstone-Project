using UnityEngine;

public class SoundManager : MonoBehaviour
{
    public static SoundManager Instance { get; private set; }

    [Header("Audio Sources")]
    [SerializeField] private AudioSource sfxAudioSource;
    [SerializeField] private AudioSource rollingAudioSource;

    [Header("SFX Clips")]
    [SerializeField] private AudioClip chargeClip;
    [SerializeField] private AudioClip shootClip;
    [SerializeField] private AudioClip hitTargetClip;
    [SerializeField] private AudioClip buttonClickClip;
    [SerializeField] private AudioClip shiftOverviewClip;
    [SerializeField] private AudioClip winClip;
    [SerializeField] private AudioClip failClip;
    [SerializeField] private AudioClip rollingClip;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);

        if (sfxAudioSource == null)
        {
            sfxAudioSource = GetComponent<AudioSource>();
            if (sfxAudioSource == null)
            {
                sfxAudioSource = gameObject.AddComponent<AudioSource>();
            }
        }

        if (rollingAudioSource == null)
        {
            rollingAudioSource = gameObject.AddComponent<AudioSource>();
            rollingAudioSource.loop = true;
        }
    }

    public void PlayChargeSound() => PlaySFX(chargeClip);
    public void PlayShootSound() => PlaySFX(shootClip);
    public void PlayHitTargetSound() => PlaySFX(hitTargetClip);
    public void PlayButtonClickSound() => PlaySFX(buttonClickClip);
    public void PlayShiftOverviewSound() => PlaySFX(shiftOverviewClip);
    public void PlayWinSound() => PlaySFX(winClip);
    public void PlayFailSound() => PlaySFX(failClip);

    public void StartRollingSound()
    {
        if (rollingClip != null && rollingAudioSource != null && !rollingAudioSource.isPlaying)
        {
            rollingAudioSource.clip = rollingClip;
            rollingAudioSource.Play();
        }
    }

    public void StopRollingSound()
    {
        if (rollingAudioSource != null && rollingAudioSource.isPlaying)
        {
            rollingAudioSource.Stop();
        }
    }

    // --- BAGONG DAGDAG PARA SA PAUSE SOUND ---
    public void PauseAllSounds(bool isPaused)
    {
        AudioListener.pause = isPaused; // Pinatitigil o binubuhay ang lahat ng tunog sa laro
    }
    // ----------------------------------------

    private void PlaySFX(AudioClip clip)
    {
        if (clip != null && sfxAudioSource != null)
        {
            sfxAudioSource.PlayOneShot(clip);
        }
    }
}