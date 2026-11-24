using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using TMPro;

// 2 Player Pass-and-Play: Pamano, Round, Turn, Puntos, at Panalo.
// Ginagamit ang mga level ng Solo mode.
public class TwoPlayerManager : MonoBehaviour
{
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
    public int pamanoLevelIndex = 0;       // Aling level ang gagamitin sa pamano (0 = Level 1)
    public float unitsToMeters = 1f;       // 1 unit sa Unity = ilang metro
    public float outOfCourtDistance = 99f; // Bilang kapag lumabas ang tsinelas sa court
    public float measureSeconds = 3.5f;    // Gaano katagal ipapakita ang sukat
    public string gameHubSceneName = "PLAZA HUB";

    [Header("Itatago habang 2P (hal. inventory, Quest button, Levels button)")]
    public GameObject[] hideIn2P;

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

    [Header("Sukat ng Pamano")]
    public TextMeshProUGUI measureLabel;   // Lalabas malapit sa linya
    public LineRenderer measureLine;       // Optional: kung blangko, gagawa ng kusa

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
    }

    // =====================================================
    //  PANGKALAHATANG DALOY
    // =====================================================

    IEnumerator MatchRoutine()
    {
        yield return PamanoRoutine();

        // PAUNAHAN: bawat player ay may sariling level. Unang makatapos hanggang sa huling level ang panalo.
        int goal = Mathf.Clamp(roundsToWin, 1, gameManager.levels.Length);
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
                yield return ShowTurnBanner("PAMANO", "PLAYER " + (p + 1) + "'S TURN \u2014 PASS THE CONTROLS");
                yield return WaitForThrow();

                // ISANG numero lang ang gagamitin sa lahat (linya, label, result panel)
                dist[p] = MeasureDistance(settledPos, out isOut[p]);

                yield return ShowMeasurement(p, dist[p], isOut[p], settledPos);
                player.ReturnTsinelasToHand();
            }

            // Tabla: ulitin ang pamano
            if (Mathf.Abs(dist[0] - dist[1]) < 0.005f)
            {
                //yield return ShowMessage("DRAW!", "ULIT ANG PAMANO");
                yield return ShowMessage("DRAW!", "TRY AGAIN");
                continue;
            }

            firstPlayer = dist[0] < dist[1] ? 0 : 1;
            yield return ShowPamanoResult(dist, isOut);
            break;
        }
    }

    // Isang lata lang ang nakatayo at hindi ito gagalaw o magbibigay ng puntos
    void PrepareSingleCan(int levelIdx)
    {
        levelIdx = Mathf.Clamp(levelIdx, 0, gameManager.levels.Length - 1);

        RestoreCans();
        gameManager.currentLevelIndex = levelIdx;
        gameManager.LoadLevel(levelIdx);

        LataDetector[] cans = gameManager.levels[levelIdx].GetComponentsInChildren<LataDetector>();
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

        // Linya mula tsinelas papunta sa lata
        if (measureLine == null) measureLine = CreateLine();
        measureLine.positionCount = 2;
        measureLine.SetPosition(0, tsinelasPos + Vector3.up * 0.05f);
        measureLine.SetPosition(1, canPos + Vector3.up * 0.05f);
        measureLine.enabled = true;

        // Ilipat ang camera sa malapit sa tsinelas
        Vector3 mid = (tsinelasPos + canPos) * 0.5f;
        Vector3 dir = tsinelasPos - canPos;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.01f) dir = Vector3.back;
        dir.Normalize();
        Vector3 side = Vector3.Cross(Vector3.up, dir);
        float span = Vector3.Distance(tsinelasPos, canPos);

        if (focusCamera != null)
        {
            focusCamera.transform.position = mid + side * Mathf.Max(3f, span * 0.9f + 2f) + Vector3.up * (1.5f + span * 0.25f);
            focusCamera.transform.LookAt(mid);
            if (mainCamera != null) mainCamera.enabled = false;
            focusCamera.enabled = true;
        }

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

            if (measureLabel != null && focusCamera != null)
            {
                Vector3 screen = focusCamera.WorldToScreenPoint(mid + Vector3.up * 0.6f);
                measureLabel.transform.position = screen;
            }
            yield return null;
        }

        // Ibalik ang camera
        if (measureLabel != null) measureLabel.gameObject.SetActive(false);
        measureLine.enabled = false;
        if (focusCamera != null) focusCamera.enabled = false;
        if (mainCamera != null) mainCamera.enabled = true;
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
            // gapText.text = "AGWAT: " + gap.ToString("0.00") + " m (" + (gap * 39.3701f).ToString("0.0") + " in)";
            gapText.text = "DISTANCE: " + gap.ToString("0.00") + " m (" + (gap * 39.3701f).ToString("0.0") + " in)";

        //if (firstPlayerText != null) firstPlayerText.text = "PLAYER " + (firstPlayer + 1) + " ANG UNA!";
        if (firstPlayerText != null) firstPlayerText.text = "PLAYER " + (firstPlayer + 1) + " First Shooter!";

        if (pamanoResultPanel != null)
        {
            pamanoResultPanel.SetActive(true);
            pamanoResultPanel.transform.SetAsLastSibling();
        }

        continuePressed = false;
        yield return new WaitUntil(() => continuePressed);

        if (pamanoResultPanel != null) pamanoResultPanel.SetActive(false);
    }

    // =====================================================
    //  ROUND AT TURN
    // =====================================================

    // Isang turn = isang attempt ng player sa KANYANG level (hanggang 3 tsinelas).
    // Kapag naubos ang lahat ng lata, aabante siya. Kapag hindi, uulitin niya ang level sa susunod niyang turn.
    IEnumerator TurnRoutine(int p)
    {
        int levelIdx = Mathf.Clamp(progress[p], 0, gameManager.levels.Length - 1);

        string headerText = string.IsNullOrEmpty(resultNote) ? ("LEVEL " + (levelIdx + 1)) : resultNote;
        string bodyText = "PLAYER " + (p + 1) + "'S TURN \u2014 PASS THE CONTROLS\nLEVEL " + (levelIdx + 1);

        currentPlayer = p;
        UpdateHud();
        yield return ShowTurnBanner(headerText, bodyText);
        resultNote = "";

        // Itayo ang lata ng level ng player na ito, may bagong random na hangin
        RestoreCans();
        gameManager.currentLevelIndex = levelIdx;
        gameManager.LoadLevel(levelIdx);
        player.ApplyTsinelasStats();

        cansInRound = gameManager.levels[levelIdx].GetComponentsInChildren<LataDetector>().Length;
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
           // resultNote = "PLAYER " + (p + 1) + " NATAPOS ANG LEVEL " + (levelIdx + 1) + "!";  
            resultNote = "PLAYER " + (p + 1) + " LEVEL COMPLETE " + (levelIdx + 1) + "!";  //LEGIT NA TO
        }
        else
        {
            resultNote = "PLAYER " + (p + 1) + " FAILED " + (levelIdx + 1);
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

    IEnumerator ShowTurnBanner(string header, string body)
    {
        player.inputLocked = true;

        if (turnHeaderText != null) turnHeaderText.text = header;
        if (turnBannerText != null) turnBannerText.text = body;
        if (turnBanner != null)
        {
            turnBanner.SetActive(true);
            turnBanner.transform.SetAsLastSibling();
        }

        continuePressed = false;
        yield return new WaitUntil(() => continuePressed);

        if (turnBanner != null) turnBanner.SetActive(false);
    }

    IEnumerator ShowMessage(string header, string body)
    {
        if (turnHeaderText != null) turnHeaderText.text = header;
        if (turnBannerText != null) turnBannerText.text = body;
        if (turnBanner != null)
        {
            turnBanner.SetActive(true);
            turnBanner.transform.SetAsLastSibling();
        }

        continuePressed = false;
        yield return new WaitUntil(() => continuePressed);

        if (turnBanner != null) turnBanner.SetActive(false);
    }

    void ShowWin(int winner)
    {
        player.inputLocked = true;

        int goal = Mathf.Clamp(roundsToWin, 1, gameManager.levels.Length);

        if (winText != null)
            winText.text = "PLAYER " + (winner + 1) + " WINS!";
        if (finalScoreText != null)
            finalScoreText.text = "FINAL SCORE\nP1: " + progress[0] + "/" + goal + " | P2: " + progress[1] + "/" + goal;

        if (winPanel != null)
        {
            winPanel.SetActive(true);
            winPanel.transform.SetAsLastSibling();
        }
    }

    void UpdateHud()
    {
        int goal = Mathf.Clamp(roundsToWin, 1, gameManager.levels.Length);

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
    //  MGA BUTTON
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