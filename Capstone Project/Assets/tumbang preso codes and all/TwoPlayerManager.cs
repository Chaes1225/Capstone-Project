using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using TMPro;

// 2 Player Pass-and-Play: Pamano, Round, Turn, Puntos, at Panalo.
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

    [Header("Mga Setting")]
    public int roundsToWin = 6;            // Unang makatapos hanggang ganitong level ang panalo (6 = hanggang Level 6)
    public int tsinelasPerPlayer = 3;
    [Tooltip("Fallback lang ito. Ginagamit lang kapag blangko ang Pamano Level sa GameManager.")]
    public int pamanoLevelIndex = 0;       // Aling level ang gagamitin sa pamano (0 = Level 1)
    public float unitsToMeters = 1f;       // 1 unit sa Unity = ilang metro
    public float outOfCourtDistance = 99f; // Bilang kapag lumabas ang tsinelas sa court
    public float measureSeconds = 3.5f;    // Gaano katagal ipapakita ang sukat
    public string gameHubSceneName = "PLAZA HUB";

    [Header("Itatago habang 2P (hal. inventory, Quest button, Levels button)")]
    public GameObject[] hideIn2P;

    [Header("Itatago habang PAMANO (ibabalik pagdating ng Level 1)")]
    [Tooltip("I-drag dito ang ScoreText, RoundText, TsinelasCountText, at Attempts text para PAMANO lang ang kita.")]
    public GameObject[] hideInPamano;

    [Header("Habang may Panel: panel lang ang makikita (i-drag dito ang mga Panel)")]
    [Tooltip("I-drag dito ang TurnBanner, PamanoResultPanel, WinPanel (pwede ring isama ang ModeSelectPanel at LevelSelectionPanel).")]
    public GameObject[] soloPanels;
    [Tooltip("Mga script na ihihinto habang may panel (hal. TutorialManager). I-drag ang mismong component, hindi ang object.")]
    public Behaviour[] pauseWhilePanelOpen;

    [Header("HUD ng 2P")]
    public GameObject hudRoot;             // Optional: parent ng mga HUD ng 2P
    public TextMeshProUGUI scoreText;      // P1: 0 | P2: 0
    public TextMeshProUGUI tsinelasCountText; // P1: 3/3 | P2: 3/3
    public TextMeshProUGUI roundText;      // ROUND 1

    [Header("Turn Banner (PASS THE CONTROLS)")]
    public GameObject turnBanner;
    public TextMeshProUGUI turnHeaderText;    // HIWALAY NA MALAKING TITLE (hal. PAMANO)
    public TextMeshProUGUI turnBannerText;    // SUBTITLE (hal. PLAYER 1'S TURN - PASS THE CONTROLS)
    public Button turnContinueButton;      // Dapat may text na CONTINUE

    [Header("Header ng Banner: hiwalay na text para sa bawat sitwasyon (optional)")]
    [Tooltip("Kung blangko ang isa, ang Turn Header Text ang gagamitin para sa sitwasyong iyon.")]
    public TextMeshProUGUI pamanoHeaderText;     // PAMANO
    public TextMeshProUGUI levelHeaderText;      // LEVEL 1 (simula ng turn)
    public TextMeshProUGUI completeHeaderText;   // NATAPOS ANG LEVEL
    public TextMeshProUGUI failedHeaderText;     // HINDI NAUBOS / FAILED
    public TextMeshProUGUI drawHeaderText;       // DRAW!
    [Tooltip("I-uncheck kung gusto mong ikaw ang magta-type ng text sa bawat header. Ang script na lang ang magpapakita o magtatago.")]
    public bool writeHeaderText = true;

    [Header("Sukat ng Pamano")]
    public TextMeshProUGUI measureLabel;   // Lalabas malapit sa linya
    public LineRenderer measureLine;       // Optional: kung blangko, gagawa ng kusa
    public float cameraMoveSeconds = 0.8f; // Bilis ng paglapit ng camera sa tsinelas
    public float lineDrawSeconds = 0.9f;   // Bilis ng pagguhit ng linya (susunod ang camera)
    public float zoomOutSeconds = 0.6f;    // Bilis ng pag-zoom out bago lumabas ang distance UI

    [Header("Result Panel ng Pamano")]
    public GameObject pamanoResultPanel;
    public TextMeshProUGUI p1DistanceText;
    public TextMeshProUGUI p2DistanceText;
    public GameObject p1Highlight;         // Frame/kulay na lalabas sa pinakamalapit
    public GameObject p2Highlight;
    public TextMeshProUGUI gapText;
    public TextMeshProUGUI firstPlayerText; // PLAYER X ANG UNA!
    public Button pamanoContinueButton;

    [Header("Panalo")]
    public GameObject winPanel;
    public TextMeshProUGUI winText;        // PLAYER X WINS!
    public TextMeshProUGUI finalScoreText;
    public Button rematchButton;
    public Button mainMenuButton;
    public Button gameHubButton;

    // ---------- Estado ----------
    private int[] progress = new int[2];   // ilang level na ang natapos ng bawat player
    private string resultNote = "";        // mensahe tungkol sa nakaraang turn
    private BannerHeader resultType = BannerHeader.Level;   // uri ng mensahe ng nakaraang turn
    private int[] left = new int[2];
    private int round = 1;
    private int firstPlayer = 0;
    private int currentPlayer = 0;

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

        if (turnContinueButton != null) turnContinueButton.onClick.AddListener(OnContinuePressed);
        if (pamanoContinueButton != null) pamanoContinueButton.onClick.AddListener(OnContinuePressed);
        if (rematchButton != null) rematchButton.onClick.AddListener(StartMatch);
        if (mainMenuButton != null) mainMenuButton.onClick.AddListener(OnMainMenu);
        if (gameHubButton != null) gameHubButton.onClick.AddListener(OnGameHub);

        HidePanels();
        if (hudRoot != null) hudRoot.SetActive(false);
    }

    void OnDestroy()
    {
        Active = false;
        if (Instance == this) Instance = null;
    }

    // Kusang itatago ang lahat ng background UI kapag may nakabukas na panel sa soloPanels
    void LateUpdate()
    {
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

        if (hudRoot != null) hudRoot.SetActive(true);

        if (isPamanoActive && hideInPamano != null)
        {
            for (int i = 0; i < hideInPamano.Length; i++)
            {
                if (hideInPamano[i] != null) hideInPamano[i].SetActive(false);
            }
        }
    }

    GameObject GetActiveSoloPanel()
    {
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

    // =====================================================
    //  SIMULA AT TAPOS NG MATCH
    // =====================================================

    public void StartMatch()
    {
        StopAllCoroutines();
        ResetPanelMode();
        SetPamanoHidden(false);
        Active = true;

        progress = new int[2];
        resultNote = "";
        left = new int[] { tsinelasPerPlayer, tsinelasPerPlayer };
        round = 1;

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
        if (hudRoot != null) hudRoot.SetActive(true);

        player.twoPlayerMode = true;
        player.inputLocked = true;
        player.ApplyTsinelasStats();

        HidePanels();
        UpdateHud();
        StartCoroutine(MatchRoutine());
    }

    // Tinatawag kapag aalis sa 2P (Main Menu o pagbalik sa Solo)
    public void StopMatch()
    {
        StopAllCoroutines();
        ResetPanelMode();
        SetPamanoHidden(false);
        Active = false;

        if (focusCamera != null) focusCamera.enabled = false;
        if (mainCamera != null) mainCamera.enabled = true;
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

        if (player != null)
        {
            player.twoPlayerMode = false;
            player.inputLocked = false;
            player.ReturnTsinelasToHand();
            player.ApplyTsinelasStats();
        }

        // Ibalik lang ang mga lata na binago natin sa pamano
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
        yield return PamanoRoutine();

        // PAUNAHAN: bawat player ay may sariling level. Unang makatapos hanggang sa huling level ang panalo.
        int goal = Mathf.Clamp(roundsToWin, 1, gameManager.ActiveLevels.Length);
        currentPlayer = firstPlayer;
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
    //  PAMANO
    // =====================================================

    IEnumerator PamanoRoutine()
    {
        // Itago ang Score, Level, at Attempts habang nagpa-Pamano
        SetPamanoHidden(true);

        while (true)
        {
            PrepareSingleCan(pamanoLevelIndex);

            float[] dist = new float[2];
            bool[] isOut = new bool[2];

            for (int p = 0; p < 2; p++)
            {
                yield return ShowTurnBanner(BannerHeader.Pamano, "PAMANO", "PLAYER " + (p + 1) + "'S TURN \u2014 PASS THE CONTROLS");
                yield return WaitForThrow();

                // ISANG numero lang ang gagamitin sa lahat (linya, label, result panel)
                dist[p] = MeasureDistance(settledPos, out isOut[p]);

                yield return ShowMeasurement(p, dist[p], isOut[p], settledPos);
                player.ReturnTsinelasToHand();
            }

            // Tabla: ulitin ang pamano
            if (Mathf.Abs(dist[0] - dist[1]) < 0.005f)
            {
                yield return ShowMessage(BannerHeader.Draw, "DRAW!", "ULIT ANG PAMANO");
                continue;
            }

            firstPlayer = dist[0] < dist[1] ? 0 : 1;
            yield return ShowPamanoResult(dist, isOut);
            break;
        }

        // Ibalik ang Score, Level, at Attempts bago magsimula ang Level 1
        SetPamanoHidden(false);
    }

    void SetPamanoHidden(bool hide)
    {
        isPamanoActive = hide;
        if (hideInPamano == null) return;

        if (hide)
        {
            pamanoHiddenWasActive = new bool[hideInPamano.Length];
            for (int i = 0; i < hideInPamano.Length; i++)
            {
                if (hideInPamano[i] == null) continue;
                bool realState = (isCanvasHidden && canvasSavedStates.ContainsKey(hideInPamano[i]))
                    ? canvasSavedStates[hideInPamano[i]]
                    : hideInPamano[i].activeSelf;
                pamanoHiddenWasActive[i] = realState;
                hideInPamano[i].SetActive(false);
            }
        }
        else if (pamanoHiddenWasActive != null)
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
            pamanoHiddenWasActive = null;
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

        if (singleCan == null) Debug.LogWarning("TwoPlayerManager: walang LataDetector na nahanap sa level para sa pamano.");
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
        return meters.ToString("0.00") + " m (" + (meters * 39.3701f).ToString("0.0") + " in)";
    }

    IEnumerator ShowMeasurement(int p, float meters, bool outOfCourt, Vector3 tsinelasPos)
    {
        Vector3 canPos = singleCan != null ? singleCan.transform.position : tsinelasPos + Vector3.forward;

        // Itago muna ang linya at distance text habang lumalapit ang camera sa tsinelas
        if (measureLine == null) measureLine = CreateLine();
        measureLine.enabled = false;
        if (measureLabel != null) measureLabel.gameObject.SetActive(false);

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
        measureLine.positionCount = 2;
        measureLine.SetPosition(0, lineStart);
        measureLine.SetPosition(1, lineStart);
        measureLine.enabled = true;

        float drawT = 0f;
        float drawDur = Mathf.Max(0.01f, lineDrawSeconds);
        while (drawT < drawDur)
        {
            drawT += Time.deltaTime;
            float smooth = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(drawT / drawDur));
            Vector3 currentTip = Vector3.Lerp(lineStart, lineEnd, smooth);

            measureLine.SetPosition(1, currentTip);

            if (activeCam != null)
            {
                Vector3 followPos = currentTip + closeOffset;
                activeCam.transform.position = followPos;
                activeCam.transform.rotation = Quaternion.LookRotation(currentTip - followPos);
            }
            yield return null;
        }
        measureLine.SetPosition(1, lineEnd);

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

        // 4. PAGKATAPOS MAG-ZOOM OUT: SAKA LALABAS ANG DISTANCE UI
        string text = "PLAYER " + (p + 1) + ": " + FormatDistance(meters, outOfCourt);
        if (measureLabel != null)
        {
            measureLabel.text = text;
            measureLabel.gameObject.SetActive(true);
        }

        float t = 0f;
        while (t < measureSeconds)
        {
            t += Time.deltaTime;

            if (measureLabel != null && activeCam != null)
            {
                Vector3 screen = activeCam.WorldToScreenPoint(mid + Vector3.up * 0.6f);
                measureLabel.transform.position = screen;
            }
            yield return null;
        }

        // 5. IBALIK ANG CAMERA SA PLAYER
        if (measureLabel != null) measureLabel.gameObject.SetActive(false);
        measureLine.enabled = false;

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
        lr.startWidth = 0.04f;
        lr.endWidth = 0.04f;
        lr.material = new Material(Shader.Find("Sprites/Default"));
        lr.startColor = Color.yellow;
        lr.endColor = Color.yellow;
        lr.enabled = false;
        return lr;
    }

    IEnumerator ShowPamanoResult(float[] dist, bool[] isOut)
    {
        if (p1DistanceText != null) p1DistanceText.text = "PLAYER 1\n" + FormatDistance(dist[0], isOut[0]);
        if (p2DistanceText != null) p2DistanceText.text = "PLAYER 2\n" + FormatDistance(dist[1], isOut[1]);

        if (p1Highlight != null) p1Highlight.SetActive(firstPlayer == 0);
        if (p2Highlight != null) p2Highlight.SetActive(firstPlayer == 1);

        float gap = Mathf.Round(Mathf.Abs(dist[0] - dist[1]) * 100f) / 100f;
        if (gapText != null)
            gapText.text = "AGWAT: " + gap.ToString("0.00") + " m (" + (gap * 39.3701f).ToString("0.0") + " in)";

        if (firstPlayerText != null) firstPlayerText.text = "PLAYER " + (firstPlayer + 1) + " ANG UNA!";

        if (pamanoResultPanel != null)
        {
            pamanoResultPanel.SetActive(true);
            pamanoResultPanel.transform.SetAsLastSibling();
        }
        EnterPanelMode();

        continuePressed = false;
        yield return new WaitUntil(() => continuePressed);

        if (pamanoResultPanel != null) pamanoResultPanel.SetActive(false);
        ExitPanelMode();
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
        string bodyText = "PLAYER " + (p + 1) + "'S TURN\nPASS THE CONTROLS";

        currentPlayer = p;
        UpdateHud();
        yield return ShowTurnBanner(headerType, headerText, bodyText);
        resultNote = "";

        // Itayo ang lata ng level ng player na ito, may bagong random na hangin
        // (Ang LoadLevel ang nagtatago sa pamano level)
        RestoreCans();
        gameManager.currentLevelIndex = levelIdx;
        gameManager.LoadLevel(levelIdx);
        player.ApplyTsinelasStats();

        cansInRound = gameManager.ActiveLevels[levelIdx].GetComponentsInChildren<LataDetector>().Length;
        cansDown = 0;

        left[0] = tsinelasPerPlayer;
        left[1] = tsinelasPerPlayer;
        UpdateHud();

        bool cleared = false;

        while (left[p] > 0 && !cleared)
        {
            canFell = 0;
            yield return WaitForThrow();

            left[p]--;
            UpdateHud();
            player.ReturnTsinelasToHand();

            if (cansDown >= cansInRound) cleared = true;
        }

        if (cleared)
        {
            progress[p]++;
            resultNote = "PLAYER " + (p + 1) + " LEVEL COMPLETE ";
            resultType = BannerHeader.Complete;
        }
        else
        {
            resultNote = "PLAYER " + (p + 1) + ": NOT ALL CANS WERE CLEARED ";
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

    IEnumerator WaitForThrow()
    {
        throwSettled = false;
        player.inputLocked = false;
        yield return new WaitUntil(() => throwSettled);
        player.inputLocked = true;
    }

    // =====================================================
    //  BANNER, HUD, PANALO
    // =====================================================

    IEnumerator ShowTurnBanner(BannerHeader type, string header, string body)
    {
        player.inputLocked = true;

        SetHeader(type, header);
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
    }

    IEnumerator ShowMessage(BannerHeader type, string header, string body)
    {
        SetHeader(type, header);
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
        player.inputLocked = true;

        int goal = Mathf.Clamp(roundsToWin, 1, gameManager.ActiveLevels.Length);

        if (winText != null)
            winText.text = "PLAYER " + (winner + 1) + " WINS!";
        if (finalScoreText != null)
            finalScoreText.text = "FINAL SCORE\nP1: " + progress[0] + "/" + goal + " | P2: " + progress[1] + "/" + goal;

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
            scoreText.text = "P1: " + progress[0] + "/" + goal + " | P2: " + progress[1] + "/" + goal;

        if (tsinelasCountText != null)
            tsinelasCountText.text = "P1: " + left[0] + "/" + tsinelasPerPlayer + " | P2: " + left[1] + "/" + tsinelasPerPlayer;

        if (roundText != null)
        {
            int shownLevel = Mathf.Min(progress[currentPlayer], goal - 1) + 1;
            roundText.text = "PLAYER " + (currentPlayer + 1) + " \u2014 LEVEL " + shownLevel;
        }
    }

    void HidePanels()
    {
        if (turnBanner != null) turnBanner.SetActive(false);
        if (pamanoResultPanel != null) pamanoResultPanel.SetActive(false);
        if (winPanel != null) winPanel.SetActive(false);
        if (measureLabel != null) measureLabel.gameObject.SetActive(false);
        if (measureLine != null) measureLine.enabled = false;
    }

    // Ibinabalik LANG ang mga lata na binago natin sa pamano.
    // Hindi nito ginagalaw ang mga lata na sadyang naka-disable sa level design mo.
    void RestoreCans()
    {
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
        StopMatch();
        SceneManager.LoadScene(gameHubSceneName);
    }
}