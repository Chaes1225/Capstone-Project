using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

// Ang Mode Select bago magsimula ang laro: Solo o 2P Pass-and-Play.
// I-attach sa Canvas (o object na LAGING ACTIVE), HINDI sa mismong ModeSelectPanel.
public class ModeSelectUI : MonoBehaviour
{
    // Tinitingnan ng PlayerThrow para hindi makabato habang bukas ang panel
    public static bool IsOpen { get; private set; }

    // Naka-save kahit isara ang laro. Hiwalay ito sa quest progress.
    private const string KeyTwoPlayerUnlocked = "TwoPlayerUnlocked";

    public static bool TwoPlayerUnlocked
    {
        get { return PlayerPrefs.GetInt(KeyTwoPlayerUnlocked, 0) == 1; }
    }

    // Tinatawag ng GameManager kapag natapos ang Level 6 sa Solo
    public static void UnlockTwoPlayer()
    {
        PlayerPrefs.SetInt(KeyTwoPlayerUnlocked, 1);
        PlayerPrefs.Save();
    }

    [Header("Mga Reference")]
    public GameManager gameManager;
    public TwoPlayerManager twoPlayer;
    public GameObject panel;                // Ang ModeSelectPanel

    [Header("Panel Drop Animation")]
    [Tooltip("Optional: I-drag dito ang board na may PanelDropAnimator. Kusang hahanapin sa loob ng Panel kung blangko.")]
    public PanelDropAnimator panelAnimator;

    [Header("Mga Button")]
    public Button soloButton;
    public Button twoPlayerButton;
    public GameObject lockIcon;             // Kandado sa 2P button

    [Header("Secret Shortcut (para sa demo)")]
    [Tooltip("I-click ang kandado nang ilang beses nang mabilis para ma-unlock ang 2P.")]
    public Button secretButton;             // Karaniwan ay ang kandado mismo
    public int secretTaps = 5;
    public float secretWindow = 3f;
    [Tooltip("Dagdag na shortcut sa keyboard: Ctrl + Shift + U habang bukas ang panel.")]
    public bool enableKeyboardShortcut = true;

    private int tapCount = 0;
    private float firstTapTime = 0f;
    private bool isTransitioning = false;

    void Awake()
    {
        FindAnimatorIfNeeded();
    }

    void Start()
    {
        FindAnimatorIfNeeded();

        if (soloButton != null) soloButton.onClick.AddListener(OnSolo);
        if (twoPlayerButton != null) twoPlayerButton.onClick.AddListener(OnTwoPlayer);
        if (secretButton != null) secretButton.onClick.AddListener(OnSecretTap);

        Refresh();
    }

    void FindAnimatorIfNeeded()
    {
        if (panelAnimator == null && panel != null)
        {
            panelAnimator = panel.GetComponentInChildren<PanelDropAnimator>(true);
        }
    }

    void OnDestroy()
    {
        IsOpen = false;
        isTransitioning = false;
    }

    void Update()
    {
        if (!IsOpen || isTransitioning || !enableKeyboardShortcut) return;

        bool ctrl = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
        bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);

        if (ctrl && shift && Input.GetKeyDown(KeyCode.U))
        {
            UnlockTwoPlayer();
            Refresh();
        }
    }

    public void Show()
    {
        if (panel == null) return;

        isTransitioning = false;
        FindAnimatorIfNeeded();

        panel.SetActive(true);
        panel.transform.SetAsLastSibling();
        IsOpen = true;
        ClearSelection();
        Refresh();

        if (panelAnimator != null)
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
        ClearSelection();
    }

    void Refresh()
    {
        bool unlocked = TwoPlayerUnlocked;

        if (lockIcon != null) lockIcon.SetActive(!unlocked);
        if (twoPlayerButton != null) twoPlayerButton.interactable = unlocked;
    }

    void OnSolo()
    {
        if (isTransitioning) return;
        ClearSelection();
        FindAnimatorIfNeeded();

        if (panelAnimator != null)
        {
            isTransitioning = true;
            panelAnimator.PlayRiseOut(() =>
            {
                StartSoloMode();
            });
        }
        else
        {
            StartSoloMode();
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

    void OnTwoPlayer()
    {
        if (isTransitioning || !TwoPlayerUnlocked) return;
        ClearSelection();
        FindAnimatorIfNeeded();

        if (panelAnimator != null)
        {
            isTransitioning = true;
            panelAnimator.PlayRiseOut(() =>
            {
                StartTwoPlayerMode();
            });
        }
        else
        {
            StartTwoPlayerMode();
        }
    }

    void StartTwoPlayerMode()
    {
        Hide();

        if (twoPlayer != null)
            twoPlayer.StartMatch();
    }

    // I-click nang mabilis ang kandado para ma-unlock ang 2P (para sa demo)
    void OnSecretTap()
    {
        if (TwoPlayerUnlocked || isTransitioning) return;

        if (tapCount == 0 || Time.unscaledTime - firstTapTime > secretWindow)
        {
            tapCount = 0;
            firstTapTime = Time.unscaledTime;
        }

        tapCount++;

        if (tapCount >= secretTaps)
        {
            tapCount = 0;
            UnlockTwoPlayer();
            Refresh();
        }
    }

    void ClearSelection()
    {
        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(null);
    }
}