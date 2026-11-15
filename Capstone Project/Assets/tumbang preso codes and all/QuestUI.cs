using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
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

        [Header("Optional: markers na kusang lumalabas kapag tapos na ang quest")]
        public GameObject quest1Done;         // Hal. check mark o 'TAPOS' na larawan sa tabi ng Quest 1
        public GameObject quest2Done;         // Para sa Quest 2
        public TextMeshProUGUI quest1ProgressText;  // Hal. '2/5' (para sa Quest 7 at 8 lang)
        public TextMeshProUGUI quest2ProgressText;

        // Kusang naitatala ang orihinal na kulay ng text (hindi lumalabas sa Inspector)
        [System.NonSerialized] public Color quest1BaseColor = Color.white;
        [System.NonSerialized] public Color quest2BaseColor = Color.white;
    }

    [Header("Panel")]
    public GameObject panel;                  // Ang buong Quest panel (naka-hide sa simula)
    public Button openButton;                 // Ang Quest button sa gilid
    public Button closeButton;                // Optional: X o Close button
    public ScrollRect scrollRect;             // Optional: ang Scroll View, para laging nasa taas pagbukas

    [Header("Slots (Spartan, Dora Light, Sandugo, Bakal - ayon sa pagkakasunod)")]
    public Slot[] slots;
    public Button normalEquipButton;          // Optional: para ibalik sa Normal na tsinelas

    [Header("Text Mode")]
    [Tooltip("TRUE = ikaw ang magta-type ng text at maglalagay ng larawan mismo sa UI sa Hierarchy. Hindi ito papalitan ng script.")]
    public bool manualText = true;

    [Header("Indicator ng natapos na quest")]
    [Tooltip("Ang kulay ng quest text kapag natapos na ang quest.")]
    public Color completedColor = new Color(0.2f, 0.6f, 0.2f, 1f);
    [Tooltip("Lagyan din ng guhit sa gitna ng text kapag tapos na.")]
    public bool strikethroughWhenDone = false;

    [Header("Harang sa ibang UI")]
    [Tooltip("Naglalagay ng nakatagong takip sa likod ng panel para hindi mapindot ang ibang button habang bukas ito.")]
    public bool blockOtherUI = true;
    [Tooltip("Kulay ng takip sa likod ng panel. Itaas ang Alpha para mas madilim.")]
    public Color dimColor = new Color(0f, 0f, 0f, 0.5f);
    [Tooltip("Isara ang panel kapag nag-click sa labas nito.")]
    public bool closeOnOutsideClick = true;

    private GameObject blocker;

    [Header("Bawal buksan kapag...")]
    [Tooltip("Hindi mabubuksan ang Quest panel habang may nakasarang kontrol ng tutorial (A, D, W, S, Space).")]
    public bool blockDuringTutorial = true;
    [Tooltip("Dagdag: mga panel na kapag nakabukas ay bawal buksan ang Quest panel (hal. TutorialPanel, LevelCompletePanel, GameOverPanel). Ilagay lang ang mga naka-hide kapag hindi ginagamit.")]
    public GameObject[] blockWhileActive;

    [Header("Iba pa")]
    public PlayerThrow player;                // Para agad magamit ang napiling tsinelas
    public TextMeshProUGUI toastText;         // Optional: lalabas kapag may na-unlock
    public float toastSeconds = 3f;

    private Coroutine toastRoutine;

    void Start()
    {
        // Itala ang orihinal na kulay ng quest text
        foreach (var slot in slots)
        {
            if (slot.quest1Text != null) slot.quest1BaseColor = slot.quest1Text.color;
            if (slot.quest2Text != null) slot.quest2BaseColor = slot.quest2Text.color;
        }

        if (panel != null) panel.SetActive(false);
        IsOpen = false;
        if (toastText != null) toastText.gameObject.SetActive(false);

        if (blockOtherUI && panel != null) CreateBlocker();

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

        Refresh();
    }

    void Update()
    {
        // Gawing kulay abo (hindi mapipindot) ang Quest button kapag bawal buksan
        if (openButton != null)
            openButton.interactable = IsOpen || !IsBlocked();
    }

    // TRUE kung bawal buksan ang Quest panel ngayon
    bool IsBlocked()
    {
        if (IsOpen) return false;   // laging puwedeng isara

        if (blockDuringTutorial && player != null)
        {
            if (!player.allowA || !player.allowD || !player.allowW ||
                !player.allowS || !player.allowCharge || !player.allowThrow)
                return true;
        }

        if (blockWhileActive != null)
        {
            foreach (GameObject g in blockWhileActive)
            {
                if (g != null && g.activeInHierarchy) return true;
            }
        }

        return false;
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
        if (IsBlocked()) return;   // bawal buksan habang tutorial

        // Ilagay ang takip at panel sa pinakaibabaw ng lahat ng UI
        if (blocker != null)
        {
            blocker.SetActive(true);
            blocker.transform.SetAsLastSibling();
        }
        panel.SetActive(true);
        panel.transform.SetAsLastSibling();

        IsOpen = true;
        ClearSelection();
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
        if (blocker != null) blocker.SetActive(false);
        IsOpen = false;
        ClearSelection();
    }

    // Itinatayo ang malaking transparent na takip para hindi mapindot ang ibang UI sa likod
    void CreateBlocker()
    {
        blocker = new GameObject("QuestBlocker", typeof(RectTransform), typeof(Image));
        blocker.transform.SetParent(panel.transform.parent, false);

        RectTransform rt = blocker.GetComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;

        Image img = blocker.GetComponent<Image>();
        img.color = dimColor;
        img.raycastTarget = true;

        if (closeOnOutsideClick)
        {
            Button b = blocker.AddComponent<Button>();
            b.transition = Selectable.Transition.None;
            Navigation nav = new Navigation();
            nav.mode = Navigation.Mode.None;
            b.navigation = nav;
            b.onClick.AddListener(ClosePanel);
        }

        blocker.SetActive(false);
    }

    // Para hindi mapindot ulit ang button kapag pinindot ang Space o Enter
    void ClearSelection()
    {
        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(null);
    }

    void Equip(int typeIndex)
    {
        var qm = QuestManager.Instance;
        if (qm == null) return;
        ClearSelection();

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

            // ---- Kusang pagsulat ng text at larawan (kung HINDI manual) ----
            if (!manualText)
            {
                if (s.nameText != null)
                    s.nameText.text = t.displayName + "\n<size=60%>" + t.description + "</size>";

                if (s.iconImage != null && t.icon != null)
                    s.iconImage.sprite = t.icon;

                if (s.statsText != null)
                {
                    string header = "";
                    if (s.nameText == null)
                    {
                        header = "<b>" + t.displayName + "</b>\n";
                        if (!string.IsNullOrEmpty(t.description))
                            header += "<size=85%>" + t.description + "</size>\n";
                    }
                    s.statsText.text = header + BuildStats(t);
                }
                if (s.quest1Text != null) s.quest1Text.text = QuestLine(qm, t.questA);
                if (s.quest2Text != null) s.quest2Text.text = QuestLine(qm, t.questB);
            }

            // ---- Laging ginagawa (kahit manual ang text) ----
            if (s.iconImage != null)
                s.iconImage.color = unlocked ? Color.white : new Color(0.25f, 0.25f, 0.25f, 1f);

            if (s.quest1Done != null) s.quest1Done.SetActive(qm.IsQuestCompleted(t.questA));
            if (s.quest2Done != null) s.quest2Done.SetActive(qm.IsQuestCompleted(t.questB));
            if (s.quest1ProgressText != null) s.quest1ProgressText.text = qm.GetProgressText(t.questA);
            if (s.quest2ProgressText != null) s.quest2ProgressText.text = qm.GetProgressText(t.questB);
            if (s.lockedOverlay != null) s.lockedOverlay.SetActive(!unlocked);

            // Palitan ang kulay ng quest text kapag tapos na
            ApplyQuestColor(s.quest1Text, s.quest1BaseColor, qm.IsQuestCompleted(t.questA));
            ApplyQuestColor(s.quest2Text, s.quest2BaseColor, qm.IsQuestCompleted(t.questB));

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

    void ApplyQuestColor(TextMeshProUGUI text, Color baseColor, bool done)
    {
        if (text == null) return;

        text.color = done ? completedColor : baseColor;

        if (strikethroughWhenDone)
        {
            if (done) text.fontStyle |= FontStyles.Strikethrough;
            else text.fontStyle &= ~FontStyles.Strikethrough;
        }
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
        toastText.transform.SetAsLastSibling();   // laging nasa ibabaw ng lahat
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