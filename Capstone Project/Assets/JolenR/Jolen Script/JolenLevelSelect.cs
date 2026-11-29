using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class LevelSelectManager : MonoBehaviour
{
    public static LevelSelectManager Instance { get; private set; }

    private const string PrefKey = "Jolen_HighestUnlockedIndex";
    private const string LegacyPrefKey = "HighestUnlockedLevel";

    [Header("Root Panel (Auto-Detected if Empty)")]
    [Tooltip("Drag the parent UI Canvas or Panel that holds the Level Select UI.")]
    [SerializeField] private GameObject levelSelectRoot;

    [Header("Level Select Buttons (0 = Tutorial, 1 = Level 1 ... 5 = Level 5)")]
    [SerializeField] private Button[] levelButtons;

    [Header("Optional Lock Visuals (Matches Button Order)")]
    [SerializeField] private GameObject[] lockIcons;

    [Header("Visual Feedback")]
    [SerializeField] private Color unlockedTextColor = Color.white;
    [SerializeField] private Color lockedTextColor = new Color(0.65f, 0.65f, 0.65f, 0.75f);

    private static int highestUnlockedIndex = 0;
    private GameObject[] resolvedLockIcons;
    private readonly List<GameObject> resolvedMenuContainers = new List<GameObject>();

    public static int HighestUnlockedIndex => highestUnlockedIndex;

    public Transform GetFirstButtonTransform()
    {
        if (levelButtons != null)
        {
            for (int i = 0; i < levelButtons.Length; i++)
            {
                if (levelButtons[i] != null) return levelButtons[i].transform;
            }
        }
        return null;
    }

    private void Awake()
    {
        Instance = this;
        ResolveMenuContainers();
        SyncFromPlayerPrefs();
        CacheLockIcons();
        WireUnassignedButtons();
        RefreshButtons();
    }

    private void OnEnable()
    {
        Instance = this;
        SyncFromPlayerPrefs();
        RefreshButtons();
    }

    private void Update()
    {
        if (!PlayerPrefs.HasKey(PrefKey) && !PlayerPrefs.HasKey(LegacyPrefKey))
        {
            highestUnlockedIndex = 0;
            PlayerPrefs.SetInt(PrefKey, 0);
            PlayerPrefs.SetInt(LegacyPrefKey, 0);
            PlayerPrefs.Save();
        }
        else
        {
            int saved = Mathf.Max(
                PlayerPrefs.GetInt(PrefKey, 0),
                PlayerPrefs.GetInt(LegacyPrefKey, 0));

            if (saved != highestUnlockedIndex)
            {
                highestUnlockedIndex = Mathf.Max(0, saved);
            }
        }

        RefreshButtons();
    }

    private static bool IsValidSceneUIObject(GameObject obj)
    {
        if (obj == null || !obj.scene.IsValid()) return false;
        return obj.GetComponentsInChildren<Graphic>(true).Length > 0;
    }

    private static bool IsProtectedSystemCanvas(Transform t)
    {
        if (t == null) return true;
        string lower = t.name.ToLowerInvariant();
        return lower.Contains("tutorial") ||
               lower.Contains("mechanicsintro") ||
               lower.Contains("gameplay") ||
               lower.Contains("hud") ||
               lower.Contains("win") ||
               lower.Contains("gameover") ||
               lower.Contains("pause");
    }

    private void AddContainerUnique(GameObject go)
    {
        if (go == null || !go.scene.IsValid()) return;
        if (!resolvedMenuContainers.Contains(go))
        {
            resolvedMenuContainers.Add(go);
        }
    }

    private void ResolveMenuContainers()
    {
        resolvedMenuContainers.Clear();

        // 1. Only trust levelSelectRoot if it is an in-scene object that actually contains UI Graphics
        if (IsValidSceneUIObject(levelSelectRoot))
        {
            AddContainerUnique(levelSelectRoot);
        }

        // 2. Walk up from every assigned level button to find its top-level panel or dedicated Canvas
        if (levelButtons != null)
        {
            for (int i = 0; i < levelButtons.Length; i++)
            {
                if (levelButtons[i] != null)
                {
                    AddTopUIContainerFor(levelButtons[i].transform);
                }
            }
        }

        // 3. Also locate the "LEVEL SELECT" banner text in the scene so sibling headers are hidden too
        TextMeshProUGUI[] allTexts = FindObjectsByType<TextMeshProUGUI>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < allTexts.Length; i++)
        {
            TextMeshProUGUI tmp = allTexts[i];
            if (tmp == null || !tmp.gameObject.scene.IsValid()) continue;

            string txt = tmp.text != null ? tmp.text.Trim().ToUpperInvariant() : "";
            if (txt == "LEVEL SELECT")
            {
                AddTopUIContainerFor(tmp.transform);
            }
        }
    }

    private void AddTopUIContainerFor(Transform leaf)
    {
        if (leaf == null) return;

        Transform current = leaf;
        Transform topContainer = null;

        while (current.parent != null)
        {
            Transform parent = current.parent;
            Canvas parentCanvas = parent.GetComponent<Canvas>();

            if (parentCanvas != null)
            {
                // If the parent Canvas is dedicated to Level Select (has no Gameplay/Win/Pause panels), hide the Canvas itself
                bool hasOtherPanels = false;
                for (int c = 0; c < parent.childCount; c++)
                {
                    Transform sibling = parent.GetChild(c);
                    if (sibling == current) continue;
                    if (IsProtectedSystemCanvas(sibling))
                    {
                        hasOtherPanels = true;
                        break;
                    }
                }

                topContainer = hasOtherPanels ? current : parent;
                break;
            }

            topContainer = current;
            current = parent;
        }

        if (topContainer != null && !IsProtectedSystemCanvas(topContainer))
        {
            AddContainerUnique(topContainer.gameObject);
        }
    }

    public void SetMenuVisible(bool visible)
    {
        if (resolvedMenuContainers.Count == 0)
        {
            ResolveMenuContainers();
        }

        for (int i = 0; i < resolvedMenuContainers.Count; i++)
        {
            if (resolvedMenuContainers[i] != null)
            {
                resolvedMenuContainers[i].SetActive(visible);
            }
        }
    }

    private static void SyncFromPlayerPrefs()
    {
        if (!PlayerPrefs.HasKey(PrefKey) && !PlayerPrefs.HasKey(LegacyPrefKey))
        {
            highestUnlockedIndex = 0;
            PlayerPrefs.SetInt(PrefKey, 0);
            PlayerPrefs.SetInt(LegacyPrefKey, 0);
            PlayerPrefs.Save();
            return;
        }

        highestUnlockedIndex = Mathf.Max(
            0,
            Mathf.Max(
                PlayerPrefs.GetInt(PrefKey, 0),
                PlayerPrefs.GetInt(LegacyPrefKey, 0)));
    }

    public static void UnlockButtonIndex(int index)
    {
        SyncFromPlayerPrefs();

        int clamped = Mathf.Max(0, index);
        if (clamped > highestUnlockedIndex)
        {
            highestUnlockedIndex = clamped;
            PlayerPrefs.SetInt(PrefKey, highestUnlockedIndex);
            PlayerPrefs.SetInt(LegacyPrefKey, highestUnlockedIndex);
            PlayerPrefs.Save();
        }

        if (Instance != null)
        {
            Instance.RefreshButtons();
        }
    }

    private void CacheLockIcons()
    {
        if (levelButtons == null) return;

        resolvedLockIcons = new GameObject[levelButtons.Length];

        for (int i = 0; i < levelButtons.Length; i++)
        {
            if (lockIcons != null && i < lockIcons.Length && lockIcons[i] != null)
            {
                resolvedLockIcons[i] = lockIcons[i];
                continue;
            }

            if (levelButtons[i] == null) continue;

            Transform[] children = levelButtons[i].GetComponentsInChildren<Transform>(true);
            for (int c = 0; c < children.Length; c++)
            {
                if (children[c] == levelButtons[i].transform) continue;
                string childName = children[c].name.ToLowerInvariant();
                if (childName.Contains("lock"))
                {
                    resolvedLockIcons[i] = children[c].gameObject;
                    break;
                }
            }
        }
    }

    private void WireUnassignedButtons()
    {
        if (levelButtons == null) return;

        for (int i = 0; i < levelButtons.Length; i++)
        {
            Button btn = levelButtons[i];
            if (btn == null) continue;

            if (btn.onClick.GetPersistentEventCount() == 0)
            {
                int levelIndex = i;
                btn.onClick.AddListener(() => OnLevelButtonClicked(levelIndex));
            }
        }
    }

    public void OnLevelButtonClicked(int levelIndex)
    {
        if (levelIndex > highestUnlockedIndex) return;

        SetMenuVisible(false);

        if (JolenGameManager.Instance != null)
        {
            JolenGameManager.Instance.LoadSelectedLevel(levelIndex);
        }
    }

    public void RefreshButtons()
    {
        if (levelButtons == null) return;

        for (int i = 0; i < levelButtons.Length; i++)
        {
            Button btn = levelButtons[i];
            if (btn == null) continue;

            bool isUnlocked = (i <= highestUnlockedIndex);

            if (btn.interactable != isUnlocked)
            {
                btn.interactable = isUnlocked;
            }

            if (resolvedLockIcons != null && i < resolvedLockIcons.Length && resolvedLockIcons[i] != null)
            {
                if (resolvedLockIcons[i].activeSelf == isUnlocked)
                {
                    resolvedLockIcons[i].SetActive(!isUnlocked);
                }
            }

            TextMeshProUGUI label = btn.GetComponentInChildren<TextMeshProUGUI>(true);
            if (label != null)
            {
                label.color = isUnlocked ? unlockedTextColor : lockedTextColor;
            }
        }
    }

    [ContextMenu("Reset Level Progress (Lock Levels 1-5)")]
    public void ResetProgress()
    {
        highestUnlockedIndex = 0;
        PlayerPrefs.SetInt(PrefKey, 0);
        PlayerPrefs.SetInt(LegacyPrefKey, 0);
        PlayerPrefs.Save();
        RefreshButtons();
    }
}