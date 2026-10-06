using System.Collections;
using UnityEngine;

public class TutorialManagerTirador : MonoBehaviour
{
    [Header("Tutorial UI Panels")]
    public GameObject movementPanel;
    public GameObject pickupPanel;
    public GameObject shootingPanel;
    public GameObject targetPanel;

    [Header("Player References")]
    [Tooltip("Drag the PLAYERHOLDER_Updated object here for all three slots")]
    public PlayerMovement playerMovement;
    public PlayerShoot playerShoot;
    public PlayerVision playerVision;

    [Header("Zone Containers")]
    public GameObject zone1Holder;
    public GameObject zone2Holder;
    private void Start()
    {
        // Hide all tutorial UI when the scene first loads so it doesn't overlap the menu
        if (movementPanel != null) movementPanel.SetActive(false);
        if (pickupPanel != null) pickupPanel.SetActive(false);
        if (shootingPanel != null) shootingPanel.SetActive(false);
        if (targetPanel != null) targetPanel.SetActive(false);
    }

    // The Game Manager will call this exact function when Level 1 is clicked
    public void StartTutorialSequence()
    {
        StartCoroutine(TutorialSequence());
    }

    private IEnumerator TutorialSequence()
    {
        // --- SETUP ---
        playerShoot.enabled = false;
        playerVision.enabled = false;

        // Ensure proper zone state at start
        if (zone1Holder != null) zone1Holder.SetActive(true);
        if (zone2Holder != null) zone2Holder.SetActive(false);

        // --- PHASE 1: MOVEMENT ---
        movementPanel.SetActive(true);
        pickupPanel.SetActive(false);
        shootingPanel.SetActive(false);
        if (targetPanel != null) targetPanel.SetActive(false);

        // Wait until WASD movement input
        yield return new WaitUntil(() => Mathf.Abs(Input.GetAxisRaw("Horizontal")) > 0.1f || Mathf.Abs(Input.GetAxisRaw("Vertical")) > 0.1f);
        yield return new WaitForSeconds(2f);

        // --- PHASE 2: AMMO PICKUP ---
        movementPanel.SetActive(false);
        pickupPanel.SetActive(true);

        // Wait until ammo is picked up
        yield return new WaitUntil(() => playerShoot.ammoCount > 0);

        // --- PHASE 3: SHOOTING & DESTROYING ZONE 1 TARGETS ---
        pickupPanel.SetActive(false);
        shootingPanel.SetActive(true);
        playerShoot.enabled = true;

        // Wait until the player shoots at least once to clear the instruction panel
        yield return new WaitUntil(() => Input.GetMouseButtonUp(0));
        shootingPanel.SetActive(false);

        // WAIT HERE until the player actually hits and destroys all 4 (or 5) Zone 1 targets
        // (Make sure currentScore is public or accessible via GameManagerTirador)
        int zone1TargetGoal = 4; // Set this to the exact number of targets placed in Zone 1
        yield return new WaitUntil(() => GameManagerTirador.Instance != null && GameManagerTirador.Instance.currentScore >= zone1TargetGoal);

        // --- PHASE 4: CONGRATULATIONS & VISION UNLOCK ---
        if (targetPanel != null) targetPanel.SetActive(true); // "Congratulations, you are ready! Head to the courtyard!"
        playerVision.enabled = true;

        yield return new WaitForSeconds(3.5f);
        if (targetPanel != null) targetPanel.SetActive(false);

        // --- TRANSITION TO ZONE 2 ---
        if (zone1Holder != null) zone1Holder.SetActive(false);
        if (zone2Holder != null) zone2Holder.SetActive(true);

        // Start the 90s countdown for Zone 2
        if (GameManagerTirador.Instance != null)
        {
            GameManagerTirador.Instance.StartFestivalTimer(90f);
        }
    }
}