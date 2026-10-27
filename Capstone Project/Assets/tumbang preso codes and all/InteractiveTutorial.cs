using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections;

public class InteractiveTutorial : MonoBehaviour
{
    [Header("Connections")]
    public GameManager gameManager;
    public GameObject tutorialPanel;
    public PlayerThrow playerThrowScript;
    public TextMeshProUGUI countdownText;
    // IMPORTANT: Dapat HINDI child ng tutorialPanel si countdownText.
    // Kailangan sibling lang sila (parehong direkta sa ilalim ng Canvas).

    [Header("Panel Canvas Group")]
    public CanvasGroup tutorialPanelCanvasGroup;
    // I-add ang "Canvas Group" component DIRETSO sa TutorialPanel GameObject
    // mismo (yung parehong object na naka-assign sa "tutorialPanel" field sa taas),
    // tapos i-drag yun dito. Ito ang gagamitin para itago ang VISUALS lang
    // ng panel (background box) nang hindi pinapatay ang buong GameObject.

    [Header("Tutorial Steps (UI Objects)")]
    public GameObject[] tutorialSteps;

    private int currentStep = 0;
    private bool tutorialComplete = false;
    private float holdTimer = 0f;
    private bool isCountingDown = false;

    void Start()
    {
        // Auto-find Tutorial Panel
        if (tutorialPanel == null &&
            tutorialSteps.Length > 0 &&
            tutorialSteps[0] != null)
        {
            tutorialPanel = tutorialSteps[0].transform.parent.gameObject;
        }

        // Hide countdown text at start
        if (countdownText != null)
        {
            countdownText.gameObject.SetActive(false);
        }

        // Hide all tutorial steps
        foreach (GameObject step in tutorialSteps)
        {
            if (step != null)
            {
                step.SetActive(false);
            }
        }

        // Siguraduhing visible ang panel visuals sa simula
        SetPanelVisualsVisible(true);
    }

    void Update()
    {
        // ==========================================
        // CHECK LEVEL / TUTORIAL COMPLETE
        // ==========================================

        if (gameManager == null ||
            gameManager.currentLevelIndex != 0 ||
            tutorialComplete)
        {
            UnlockAllControls();

            if (tutorialPanel != null)
            {
                tutorialPanel.SetActive(false);
            }

            return;
        }

        // ==========================================
        // COUNTDOWN
        // ==========================================

        if (isCountingDown)
        {
            // Lock controls during countdown
            LockAllControls();

            // Naka-on pa rin ang TutorialPanel GameObject dito (kailangan,
            // para hindi mamatay ang coroutine), pero naka-hide na ang
            // visuals niya gamit ang CanvasGroup (ginawa sa coroutine).

            return;
        }

        // ==========================================
        // STEP 4 - FINAL THROW
        // ==========================================

        if (currentStep == 4)
        {
            // Hide tutorial panel completely (safe na dito dahil
            // wala nang tumatakbong coroutine na naka-attach dito)
            if (tutorialPanel != null)
            {
                tutorialPanel.SetActive(false);
            }

            // Unlock all controls
            UnlockAllControls();

            // Detect final throw
            if (Input.GetKeyUp(KeyCode.Space))
            {
                tutorialComplete = true;

                if (tutorialPanel != null)
                {
                    tutorialPanel.SetActive(false);
                }
            }

            return;
        }

        // ==========================================
        // SHOW TUTORIAL PANEL
        // ==========================================

        if (tutorialPanel != null &&
            !tutorialPanel.activeSelf)
        {
            tutorialPanel.SetActive(true);
            SetPanelVisualsVisible(true);
        }

        // ==========================================
        // SHOW CURRENT STEP
        // ==========================================

        if (currentStep < tutorialSteps.Length &&
            tutorialSteps[currentStep] != null &&
            !tutorialSteps[currentStep].activeSelf)
        {
            tutorialSteps[currentStep].SetActive(true);
        }

        // Lock everything first
        LockAllControls();

        // ==========================================
        // TUTORIAL STEPS
        // ==========================================

        switch (currentStep)
        {
            // ======================================
            // STEP 0
            // A / D - AIMING
            // ======================================

            case 0:

                if (playerThrowScript != null)
                {
                    playerThrowScript.allowA = true;
                    playerThrowScript.allowD = true;
                }

                if (Input.GetKey(KeyCode.A) ||
                    Input.GetKey(KeyCode.D))
                {
                    holdTimer += Time.deltaTime;

                    if (holdTimer >= 1f)
                    {
                        NextStep();
                    }
                }

                break;


            // ======================================
            // STEP 1
            // SPACE - CHARGING
            // ======================================

            case 1:

                if (playerThrowScript != null)
                {
                    playerThrowScript.allowA = true;
                    playerThrowScript.allowD = true;
                    playerThrowScript.allowCharge = true;
                }

                if (Input.GetKey(KeyCode.Space))
                {
                    holdTimer += Time.deltaTime;

                    if (holdTimer >= 1f)
                    {
                        NextStep();
                    }
                }

                break;


            // ======================================
            // STEP 2
            // W / S - ANGLE
            // ======================================

            case 2:

                if (playerThrowScript != null)
                {
                    playerThrowScript.allowA = true;
                    playerThrowScript.allowD = true;
                    playerThrowScript.allowW = true;
                    playerThrowScript.allowS = true;
                    playerThrowScript.allowCharge = true;
                }

                if (Input.GetKey(KeyCode.W) ||
                    Input.GetKey(KeyCode.S))
                {
                    holdTimer += Time.deltaTime;

                    if (holdTimer >= 2f)
                    {
                        NextStep();
                    }
                }

                break;


            // ======================================
            // STEP 3
            // ENTER - START COUNTDOWN
            // ======================================

            case 3:

                if (playerThrowScript != null)
                {
                    playerThrowScript.allowA = true;
                    playerThrowScript.allowD = true;
                    playerThrowScript.allowW = true;
                    playerThrowScript.allowS = true;
                    playerThrowScript.allowCharge = true;
                }

                if (Input.GetKeyDown(KeyCode.Return) ||
                    Input.GetKeyDown(KeyCode.KeypadEnter))
                {
                    StartCoroutine(StartCountdownRoutine());
                }

                break;
        }
    }


    // ==========================================
    // COUNTDOWN ROUTINE
    // ==========================================

    IEnumerator StartCountdownRoutine()
    {
        isCountingDown = true;

        // ------------------------------------------
        // Hide all tutorial steps (text content)
        // ------------------------------------------

        foreach (GameObject step in tutorialSteps)
        {
            if (step != null)
            {
                step.SetActive(false);
            }
        }

        // ------------------------------------------
        // ITAGO ang VISUALS lang ng panel (CanvasGroup
        // alpha = 0), HINDI ang buong GameObject.
        // Dahil dito, hindi mamamatay ang coroutine na ito
        // kahit saan pa naka-attach ang script na ito.
        // ------------------------------------------

        SetPanelVisualsVisible(false);

        // ------------------------------------------
        // COUNTDOWN
        // ------------------------------------------

        if (countdownText != null)
        {
            countdownText.gameObject.SetActive(true);

            // 3
            countdownText.text = "3";
            yield return new WaitForSecondsRealtime(1f);

            // 2
            countdownText.text = "2";
            yield return new WaitForSecondsRealtime(1f);

            // 1
            countdownText.text = "1";
            yield return new WaitForSecondsRealtime(1f);

            // GO
            countdownText.text = "GO!";
            yield return new WaitForSecondsRealtime(1f);

            // Hide countdown
            countdownText.gameObject.SetActive(false);
        }
        else
        {
            // Fallback
            yield return new WaitForSecondsRealtime(4f);
        }

        // ------------------------------------------
        // COUNTDOWN FINISHED
        // ------------------------------------------

        currentStep = 4;

        holdTimer = 0f;

        isCountingDown = false;

        // Ibalik ang visuals (para kung gamitin ulit ang
        // panel sa hinaharap, hindi na naka-invisible)
        SetPanelVisualsVisible(true);

        // Ang aktwal na pag-SetActive(false) ng buong
        // TutorialPanel ay gagawin na lang sa Update(),
        // sa STEP 4 block, sa susunod na frame - ligtas na
        // dahil tapos na ang coroutine na ito nang oras na iyon.

        // ------------------------------------------
        // Unlock player controls
        // ------------------------------------------

        UnlockAllControls();
    }


    // ==========================================
    // HELPER: I-toggle ang visuals ng panel
    // gamit ang CanvasGroup (hindi SetActive)
    // ==========================================

    void SetPanelVisualsVisible(bool visible)
    {
        if (tutorialPanelCanvasGroup != null)
        {
            tutorialPanelCanvasGroup.alpha = visible ? 1f : 0f;
            tutorialPanelCanvasGroup.interactable = visible;
            tutorialPanelCanvasGroup.blocksRaycasts = visible;
        }
    }


    // ==========================================
    // NEXT STEP
    // ==========================================

    void NextStep()
    {
        // Hide current step
        if (currentStep < tutorialSteps.Length &&
            tutorialSteps[currentStep] != null)
        {
            tutorialSteps[currentStep].SetActive(false);
        }

        // Go to next step
        currentStep++;

        // Reset timer
        holdTimer = 0f;

        // ------------------------------------------
        // STEP 4 = FINAL THROW
        // ------------------------------------------

        if (currentStep == 4)
        {
            if (tutorialPanel != null)
            {
                tutorialPanel.SetActive(false);
            }

            UnlockAllControls();

            return;
        }

        // ------------------------------------------
        // TUTORIAL FINISHED
        // ------------------------------------------

        if (currentStep >= 5 ||
            currentStep >= tutorialSteps.Length)
        {
            tutorialComplete = true;

            UnlockAllControls();

            if (tutorialPanel != null)
            {
                tutorialPanel.SetActive(false);
            }
        }
    }


    // ==========================================
    // LOCK CONTROLS
    // ==========================================

    void LockAllControls()
    {
        if (playerThrowScript != null)
        {
            playerThrowScript.allowA = false;
            playerThrowScript.allowD = false;
            playerThrowScript.allowW = false;
            playerThrowScript.allowS = false;
            playerThrowScript.allowCharge = false;
            playerThrowScript.allowThrow = false;
        }
    }


    // ==========================================
    // UNLOCK CONTROLS
    // ==========================================

    void UnlockAllControls()
    {
        if (playerThrowScript != null)
        {
            playerThrowScript.allowA = true;
            playerThrowScript.allowD = true;
            playerThrowScript.allowW = true;
            playerThrowScript.allowS = true;
            playerThrowScript.allowCharge = true;
            playerThrowScript.allowThrow = true;
        }
    }
}