using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class JolenTargetOrderUI : MonoBehaviour
{
    [Header("UI References")]
    [Tooltip("Parent Transform sa UI (halimbawa: Panel na may Horizontal Layout Group)")]
    [SerializeField] private Transform iconContainer;

    [Tooltip("Prefab ng Icon na may UI Image at TextMeshProUGUI sa loob")]
    [SerializeField] private GameObject targetIconPrefab;

    private List<GameObject> spawnedIcons = new List<GameObject>();

    public void SetupOrderDisplay(int totalTargets, Color[] targetColors)
    {
        ClearIcons();

        for (int i = 0; i < totalTargets; i++)
        {
            if (targetIconPrefab == null || iconContainer == null) return;

            GameObject iconObj = Instantiate(targetIconPrefab, iconContainer);
            spawnedIcons.Add(iconObj);

            Image img = iconObj.GetComponent<Image>();
            TextMeshProUGUI txt = iconObj.GetComponentInChildren<TextMeshProUGUI>();

            int targetNum = i + 1;
            if (txt != null) txt.text = $"#{targetNum}";

            // Lalagyan ng kulay mula sa targetColors array na ipinasa ng TargetSpawner
            if (img != null && targetColors != null && i < targetColors.Length)
            {
                img.color = targetColors[i];
            }
        }

        UpdateActiveHighlight(1);
    }

    public void UpdateActiveHighlight(int currentRequiredIndex)
    {
        for (int i = 0; i < spawnedIcons.Count; i++)
        {
            int targetNum = i + 1;
            CanvasGroup cg = spawnedIcons[i].GetComponent<CanvasGroup>();
            if (cg == null) cg = spawnedIcons[i].AddComponent<CanvasGroup>();

            if (targetNum < currentRequiredIndex)
            {
                // NA-HIT NA TARGET: Mag-fe-fade at lalagyan ng maliit na scale
                cg.alpha = 0.25f;
                spawnedIcons[i].transform.localScale = Vector3.one * 0.8f;
            }
            else if (targetNum == currentRequiredIndex)
            {
                // KASALUKUYANG DAPAT TATARGETIN: Maliwanag at may kaunting laki
                cg.alpha = 1.0f;
                spawnedIcons[i].transform.localScale = Vector3.one * 1.25f;
            }
            else
            {
                // SUSUNOD NA TARGETS: Normal na lakas ng kulay
                cg.alpha = 0.6f;
                spawnedIcons[i].transform.localScale = Vector3.one;
            }
        }
    }

    public void ClearIcons()
    {
        foreach (var icon in spawnedIcons)
        {
            if (icon != null) Destroy(icon);
        }
        spawnedIcons.Clear();
    }
}