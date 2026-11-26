using UnityEngine;
using TMPro;

public class JolenTutorialManager : MonoBehaviour
{
    public static JolenTutorialManager Instance { get; private set; }

    [Header("UI Elements")]
    [SerializeField] private GameObject tutorialCanvas;
    [SerializeField] private TextMeshProUGUI tutorialInstructionText;

    [Header("Tutorial Steps Messages")]
    [TextArea(2, 3)]
    [SerializeField]
    private string[] tutorialSteps = new string[]
    {
        "Step 1: Press and hold the Space bar to charge your shot.",
        "Step 2: Move the mouse left/right to aim, pull it toward you for power, W/S for angle, and A/D to curve.",
        "Step 3: Release the Space bar to launch the jolen!",
        "Step 4: Hold the Left Shift key to look over the circle, the ground and the wind.",
        "Step 5: Knock the jolens out of the circle! They go into your inventory. Scroll the mouse wheel to switch jolens."
    };

    private int currentStep = 0;
    private bool isTutorialCompleted = false;

    public int CurrentStep => currentStep;
    public bool IsTutorialCompleted => isTutorialCompleted;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    private void Start()
    {
        // Siguraduhing nakatago sa simula maliban na lang kung binuksan sa Level 1
        if (tutorialCanvas != null)
        {
            tutorialCanvas.SetActive(false);
        }
    }

    public void OpenTutorialPanel()
    {
        if (isTutorialCompleted) return;

        if (tutorialCanvas != null)
        {
            tutorialCanvas.SetActive(true);
            ShowStep(0);
        }
    }

    public void ShowStep(int stepIndex)
    {
        if (isTutorialCompleted) return;

        currentStep = stepIndex;
        if (tutorialInstructionText != null && stepIndex < tutorialSteps.Length)
        {
            tutorialInstructionText.text = tutorialSteps[stepIndex];
        }
    }

    public void TryAdvanceStep(int expectedStep)
    {
        if (isTutorialCompleted) return;

        if (currentStep == expectedStep)
        {
            currentStep++;
            if (currentStep < tutorialSteps.Length)
            {
                ShowStep(currentStep);
            }
            else
            {
                CompleteTutorial();
            }
        }
    }

    // Called when a jolen is knocked out of the circle during the tutorial
    public void NotifyTargetHitInTutorial()
    {
        if (isTutorialCompleted) return;

        // Kapag natamaan na ang huling target o umabot sa dulo, tapusin agad ang tutorial
        if (currentStep >= tutorialSteps.Length - 1)
        {
            CompleteTutorial();
        }
        else
        {
            // Kung may kulang pang step bago ang huling target, i-advance ito
            TryAdvanceStep(currentStep);
        }
    }

    public void CompleteTutorial()
    {
        if (isTutorialCompleted) return;
        isTutorialCompleted = true;

        // **Awtomatikong isinasara at pinapatay ang tutorial panel dito**
        if (tutorialCanvas != null)
        {
            tutorialCanvas.SetActive(false);
        }

        Debug.Log("Tutorial completed and panel closed successfully!");
    }
}