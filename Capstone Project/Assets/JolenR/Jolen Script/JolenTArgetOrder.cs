using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

// Shows one icon per target jolen. Icons fade once that jolen has been knocked out of the circle.
public class JolenTargetOrderUI : MonoBehaviour
{
    [Header("UI References")]
    [Tooltip("Parent Transform sa UI (halimbawa: Panel na may Horizontal Layout Group)")]
    [SerializeField] private Transform iconContainer;

    [Tooltip("Prefab ng Icon na may UI Image at TextMeshProUGUI sa loob")]
    [SerializeField] private GameObject targetIconPrefab;

    [Header("Icon States")]
    [SerializeField] private float knockedOutAlpha = 0.3f;
    [SerializeField] private float knockedOutScale = 0.8f;
    [SerializeField] private float heavyScale = 1.15f;

    private readonly List<GameObject> spawnedIcons = new List<GameObject>();
    private readonly Dictionary<int, GameObject> iconByIndex = new Dictionary<int, GameObject>();
    private readonly Dictionary<int, bool> heavyByIndex = new Dictionary<int, bool>();

    public void SetupJolenDisplay(List<TargetJolen> jolens)
    {
        ClearIcons();

        if (targetIconPrefab == null || iconContainer == null || jolens == null) return;

        foreach (TargetJolen jolen in jolens)
        {
            if (jolen == null) continue;

            GameObject iconObj = Instantiate(targetIconPrefab, iconContainer);
            spawnedIcons.Add(iconObj);

            int index = jolen.targetIndex;
            bool isHeavy = jolen.WeightClass == JolenWeightClass.Heavy;

            iconByIndex[index] = iconObj;
            heavyByIndex[index] = isHeavy;

            Image img = iconObj.GetComponent<Image>();
            TextMeshProUGUI txt = iconObj.GetComponentInChildren<TextMeshProUGUI>();

            if (txt != null) txt.text = isHeavy ? $"#{index} H" : $"#{index}";
            if (img != null) img.color = jolen.BaseColor;

            SetIconState(iconObj, false, isHeavy);
        }
    }

    public void MarkKnockedOut(int targetIndex)
    {
        if (!iconByIndex.TryGetValue(targetIndex, out GameObject iconObj) || iconObj == null) return;

        bool isHeavy = heavyByIndex.TryGetValue(targetIndex, out bool heavy) && heavy;
        SetIconState(iconObj, true, isHeavy);
    }

    private void SetIconState(GameObject iconObj, bool knockedOut, bool isHeavy)
    {
        CanvasGroup cg = iconObj.GetComponent<CanvasGroup>();
        if (cg == null) cg = iconObj.AddComponent<CanvasGroup>();

        if (knockedOut)
        {
            cg.alpha = knockedOutAlpha;
            iconObj.transform.localScale = Vector3.one * knockedOutScale;
        }
        else
        {
            cg.alpha = 1f;
            iconObj.transform.localScale = Vector3.one * (isHeavy ? heavyScale : 1f);
        }
    }

    public void ClearIcons()
    {
        foreach (var icon in spawnedIcons)
        {
            if (icon != null) Destroy(icon);
        }
        spawnedIcons.Clear();
        iconByIndex.Clear();
        heavyByIndex.Clear();
    }
}
