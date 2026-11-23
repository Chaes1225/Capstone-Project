using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class TutorialManagerTirador : MonoBehaviour
{
    // What a step waits for before the next one starts
    public enum StepEnd
    {
        PressContinue,   // the player presses the Continue key
        Move,            // the player moves (WASD)
        HaveAmmo,        // the player picks up a rock
        Shoot,           // the player fires 'Count' shots
        DestroyTargets,  // the player destroys 'Count' targets
        Seconds          // 'Seconds' pass
    }

    [Serializable]
    public class TutorialStep
    {
        [Tooltip("Only a name for you, so the list is easy to read.")]
        public string name = "Step";

        [Tooltip("The panel shown during this step. You can use the same panel for many steps.")]
        public GameObject panel;

        [Tooltip("Replaces the text of the panel for this step. Leave empty to keep the text you wrote in the panel.")]
        [TextArea(2, 5)] public string text = "";

        [Tooltip("What the player must do to go to the next step.")]
        public StepEnd endsWhen = StepEnd.PressContinue;

        [Tooltip("Shots to fire, or targets to destroy (Shoot and DestroyTargets).")]
        public int count = 1;

        [Tooltip("Seconds to wait (Seconds).")]
        public float seconds = 3f;

        [Tooltip("Can the player shoot during this step? Once switched on, it stays on.")]
        public bool allowShooting = false;

        [Tooltip("HUD objects that appear at the start of this step (they fade in and stay). Before that they are hidden. Drag them from the Hierarchy: MISSION TRACKER, AMMO PICKUP PANEL, ANGLE, crosshair... Do not add the Force Bar: it already appears by itself when the player starts pulling.")]
        public GameObject[] revealHUD;

        [Tooltip("The rocks on the ground glow during this step (their Target Outline turns on), so the player sees what you are talking about.")]
        public bool glowRocks = false;

        [Tooltip("Targets are brought in at the start of this step. Before the first step with this ticked, no target exists. Once on, it stays on.")]
        public bool spawnTargets = false;

        [Tooltip("A HUD object to point out (for example AMMO PICKUP PANEL or MISSION TRACKER). The rest of the screen is dimmed and a glowing frame pulses around it during the step.")]
        public GameObject highlight;

        [Tooltip("Examples to show during this step. Drag PREFABS from the Project window (they appear in front of the player and are removed after the step) or objects that are already in the scene (they are switched on, then off). Example targets cannot be hit.")]
        public GameObject[] showDuringStep;
    }

    [Header("Tutorial UI Panels (your existing panels)")]
    public GameObject movementPanel;
    public GameObject pickupPanel;
    public GameObject shootingPanel;
    public GameObject destroyTargetsPanel;
    public TextMeshProUGUI destroyTargetsProgressText;
    public GameObject completionPanel;
    [Tooltip("Optional extra panel for the explaining steps (HUD, weight, targets). Leave empty to reuse the Pickup panel.")]
    public GameObject tipPanel;

    [Header("Player Component References")]
    public PlayerMovement playerMovement;
    public PlayerShoot playerShoot;
    public PlayerVision playerVision;

    [Header("Zone 1 Settings")]
    public GameObject zone1Holder;
    [SerializeField] private int zone1TargetGoal = 4;

    [Header("Steps (edit, add, remove or reorder them here)")]
    [Tooltip("Key that closes an explaining step.")]
    [SerializeField] private KeyCode continueKey = KeyCode.Return;
    [SerializeField] private string continueHint = "\n<size=70%>(Press ENTER to continue)</size>";
    [Header("Example targets (Show During Step)")]
    [Tooltip("How far in front of the player the examples appear (meters).")]
    [SerializeField] private float exampleDistance = 9f;
    [Tooltip("Space between the examples (meters).")]
    [SerializeField] private float exampleSpacing = 4.5f;
    [Tooltip("A pendulum hangs from a pivot above it. This is how high its lowest point rests above the ground (meters).")]
    [SerializeField] private float pendulumHeight = 1.5f;

    [Header("HUD reveal")]
    [Tooltip("Seconds the HUD takes to fade in when a step reveals it.")]
    [SerializeField] private float hudFadeSeconds = 0.6f;

    [Header("Spotlight (emphasis on a HUD object)")]
    [Tooltip("How dark the rest of the screen gets while a HUD object is pointed out (0 = no dimming).")]
    [SerializeField, Range(0f, 0.9f)] private float spotlightDim = 0.45f;
    [SerializeField] private Color spotlightColor = new Color(1f, 0.85f, 0.2f, 1f);
    [Tooltip("Space between the HUD object and the frame, in pixels.")]
    [SerializeField] private float spotlightPadding = 12f;
    [SerializeField] private float spotlightThickness = 6f;
    public TutorialStep[] steps;

    [HideInInspector] public bool isTutorialRunning = false;

    private Coroutine activeTutorialRoutine;
    private readonly List<CanvasGroup> hiddenHUD = new List<CanvasGroup>();
    private readonly List<GameObject> spawnedExamples = new List<GameObject>();
    private readonly Dictionary<GameObject, string> originalText = new Dictionary<GameObject, string>();

    // Fills the list with a ready-made tutorial the first time (so it shows in the Inspector and you can change it)
    private void Reset() { steps = BuildDefaultSteps(); }
    private void OnValidate()
    {
        if (steps == null || steps.Length == 0) steps = BuildDefaultSteps();
    }

    private TutorialStep[] BuildDefaultSteps()
    {
        GameObject tip = tipPanel != null ? tipPanel : pickupPanel;
        return new[]
        {
            new TutorialStep { name = "1 Move", panel = movementPanel, endsWhen = StepEnd.Move },
            new TutorialStep { name = "2 Pick up a rock", panel = pickupPanel, endsWhen = StepEnd.HaveAmmo, glowRocks = true },
            new TutorialStep { name = "3 Ammo panel and weight", panel = tip, endsWhen = StepEnd.PressContinue,
                text = "AMMO PANEL: it shows the rocks you carry and their weight in kg.\nA heavy rock needs more energy to fly fast, but it hits harder. A light rock flies fast with less energy." },
            new TutorialStep { name = "4 Power bar", panel = shootingPanel, endsWhen = StepEnd.Shoot, count = 1, allowShooting = true, spawnTargets = true,
                text = "Hold LEFT CLICK to pull the sling. The POWER bar fills up: a longer pull stores more energy.\nRelease to shoot!" },
            new TutorialStep { name = "5 Compare two pulls", panel = tip, endsWhen = StepEnd.Shoot, count = 2, allowShooting = true,
                text = "Shoot two more times: one SHORT pull and one LONG pull.\nWhich one goes farther? Pick up more rocks if you run out." },
            new TutorialStep { name = "6 Mission tracker", panel = tip, endsWhen = StepEnd.PressContinue, allowShooting = true,
                text = "MISSION TRACKER (top-left): it counts the targets you destroyed.\nDestroy them all to clear the level." },
            new TutorialStep { name = "7 Kinds of targets", panel = tip, endsWhen = StepEnd.PressContinue, allowShooting = true,
                text = "Not every target stands still:\n- RAIL targets slide left and right.\n- PENDULUM targets swing.\n- ARMORED targets bounce weak shots.\n- FRIENDLY targets must NOT be hit!" },
            new TutorialStep { name = "8 Destroy the targets", panel = destroyTargetsPanel, endsWhen = StepEnd.DestroyTargets, count = zone1TargetGoal, allowShooting = true },
            new TutorialStep { name = "9 Done", panel = completionPanel, endsWhen = StepEnd.Seconds, seconds = 2.5f, allowShooting = true },
        };
    }

    private void Start()
    {
        HideAllPanels();
    }

    public void HideAllPanels()
    {
        if (movementPanel != null) movementPanel.SetActive(false);
        if (pickupPanel != null) pickupPanel.SetActive(false);
        if (shootingPanel != null) shootingPanel.SetActive(false);
        if (destroyTargetsPanel != null) destroyTargetsPanel.SetActive(false);
        if (completionPanel != null) completionPanel.SetActive(false);
        if (tipPanel != null) tipPanel.SetActive(false);
        HideSpotlight();
        if (steps != null)
            for (int i = 0; i < steps.Length; i++)
                if (steps[i] != null && steps[i].panel != null) steps[i].panel.SetActive(false);
    }

    public void StartTutorialSequence()
    {
        if (activeTutorialRoutine != null)
        {
            StopCoroutine(activeTutorialRoutine);
        }

        RestoreHUD();
        isTutorialRunning = true;
        activeTutorialRoutine = StartCoroutine(TutorialSequence());
    }

    /// <summary>Stops the tutorial (leaving the level) and gives the HUD back.</summary>
    public void StopTutorial()
    {
        if (activeTutorialRoutine != null) { StopCoroutine(activeTutorialRoutine); activeTutorialRoutine = null; }
        isTutorialRunning = false;
        HideAllPanels();
        HideSpotlight();
        SetRockGlow(false);
        for (int i = 0; i < spawnedExamples.Count; i++) if (spawnedExamples[i] != null) Destroy(spawnedExamples[i]);
        spawnedExamples.Clear();
        RestoreHUD();
    }

    // Shows every HUD object the tutorial had hidden
    private void RestoreHUD()
    {
        for (int i = 0; i < hiddenHUD.Count; i++)
        {
            if (hiddenHUD[i] == null) continue;
            hiddenHUD[i].alpha = 1f;
            hiddenHUD[i].blocksRaycasts = true;
            hiddenHUD[i].interactable = true;
        }
        hiddenHUD.Clear();
    }

    // Hides (without switching off, so the HUD scripts keep working) every object that a step reveals later
    private void HideTutorialHUD()
    {
        if (steps == null) return;
        for (int s = 0; s < steps.Length; s++)
        {
            if (steps[s] == null || steps[s].revealHUD == null) continue;
            for (int k = 0; k < steps[s].revealHUD.Length; k++)
            {
                GameObject hud = steps[s].revealHUD[k];
                if (hud == null) continue;
                CanvasGroup cg = hud.GetComponent<CanvasGroup>();
                if (cg == null) cg = hud.AddComponent<CanvasGroup>();
                if (hiddenHUD.Contains(cg)) continue;
                cg.alpha = 0f;
                cg.blocksRaycasts = false;
                cg.interactable = false;
                hiddenHUD.Add(cg);
            }
        }
    }

    private void RevealHUD(TutorialStep step)
    {
        if (step.revealHUD == null) return;
        for (int k = 0; k < step.revealHUD.Length; k++)
        {
            GameObject hud = step.revealHUD[k];
            if (hud == null) continue;
            CanvasGroup cg = hud.GetComponent<CanvasGroup>();
            if (cg != null) StartCoroutine(FadeInHUD(cg));
        }
    }

    private IEnumerator FadeInHUD(CanvasGroup cg)
    {
        float t = 0f;
        float length = Mathf.Max(0.01f, hudFadeSeconds);
        while (t < length && cg != null)
        {
            t += Time.unscaledDeltaTime;
            cg.alpha = Mathf.Clamp01(t / length);
            yield return null;
        }
        if (cg != null) { cg.alpha = 1f; cg.blocksRaycasts = true; cg.interactable = true; }
    }

    private IEnumerator TutorialSequence()
    {
        // 1. Initial state
        if (playerShoot != null) playerShoot.enabled = false;
        if (playerVision != null) playerVision.enabled = false;
        if (zone1Holder != null) zone1Holder.SetActive(true);

        // No target until a step asks for one
        if (GameManagerTirador.Instance != null) GameManagerTirador.Instance.holdTargetSpawns = true;
        GameObject[] oldTargets = GameObject.FindGameObjectsWithTag("Target");
        for (int i = 0; i < oldTargets.Length; i++) Destroy(oldTargets[i]);

        if (steps == null || steps.Length == 0) steps = BuildDefaultSteps();

        // Wait one frame so the level's own HUD setup finishes first, then hide the HUD that the steps reveal later
        yield return null;
        HideTutorialHUD();
        HideAllPanels();

        // Example objects placed in the scene stay hidden until their step
        for (int s = 0; s < steps.Length; s++)
        {
            if (steps[s] == null || steps[s].showDuringStep == null) continue;
            for (int k = 0; k < steps[s].showDuringStep.Length; k++)
            {
                GameObject ex = steps[s].showDuringStep[k];
                if (ex != null && ex.scene.IsValid()) ex.SetActive(false);
            }
        }

        // 2. Play every step in order
        for (int i = 0; i < steps.Length; i++)
        {
            TutorialStep step = steps[i];
            if (step == null) continue;
            yield return RunStep(step, i == steps.Length - 1);
        }

        // 3. Finish: turn the panels off, then show the win Polaroid
        if (GameManagerTirador.Instance != null) GameManagerTirador.Instance.holdTargetSpawns = false;
        RestoreHUD();
        HideAllPanels();
        HideSpotlight();
        if (playerVision != null) playerVision.enabled = true;
        isTutorialRunning = false;

        if (GameManagerTirador.Instance != null)
        {
            GameManagerTirador.Instance.TriggerTutorialWin();
        }
    }

    private IEnumerator RunStep(TutorialStep step, bool isLast)
    {
        // Show this step only
        HideAllPanels();
        RevealHUD(step);
        SetPanelText(step);
        if (step.panel != null) step.panel.SetActive(true);
        ShowExamples(step);

        if (step.allowShooting && playerShoot != null) playerShoot.enabled = true;

        // Bring the targets in when this step asks for it
        if (step.spawnTargets && GameManagerTirador.Instance != null && GameManagerTirador.Instance.holdTargetSpawns)
        {
            GameManagerTirador.Instance.holdTargetSpawns = false;
            GameManagerTirador.Instance.SpawnTarget();
        }
        float nextGlowCheck = 0f;
        if (isLast && playerVision != null) playerVision.enabled = true;

        RectTransform spot = step.highlight != null ? step.highlight.GetComponent<RectTransform>() : null;

        int startScore = GameManagerTirador.Instance != null ? GameManagerTirador.Instance.currentScore : 0;
        int shots = 0;
        int lastAmmo = playerShoot != null ? playerShoot.ammoCount : 0;
        float timer = 0f;
        bool moved = false;

        while (true)
        {
            timer += Time.deltaTime;

            // Rocks glow only during the steps that ask for it (also covers rocks that spawn during the step)
            if (Time.unscaledTime >= nextGlowCheck)
            {
                SetRockGlow(step.glowRocks);   // on for the steps that ask for it, OFF for all the others
                nextGlowCheck = Time.unscaledTime + 0.3f;
            }

            if (spot != null) UpdateSpotlight(spot); else HideSpotlight();

            // A shot is counted when a rock really leaves the sling (the rock count drops by one).
            // This does not count the click that finished the previous step, or a click with no rock.
            if (playerShoot != null)
            {
                int ammoNow = playerShoot.ammoCount;
                if (step.allowShooting && lastAmmo - ammoNow == 1) shots++;
                lastAmmo = ammoNow;
            }

            bool done = false;
            switch (step.endsWhen)
            {
                case StepEnd.Move:
                    if (Mathf.Abs(Input.GetAxisRaw("Horizontal")) > 0.15f || Mathf.Abs(Input.GetAxisRaw("Vertical")) > 0.15f) moved = true;
                    if (moved && timer > 1.5f) done = true;
                    break;
                case StepEnd.HaveAmmo:
                    done = playerShoot != null && playerShoot.ammoCount > 0;
                    break;
                case StepEnd.Shoot:
                    done = shots >= Mathf.Max(1, step.count);
                    break;
                case StepEnd.DestroyTargets:
                    {
                        int score = GameManagerTirador.Instance != null ? GameManagerTirador.Instance.currentScore : 0;
                        int destroyed = score - startScore;
                        int goal = Mathf.Max(1, step.count);
                        if (destroyTargetsProgressText != null)
                            destroyTargetsProgressText.text = "Targets: " + Mathf.Clamp(destroyed, 0, goal) + " / " + goal;
                        done = destroyed >= goal;
                        break;
                    }
                case StepEnd.Seconds:
                    done = timer >= step.seconds;
                    break;
                default: // PressContinue
                    done = timer > 0.4f && Input.GetKeyDown(continueKey);
                    break;
            }

            if (done) break;
            yield return null;
        }

        if (step.endsWhen == StepEnd.DestroyTargets) yield return new WaitForSeconds(0.4f);

        SetRockGlow(false);
        HideSpotlight();
        HideExamples(step);
    }

    // Prefabs are spawned in front of the player; objects already in the scene are switched on
    private void ShowExamples(TutorialStep step)
    {
        if (step.showDuringStep == null) return;

        Transform player = playerShoot != null ? playerShoot.transform : transform;
        Transform cam = Camera.main != null ? Camera.main.transform : player;
        Vector3 forward = Vector3.ProjectOnPlane(cam.forward, Vector3.up);
        if (forward.sqrMagnitude < 0.001f) forward = player.forward;
        forward.Normalize();
        Vector3 right = Vector3.Cross(Vector3.up, forward);
        float yaw = Quaternion.LookRotation(forward, Vector3.up).eulerAngles.y;

        int count = 0;
        for (int i = 0; i < step.showDuringStep.Length; i++) if (step.showDuringStep[i] != null) count++;

        int index = 0;
        for (int i = 0; i < step.showDuringStep.Length; i++)
        {
            GameObject go = step.showDuringStep[i];
            if (go == null) continue;

            if (go.scene.IsValid())
            {
                go.SetActive(true);                       // already in the scene
            }
            else
            {
                Vector3 pos = player.position + forward * exampleDistance + right * ((index - (count - 1) * 0.5f) * exampleSpacing);
                if (Physics.Raycast(pos + Vector3.up * 15f, Vector3.down, out RaycastHit hit, 40f, ~0, QueryTriggerInteraction.Ignore))
                    pos = hit.point;

                GameObject example = Instantiate(go, pos, Quaternion.Euler(0f, yaw, 0f) * go.transform.rotation);
                example.SetActive(true);

                // A pendulum swings from a pivot above it: raise it so the ball hangs above the ground, not inside it
                if (example.GetComponentInChildren<MovingTargetPendulum>(true) != null)
                {
                    bool found = false;
                    float lowest = 0f;
                    Renderer[] rends = example.GetComponentsInChildren<Renderer>();
                    for (int k = 0; k < rends.Length; k++)
                    {
                        if (rends[k] is ParticleSystemRenderer || rends[k] is TrailRenderer || rends[k] is LineRenderer) continue;
                        float low = rends[k].bounds.min.y;
                        if (!found || low < lowest) { lowest = low; found = true; }
                    }
                    if (found) example.transform.position += Vector3.up * (pos.y + pendulumHeight - lowest);
                }

                // For display only: nothing can hit it, and it is not counted as a target
                Collider[] cols = example.GetComponentsInChildren<Collider>(true);
                for (int k = 0; k < cols.Length; k++) cols[k].enabled = false;
                example.tag = "Untagged";

                // No falling: a Brick has a Rigidbody, and with its collider off it would drop through the floor
                Rigidbody[] bodies = example.GetComponentsInChildren<Rigidbody>(true);
                for (int k = 0; k < bodies.Length; k++)
                {
                    bodies[k].useGravity = false;
                    bodies[k].isKinematic = true;
                }
                spawnedExamples.Add(example);
            }
            index++;
        }
    }

    private void HideExamples(TutorialStep step)
    {
        for (int i = 0; i < spawnedExamples.Count; i++)
            if (spawnedExamples[i] != null) Destroy(spawnedExamples[i]);
        spawnedExamples.Clear();

        if (step.showDuringStep == null) return;
        for (int i = 0; i < step.showDuringStep.Length; i++)
        {
            GameObject go = step.showDuringStep[i];
            if (go != null && go.scene.IsValid()) go.SetActive(false);   // never touch prefab assets
        }
    }

    // ------------------------------------------------------------------ spotlight
    // A dark layer with a hole around the HUD object, plus a pulsing frame. Built the first time it is needed.
    private GameObject spotRoot;
    private RectTransform[] dimBars;     // top, bottom, left, right
    private RectTransform[] frameBars;   // top, bottom, left, right
    private RectTransform[] ringBars;    // top, bottom, left, right (expanding ring)
    private Image[] frameImages, ringImages;

    private void BuildSpotlight()
    {
        spotRoot = new GameObject("TutorialSpotlight", typeof(RectTransform), typeof(Canvas));
        spotRoot.transform.SetParent(transform, false);
        Canvas canvas = spotRoot.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 500;   // above every other UI

        dimBars = new RectTransform[4];
        frameBars = new RectTransform[4];
        ringBars = new RectTransform[4];
        frameImages = new Image[4];
        ringImages = new Image[4];
        for (int i = 0; i < 4; i++) { dimBars[i] = MakeBar("Dim" + i, Color.black); }
        for (int i = 0; i < 4; i++) { frameBars[i] = MakeBar("Frame" + i, spotlightColor); frameImages[i] = frameBars[i].GetComponent<Image>(); }
        for (int i = 0; i < 4; i++) { ringBars[i] = MakeBar("Ring" + i, spotlightColor); ringImages[i] = ringBars[i].GetComponent<Image>(); }
        spotRoot.SetActive(false);
    }

    private RectTransform MakeBar(string barName, Color color)
    {
        GameObject go = new GameObject(barName, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(spotRoot.transform, false);
        RectTransform rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = Vector2.zero;
        rt.pivot = Vector2.zero;
        Image img = go.GetComponent<Image>();
        img.color = color;
        img.raycastTarget = false;   // never blocks the mouse
        return rt;
    }

    private static void PlaceBar(RectTransform bar, float x, float y, float w, float h)
    {
        bar.anchoredPosition = new Vector2(x, y);
        bar.sizeDelta = new Vector2(Mathf.Max(0f, w), Mathf.Max(0f, h));
    }

    // Four bars that make a rectangle outline
    private static void PlaceOutline(RectTransform[] bars, float xMin, float yMin, float xMax, float yMax, float t)
    {
        PlaceBar(bars[0], xMin, yMax - t, xMax - xMin, t);   // top
        PlaceBar(bars[1], xMin, yMin, xMax - xMin, t);       // bottom
        PlaceBar(bars[2], xMin, yMin, t, yMax - yMin);       // left
        PlaceBar(bars[3], xMax - t, yMin, t, yMax - yMin);   // right
    }

    private void UpdateSpotlight(RectTransform target)
    {
        if (target == null || !target.gameObject.activeInHierarchy) { HideSpotlight(); return; }
        if (spotRoot == null) BuildSpotlight();

        // The HUD object's corners in screen pixels
        Canvas parentCanvas = target.GetComponentInParent<Canvas>();
        Camera cam = (parentCanvas != null && parentCanvas.renderMode != RenderMode.ScreenSpaceOverlay) ? parentCanvas.worldCamera : null;
        Vector3[] corners = new Vector3[4];
        target.GetWorldCorners(corners);
        float xMin = float.MaxValue, yMin = float.MaxValue, xMax = float.MinValue, yMax = float.MinValue;
        for (int i = 0; i < 4; i++)
        {
            Vector2 s = (cam != null) ? (Vector2)cam.WorldToScreenPoint(corners[i]) : (Vector2)corners[i];
            xMin = Mathf.Min(xMin, s.x); xMax = Mathf.Max(xMax, s.x);
            yMin = Mathf.Min(yMin, s.y); yMax = Mathf.Max(yMax, s.y);
        }
        xMin -= spotlightPadding; yMin -= spotlightPadding; xMax += spotlightPadding; yMax += spotlightPadding;

        float W = Screen.width, H = Screen.height;
        xMin = Mathf.Clamp(xMin, 0f, W); xMax = Mathf.Clamp(xMax, 0f, W);
        yMin = Mathf.Clamp(yMin, 0f, H); yMax = Mathf.Clamp(yMax, 0f, H);

        spotRoot.SetActive(true);

        // Dark layer with a hole
        Color dim = new Color(0f, 0f, 0f, spotlightDim);
        PlaceBar(dimBars[0], 0f, yMax, W, H - yMax);          // above
        PlaceBar(dimBars[1], 0f, 0f, W, yMin);                // below
        PlaceBar(dimBars[2], 0f, yMin, xMin, yMax - yMin);    // left
        PlaceBar(dimBars[3], xMax, yMin, W - xMax, yMax - yMin); // right
        for (int i = 0; i < 4; i++) dimBars[i].GetComponent<Image>().color = dim;

        // Frame: pulses in brightness
        float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 5f);
        PlaceOutline(frameBars, xMin, yMin, xMax, yMax, spotlightThickness);
        Color fc = spotlightColor; fc.a = 0.7f + 0.3f * pulse;
        for (int i = 0; i < 4; i++) frameImages[i].color = fc;

        // Ring: grows outward and fades, again and again
        float cycle = Mathf.Repeat(Time.unscaledTime * 0.9f, 1f);
        float grow = cycle * 28f;
        PlaceOutline(ringBars, xMin - grow, yMin - grow, xMax + grow, yMax + grow, spotlightThickness * 0.6f);
        Color rc = spotlightColor; rc.a = (1f - cycle) * 0.8f;
        for (int i = 0; i < 4; i++) ringImages[i].color = rc;
    }

    private void HideSpotlight()
    {
        if (spotRoot != null && spotRoot.activeSelf) spotRoot.SetActive(false);
    }

    // Turns the Target Outline of every rock on the ground on or off
    private void SetRockGlow(bool on)
    {
        GameObject[] ammo = GameObject.FindGameObjectsWithTag("Ammo");
        for (int i = 0; i < ammo.Length; i++)
        {
            TargetOutline[] outlines = ammo[i].GetComponentsInChildren<TargetOutline>(true);
            for (int k = 0; k < outlines.Length; k++) outlines[k].SetGlow(on);
        }
    }

    // Writes the step text into the first text of the panel (or restores the panel's own text)
    private void SetPanelText(TutorialStep step)
    {
        if (step.panel == null) return;
        if (step.panel == destroyTargetsPanel && string.IsNullOrEmpty(step.text)) return; // the progress counter writes its own text

        TMP_Text label = step.panel.GetComponentInChildren<TMP_Text>(true);
        if (label == null) return;

        if (!originalText.ContainsKey(step.panel)) originalText[step.panel] = label.text;

        if (string.IsNullOrEmpty(step.text))
        {
            label.text = originalText[step.panel];
        }
        else
        {
            string t = step.text;
            if (step.endsWhen == StepEnd.PressContinue) t += continueHint;
            label.richText = true;
            label.text = t;
        }
    }
}