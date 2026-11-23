using UnityEngine;
using TMPro;

public class RockItem : MonoBehaviour
{
    [Header("Rock Settings")]
    [Tooltip("Only used when this rock has no Ammo Type on its AmmoPickup. Normally the weight comes from the Ammo Type's Mass automatically.")]
    public float weightKg = 1.5f;
    public Sprite rockIcon2D;

    [Header("UI References")]
    public GameObject weightPanel; // Drag the Canvas GameObject here
    public TextMeshProUGUI weightText; // Drag the TMP text here

    private AmmoPickup pickup;

    /// <summary>The real weight: the Mass of the Ammo Type on the AmmoPickup, so this label can never be out of date.</summary>
    public float Weight
    {
        get
        {
            FindPickup();
            if (pickup != null && pickup.ammoType != null) return pickup.ammoType.mass;
            return weightKg;
        }
    }

    private void FindPickup()
    {
        if (pickup != null) return;
        pickup = GetComponent<AmmoPickup>();
        if (pickup == null) pickup = GetComponentInParent<AmmoPickup>();
        if (pickup == null) pickup = GetComponentInChildren<AmmoPickup>();
    }

    void Start()
    {
        RefreshText();
        if (weightPanel != null) weightPanel.SetActive(false); // Hide by default
    }

    private void RefreshText()
    {
        if (weightText != null) weightText.text = Weight.ToString("F1") + " kg";
    }

    public void ShowWeight()
    {
        RefreshText(); // re-read the mass every time, so changing the data is picked up right away
        if (weightPanel != null) weightPanel.SetActive(true);
    }

    public void HideWeight()
    {
        if (weightPanel != null) weightPanel.SetActive(false);
    }

    // Keeps the number you see in the Inspector in step with the Ammo Type, even though it is not used while an Ammo Type exists.
    private void OnValidate()
    {
        FindPickup();
        if (pickup != null && pickup.ammoType != null) weightKg = pickup.ammoType.mass;
    }
}