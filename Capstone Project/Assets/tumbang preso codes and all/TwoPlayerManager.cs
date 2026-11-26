using System.Collections;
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

    [Header("Habang may Panel (Banner, Result, Panalo): panel lang ang makikita")]
    [Tooltip("Mga UI na itatago habang may panel (hal. TutorialPanel, Angle/Power, HUD). Ibabalik pagkatapos. Huwag ilagay ang mismong panel o ang parent nito.")]
    public GameObject[] hideWhilePanelOpen;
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
    public float cameraMoveSeconds = 1.0f; // Bilis ng paglipat ng camera papunta sa tsinelas
    public float lineDrawSeconds = 0.35f;  // Bilis ng pagguhit ng linya pagkarating ng camera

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

    private LataDetector singleCan;       // ang nag-iisang lata sa pamano
    private Rigidbody singleCanRb;
    private bool singleCanWasKinematic;
    private System.Collections.Generic.List<LataDetector> deactivatedCans = new System.Collections.Generic.List<LataDetector>();
    private int cansInRound;
    private int cansDown;
    private int canFell;

    private bool[] hiddenWasActive;
    private bool[] panelHiddenWasActive;
    private bool[] panelPausedWasEnabled;
    private int panelDepth = 0;   // dami ng panel na nakabukas ngayon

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

    // =====================================================
    //  SIMULA AT TAPOS NG MATCH
    // =====================================================

    public void StartMatch()
    {
        StopAllCoroutines();
        ResetPanelMode();
        Active = true;

        progress = new int[2];
        resultNote = "";
        left = new int[] { tsinelasPerPlayer, tsinelasPerPlayer };
        round = 1;

        // Itago ang mga UI na pang-Solo
        if (hiddenWasActive == null || hiddenWasActive.Length != hideIn2P.Length)
            hiddenWasActive = new bool[hideIn2P.Length];
        for (int i = 0; i < hideIn2P.Length; i++)
        {
            if (hideIn2P[i] == null) continue;
            hiddenWasActive[i] = hideIn2P[i].activeSelf;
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
        Active = false;

        if (focusCamera != null) focusCamera.enabled = false;
        if (mainCamera != null) mainCamera.enabled = true;
        HidePanels();

        for (int i = 0; i < hideIn2P.Length; i++)
        {
            if (hideIn2P[i] != null && hiddenWasActive != null && i < hiddenWasActive.Length)
                hideIn2P[i].SetActive(hiddenWasActive[i]);
        }
        if (hudRoot != null) hudRoot.SetActive(false);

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

        // Itago muna ang linya at distance text habang lilipad pa lang ang camera
        if (measureLine == null) measureLine = CreateLine();
        measureLine.enabled = false;
        if (measureLabel != null) measureLabel.gameObject.SetActive(false);

        // Target na posisyon at tingin ng camera malapit sa tsinelas at lata
        Vector3 mid = (tsinelasPos + canPos) * 0.5f;
        Vector3 dir = tsinelasPos - canPos;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.01f) dir = Vector3.back;
        dir.Normalize();
        Vector3 side = Vector3.Cross(Vector3.up, dir);
        float span = Vector3.Distance(tsinelasPos, canPos);

        Vector3 targetCamPos = mid + side * Mathf.Max(3f, span * 0.9f + 2f) + Vector3.up * (1.5f + span * 0.25f);
        Quaternion targetCamRot = Quaternion.LookRotation(mid - targetCamPos);

        // 1. SMOOTH CAMERA MOVE mula sa pwesto ng player papunta sa tsinelas
        Camera activeCam = focusCamera != null ? focusCamera : mainCamera;
        Vector3 origMainPos = mainCamera != null ? mainCamera.transform.position : Vector3.zero;
        Quaternion origMainRot = mainCamera != null ? mainCamera.transform.rotation : Quaternion.identity;

        if (activeCam != null)
        {
            Vector3 startPos = mainCamera != null ? mainCamera.transform.position : activeCam.transform.position;
            Quaternion startRot = mainCamera != null ? mainCamera.transform.rotation : activeCam.transform.rotation;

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
                activeCam.transform.position = Vector3.Lerp(startPos, targetCamPos, smooth);
                activeCam.transform.rotation = Quaternion.Slerp(startRot, targetCamRot, smooth);
                yield return null;
            }

            activeCam.transform.position = targetCamPos;
            activeCam.transform.rotation = targetCamRot;
        }

        // 2. PAGKARATING NG CAMERA: Iguhit nang dahan-dahan ang linya mula tsinelas papunta sa lata
        Vector3 lineStart = tsinelasPos + Vector3.up * 0.05f;
        Vector3 lineEnd = canPos + Vector3.up * 0.05f;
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
            measureLine.SetPosition(1, Vector3.Lerp(lineStart, lineEnd, smooth));
            yield return null;
        }
        measureLine.SetPosition(1, lineEnd);

        // 3. IPAKITA ANG DISTANCE TEXT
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

        // 4. IBALIK ANG CAMERA AT ITAGO ANG SUKAT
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

    // Itinatago ang ibang UI at hinihinto ang tutorial habang may panel
    void EnterPanelMode()
    {
        panelDepth++;
        if (panelDepth > 1) return;

        if (hideWhilePanelOpen != null)
        {
            panelHiddenWasActive = new bool[hideWhilePanelOpen.Length];
            for (int i = 0; i < hideWhilePanelOpen.Length; i++)
            {
                if (hideWhilePanelOpen[i] == null) continue;
                panelHiddenWasActive[i] = hideWhilePanelOpen[i].activeSelf;
                hideWhilePanelOpen[i].SetActive(false);
            }
        }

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
        if (hideWhilePanelOpen != null && panelHiddenWasActive != null)
        {
            for (int i = 0; i < hideWhilePanelOpen.Length && i < panelHiddenWasActive.Length; i++)
            {
                if (hideWhilePanelOpen[i] != null) hideWhilePanelOpen[i].SetActive(panelHiddenWasActive[i]);
            }
        }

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