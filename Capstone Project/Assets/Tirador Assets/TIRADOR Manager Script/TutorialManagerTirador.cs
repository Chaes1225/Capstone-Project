using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

[DefaultExecutionOrder(-500)]   // runs its Awake before other scripts, so the scene examples are saved and switched off before anything else touches them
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
    [Tooltip("ON: the objects in 'Show During Step' are for looking only. Rocks pass through them and they never count as targets. This also covers objects you placed in the scene by hand. They go back to normal when the step ends. An armored Brick cannot be broken by the tutorial rocks, so leave this ON.")]
    [SerializeField] private bool examplesDisplayOnly = true;
    [Tooltip("ON: every example, even the ones you placed in the scene, is copied in front of the player and set on the ground. OFF (default): examples from the scene are shown exactly where you placed them.")]
    [SerializeField] private bool placeExamplesInFront = false;

    [Header("Step feedback: done flash, pop, sounds, progress, buttons")]
    [Tooltip("Show the progress dots and the NEXT / SKIP buttons at the bottom of the screen.")]
    [SerializeField] private bool showControls = true;
    [Tooltip("Lets the player skip a step that asks for an action (move, pick up, shoot, destroy). Explaining steps use NEXT instead. The mouse is locked while playing, so the buttons are used with keys.")]
    [SerializeField] private bool allowSkipStep = true;
    [SerializeField] private KeyCode skipKey = KeyCode.Tab;
    [SerializeField] private Vector2 controlsOffset = new Vector2(0f, 40f);
    [Tooltip("Banner shown when the player completes a step.")]
    [SerializeField] private string doneText = "STEP COMPLETE!";
    [Tooltip("Where the STEP COMPLETE banner sits, measured from the top center of the screen. Y is negative to go down (-150 = 150 pixels below the top).")]
    [SerializeField] private Vector2 doneBannerOffset = new Vector2(0f, -150f);
    [SerializeField] private Vector2 doneBannerSize = new Vector2(520f, 90f);
    [Tooltip("OPTIONAL. Make your own banner in the Canvas (an Image with text), place it with the Rect tool in the Scene view, and drag it here. It is then used instead of the built-in one, and Offset / Size / Rotation / Scale below are ignored. It is switched on only when a step is completed, so you can leave it ticked on while you design it.")]
    [SerializeField] private GameObject doneBannerObject;
    [Tooltip("While the tutorial runs, keeps the built-in banner on screen so you can tune the values below and see them change live. Untick when done.")]
    [SerializeField] private bool previewDoneBanner = false;
    [Tooltip("Tilt of the banner in degrees (try -4 for a stamped look).")]
    [SerializeField] private float doneBannerRotation = 0f;
    [Tooltip("Makes the banner bigger or smaller, including its text. 1 = normal.")]
    [SerializeField] private float doneBannerScale = 1f;
    [SerializeField] private Color doneColor = new Color(0.30f, 0.80f, 0.35f, 1f);
    [SerializeField] private float doneSeconds = 0.8f;
    [Tooltip("Seconds the panel takes to pop in when a new step starts.")]
    [SerializeField] private float popSeconds = 0.25f;
    [Header("Sounds (leave empty to use the built-in sounds)")]
    [SerializeField] private AudioClip doneSound;
    [SerializeField] private AudioClip nextSound;
    [SerializeField, Range(0f, 1f)] private float soundVolume = 0.6f;

    [Header("HUD reveal")]
    [Tooltip("Seconds the HUD takes to fade in when a step reveals it.")]
    [SerializeField] private float hudFadeSeconds = 0.6f;

    [Header("Spotlight (emphasis on a HUD object)")]
    [Tooltip("How dark the rest of the screen gets while a HUD object is pointed out (0 = no dimming).")]
    [SerializeField, Range(0f, 0.9f)] private float spotlightDim = 0.45f;
    [Tooltip("Layer order of the dark layer. It must be ABOVE your Canvas' Sort Order (so it darkens the game and the HUD) and BELOW the Step Panel Order. Default 400.")]
    [SerializeField] private int spotlightDimOrder = 400;
    [Tooltip("Layer order of the tutorial text panel. It must be ABOVE the Spotlight Dim Order, so the text panel stays bright on top of the dark layer. Default 460.")]
    [SerializeField] private int stepPanelOrder = 460;
    [Tooltip("Layer order of the dark layer while the game is paused. Keep it BELOW your Canvas (0), so the pause menu and the other UI sit on top of it. Default -10.")]
    [SerializeField] private int spotlightDimOrderWhilePaused = -10;
    [Tooltip("Layer order of the STEP COMPLETE banner. It must be ABOVE the Step Panel Order, so the banner is not hidden behind the text panel. Default 480.")]
    [SerializeField] private int doneBannerOrder = 480;
    [SerializeField] private Color spotlightColor = new Color(1f, 0.85f, 0.2f, 1f);
    [Tooltip("While the player HOLDS the pull, the dark layer fades to this lighter value (so aiming is not dark). It darkens again when the pull ends. Set it equal to Spotlight Dim to turn this off.")]
    [SerializeField, Range(0f, 0.9f)] private float spotlightDimWhilePulling = 0.1f;
    [Tooltip("How fast the dark layer lightens and darkens (higher = faster).")]
    [SerializeField] private float spotlightDimFadeSpeed = 3f;
    private float shownDim = -1f;
    [Tooltip("Space between the HUD object and the frame, in pixels.")]
    [SerializeField] private float spotlightPadding = 12f;
    [SerializeField] private float spotlightThickness = 6f;
    public TutorialStep[] steps;

    [HideInInspector] public bool isTutorialRunning = false;

    private Coroutine activeTutorialRoutine;
    private bool nextRequested, skipStepRequested;
    private GameObject nextButtonGO, skipButtonGO;
    private int currentStepIndex;
    private GameObject controlsRoot, doneBanner;
    private Vector3 bannerBaseScale = Vector3.one;
    private bool bannerInCue;
    private RectTransform pipRow;
    private readonly List<Image> pips = new List<Image>();
    private AudioSource sfx;
    private AudioClip builtDone, builtNext;
    private readonly List<CanvasGroup> hiddenHUD = new List<CanvasGroup>();
    private readonly List<GameObject> spawnedExamples = new List<GameObject>();
    private readonly List<System.Action> exampleRestore = new List<System.Action>();   // undo list for scene examples made display-only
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

    private void Awake()
    {
        // Example objects placed in the scene (Brick, rail, pendulum...) must be switched off BEFORE the first physics step.
        // If they are active for even a moment, their Rigidbody settles or is pushed out of the floor, and they end up
        // somewhere else (the "Brick goes up when I press Play" bug). Their start pose is saved so the step can put them back.
        HideSceneExamples();
    }

    private void Start()
    {
        HideAllPanels();
    }

    private class SavedPose { public Vector3 position; public Quaternion rotation; }
    private readonly Dictionary<GameObject, SavedPose> sceneExamplePoses = new Dictionary<GameObject, SavedPose>();

    private void HideSceneExamples()
    {
        if (steps == null) return;
        for (int s = 0; s < steps.Length; s++)
        {
            if (steps[s] == null || steps[s].showDuringStep == null) continue;
            for (int k = 0; k < steps[s].showDuringStep.Length; k++)
            {
                GameObject ex = steps[s].showDuringStep[k];
                if (ex == null || !ex.scene.IsValid()) continue;
                if (!sceneExamplePoses.ContainsKey(ex))
                    sceneExamplePoses[ex] = new SavedPose { position = ex.transform.position, rotation = ex.transform.rotation };
                ex.SetActive(false);
            }
        }
    }

    // Puts a scene example back exactly where it was placed in the editor, and stops any leftover movement
    private void RestoreExamplePose(GameObject ex)
    {
        SavedPose pose;
        if (!sceneExamplePoses.TryGetValue(ex, out pose)) return;
        ex.transform.SetPositionAndRotation(pose.position, pose.rotation);
        Rigidbody[] bodies = ex.GetComponentsInChildren<Rigidbody>(true);
        for (int i = 0; i < bodies.Length; i++)
        {
            if (bodies[i].gameObject == ex)
            {
                bodies[i].position = pose.position;
                bodies[i].rotation = pose.rotation;
            }
            if (!bodies[i].isKinematic) { bodies[i].velocity = Vector3.zero; bodies[i].angularVelocity = Vector3.zero; }
        }
        Physics.SyncTransforms();
    }

    // ------------------------------------------------------------------ pause (Esc is the strongest panel)
    public static TutorialManagerTirador Instance { get; private set; }
    private void OnEnable() { Instance = this; }
    private void OnDestroy() { if (Instance == this) Instance = null; }

    private bool suspended;
    private readonly List<GameObject> suspendedUI = new List<GameObject>();

    /// <summary>
    /// Hides every tutorial panel (step text, dots, skip button, spotlight, STEP COMPLETE banner) while the pause menu
    /// or settings is open, and brings them back on resume. Only the pause menu is left on screen.
    /// </summary>
    public void SetSuspended(bool value)
    {
        if (suspended == value) return;
        suspended = value;

        if (dimRoot != null) dimRoot.GetComponent<Canvas>().sortingOrder = suspended ? spotlightDimOrderWhilePaused : spotlightDimOrder;

        if (suspended)
        {
            HideTutorialUIForPause();
        }
        else
        {
            for (int i = 0; i < suspendedUI.Count; i++)
                if (suspendedUI[i] != null) suspendedUI[i].SetActive(true);
            suspendedUI.Clear();
        }
    }

    private void HideTutorialUIForPause()
    {
        HideForPause(movementPanel); HideForPause(pickupPanel); HideForPause(shootingPanel);
        HideForPause(destroyTargetsPanel); HideForPause(completionPanel); HideForPause(tipPanel);
        if (steps != null)
            for (int i = 0; i < steps.Length; i++)
                if (steps[i] != null) HideForPause(steps[i].panel);
        HideForPause(controlsRoot); HideForPause(spotRoot);   // the dark layer stays: the pause menu sits above it
        HideForPause(doneBanner); HideForPause(doneBannerObject);
    }

    private void HideForPause(GameObject go)
    {
        if (go == null || !go.activeSelf) return;
        go.SetActive(false);
        if (!suspendedUI.Contains(go)) suspendedUI.Add(go);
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
        suspended = false;
        suspendedUI.Clear();
        HideAllPanels();
        HideSpotlight();
        HideControls();
        SetRockGlow(false);
        for (int i = 0; i < spawnedExamples.Count; i++) if (spawnedExamples[i] != null) Destroy(spawnedExamples[i]);
        spawnedExamples.Clear();
        RestoreSceneExamples();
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
        skipStepRequested = false;
        nextRequested = false;
        BuildControls();

        // Example objects placed in the scene stay hidden until their step
        HideSceneExamples();

        // 2. Play every step in order
        for (int i = 0; i < steps.Length; i++)
        {
            TutorialStep step = steps[i];
            if (step == null) continue;
            currentStepIndex = i;
            yield return RunStep(step, i == steps.Length - 1);
        }
        HideControls();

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

    // Gives the text panel its own layer above the dark layer, so it is the one thing the dim does not cover
    private void LiftAboveDim(GameObject panel)
    {
        if (panel == null) return;
        Canvas c = panel.GetComponent<Canvas>();
        if (c == null) c = panel.AddComponent<Canvas>();
        c.overrideSorting = true;
        c.sortingOrder = stepPanelOrder;
    }

    // The STEP COMPLETE banner gets a layer above the text panel
    private void LiftBanner(GameObject banner)
    {
        if (banner == null) return;
        Canvas c = banner.GetComponent<Canvas>();
        if (c == null) c = banner.AddComponent<Canvas>();
        c.overrideSorting = true;
        c.sortingOrder = doneBannerOrder;
    }

    private IEnumerator RunStep(TutorialStep step, bool isLast)
    {
        // Show this step only
        HideAllPanels();
        RevealHUD(step);
        SetPanelText(step);
        if (step.panel != null)
        {
            step.panel.SetActive(true);
            LiftAboveDim(step.panel);
            StartCoroutine(PopPanel(step.panel));
            PlaySound(false);
        }
        UpdatePips(currentStepIndex);
        ShowStepButtons(step);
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
        bool natural = false;
        nextRequested = false;
        skipStepRequested = false;

        while (true)
        {
            timer += Time.deltaTime;
            TickControls();

            // Rocks glow only during the steps that ask for it (also covers rocks that spawn during the step)
            if (Time.unscaledTime >= nextGlowCheck)
            {
                SetRockGlow(step.glowRocks);   // on for the steps that ask for it, OFF for all the others
                nextGlowCheck = Time.unscaledTime + 0.3f;
            }

            if (spot != null) UpdateSpotlight(spot); else HideSpotlight();

            // If this step points at the battery panel, the battery shows a slow demo fill until the player really pulls
            if (AmmoHUDManager.Instance != null)
                AmmoHUDManager.Instance.SetDemo(spot != null && spot == AmmoHUDManager.Instance.PanelRect);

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
                    done = timer > 0.4f && nextRequested;
                    break;
            }

            if (done) natural = true;

            // SKIP THIS STEP (action steps only): moves on without the player doing the action
            if (!done && skipStepRequested && timer > 0.4f && allowSkipStep
                && step.endsWhen != StepEnd.PressContinue && step.endsWhen != StepEnd.Seconds)
                done = true;
            nextRequested = false;
            skipStepRequested = false;

            if (done) break;
            yield return null;
        }

        {
            if (step.endsWhen == StepEnd.DestroyTargets) yield return new WaitForSeconds(0.4f);

            // Step finished by the player's own action: show "complete" so they know
            if (natural && step.panel != null && step.endsWhen != StepEnd.Seconds && !isLast)
                yield return DoneCue(step);
        }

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

            // An object that sits inside a Canvas (for example under TUTORIAL UI) must not be used in place: the Canvas is rescaled
            // to the screen when the game starts, so everything under it jumps (the Brick "flew up"). Those are copied out into the
            // world in front of the player, like a prefab. Objects placed in the world itself are still switched on where they are.
            bool inWorld = go.scene.IsValid() && !placeExamplesInFront && go.GetComponentInParent<Canvas>(true) == null;
            if (inWorld)
            {
                go.SetActive(true);                       // already in the scene
                // Scripts such as Target Pivot Fix move the object the moment it wakes up (that is what made the Brick jump up).
                // Put it back exactly where it was placed in the editor.
                RestoreExamplePose(go);
                if (examplesDisplayOnly) MakeDisplayOnly(go, true);
            }
            else
            {
                Vector3 pos = player.position + forward * exampleDistance + right * ((index - (count - 1) * 0.5f) * exampleSpacing);
                bool grounded = false;
                if (Physics.Raycast(pos + Vector3.up * 15f, Vector3.down, out RaycastHit hit, 40f, ~0, QueryTriggerInteraction.Ignore))
                {
                    pos = hit.point;
                    grounded = true;
                }

                GameObject example = Instantiate(go, pos, Quaternion.Euler(0f, yaw, 0f) * go.transform.rotation);
                // A scene object can sit under a scaled parent: keep the size it really has in the world
                if (go.scene.IsValid()) example.transform.localScale = go.transform.lossyScale;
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

                else if (grounded)
                {
                    // Everything else rests ON the ground: lift it so its lowest point touches the floor (not half inside it, not in the air)
                    bool foundLow = false;
                    float lowestY = 0f;
                    Renderer[] rs = example.GetComponentsInChildren<Renderer>();
                    for (int k = 0; k < rs.Length; k++)
                    {
                        if (rs[k] is ParticleSystemRenderer || rs[k] is TrailRenderer || rs[k] is LineRenderer) continue;
                        float low = rs[k].bounds.min.y;
                        if (!foundLow || low < lowestY) { lowestY = low; foundLow = true; }
                    }
                    if (foundLow) example.transform.position += Vector3.up * (pos.y - lowestY);
                }

                if (examplesDisplayOnly) MakeDisplayOnly(example, false);
                spawnedExamples.Add(example);
            }
            index++;
        }
    }

    // Look-only: no colliders (rocks pass through), not tagged as a target, no falling.
    // 'restorable' = it is an object from the scene, so remember how it was and put it back afterwards.
    private void MakeDisplayOnly(GameObject example, bool restorable)
    {
        Collider[] cols = example.GetComponentsInChildren<Collider>(true);
        for (int k = 0; k < cols.Length; k++)
        {
            Collider c = cols[k];
            bool wasOn = c.enabled;
            c.enabled = false;
            if (restorable) exampleRestore.Add(() => { if (c != null) c.enabled = wasOn; });
            SetUntagged(c.gameObject, restorable);
        }
        SetUntagged(example, restorable);

        // A Brick has a Rigidbody; without its collider it would drop through the floor
        Rigidbody[] bodies = example.GetComponentsInChildren<Rigidbody>(true);
        for (int k = 0; k < bodies.Length; k++)
        {
            Rigidbody rb = bodies[k];
            bool wasKinematic = rb.isKinematic, hadGravity = rb.useGravity;
            rb.useGravity = false;
            rb.isKinematic = true;
            if (restorable) exampleRestore.Add(() => { if (rb != null) { rb.isKinematic = wasKinematic; rb.useGravity = hadGravity; } });
        }
    }

    private void SetUntagged(GameObject g, bool restorable)
    {
        if (g.CompareTag("Untagged")) return;
        string oldTag = g.tag;
        g.tag = "Untagged";
        if (restorable) exampleRestore.Add(() => { if (g != null) g.tag = oldTag; });
    }

    private void RestoreSceneExamples()
    {
        for (int i = exampleRestore.Count - 1; i >= 0; i--) exampleRestore[i]();
        exampleRestore.Clear();
    }

    private void HideExamples(TutorialStep step)
    {
        for (int i = 0; i < spawnedExamples.Count; i++)
            if (spawnedExamples[i] != null) Destroy(spawnedExamples[i]);
        spawnedExamples.Clear();
        RestoreSceneExamples();

        if (step.showDuringStep == null) return;
        for (int i = 0; i < step.showDuringStep.Length; i++)
        {
            GameObject go = step.showDuringStep[i];
            if (go != null && go.scene.IsValid()) go.SetActive(false);   // never touch prefab assets
        }
    }

    // ------------------------------------------------------------------ step feedback
    private void TickControls()
    {
        if (suspended) return;   // Enter and Tab do nothing while the pause menu is open
        if (Input.GetKeyDown(continueKey)) nextRequested = true;
        if (Input.GetKeyDown(skipKey)) skipStepRequested = true;
    }

    // Only the button that works for the current step is shown: NEXT on explaining steps, SKIP on action steps
    private void ShowStepButtons(TutorialStep step)
    {
        if (nextButtonGO == null || skipButtonGO == null) return;
        bool explain = step.endsWhen == StepEnd.PressContinue;
        bool canSkip = allowSkipStep && !explain && step.endsWhen != StepEnd.Seconds;
        nextButtonGO.SetActive(explain);
        skipButtonGO.SetActive(canSkip);
    }

    private IEnumerator DoneCue(TutorialStep step)
    {
        PlaySound(true);
        UpdatePips(currentStepIndex, true);

        // Banner pops up
        RectTransform banner = doneBanner != null ? (RectTransform)doneBanner.transform : null;
        bool custom = doneBannerObject != null;
        bannerInCue = true;
        if (doneBanner != null && showControls)
        {
            if (!custom) ApplyBannerLayout(banner);       // re-read each time, so edits in the Inspector apply right away
            doneBanner.SetActive(true);
            LiftBanner(doneBanner);
            banner.localScale = (custom ? bannerBaseScale : Vector3.one * doneBannerScale) * 0.6f;
        }

        // Panel background turns green for a moment
        Image bg = step.panel != null ? step.panel.GetComponentInChildren<Image>(true) : null;
        Color bgOriginal = bg != null ? bg.color : Color.white;

        float t = 0f;
        float total = Mathf.Max(0.1f, doneSeconds);
        while (t < total)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / total);
            if (banner != null)
            {
                float pop = k < 0.25f ? Mathf.Lerp(0.6f, 1.1f, k / 0.25f) : Mathf.Lerp(1.1f, 1f, (k - 0.25f) / 0.2f);
                banner.localScale = (custom ? bannerBaseScale : Vector3.one * doneBannerScale) * Mathf.Clamp(pop, 0.6f, 1.1f);
            }
            if (bg != null) bg.color = Color.Lerp(doneColor, bgOriginal, Mathf.SmoothStep(0f, 1f, k));
            yield return null;
        }

        if (bg != null) bg.color = bgOriginal;
        bannerInCue = false;
        if (doneBanner != null) doneBanner.SetActive(false);
    }

    private void ApplyBannerLayout(RectTransform banner)
    {
        banner.anchoredPosition = doneBannerOffset;
        banner.sizeDelta = doneBannerSize;
        banner.localRotation = Quaternion.Euler(0f, 0f, doneBannerRotation);
    }

    // Preview: keep the built-in banner visible and update it live while you edit the values
    private void LateUpdate()
    {
        if (suspended) { HideTutorialUIForPause(); return; }   // the tutorial may try to show something while paused
        if (!previewDoneBanner || bannerInCue || doneBanner == null || doneBannerObject != null || !showControls) return;
        RectTransform banner = (RectTransform)doneBanner.transform;
        ApplyBannerLayout(banner);
        banner.localScale = Vector3.one * doneBannerScale;
        if (!doneBanner.activeSelf) doneBanner.SetActive(true);
        LiftBanner(doneBanner);
    }

    private IEnumerator PopPanel(GameObject panel)
    {
        if (panel == null || popSeconds <= 0f) yield break;
        RectTransform rt = panel.transform as RectTransform;
        if (rt == null) yield break;
        CanvasGroup cg = panel.GetComponent<CanvasGroup>();
        if (cg == null) cg = panel.AddComponent<CanvasGroup>();

        Vector3 full = Vector3.one;
        float t = 0f;
        while (t < popSeconds && panel != null)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / popSeconds);
            float overshoot = 1f + 0.08f * Mathf.Sin(k * Mathf.PI);
            rt.localScale = full * Mathf.Lerp(0.85f, 1f, k) * overshoot;
            cg.alpha = k;
            yield return null;
        }
        if (panel != null) { rt.localScale = full; cg.alpha = 1f; }
    }

    // ---- sounds (built in, so nothing has to be dragged)
    private void PlaySound(bool done)
    {
        if (sfx == null)
        {
            sfx = gameObject.GetComponent<AudioSource>();
            if (sfx == null) sfx = gameObject.AddComponent<AudioSource>();
            sfx.playOnAwake = false;
            sfx.spatialBlend = 0f;
            sfx.ignoreListenerPause = true;
        }

        AudioClip clip = done ? doneSound : nextSound;
        if (clip == null)
        {
            if (done) { if (builtDone == null) builtDone = MakeDing(); clip = builtDone; }
            else { if (builtNext == null) builtNext = MakeWhoosh(); clip = builtNext; }
        }
        sfx.PlayOneShot(clip, soundVolume);
    }

    private static AudioClip MakeDing()
    {
        int rate = 44100;
        int n = (int)(rate * 0.55f);
        float[] data = new float[n];
        for (int i = 0; i < n; i++)
        {
            float time = (float)i / rate;
            float freq = time < 0.12f ? 659f : 988f;          // two quick rising notes
            float local = time < 0.12f ? time : time - 0.12f;
            float env = Mathf.Min(1f, local / 0.006f) * Mathf.Exp(-local * 8f);
            float v = Mathf.Sin(2f * Mathf.PI * freq * time) * 0.55f + Mathf.Sin(2f * Mathf.PI * freq * 2f * time) * 0.2f;
            data[i] = v * env * 0.6f;
        }
        AudioClip clip = AudioClip.Create("TutorialDing", n, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    private static AudioClip MakeWhoosh()
    {
        int rate = 44100;
        int n = (int)(rate * 0.28f);
        float[] data = new float[n];
        float low = 0f;
        System.Random rng = new System.Random(7);
        for (int i = 0; i < n; i++)
        {
            float k = (float)i / n;
            float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
            float coef = Mathf.Lerp(0.03f, 0.35f, k);          // the sound brightens as it sweeps
            low += (noise - low) * coef;
            float env = Mathf.Sin(k * Mathf.PI);
            data[i] = low * env * 0.9f;
        }
        AudioClip clip = AudioClip.Create("TutorialWhoosh", n, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    // ---- bottom bar: progress dots + NEXT / SKIP buttons, and the "complete" banner
    private void BuildControls()
    {
        if (!showControls) { HideControls(); return; }

        if (controlsRoot == null)
        {
            controlsRoot = new GameObject("TutorialControls", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            controlsRoot.transform.SetParent(transform, false);
            Canvas cv = controlsRoot.GetComponent<Canvas>();
            cv.renderMode = RenderMode.ScreenSpaceOverlay;
            cv.sortingOrder = 450;
            CanvasScaler cs = controlsRoot.GetComponent<CanvasScaler>();
            cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            cs.referenceResolution = new Vector2(1920f, 1080f);
            cs.matchWidthOrHeight = 0.5f;

            TMP_FontAsset font = FindFont();

            // Bar at the bottom center
            GameObject bar = new GameObject("Bar", typeof(RectTransform));
            bar.transform.SetParent(controlsRoot.transform, false);
            RectTransform barRt = (RectTransform)bar.transform;
            barRt.anchorMin = barRt.anchorMax = new Vector2(0.5f, 0f);
            barRt.pivot = new Vector2(0.5f, 0f);
            barRt.anchoredPosition = controlsOffset;
            barRt.sizeDelta = new Vector2(900f, 120f);

            // Progress dots (above the buttons)
            GameObject row = new GameObject("Dots", typeof(RectTransform));
            row.transform.SetParent(bar.transform, false);
            pipRow = (RectTransform)row.transform;
            pipRow.anchorMin = pipRow.anchorMax = new Vector2(0.5f, 0f);
            pipRow.pivot = new Vector2(0.5f, 0f);
            pipRow.anchoredPosition = new Vector2(0f, 70f);
            pipRow.sizeDelta = new Vector2(600f, 18f);

            // Buttons
            // Only one of the two is shown at a time (see ShowStepButtons), so both sit in the middle
            nextButtonGO = MakeButton(bar.transform, "NextButton", "NEXT  [ENTER]", new Vector2(0f, 0f), new Vector2(320f, 56f), font,
                () => { nextRequested = true; });
            skipButtonGO = MakeButton(bar.transform, "SkipButton", "SKIP THIS STEP  [TAB]", new Vector2(0f, 0f), new Vector2(380f, 56f), font,
                () => { skipStepRequested = true; });

            // "Step complete" banner (top center)
            doneBanner = new GameObject("DoneBanner", typeof(RectTransform), typeof(Image));
            doneBanner.transform.SetParent(controlsRoot.transform, false);
            RectTransform bn = (RectTransform)doneBanner.transform;
            bn.anchorMin = bn.anchorMax = new Vector2(0.5f, 1f);
            bn.pivot = new Vector2(0.5f, 1f);
            bn.anchoredPosition = doneBannerOffset;
            bn.sizeDelta = doneBannerSize;
            Image bi = doneBanner.GetComponent<Image>();
            bi.color = doneColor;
            bi.raycastTarget = false;
            TMP_Text bt = MakeText(doneBanner.transform, "Text", doneText, 46, font);
            bt.fontStyle = FontStyles.Bold;
            doneBanner.SetActive(false);
        }

        // Your own banner from the scene replaces the generated one
        if (doneBannerObject != null && doneBanner != doneBannerObject)
        {
            if (doneBanner != null) Destroy(doneBanner);
            doneBanner = doneBannerObject;
            bannerBaseScale = doneBanner.transform.localScale;
            doneBanner.SetActive(false);
        }

        // Rebuild the dots (one per visible step)
        for (int i = pipRow.childCount - 1; i >= 0; i--) Destroy(pipRow.GetChild(i).gameObject);
        pips.Clear();
        int visible = 0;
        for (int i = 0; i < steps.Length; i++) if (steps[i] != null && steps[i].panel != null) visible++;
        float size = 16f, gap = 10f;
        float width = visible * size + Mathf.Max(0, visible - 1) * gap;
        for (int i = 0; i < visible; i++)
        {
            GameObject p = new GameObject("Dot" + i, typeof(RectTransform), typeof(Image));
            p.transform.SetParent(pipRow, false);
            RectTransform pr = (RectTransform)p.transform;
            pr.anchorMin = pr.anchorMax = new Vector2(0.5f, 0.5f);
            pr.sizeDelta = new Vector2(size, size);
            pr.anchoredPosition = new Vector2(-width * 0.5f + size * 0.5f + i * (size + gap), 0f);
            Image img = p.GetComponent<Image>();
            img.raycastTarget = false;
            pips.Add(img);
        }

        if (doneBanner != null) doneBanner.SetActive(false);
        controlsRoot.SetActive(true);
        UpdatePips(0);
    }

    private void HideControls()
    {
        if (controlsRoot != null) controlsRoot.SetActive(false);
    }

    private TMP_FontAsset FindFont()
    {
        if (steps != null)
            for (int i = 0; i < steps.Length; i++)
            {
                if (steps[i] == null || steps[i].panel == null) continue;
                TMP_Text label = steps[i].panel.GetComponentInChildren<TMP_Text>(true);
                if (label != null && label.font != null) return label.font;
            }
        return TMP_Settings.defaultFontAsset;
    }

    private static TMP_Text MakeText(Transform parent, string objName, string text, float size, TMP_FontAsset font)
    {
        GameObject go = new GameObject(objName, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        RectTransform rt = (RectTransform)go.transform;
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
        TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
        if (font != null) tmp.font = font;
        tmp.text = text;
        tmp.fontSize = size;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = Color.white;
        tmp.raycastTarget = false;
        return tmp;
    }

    private static GameObject MakeButton(Transform parent, string objName, string label, Vector2 pos, Vector2 size, TMP_FontAsset font,
                                         UnityEngine.Events.UnityAction onClick)
    {
        GameObject go = new GameObject(objName, typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);
        RectTransform rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
        rt.pivot = new Vector2(0.5f, 0f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        Image img = go.GetComponent<Image>();
        img.color = new Color(0.12f, 0.08f, 0.05f, 0.85f);
        Button b = go.GetComponent<Button>();
        b.targetGraphic = img;
        b.onClick.AddListener(onClick);
        MakeText(go.transform, "Label", label, 28, font);
        return go;
    }

    // Dots: finished = green, current = yellow, coming = grey
    private void UpdatePips(int stepIndex, bool currentDone = false)
    {
        if (pips.Count == 0 || steps == null) return;

        int visibleIndex = -1;
        int count = 0;
        for (int i = 0; i < steps.Length; i++)
        {
            if (steps[i] == null || steps[i].panel == null) continue;
            if (i <= stepIndex) visibleIndex = count;
            count++;
        }

        for (int i = 0; i < pips.Count; i++)
        {
            Color col;
            if (i < visibleIndex || (i == visibleIndex && currentDone)) col = doneColor;
            else if (i == visibleIndex) col = new Color(1f, 0.85f, 0.2f, 1f);
            else col = new Color(1f, 1f, 1f, 0.35f);
            pips[i].color = col;
        }
    }

    // ------------------------------------------------------------------ spotlight
    // A dark layer with a hole around the HUD object, plus a pulsing frame. Built the first time it is needed.
    private GameObject spotRoot, dimRoot;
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
        canvas.sortingOrder = 500;   // above every other UI (only the yellow frame and ring live here)

        // The dark layer has its own canvas, so it can sit under the UI and not darken the panels
        dimRoot = new GameObject("TutorialSpotlightDim", typeof(RectTransform), typeof(Canvas));
        dimRoot.transform.SetParent(transform, false);
        Canvas dimCanvas = dimRoot.GetComponent<Canvas>();
        dimCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        dimCanvas.sortingOrder = spotlightDimOrder;

        dimBars = new RectTransform[4];
        frameBars = new RectTransform[4];
        ringBars = new RectTransform[4];
        frameImages = new Image[4];
        ringImages = new Image[4];
        for (int i = 0; i < 4; i++) { dimBars[i] = MakeBar("Dim" + i, Color.black, dimRoot.transform); }
        for (int i = 0; i < 4; i++) { frameBars[i] = MakeBar("Frame" + i, spotlightColor, spotRoot.transform); frameImages[i] = frameBars[i].GetComponent<Image>(); }
        for (int i = 0; i < 4; i++) { ringBars[i] = MakeBar("Ring" + i, spotlightColor, spotRoot.transform); ringImages[i] = ringBars[i].GetComponent<Image>(); }
        spotRoot.SetActive(false);
        dimRoot.SetActive(false);
    }

    private RectTransform MakeBar(string barName, Color color, Transform parent)
    {
        GameObject go = new GameObject(barName, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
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
        if (suspended) return;   // paused: the frame stays hidden and the dark layer stays where it is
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
        dimRoot.SetActive(true);
        dimRoot.GetComponent<Canvas>().sortingOrder = suspended ? spotlightDimOrderWhilePaused : spotlightDimOrder;   // live edits in the Inspector

        // Dark layer with a hole
        // Lighter while the player holds the pull
        float wantDim = (playerShoot != null && playerShoot.IsPulling) ? spotlightDimWhilePulling : spotlightDim;
        if (shownDim < 0f) shownDim = spotlightDim;
        shownDim = Mathf.MoveTowards(shownDim, wantDim, spotlightDimFadeSpeed * Time.unscaledDeltaTime);
        Color dim = new Color(0f, 0f, 0f, shownDim);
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
        shownDim = -1f;
        if (AmmoHUDManager.Instance != null) AmmoHUDManager.Instance.SetDemo(false);
        if (spotRoot != null && spotRoot.activeSelf) spotRoot.SetActive(false);
        if (dimRoot != null && dimRoot.activeSelf) dimRoot.SetActive(false);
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