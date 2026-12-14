using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// The teaching screens of the Tirador levels, all drawn in the Chalk style:
///   PREDICT  - a chalkboard question with choices before a station starts (the game waits for the answer)
///   EXPLAIN  - a short card after a few shots that compares what the player just did, and names the idea
///   REPORT   - the "Physics Report" card on the win screen
/// The Game Manager fills it from each level's Zone Setups (question, choices, explain line) and 'Takeaways'.
/// It builds its own canvas, so nothing has to be wired. Put it on any object (the Energy Level builder adds one),
/// or leave it out: it is created automatically the first time it is needed.
/// </summary>
public class LessonUI : MonoBehaviour
{
    public static LessonUI Instance { get; private set; }

    /// <summary>The LessonUI of the scene, created automatically if there is none.</summary>
    public static LessonUI Get()
    {
        if (Instance == null)
        {
            LessonUI found = FindObjectOfType<LessonUI>(true);
            if (found != null) Instance = found;
            else new GameObject("LessonUI").AddComponent<LessonUI>();
        }
        return Instance;
    }

    [Header("Explain Card")]
    [Tooltip("OFF (default) = the 'Press X to close' physics card never pops up during play. ON = it appears after a few shots at each station.")]
    [SerializeField] private bool showExplainCards = false;

    [Header("Predict Question")]
    [Tooltip("OFF (default) = no question ever pops up and the game never waits. ON = the old chalkboard question appears at each station.")]
    [SerializeField] private bool askPredictQuestions = false;

    [Header("Timing")]
    [Tooltip("Seconds after a station starts before the predict question appears (so the zone briefing banner can be read first).")]
    [SerializeField] private float promptDelaySeconds = 3.5f;
    [Tooltip("0 = the explain card stays until the player closes it. Above 0 = it also closes by itself after this many seconds.")]
    [SerializeField] private float explainAutoCloseSeconds = 0f;
    [Tooltip("Seconds after the win before the Physics Report appears.")]
    [SerializeField] private float reportDelaySeconds = 1.6f;

    [Header("Explain Card Timing")]
    [Tooltip("ON: the explain card only appears after the player has broken a target in this zone, so it explains something they just did. OFF: it appears after the shots below, hit or miss.")]
    [SerializeField] private bool explainOnlyAfterHit = true;
    [Tooltip("Seconds to wait after the hit before the card appears, so the player sees the target break first.")]
    [SerializeField] private float explainDelayAfterHit = 1.2f;

    [Header("Closing")]
    [Tooltip("Press this key to close the explain card (the mouse is locked while shooting, so the card has no close button) or the Physics Report.")]
    [SerializeField] private KeyCode closeKey = KeyCode.X;
    [Tooltip("Size of the 'Press X to close' text at the bottom of the cards.")]
    [SerializeField] private float closeHintFontSize = 30f;
    [Tooltip("Height of the 'Press X to close' line (grow it with the font size).")]
    [SerializeField] private float closeHintHeight = 44f;
    [Tooltip("Show an X button on the Physics Report card (its mouse is free). The explain card never has one, because its mouse is locked.")]
    [SerializeField] private bool reportCloseButton = true;

    [Header("Look")]
    [Tooltip("Optional. Leave empty to use the Chalk font automatically.")]
    [SerializeField] private TMP_FontAsset font;
    [SerializeField] private Color paperColor = new Color(0.95f, 0.90f, 0.82f, 0.97f);
    [SerializeField] private Color inkColor = new Color(0.17f, 0.12f, 0.08f, 1f);
    [SerializeField] private Color accentColor = new Color(0.85f, 0.45f, 0.1f, 1f);
    [SerializeField] private Color choiceColor = new Color(0.86f, 0.76f, 0.58f, 1f);
    [SerializeField] private Color choiceHoverColor = new Color(0.96f, 0.80f, 0.45f, 1f);

    [Header("Predict Panel (center of the screen)")]
    [SerializeField] private Vector2 promptSize = new Vector2(900f, 560f);
    [Tooltip("Resizes the whole panel and its text together. 1 = normal, 1.2 = 20% bigger.")]
    [SerializeField] private float promptScale = 1f;
    [SerializeField] private float promptTitleFontSize = 46f;
    [SerializeField] private float promptQuestionFontSize = 36f;
    [SerializeField] private float promptQuestionHeight = 150f;
    [SerializeField] private float promptChoiceFontSize = 32f;
    [SerializeField] private Vector2 promptChoiceSize = new Vector2(700f, 70f);

    [Header("Explain Card (top of the screen)")]
    [Tooltip("Distance from the top-center of the screen.")]
    [SerializeField] private Vector2 explainPosition = new Vector2(0f, -150f);
    [SerializeField] private Vector2 explainSize = new Vector2(980f, 200f);
    [SerializeField] private float explainScale = 1f;
    [SerializeField] private float explainFontSize = 28f;

    [Header("Message (bottom of the screen)")]
    [SerializeField] private Vector2 toastPosition = new Vector2(0f, 260f);
    [SerializeField] private Vector2 toastSize = new Vector2(720f, 76f);
    [SerializeField] private float toastFontSize = 30f;

    [Header("Report inside the Win Panel (recommended)")]
    [Tooltip("Drag a TextMeshPro text from your Win Panel here. The short Physics Report is written into it, so it shows together with the win panel. Leave empty to use the pop-up card below instead.")]
    [SerializeField] private TMP_Text reportTextHolder;
    [Tooltip("How many 'remember' lines to show in the holder (0 = none).")]
    [SerializeField, Range(0, 3)] private int reportMaxTakeaways = 1;
    [Tooltip("ON: each win picks a different random takeaway(s) from the level's list. OFF: always the first ones.")]
    [SerializeField] private bool reportRandomTakeaways = true;
    [Tooltip("Show the 'Shots: 9' line.")]
    [SerializeField] private bool reportShowShots = true;
    [Tooltip("Show 'Accuracy: 6 / 9' (targets hit / rocks fired). Hidden when no shot was fired.")]
    [SerializeField] private bool reportShowAccuracy = true;
    [Tooltip("Written before each level's teaser line, e.g. 'Next: ' + 'Level 2 - Power and Weight'.")]
    [SerializeField] private string teaserPrefix = "Next: ";

    [Header("Report Card (pop-up, only used when the holder above is empty)")]
    [Tooltip("Where the Physics Report sits, measured from the center of the screen.")]
    [SerializeField] private Vector2 reportPosition = new Vector2(0f, 0f);
    [SerializeField] private Vector2 reportSize = new Vector2(760f, 640f);
    [Tooltip("How dark the screen behind the report gets (0 = none, 1 = black).")]
    [SerializeField, Range(0f, 1f)] private float reportDim = 0.55f;
    [SerializeField] private float reportScale = 1f;
    [SerializeField] private float reportFontSize = 26f;

    // ---------- state ----------
    private struct Shot { public float mass, energy, speed; }

    private Canvas canvas;
    private GameObject promptPanel, explainPanel, reportPanel, reportBackdrop;
    private TextMeshProUGUI promptTitle, promptQuestion, explainText, reportText;
    private readonly List<Button> choiceButtons = new List<Button>();
    private readonly List<TextMeshProUGUI> choiceLabels = new List<TextMeshProUGUI>();

    private ZoneSetup station;                 // the station being played
    private readonly List<Shot> stationShots = new List<Shot>();
    private int shotsFiredInLevel, hitsInLevel;

    /// <summary>Shots fired this level (TiradorRecords uses it for the accuracy best).</summary>
    public int ShotsFiredInLevel => shotsFiredInLevel;
    /// <summary>Counted hits this level (TiradorRecords uses it for the accuracy best).</summary>
    public int HitsInLevel => hitsInLevel;
    private int stationHits;                   // targets broken at the current station
    private readonly List<TextMeshProUGUI> closeHints = new List<TextMeshProUGUI>();
    private string teaser = "";
    private int predicted = -1;                // choice the player picked at this station (-1 = none)
    private bool explainShown;
    private int predictionsAnswered, predictionsRight;
    private readonly List<string> summaries = new List<string>();
    private Coroutine promptRoutine, explainRoutine, reportRoutine;
    private bool promptOpen;
    private bool suspended;

    /// <summary>True while the Predict question is open and the game is waiting for an answer.</summary>
    public bool IsBlocking => promptOpen;

    /// <summary>
    /// Hides every lesson panel (without closing it) while the pause menu or settings is open, and brings it back after.
    /// The Predict question stays open underneath, so it is still there when the player resumes.
    /// </summary>
    public void SetSuspended(bool value)
    {
        suspended = value;
        if (canvas != null) canvas.enabled = !suspended;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        BuildUI();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Update()
    {
        if (promptOpen || suspended) return;
        if (Input.GetKeyDown(closeKey)) CloseCards();
    }

    /// <summary>Closes the explain card or the Physics Report (called by the X button and the close key).</summary>
    public void CloseCards()
    {
        if (explainPanel != null && explainPanel.activeSelf)
        {
            if (explainRoutine != null) { StopCoroutine(explainRoutine); explainRoutine = null; }
            explainPanel.SetActive(false);
        }
        else if (reportPanel != null && reportPanel.activeSelf)
        {
            SetReportVisible(false);
        }
    }

    // Lets you resize things live: change a value on the LessonUI in the Inspector while the game runs
    private void OnValidate()
    {
        if (Application.isPlaying && promptPanel != null) ApplyLayout();
    }

    // =========================================================== public API (called by the Game Manager / PlayerShoot)

    /// <summary>Starts a new level: forgets everything from the last one.</summary>
    public void ResetLesson()
    {
        SetSuspended(false);   // a restart from the pause menu must not leave the lesson panels hidden
        HideAll();
        station = null;
        stationShots.Clear();
        summaries.Clear();
        shotsFiredInLevel = 0;
        hitsInLevel = 0;
        predictionsAnswered = predictionsRight = 0;
        predicted = -1;
        explainShown = false;
    }

    /// <summary>A station (zone) starts: after a short delay the predict question appears, if it has one.</summary>
    public void BeginStation(ZoneSetup setup)
    {
        HideTransient();
        station = setup;
        stationShots.Clear();
        stationHits = 0;
        predicted = -1;
        explainShown = false;

        if (askPredictQuestions && setup != null && !string.IsNullOrWhiteSpace(setup.predictQuestion) && setup.predictChoices != null && setup.predictChoices.Length > 0)
        {
            if (promptRoutine != null) StopCoroutine(promptRoutine);
            promptRoutine = StartCoroutine(PromptAfterDelay(setup));
        }
    }

    /// <summary>Called by PlayerShoot for every rock fired.</summary>
    public void RecordShot(float mass, float energy, float speed)
    {
        shotsFiredInLevel++;
        stationShots.Add(new Shot { mass = mass, energy = energy, speed = speed });
        TryShowExplain();
    }

    /// <summary>Called by the Game Manager for every target the player breaks.</summary>
    public void RecordHit()
    {
        hitsInLevel++;
        stationHits++;
        TryShowExplain();   // the card may have been waiting for a hit
    }

    /// <summary>Shows the Physics Report on the win screen.</summary>
    public void ShowReport(string[] takeaways, string nextLevelTeaser = "")
    {
        teaser = nextLevelTeaser;
        HideTransient();

        // Short report written into the text holder of the Win Panel: appears together with it
        if (reportTextHolder != null)
        {
            if (reportRoutine != null) { StopCoroutine(reportRoutine); reportRoutine = null; }
            SetReportVisible(false);
            reportTextHolder.richText = true;
            reportTextHolder.text = BuildCompactReport(takeaways);
            return;
        }

        if (reportRoutine != null) StopCoroutine(reportRoutine);
        reportRoutine = StartCoroutine(ReportAfterDelay(takeaways));
    }

    /// <summary>Hides every card (level left, restarted or finished).</summary>
    public void HideAll()
    {
        HideTransient();
        if (reportRoutine != null) { StopCoroutine(reportRoutine); reportRoutine = null; }
        SetReportVisible(false);
        if (reportTextHolder != null) reportTextHolder.text = "";
    }

    // Three short lines, like the stats of a results screen
    private string BuildCompactReport(string[] takeaways)
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("<b>PHYSICS REPORT</b>");
        if (reportShowShots) sb.AppendLine("Shots: " + shotsFiredInLevel);
        if (reportShowAccuracy && shotsFiredInLevel > 0)
            sb.AppendLine("Accuracy: " + Mathf.Min(hitsInLevel, shotsFiredInLevel) + " / " + shotsFiredInLevel);
        if (predictionsAnswered > 0) sb.AppendLine("Predictions: " + predictionsRight + " / " + predictionsAnswered);

        // Collect the filled-in takeaways, shuffle them (if ticked), then show the first few
        var pool = new List<string>();
        if (takeaways != null)
            for (int i = 0; i < takeaways.Length; i++)
                if (!string.IsNullOrWhiteSpace(takeaways[i])) pool.Add(takeaways[i]);

        if (reportRandomTakeaways)
        {
            for (int i = pool.Count - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                string tmp = pool[i]; pool[i] = pool[j]; pool[j] = tmp;
            }
        }

        int shown = 0;
        for (int i = 0; i < pool.Count && shown < reportMaxTakeaways; i++)
        {
            if (shown == 0) sb.AppendLine();
            sb.AppendLine(pool[i]);
            shown++;
        }

        if (!string.IsNullOrWhiteSpace(teaser))
        {
            sb.AppendLine();
            sb.AppendLine(teaserPrefix + teaser.Trim());
        }
        return sb.ToString().TrimEnd();
    }

    private void SetReportVisible(bool on)
    {
        if (reportBackdrop != null) reportBackdrop.SetActive(on);
        if (reportPanel != null) reportPanel.SetActive(on);
    }

    private void HideTransient()
    {
        if (promptRoutine != null) { StopCoroutine(promptRoutine); promptRoutine = null; }
        if (explainRoutine != null) { StopCoroutine(explainRoutine); explainRoutine = null; }
        if (promptPanel != null) promptPanel.SetActive(false);
        if (explainPanel != null) explainPanel.SetActive(false);
        promptOpen = false;
    }

    // =========================================================== small message
    private GameObject toastPanel;
    private TextMeshProUGUI toastText;
    private Coroutine toastRoutine;

    /// <summary>A short message near the bottom of the screen that fades by itself (e.g. "Step into the yellow circle").</summary>
    public void ShowToast(string message, float seconds = 2.2f)
    {
        if (toastPanel == null) return;
        toastText.text = message;
        toastPanel.SetActive(true);
        if (toastRoutine != null) StopCoroutine(toastRoutine);
        toastRoutine = StartCoroutine(HideToastAfter(seconds));
    }

    private IEnumerator HideToastAfter(float seconds)
    {
        yield return new WaitForSecondsRealtime(seconds);
        toastPanel.SetActive(false);
        toastRoutine = null;
    }

    // =========================================================== predict
    private IEnumerator PromptAfterDelay(ZoneSetup setup)
    {
        yield return new WaitForSecondsRealtime(promptDelaySeconds);
        promptRoutine = null;
        OpenPrompt(setup);
    }

    private void OpenPrompt(ZoneSetup setup)
    {
        if (promptPanel == null) return;

        promptQuestion.text = setup.predictQuestion;

        float step = promptChoiceSize.y + 14f;
        float top = -(110f + promptQuestionHeight + 30f);
        for (int i = 0; i < choiceButtons.Count; i++)
        {
            bool used = i < setup.predictChoices.Length;
            choiceButtons[i].gameObject.SetActive(used);
            if (!used) continue;

            choiceLabels[i].text = setup.predictChoices[i];
            RectTransform rt = (RectTransform)choiceButtons[i].transform;
            rt.anchoredPosition = new Vector2(0f, top - i * step);
        }

        promptPanel.SetActive(true);
        promptOpen = true;
        if (canvas != null) canvas.enabled = !suspended;   // opened while paused: stays hidden until the player resumes

        // The game waits while the player thinks
        Time.timeScale = 0f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    private void OnChoice(int index)
    {
        if (!promptOpen) return;

        predicted = index;
        predictionsAnswered++;
        if (station != null && index == station.correctChoice) predictionsRight++;

        promptPanel.SetActive(false);
        promptOpen = false;

        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    // =========================================================== explain
    private void TryShowExplain()
    {
        if (!showExplainCards) return;
        if (station == null || explainShown) return;
        if (string.IsNullOrWhiteSpace(station.explainLine)) return;
        if (stationShots.Count < Mathf.Max(1, station.explainAfterShots)) return;
        if (explainOnlyAfterHit && stationHits < 1) return;   // wait until a target is broken

        string comparison = BuildComparison();
        // Wait for a shot that shows the difference, but do not wait forever
        if (comparison == null && stationShots.Count < station.explainAfterShots + 3) return;

        explainShown = true;

        string text = "";
        if (predicted >= 0)
            text += (predicted == station.correctChoice ? "Your prediction: right!  " : "Your prediction: not quite.  ");
        if (comparison != null) text += comparison + "\n";
        text += station.explainLine;

        summaries.Add((comparison != null ? comparison.Replace("\n", "  ") + " " : "") + station.explainLine);

        if (explainRoutine != null) StopCoroutine(explainRoutine);
        explainRoutine = StartCoroutine(ShowExplain(text));
    }

    /// <summary>Compares the lightest and heaviest rock fired at this station; if the rocks are equal, the smallest and biggest pull.</summary>
    private string BuildComparison()
    {
        if (stationShots.Count < 2) return null;

        Shot minMass = stationShots[0], maxMass = stationShots[0], minEnergy = stationShots[0], maxEnergy = stationShots[0];
        for (int i = 1; i < stationShots.Count; i++)
        {
            Shot s = stationShots[i];
            if (s.mass < minMass.mass) minMass = s;
            if (s.mass > maxMass.mass) maxMass = s;
            if (s.energy < minEnergy.energy) minEnergy = s;
            if (s.energy > maxEnergy.energy) maxEnergy = s;
        }

        // Different rocks fired with (about) the same energy
        if (maxMass.mass - minMass.mass >= 0.2f && Mathf.Abs(maxMass.energy - minMass.energy) <= 0.15f * Mathf.Max(1f, maxMass.energy))
        {
            return "Same energy:  " + PhysicsText.Mass(minMass.mass) + " flew at " + minMass.speed.ToString("0.0") + " m/s,  "
                 + PhysicsText.Mass(maxMass.mass) + " flew at " + maxMass.speed.ToString("0.0") + " m/s.";
        }

        // Same rock, different pulls
        if (maxEnergy.energy >= minEnergy.energy * 1.4f && Mathf.Abs(maxEnergy.mass - minEnergy.mass) < 0.2f)
        {
            return "Small pull: " + PhysicsText.Energy(minEnergy.energy) + ", " + minEnergy.speed.ToString("0.0") + " m/s.   "
                 + "Big pull: " + PhysicsText.Energy(maxEnergy.energy) + ", " + maxEnergy.speed.ToString("0.0") + " m/s.";
        }

        return null;
    }

    private IEnumerator ShowExplain(string text)
    {
        if (explainOnlyAfterHit && explainDelayAfterHit > 0f)
            yield return new WaitForSecondsRealtime(explainDelayAfterHit);

        explainText.text = text;
        explainPanel.SetActive(true);
        if (explainAutoCloseSeconds > 0f)
        {
            yield return new WaitForSecondsRealtime(explainAutoCloseSeconds);
            explainPanel.SetActive(false);
        }
        explainRoutine = null;
    }

    // =========================================================== report
    private IEnumerator ReportAfterDelay(string[] takeaways)
    {
        yield return new WaitForSecondsRealtime(reportDelaySeconds);

        var sb = new System.Text.StringBuilder();
        sb.AppendLine("<size=130%><b>PHYSICS REPORT</b></size>");
        sb.AppendLine();
        sb.AppendLine("Shots fired: " + shotsFiredInLevel);
        if (predictionsAnswered > 0) sb.AppendLine("Predictions right: " + predictionsRight + " of " + predictionsAnswered);

        for (int i = 0; i < summaries.Count; i++)
        {
            sb.AppendLine();
            sb.AppendLine(summaries[i]);
        }

        if (takeaways != null && takeaways.Length > 0)
        {
            sb.AppendLine();
            sb.AppendLine("<b>Remember</b>");
            for (int i = 0; i < takeaways.Length; i++)
                if (!string.IsNullOrWhiteSpace(takeaways[i])) sb.AppendLine("- " + takeaways[i]);
        }

        reportText.text = sb.ToString();
        SetReportVisible(true);
        reportRoutine = null;
    }

    // =========================================================== building the UI
    private void BuildUI()
    {
        GameObject canvasGO = new GameObject("LessonCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasGO.transform.SetParent(transform, false);
        canvas = canvasGO.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 500;

        CanvasScaler scaler = canvasGO.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        EnsureEventSystem();

        // ---- predict panel (center)
        promptPanel = MakePanel("PredictPanel", canvasGO.transform, new Vector2(0.5f, 0.5f), Vector2.zero, promptSize);
        promptTitle = MakeText("Title", promptPanel.transform, promptTitleFontSize, TextAlignmentOptions.Center, accentColor, true);
        SetRect(promptTitle.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -30f), new Vector2(-40f, 70f));
        promptTitle.text = "PREDICT FIRST!";

        promptQuestion = MakeText("Question", promptPanel.transform, promptQuestionFontSize, TextAlignmentOptions.Center, inkColor, false);
        promptQuestion.enableWordWrapping = true;
        SetRect(promptQuestion.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -110f), new Vector2(-80f, promptQuestionHeight));

        for (int i = 0; i < 3; i++)
        {
            int index = i;
            GameObject b = new GameObject("Choice" + (i + 1), typeof(RectTransform), typeof(Image), typeof(Button));
            b.transform.SetParent(promptPanel.transform, false);
            RectTransform rt = (RectTransform)b.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.sizeDelta = promptChoiceSize;

            Image img = b.GetComponent<Image>();
            img.color = Color.white;
            Button btn = b.GetComponent<Button>();
            btn.targetGraphic = img;
            ColorBlock cb = btn.colors;
            cb.normalColor = choiceColor;
            cb.highlightedColor = choiceHoverColor;
            cb.pressedColor = accentColor;
            cb.selectedColor = choiceColor;
            btn.colors = cb;
            btn.onClick.AddListener(() => OnChoice(index));

            TextMeshProUGUI label = MakeText("Label", b.transform, promptChoiceFontSize, TextAlignmentOptions.Center, inkColor, true);
            SetRect(label.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            choiceButtons.Add(btn);
            choiceLabels.Add(label);
        }
        promptPanel.SetActive(false);

        // ---- explain card (top center)
        explainPanel = MakePanel("ExplainPanel", canvasGO.transform, new Vector2(0.5f, 1f), explainPosition, explainSize);
        explainPanel.GetComponent<RectTransform>().pivot = new Vector2(0.5f, 1f);
        explainText = MakeText("Text", explainPanel.transform, explainFontSize, TextAlignmentOptions.Center, inkColor, false);
        explainText.enableWordWrapping = true;
        SetRect(explainText.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-110f, -24f));
        MakeCloseButton(explainPanel.transform, false);   // the mouse is locked while shooting, so no button, only the key
        explainPanel.SetActive(false);

        // ---- report card (center, with a dark backdrop so it never mixes with the win screen)
        reportBackdrop = new GameObject("ReportBackdrop", typeof(RectTransform), typeof(Image), typeof(Button));
        reportBackdrop.transform.SetParent(canvasGO.transform, false);
        SetRect((RectTransform)reportBackdrop.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        Image dimImg = reportBackdrop.GetComponent<Image>();
        dimImg.color = new Color(0f, 0f, 0f, reportDim);
        reportBackdrop.GetComponent<Button>().targetGraphic = dimImg;
        reportBackdrop.GetComponent<Button>().transition = Selectable.Transition.None;
        reportBackdrop.GetComponent<Button>().onClick.AddListener(CloseCards);
        reportBackdrop.SetActive(false);

        reportPanel = MakePanel("ReportPanel", canvasGO.transform, new Vector2(0.5f, 0.5f), reportPosition, reportSize);
        reportText = MakeText("Text", reportPanel.transform, reportFontSize, TextAlignmentOptions.TopLeft, inkColor, false);
        reportText.enableWordWrapping = true;
        reportText.richText = true;
        SetRect(reportText.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-48f, -90f));
        MakeCloseButton(reportPanel.transform, reportCloseButton);
        reportPanel.SetActive(false);

        // ---- toast (bottom center, never blocks the mouse)
        toastPanel = MakePanel("ToastPanel", canvasGO.transform, new Vector2(0.5f, 0f), toastPosition, toastSize);
        toastPanel.GetComponent<Image>().raycastTarget = false;
        toastText = MakeText("Text", toastPanel.transform, toastFontSize, TextAlignmentOptions.Center, inkColor, true);
        SetRect(toastText.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-30f, 0f));
        toastPanel.SetActive(false);

        ApplyLayout();
    }

    /// <summary>Applies the sizes, positions, scales and font sizes from the Inspector (also runs live while the game plays).</summary>
    private void ApplyLayout()
    {
        // predict
        RectTransform pr = (RectTransform)promptPanel.transform;
        pr.sizeDelta = promptSize;
        pr.localScale = Vector3.one * promptScale;
        promptTitle.fontSize = promptTitleFontSize;
        promptQuestion.fontSize = promptQuestionFontSize;
        promptQuestion.rectTransform.sizeDelta = new Vector2(-80f, promptQuestionHeight);
        for (int i = 0; i < choiceButtons.Count; i++)
        {
            ((RectTransform)choiceButtons[i].transform).sizeDelta = promptChoiceSize;
            choiceLabels[i].fontSize = promptChoiceFontSize;
        }

        // explain
        RectTransform er = (RectTransform)explainPanel.transform;
        er.anchoredPosition = explainPosition;
        er.sizeDelta = explainSize;
        er.localScale = Vector3.one * explainScale;
        explainText.fontSize = explainFontSize;
        // leave room at the bottom for the 'Press X to close' line (there is no X button on this card)
        explainText.rectTransform.sizeDelta = new Vector2(-48f, -(closeHintHeight + 24f));
        explainText.rectTransform.anchoredPosition = new Vector2(0f, closeHintHeight * 0.5f);

        // message
        RectTransform tr = (RectTransform)toastPanel.transform;
        tr.anchoredPosition = toastPosition;
        tr.sizeDelta = toastSize;
        toastText.fontSize = toastFontSize;

        // close hints
        for (int i = 0; i < closeHints.Count; i++)
        {
            if (closeHints[i] == null) continue;
            closeHints[i].fontSize = closeHintFontSize;
            closeHints[i].rectTransform.sizeDelta = new Vector2(-32f, closeHintHeight);
        }

        // report
        RectTransform rr = (RectTransform)reportPanel.transform;
        rr.anchoredPosition = reportPosition;
        if (reportBackdrop != null) reportBackdrop.GetComponent<Image>().color = new Color(0f, 0f, 0f, reportDim);
        rr.sizeDelta = reportSize;
        rr.localScale = Vector3.one * reportScale;
        reportText.fontSize = reportFontSize;
    }

    // A small X in the top-right corner of a card, plus a hint with the close key at the bottom
    private void MakeCloseButton(Transform card, bool withButton)
    {
        if (withButton) MakeXButton(card);
        MakeCloseHint(card);
    }

    private void MakeXButton(Transform card)
    {
        GameObject b = new GameObject("CloseButton", typeof(RectTransform), typeof(Image), typeof(Button));
        b.transform.SetParent(card, false);
        RectTransform rt = (RectTransform)b.transform;
        rt.anchorMin = rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(1f, 1f);
        rt.anchoredPosition = new Vector2(-12f, -12f);
        rt.sizeDelta = new Vector2(56f, 56f);

        Image img = b.GetComponent<Image>();
        Button btn = b.GetComponent<Button>();
        btn.targetGraphic = img;
        ColorBlock cb = btn.colors;
        cb.normalColor = choiceColor;
        cb.highlightedColor = choiceHoverColor;
        cb.pressedColor = accentColor;
        cb.selectedColor = choiceColor;
        btn.colors = cb;
        btn.onClick.AddListener(CloseCards);

        TextMeshProUGUI x = MakeText("X", b.transform, 34f, TextAlignmentOptions.Center, inkColor, true);
        SetRect(x.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        x.text = "X";
    }

    private void MakeCloseHint(Transform card)
    {
        TextMeshProUGUI hint = MakeText("CloseHint", card, closeHintFontSize, TextAlignmentOptions.BottomRight, new Color(inkColor.r, inkColor.g, inkColor.b, 0.85f), false);
        closeHints.Add(hint);
        hint.rectTransform.anchorMin = new Vector2(0f, 0f);
        hint.rectTransform.anchorMax = new Vector2(1f, 0f);
        hint.rectTransform.pivot = new Vector2(1f, 0f);
        hint.rectTransform.anchoredPosition = new Vector2(-16f, 8f);
        hint.rectTransform.sizeDelta = new Vector2(-32f, closeHintHeight);
        hint.text = "Press " + closeKey + " to close";
    }

    private GameObject MakePanel(string name, Transform parent, Vector2 anchor, Vector2 position, Vector2 size)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        RectTransform rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = anchor;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = position;
        rt.sizeDelta = size;

        Image img = go.GetComponent<Image>();
        img.color = paperColor;
        img.raycastTarget = true;

        Outline outline = go.AddComponent<Outline>();
        outline.effectColor = new Color(0.17f, 0.12f, 0.08f, 0.8f);
        outline.effectDistance = new Vector2(3f, -3f);
        return go;
    }

    private TextMeshProUGUI MakeText(string name, Transform parent, float size, TextAlignmentOptions align, Color color, bool bold)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        TextMeshProUGUI t = go.AddComponent<TextMeshProUGUI>();
        t.fontSize = size;
        t.alignment = align;
        t.color = color;
        t.raycastTarget = false;
        t.enableWordWrapping = false;
        if (bold) t.fontStyle = FontStyles.Bold;

        TMP_FontAsset f = font != null ? font : FindChalkFont();
        if (f != null) t.font = f;
        return t;
    }

    private static void SetRect(RectTransform rt, Vector2 anchorMin, Vector2 anchorMax, Vector2 position, Vector2 sizeDelta)
    {
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.pivot = new Vector2(0.5f, anchorMin.y >= 1f && anchorMax.y >= 1f ? 1f : 0.5f);
        rt.anchoredPosition = position;
        rt.sizeDelta = sizeDelta;
    }

    private static void EnsureEventSystem()
    {
        if (EventSystem.current != null || FindObjectOfType<EventSystem>() != null) return;
        new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
    }

    private static TMP_FontAsset cachedChalk;

    /// <summary>The Chalk font if it is loaded anywhere in the game (null = TextMeshPro default).</summary>
    public static TMP_FontAsset FindChalkFont()
    {
        if (cachedChalk != null) return cachedChalk;
        TMP_FontAsset[] loaded = Resources.FindObjectsOfTypeAll<TMP_FontAsset>();
        for (int i = 0; i < loaded.Length; i++)
        {
            if (loaded[i] != null && loaded[i].name.ToLowerInvariant().Contains("chalk")) { cachedChalk = loaded[i]; break; }
        }
        return cachedChalk;
    }
}