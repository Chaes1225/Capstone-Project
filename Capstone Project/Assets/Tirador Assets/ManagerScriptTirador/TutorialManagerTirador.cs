using System.Collections;
using UnityEngine;

public class TutorialManager : MonoBehaviour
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
        // Lock the player out of shooting and vision mechanics initially
        playerShoot.enabled = false;
        playerVision.enabled = false;

        // --- PHASE 1: MOVEMENT ---
        movementPanel.SetActive(true);
        pickupPanel.SetActive(false);
        shootingPanel.SetActive(false);
        if (targetPanel != null) targetPanel.SetActive(false);

        // Wait until the player presses W, A, S, or D
        yield return new WaitUntil(() => Mathf.Abs(Input.GetAxisRaw("Horizontal")) > 0.1f || Mathf.Abs(Input.GetAxisRaw("Vertical")) > 0.1f);

        // Let them run around for 2 seconds to get the feel of it
        yield return new WaitForSeconds(2f);

        // --- PHASE 2: AMMO PICKUP ---
        movementPanel.SetActive(false);
        pickupPanel.SetActive(true);

        // Pause the tutorial here until the ammo count goes up
        yield return new WaitUntil(() => playerShoot.ammoCount > 0);

        // --- PHASE 3: SHOOTING ---
        pickupPanel.SetActive(false);
        shootingPanel.SetActive(true);

        // Unlock the shooting script so they can actually fire
        playerShoot.enabled = true;

        // Wait until they click and release the left mouse button
        yield return new WaitUntil(() => Input.GetMouseButtonUp(0));

        // --- PHASE 4: THE FINAL GOAL ---
        shootingPanel.SetActive(false);

        // Show the final congratulatory instruction
        if (targetPanel != null) targetPanel.SetActive(true);

        // Unlock the vision mechanic for normal gameplay
        playerVision.enabled = true;

        // Leave the final message up for 4 seconds so they can read it, then hide it
        yield return new WaitForSeconds(4f);
        if (targetPanel != null) targetPanel.SetActive(false);
    }
}