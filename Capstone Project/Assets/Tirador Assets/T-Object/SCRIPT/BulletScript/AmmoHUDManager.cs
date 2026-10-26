using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;

public class AmmoHUDManager : MonoBehaviour
{
    public static AmmoHUDManager Instance;

    [Header("HUD Setup")]
    [Tooltip("Drag the HUD Panel here (the one with the Horizontal Layout Group)")]
    public Transform hudPanelContainer;

    [Tooltip("Drag your new AmmoIconPrefab from the Project folder here")]
    public GameObject ammoIconPrefab;

    // This list keeps track of all the UI icons currently on screen
    private List<GameObject> spawnedIcons = new List<GameObject>();

    void Awake()
    {
        if (Instance == null) Instance = this;
        else Destroy(gameObject);
    }

    // Called when the player picks up a rock
    public void AddAmmoIcon(Sprite rockSprite)
    {
        // 1. Spawn a new icon UI element inside the HUD Panel container
        GameObject newIcon = Instantiate(ammoIconPrefab, hudPanelContainer);

        // 2. Change its picture to match the rock we just picked up
        Image iconImage = newIcon.GetComponent<Image>();
        if (iconImage != null)
        {
            iconImage.sprite = rockSprite;
        }

        // 3. Add it to our list so we remember it is there
        spawnedIcons.Add(newIcon);
    }

    // Called when the player fires the slingshot
    public void RemoveAmmoIcon()
    {
        if (spawnedIcons.Count > 0)
        {
            // Remove the first icon in the list (index 0)
            GameObject iconToRemove = spawnedIcons[0];
            spawnedIcons.RemoveAt(0);
            Destroy(iconToRemove);
        }
    }
}