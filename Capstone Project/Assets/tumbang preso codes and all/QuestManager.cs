using System;
using System.Collections.Generic;
using UnityEngine;

// Nagbibilang ng quest progress, nag-u-unlock ng power-up na tsinelas,
// at nagse-save sa PlayerPrefs (hindi nawawala kapag isinara ang game).
public class QuestManager : MonoBehaviour
{
    public static QuestManager Instance { get; private set; }

    [Serializable]
    public class Quest
    {
        public int id;
        public string title;
        [TextArea] public string description;
        [NonSerialized] public bool completed;
    }

    [Serializable]
    public class TsinelasType
    {
        public string displayName = "Normal";
        [TextArea] public string description;
        public int questA;                  // Quest na kailangan (0 = wala)
        public int questB;
        public float speedMultiplier = 1f;  // Bilis ng hagis (1 = normal)
        public float windMultiplier = 1f;   // Lakas ng tama ng hangin (1 = normal, 0 = hindi tinatablan)
        public int onlyLevelIndex = -1;     // -1 = magagamit sa lahat. Kung 4 = Level 5 lang
        public Material material;           // Optional: ibang itsura ng tsinelas
        public Sprite icon;                 // Larawan ng tsinelas para sa Quest panel (i-drag dito)
    }

    [Header("Quests")]
    public List<Quest> quests = new List<Quest>
    {
        new Quest { id = 1, title = "Unang Hakbang",      description = "Tapusin ang Level 1. Kahit ilang tsinelas ang maubos, basta manalo." },
        new Quest { id = 2, title = "Pangalawang Chance", description = "Manalo sa isang level kung saan nagmintis ka sa unang bato (2 o 3 tsinelas ang nagamit)." },
        new Quest { id = 3, title = "Unang Hangin",       description = "Tapusin ang Level 2." },
        new Quest { id = 4, title = "Tipid Bato",         description = "Patumbahin ang lata gamit lang ang dalawang tsinelas (2-Hit Clear)." },
        new Quest { id = 5, title = "Trick Shot",         description = "Tumama muna sa harang bago matumba ang lata, sa kahit anong level." },
        new Quest { id = 6, title = "Asintado",           description = "Patumbahin ang lata sa unang bato pa lang (1-Hit Clear)." },
        new Quest { id = 7, title = "Mahirap",            description = "Tapusin ang Level 1 hanggang 5." },
        new Quest { id = 8, title = "Master Player",      description = "Gumawa ng 1-Hit Clear nang ilang beses sa buong laro." },
    };

    [Header("Tsinelas (index 0 = Normal, laging unlocked)")]
    public List<TsinelasType> tsinelasTypes = new List<TsinelasType>
    {
        new TsinelasType { displayName = "Normal", description = "Ang karaniwang tsinelas." },
        new TsinelasType { displayName = "Spartan", description = "Magaan at manipis. Mas mabilis ang takbo.",
                           questA = 1, questB = 2, speedMultiplier = 1.25f, windMultiplier = 1f },
        new TsinelasType { displayName = "Dora Light", description = "Makapal. Hindi masyadong tinatablan ng hangin.",
                           questA = 3, questB = 4, windMultiplier = 0.5f },
        new TsinelasType { displayName = "Sandugo", description = "Solid. Di gaanong tinatangay ng hangin. Sa Level 5 lang magagamit.",
                           questA = 5, questB = 6, windMultiplier = 0.25f, onlyLevelIndex = 4 },
        new TsinelasType { displayName = "Bakal na Tsinelas", description = "Hindi tinatablan ng hangin.",
                           questA = 7, questB = 8, windMultiplier = 0f },
    };

    [Header("Settings")]
    public int oneHitClearsNeeded = 3;   // Para sa Quest 8
    public int levelsForQuest7 = 5;      // Level 1 hanggang ito

    [Header("Pag-save ng Progress")]
    [Tooltip("OFF (walang check) = magsisimula sa wala ang bawat pagbukas o pag-Play ng laro. ON = maaalala ang progress kahit isara ang laro.")]
    public bool saveProgress = false;

    public event Action<Quest> OnQuestCompleted;
    public event Action<TsinelasType> OnTsinelasUnlocked;
    public event Action OnStateChanged;

    public int equippedIndex { get; private set; }

    private int completedLevels;   // bitmask: bit 0 = Level 1, bit 1 = Level 2, ...
    private int oneHitClears;
    private bool bouncedThisThrow;

    private const string KeyQuest = "quest_";
    private const string KeyLevels = "quest_levels";
    private const string KeyOneHit = "quest_onehit";
    private const string KeyEquipped = "quest_equipped";

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);

        // Kapag hindi naka-save ang progress, burahin ito sa bawat simula ng laro
        if (!saveProgress) ClearSavedProgress();

        LoadAll();
    }

    // ---------------- Pagkuha ng impormasyon ----------------

    public Quest GetQuest(int id)
    {
        foreach (var q in quests) if (q.id == id) return q;
        return null;
    }

    public bool IsQuestCompleted(int id)
    {
        var q = GetQuest(id);
        return q != null && q.completed;
    }

    public bool IsTsinelasUnlocked(int index)
    {
        if (index <= 0) return true;
        if (index >= tsinelasTypes.Count) return false;
        var t = tsinelasTypes[index];
        bool a = t.questA <= 0 || IsQuestCompleted(t.questA);
        bool b = t.questB <= 0 || IsQuestCompleted(t.questB);
        return a && b;
    }

    public string GetProgressText(int questId)
    {
        if (questId == 7) return CountCompletedLevels() + "/" + levelsForQuest7;
        if (questId == 8) return Mathf.Min(oneHitClears, oneHitClearsNeeded) + "/" + oneHitClearsNeeded;
        return "";
    }

    // Ang tsinelas na gagamitin sa level na ito (may pag-check kung bawal sa level)
    public TsinelasType GetActiveTsinelas(int levelIndex)
    {
        int idx = equippedIndex;
        if (idx < 0 || idx >= tsinelasTypes.Count || !IsTsinelasUnlocked(idx)) idx = 0;

        var t = tsinelasTypes[idx];
        if (t.onlyLevelIndex >= 0 && t.onlyLevelIndex != levelIndex) t = tsinelasTypes[0];
        return t;
    }

    // ---------------- Mga tawag mula sa laro ----------------

    public void Equip(int index)
    {
        if (index < 0 || index >= tsinelasTypes.Count || !IsTsinelasUnlocked(index)) return;
        equippedIndex = index;
        PlayerPrefs.SetInt(KeyEquipped, equippedIndex);
        PlayerPrefs.Save();
        OnStateChanged?.Invoke();
    }

    // Tawagin tuwing ibabato ang tsinelas
    public void NotifyThrow()
    {
        bouncedThisThrow = false;
    }

    // Tinatawag ng TsinelasBounceTracker kapag tumama sa harang
    public void NotifyTrickBounce()
    {
        bouncedThisThrow = true;
    }

    // Tawagin kapag NANALO sa level.
    // levelIndex = 0 para sa Level 1, 1 para sa Level 2, ...
    // tsinelasUsed = ilang tsinelas ang nagamit sa level na ito (kasama ang nanalo)
    public void OnLevelWon(int levelIndex, int tsinelasUsed)
    {
        bool[] before = SnapshotUnlocks();

        if (levelIndex >= 0 && levelIndex < 30) completedLevels |= 1 << levelIndex;
        if (tsinelasUsed == 1) oneHitClears++;

        PlayerPrefs.SetInt(KeyLevels, completedLevels);
        PlayerPrefs.SetInt(KeyOneHit, oneHitClears);

        if (levelIndex == 0) Complete(1);                          // Unang Hakbang
        if (tsinelasUsed >= 2) Complete(2);                        // Pangalawang Chance
        if (levelIndex == 1) Complete(3);                          // Unang Hangin
        if (tsinelasUsed >= 1 && tsinelasUsed <= 2) Complete(4);   // Tipid Bato
        if (bouncedThisThrow) Complete(5);                         // Trick Shot
        if (tsinelasUsed == 1) Complete(6);                        // Asintado
        if (CountCompletedLevels() >= levelsForQuest7) Complete(7);// Mahirap
        if (oneHitClears >= oneHitClearsNeeded) Complete(8);       // Master Player

        bouncedThisThrow = false;

        for (int i = 0; i < tsinelasTypes.Count; i++)
        {
            if (!before[i] && IsTsinelasUnlocked(i))
                OnTsinelasUnlocked?.Invoke(tsinelasTypes[i]);
        }

        PlayerPrefs.Save();
        OnStateChanged?.Invoke();
    }

    // ---------------- Loob ----------------

    void Complete(int id)
    {
        var q = GetQuest(id);
        if (q == null || q.completed) return;

        q.completed = true;
        PlayerPrefs.SetInt(KeyQuest + id, 1);
        OnQuestCompleted?.Invoke(q);
    }

    bool[] SnapshotUnlocks()
    {
        bool[] result = new bool[tsinelasTypes.Count];
        for (int i = 0; i < result.Length; i++) result[i] = IsTsinelasUnlocked(i);
        return result;
    }

    int CountCompletedLevels()
    {
        int count = 0;
        for (int i = 0; i < levelsForQuest7; i++)
            if ((completedLevels & (1 << i)) != 0) count++;
        return count;
    }

    void LoadAll()
    {
        foreach (var q in quests) q.completed = PlayerPrefs.GetInt(KeyQuest + q.id, 0) == 1;
        completedLevels = PlayerPrefs.GetInt(KeyLevels, 0);
        oneHitClears = PlayerPrefs.GetInt(KeyOneHit, 0);
        equippedIndex = PlayerPrefs.GetInt(KeyEquipped, 0);
        if (!IsTsinelasUnlocked(equippedIndex)) equippedIndex = 0;
    }

    // Binubura ang naka-save na progress (walang event, ginagamit bago mag-load)
    void ClearSavedProgress()
    {
        foreach (var q in quests) PlayerPrefs.DeleteKey(KeyQuest + q.id);
        PlayerPrefs.DeleteKey(KeyLevels);
        PlayerPrefs.DeleteKey(KeyOneHit);
        PlayerPrefs.DeleteKey(KeyEquipped);
        PlayerPrefs.Save();
    }

    // Para sa testing: right click sa component > Test: Manalo ...
    [ContextMenu("Test: Manalo sa Level 1 gamit ang 3 tsinelas (Quest 1 at 2)")]
    public void TestWinLevel1With3() { OnLevelWon(0, 3); }

    [ContextMenu("Test: Manalo sa Level 1 gamit ang 1 tsinelas (Quest 1, 4, 6)")]
    public void TestWinLevel1With1() { OnLevelWon(0, 1); }

    // Para sa testing: right click sa component > Unlock All (Testing)
    [ContextMenu("Unlock All (Testing)")]
    public void UnlockAllForTesting()
    {
        bool[] before = SnapshotUnlocks();
        foreach (var q in quests) Complete(q.id);
        for (int i = 0; i < tsinelasTypes.Count; i++)
            if (!before[i] && IsTsinelasUnlocked(i)) OnTsinelasUnlocked?.Invoke(tsinelasTypes[i]);
        PlayerPrefs.Save();
        OnStateChanged?.Invoke();
    }

    // Para sa testing: right click sa component > Reset Progress
    [ContextMenu("Reset Progress")]
    public void ResetProgress()
    {
        foreach (var q in quests)
        {
            q.completed = false;
            PlayerPrefs.DeleteKey(KeyQuest + q.id);
        }
        completedLevels = 0;
        oneHitClears = 0;
        equippedIndex = 0;
        PlayerPrefs.DeleteKey(KeyLevels);
        PlayerPrefs.DeleteKey(KeyOneHit);
        PlayerPrefs.DeleteKey(KeyEquipped);
        PlayerPrefs.Save();
        OnStateChanged?.Invoke();
    }
}