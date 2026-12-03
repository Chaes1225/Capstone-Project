using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Gives YOUR OWN settings panel its function. You design the panel in Unity (any look you like),
/// then drag its parts into the slots below. This script handles the saving, the volume and the opening/closing.
///
/// HOW TO USE
///  1. Build your settings panel in the scene (Panel, two Sliders, Texts, a Button or two).
///  2. Add this component to an object that is ALWAYS ACTIVE (the Canvas is a good choice, NOT the panel itself,
///     because the panel starts hidden).
///  3. Drag the parts into the slots. Every slot is optional: leave empty what your panel does not have.
///  4. Open buttons: drag your Settings button(s) into "Open Buttons". If you leave it empty, any button labelled
///     SETTINGS / OPTION(S) in this scene opens the panel (PauseOptionsMenu does that for you).
///
/// Use it once per scene that has a settings panel. Volumes are shared by every scene.
/// </summary>
public class SettingsPanelBinder : MonoBehaviour
{
    public const string MasterKey = "TiradorMasterVolume";
    public const string MusicKey = "TiradorMusicVolume";

    [Header("The panel")]
    [Tooltip("The panel that opens and closes. It can start hidden.")]
    public GameObject panel;
    [Tooltip("Hide the panel when the scene starts.")]
    public bool hideOnStart = true;

    [Header("Master volume (all game sound)")]
    public Slider masterSlider;
    public TMP_Text masterValueText;

    [Header("Music volume")]
    public Slider musicSlider;
    public TMP_Text musicValueText;

    [Header("Sound effects volume (shots, hits, pickups)")]
    public Slider sfxSlider;
    public TMP_Text sfxValueText;

    [Header("Fullscreen (optional)")]
    public Button fullscreenButton;
    [Tooltip("Text that shows FULLSCREEN: ON / OFF. Optional.")]
    public TMP_Text fullscreenLabel;

    [Header("Buttons")]
    [Tooltip("Closes the panel.")]
    public Button closeButton;
    [Tooltip("Buttons that open the panel. Leave empty to let PauseOptionsMenu use the SETTINGS button.")]
    public Button[] openButtons;

    [Header("While the settings panel is open")]
    [Tooltip("Panels to hide while settings is open and show again when it closes (for example the pause panel in other scenes). In Tirador the pause panel is handled automatically.")]
    public GameObject[] hideWhileOpen;

    [Tooltip("Layer order of the settings panel. Keep it higher than the pause menu (600). Default 700.")]
    public int panelSortingOrder = 700;

    private static SettingsPanelBinder openInstance;
    private readonly System.Collections.Generic.List<GameObject> hiddenByUs = new System.Collections.Generic.List<GameObject>();
    private bool pauseMenuHidden;

    /// <summary>True while a settings panel is open.</summary>
    public static bool IsAnyOpen => openInstance != null && openInstance.panel != null && openInstance.panel.activeSelf;

    /// <summary>Closes the open settings panel (and gives back the panel that was behind it).</summary>
    public static void CloseOpen()
    {
        if (openInstance != null) openInstance.Close();
    }

    private void Awake()
    {
        float master = PlayerPrefs.GetFloat(MasterKey, 1f);
        float music = PlayerPrefs.GetFloat(MusicKey, 1f);

        if (masterSlider != null)
        {
            masterSlider.minValue = 0f;
            masterSlider.maxValue = 1f;
            masterSlider.SetValueWithoutNotify(master);
            masterSlider.onValueChanged.AddListener(SetMasterVolume);
        }
        ShowValue(masterValueText, master);

        if (musicSlider != null)
        {
            musicSlider.minValue = 0f;
            musicSlider.maxValue = 1f;
            musicSlider.SetValueWithoutNotify(music);
            musicSlider.onValueChanged.AddListener(SetMusicVolume);
        }
        ShowValue(musicValueText, music);

        float sfx = TiradorSfx.SfxVolume;
        if (sfxSlider != null)
        {
            sfxSlider.minValue = 0f;
            sfxSlider.maxValue = 1f;
            sfxSlider.SetValueWithoutNotify(sfx);
            sfxSlider.onValueChanged.AddListener(SetSfxVolume);
        }
        ShowValue(sfxValueText, sfx);

        if (fullscreenButton != null) fullscreenButton.onClick.AddListener(ToggleFullscreen);
        UpdateFullscreenLabel();

        if (closeButton != null) closeButton.onClick.AddListener(Close);

        if (openButtons != null)
        {
            for (int i = 0; i < openButtons.Length; i++)
            {
                if (openButtons[i] != null) openButtons[i].onClick.AddListener(Open);
            }
        }

        if (hideOnStart && panel != null) panel.SetActive(false);
    }

    // ---------- Public functions: you can also hook these up yourself in a Button's On Click ----------

    public void Open()
    {
        if (panel == null)
        {
            Debug.LogWarning("[SettingsPanelBinder] The Panel slot is empty, so SETTINGS has nothing to open. Drag your settings panel into 'Panel', or delete this component to use the built-in page.", this);
            return;
        }

        // Only settings on screen: hide what is behind it
        HideBehind();

        UIManagerTirador.LiftAboveEverything(panel, panelSortingOrder);   // above the pause menu and the tutorial layers
        panel.SetActive(true);
        panel.transform.SetAsLastSibling();
        openInstance = this;
    }

    public void Close()
    {
        PlayerPrefs.Save();
        if (panel != null) panel.SetActive(false);
        if (openInstance == this) openInstance = null;

        // Give back the panel that was behind it (the pause menu)
        RestoreBehind();
    }

    private void HideBehind()
    {
        RestoreBehind();

        // The Tirador pause panel, unless the settings panel is inside it
        if (UIManagerTirador.Instance != null && UIManagerTirador.Instance.IsPauseMenuActive())
        {
            GameObject pause = UIManagerTirador.Instance.PausePanelObject;
            if (pause != null && !panel.transform.IsChildOf(pause.transform))
            {
                UIManagerTirador.Instance.SetPauseMenuActive(false);
                pauseMenuHidden = true;
            }
        }

        if (hideWhileOpen == null) return;
        for (int i = 0; i < hideWhileOpen.Length; i++)
        {
            GameObject g = hideWhileOpen[i];
            if (g == null || !g.activeSelf || g == panel || panel.transform.IsChildOf(g.transform)) continue;
            g.SetActive(false);
            hiddenByUs.Add(g);
        }
    }

    private void RestoreBehind()
    {
        if (pauseMenuHidden)
        {
            pauseMenuHidden = false;
            if (UIManagerTirador.Instance != null) UIManagerTirador.Instance.SetPauseMenuActive(true);
        }
        for (int i = 0; i < hiddenByUs.Count; i++)
        {
            if (hiddenByUs[i] != null) hiddenByUs[i].SetActive(true);
        }
        hiddenByUs.Clear();
    }

    public void SetMasterVolume(float value)
    {
        value = Mathf.Clamp01(value);
        AudioListener.volume = value;
        PlayerPrefs.SetFloat(MasterKey, value);
        ShowValue(masterValueText, value);
    }

    public void SetMusicVolume(float value)
    {
        value = Mathf.Clamp01(value);
        MusicManager.SetVolume(value);
        PlayerPrefs.SetFloat(MusicKey, value);
        ShowValue(musicValueText, value);
    }

    public void SetSfxVolume(float value)
    {
        value = Mathf.Clamp01(value);
        TiradorSfx.SetSfxVolume(value);
        ShowValue(sfxValueText, value);
    }

    public void ToggleFullscreen()
    {
        bool next = !Screen.fullScreen;
        Screen.fullScreen = next;
        UpdateFullscreenLabel(next);
    }

    private void UpdateFullscreenLabel()
    {
        UpdateFullscreenLabel(Screen.fullScreen);
    }

    private void UpdateFullscreenLabel(bool on)
    {
        if (fullscreenLabel != null) fullscreenLabel.text = on ? "FULLSCREEN: ON" : "FULLSCREEN: OFF";
    }

    private static void ShowValue(TMP_Text text, float value)
    {
        if (text != null) text.text = Mathf.RoundToInt(value * 100f) + "%";
    }
}