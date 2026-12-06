using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;

// Ang Mode Select bago magsimula ang laro: Solo o 2P Pass-and-Play.
// I-attach sa Canvas (o object na LAGING ACTIVE), HINDI sa mismong ModeSelectPanel.
public class ModeSelectUI : MonoBehaviour
{
    public enum SelectedMode { None, Solo, TwoPlayer }

    // Tinitingnan ng PlayerThrow para hindi makabato habang bukas ang panel
    public static bool IsOpen { get; private set; }

    // Naka-unlock na agad ang 2P; iniwan lang ito para iwas compile error sa GameManager
    public static bool TwoPlayerUnlocked => true;
    public static void UnlockTwoPlayer() { }

    [Header("Mga Reference")]
    public GameManager gameManager;
    public TwoPlayerManager twoPlayer;
    public GameObject panel;                // Ang ModeSelectPanel

    [Header("Panel Drop Animation (Optional)")]
    [Tooltip("Optional: I-drag dito ang board na may PanelDropAnimator. Kusang hahanapin sa loob ng Panel kung blangko.")]
    public PanelDropAnimator panelAnimator;

    [Header("Mga Button")]
    public Button soloButton;
    public Button twoPlayerButton;
    public Button startButton;              // Ang START button sa ibaba

    [Header("Hover Sound Effect (Solo & Multiplayer Cards)")]
    [Tooltip("I-drag dito ang audio clip na tutunog kapag na-hover ang Solo o Multiplayer card.")]
    public AudioClip hoverSFX;
    [Range(0f, 1f)]
    public float hoverVolume = 1f;
    [Tooltip("Optional: Kusang gagawa ng 2D AudioSource kung iiwang blangko.")]
    public AudioSource sfxSource;

    [Header("Mode Cards Hover & Selected Highlight Effects")]
    public float hoverScale = 1.05f;
    public float selectedScale = 1.09f;
    public float unselectedScale = 0.98f;
    public float transitionSpeed = 12f;
    public Color selectedGlowColor = new Color(1f, 0.84f, 0.15f, 1f);
    public Color hoverTintColor = new Color(1f, 0.97f, 0.88f, 1f);

    [Header("START Button Hover & State")]
    public float startHoverScale = 1.12f;
    public float startDisabledTextAlpha = 0.35f;
    public Color startHoverTextColor = new Color(1f, 0.84f, 0.15f, 1f);

    private SelectedMode currentSelection = SelectedMode.None;
    private bool isHoveringSolo = false;
    private bool isHoveringTwoPlayer = false;
    private bool isHoveringStart = false;

    private Vector3 soloOrigScale = Vector3.one;
    private Vector3 twoPlayerOrigScale = Vector3.one;
    private Vector3 startOrigScale = Vector3.one;
    private float soloOrigAlpha = 1f;
    private float twoPlayerOrigAlpha = 1f;
    private float startOrigAlpha = 0f;

    private TextMeshProUGUI[] startTexts;
    private Color[] startTextOrigColors;
    private bool defaultsCached = false;
    private bool listenersBound = false;

    private Outline soloInnerGlow;
    private Outline soloOuterGlow;
    private Outline twoPlayerInnerGlow;
    private Outline twoPlayerOuterGlow;

    private bool isTransitioning = false;

    void Awake()
    {
        EnsureAudioSource();
        FindReferencesIfNeeded();
        CacheOriginalDefaults();
        PrepareButtonComponents();
        SetupButtonGlowOutlines();
        BindButtonEvents();
    }

    void Start()
    {
        EnsureAudioSource();
        FindReferencesIfNeeded();
        CacheOriginalDefaults();
        PrepareButtonComponents();
        SetupButtonGlowOutlines();
        BindButtonEvents();

        ResetSelectionState();
        Refresh();
    }

    void EnsureAudioSource()
    {
        if (sfxSource == null)
        {
            sfxSource = GetComponent<AudioSource>();
            if (sfxSource == null)
                sfxSource = gameObject.AddComponent<AudioSource>();
        }

        sfxSource.playOnAwake = false;
        sfxSource.loop = false;
        sfxSource.spatialBlend = 0f; // 2D sound para malinaw ang UI SFX
    }

    void PlayHoverSFX()
    {
        if (hoverSFX == null) return;

        EnsureAudioSource();
        if (sfxSource != null)
            sfxSource.PlayOneShot(hoverSFX, hoverVolume);
    }

    void BindButtonEvents()
    {
        if (listenersBound) return;
        listenersBound = true;

        if (soloButton != null)
        {
            soloButton.onClick.AddListener(OnSelectSolo);
            AddHoverEvents(soloButton.gameObject,
                () =>
                {
                    if (!isHoveringSolo && !isTransitioning)
                        PlayHoverSFX();
                    isHoveringSolo = true;
                },
                () => { isHoveringSolo = false; });
        }

        if (twoPlayerButton != null)
        {
            twoPlayerButton.onClick.AddListener(OnSelectTwoPlayer);
            AddHoverEvents(twoPlayerButton.gameObject,
                () =>
                {
                    if (!isHoveringTwoPlayer && !isTransitioning)
                        PlayHoverSFX();
                    isHoveringTwoPlayer = true;
                },
                () => { isHoveringTwoPlayer = false; });
        }

        if (startButton != null)
        {
            startButton.onClick.AddListener(OnStartPressed);
            AddHoverEvents(startButton.gameObject,
                () => { isHoveringStart = true; },
                () => { isHoveringStart = false; });
        }
    }

    void FindReferencesIfNeeded()
    {
        if (panelAnimator == null && panel != null)
        {
            panelAnimator = panel.GetComponentInChildren<PanelDropAnimator>(true);
        }

        if (startButton == null && panel != null)
        {
            foreach (Button btn in panel.GetComponentsInChildren<Button>(true))
            {
                if (btn != soloButton && btn != twoPlayerButton &&
                    btn.name.ToLower().Contains("start"))
                {
                    startButton = btn;
                    break;
                }
            }
        }
    }

    void PrepareButtonComponents()
    {
        ConfigureSingleButton(soloButton);
        ConfigureSingleButton(twoPlayerButton);
        ConfigureSingleButton(startButton);
    }

    void ConfigureSingleButton(Button btn)
    {
        if (btn == null) return;

        btn.transition = Selectable.Transition.None;

        Graphic mainGraphic = GetButtonGraphic(btn);
        if (mainGraphic != null)
            mainGraphic.raycastTarget = true;

        foreach (Graphic childGraphic in btn.GetComponentsInChildren<Graphic>(true))
        {
            if (childGraphic != mainGraphic)
                childGraphic.raycastTarget = false;
        }
    }

    Graphic GetButtonGraphic(Button btn)
    {
        if (btn == null) return null;
        return btn.targetGraphic != null ? btn.targetGraphic : btn.GetComponent<Graphic>();
    }

    void CacheOriginalDefaults()
    {
        if (defaultsCached) return;

        if (soloButton != null)
        {
            soloOrigScale = soloButton.transform.localScale;
            Graphic g = GetButtonGraphic(soloButton);
            if (g != null) soloOrigAlpha = g.color.a;
        }

        if (twoPlayerButton != null)
        {
            twoPlayerOrigScale = twoPlayerButton.transform.localScale;
            Graphic g = GetButtonGraphic(twoPlayerButton);
            if (g != null) twoPlayerOrigAlpha = g.color.a;
        }

        if (startButton != null)
        {
            startOrigScale = startButton.transform.localScale;
            Graphic g = GetButtonGraphic(startButton);
            if (g != null) startOrigAlpha = g.color.a;

            startTexts = startButton.GetComponentsInChildren<TextMeshProUGUI>(true);
            startTextOrigColors = new Color[startTexts.Length];
            for (int i = 0; i < startTexts.Length; i++)
            {
                startTextOrigColors[i] = startTexts[i].color;
            }
        }

        defaultsCached = true;
    }

    void SetupButtonGlowOutlines()
    {
        if (soloButton != null && soloInnerGlow == null && GetButtonGraphic(soloButton) != null && soloOrigAlpha > 0.01f)
        {
            soloInnerGlow = soloButton.gameObject.AddComponent<Outline>();
            soloInnerGlow.effectDistance = new Vector2(4f, -4f);
            soloInnerGlow.enabled = false;

            soloOuterGlow = soloButton.gameObject.AddComponent<Outline>();
            soloOuterGlow.effectDistance = new Vector2(8f, -8f);
            soloOuterGlow.enabled = false;
        }

        if (twoPlayerButton != null && twoPlayerInnerGlow == null && GetButtonGraphic(twoPlayerButton) != null && twoPlayerOrigAlpha > 0.01f)
        {
            twoPlayerInnerGlow = twoPlayerButton.gameObject.AddComponent<Outline>();
            twoPlayerInnerGlow.effectDistance = new Vector2(4f, -4f);
            twoPlayerInnerGlow.enabled = false;

            twoPlayerOuterGlow = twoPlayerButton.gameObject.AddComponent<Outline>();
            twoPlayerOuterGlow.effectDistance = new Vector2(8f, -8f);
            twoPlayerOuterGlow.enabled = false;
        }
    }

    void AddHoverEvents(GameObject target, System.Action onEnter, System.Action onExit)
    {
        if (target == null) return;

        EventTrigger trigger = target.GetComponent<EventTrigger>();
        if (trigger == null)
            trigger = target.AddComponent<EventTrigger>();

        EventTrigger.Entry enterEntry = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
        enterEntry.callback.AddListener((_) => onEnter?.Invoke());
        trigger.triggers.Add(enterEntry);

        EventTrigger.Entry exitEntry = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
        exitEntry.callback.AddListener((_) => onExit?.Invoke());
        trigger.triggers.Add(exitEntry);
    }

    void OnDestroy()
    {
        IsOpen = false;
        isTransitioning = false;
    }

    void Update()
    {
        if (!IsOpen) return;
        UpdateSelectionVisuals();
    }

    public void Show()
    {
        if (panel == null)
        {
            Debug.LogWarning("ModeSelectUI: Walang naka-assign na Panel sa Inspector.");
            return;
        }

        isTransitioning = false;
        EnsureAudioSource();
        FindReferencesIfNeeded();
        CacheOriginalDefaults();
        PrepareButtonComponents();
        SetupButtonGlowOutlines();
        BindButtonEvents();

        panel.SetActive(true);
        panel.transform.SetAsLastSibling();
        IsOpen = true;

        ResetSelectionState();
        ClearEventSystemSelection();
        Refresh();

        if (panelAnimator != null && panelAnimator.isActiveAndEnabled && panelAnimator.gameObject.activeInHierarchy)
        {
            panelAnimator.PlayDropIn();
        }
    }

    public void Hide()
    {
        if (panel == null) return;

        isTransitioning = false;
        panel.SetActive(false);
        IsOpen = false;
        ResetSelectionState();
        ClearEventSystemSelection();
    }

    void ResetSelectionState()
    {
        currentSelection = SelectedMode.None;
        isHoveringSolo = false;
        isHoveringTwoPlayer = false;
        isHoveringStart = false;

        if (soloButton != null) soloButton.transform.localScale = soloOrigScale;
        if (twoPlayerButton != null) twoPlayerButton.transform.localScale = twoPlayerOrigScale;
        if (startButton != null) startButton.transform.localScale = startOrigScale;

        UpdateStartButtonState();
    }

    void Refresh()
    {
        if (soloButton != null) soloButton.interactable = true;
        if (twoPlayerButton != null) twoPlayerButton.interactable = true;
        UpdateStartButtonState();
    }

    void UpdateStartButtonState()
    {
        bool hasSelection = currentSelection != SelectedMode.None;

        if (startButton != null)
        {
            startButton.interactable = hasSelection;

            // Panatilihin ang original alpha mula sa Inspector (0 kung transparent ang button box)
            Graphic btnGraphic = GetButtonGraphic(startButton);
            if (btnGraphic != null)
            {
                Color c = btnGraphic.color;
                c.a = startOrigAlpha;
                btnGraphic.color = c;
            }

            if (startTexts != null)
            {
                for (int i = 0; i < startTexts.Length; i++)
                {
                    if (startTexts[i] == null) continue;
                    Color baseCol = startTextOrigColors[i];
                    baseCol.a = hasSelection ? baseCol.a : startDisabledTextAlpha;
                    startTexts[i].color = baseCol;
                }
            }
        }
    }

    void UpdateSelectionVisuals()
    {
        float dt = Time.unscaledDeltaTime * transitionSpeed;
        float pulse = (Mathf.Sin(Time.unscaledTime * 5.5f) + 1f) * 0.5f;

        // 1. SOLO BUTTON VISUALS
        if (soloButton != null)
        {
            bool isSelected = currentSelection == SelectedMode.Solo;
            float targetMult = isSelected
                ? selectedScale
                : (isHoveringSolo ? hoverScale : (currentSelection == SelectedMode.None ? 1f : unselectedScale));

            soloButton.transform.localScale = Vector3.Lerp(
                soloButton.transform.localScale,
                soloOrigScale * targetMult,
                dt
            );

            Graphic g = GetButtonGraphic(soloButton);
            if (g != null)
            {
                Color targetCol = (isSelected || isHoveringSolo) ? hoverTintColor : Color.white;
                targetCol.a = soloOrigAlpha;
                g.color = Color.Lerp(g.color, targetCol, dt);
            }

            ApplyGlowState(soloInnerGlow, soloOuterGlow, isSelected, isHoveringSolo, pulse);
        }

        // 2. MULTIPLAYER BUTTON VISUALS
        if (twoPlayerButton != null)
        {
            bool isSelected = currentSelection == SelectedMode.TwoPlayer;
            float targetMult = isSelected
                ? selectedScale
                : (isHoveringTwoPlayer ? hoverScale : (currentSelection == SelectedMode.None ? 1f : unselectedScale));

            twoPlayerButton.transform.localScale = Vector3.Lerp(
                twoPlayerButton.transform.localScale,
                twoPlayerOrigScale * targetMult,
                dt
            );

            Graphic g = GetButtonGraphic(twoPlayerButton);
            if (g != null)
            {
                Color targetCol = (isSelected || isHoveringTwoPlayer) ? hoverTintColor : Color.white;
                targetCol.a = twoPlayerOrigAlpha;
                g.color = Color.Lerp(g.color, targetCol, dt);
            }

            ApplyGlowState(twoPlayerInnerGlow, twoPlayerOuterGlow, isSelected, isHoveringTwoPlayer, pulse);
        }

        // 3. START BUTTON VISUALS (Scale + Gold Text Hover Highlight habang 0 ang background alpha)
        if (startButton != null)
        {
            bool canStart = currentSelection != SelectedMode.None;
            bool activeHover = canStart && isHoveringStart;
            float targetMult = activeHover ? startHoverScale : 1f;

            startButton.transform.localScale = Vector3.Lerp(
                startButton.transform.localScale,
                startOrigScale * targetMult,
                dt
            );

            if (startTexts != null)
            {
                for (int i = 0; i < startTexts.Length; i++)
                {
                    if (startTexts[i] == null) continue;
                    Color baseCol = startTextOrigColors[i];
                    Color targetTextCol = activeHover ? startHoverTextColor : baseCol;
                    targetTextCol.a = canStart ? baseCol.a : startDisabledTextAlpha;
                    startTexts[i].color = Color.Lerp(startTexts[i].color, targetTextCol, dt);
                }
            }
        }
    }

    void ApplyGlowState(Outline inner, Outline outer, bool isSelected, bool isHovered, float pulse)
    {
        if (inner == null || outer == null) return;

        if (isSelected)
        {
            inner.enabled = true;
            outer.enabled = true;

            Color innerCol = selectedGlowColor;
            innerCol.a = Mathf.Lerp(0.85f, 1f, pulse);
            inner.effectColor = innerCol;

            Color outerCol = selectedGlowColor;
            outerCol.a = Mathf.Lerp(0.25f, 0.55f, pulse);
            outer.effectColor = outerCol;
        }
        else if (isHovered)
        {
            inner.enabled = true;
            outer.enabled = false;

            Color hoverCol = selectedGlowColor;
            hoverCol.a = 0.55f;
            inner.effectColor = hoverCol;
        }
        else
        {
            inner.enabled = false;
            outer.enabled = false;
        }
    }

    // Pumipili lang muna ng mode (hindi pa agad mag-i-start)
    void OnSelectSolo()
    {
        if (isTransitioning) return;

        currentSelection = SelectedMode.Solo;
        UpdateStartButtonState();
        ClearEventSystemSelection();
    }

    void OnSelectTwoPlayer()
    {
        if (isTransitioning) return;

        currentSelection = SelectedMode.TwoPlayer;
        UpdateStartButtonState();
        ClearEventSystemSelection();
    }

    // Dito pa lang magsisimula ang laro kapag pinindot ang START
    void OnStartPressed()
    {
        if (isTransitioning || currentSelection == SelectedMode.None) return;

        SelectedMode chosen = currentSelection;
        ClearEventSystemSelection();
        FindReferencesIfNeeded();

        if (panelAnimator != null && panelAnimator.isActiveAndEnabled && panelAnimator.gameObject.activeInHierarchy)
        {
            isTransitioning = true;
            panelAnimator.PlayRiseOut(() =>
            {
                if (chosen == SelectedMode.Solo)
                    StartSoloMode();
                else if (chosen == SelectedMode.TwoPlayer)
                    StartTwoPlayerMode();
            });
        }
        else
        {
            if (chosen == SelectedMode.Solo)
                StartSoloMode();
            else if (chosen == SelectedMode.TwoPlayer)
                StartTwoPlayerMode();
        }
    }

    void StartSoloMode()
    {
        Hide();

        if (twoPlayer != null && TwoPlayerManager.Active)
            twoPlayer.StopMatch();

        if (gameManager != null)
            gameManager.BeginSolo();
    }

    void StartTwoPlayerMode()
    {
        Hide();

        if (twoPlayer != null)
            twoPlayer.StartMatch();
    }

    void ClearEventSystemSelection()
    {
        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(null);
    }
}