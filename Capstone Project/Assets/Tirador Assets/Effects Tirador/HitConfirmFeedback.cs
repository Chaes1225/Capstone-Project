using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Juice for every counted target: a hit marker that pops at the crosshair, a floating "+1"
/// at the target, a small camera punch and a short tick sound.
///
/// The UI builds itself the first time a target is hit - no scene or prefab setup needed.
/// GameManagerTirador calls Play() for every hit that counts. Armored targets that bounce the
/// rock off do NOT call it (they already show "NOT ENOUGH ENERGY!" and play the clang).
/// </summary>
public static class HitConfirmFeedback
{
    // Above the gameplay HUD and the tutorial layers (400-500), below the pause menu (600).
    private const int CanvasOrder = 550;

    private static GameObject canvasRoot;
    private static HitMarkerAnim anim;

    private static readonly Color MarkerColor = new Color(1f, 0.95f, 0.65f, 1f);
    private static readonly Color ScoreColor = new Color(1f, 0.9f, 0.3f, 1f);

    /// <summary>Call when a target was counted. hitPosition = Vector3.zero skips the floating text.
    /// scoreText is what floats up ("+1", or the points gained once the combo system is on),
    /// pitch raises the tick as the combo grows (a custom clip keeps its own pitch).</summary>
    public static void Play(Vector3 hitPosition, string scoreText = "+1", float pitch = 1f)
    {
        ShowMarker();

        if (hitPosition != Vector3.zero)
            FloatingWorldText.Spawn(hitPosition + Vector3.up * 0.7f, scoreText, ScoreColor);

        PunchCamera();
        TiradorSfx.PlayHitConfirm(pitch);
    }

    private static void ShowMarker()
    {
        if (canvasRoot == null) BuildUI();
        if (anim != null) anim.Play();
    }

    private static void PunchCamera()
    {
        // Hits are seconds apart, so a plain search is cheap. Null in scenes without the TPP camera.
        TPPCamera cam = Object.FindObjectOfType<TPPCamera>();
        if (cam != null) cam.HitPunch();
    }

    private static void BuildUI()
    {
        canvasRoot = new GameObject("HitFeedbackCanvas", typeof(Canvas), typeof(CanvasScaler));

        Canvas canvas = canvasRoot.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = CanvasOrder;

        CanvasScaler scaler = canvasRoot.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        GameObject marker = new GameObject("HitMarker", typeof(RectTransform), typeof(CanvasGroup));
        marker.transform.SetParent(canvasRoot.transform, false);

        RectTransform root = marker.GetComponent<RectTransform>();
        root.anchorMin = new Vector2(0.5f, 0.5f);
        root.anchorMax = new Vector2(0.5f, 0.5f);
        root.pivot = new Vector2(0.5f, 0.5f);
        root.anchoredPosition = Vector2.zero;
        root.sizeDelta = Vector2.zero;

        // Four ticks around the crosshair: an X that pops out and fades
        for (int i = 0; i < 4; i++)
        {
            GameObject tick = new GameObject("Tick" + i, typeof(RectTransform));
            tick.transform.SetParent(marker.transform, false);

            Image image = tick.AddComponent<Image>();
            image.color = MarkerColor;
            image.raycastTarget = false;

            float angle = 45f + i * 90f;
            RectTransform rect = tick.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(22f, 4f);
            rect.localEulerAngles = new Vector3(0f, 0f, angle);
            rect.anchoredPosition =
                new Vector2(Mathf.Cos(angle * Mathf.Deg2Rad), Mathf.Sin(angle * Mathf.Deg2Rad)) * 13f;
        }

        anim = marker.AddComponent<HitMarkerAnim>();
        marker.SetActive(false);
    }
}

/// <summary>Plays the hit marker pop: snaps in large, settles at 1, then fades. Uses unscaled time.</summary>
public class HitMarkerAnim : MonoBehaviour
{
    private const float Duration = 0.3f;

    private RectTransform rect;
    private CanvasGroup group;
    private float age = Duration;

    private void Awake()
    {
        rect = GetComponent<RectTransform>();
        group = GetComponent<CanvasGroup>();
    }

    public void Play()
    {
        if (!gameObject.activeSelf) gameObject.SetActive(true);
        age = 0f;
    }

    private void Update()
    {
        age += Time.unscaledDeltaTime;
        float p = Mathf.Clamp01(age / Duration);

        // Pops in large, settles at normal size, then fades away
        float pop = Mathf.SmoothStep(0f, 1f, Mathf.Min(1f, p * 3f));
        rect.localScale = Vector3.one * Mathf.Lerp(1.8f, 1f, pop);
        group.alpha = 1f - Mathf.Clamp01((p - 0.35f) / 0.65f);

        if (p >= 1f) gameObject.SetActive(false);
    }
}
