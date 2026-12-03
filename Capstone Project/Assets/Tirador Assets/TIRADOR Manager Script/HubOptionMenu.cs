using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Controls the OPTION board in the Plaza Hub.
///   ESC             : opens / closes the board (and closes the settings panel first if it is open)
///   CHARACTER SELECT: goes back to the main scene, straight to the character selection screen
///   QUIT GAME       : closes the game (Application.Quit)
///   SETTINGS        : opens your settings panel (done by SettingsPanelBinder, nothing to do here)
///
/// SETUP: add this component to the Canvas (an object that is always active). If your board object is named
/// "OptionPanel" and its buttons say CHARACTER SELECT / QUIT GAME, everything is found for you. Otherwise drag them in.
/// </summary>
public class HubOptionMenu : MonoBehaviour
{
    [Header("The option board")]
    [Tooltip("The board with the CHARACTER SELECT / SETTINGS / QUIT GAME buttons. Empty = the object named 'OptionPanel'.")]
    [SerializeField] private GameObject optionPanel;
    [SerializeField] private KeyCode toggleKey = KeyCode.Escape;
    [Tooltip("Hide the board when the scene starts.")]
    [SerializeField] private bool hideOnStart = true;

    [Header("Buttons (empty = found by their text)")]
    [SerializeField] private Button characterSelectButton;
    [SerializeField] private Button quitButton;

    [Header("Character select")]
    [SerializeField] private string mainSceneName = "MainScene";

    [Header("While the board is open")]
    [Tooltip("Freeze the game (Time.timeScale = 0) while the board is open.")]
    [SerializeField] private bool pauseGame = true;
    [Tooltip("Scripts to switch off while the board is open, for example the player movement and camera scripts.")]
    [SerializeField] private Behaviour[] disableWhileOpen;

    private float previousTimeScale = 1f;
    private CursorLockMode previousLock;
    private bool previousCursorVisible;
    private bool isOpen;
    private SettingsPanelBinder settingsBinder;

    private void Awake()
    {
        if (optionPanel == null) optionPanel = FindInScene("OptionPanel");

        if (characterSelectButton == null) characterSelectButton = FindButton("character");
        if (quitButton == null) quitButton = FindButton("quit");

        if (characterSelectButton != null) characterSelectButton.onClick.AddListener(GoToCharacterSelect);
        if (quitButton != null) quitButton.onClick.AddListener(QuitGame);

        settingsBinder = FindObjectOfType<SettingsPanelBinder>(true);

        if (hideOnStart && optionPanel != null) optionPanel.SetActive(false);
    }

    private void Update()
    {
        if (!Input.GetKeyDown(toggleKey)) return;

        // ESC first closes the settings panel, going back to the option board
        if (settingsBinder != null && settingsBinder.panel != null && settingsBinder.panel.activeSelf)
        {
            settingsBinder.Close();
            return;
        }

        if (isOpen) CloseMenu();
        else OpenMenu();
    }

    // ---------- Open / close ----------

    public void OpenMenu()
    {
        if (optionPanel == null || isOpen) return;
        isOpen = true;

        previousLock = Cursor.lockState;
        previousCursorVisible = Cursor.visible;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        if (pauseGame)
        {
            previousTimeScale = Time.timeScale;
            Time.timeScale = 0f;
        }

        SetBehaviours(false);
        optionPanel.SetActive(true);
        optionPanel.transform.SetAsLastSibling();
    }

    public void CloseMenu()
    {
        if (!isOpen) return;
        isOpen = false;

        if (optionPanel != null) optionPanel.SetActive(false);
        SetBehaviours(true);

        if (pauseGame) Time.timeScale = previousTimeScale <= 0f ? 1f : previousTimeScale;

        Cursor.lockState = previousLock;
        Cursor.visible = previousCursorVisible;
    }

    private void OnDisable()
    {
        // Never leave the game frozen if this object is switched off while the board is open
        if (isOpen) CloseMenu();
    }

    private void SetBehaviours(bool enabled)
    {
        if (disableWhileOpen == null) return;
        for (int i = 0; i < disableWhileOpen.Length; i++)
        {
            if (disableWhileOpen[i] != null) disableWhileOpen[i].enabled = enabled;
        }
    }

    // ---------- Buttons ----------

    public void GoToCharacterSelect()
    {
        MainMenuManager.OpenCharacterSelectOnLoad = true;
        Time.timeScale = 1f;
        SceneManager.LoadScene(mainSceneName);
    }

    public void QuitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;   // Application.Quit does nothing inside the editor
#else
        Application.Quit();
#endif
    }

    // ---------- Finding things ----------

    private GameObject FindInScene(string objectName)
    {
        Transform[] all = Resources.FindObjectsOfTypeAll<Transform>();
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i] != null && all[i].name == objectName && all[i].gameObject.scene == gameObject.scene)
                return all[i].gameObject;
        }
        return null;
    }

    private Button FindButton(string word)
    {
        if (optionPanel == null) return null;

        Button[] buttons = optionPanel.GetComponentsInChildren<Button>(true);
        for (int i = 0; i < buttons.Length; i++)
        {
            string n = buttons[i].name.ToLowerInvariant();
            TMP_Text label = buttons[i].GetComponentInChildren<TMP_Text>(true);
            string t = label != null ? label.text.ToLowerInvariant() : "";
            if (n.Contains(word) || t.Contains(word)) return buttons[i];
        }
        return null;
    }
}