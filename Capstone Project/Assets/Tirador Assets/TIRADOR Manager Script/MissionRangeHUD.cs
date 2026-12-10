using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// On-screen display for the per-level range mission ("hit targets from at least X meters").
///
/// It shows:
///   - the mission text,
///   - a live distance to the nearest target (green when far enough, red when too close),
///   - a short message after every hit ("GOOD SHOT! 62 m" / "TOO CLOSE! 31 m").
///
/// SETUP: right-click your Canvas -> Create Empty -> name it "MissionRangeHUD" -> Add Component -> MissionRangeHUD.
/// Keep the object ACTIVE. The UI is built automatically. GameManagerTirador shows and hides it per level;
/// it only appears on levels where "Use Range Mission" is ticked.
/// </summary>
public class MissionRangeHUD : MonoBehaviour
{
    public static MissionRangeHUD Instance { get; private set; }

    [Header("Panel Layout (auto-built UI)")]
    [Tooltip("Screen anchor of the mission panel. (0, 1) = top left.")]
    [SerializeField] private Vector2 panelAnchor = new Vector2(0f, 1f);
    [Tooltip("Offset from the anchor in pixels. Negative Y moves it down from the top edge.")]
    [SerializeField] private Vector2 panelPosition = new Vector2(30f, -90f);
    [SerializeField] private Vector2 panelSize = new Vector2(380f, 120f);
    [SerializeField] private float missionFontSize = 20f;
    [SerializeField] private float distanceFontSize = 28f;
    [SerializeField] private Color panelColor = new Color(0f, 0f, 0f, 0.35f);

    [Header("Hit Message Layout")]
    [Tooltip("Where the hit message appears. (0.5, 0.72) = center of the screen, a bit above the crosshair.")]
    [SerializeField] private Vector2 messageViewportPosition = new Vector2(0.5f, 0.72f);
    [SerializeField] private float messageFontSize = 40f;
    [Tooltip("Seconds a normal hit message stays on screen.")]
    [SerializeField] private float messageSeconds = 2.5f;

    [Header("Look")]
    [Tooltip("Optional. Assign the same font your other HUD text uses (for example Chalk SDF).")]
    [SerializeField] private TMP_FontAsset font;
    [SerializeField] private Color neutralColor = Color.white;
    [SerializeField] private Color goodColor = new Color(0.45f, 1f, 0.45f, 1f);
    [SerializeField] private Color badColor = new Color(1f, 0.35f, 0.3f, 1f);

    [Header("Behavior")]
    [Tooltip("How often (seconds) the list of targets is refreshed for the live distance.")]
    [SerializeField] private float targetRefreshInterval = 0.5f;

    private bool missionActive;
    private float minimumDistance;

    private GameObject panelRoot;
    private TextMeshProUGUI missionLabel;
    private TextMeshProUGUI distanceLabel;
    private GameObject messageRoot;
    private TextMeshProUGUI messageLabel;

    private float messageHideTime = -1f;
    private bool messageSticky;

    private PlayerShoot shooter;
    private readonly List<Transform> targets = new List<Transform>();
    private float nextTargetRefresh;

    // ==========================================
    // PUBLIC API (called by GameManagerTirador)
    // ==========================================

    public void SetMission(string missionText, float minimumMeters)
    {
        missionActive = true;
        minimumDistance = minimumMeters;
        if (missionLabel != null) missionLabel.text = missionText;

        HideMessage();
        nextTargetRefresh = 0f;
        targets.Clear();
    }

    public void ClearMission()
    {
        missionActive = false;
        HideMessage();
        if (panelRoot != null) panelRoot.SetActive(false);
    }

    public void ShowHitResult(float distance, float minimumMeters, bool farEnough, bool failsLevel)
    {
        if (messageLabel == null) return;

        string meters = distance.ToString("0.0") + " m";
        string needed = minimumMeters.ToString("0") + " m";

        if (farEnough)
        {
            messageLabel.text = "GOOD SHOT!\n" + meters;
            messageLabel.color = goodColor;
            messageSticky = false;
            messageHideTime = Time.unscaledTime + messageSeconds;
        }
        else if (failsLevel)
        {
            messageLabel.text = "MISSION FAILED\nToo close: " + meters + " (need " + needed + ")";
            messageLabel.color = badColor;
            messageSticky = true; // stays visible on the fail screen until the level is restarted
        }
        else
        {
            messageLabel.text = "TOO CLOSE! " + meters + "\nNeed " + needed + " - this hit doesn't count";
            messageLabel.color = badColor;
            messageSticky = false;
            messageHideTime = Time.unscaledTime + messageSeconds;
        }

        messageRoot.SetActive(true);
    }

    // ==========================================
    // UNITY
    // ==========================================

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        BuildUI();
        panelRoot.SetActive(false);
        messageRoot.SetActive(false);
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Update()
    {
        // Hide the hit message after its time is up (unless it is the sticky "mission failed" message)
        if (messageRoot != null && messageRoot.activeSelf && !messageSticky && Time.unscaledTime >= messageHideTime)
        {
            messageRoot.SetActive(false);
        }

        bool showPanel = missionActive && Time.timeScale > 0f;
        if (panelRoot.activeSelf != showPanel) panelRoot.SetActive(showPanel);
        if (!showPanel) return;

        UpdateLiveDistance();
    }

    // ==========================================
    // LIVE DISTANCE
    // ==========================================

    private void UpdateLiveDistance()
    {
        if (shooter == null) shooter = FindObjectOfType<PlayerShoot>();

        if (shooter == null || !shooter.gameObject.activeInHierarchy)
        {
            distanceLabel.text = "Target: --";
            distanceLabel.color = neutralColor;
            return;
        }

        if (Time.unscaledTime >= nextTargetRefresh)
        {
            nextTargetRefresh = Time.unscaledTime + targetRefreshInterval;
            RefreshTargets();
        }

        // Same origin the bullets use: the fire point
        Vector3 origin = shooter.firePoint != null
            ? shooter.firePoint.position
            : shooter.transform.position + Vector3.up * 1.2f;

        float nearest = -1f;
        for (int i = 0; i < targets.Count; i++)
        {
            Transform t = targets[i];
            if (t == null || !t.gameObject.activeInHierarchy) continue;

            float d = Measure(origin, t.position);
            if (nearest < 0f || d < nearest) nearest = d;
        }

        if (nearest < 0f)
        {
            distanceLabel.text = "Target: --";
            distanceLabel.color = neutralColor;
            return;
        }

        bool farEnough = nearest >= minimumDistance;
        distanceLabel.text = "Target: " + nearest.ToString("0.0") + " m   " + (farEnough ? "OK" : "TOO CLOSE");
        distanceLabel.color = farEnough ? goodColor : badColor;
    }

    private void RefreshTargets()
    {
        targets.Clear();

        // Static targets and the pendulum "can" use the Target tag
        GameObject[] tagged = GameObject.FindGameObjectsWithTag("Target");
        for (int i = 0; i < tagged.Length; i++) targets.Add(tagged[i].transform);

        // Rail targets are not tagged, so find them by script
        MovingTargetRail[] rails = FindObjectsOfType<MovingTargetRail>();
        for (int i = 0; i < rails.Length; i++) targets.Add(rails[i].transform);

        MovingTargetPendulum[] pendulums = FindObjectsOfType<MovingTargetPendulum>();
        for (int i = 0; i < pendulums.Length; i++) targets.Add(pendulums[i].transform);
    }

    private float Measure(Vector3 from, Vector3 to)
    {
        if (GameManagerTirador.Instance != null) return GameManagerTirador.Instance.MeasureDistance(from, to);
        return Vector3.Distance(from, to);
    }

    private void HideMessage()
    {
        messageSticky = false;
        messageHideTime = -1f;
        if (messageRoot != null) messageRoot.SetActive(false);
    }

    // ==========================================
    // AUTO-BUILT UI
    // ==========================================

    private void BuildUI()
    {
        // This object should sit under your Canvas. If it does not, give it its own overlay canvas.
        Transform parent = transform;
        if (!(transform is RectTransform) || GetComponentInParent<Canvas>() == null)
        {
            GameObject canvasGO = new GameObject("MissionRangeCanvas", typeof(Canvas), typeof(CanvasScaler));
            canvasGO.transform.SetParent(transform, false);

            Canvas canvas = canvasGO.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 21;

            CanvasScaler scaler = canvasGO.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            parent = canvasGO.transform;
        }
        else
        {
            // Everything is positioned using screen anchors, so this object must cover the whole canvas.
            RectTransform selfRect = (RectTransform)transform;
            selfRect.anchorMin = Vector2.zero;
            selfRect.anchorMax = Vector2.one;
            selfRect.offsetMin = Vector2.zero;
            selfRect.offsetMax = Vector2.zero;
            selfRect.localScale = Vector3.one;
        }

        // ---- Mission panel (mission text + live distance) ----
        panelRoot = new GameObject("MissionPanel", typeof(RectTransform));
        panelRoot.transform.SetParent(parent, false);

        RectTransform panelRect = panelRoot.GetComponent<RectTransform>();
        panelRect.anchorMin = panelAnchor;
        panelRect.anchorMax = panelAnchor;
        panelRect.pivot = new Vector2(panelAnchor.x, panelAnchor.y);
        panelRect.anchoredPosition = panelPosition;
        panelRect.sizeDelta = panelSize;

        Image panelImage = panelRoot.AddComponent<Image>();
        panelImage.color = panelColor;
        panelImage.raycastTarget = false;

        missionLabel = CreateLabel("MissionText", panelRoot.transform, missionFontSize, TextAlignmentOptions.TopLeft);
        RectTransform missionRect = missionLabel.rectTransform;
        missionRect.anchorMin = new Vector2(0f, 0.42f);
        missionRect.anchorMax = new Vector2(1f, 1f);
        missionRect.offsetMin = new Vector2(12f, 0f);
        missionRect.offsetMax = new Vector2(-12f, -8f);
        missionLabel.text = "MISSION";

        distanceLabel = CreateLabel("DistanceText", panelRoot.transform, distanceFontSize, TextAlignmentOptions.BottomLeft);
        RectTransform distanceRect = distanceLabel.rectTransform;
        distanceRect.anchorMin = new Vector2(0f, 0f);
        distanceRect.anchorMax = new Vector2(1f, 0.42f);
        distanceRect.offsetMin = new Vector2(12f, 8f);
        distanceRect.offsetMax = new Vector2(-12f, 0f);
        distanceLabel.text = "Target: --";

        // ---- Hit message (center of the screen) ----
        messageRoot = new GameObject("HitMessage", typeof(RectTransform));
        messageRoot.transform.SetParent(parent, false);

        RectTransform messageRect = messageRoot.GetComponent<RectTransform>();
        messageRect.anchorMin = messageViewportPosition;
        messageRect.anchorMax = messageViewportPosition;
        messageRect.pivot = new Vector2(0.5f, 0.5f);
        messageRect.anchoredPosition = Vector2.zero;
        messageRect.sizeDelta = new Vector2(900f, 140f);

        messageLabel = CreateLabel("HitMessageText", messageRoot.transform, messageFontSize, TextAlignmentOptions.Center);
        RectTransform labelRect = messageLabel.rectTransform;
        labelRect.anchorMin = Vector2.zero;
        labelRect.anchorMax = Vector2.one;
        labelRect.offsetMin = Vector2.zero;
        labelRect.offsetMax = Vector2.zero;
        messageLabel.fontStyle = FontStyles.Bold;
        messageLabel.enableWordWrapping = true;
    }

    private TextMeshProUGUI CreateLabel(string objectName, Transform parent, float fontSize, TextAlignmentOptions alignment)
    {
        GameObject go = new GameObject(objectName, typeof(RectTransform));
        go.transform.SetParent(parent, false);

        TextMeshProUGUI label = go.AddComponent<TextMeshProUGUI>();
        label.fontSize = fontSize;
        label.alignment = alignment;
        label.color = neutralColor;
        label.raycastTarget = false;
        label.enableWordWrapping = true;
        if (font != null) label.font = font;
        return label;
    }
}