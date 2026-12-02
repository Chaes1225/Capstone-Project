using System;
using System.Collections;
using UnityEngine;

public class PanelDropAnimator : MonoBehaviour
{
    [Header("Animation Settings")]
    [Tooltip("Gaano kataas sa labas ng screen manggagaling ang panel.")]
    public float topOffsetY = 900f;
    [Tooltip("Bilis ng pagbagsak pababa (seconds).")]
    public float dropDuration = 0.55f;
    [Tooltip("Bilis ng pag-akyat pabalik pataas (seconds).")]
    public float riseDuration = 0.4f;
    [Tooltip("Lakas ng bounce pagbagsak (1.7 = sakto lang, mas mataas = mas malakas ang talbog).")]
    public float bounceStrength = 1.6f;

    [Header("Auto Play")]
    [Tooltip("Kusang babagsak tuwing magiging active ang panel.")]
    public bool playDropOnEnable = true;

    private RectTransform rectTransform;
    private CanvasGroup canvasGroup;
    private Vector2 centerAnchoredPos;
    private bool isInitialized = false;
    private Coroutine currentAnim;

    void Awake()
    {
        EnsureInitialized();
    }

    void EnsureInitialized()
    {
        if (isInitialized) return;

        rectTransform = GetComponent<RectTransform>();
        canvasGroup = GetComponent<CanvasGroup>();
        if (canvasGroup == null)
            canvasGroup = gameObject.AddComponent<CanvasGroup>();

        if (rectTransform != null)
            centerAnchoredPos = rectTransform.anchoredPosition;

        isInitialized = true;
    }

    void OnEnable()
    {
        if (playDropOnEnable)
        {
            PlayDropIn();
        }
    }

    // 1. BABAGSAK GALING TAAS PAPUNTANG GITNA
    public void PlayDropIn()
    {
        EnsureInitialized();
        if (rectTransform == null) return;

        if (currentAnim != null) StopCoroutine(currentAnim);
        currentAnim = StartCoroutine(DropInRoutine());
    }

    // 2. AAKYAT PABALIK SA TAAS SAKA MAG-START ANG GAME
    public void PlayRiseOut(Action onComplete = null)
    {
        EnsureInitialized();
        if (rectTransform == null)
        {
            onComplete?.Invoke();
            return;
        }

        if (currentAnim != null) StopCoroutine(currentAnim);
        currentAnim = StartCoroutine(RiseOutRoutine(onComplete));
    }

    IEnumerator DropInRoutine()
    {
        // I-lock muna ang buttons habang bumabagsak para hindi ma-click nang maaga
        if (canvasGroup != null)
        {
            canvasGroup.interactable = false;
            canvasGroup.blocksRaycasts = true;
        }

        Vector2 startPos = centerAnchoredPos + new Vector2(0f, topOffsetY);
        rectTransform.anchoredPosition = startPos;

        float elapsed = 0f;
        float dur = Mathf.Max(0.05f, dropDuration);

        while (elapsed < dur)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / dur);
            float eased = EaseOutBack(t, bounceStrength);

            rectTransform.anchoredPosition = Vector2.LerpUnclamped(startPos, centerAnchoredPos, eased);
            yield return null;
        }

        rectTransform.anchoredPosition = centerAnchoredPos;

        if (canvasGroup != null)
        {
            canvasGroup.interactable = true;
        }

        currentAnim = null;
    }

    IEnumerator RiseOutRoutine(Action onComplete)
    {
        // I-lock ang buttons pagka-click para hindi ma-double click habang umaakyat
        if (canvasGroup != null)
        {
            canvasGroup.interactable = false;
            canvasGroup.blocksRaycasts = false;
        }

        Vector2 startPos = rectTransform.anchoredPosition;
        Vector2 endPos = centerAnchoredPos + new Vector2(0f, topOffsetY);

        float elapsed = 0f;
        float dur = Mathf.Max(0.05f, riseDuration);

        while (elapsed < dur)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / dur);
            float eased = EaseInBack(t, 1.3f);

            rectTransform.anchoredPosition = Vector2.LerpUnclamped(startPos, endPos, eased);
            yield return null;
        }

        rectTransform.anchoredPosition = endPos;
        currentAnim = null;

        // Dito na magsisimula ang game pagka-akyat ng panel
        onComplete?.Invoke();
    }

    // Easing: Babagsak at tatalbog nang konti sa dulo
    float EaseOutBack(float t, float s)
    {
        t -= 1f;
        return t * t * ((s + 1f) * t + s) + 1f;
    }

    // Easing: Babanat nang konti pababa bago humagibis paakyat
    float EaseInBack(float t, float s)
    {
        return t * t * ((s + 1f) * t - s);
    }
}