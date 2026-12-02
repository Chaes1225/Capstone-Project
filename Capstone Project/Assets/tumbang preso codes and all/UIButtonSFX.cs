using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Button))]
public class UIButtonSFX : MonoBehaviour
{
    public enum SfxType
    {
        NormalButton,
        InventoryTsinelasOnly,
        None
    }

    public SfxType sfxType = SfxType.NormalButton;

    void Awake()
    {
        Button btn = GetComponent<Button>();
        if (btn != null)
        {
            btn.onClick.AddListener(PlayAssignedSfx);
        }
    }

    void PlayAssignedSfx()
    {
        if (GameAudioManager.Instance == null) return;

        switch (sfxType)
        {
            case SfxType.NormalButton:
                GameAudioManager.Instance.PlayButtonClick();
                break;

            case SfxType.InventoryTsinelasOnly:
                GameAudioManager.Instance.PlayInventoryTsinelasSelect();
                break;

            case SfxType.None:
                break;
        }
    }
}