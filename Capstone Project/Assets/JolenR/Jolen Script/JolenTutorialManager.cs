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

    public int CurrentStep => currentStep;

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
        if (tutorialCanvas != null)
        {
            tutorialCanvas.SetActive(false);
        }
    }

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
                // Huwag munang i-complete dito kung naghihintay pa sa Hakbang 4 (target shooting)
                // Hahayaan nating ang pagtama sa target ang magtatapos nito.
            }
        }
    }

    // Tawagin ito mula sa JolenGameManager o Target kapag natapos o natamaan na ang tamang target sa Hakbang 4
    public void NotifyTargetHitInTutorial()
    {
        if (isTutorialCompleted) return;

        if (currentStep >= tutorialSteps.Length - 1)
        {
            CompleteTutorial();
        }
    }

    public void CompleteTutorial()
    {
        if (isTutorialCompleted) return;
        isTutorialCompleted = true;

        if (tutorialCanvas != null)
        {
            tutorialCanvas.SetActive(false); // Kusang mawawala ang panel kapag tapos na
        }

        Debug.Log("Tapos na ang buong tutorial!");
    }
}