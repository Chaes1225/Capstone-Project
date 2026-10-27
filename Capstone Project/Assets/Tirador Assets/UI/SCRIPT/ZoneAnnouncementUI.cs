using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

[System.Serializable]
public struct ZoneAnnouncement
{
    public string zoneTitle;
    [TextArea(2, 4)]
    public string zoneDescription;
    public Sprite zoneIcon;
}

public class ZoneAnnouncementUI : MonoBehaviour
{
    public static ZoneAnnouncementUI Instance { get; private set; }

    [Header("UI Component References")]
    [SerializeField] private CanvasGroup bannerCanvasGroup;
    [SerializeField] private TextMeshProUGUI titleText;
    [SerializeField] private TextMeshProUGUI descriptionText;
    [SerializeField] private Image iconImage;

    [Header("Display Settings")]
    [SerializeField] private float fadeDuration = 0.35f;
    [SerializeField] private float displayDuration = 4.0f;

    private Coroutine activeBannerRoutine;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        if (bannerCanvasGroup != null)
        {
            bannerCanvasGroup.alpha = 0f;
            bannerCanvasGroup.blocksRaycasts = false;
            bannerCanvasGroup.interactable = false;
        }
    }

    public void ShowAnnouncement(ZoneAnnouncement data)
    {
        // Don't show if empty
        if (string.IsNullOrEmpty(data.zoneTitle) && string.IsNullOrEmpty(data.zoneDescription)) return;

        if (activeBannerRoutine != null)
        {
            StopCoroutine(activeBannerRoutine);
        }

        activeBannerRoutine = StartCoroutine(BannerSequence(data));
    }

    private IEnumerator BannerSequence(ZoneAnnouncement data)
    {
        // Set Content
        if (titleText != null) titleText.text = data.zoneTitle;
        if (descriptionText != null) descriptionText.text = data.zoneDescription;

        if (iconImage != null)
        {
            if (data.zoneIcon != null)
            {
                iconImage.gameObject.SetActive(true);
                iconImage.sprite = data.zoneIcon;
            }
            else
            {
                iconImage.gameObject.SetActive(false);
            }
        }

        // 1. Fade In
        float timer = 0f;
        while (timer < fadeDuration)
        {
            timer += Time.unscaledDeltaTime;
            if (bannerCanvasGroup != null)
                bannerCanvasGroup.alpha = Mathf.Lerp(0f, 1f, timer / fadeDuration);
            yield return null;
        }
        if (bannerCanvasGroup != null) bannerCanvasGroup.alpha = 1f;

        // 2. Stay on screen (uses unscaled time so Chronos bullet-time won't freeze the banner)
        yield return new WaitForSecondsRealtime(displayDuration);

        // 3. Fade Out
        timer = 0f;
        while (timer < fadeDuration)
        {
            timer += Time.unscaledDeltaTime;
            if (bannerCanvasGroup != null)
                bannerCanvasGroup.alpha = Mathf.Lerp(1f, 0f, timer / fadeDuration);
            yield return null;
        }
        if (bannerCanvasGroup != null) bannerCanvasGroup.alpha = 0f;
    }
}