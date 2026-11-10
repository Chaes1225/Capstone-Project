#pragma warning disable 618
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEditor;
using UnityEditor.SceneManagement;
using TMPro;

// ILAGAY ITO SA FOLDER NA: Assets/Editor  (gumawa ng folder na "Editor" kung wala pa)
// Tapos sa taas ng Unity: Tools > Quest UI > Create Quest Panel
public static class QuestUIBuilder
{
    static readonly Color Cream = new Color(0.96f, 0.89f, 0.76f, 1f);
    static readonly Color SlotColor = new Color(0.90f, 0.80f, 0.62f, 1f);
    static readonly Color Brown = new Color(0.22f, 0.13f, 0.05f, 1f);
    static readonly Color ButtonColor = new Color(0.55f, 0.33f, 0.15f, 1f);

    [MenuItem("Tools/Quest UI/Create Quest Panel")]
    public static void Create()
    {
        // ---------- Canvas at EventSystem ----------
        Canvas canvas = Object.FindObjectOfType<Canvas>();
        if (canvas == null)
        {
            GameObject cgo = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            Undo.RegisterCreatedObjectUndo(cgo, "Create Canvas");
            canvas = cgo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            CanvasScaler scaler = cgo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
        }
        canvas = canvas.rootCanvas;

        if (Object.FindObjectOfType<EventSystem>() == null)
        {
            GameObject es = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
            Undo.RegisterCreatedObjectUndo(es, "Create EventSystem");
        }

        // ---------- QuestPanel ----------
        RectTransform panelRt = NewRect("QuestPanel", canvas.transform);
        panelRt.anchorMin = panelRt.anchorMax = new Vector2(0.5f, 0.5f);
        panelRt.sizeDelta = new Vector2(700, 900);
        panelRt.anchoredPosition = Vector2.zero;
        panelRt.gameObject.AddComponent<Image>().color = Cream;

        // Title
        TextMeshProUGUI title = NewText("TitleText", panelRt, "QUEST", 52, Brown, TextAlignmentOptions.Center);
        title.rectTransform.anchorMin = new Vector2(0, 1);
        title.rectTransform.anchorMax = new Vector2(1, 1);
        title.rectTransform.pivot = new Vector2(0.5f, 1);
        title.rectTransform.sizeDelta = new Vector2(0, 80);
        title.rectTransform.anchoredPosition = new Vector2(0, -10);

        // Close button
        TextMeshProUGUI closeLabel;
        Button closeBtn = NewButton("CloseButton", panelRt, "X", new Vector2(70, 70), out closeLabel);
        RectTransform closeRt = closeBtn.GetComponent<RectTransform>();
        closeRt.anchorMin = closeRt.anchorMax = new Vector2(1, 1);
        closeRt.pivot = new Vector2(1, 1);
        closeRt.anchoredPosition = new Vector2(-15, -15);

        // ---------- Scroll View ----------
        GameObject sv = DefaultControls.CreateScrollView(new DefaultControls.Resources());
        sv.name = "Scroll View";
        Undo.RegisterCreatedObjectUndo(sv, "Create Scroll View");
        sv.transform.SetParent(panelRt, false);

        RectTransform svRt = sv.GetComponent<RectTransform>();
        svRt.anchorMin = Vector2.zero;
        svRt.anchorMax = Vector2.one;
        svRt.offsetMin = new Vector2(20, 20);
        svRt.offsetMax = new Vector2(-20, -100);
        sv.GetComponent<Image>().color = new Color(0, 0, 0, 0.08f);

        ScrollRect scroll = sv.GetComponent<ScrollRect>();
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.scrollSensitivity = 30f;
        scroll.movementType = ScrollRect.MovementType.Clamped;

        Transform hbar = sv.transform.Find("Scrollbar Horizontal");
        if (hbar != null)
        {
            scroll.horizontalScrollbar = null;
            Object.DestroyImmediate(hbar.gameObject);
        }

        // Content: kusang humahaba
        RectTransform content = scroll.content;
        VerticalLayoutGroup contentLayout = content.gameObject.AddComponent<VerticalLayoutGroup>();
        contentLayout.spacing = 15;
        contentLayout.padding = new RectOffset(10, 10, 10, 10);
        contentLayout.childControlWidth = true;
        contentLayout.childControlHeight = true;
        contentLayout.childForceExpandWidth = true;
        contentLayout.childForceExpandHeight = false;

        ContentSizeFitter fitter = content.gameObject.AddComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        // ---------- 4 na slot ----------
        string[] slotNames = { "Slot_Spartan", "Slot_DoraLight", "Slot_Sandugo", "Slot_Bakal" };
        string[] slotTitles = { "Spartan", "Dora Light", "Sandugo", "Bakal na Tsinelas" };
        QuestUI.Slot[] slots = new QuestUI.Slot[4];

        for (int i = 0; i < 4; i++)
        {
            slots[i] = CreateSlot(content, slotNames[i], slotTitles[i]);
        }

        // ---------- Quest button sa gilid ----------
        TextMeshProUGUI questLabel;
        Button questBtn = NewButton("QuestButton", canvas.transform, "QUEST", new Vector2(160, 80), out questLabel);
        RectTransform questRt = questBtn.GetComponent<RectTransform>();
        questRt.anchorMin = questRt.anchorMax = new Vector2(1, 0.5f);
        questRt.pivot = new Vector2(1, 0.5f);
        questRt.anchoredPosition = new Vector2(-20, 0);

        // ---------- Toast text ----------
        TextMeshProUGUI toast = NewText("ToastText", canvas.transform, "NA-UNLOCK: Spartan!", 44,
            new Color(1f, 0.9f, 0.3f, 1f), TextAlignmentOptions.Center);
        toast.rectTransform.anchorMin = toast.rectTransform.anchorMax = new Vector2(0.5f, 1);
        toast.rectTransform.pivot = new Vector2(0.5f, 1);
        toast.rectTransform.sizeDelta = new Vector2(900, 80);
        toast.rectTransform.anchoredPosition = new Vector2(0, -40);

        // ---------- Ikabit sa QuestUI ----------
        QuestUI ui = canvas.GetComponent<QuestUI>();
        if (ui == null) ui = Undo.AddComponent<QuestUI>(canvas.gameObject);

        ui.panel = panelRt.gameObject;
        ui.openButton = questBtn;
        ui.closeButton = closeBtn;
        ui.scrollRect = scroll;
        ui.toastText = toast;
        ui.slots = slots;
        ui.player = Object.FindObjectOfType<PlayerThrow>();

        EditorUtility.SetDirty(ui);
        EditorSceneManager.MarkSceneDirty(canvas.gameObject.scene);
        Selection.activeGameObject = panelRt.gameObject;

        Debug.Log("Quest panel nagawa na! Ayusin na lang ang itsura (kulay, font, sprite). Kung blangko ang Player sa QuestUI, i-drag mo ito.");
    }

    // ---------- Slot (kaliwa: larawan + stats, kanan: Quest 1 at Quest 2) ----------
    static QuestUI.Slot CreateSlot(Transform parent, string slotName, string titleText)
    {
        RectTransform rt = NewRect(slotName, parent);
        rt.gameObject.AddComponent<Image>().color = SlotColor;

        HorizontalLayoutGroup hlg = rt.gameObject.AddComponent<HorizontalLayoutGroup>();
        hlg.padding = new RectOffset(15, 15, 15, 15);
        hlg.spacing = 15;
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;
        hlg.childForceExpandWidth = false;
        hlg.childForceExpandHeight = true;
        rt.gameObject.AddComponent<LayoutElement>().minHeight = 250;

        // ----- Kaliwa: Larawan (itaas) at Stats (ibaba) -----
        RectTransform left = NewRect("LeftColumn", rt);
        VerticalLayoutGroup leftV = left.gameObject.AddComponent<VerticalLayoutGroup>();
        leftV.spacing = 8;
        leftV.childControlWidth = true;
        leftV.childControlHeight = true;
        leftV.childForceExpandWidth = true;
        leftV.childForceExpandHeight = false;
        LayoutElement leftLe = left.gameObject.AddComponent<LayoutElement>();
        leftLe.preferredWidth = 230;
        leftLe.flexibleWidth = 0;

        RectTransform iconRt = NewRect("IconImage", left);
        Image icon = iconRt.gameObject.AddComponent<Image>();
        icon.preserveAspect = true;
        icon.raycastTarget = false;
        icon.color = new Color(0.8f, 0.7f, 0.5f, 1f); // placeholder hanggang may sprite
        iconRt.gameObject.AddComponent<LayoutElement>().preferredHeight = 150;

        TextMeshProUGUI stats = NewText("StatsText", left, titleText + "\nStats", 22, Brown, TextAlignmentOptions.Left);

        // ----- Kanan: Quest 1 at Quest 2 -----
        RectTransform right = NewRect("RightColumn", rt);
        VerticalLayoutGroup rightV = right.gameObject.AddComponent<VerticalLayoutGroup>();
        rightV.spacing = 12;
        rightV.childControlWidth = true;
        rightV.childControlHeight = true;
        rightV.childForceExpandWidth = true;
        rightV.childForceExpandHeight = false;
        right.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;

        TextMeshProUGUI quest1 = NewText("Quest1Text", right, "Quest 1", 26, Brown, TextAlignmentOptions.Left);
        TextMeshProUGUI quest2 = NewText("Quest2Text", right, "Quest 2", 26, Brown, TextAlignmentOptions.Left);

        // ----- Madilim na takip kapag locked (huling child para nasa ibabaw) -----
        RectTransform overlay = NewRect("LockedOverlay", rt);
        Image overlayImg = overlay.gameObject.AddComponent<Image>();
        overlayImg.color = new Color(0, 0, 0, 0.55f);
        overlayImg.raycastTarget = false;
        overlay.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
        Stretch(overlay);

        QuestUI.Slot slot = new QuestUI.Slot();
        slot.iconImage = icon;
        slot.statsText = stats;
        slot.quest1Text = quest1;
        slot.quest2Text = quest2;
        slot.lockedOverlay = overlay.gameObject;
        return slot;
    }

    // ---------- Mga gamit ----------
    static RectTransform NewRect(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        Undo.RegisterCreatedObjectUndo(go, "Create " + name);
        go.transform.SetParent(parent, false);
        return go.GetComponent<RectTransform>();
    }

    static TextMeshProUGUI NewText(string name, Transform parent, string text, float size, Color color, TextAlignmentOptions align)
    {
        RectTransform rt = NewRect(name, parent);
        TextMeshProUGUI tmp = rt.gameObject.AddComponent<TextMeshProUGUI>();
        tmp.text = text;
        tmp.fontSize = size;
        tmp.color = color;
        tmp.alignment = align;
        tmp.enableWordWrapping = true;
        tmp.raycastTarget = false;
        return tmp;
    }

    static Button NewButton(string name, Transform parent, string label, Vector2 size, out TextMeshProUGUI labelText)
    {
        RectTransform rt = NewRect(name, parent);
        rt.sizeDelta = size;

        Image img = rt.gameObject.AddComponent<Image>();
        img.color = ButtonColor;

        Button btn = rt.gameObject.AddComponent<Button>();
        btn.targetGraphic = img;

        labelText = NewText("Text", rt, label, 28, Color.white, TextAlignmentOptions.Center);
        Stretch(labelText.rectTransform);
        return btn;
    }

    static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }
}