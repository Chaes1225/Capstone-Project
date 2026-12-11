using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class JolenLevelSelectManager : MonoBehaviour
{
    public static JolenLevelSelectManager Instance { get; private set; }
    public static bool MenuDismissedForGameplay = false;

    private const string PrefKey = "Jolen_HighestUnlockedIndex";
    private const string LegacyPrefKey = "HighestUnlockedLevel";

    [Header("Root UI Panel or Canvas")]
    [Tooltip("Drag LevelSelectionPanel from the Hierarchy here.")]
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
    private bool isMenuVisible = true;

    public static int HighestUnlockedIndex => highestUnlockedIndex;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        Instance = null;
        MenuDismissedForGameplay = false;
        highestUnlockedIndex = 0;
    }

    public GameObject GetLevelSelectRoot() => levelSelectRoot;

    public Button[] GetLevelButtons() => levelButtons;

    public Transform GetFirstLevelButton()
    {
        if (levelButtons == null) return null;
        for (int i = 0; i < levelButtons.Length; i++)
        {
            if (levelButtons[i] != null) return levelButtons[i].transform;
        }
        return null;
    }

    private void Awake()
    {
        Instance = this;
        MenuDismissedForGameplay = false;
        isMenuVisible = true;

        ResolveMenuContainers();
        SyncFromPlayerPrefs();
        CacheLockIcons();
        WireUnassignedButtons();
        RefreshButtons();
    }

    private void OnEnable()
    {
        Instance = this;

        if (MenuDismissedForGameplay)
        {
            ForceHideNow();
            return;
        }

        SyncFromPlayerPrefs();
        RefreshButtons();
    }

    private void Update()
    {
        if (MenuDismissedForGameplay)
        {
            ForceHideNow();
            return;
        }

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

    private void LateUpdate()
    {
        if (!isMenuVisible || MenuDismissedForGameplay)
        {
            ForceHideNow();
        }
    }

    private void ForceHideNow()
    {
        isMenuVisible = false;

        if (resolvedMenuContainers.Count == 0)
        {
            ResolveMenuContainers();
        }

        if (levelSelectRoot != null && levelSelectRoot.scene.IsValid() && levelSelectRoot.GetComponent<Canvas>() == null)
        {
            if (levelSelectRoot.activeSelf) levelSelectRoot.SetActive(false);
        }

        for (int i = 0; i < resolvedMenuContainers.Count; i++)
        {
            if (resolvedMenuContainers[i] != null && resolvedMenuContainers[i].activeSelf)
            {
                resolvedMenuContainers[i].SetActive(false);
            }
        }

        if (GetComponent<RectTransform>() != null && GetComponent<Canvas>() == null && gameObject.activeSelf)
        {
            gameObject.SetActive(false);
        }
    }

    private void AddContainerUnique(GameObject go)
    {
        if (go == null || !go.scene.IsValid()) return;
        if (go.GetComponent<Canvas>() != null) return;

        if (!resolvedMenuContainers.Contains(go))
        {
            resolvedMenuContainers.Add(go);
        }
    }

    private void ResolveMenuContainers()
    {
        resolvedMenuContainers.Clear();

        if (levelSelectRoot != null)
        {
            if (levelSelectRoot.scene.IsValid())
            {
                AddContainerUnique(levelSelectRoot);
            }
            else
            {
                GameObject sceneMatch = GameObject.Find(levelSelectRoot.name);
                if (sceneMatch != null) AddContainerUnique(sceneMatch);
            }
        }

        if (GetComponent<RectTransform>() != null && GetComponent<Canvas>() == null)
        {
            AddContainerUnique(gameObject);
        }

        if (levelButtons != null)
        {
            for (int i = 0; i < levelButtons.Length; i++)
            {
                if (levelButtons[i] == null) continue;

                Transform current = levelButtons[i].transform;
                while (current.parent != null)
                {
                    if (current.parent.GetComponent<Canvas>() != null)
                    {
                        AddContainerUnique(current.gameObject);
                        break;
                    }
                    current = current.parent;
                }
            }
        }
    }

    public void SetMenuVisible(bool visible)
    {
        isMenuVisible = visible;
        MenuDismissedForGameplay = !visible;

        if (!visible)
        {
            ForceHideNow();
            return;
        }

        if (resolvedMenuContainers.Count == 0)
        {
            ResolveMenuContainers();
        }

        for (int i = 0; i < resolvedMenuContainers.Count; i++)
        {
            if (resolvedMenuContainers[i] != null)
            {
                resolvedMenuContainers[i].SetActive(true);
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

    public void UnlockButtonIndexInstance(int index)
    {
        UnlockButtonIndex(index);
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

    public void PlayTutorial() => OnLevelButtonClicked(0);
    public void PlayLevel1() => OnLevelButtonClicked(1);
    public void PlayLevel2() => OnLevelButtonClicked(2);
    public void PlayLevel3() => OnLevelButtonClicked(3);
    public void PlayLevel4() => OnLevelButtonClicked(4);
    public void PlayLevel5() => OnLevelButtonClicked(5);

    public void OnLevelButtonClicked(int levelIndex)
    {
        if (levelIndex > highestUnlockedIndex) return;

        MenuDismissedForGameplay = true;
        ForceHideNow();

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