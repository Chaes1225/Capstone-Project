using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

// Ang panel kung saan pipili ng level.
// I-attach sa Canvas (o object na LAGING ACTIVE), HINDI sa mismong LevelSelectionPanel.
public class LevelSelectUI : MonoBehaviour
{
    // Tinitingnan ng PlayerThrow para hindi makabato habang bukas ang panel
    public static bool IsOpen { get; private set; }

    // Pinakamataas na level na bukas na (0 = Level 1 lang). Nananatili habang nakabukas ang laro.
    public static int HighestUnlocked = 0;

    [Header("Mga Reference")]
    public GameManager gameManager;
    public GameObject panel;              // Ang LevelSelectionPanel
    public Button openButton;             // Optional: button na nagbubukas ng panel
    public Button closeButton;            // Optional: X na nagsasara

    [Header("Mga Level (Element 0 = Level 1, 1 = Level 2, ...)")]
    [Tooltip("I-drag ang playBTN ng bawat level, ayon sa pagkakasunod.")]
    public Button[] playButtons;
    [Tooltip("Optional: kandado na lalabas kapag locked pa ang level.")]
    public GameObject[] lockIcons;

    [Header("Settings")]
    [Tooltip("Para sa testing: bukas lahat ng level.")]
    public bool unlockAllLevels = false;
    [Tooltip("Bukas na ang panel pagkasimula ng game scene.")]
    public bool openOnStart = false;

    private bool levelLoaded = false;   // may level na bang naka-load?

    // Tinatawag ng GameManager kapag may level nang na-load
    public void NotifyLevelLoaded()
    {
        levelLoaded = true;
        if (closeButton != null) closeButton.gameObject.SetActive(true);
    }

    // Tinatawag ng GameManager kapag natapos ang level, para mabuksan ang susunod
    public static void Unlock(int levelIndex)
    {
        if (levelIndex > HighestUnlocked) HighestUnlocked = levelIndex;
    }

    void Start()
    {
        if (openButton != null) openButton.onClick.AddListener(TogglePanel);
        if (closeButton != null) closeButton.onClick.AddListener(ClosePanel);

        for (int i = 0; i < playButtons.Length; i++)
        {
            int index = i;
            if (playButtons[i] != null)
                playButtons[i].onClick.AddListener(() => SelectLevel(index));
        }

        // Kung nabuksan na ito ng GameManager bago mag-Start, huwag itong itago
        if (!IsOpen)
        {
            if (panel != null) panel.SetActive(openOnStart);
            IsOpen = openOnStart;
        }
        Refresh();
    }

    void OnDestroy()
    {
        IsOpen = false;
    }

    public void TogglePanel()
    {
        if (panel == null) return;
        if (panel.activeSelf) ClosePanel(); else OpenPanel();
    }

    public void OpenPanel()
    {
        if (panel == null) return;
        panel.SetActive(true);
        panel.transform.SetAsLastSibling();
        IsOpen = true;

        // Bawal isara kung wala pang napiling level
        if (closeButton != null) closeButton.gameObject.SetActive(levelLoaded);

        ClearSelection();
        Refresh();
    }

    public void ClosePanel()
    {
        if (panel == null) return;
        if (!levelLoaded) return;   // dapat may mapili munang level
        panel.SetActive(false);
        IsOpen = false;
        ClearSelection();
    }

    bool IsUnlocked(int index)
    {
        return unlockAllLevels || index <= HighestUnlocked;
    }

    void SelectLevel(int index)
    {
        ClearSelection();

        if (gameManager == null || !IsUnlocked(index)) return;

        // Ihanda ang bagong level
        gameManager.currentLevelIndex = index;
        gameManager.currentRetries = gameManager.maxRetries;

        if (gameManager.levelCompletePanel != null) gameManager.levelCompletePanel.SetActive(false);
        if (gameManager.gameOverPanel != null) gameManager.gameOverPanel.SetActive(false);
        if (gameManager.gameClearPanel != null) gameManager.gameClearPanel.SetActive(false);

        gameManager.LoadLevel(index);
        ClosePanel();
    }

    // I-update ang mga button: locked o hindi
    void Refresh()
    {
        for (int i = 0; i < playButtons.Length; i++)
        {
            bool unlocked = IsUnlocked(i);

            if (playButtons[i] != null) playButtons[i].interactable = unlocked;

            if (lockIcons != null && i < lockIcons.Length && lockIcons[i] != null)
                lockIcons[i].SetActive(!unlocked);
        }
    }

    // Para hindi mapindot ulit ang button kapag pinindot ang Space o Enter
    void ClearSelection()
    {
        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(null);
    }
}