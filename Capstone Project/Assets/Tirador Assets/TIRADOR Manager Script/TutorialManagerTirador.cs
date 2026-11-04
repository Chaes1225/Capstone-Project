using System.Collections;
using UnityEngine;
using TMPro;

public class TutorialManagerTirador : MonoBehaviour
{
    [Header("Tutorial UI Panels")]
    public GameObject movementPanel;
    public GameObject pickupPanel;
    public GameObject shootingPanel;
    public GameObject destroyTargetsPanel;
    public TextMeshProUGUI destroyTargetsProgressText;
    public GameObject completionPanel;

    [Header("Player Component References")]
    public PlayerMovement playerMovement;
    public PlayerShoot playerShoot;
    public PlayerVision playerVision;

    [Header("Zone 1 Settings")]
    public GameObject zone1Holder;
    [SerializeField] private int zone1TargetGoal = 4;

    [HideInInspector] public bool isTutorialRunning = false;

    private Coroutine activeTutorialRoutine;

    private void Start()
    {
        HideAllPanels();
    }

    public void HideAllPanels()
    {
        if (movementPanel != null) movementPanel.SetActive(false);
        if (pickupPanel != null) pickupPanel.SetActive(false);
        if (shootingPanel != null) shootingPanel.SetActive(false);
        if (destroyTargetsPanel != null) destroyTargetsPanel.SetActive(false);
        if (completionPanel != null) completionPanel.SetActive(false);
    }

    public void StartTutorialSequence()
    {
        if (activeTutorialRoutine != null)
        {
            StopCoroutine(activeTutorialRoutine);
        }

        isTutorialRunning = true;
        activeTutorialRoutine = StartCoroutine(TutorialSequence());
    }

    private IEnumerator TutorialSequence()
    {
        // 1. Initial State
        if (playerShoot != null) playerShoot.enabled = false;
        if (playerVision != null) playerVision.enabled = false;
        if (zone1Holder != null) zone1Holder.SetActive(true);

        HideAllPanels();

        // 2. Movement Phase
        if (movementPanel != null) movementPanel.SetActive(true);
        yield return new WaitUntil(() =>
            Mathf.Abs(Input.GetAxisRaw("Horizontal")) > 0.15f ||
            Mathf.Abs(Input.GetAxisRaw("Vertical")) > 0.15f);

        yield return new WaitForSeconds(1.5f);

        // 3. Pickup Phase
        if (movementPanel != null) movementPanel.SetActive(false);
        if (pickupPanel != null) pickupPanel.SetActive(true);
        yield return new WaitUntil(() => playerShoot != null && playerShoot.ammoCount > 0);

        // 4. First Shot Instruction Phase
        if (pickupPanel != null) pickupPanel.SetActive(false);
        if (shootingPanel != null) shootingPanel.SetActive(true);
        if (playerShoot != null) playerShoot.enabled = true;

        yield return new WaitUntil(() => Input.GetMouseButtonUp(0));

        // 5. Destroy All Targets Phase
        if (shootingPanel != null) shootingPanel.SetActive(false);
        if (destroyTargetsPanel != null) destroyTargetsPanel.SetActive(true);

        int startingScore = GameManagerTirador.Instance != null ? GameManagerTirador.Instance.currentScore : 0;
        int currentDestroyed = 0;

        while (currentDestroyed < zone1TargetGoal)
        {
            int currentScore = GameManagerTirador.Instance != null ? GameManagerTirador.Instance.currentScore : 0;
            currentDestroyed = currentScore - startingScore;

            if (destroyTargetsProgressText != null)
            {
                destroyTargetsProgressText.text = $"Targets: {Mathf.Clamp(currentDestroyed, 0, zone1TargetGoal)} / {zone1TargetGoal}";
            }

            yield return null;
        }

        yield return new WaitForSeconds(0.4f);

        // 6. Completion Display (Ensure it fully clears before showing the win screen)
        if (destroyTargetsPanel != null) destroyTargetsPanel.SetActive(false);
        if (completionPanel != null) completionPanel.SetActive(true);
        if (playerVision != null) playerVision.enabled = true;

        // Display time for completion message
        yield return new WaitForSeconds(2.5f);

        // Turn OFF the completion panel first
        if (completionPanel != null) completionPanel.SetActive(false);

        isTutorialRunning = false;

        // Now trigger the win Polaroid panel
        if (GameManagerTirador.Instance != null)
        {
            GameManagerTirador.Instance.TriggerTutorialWin();
        }
    }
}