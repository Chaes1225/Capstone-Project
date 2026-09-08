using UnityEngine;
using UnityEngine.UI; // Required for Image

public class AmmoHUDManager : MonoBehaviour
{
    public static AmmoHUDManager Instance;

    [Header("HUD References")]
    [Tooltip("Drag the AmmoHUD_Panel here")]
    public GameObject ammoHUDPanel;

    [Tooltip("Drag the new AmmoIcon (UI Image) here")]
    public Image ammoIcon;

    void Awake()
    {
        if (Instance == null) Instance = this;
        else Destroy(gameObject);
    }

    void Start()
    {
        ClearAmmoHUD();
    }

    // Call this when picking up a rock, passing in the rock's 2D image
    public void SetAmmoHUD(Sprite rockSprite)
    {
        ammoHUDPanel.SetActive(true);
        ammoIcon.sprite = rockSprite;
    }

    // Call this when firing the rock
    public void ClearAmmoHUD()
    {
        ammoHUDPanel.SetActive(false);
        ammoIcon.sprite = null;
    }
}