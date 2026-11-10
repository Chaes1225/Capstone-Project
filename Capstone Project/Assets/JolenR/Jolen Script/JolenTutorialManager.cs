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
        "Hakbang 1: Pindutin at i-hold ang Space bar para mag-charge ng lakas ng tira.",
        "Hakbang 2: Gamitin ang A/D o Mouse para i-adjust ang iyong aim at curve.",
        "Hakbang 3: Bitawan ang Space bar para paliparin ang jolen!",
        "Hakbang 4: Patumbahin ang mga target ayon sa tamang pagkakasunod-sunod ng kulay!"
    };

    private int currentStep = 0;
    private bool isTutorialCompleted = false;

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
        // I-set muna sa false sa simula para hindi sumabay sa Level Select menu
        if (tutorialCanvas != null)
        {
            tutorialCanvas.SetActive(false);
        }
    }

    // Tawagin ito kapag pinindot ang Tutorial button o nag-start ang Tutorial level
    public void OpenTutorialPanel()
    {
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

    public void NextStep()
    {
        if (isTutorialCompleted) return;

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

    public void CompleteTutorial()
    {
        isTutorialCompleted = true;
        if (tutorialCanvas != null)
        {
            tutorialCanvas.SetActive(false);
        }
    }
}