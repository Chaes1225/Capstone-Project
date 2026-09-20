using UnityEngine;
using TMPro;

public class RockItem : MonoBehaviour
{
    [Header("Rock Settings")]
    public float weightKg = 1.5f;
    public Sprite rockIcon2D;

    [Header("UI References")]
    public GameObject weightPanel; // Drag the Canvas GameObject here
    public TextMeshProUGUI weightText; // Drag the TMP text here

    void Start()
    {
        weightText.text = weightKg.ToString("F1") + " kg";
        weightPanel.SetActive(false); // Hide by default
    }

    public void ShowWeight()
    {
        weightPanel.SetActive(true);
    }

    public void HideWeight()
    {
        weightPanel.SetActive(false);
    }
}