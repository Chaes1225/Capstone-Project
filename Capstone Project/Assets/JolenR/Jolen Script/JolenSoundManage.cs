using UnityEngine;

public class SoundManager : MonoBehaviour
{
    public static SoundManager Instance { get; private set; }

    [Header("Audio Source")]
    [SerializeField] private AudioSource sfxAudioSource;

    [Header("SFX Clips")]
    [SerializeField] private AudioClip chargeClip;
    [SerializeField] private AudioClip shootClip;
    [SerializeField] private AudioClip hitTargetClip;
    [SerializeField] private AudioClip buttonClickClip;
    [SerializeField] private AudioClip shiftOverviewClip;
    [SerializeField] private AudioClip winClip;  // Bagong dagdag para sa panalo
    [SerializeField] private AudioClip failClip; // Bagong dagdag para sa talo/game over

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
    }

    public void PlayChargeSound() => PlaySFX(chargeClip);
    public void PlayShootSound() => PlaySFX(shootClip);
    public void PlayHitTargetSound() => PlaySFX(hitTargetClip);
    public void PlayButtonClickSound() => PlaySFX(buttonClickClip);
    public void PlayShiftOverviewSound() => PlaySFX(shiftOverviewClip);
    public void PlayWinSound() => PlaySFX(winClip);   // Tawagin kapag nanalo
    public void PlayFailSound() => PlaySFX(failClip); // Tawagin kapag natalo o naubusan ng oras

    private void PlaySFX(AudioClip clip)
    {
        if (clip != null && sfxAudioSource != null)
        {
            sfxAudioSource.PlayOneShot(clip);
        }
    }
}