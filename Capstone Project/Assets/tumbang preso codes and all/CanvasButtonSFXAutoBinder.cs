using UnityEngine;
using UnityEngine.UI;

public class CanvasButtonSFXAutoBinder : MonoBehaviour
{
    [Tooltip("I-drag dito ang parent panel/container ng mga Tsinelas slot buttons sa Inventory.")]
    public Transform inventoryTsinelasContainer;

    void Awake()
    {
        Button[] allButtons = GetComponentsInChildren<Button>(true);

        for (int i = 0; i < allButtons.Length; i++)
        {
            Button btn = allButtons[i];
            if (btn == null) continue;

            // Kung may manual UIButtonSFX na nakakabit sa button na ito, huwag pakialaman
            if (btn.GetComponent<UIButtonSFX>() != null) continue;

            UIButtonSFX sfx = btn.gameObject.AddComponent<UIButtonSFX>();

            if (inventoryTsinelasContainer != null && btn.transform.IsChildOf(inventoryTsinelasContainer))
                sfx.sfxType = UIButtonSFX.SfxType.InventoryTsinelasOnly;
            else
                sfx.sfxType = UIButtonSFX.SfxType.NormalButton;
        }
    }
}