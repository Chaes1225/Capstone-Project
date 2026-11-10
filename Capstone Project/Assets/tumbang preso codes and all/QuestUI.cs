using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

// Ang panel ng Quest at power-up na tsinelas.
// I-attach ito sa Canvas (o object na LAGING ACTIVE), HINDI sa mismong panel.
public class QuestUI : MonoBehaviour
{
    // Tinitingnan ng PlayerThrow para hindi makabato habang bukas ang panel
    public static bool IsOpen { get; private set; }

    [System.Serializable]
    public class Slot
    {
        public Image iconImage;               // Larawan ng tsinelas (kaliwa-itaas)
        public TextMeshProUGUI statsText;     // Stats ng tsinelas (kaliwa-ibaba)
        public TextMeshProUGUI nameText;      // Optional: pangalan + paglalarawan
        public TextMeshProUGUI quest1Text;    // Unang quest
        public TextMeshProUGUI quest2Text;    // Pangalawang quest
        public Button equipButton;            // Optional: pindutan para gamitin (puwedeng wala, may inventory bar)
        public TextMeshProUGUI equipButtonText;
        public GameObject lockedOverlay;      // Optional: kandado / dark layer kapag locked
    }

    [Header("Panel")]
    public GameObject panel;                  // Ang buong Quest panel (naka-hide sa simula)
    public Button openButton;                 // Ang Quest button sa gilid
    public Button closeButton;                // Optional: X o Close button
    public ScrollRect scrollRect;             // Optional: ang Scroll View, para laging nasa taas pagbukas

    [Header("Slots (Spartan, Dora Light, Sandugo, Bakal - ayon sa pagkakasunod)")]
    public Slot[] slots;
    public Button normalEquipButton;          // Optional: para ibalik sa Normal na tsinelas

    [Header("Iba pa")]
    public PlayerThrow player;                // Para agad magamit ang napiling tsinelas
    public TextMeshProUGUI toastText;         // Optional: lalabas kapag may na-unlock
    public float toastSeconds = 3f;

    private Coroutine toastRoutine;

    void Start()
    {
        if (panel != null) panel.SetActive(false);
        IsOpen = false;
        if (toastText != null) toastText.gameObject.SetActive(false);

        if (openButton != null) openButton.onClick.AddListener(TogglePanel);
        if (closeButton != null) closeButton.onClick.AddListener(ClosePanel);

        for (int i = 0; i < slots.Length; i++)
        {
            int typeIndex = i + 1; // index 0 ay Normal
            if (slots[i].equipButton != null)
                slots[i].equipButton.onClick.AddListener(() => Equip(typeIndex));
        }
        if (normalEquipButton != null)
            normalEquipButton.onClick.AddListener(() => Equip(0));

        var qm = QuestManager.Instance;
        if (qm != null)
        {
            qm.OnQuestCompleted += HandleQuestCompleted;
            qm.OnTsinelasUnlocked += HandleTsinelasUnlocked;
            qm.OnStateChanged += Refresh;
        }
    }

    void OnDestroy()
    {
        IsOpen = false;
        var qm = QuestManager.Instance;
        if (qm != null)
        {
            qm.OnQuestCompleted -= HandleQuestCompleted;
            qm.OnTsinelasUnlocked -= HandleTsinelasUnlocked;
            qm.OnStateChanged -= Refresh;
        }
    }

    // ---------------- Panel ----------------

    public void TogglePanel()
    {
        if (panel == null) return;
        if (panel.activeSelf) ClosePanel(); else OpenPanel();
    }

    public void OpenPanel()
    {
        if (panel == null) return;
        panel.SetActive(true);
        IsOpen = true;
        Refresh();

        // Ibalik sa taas ng listahan tuwing bubuksan
        if (scrollRect != null)
        {
            Canvas.ForceUpdateCanvases();
            scrollRect.verticalNormalizedPosition = 1f;
        }
    }

    public void ClosePanel()
    {
        if (panel == null) return;
        panel.SetActive(false);
        IsOpen = false;
    }

    void Equip(int typeIndex)
    {
        var qm = QuestManager.Instance;
        if (qm == null) return;

        qm.Equip(typeIndex);
        if (player != null) player.ApplyTsinelasStats();
        Refresh();
    }

    // ---------------- Pag-update ng laman ----------------

    void Refresh()
    {
        var qm = QuestManager.Instance;
        if (qm == null) return;

        for (int i = 0; i < slots.Length; i++)
        {
            int typeIndex = i + 1;
            if (typeIndex >= qm.tsinelasTypes.Count) continue;

            var t = qm.tsinelasTypes[typeIndex];
            var s = slots[i];
            bool unlocked = qm.IsTsinelasUnlocked(typeIndex);
            bool equipped = qm.equippedIndex == typeIndex;

            if (s.nameText != null)
                s.nameText.text = t.displayName + "\n<size=60%>" + t.description + "</size>";

            if (s.iconImage != null && t.icon != null)
            {
                s.iconImage.sprite = t.icon;
                s.iconImage.color = unlocked ? Color.white : new Color(0.25f, 0.25f, 0.25f, 1f);
            }
            if (s.statsText != null)
            {
                string header = s.nameText == null ? "<b>" + t.displayName + "</b>\n" : "";
                s.statsText.text = header + BuildStats(t);
            }
            if (s.quest1Text != null) s.quest1Text.text = QuestLine(qm, t.questA);
            if (s.quest2Text != null) s.quest2Text.text = QuestLine(qm, t.questB);
            if (s.lockedOverlay != null) s.lockedOverlay.SetActive(!unlocked);

            if (s.equipButton != null)
            {
                s.equipButton.interactable = unlocked && !equipped;
                if (s.equipButtonText != null)
                    s.equipButtonText.text = !unlocked ? "LOCKED" : (equipped ? "GINAGAMIT" : "GAMITIN");
            }
        }

        if (normalEquipButton != null)
            normalEquipButton.interactable = qm.equippedIndex != 0;
    }

    string BuildStats(QuestManager.TsinelasType t)
    {
        int speed = Mathf.RoundToInt((t.speedMultiplier - 1f) * 100f);
        int windGuard = Mathf.RoundToInt((1f - t.windMultiplier) * 100f);

        string text = "Bilis: " + (speed >= 0 ? "+" : "") + speed + "%\n";
        text += "Panangga sa hangin: " + windGuard + "%";
        if (t.onlyLevelIndex >= 0) text += "\nLevel " + (t.onlyLevelIndex + 1) + " lang";
        return text;
    }

    string QuestLine(QuestManager qm, int questId)
    {
        var q = qm.GetQuest(questId);
        if (q == null) return "";

        string text = q.title + ": " + q.description;
        string progress = qm.GetProgressText(questId);
        if (progress != "") text += " (" + progress + ")";

        // Berde kapag tapos na
        return q.completed ? "<color=#2E7D32>" + text + "  [TAPOS]</color>" : text;
    }

    // ---------------- Abiso ----------------

    void HandleQuestCompleted(QuestManager.Quest q)
    {
        ShowToast("QUEST TAPOS: " + q.title);
    }

    void HandleTsinelasUnlocked(QuestManager.TsinelasType t)
    {
        ShowToast("NA-UNLOCK: " + t.displayName + "!");
    }

    void ShowToast(string message)
    {
        if (toastText == null) return;
        if (toastRoutine != null) StopCoroutine(toastRoutine);
        toastRoutine = StartCoroutine(ToastRoutine(message));
    }

    IEnumerator ToastRoutine(string message)
    {
        toastText.text = message;
        toastText.gameObject.SetActive(true);
        yield return new WaitForSecondsRealtime(toastSeconds);
        toastText.gameObject.SetActive(false);
    }
}