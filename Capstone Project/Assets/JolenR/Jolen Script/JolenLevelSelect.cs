using UnityEngine;
using UnityEngine.UI;

public class LevelSelectManager : MonoBehaviour
{
    public static LevelSelectManager Instance { get; private set; }

    private const string UnlockPrefKey = "Jolen_HighestUnlockedIndex";
    private static int sessionHighestUnlocked = -1;

    [Header("Level Buttons (In Exact Top-to-Bottom Order)")]
    [Tooltip("Element 0 = Tutorial, Element 1 = Level 1, Element 2 = Level 2, Element 3 = Level 3, etc.")]
    [SerializeField] private Button[] levelButtons;

    [Header("Default Unlock State")]
    [Tooltip("Highest button index unlocked on a fresh game (1 = Tutorial [0] and Level 1 [1])")]
    [SerializeField] private int defaultUnlockedIndex = 1;

    private void Awake()
    {
        Instance = this;
        SyncHighestUnlocked();
    }

    private void OnEnable()
    {
        RefreshLevelButtons();
    }

    private void LateUpdate()
    {
        // Enforces unlock states even if an older script on the panel tries to re-lock buttons
        RefreshLevelButtons();
    }

    private int SyncHighestUnlocked()
    {
        int saved = PlayerPrefs.GetInt(UnlockPrefKey, defaultUnlockedIndex);
        int highest = Mathf.Max(defaultUnlockedIndex, saved, sessionHighestUnlocked);

        if (highest != saved)
        {
            PlayerPrefs.SetInt(UnlockPrefKey, highest);
            PlayerPrefs.Save();
        }

        sessionHighestUnlocked = highest;
        return highest;
    }

    public void RefreshLevelButtons()
    {
        if (levelButtons == null || levelButtons.Length == 0) return;

        int highestUnlocked = SyncHighestUnlocked();

        for (int i = 0; i < levelButtons.Length; i++)
        {
            if (levelButtons[i] == null) continue;
            bool shouldBeUnlocked = (i <= highestUnlocked);
            if (levelButtons[i].interactable != shouldBeUnlocked)
            {
                levelButtons[i].interactable = shouldBeUnlocked;
            }
        }
    }

    /// <summary>
    /// Call when a level is finished, passing that level's element index in Level Buttons.
    /// Tutorial = 0, Level 1 = 1, Level 2 = 2 (unlocks Level 3 at index 3).
    /// </summary>
    public static void CompleteLevelIndex(int completedButtonIndex)
    {
        UnlockButtonIndex(completedButtonIndex + 1);
    }

    /// <summary>
    /// Unlocks up to targetButtonIndex and prevents progress from ever moving backwards.
    /// </summary>
    public static void UnlockButtonIndex(int targetButtonIndex)
    {
        int defaultIdx = (Instance != null) ? Instance.defaultUnlockedIndex : 1;
        int currentHighest = Mathf.Max(
            defaultIdx,
            PlayerPrefs.GetInt(UnlockPrefKey, defaultIdx),
            sessionHighestUnlocked
        );

        if (targetButtonIndex > currentHighest)
        {
            sessionHighestUnlocked = targetButtonIndex;
            PlayerPrefs.SetInt(UnlockPrefKey, targetButtonIndex);
            PlayerPrefs.Save();
        }

        if (Instance != null && Instance.gameObject.activeInHierarchy)
        {
            Instance.RefreshLevelButtons();
        }
    }

    [ContextMenu("Test: Unlock All Levels")]
    public void UnlockAllLevels()
    {
        int maxIndex = (levelButtons != null && levelButtons.Length > 0) ? levelButtons.Length - 1 : 10;
        sessionHighestUnlocked = maxIndex;
        PlayerPrefs.SetInt(UnlockPrefKey, maxIndex);
        PlayerPrefs.Save();
        RefreshLevelButtons();
    }

    [ContextMenu("Test: Reset Level Progress")]
    public void ResetProgress()
    {
        sessionHighestUnlocked = defaultUnlockedIndex;
        PlayerPrefs.SetInt(UnlockPrefKey, defaultUnlockedIndex);
        PlayerPrefs.Save();
        RefreshLevelButtons();
    }
}