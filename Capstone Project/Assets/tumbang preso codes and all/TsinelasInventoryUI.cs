using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;

// Inventory ng tsinelas sa gilid ng screen. I-click ang tsinelas para gamitin.
// I-attach sa Canvas (o object na laging active).
public class TsinelasInventoryUI : MonoBehaviour
{
    [System.Serializable]
    public class InventorySlot
    {
        public Button button;                    // Ang buong slot (clickable)
        public Image icon;                       // Larawan ng tsinelas
        public GameObject selectedHighlight;     // Frame/outline kapag napili (naka-hide sa simula)
        public GameObject lockIcon;              // Optional: kandado kapag locked
        public TextMeshProUGUI labelText;        // Optional: pangalan ng tsinelas
    }

    [Header("Slots (0 = Normal, 1 = Spartan, 2 = Dora Light, 3 = Sandugo, 4 = Bakal)")]
    public InventorySlot[] slots;

    [Header("Reference")]
    public PlayerThrow player;

    [Header("Settings")]
    public bool hideLockedSlots = false;         // True = itatago ang mga hindi pa na-unlock
    public bool useNumberKeys = true;            // Pindutin ang 1-5 para pumili
    public Color availableColor = Color.white;
    public Color unavailableColor = new Color(0.5f, 0.5f, 0.5f, 1f);  // Hindi magagamit sa level na ito
    public Color lockedColor = new Color(0.15f, 0.15f, 0.15f, 1f);    // Locked pa

    private int lastLevelIndex = -999;

    void Start()
    {
        for (int i = 0; i < slots.Length; i++)
        {
            int index = i;
            if (slots[i].button != null)
                slots[i].button.onClick.AddListener(() => SelectTsinelas(index));
        }

        if (QuestManager.Instance != null)
            QuestManager.Instance.OnStateChanged += Refresh;

        Refresh();
    }

    void OnDestroy()
    {
        if (QuestManager.Instance != null)
            QuestManager.Instance.OnStateChanged -= Refresh;
    }

    void Update()
    {
        // I-refresh kapag nagpalit ng level (may tsinelas na sa level lang magagamit)
        if (player != null && player.gameManager != null)
        {
            int level = player.gameManager.currentLevelIndex;
            if (level != lastLevelIndex)
            {
                lastLevelIndex = level;
                Refresh();
            }
        }

        if (useNumberKeys)
        {
            for (int i = 0; i < slots.Length && i < 9; i++)
            {
                if (Input.GetKeyDown(KeyCode.Alpha1 + i)) SelectTsinelas(i);
            }
        }
    }

    void SelectTsinelas(int index)
    {
        // Para hindi mapindot ulit ang slot kapag pinindot ang Space
        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(null);

        var qm = QuestManager.Instance;
        if (qm == null || player == null || player.gameManager == null) return;
        if (index < 0 || index >= qm.tsinelasTypes.Count) return;

        // Bawal magpalit habang naka-charge o nakabato na
        if (player.IsBusy) return;

        if (!qm.IsTsinelasUnlocked(index)) return;

        var t = qm.tsinelasTypes[index];
        int level = player.gameManager.currentLevelIndex;
        if (t.onlyLevelIndex >= 0 && t.onlyLevelIndex != level) return; // Hindi magagamit sa level na ito

        qm.Equip(index);
        player.ApplyTsinelasStats();
        Refresh();
    }

    void Refresh()
    {
        var qm = QuestManager.Instance;
        if (qm == null) return;

        int level = (player != null && player.gameManager != null) ? player.gameManager.currentLevelIndex : 0;
        var active = qm.GetActiveTsinelas(level);

        for (int i = 0; i < slots.Length; i++)
        {
            if (i >= qm.tsinelasTypes.Count) continue;

            var t = qm.tsinelasTypes[i];
            var s = slots[i];

            bool unlocked = qm.IsTsinelasUnlocked(i);
            bool usableHere = t.onlyLevelIndex < 0 || t.onlyLevelIndex == level;
            bool selected = unlocked && ReferenceEquals(active, t);

            if (s.button != null)
            {
                s.button.gameObject.SetActive(unlocked || !hideLockedSlots);
                s.button.interactable = unlocked && usableHere;
            }

            if (s.icon != null && t.icon != null) s.icon.sprite = t.icon;

            if (s.icon != null)
                s.icon.color = !unlocked ? lockedColor : (usableHere ? availableColor : unavailableColor);

            if (s.lockIcon != null) s.lockIcon.SetActive(!unlocked);
            if (s.selectedHighlight != null) s.selectedHighlight.SetActive(selected);

            if (s.labelText != null)
            {
                string label = unlocked ? t.displayName : "???";
                if (unlocked && !usableHere) label += "\n<size=70%>Level " + (t.onlyLevelIndex + 1) + " lang</size>";
                s.labelText.text = label;
            }
        }
    }
}