using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.Serialization;
using TMPro;

// 2 Player Pass-and-Play: Name Entry, Pamano, Round, Turn, Puntos, at Panalo.
// Ginagamit ang mga level ng Solo mode. Ang pamano ay may sariling level (GameManager.pamanoLevel).
public class TwoPlayerManager : MonoBehaviour
{
    // Aling header ng banner ang ipapakita
    public enum BannerHeader { Pamano, Level, Complete, Failed, Draw }

    public static TwoPlayerManager Instance { get; private set; }

    // TRUE habang nilalaro ang 2P (ginagamit ng GameManager para hindi sumalungat ang Solo)
    public static bool Active { get; private set; }

    [Header("Mga Reference")]
    public GameManager gameManager;
    public PlayerThrow player;
    public ModeSelectUI modeSelect;
    public Camera mainCamera;              // Ang Main Camera ng player
    public Camera focusCamera;             // Hiwalay na camera para sa sukat (naka-disable, walang AudioListener)
    public Collider courtArea;             // Trigger box na sumasakop sa court. Sa labas nito = OUT

    [Header("Player Name Entry (Bago mag-Pamano)")]
    public GameObject nameEntryPanel;
    public TMP_InputField player1NameInput;
    public TMP_InputField player2NameInput;
    public Button nameConfirmButton;
    [Tooltip("I-drag dito ang Text (TMP) warning note sa baba ng P1NameInput at P2NameInput.")]
    public TextMeshProUGUI nameWarningText;
    public Color nameWarningColor = new Color(1f, 0.28f, 0.28f, 1f);
    public int maxNameLength = 12;
    public bool forceUppercaseNames = true;

    [Header("Mga Setting")]
    public int roundsToWin = 6;            // Unang makatapos hanggang ganitong level ang panalo (6 = hanggang Level 6)
    public int tsinelasPerPlayer = 3;
    [Tooltip("Fallback lang ito. Ginagamit lang kapag blangko ang Pamano Level sa GameManager.")]
    public int pamanoLevelIndex = 0;       // Aling level ang gagamitin sa pamano (0 = Level 1)
    [Tooltip("Kapag naka-check, parehong dadaan sa tutorial sina Player 1 at Player 2 bago ang unang tira nila sa Pamano.")]
    public bool runTutorialBeforePamano = true;
    public float unitsToMeters = 1f;       // 1 unit sa Unity = ilang metro
    public float outOfCourtDistance = 99f; // Bilang kapag lumabas ang tsinelas sa court
    public float measureSeconds = 3.5f;    // Gaano katagal ipapakita ang sukat
    public string gameHubSceneName = "PLAZA HUB";

    [Header("Pamano Lata Glow Effect")]
    public bool enablePamanoCanGlow = true;
    public Color pamanoGlowColor = new Color(1f, 0.82f, 0.15f, 1f);

    [Header("Itatago habang 2P (hal. inventory, Quest button, Levels button)")]
    public GameObject[] hideIn2P;

    [Header("Itatago habang PAMANO (ibabalik pagdating ng Level 1)")]
    [Tooltip("I-drag dito ang PlayerHudText, RoundText, at TsinelasCountText para itago habang nagpa-Pamano.")]
    public GameObject[] hideInPamano;

    [Header("Habang may Panel: panel lang ang makikita (i-drag dito ang mga Panel)")]
    [Tooltip("I-drag dito ang NameEntryPanel, TurnBanner, PamanoResultPanel, WinPanel (pwede ring isama ang ModeSelectPanel at LevelSelectionPanel).")]
    public GameObject[] soloPanels;
    [Tooltip("Mga script na ihihinto habang may panel (hal. TutorialManager). I-drag ang mismong component, hindi ang object.")]
    public Behaviour[] pauseWhilePanelOpen;

    [Header("HUD ng 2P")]
    public GameObject hudRoot;                // Optional: parent ng mga HUD ng 2P
    public TextMeshProUGUI playerHudText;     // PLAYER 1 / PLAYER 2 (para sa Level 1+)
    [FormerlySerializedAs("pamanoPlayerIndicatorText")]
    [Tooltip("Hiwalay na Text (TMP) para sa pangalan ng tumitira habang nagpa-Pamano lang.")]
    public TextMeshProUGUI pamanoPlayerText;  // Pangalan ng player (habang Pamano lang)
    public TextMeshProUGUI roundText;         // LEVEL 1
    public TextMeshProUGUI tsinelasCountText; // 3/3 (o TSINELAS: 3/3)
    [Tooltip("Optional na text bago ang bilang (hal. 'TSINELAS: ' o 'ATTEMPTS: '). Iwang blangko kung '3/3' lang.")]
    public string tsinelasPrefix = "";
    [HideInInspector] public TextMeshProUGUI scoreText; // Tinanggal na sa HUD (kusang itatago)

    [Header("Turn Banner (PASS THE CONTROLS)")]
    public GameObject turnBanner;
    public TextMeshProUGUI turnHeaderText;    // HIWALAY NA MALAKING TITLE (hal. PAMANO)
    public TextMeshProUGUI turnBannerText;    // SUBTITLE (hal. KEN'S TURN)
    public Button turnContinueButton;         // Dapat may text na CONTINUE

    [Header("Pamano Mechanics & Pass Controls (sa loob ng TurnBanner)")]
    [Tooltip("Bagong Text (TMP) para sa gagawin sa Pamano. Kusang itatago kapag hindi Pamano.")]
    public TextMeshProUGUI pamanoRuleText;
    [Tooltip("Bagong Text (TMP) sa ibaba (taas ng CONTINUE button) para sa PASS THE CONTROLS.")]
    public TextMeshProUGUI passControlsText;
    [TextArea(2, 4)]
    public string pamanoInstruction = "THROW YOUR SLIPPER CLOSEST TO THE CAN!\nWHOEVER LANDS CLOSEST GOES FIRST.";
    public string passControlsMessage = "PASS THE CONTROLS";

    [Header("Header ng Banner: hiwalay na text para sa bawat sitwasyon (optional)")]
    [Tooltip("Kung blangko ang isa, ang Turn Header Text ang gagamitin para sa sitwasyong iyon.")]
    public TextMeshProUGUI pamanoHeaderText;     // PAMANO
    public TextMeshProUGUI levelHeaderText;      // LEVEL 1 (simula ng turn)
    public TextMeshProUGUI completeHeaderText;   // NATAPOS ANG LEVEL
    public TextMeshProUGUI failedHeaderText;     // HINDI NAUBOS / FAILED
    public TextMeshProUGUI drawHeaderText;       // DRAW!
    [Tooltip("I-uncheck kung gusto mong ikaw ang magta-type ng text sa bawat header. Ang script na lang ang magpapakita o magtatago.")]
    public bool writeHeaderText = true;

    [Header("Sukat ng Pamano & Line Glow")]
    [Tooltip("Parent UI Image/Panel na may background image para sa sukat.")]
    public GameObject measureBox;
    [Tooltip("I-uncheck para manatili sa eksaktong pwesto sa Editor/Canvas ang MeasureBox.")]
    public bool followMeasureWorldPosition = false;
    public Vector2 measureScreenOffset = new Vector2(0f, -60f);
    [Tooltip("Text (TMP) para sa pangalan ng player (ibang font).")]
    public TextMeshProUGUI measurePlayerText;
    [Tooltip("Text (TMP) para sa resulta ng sukat hal. '6.86 m' (ibang font).")]
    public TextMeshProUGUI measureDistanceText;
    [Tooltip("Optional fallback kung iisang text pa rin ang gamit.")]
    public TextMeshProUGUI measureLabel;
    public LineRenderer measureLine;       // Optional: kung blangko, gagawa ng kusa
    public bool enableMeasureLineGlow = true;
    public Color measureLineGlowColor = new Color(1f, 0.85f, 0.15f, 1f);
    public float measureLineGlowIntensity = 3.2f;
    public float measureLineWidth = 0.06f;
    public float cameraMoveSeconds = 0.8f; // Bilis ng paglapit ng camera sa tsinelas
    public float lineDrawSeconds = 0.9f;   // Bilis ng pagguhit ng linya (susunod ang camera)
    public float zoomOutSeconds = 0.6f;    // Bilis ng pag-zoom out bago lumabas ang distance UI

    [Header("Result Panel ng Pamano")]
    public GameObject pamanoResultPanel;
    public TextMeshProUGUI p1DistanceText;
    public TextMeshProUGUI p2DistanceText;
    public GameObject p1Highlight;         // Frame/kulay na lalabas sa pinakamalapit
    public GameObject p2Highlight;
    public float highlightPulseSpeed = 1.15f;   // Bilis ng tibok (beats per second)
    public float highlightPulseAmount = 0.10f;  // Lakas ng paglaki sa bawat tibok
    public TextMeshProUGUI gapText;
    public TextMeshProUGUI firstPlayerText; // PLAYER X GOES FIRST!
    public Button pamanoContinueButton;

    [Header("Panalo")]
    public GameObject winPanel;
    public TextMeshProUGUI winText;        // PLAYER X WINS!
    public TextMeshProUGUI finalScoreText;
    public Button rematchButton;
    public Button mainMenuButton;
    public Button gameHubButton;

    // ---------- Estado ----------
    private string[] playerNames = new string[] { "PLAYER 1", "PLAYER 2" };
    private int[] progress = new int[2];   // ilang level na ang natapos ng bawat player
    private string resultNote = "";        // mensahe tungkol sa nakaraang turn
    private BannerHeader resultType = BannerHeader.Level;   // uri ng mensahe ng nakaraang turn
    private int[] left = new int[2];
    private int round = 1;
    private int firstPlayer = 0;
    private int currentPlayer = 0;
    private bool[] pamanoTutorialDone = new bool[2];

    private bool nameConfirmPressed;
    private bool continuePressed;
    private bool throwSettled;
    private Vector3 settledPos;
    private bool isPamanoActive = false;

    private LataDetector singleCan;       // ang nag-iisang lata sa pamano
    private Rigidbody singleCanRb;
    private bool singleCanWasKinematic;
    private List<LataDetector> deactivatedCans = new List<LataDetector>();
    private int cansInRound;
    private int cansDown;
    private int canFell;

    // Camera rig defaults para siguradong babalik sa player pagka-Restart
    private Transform savedMainCamParent;
    private Vector3 savedMainCamLocalPos;
    private Quaternion savedMainCamLocalRot;
    private bool mainCamDefaultsSaved = false;

    // Pamano lata glow state
    private Transform glowingPamanoCan;
    private Light pamanoCanGlowLight;
    private List<Material> pamanoCanMaterials = new List<Material>();
    private List<Color> pamanoCanOriginalEmissions = new List<Color>();

    // Pamano measure line glow & player capsule hide state
    private LineRenderer measureGlowLine;
    private List<Renderer> hiddenPlayerRenderers = new List<Renderer>();

    // Pamano winner box heartbeat pulse state
    private Vector3 p1HighlightOrigScale = Vector3.one;
    private Vector3 p2HighlightOrigScale = Vector3.one;
    private Color p1HighlightOrigColor = Color.white;
    private Color p2HighlightOrigColor = Color.white;
    private bool highlightDefaultsCached = false;

    private bool[] hiddenWasActive;
    private bool[] pamanoHiddenWasActive;
    private bool[] panelPausedWasEnabled;
    private int panelDepth = 0;   // dami ng panel na nakabukas ngayon

    // Para sa auto-hide ng background UI kapag may active sa soloPanels
    private Dictionary<GameObject, bool> canvasSavedStates = new Dictionary<GameObject, bool>();
    private bool isCanvasHidden = false;

    void Awake()
    {
        Instance = this;
        Active = false;

        CacheMainCameraDefaults();
        CacheHighlightDefaults();

        if (nameConfirmButton != null) nameConfirmButton.onClick.AddListener(OnNameConfirmPressed);
        if (player1NameInput != null) player1NameInput.onValueChanged.AddListener(OnNameInputChanged);
        if (player2NameInput != null) player2NameInput.onValueChanged.AddListener(OnNameInputChanged);
        if (turnContinueButton != null) turnContinueButton.onClick.AddListener(OnContinuePressed);
        if (pamanoContinueButton != null) pamanoContinueButton.onClick.AddListener(OnContinuePressed);
        if (rematchButton != null) rematchButton.onClick.AddListener(StartMatch);
        if (mainMenuButton != null) mainMenuButton.onClick.AddListener(OnMainMenu);
        if (gameHubButton != null) gameHubButton.onClick.AddListener(OnGameHub);

        HidePanels();
        if (scoreText != null) scoreText.gameObject.SetActive(false);
        if (hudRoot != null) hudRoot.SetActive(false);
        if (pamanoPlayerText != null) pamanoPlayerText.gameObject.SetActive(false);
    }

    void OnDestroy()
    {
        SetPlayerCapsuleHidden(false);
        SetPamanoCanGlow(null, false);
        Active = false;
        if (Instance == this) Instance = null;
    }

    public string GetPlayerName(int index)
    {
        if (playerNames == null || index < 0 || index >= playerNames.Length || string.IsNullOrWhiteSpace(playerNames[index]))
            return "PLAYER " + (index + 1);
        return playerNames[index];
    }

    void CacheMainCameraDefaults()
    {
        if (mainCamera == null)
            mainCamera = Camera.main;

        if (mainCamera != null && !mainCamDefaultsSaved)
        {
            savedMainCamParent = mainCamera.transform.parent;
            savedMainCamLocalPos = mainCamera.transform.localPosition;
            savedMainCamLocalRot = mainCamera.transform.localRotation;
            mainCamDefaultsSaved = true;
        }
    }

    void ResetCamerasAndPlayerAim(bool unlockPlayerControls)
    {
        CacheMainCameraDefaults();

        if (focusCamera != null)
            focusCamera.enabled = false;

        if (mainCamera != null)
        {
            mainCamera.enabled = true;
            if (mainCamDefaultsSaved)
            {
                mainCamera.transform.SetParent(savedMainCamParent, false);
                mainCamera.transform.localPosition = savedMainCamLocalPos;
                mainCamera.transform.localRotation = savedMainCamLocalRot;
            }
        }

        if (player != null)
        {
            player.isTutorialPractice = false;
            player.ReturnTsinelasToHand();
            player.ForceResetAim();
            player.ResetAimRotation();
            player.ResetPlayerForNewLevel();
            player.ApplyTsinelasStats();
            EnableAllPlayerThrowControls(unlockPlayerControls);
        }
    }

    void CacheHighlightDefaults()
    {
        if (highlightDefaultsCached) return;

        if (p1Highlight != null)
        {
            p1HighlightOrigScale = p1Highlight.transform.localScale;
            Graphic g1 = p1Highlight.GetComponent<Graphic>();
            if (g1 != null) p1HighlightOrigColor = g1.color;
        }

        if (p2Highlight != null)
        {
            p2HighlightOrigScale = p2Highlight.transform.localScale;
            Graphic g2 = p2Highlight.GetComponent<Graphic>();
            if (g2 != null) p2HighlightOrigColor = g2.color;
        }

        highlightDefaultsCached = true;
    }

    void ResetHighlightBoxes()
    {
        if (!highlightDefaultsCached) return;

        if (p1Highlight != null)
        {
            p1Highlight.transform.localScale = p1HighlightOrigScale;
            Graphic g1 = p1Highlight.GetComponent<Graphic>();
            if (g1 != null) g1.color = p1HighlightOrigColor;
        }

        if (p2Highlight != null)
        {
            p2Highlight.transform.localScale = p2HighlightOrigScale;
            Graphic g2 = p2Highlight.GetComponent<Graphic>();
            if (g2 != null) g2.color = p2HighlightOrigColor;
        }
    }

    // Kusang itatago ang lahat ng background UI kapag may nakabukas na panel sa soloPanels
    void LateUpdate()
    {
        UpdatePamanoCanGlowEffect();
        UpdateMeasureLineGlowEffect();
        UpdatePamanoHighlightPulse();

        GameObject activePanel = GetActiveSoloPanel();

        if (activePanel != null)
        {
            if (!isCanvasHidden)
            {
                canvasSavedStates.Clear();
                Canvas rootCanvas = activePanel.GetComponentInParent<Canvas>();
                if (rootCanvas != null)
                {
                    CollectAndHideSiblings(rootCanvas.rootCanvas.transform, activePanel.transform);
                }
                isCanvasHidden = true;
            }
            else
            {
                foreach (var item in canvasSavedStates)
                {
                    if (item.Key != null && item.Key.activeSelf && !IsProtectedPanel(item.Key.transform, activePanel.transform))
                        item.Key.SetActive(false);
                }
            }
        }
        else if (isCanvasHidden)
        {
            RestoreCanvasIfNoActivePanel();
        }
    }

    void RestoreCanvasIfNoActivePanel()
    {
        if (GetActiveSoloPanel() != null) return;

        if (isCanvasHidden)
        {
            foreach (var item in canvasSavedStates)
            {
                if (item.Key != null)
                    item.Key.SetActive(item.Value);
            }
            canvasSavedStates.Clear();
            isCanvasHidden = false;

            // Siguraduhing hindi mabubuksan ulit ang Solo-only UI kapag nasa 2P mode
            Enforce2PVisibility();
        }
    }

    void UpdatePamanoHighlightPulse()
    {
        if (pamanoResultPanel == null || !pamanoResultPanel.activeInHierarchy) return;

        GameObject winnerBox = firstPlayer == 0 ? p1Highlight : p2Highlight;
        if (winnerBox == null || !winnerBox.activeInHierarchy) return;

        Vector3 baseScale = firstPlayer == 0 ? p1HighlightOrigScale : p2HighlightOrigScale;
        Color baseColor = firstPlayer == 0 ? p1HighlightOrigColor : p2HighlightOrigColor;

        // Lub-dub heartbeat rhythm (parang tumitibok)
        float cycle = (Time.unscaledTime * Mathf.Max(0.1f, highlightPulseSpeed)) % 1f;
        float beat1 = Mathf.Exp(-Mathf.Pow((cycle - 0.15f) / 0.07f, 2f));
        float beat2 = 0.65f * Mathf.Exp(-Mathf.Pow((cycle - 0.34f) / 0.08f, 2f));
        float pulse = Mathf.Clamp01(beat1 + beat2);

        winnerBox.transform.localScale = baseScale * (1f + pulse * highlightPulseAmount);

        Graphic g = winnerBox.GetComponent<Graphic>();
        if (g != null)
        {
            Color flashColor = Color.Lerp(baseColor, Color.white, pulse * 0.25f);
            flashColor.a = baseColor.a;
            g.color = flashColor;
        }
    }

    void Enforce2PVisibility()
    {
        if (!Active) return;

        if (hideIn2P != null)
        {
            for (int i = 0; i < hideIn2P.Length; i++)
            {
                if (hideIn2P[i] != null) hideIn2P[i].SetActive(false);
            }
        }

        if (scoreText != null) scoreText.gameObject.SetActive(false);
        if (hudRoot != null) hudRoot.SetActive(true);

        if (isPamanoActive)
        {
            if (hideInPamano != null)
            {
                for (int i = 0; i < hideInPamano.Length; i++)
                {
                    if (hideInPamano[i] == null) continue;
                    // Huwag itago kung sakaling naisama ang pamanoPlayerText sa hideInPamano
                    if (pamanoPlayerText != null &&
                        (hideInPamano[i] == pamanoPlayerText.gameObject || pamanoPlayerText.transform.IsChildOf(hideInPamano[i].transform)))
                        continue;

                    hideInPamano[i].SetActive(false);
                }
            }

            if (pamanoPlayerText != null)
                pamanoPlayerText.gameObject.SetActive(true);
            else if (playerHudText != null)
                playerHudText.gameObject.SetActive(true);
        }
        else
        {
            if (pamanoPlayerText != null)
                pamanoPlayerText.gameObject.SetActive(false);
        }
    }

    GameObject GetActiveSoloPanel()
    {
        if (nameEntryPanel != null && nameEntryPanel.activeInHierarchy)
            return nameEntryPanel;

        if (soloPanels == null) return null;
        for (int i = 0; i < soloPanels.Length; i++)
        {
            if (soloPanels[i] != null && soloPanels[i].activeInHierarchy)
                return soloPanels[i];
        }
        return null;
    }

    bool IsProtectedPanel(Transform t, Transform activeTarget)
    {
        if (t == activeTarget || activeTarget.IsChildOf(t)) return true;

        if (nameEntryPanel != null && (t == nameEntryPanel.transform || nameEntryPanel.transform.IsChildOf(t)))
            return true;

        if (soloPanels != null)
        {
            for (int i = 0; i < soloPanels.Length; i++)
            {
                if (soloPanels[i] != null && (t == soloPanels[i].transform || soloPanels[i].transform.IsChildOf(t)))
                    return true;
            }
        }
        return false;
    }

    void CollectAndHideSiblings(Transform parent, Transform targetPanel)
    {
        for (int i = 0; i < parent.childCount; i++)
        {
            Transform child = parent.GetChild(i);

            if (child.GetComponent<EventSystem>() != null) continue;
            if (child == targetPanel) continue;

            if (targetPanel.IsChildOf(child))
            {
                CollectAndHideSiblings(child, targetPanel);
            }
            else if (!IsProtectedPanel(child, targetPanel))
            {
                GameObject go = child.gameObject;
                if (!canvasSavedStates.ContainsKey(go))
                    canvasSavedStates[go] = go.activeSelf;

                go.SetActive(false);
            }
        }
    }

    void EnableAllPlayerThrowControls(bool unlocked)
    {
        if (player == null) return;

        player.enabled = true;
        player.allowA = true;
        player.allowD = true;
        player.allowW = true;
        player.allowS = true;
        player.allowCharge = true;
        player.allowThrow = true;
        player.inputLocked = !unlocked;
    }

    // I-reset ang InteractiveTutorial para sa kasalukuyang player (P1 o P2) bago tumira ng Pamano
    void RestartInteractiveTutorialForPlayer()
    {
        RestoreCanvasIfNoActivePanel();

        InteractiveTutorial[] tutorials = FindObjectsOfType<InteractiveTutorial>(true);
        for (int i = 0; i < tutorials.Length; i++)
        {
            InteractiveTutorial inter = tutorials[i];
            if (inter == null) continue;

            if (inter.tutorialPanel != null)
            {
                canvasSavedStates.Remove(inter.tutorialPanel);
                Transform parent = inter.tutorialPanel.transform.parent;
                while (parent != null && parent.GetComponent<Canvas>() == null)
                {
                    canvasSavedStates.Remove(parent.gameObject);
                    if (!parent.gameObject.activeSelf)
                        parent.gameObject.SetActive(true);
                    parent = parent.parent;
                }
            }

            inter.StopAllCoroutines();
            inter.HideAllStepObjects();
            inter.enabled = true;
            inter.RestartTutorialFor2P();
        }
    }

    void StopInteractiveTutorials()
    {
        if (player != null)
            player.isTutorialPractice = false;

        InteractiveTutorial[] tutorials = FindObjectsOfType<InteractiveTutorial>(true);
        for (int i = 0; i < tutorials.Length; i++)
        {
            InteractiveTutorial inter = tutorials[i];
            if (inter == null) continue;

            inter.StopAllCoroutines();
            inter.HideAllStepObjects();
        }
    }

    // =====================================================
    //  SIMULA AT TAPOS NG MATCH
    // =====================================================

    public void StartMatch()
    {
        StopAllCoroutines();
        throwSettled = false;
        continuePressed = false;
        nameConfirmPressed = false;
        pamanoTutorialDone = new bool[2];

        SetPlayerCapsuleHidden(false);
        ResetPanelMode();
        SetPamanoHidden(false);
        StopInteractiveTutorials();
        Active = true;

        progress = new int[2];
        resultNote = "";
        resultType = BannerHeader.Level;
        left = new int[] { tsinelasPerPlayer, tsinelasPerPlayer };
        round = 1;
        firstPlayer = 0;
        currentPlayer = 0;

        // Itago ang mga UI na pang-Solo (kunin ang totoong state kahit may nakabukas na panel)
        if (hiddenWasActive == null || hiddenWasActive.Length != hideIn2P.Length)
            hiddenWasActive = new bool[hideIn2P.Length];
        for (int i = 0; i < hideIn2P.Length; i++)
        {
            if (hideIn2P[i] == null) continue;
            bool realState = (isCanvasHidden && canvasSavedStates.ContainsKey(hideIn2P[i]))
                ? canvasSavedStates[hideIn2P[i]]
                : hideIn2P[i].activeSelf;
            hiddenWasActive[i] = realState;
            hideIn2P[i].SetActive(false);
        }
        if (scoreText != null) scoreText.gameObject.SetActive(false);
        if (hudRoot != null) hudRoot.SetActive(true);

        if (player != null)
            player.twoPlayerMode = true;

        ResetCamerasAndPlayerAim(false);
        HidePanels();
        UpdateHud();
        StartCoroutine(MatchRoutine());
    }

    // Tinatawag kapag aalis sa 2P (Main Menu o pagbalik sa Solo)
    public void StopMatch()
    {
        StopAllCoroutines();
        throwSettled = false;
        continuePressed = false;
        nameConfirmPressed = false;
        pamanoTutorialDone = new bool[2];
        playerNames = new string[] { "PLAYER 1", "PLAYER 2" };

        SetPlayerCapsuleHidden(false);
        ResetPanelMode();
        SetPamanoHidden(false);
        StopInteractiveTutorials();
        Active = false;

        HidePanels();

        for (int i = 0; i < hideIn2P.Length; i++)
        {
            if (hideIn2P[i] != null && hiddenWasActive != null && i < hiddenWasActive.Length)
            {
                if (isCanvasHidden && canvasSavedStates.ContainsKey(hideIn2P[i]))
                    canvasSavedStates[hideIn2P[i]] = hiddenWasActive[i];
                else
                    hideIn2P[i].SetActive(hiddenWasActive[i]);
            }
        }
        if (hudRoot != null)
        {
            if (isCanvasHidden && canvasSavedStates.ContainsKey(hudRoot))
                canvasSavedStates[hudRoot] = false;
            else
                hudRoot.SetActive(false);
        }

        if (pamanoPlayerText != null)
        {
            if (isCanvasHidden && canvasSavedStates.ContainsKey(pamanoPlayerText.gameObject))
                canvasSavedStates[pamanoPlayerText.gameObject] = false;
            else
                pamanoPlayerText.gameObject.SetActive(false);
        }

        if (player != null)
        {
            player.twoPlayerMode = false;
            player.isTutorialPractice = false;
        }

        ResetCamerasAndPlayerAim(true);

        // Ibalik lang ang mga lata na binago natin sa pamano at tanggalin ang glow
        RestoreCans();

        // Itago ang pamano level pag-alis sa 2P
        if (gameManager != null && gameManager.pamanoLevel != null)
            gameManager.pamanoLevel.SetActive(false);
    }

    // =====================================================
    //  PANGKALAHATANG DALOY
    // =====================================================

    IEnumerator MatchRoutine()
    {
        // 1. Maglagay muna ng pangalan ang dalawang player bago mag-Pamano
        yield return ShowNameEntryRoutine();

        // 2. Pamano (sino pinakamalapit sa lata ang mauuna)
        yield return PamanoRoutine();

        // 3. PAUNAHAN: bawat player ay may sariling level. Unang makatapos hanggang sa huling level ang panalo.
        int goal = Mathf.Clamp(roundsToWin, 1, gameManager.ActiveLevels.Length);
        currentPlayer = firstPlayer;
        UpdateHud();
        int winner = -1;

        while (winner < 0)
        {
            yield return TurnRoutine(currentPlayer);

            if (progress[currentPlayer] >= goal) winner = currentPlayer;
            else currentPlayer = 1 - currentPlayer;   // salitan
        }

        ShowWin(winner);
    }

    // =====================================================
    //  PLAYER NAME ENTRY + VALIDATION NOTE
    // =====================================================

    string GetNameValidationError(out bool p1Empty, out bool p2Empty)
    {
        string p1Raw = player1NameInput != null ? player1NameInput.text.Trim() : "";
        string p2Raw = player2NameInput != null ? player2NameInput.text.Trim() : "";

        p1Empty = string.IsNullOrEmpty(p1Raw);
        p2Empty = string.IsNullOrEmpty(p2Raw);

        if (p1Empty && p2Empty)
            return "Player 1 and Player 2 names are empty! Enter both names to start Pamano.";
        if (p1Empty)
            return "Player 1 name is empty! Enter Player 1's name to start Pamano.";
        if (p2Empty)
            return "Player 2 name is empty! Enter Player 2's name to start Pamano.";

        return "";
    }

    void OnNameInputChanged(string _)
    {
        if (nameWarningText == null || !nameWarningText.gameObject.activeSelf) return;

        string errorMsg = GetNameValidationError(out bool p1Empty, out bool p2Empty);
        if (string.IsNullOrEmpty(errorMsg))
        {
            nameWarningText.text = "";
            nameWarningText.gameObject.SetActive(false);
        }
        else
        {
            nameWarningText.text = errorMsg;
        }
    }

    IEnumerator ShowNameEntryRoutine()
    {
        if (nameEntryPanel == null)
        {
            playerNames[0] = "PLAYER 1";
            playerNames[1] = "PLAYER 2";
            yield break;
        }

        EnableAllPlayerThrowControls(false);

        if (player1NameInput != null)
        {
            player1NameInput.characterLimit = Mathf.Max(1, maxNameLength);
            player1NameInput.text = (playerNames[0] == "PLAYER 1") ? "" : playerNames[0];
        }

        if (player2NameInput != null)
        {
            player2NameInput.characterLimit = Mathf.Max(1, maxNameLength);
            player2NameInput.text = (playerNames[1] == "PLAYER 2") ? "" : playerNames[1];
        }

        if (nameWarningText != null)
        {
            nameWarningText.text = "";
            nameWarningText.gameObject.SetActive(false);
        }

        nameEntryPanel.SetActive(true);
        nameEntryPanel.transform.SetAsLastSibling();
        EnterPanelMode();

        if (player1NameInput != null)
        {
            player1NameInput.Select();
            player1NameInput.ActivateInputField();
        }

        nameConfirmPressed = false;
        yield return new WaitUntil(() => nameConfirmPressed);

        string p1Raw = player1NameInput != null ? player1NameInput.text.Trim() : "";
        string p2Raw = player2NameInput != null ? player2NameInput.text.Trim() : "";

        if (forceUppercaseNames)
        {
            p1Raw = p1Raw.ToUpper();
            p2Raw = p2Raw.ToUpper();
        }

        playerNames[0] = p1Raw;
        playerNames[1] = p2Raw;

        if (nameWarningText != null)
            nameWarningText.gameObject.SetActive(false);

        nameEntryPanel.SetActive(false);
        ExitPanelMode();
        RestoreCanvasIfNoActivePanel();
        UpdateHud();
    }

    // =====================================================
    //  PAMANO
    // =====================================================

    IEnumerator PamanoRoutine()
    {
        // Itago ang normal HUD (Hide In Pamano) at ipakita ang hiwalay na Pamano Player Text
        SetPamanoHidden(true);

        while (true)
        {
            PrepareSingleCan(pamanoLevelIndex);

            float[] dist = new float[2];
            bool[] isOut = new bool[2];

            for (int p = 0; p < 2; p++)
            {
                // I-update ang Pamano Player Text para alam kung sino ang tumitira
                currentPlayer = p;
                UpdateHud();

                if (player != null)
                {
                    player.isTutorialPractice = false;
                    player.ForceResetAim();
                    player.ResetAimRotation();
                }

                // Walang dash: "<NAME>'S TURN" sa gitna, mechanics sa ilalim, at "PASS THE CONTROLS" sa baba
                yield return ShowTurnBanner(BannerHeader.Pamano, "PAMANO", GetPlayerName(p) + "'S TURN", true);

                bool shouldRunTutorial = runTutorialBeforePamano && !pamanoTutorialDone[p];
                if (shouldRunTutorial)
                    pamanoTutorialDone[p] = true;

                yield return WaitForThrow(shouldRunTutorial);

                // ISANG numero lang ang gagamitin sa lahat (linya, label, result panel)
                dist[p] = MeasureDistance(settledPos, out isOut[p]);

                yield return ShowMeasurement(p, dist[p], isOut[p], settledPos);
                if (player != null) player.ReturnTsinelasToHand();
            }

            // Tabla: ulitin ang pamano
            if (Mathf.Abs(dist[0] - dist[1]) < 0.005f)
            {
                yield return ShowMessage(BannerHeader.Draw, "DRAW!", "REPEAT PAMANO");
                continue;
            }

            firstPlayer = dist[0] < dist[1] ? 0 : 1;
            yield return ShowPamanoResult(dist, isOut);
            break;
        }

        StopInteractiveTutorials();

        // Itago ang Pamano Player Text at ibalik ang normal HUD bago magsimula ang Level 1
        SetPamanoHidden(false);
    }

    void SetPamanoHidden(bool hide)
    {
        isPamanoActive = hide;

        if (hide)
        {
            if (hideInPamano != null)
            {
                pamanoHiddenWasActive = new bool[hideInPamano.Length];
                for (int i = 0; i < hideInPamano.Length; i++)
                {
                    if (hideInPamano[i] == null) continue;
                    bool realState = (isCanvasHidden && canvasSavedStates.ContainsKey(hideInPamano[i]))
                        ? canvasSavedStates[hideInPamano[i]]
                        : hideInPamano[i].activeSelf;
                    pamanoHiddenWasActive[i] = realState;

                    // Huwag itago kung sakaling naisama ang pamanoPlayerText sa hideInPamano
                    if (pamanoPlayerText != null &&
                        (hideInPamano[i] == pamanoPlayerText.gameObject || pamanoPlayerText.transform.IsChildOf(hideInPamano[i].transform)))
                    {
                        if (isCanvasHidden && canvasSavedStates.ContainsKey(hideInPamano[i]))
                            canvasSavedStates[hideInPamano[i]] = true;
                        else
                            hideInPamano[i].SetActive(true);
                        continue;
                    }

                    hideInPamano[i].SetActive(false);
                }
            }

            if (pamanoPlayerText != null)
            {
                if (isCanvasHidden && canvasSavedStates.ContainsKey(pamanoPlayerText.gameObject))
                    canvasSavedStates[pamanoPlayerText.gameObject] = true;
                else
                    pamanoPlayerText.gameObject.SetActive(true);
            }
            else if (playerHudText != null)
            {
                // Fallback lang kung hindi pa naka-assign ang Pamano Player Text
                if (isCanvasHidden && canvasSavedStates.ContainsKey(playerHudText.gameObject))
                    canvasSavedStates[playerHudText.gameObject] = true;
                else
                    playerHudText.gameObject.SetActive(true);
            }
        }
        else
        {
            if (hideInPamano != null && pamanoHiddenWasActive != null)
            {
                for (int i = 0; i < hideInPamano.Length && i < pamanoHiddenWasActive.Length; i++)
                {
                    if (hideInPamano[i] != null)
                    {
                        if (isCanvasHidden && canvasSavedStates.ContainsKey(hideInPamano[i]))
                            canvasSavedStates[hideInPamano[i]] = pamanoHiddenWasActive[i];
                        else
                            hideInPamano[i].SetActive(pamanoHiddenWasActive[i]);
                    }
                }
            }
            pamanoHiddenWasActive = null;

            if (pamanoPlayerText != null)
            {
                if (isCanvasHidden && canvasSavedStates.ContainsKey(pamanoPlayerText.gameObject))
                    canvasSavedStates[pamanoPlayerText.gameObject] = false;
                else
                    pamanoPlayerText.gameObject.SetActive(false);
            }
        }
    }

    // Isang lata lang ang nakatayo at hindi ito gagalaw o magbibigay ng puntos.
    // Kung may nakalagay na Pamano Level sa GameManager, iyon ang gagamitin.
    // Kung wala, hihiram ng level gamit ang levelIdx.
    void PrepareSingleCan(int levelIdx)
    {
        RestoreCans();

        GameObject root;
        if (gameManager.pamanoLevel != null)
        {
            root = gameManager.LoadPamanoLevel();
        }
        else
        {
            levelIdx = Mathf.Clamp(levelIdx, 0, gameManager.ActiveLevels.Length - 1);
            gameManager.currentLevelIndex = levelIdx;
            gameManager.LoadLevel(levelIdx);
            root = gameManager.ActiveLevels[levelIdx];
        }

        LataDetector[] cans = root.GetComponentsInChildren<LataDetector>();
        singleCan = null;

        for (int i = 0; i < cans.Length; i++)
        {
            if (i == 0)
            {
                singleCan = cans[i];
                cans[i].enabled = false;   // walang puntos kahit tamaan

                Rigidbody rb = cans[i].GetComponent<Rigidbody>();
                if (rb == null) rb = cans[i].GetComponentInParent<Rigidbody>();
                singleCanRb = rb;
                singleCanWasKinematic = rb != null && rb.isKinematic;
                if (rb != null) rb.isKinematic = true;   // hindi gagalaw
            }
            else
            {
                deactivatedCans.Add(cans[i]);   // ibabalik lang natin ang mga ito mamaya
                cans[i].gameObject.SetActive(false);
            }
        }

        if (singleCan != null)
        {
            if (enablePamanoCanGlow)
                SetPamanoCanGlow(singleCan.transform, true);
        }
        else
        {
            Debug.LogWarning("TwoPlayerManager: walang LataDetector na nahanap sa level para sa pamano.");
        }
    }

    // =====================================================
    //  GLOW EFFECT NG LATA SA PAMANO (PARANG SOLO TUTORIAL)
    // =====================================================

    void SetPamanoCanGlow(Transform lata, bool enable)
    {
        if (!enable || lata == null)
        {
            for (int i = 0; i < pamanoCanMaterials.Count; i++)
            {
                if (pamanoCanMaterials[i] != null && pamanoCanMaterials[i].HasProperty("_EmissionColor"))
                    pamanoCanMaterials[i].SetColor("_EmissionColor", pamanoCanOriginalEmissions[i]);
            }
            pamanoCanMaterials.Clear();
            pamanoCanOriginalEmissions.Clear();

            if (pamanoCanGlowLight != null)
            {
                Destroy(pamanoCanGlowLight.gameObject);
                pamanoCanGlowLight = null;
            }
            glowingPamanoCan = null;
            return;
        }

        // Linisin muna kung may naunang glow
        SetPamanoCanGlow(null, false);

        glowingPamanoCan = lata;
        pamanoCanMaterials.Clear();
        pamanoCanOriginalEmissions.Clear();

        foreach (Renderer r in lata.GetComponentsInChildren<Renderer>(true))
        {
            foreach (Material mat in r.materials)
            {
                if (mat != null && mat.HasProperty("_EmissionColor"))
                {
                    mat.EnableKeyword("_EMISSION");
                    mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                    pamanoCanMaterials.Add(mat);
                    pamanoCanOriginalEmissions.Add(mat.GetColor("_EmissionColor"));
                }
            }
        }

        GameObject lightObj = new GameObject("PamanoLataGlowLight");
        lightObj.transform.SetParent(lata, worldPositionStays: true);
        lightObj.transform.position = lata.position + Vector3.up * 0.45f;
        pamanoCanGlowLight = lightObj.AddComponent<Light>();
        pamanoCanGlowLight.type = LightType.Point;
        pamanoCanGlowLight.color = pamanoGlowColor;
        pamanoCanGlowLight.range = 3.5f;
        pamanoCanGlowLight.intensity = 1.6f;
    }

    void UpdatePamanoCanGlowEffect()
    {
        if (glowingPamanoCan == null) return;

        float wave = (Mathf.Sin(Time.unscaledTime * 5f) + 1f) * 0.5f;
        float emissionStrength = Mathf.Lerp(0.35f, 1.05f, wave);

        for (int i = 0; i < pamanoCanMaterials.Count; i++)
        {
            if (pamanoCanMaterials[i] != null)
                pamanoCanMaterials[i].SetColor("_EmissionColor", pamanoGlowColor * emissionStrength);
        }

        if (pamanoCanGlowLight != null)
            pamanoCanGlowLight.intensity = Mathf.Lerp(1.0f, 2.4f, wave);
    }

    // Itinatago ang capsule mesh ng player habang naka-zoom out sa sukat ng Pamano
    void SetPlayerCapsuleHidden(bool hide)
    {
        if (hide)
        {
            hiddenPlayerRenderers.Clear();
            if (player == null) return;

            Transform slipperRoot = player.tsinelasTransform;
            foreach (Renderer r in player.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null || !r.enabled) continue;
                if (slipperRoot != null && (r.transform == slipperRoot || r.transform.IsChildOf(slipperRoot)))
                    continue;

                r.enabled = false;
                hiddenPlayerRenderers.Add(r);
            }
        }
        else
        {
            for (int i = 0; i < hiddenPlayerRenderers.Count; i++)
            {
                if (hiddenPlayerRenderers[i] != null)
                    hiddenPlayerRenderers[i].enabled = true;
            }
            hiddenPlayerRenderers.Clear();
        }
    }

    float MeasureDistance(Vector3 tsinelasPos, out bool outOfCourt)
    {
        outOfCourt = false;

        if (courtArea != null)
        {
            Bounds b = courtArea.bounds;
            Vector3 flat = new Vector3(tsinelasPos.x, b.center.y, tsinelasPos.z);
            if (!b.Contains(flat) || tsinelasPos.y < b.min.y - 2f) outOfCourt = true;
        }

        if (outOfCourt || singleCan == null) return outOfCourtDistance;

        Vector3 c = singleCan.transform.position;
        float d = Vector2.Distance(new Vector2(tsinelasPos.x, tsinelasPos.z), new Vector2(c.x, c.z));
        d *= unitsToMeters;
        return Mathf.Round(d * 100f) / 100f;   // dalawang decimal, ito ang gagamitin sa lahat
    }

    string FormatDistance(float meters, bool outOfCourt)
    {
        if (outOfCourt) return "OUT OF COURT";
        return meters.ToString("0.00") + " m";
    }

    // =====================================================
    //  FLOATING MEASURE BOX (BACKGROUND + 2 TEXT TMP)
    // =====================================================

    void ShowMeasureUI(int playerIndex, string distanceStr)
    {
        if (measurePlayerText != null)
            measurePlayerText.text = GetPlayerName(playerIndex);

        if (measureDistanceText != null)
            measureDistanceText.text = distanceStr;

        if (measureBox != null)
        {
            measureBox.SetActive(true);
            measureBox.transform.SetAsLastSibling();
        }
        else
        {
            if (measurePlayerText != null) measurePlayerText.gameObject.SetActive(true);
            if (measureDistanceText != null) measureDistanceText.gameObject.SetActive(true);

            if (measureLabel != null && measureLabel != measurePlayerText && measureLabel != measureDistanceText)
            {
                measureLabel.text = GetPlayerName(playerIndex) + ": " + distanceStr;
                measureLabel.gameObject.SetActive(true);
            }
        }
    }

    void UpdateMeasureUIPosition(Vector3 screenPos)
    {
        if (measureBox != null)
        {
            measureBox.transform.position = screenPos;
        }
        else if (measureLabel != null)
        {
            measureLabel.transform.position = screenPos;
        }
    }

    void HideMeasureUI()
    {
        if (measureBox != null)
        {
            measureBox.SetActive(false);
        }
        else
        {
            if (measurePlayerText != null) measurePlayerText.gameObject.SetActive(false);
            if (measureDistanceText != null) measureDistanceText.gameObject.SetActive(false);
        }

        if (measureLabel != null && measureLabel != measurePlayerText && measureLabel != measureDistanceText)
        {
            measureLabel.gameObject.SetActive(false);
        }
    }

    IEnumerator ShowMeasurement(int p, float meters, bool outOfCourt, Vector3 tsinelasPos)
    {
        CacheMainCameraDefaults();
        Vector3 canPos = singleCan != null ? singleCan.transform.position : tsinelasPos + Vector3.forward;

        // Itago ang player capsule habang naka-zoom out ang camera
        SetPlayerCapsuleHidden(true);

        // Itago muna ang linya at distance box habang lumalapit ang camera sa tsinelas
        if (measureLine == null) measureLine = CreateLine();
        SetupMeasureLineGlow();
        SetMeasureLineActive(false);
        HideMeasureUI();

        // Direksyon at gilid (side) para laging kita nang malinaw ang pagitan ng tsinelas at lata
        Vector3 mid = (tsinelasPos + canPos) * 0.5f;
        Vector3 dir = tsinelasPos - canPos;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.01f) dir = Vector3.back;
        dir.Normalize();
        Vector3 side = Vector3.Cross(Vector3.up, dir);
        float span = Vector3.Distance(tsinelasPos, canPos);

        // Close-up offset habang sinusundan ang linya
        Vector3 closeOffset = side * 1.6f + Vector3.up * 1.0f;

        Vector3 lineStart = tsinelasPos + Vector3.up * 0.05f;
        Vector3 lineEnd = canPos + Vector3.up * 0.05f;

        // 1. LAPIT MUNA ANG CAMERA SA TSINELAS
        Camera activeCam = focusCamera != null ? focusCamera : mainCamera;
        Vector3 origMainPos = mainCamera != null ? mainCamera.transform.position : Vector3.zero;
        Quaternion origMainRot = mainCamera != null ? mainCamera.transform.rotation : Quaternion.identity;

        if (activeCam != null)
        {
            Vector3 startPos = mainCamera != null ? mainCamera.transform.position : activeCam.transform.position;
            Quaternion startRot = mainCamera != null ? mainCamera.transform.rotation : activeCam.transform.rotation;

            Vector3 tsinelasCamPos = lineStart + closeOffset;
            Quaternion tsinelasCamRot = Quaternion.LookRotation(lineStart - tsinelasCamPos);

            activeCam.transform.position = startPos;
            activeCam.transform.rotation = startRot;

            if (focusCamera != null)
            {
                if (mainCamera != null) mainCamera.enabled = false;
                focusCamera.enabled = true;
            }

            float moveT = 0f;
            float moveDur = Mathf.Max(0.01f, cameraMoveSeconds);
            while (moveT < moveDur)
            {
                moveT += Time.deltaTime;
                float smooth = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(moveT / moveDur));
                activeCam.transform.position = Vector3.Lerp(startPos, tsinelasCamPos, smooth);
                activeCam.transform.rotation = Quaternion.Slerp(startRot, tsinelasCamRot, smooth);
                yield return null;
            }

            activeCam.transform.position = tsinelasCamPos;
            activeCam.transform.rotation = tsinelasCamRot;
        }

        // 2. SUSUNOD ANG CAMERA HABANG GUMUGUHIT ANG LINYA MULA TSINELAS PAPUNTA SA LATA
        UpdateMeasureLinePositions(lineStart, lineStart);
        SetMeasureLineActive(true);

        float drawT = 0f;
        float drawDur = Mathf.Max(0.01f, lineDrawSeconds);
        while (drawT < drawDur)
        {
            drawT += Time.deltaTime;
            float smooth = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(drawT / drawDur));
            Vector3 currentTip = Vector3.Lerp(lineStart, lineEnd, smooth);

            UpdateMeasureLinePositions(lineStart, currentTip);

            if (activeCam != null)
            {
                Vector3 followPos = currentTip + closeOffset;
                activeCam.transform.position = followPos;
                activeCam.transform.rotation = Quaternion.LookRotation(currentTip - followPos);
            }
            yield return null;
        }
        UpdateMeasureLinePositions(lineStart, lineEnd);

        // 3. PAGDATING SA LATA: MAG-ZOOM OUT PARA KITA PAREHO ANG TSINELAS AT LATA
        if (activeCam != null)
        {
            Vector3 zoomStartPos = activeCam.transform.position;
            Quaternion zoomStartRot = activeCam.transform.rotation;

            Vector3 zoomOutPos = mid + side * Mathf.Max(3.2f, span * 0.95f + 2.2f) + Vector3.up * (1.6f + span * 0.3f);
            Quaternion zoomOutRot = Quaternion.LookRotation(mid - zoomOutPos);

            float zoomT = 0f;
            float zoomDur = Mathf.Max(0.01f, zoomOutSeconds);
            while (zoomT < zoomDur)
            {
                zoomT += Time.deltaTime;
                float smooth = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(zoomT / zoomDur));
                activeCam.transform.position = Vector3.Lerp(zoomStartPos, zoomOutPos, smooth);
                activeCam.transform.rotation = Quaternion.Slerp(zoomStartRot, zoomOutRot, smooth);
                yield return null;
            }

            activeCam.transform.position = zoomOutPos;
            activeCam.transform.rotation = zoomOutRot;
        }

        // 4. PAGKATAPOS MAG-ZOOM OUT: SAKA LALABAS ANG BACKGROUND BOX + 2 TEXTS
        ShowMeasureUI(p, FormatDistance(meters, outOfCourt));

        float t = 0f;
        while (t < measureSeconds)
        {
            t += Time.deltaTime;

            if (activeCam != null && followMeasureWorldPosition)
            {
                Vector3 screen = activeCam.WorldToScreenPoint(mid + Vector3.up * 0.75f);
                screen.x += measureScreenOffset.x;
                screen.y = Mathf.Min(screen.y + measureScreenOffset.y, Screen.height * 0.62f);
                UpdateMeasureUIPosition(screen);
            }
            yield return null;
        }

        // 5. IBALIK ANG CAMERA AT CAPSULE NG PLAYER
        HideMeasureUI();
        SetMeasureLineActive(false);
        SetPlayerCapsuleHidden(false);

        if (focusCamera != null)
        {
            focusCamera.enabled = false;
            if (mainCamera != null) mainCamera.enabled = true;
        }
        else if (mainCamera != null)
        {
            mainCamera.transform.position = origMainPos;
            mainCamera.transform.rotation = origMainRot;
        }
    }

    LineRenderer CreateLine()
    {
        GameObject go = new GameObject("MeasureLine");
        LineRenderer lr = go.AddComponent<LineRenderer>();
        lr.useWorldSpace = true;
        lr.numCapVertices = 6;
        lr.startWidth = measureLineWidth;
        lr.endWidth = measureLineWidth;
        lr.material = new Material(Shader.Find("Sprites/Default"));
        lr.startColor = measureLineGlowColor;
        lr.endColor = measureLineGlowColor;
        lr.enabled = false;
        return lr;
    }

    void SetupMeasureLineGlow()
    {
        if (measureLine == null) return;

        measureLine.numCapVertices = 6;
        measureLine.startWidth = measureLineWidth;
        measureLine.endWidth = measureLineWidth;

        if (!enableMeasureLineGlow)
        {
            measureLine.startColor = measureLineGlowColor;
            measureLine.endColor = measureLineGlowColor;
            if (measureGlowLine != null) measureGlowLine.enabled = false;
            return;
        }

        // HDR color para mag-bloom sa URP gaya ng umiilaw na lata
        Color hdrColor = measureLineGlowColor * measureLineGlowIntensity;
        hdrColor.a = 1f;
        measureLine.startColor = hdrColor;
        measureLine.endColor = hdrColor;

        // Outer soft glow halo line
        if (measureGlowLine == null)
        {
            GameObject haloObj = new GameObject("MeasureLineGlowHalo");
            measureGlowLine = haloObj.AddComponent<LineRenderer>();
            measureGlowLine.useWorldSpace = true;
            measureGlowLine.numCapVertices = 8;
            measureGlowLine.material = new Material(Shader.Find("Sprites/Default"));
        }

        measureGlowLine.startWidth = measureLineWidth * 3.8f;
        measureGlowLine.endWidth = measureLineWidth * 3.8f;

        Color haloColor = measureLineGlowColor * (measureLineGlowIntensity * 0.6f);
        haloColor.a = 0.35f;
        measureGlowLine.startColor = haloColor;
        measureGlowLine.endColor = haloColor;
    }

    void UpdateMeasureLinePositions(Vector3 start, Vector3 end)
    {
        if (measureLine != null)
        {
            measureLine.positionCount = 2;
            measureLine.SetPosition(0, start);
            measureLine.SetPosition(1, end);
        }

        if (measureGlowLine != null)
        {
            measureGlowLine.positionCount = 2;
            measureGlowLine.SetPosition(0, start + Vector3.up * 0.005f);
            measureGlowLine.SetPosition(1, end + Vector3.up * 0.005f);
        }
    }

    void SetMeasureLineActive(bool active)
    {
        if (measureLine != null) measureLine.enabled = active;
        if (measureGlowLine != null) measureGlowLine.enabled = active && enableMeasureLineGlow;
    }

    void UpdateMeasureLineGlowEffect()
    {
        if (!enableMeasureLineGlow || measureLine == null || !measureLine.enabled) return;

        float wave = (Mathf.Sin(Time.unscaledTime * 5f) + 1f) * 0.5f;
        float pulse = Mathf.Lerp(measureLineGlowIntensity * 0.8f, measureLineGlowIntensity * 1.25f, wave);

        Color coreColor = measureLineGlowColor * pulse;
        coreColor.a = 1f;
        measureLine.startColor = coreColor;
        measureLine.endColor = coreColor;

        if (measureGlowLine != null && measureGlowLine.enabled)
        {
            Color haloColor = measureLineGlowColor * (pulse * 0.55f);
            haloColor.a = Mathf.Lerp(0.22f, 0.42f, wave);
            measureGlowLine.startColor = haloColor;
            measureGlowLine.endColor = haloColor;
        }
    }

    IEnumerator ShowPamanoResult(float[] dist, bool[] isOut)
    {
        CacheHighlightDefaults();
        ResetHighlightBoxes();

        if (p1DistanceText != null) p1DistanceText.text = GetPlayerName(0) + "\n" + FormatDistance(dist[0], isOut[0]);
        if (p2DistanceText != null) p2DistanceText.text = GetPlayerName(1) + "\n" + FormatDistance(dist[1], isOut[1]);

        if (p1Highlight != null) p1Highlight.SetActive(firstPlayer == 0);
        if (p2Highlight != null) p2Highlight.SetActive(firstPlayer == 1);

        float gap = Mathf.Round(Mathf.Abs(dist[0] - dist[1]) * 100f) / 100f;
        if (gapText != null)
            gapText.text = "GAP: " + gap.ToString("0.00") + " m";

        if (firstPlayerText != null)
            firstPlayerText.text = GetPlayerName(firstPlayer) + " GOES FIRST!";

        if (pamanoResultPanel != null)
        {
            pamanoResultPanel.SetActive(true);
            pamanoResultPanel.transform.SetAsLastSibling();
        }
        EnterPanelMode();

        continuePressed = false;
        yield return new WaitUntil(() => continuePressed);

        ResetHighlightBoxes();
        if (pamanoResultPanel != null) pamanoResultPanel.SetActive(false);
        ExitPanelMode();
        RestoreCanvasIfNoActivePanel();
    }

    // =====================================================
    //  ROUND AT TURN
    // =====================================================

    // Isang turn = isang attempt ng player sa KANYANG level (hanggang 3 tsinelas).
    // Kapag naubos ang lahat ng lata, aabante siya. Kapag hindi, uulitin niya ang level sa susunod niyang turn.
    IEnumerator TurnRoutine(int p)
    {
        int levelIdx = Mathf.Clamp(progress[p], 0, gameManager.ActiveLevels.Length - 1);

        string headerText = string.IsNullOrEmpty(resultNote) ? ("LEVEL " + (levelIdx + 1)) : resultNote;
        BannerHeader headerType = string.IsNullOrEmpty(resultNote) ? BannerHeader.Level : resultType;
        string bodyText = GetPlayerName(p) + "'S TURN";

        currentPlayer = p;
        UpdateHud();
        if (player != null)
        {
            player.isTutorialPractice = false;
            player.ForceResetAim();
            player.ResetAimRotation();
        }
        yield return ShowTurnBanner(headerType, headerText, bodyText, true);
        resultNote = "";

        // Itayo ang lata ng level ng player na ito, may bagong random na hangin
        // (Ang LoadLevel ang nagtatago sa pamano level)
        RestoreCans();
        gameManager.currentLevelIndex = levelIdx;
        gameManager.LoadLevel(levelIdx);
        if (player != null) player.ApplyTsinelasStats();

        cansInRound = gameManager.ActiveLevels[levelIdx].GetComponentsInChildren<LataDetector>().Length;
        cansDown = 0;

        left[0] = tsinelasPerPlayer;
        left[1] = tsinelasPerPlayer;
        UpdateHud();

        bool cleared = false;

        while (left[p] > 0 && !cleared)
        {
            canFell = 0;
            yield return WaitForThrow(false);

            left[p]--;
            UpdateHud();
            if (player != null) player.ReturnTsinelasToHand();

            if (cansDown >= cansInRound) cleared = true;
        }

        if (cleared)
        {
            progress[p]++;
            resultNote = GetPlayerName(p) + " LEVEL COMPLETE ";
            resultType = BannerHeader.Complete;
        }
        else
        {
            resultNote = GetPlayerName(p) + ": NOT ALL CANS WERE CLEARED ";
            resultType = BannerHeader.Failed;
        }

        UpdateHud();
    }

    // Tinatawag ng GameManager kapag may lata na natumba (habang 2P)
    public void OnCanFell()
    {
        cansDown++;
        canFell++;
    }

    // Tinatawag ng PlayerThrow kapag tapos nang gumulong ang tsinelas
    public void OnThrowSettled(Vector3 tsinelasPos)
    {
        settledPos = tsinelasPos;
        throwSettled = true;
    }

    IEnumerator WaitForThrow(bool startTutorialFirst = false)
    {
        throwSettled = false;
        EnableAllPlayerThrowControls(true);

        if (startTutorialFirst)
            RestartInteractiveTutorialForPlayer();

        yield return new WaitUntil(() => throwSettled);
        EnableAllPlayerThrowControls(false);
    }

    // =====================================================
    //  BANNER, HUD, PANALO
    // =====================================================

    IEnumerator ShowTurnBanner(BannerHeader type, string header, string body, bool showPassControls = true)
    {
        EnableAllPlayerThrowControls(false);

        SetHeader(type, header);

        if (pamanoRuleText != null)
        {
            bool isPamano = (type == BannerHeader.Pamano);
            pamanoRuleText.gameObject.SetActive(isPamano);
            if (isPamano) pamanoRuleText.text = pamanoInstruction;
        }

        if (passControlsText != null)
        {
            passControlsText.gameObject.SetActive(showPassControls);
            if (showPassControls) passControlsText.text = passControlsMessage;
        }

        if (turnBannerText != null)
        {
            // Fallback kung hindi pa naka-assign ang passControlsText sa Inspector
            if (showPassControls && passControlsText == null)
                turnBannerText.text = body + "\n" + passControlsMessage;
            else
                turnBannerText.text = body;
        }

        if (turnBanner != null)
        {
            turnBanner.SetActive(true);
            turnBanner.transform.SetAsLastSibling();
        }
        EnterPanelMode();

        continuePressed = false;
        yield return new WaitUntil(() => continuePressed);

        if (turnBanner != null) turnBanner.SetActive(false);
        ExitPanelMode();
        RestoreCanvasIfNoActivePanel();
    }

    IEnumerator ShowMessage(BannerHeader type, string header, string body)
    {
        SetHeader(type, header);

        if (pamanoRuleText != null) pamanoRuleText.gameObject.SetActive(false);
        if (passControlsText != null) passControlsText.gameObject.SetActive(false);

        if (turnBannerText != null) turnBannerText.text = body;
        if (turnBanner != null)
        {
            turnBanner.SetActive(true);
            turnBanner.transform.SetAsLastSibling();
        }
        EnterPanelMode();

        continuePressed = false;
        yield return new WaitUntil(() => continuePressed);

        if (turnBanner != null) turnBanner.SetActive(false);
        ExitPanelMode();
        RestoreCanvasIfNoActivePanel();
    }

    // Hinihinto ang tutorial habang may panel
    void EnterPanelMode()
    {
        panelDepth++;
        if (panelDepth > 1) return;

        if (pauseWhilePanelOpen != null)
        {
            panelPausedWasEnabled = new bool[pauseWhilePanelOpen.Length];
            for (int i = 0; i < pauseWhilePanelOpen.Length; i++)
            {
                if (pauseWhilePanelOpen[i] == null) continue;
                panelPausedWasEnabled[i] = pauseWhilePanelOpen[i].enabled;
                pauseWhilePanelOpen[i].enabled = false;
            }
        }
    }

    void ExitPanelMode()
    {
        panelDepth = Mathf.Max(0, panelDepth - 1);
        if (panelDepth == 0) RestorePanelMode();
    }

    // Ibinabalik agad ang lahat (halimbawa kapag aalis sa 2P o magre-rematch)
    void ResetPanelMode()
    {
        if (panelDepth > 0)
        {
            panelDepth = 0;
            RestorePanelMode();
        }
    }

    void RestorePanelMode()
    {
        if (pauseWhilePanelOpen != null && panelPausedWasEnabled != null)
        {
            for (int i = 0; i < pauseWhilePanelOpen.Length && i < panelPausedWasEnabled.Length; i++)
            {
                if (pauseWhilePanelOpen[i] != null) pauseWhilePanelOpen[i].enabled = panelPausedWasEnabled[i];
            }
        }
    }

    // Ipinapakita ang tamang header text para sa sitwasyon at itinatago ang iba
    void SetHeader(BannerHeader type, string text)
    {
        TextMeshProUGUI[] all = { pamanoHeaderText, levelHeaderText, completeHeaderText, failedHeaderText, drawHeaderText };
        foreach (TextMeshProUGUI t in all)
        {
            if (t != null) t.gameObject.SetActive(false);
        }

        TextMeshProUGUI chosen = null;
        switch (type)
        {
            case BannerHeader.Pamano: chosen = pamanoHeaderText; break;
            case BannerHeader.Level: chosen = levelHeaderText; break;
            case BannerHeader.Complete: chosen = completeHeaderText; break;
            case BannerHeader.Failed: chosen = failedHeaderText; break;
            case BannerHeader.Draw: chosen = drawHeaderText; break;
        }

        if (chosen != null)
        {
            chosen.gameObject.SetActive(true);
            if (writeHeaderText) chosen.text = text;
            if (turnHeaderText != null) turnHeaderText.gameObject.SetActive(false);
        }
        else if (turnHeaderText != null)
        {
            // Walang hiwalay na text para dito: gamitin ang Turn Header Text
            turnHeaderText.gameObject.SetActive(true);
            if (writeHeaderText) turnHeaderText.text = text;
        }
    }

    void ShowWin(int winner)
    {
        EnableAllPlayerThrowControls(false);

        int goal = Mathf.Clamp(roundsToWin, 1, gameManager.ActiveLevels.Length);

        if (winText != null)
            winText.text = GetPlayerName(winner) + " WINS!";
        if (finalScoreText != null)
            finalScoreText.text = "FINAL SCORE\n" + GetPlayerName(0) + ": " + progress[0] + "/" + goal + " | " + GetPlayerName(1) + ": " + progress[1] + "/" + goal;

        if (winPanel != null)
        {
            winPanel.SetActive(true);
            winPanel.transform.SetAsLastSibling();
        }
        EnterPanelMode();
    }

    void UpdateHud()
    {
        int goal = Mathf.Clamp(roundsToWin, 1, gameManager.ActiveLevels.Length);

        if (scoreText != null)
            scoreText.gameObject.SetActive(false);

        if (playerHudText != null)
            playerHudText.text = GetPlayerName(currentPlayer);

        if (pamanoPlayerText != null)
            pamanoPlayerText.text = GetPlayerName(currentPlayer);

        if (tsinelasCountText != null)
            tsinelasCountText.text = tsinelasPrefix + left[currentPlayer] + "/" + tsinelasPerPlayer;

        if (roundText != null)
        {
            int shownLevel = Mathf.Min(progress[currentPlayer], goal - 1) + 1;
            roundText.text = "LEVEL " + shownLevel;
        }
    }

    void HidePanels()
    {
        ResetHighlightBoxes();
        if (nameWarningText != null) nameWarningText.gameObject.SetActive(false);
        if (nameEntryPanel != null) nameEntryPanel.SetActive(false);
        if (turnBanner != null) turnBanner.SetActive(false);
        if (pamanoResultPanel != null) pamanoResultPanel.SetActive(false);
        if (winPanel != null) winPanel.SetActive(false);
        HideMeasureUI();
        SetMeasureLineActive(false);
    }

    // Ibinabalik LANG ang mga lata na binago natin sa pamano.
    // Hindi nito ginagalaw ang mga lata na sadyang naka-disable sa level design mo.
    void RestoreCans()
    {
        SetPamanoCanGlow(null, false);

        foreach (LataDetector d in deactivatedCans)
        {
            if (d != null) d.gameObject.SetActive(true);
        }
        deactivatedCans.Clear();

        if (singleCan != null)
        {
            singleCan.enabled = true;
            if (singleCanRb != null) singleCanRb.isKinematic = singleCanWasKinematic;
        }

        singleCan = null;
        singleCanRb = null;
    }

    // =====================================================
    //  MGA BUTTON LODS
    // =====================================================

    void OnNameConfirmPressed()
    {
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);

        string errorMsg = GetNameValidationError(out bool p1Empty, out bool p2Empty);
        if (!string.IsNullOrEmpty(errorMsg))
        {
            if (nameWarningText != null)
            {
                nameWarningText.text = errorMsg;
                nameWarningText.color = nameWarningColor;
                nameWarningText.gameObject.SetActive(true);
            }

            if (p1Empty && player1NameInput != null)
            {
                player1NameInput.Select();
                player1NameInput.ActivateInputField();
            }
            else if (p2Empty && player2NameInput != null)
            {
                player2NameInput.Select();
                player2NameInput.ActivateInputField();
            }
            return;
        }

        if (nameWarningText != null)
            nameWarningText.gameObject.SetActive(false);

        nameConfirmPressed = true;
    }

    void OnContinuePressed()
    {
        continuePressed = true;
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
    }

    void OnMainMenu()
    {
        StopMatch();
        if (modeSelect != null) modeSelect.Show();
    }

    void OnGameHub()
    {
        Time.timeScale = 1f;
        StopMatch();
        SceneManager.LoadScene(gameHubSceneName);
    }
}