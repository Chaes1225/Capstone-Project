using UnityEngine;
using UnityEngine.SceneManagement;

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

    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    // Nire-refresh nito ang audio components sa bawat paglipat o pag-retry ng level
    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        AudioListener.pause = false;
        Time.timeScale = 1.0f;

        if (sfxAudioSource != null)
        {
            sfxAudioSource.enabled = false;
            sfxAudioSource.enabled = true;
        }

        if (rollingAudioSource != null)
        {
            rollingAudioSource.Stop();
        }

        // Siguraduhing iisang AudioListener lang ang aktibo sa buong laro para hindi ma-mute
        AudioListener[] listeners = Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None);
        if (listeners.Length > 1)
        {
            for (int i = 0; i < listeners.Length; i++)
            {
                if (listeners[i].gameObject != gameObject)
                {
                    listeners[i].enabled = false;
                }
            }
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

    public void PauseAllSounds(bool isPaused)
    {
        AudioListener.pause = isPaused;
    }

    private void PlaySFX(AudioClip clip)
    {
        if (clip != null && sfxAudioSource != null)
        {
            sfxAudioSource.PlayOneShot(clip);
        }
    }
}