using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Gives your menus a working settings page: Master volume, Music volume and Fullscreen.
///
/// NO SETUP NEEDED. When a scene loads it looks for a button labelled SETTINGS (or OPTION/OPTIONS), such as the one
/// on the Plaza Hub menu, and makes it open the settings page. If a pause panel has no such button (the Tirador
/// pause panel), it adds an OPTIONS button by copying one of its buttons. The page uses your own button style and
/// font. Volumes are saved and applied again every time the game starts.
/// </summary>
public class PauseOptionsMenu : MonoBehaviour
{
    private const string MasterKey = "TiradorMasterVolume";
    private const string MusicKey = "TiradorMusicVolume";

    [System.Serializable]
    public class SceneButtonRule
    {
        [Tooltip("Scene name, for example: MainScene")]
        public string sceneName;
        [Tooltip("Buttons to hide in this scene. A button is hidden when its name or its text contains one of these words.")]
        public string[] hideButtonsContaining;
    }

    [Header("Where the settings page runs")]
    [Tooltip("Scene names. The settings page is only added in these scenes.")]
    public string[] enabledScenes = { "MainScene", "PLAZA HUB", "Tirador" };

    [Header("Which menu buttons each scene shows")]
    [Tooltip("Add a row per scene. Example: in MainScene hide 'character select' because another button already does that. Spaces and capitals do not matter.")]
    public SceneButtonRule[] sceneButtonRules =
    {
        new SceneButtonRule { sceneName = "MainScene", hideButtonsContaining = new[] { "character select", "restart" } },
        new SceneButtonRule { sceneName = "PLAZA HUB", hideButtonsContaining = new[] { "restart" } },
        new SceneButtonRule { sceneName = "Tirador",   hideButtonsContaining = new[] { "character select" } },
    };

    private static PauseOptionsMenu instance;

    // The settings pages this script built (they sit inside the pause board and cover it while open)
    private static readonly System.Collections.Generic.List<GameObject> builtPages = new System.Collections.Generic.List<GameObject>();

    /// <summary>Closes the built-in settings page if one is open (like pressing BACK). Returns true if it closed one.</summary>
    public static bool CloseOpenPage()
    {
        for (int i = 0; i < builtPages.Count; i++)
        {
            GameObject page = builtPages[i];
            if (page != null && page.activeSelf)
            {
                PlayerPrefs.Save();
                page.SetActive(false);
                return true;
            }
        }
        return false;
    }

    /// <summary>Marks a pause panel that already has the options page, and hides the page whenever the pause panel opens.</summary>
    private class PauseOptionsMarker : MonoBehaviour
    {
        public GameObject optionsPage;
        private void OnEnable()
        {
            if (optionsPage != null) optionsPage.SetActive(false);
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoCreate()
    {
        if (instance != null) return;
        GameObject go = new GameObject("PauseOptionsMenu");
        instance = go.AddComponent<PauseOptionsMenu>();
    }

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            // A copy you placed in a scene carries your edited lists: hand them to the one that is already running.
            instance.enabledScenes = enabledScenes;
            instance.sceneButtonRules = sceneButtonRules;
            Destroy(gameObject);
            return;
        }

        instance = this;
        DontDestroyOnLoad(gameObject);

        ApplySavedAudio();
        SceneManager.sceneLoaded += OnSceneLoaded;
        StartCoroutine(InstallNextFrame());
    }

    private void OnDestroy()
    {
        if (instance == this)
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            instance = null;
        }
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        StartCoroutine(InstallNextFrame());
    }

    private IEnumerator InstallNextFrame()
    {
        yield return null;   // let the scene finish waking up first
        InstallAll();
    }

    // ---------- Saved settings ----------

    private static void ApplySavedAudio()
    {
        AudioListener.volume = PlayerPrefs.GetFloat(MasterKey, 1f);
        MusicManager.SetVolume(PlayerPrefs.GetFloat(MusicKey, 1f));
    }

    // ---------- Finding the pause panel ----------

    private static void InstallAll()
    {
        // 1. Menus that already have a SETTINGS / OPTION button (for example the Plaza Hub menu): wire that button.
        Button[] allButtons = Resources.FindObjectsOfTypeAll<Button>();
        for (int i = 0; i < allButtons.Length; i++)
        {
            Button b = allButtons[i];
            if (b == null) continue;

            // One odd button must never stop the others from being wired (this used to leave SETTINGS doing nothing)
            try { WireIfSettingsButton(b); }
            catch (System.Exception e) { Debug.LogWarning("[PauseOptionsMenu] Skipped the button '" + b.name + "': " + e.Message); }
        }

        // 2. Pause panels without such a button (for example the Tirador pause panel): add an OPTIONS button.
        RectTransform[] all = Resources.FindObjectsOfTypeAll<RectTransform>();
        for (int i = 0; i < all.Length; i++)
        {
            RectTransform rt = all[i];
            if (rt == null) continue;

            Scene scene = rt.gameObject.scene;
            if (!scene.IsValid() || !scene.isLoaded) continue;   // skips prefab assets
            if (!IsEnabledScene(scene)) continue;

            string n = rt.name.ToLowerInvariant();
            if (!n.Contains("pause")) continue;
            if (!(n.Contains("panel") || n.Contains("menu"))) continue;
            if (n.Contains("icon") || n.Contains("bg") || n.Contains("button")) continue;
            if (rt.GetComponent<PauseOptionsMarker>() != null) continue;
            if (AlreadyHasSettings(rt)) continue;   // it has a SETTINGS button already: no second OPTIONS button

            try { Install(rt); }
            catch (System.Exception e) { Debug.LogWarning("[PauseOptionsMenu] Could not add the options page to '" + rt.name + "': " + e.Message); }
        }

        // 3. Hide the buttons this scene should not show
        ApplyHideRules();
    }

    // True when this pause panel already has a SETTINGS / OPTIONS button (ours or yours), so we must not add another
    private static bool AlreadyHasSettings(RectTransform panel)
    {
        if (panel.GetComponentInChildren<PauseOptionsMarker>(true) != null) return true;

        Button[] buttons = panel.GetComponentsInChildren<Button>(true);
        for (int i = 0; i < buttons.Length; i++)
        {
            if (buttons[i] == null) continue;
            if (buttons[i].name == "OptionsButton") return true;
            if (LooksLikeSettingsButton(buttons[i])) return true;
        }
        return false;
    }

    private static void WireIfSettingsButton(Button b)
    {
        Scene scene = b.gameObject.scene;
        if (!scene.IsValid() || !scene.isLoaded) return;
        if (!IsEnabledScene(scene)) return;
        if (!LooksLikeSettingsButton(b)) return;

        // You made your own settings panel (SettingsPanelBinder in this scene): the SETTINGS button just opens it.
        SettingsPanelBinder binder = FindBinder(scene);
        if (binder != null)
        {
            WireToBinder(b, binder);
            return;
        }

        RectTransform board = FindBoard(b);
        if (board == null || board.GetComponent<PauseOptionsMarker>() != null) return;

        WireExistingButton(b, board);
    }

    private static string Normalize(string s)
    {
        return string.IsNullOrEmpty(s) ? "" : s.Replace(" ", "").Replace("_", "").ToLowerInvariant();
    }

    private static bool IsEnabledScene(Scene scene)
    {
        if (instance == null || instance.enabledScenes == null) return false;
        string n = Normalize(scene.name);
        for (int i = 0; i < instance.enabledScenes.Length; i++)
        {
            if (Normalize(instance.enabledScenes[i]) == n) return true;
        }
        return false;
    }

    private static void ApplyHideRules()
    {
        if (instance == null || instance.sceneButtonRules == null) return;

        Button[] all = Resources.FindObjectsOfTypeAll<Button>();
        for (int i = 0; i < all.Length; i++)
        {
            Button b = all[i];
            if (b == null || !b.gameObject.activeSelf) continue;

            Scene scene = b.gameObject.scene;
            if (!scene.IsValid() || !scene.isLoaded) continue;
            if (b.name == "OptionsButton" || b.name == "FullscreenButton" || b.name == "BackButton") continue;

            if (!IsEnabledScene(scene)) continue;

            string[] words = HideWordsFor(scene);
            if (words == null) continue;

            string label = "";
            TMP_Text tmp = b.GetComponentInChildren<TMP_Text>(true);
            if (tmp != null) label = Normalize(tmp.text);
            string n = Normalize(b.name);

            for (int w = 0; w < words.Length; w++)
            {
                string word = Normalize(words[w]);
                if (word.Length == 0) continue;
                if (n.Contains(word) || label.Contains(word))
                {
                    HideButton(b);
                    break;
                }
            }
        }
    }

    private static string[] HideWordsFor(Scene scene)
    {
        string n = Normalize(scene.name);
        for (int i = 0; i < instance.sceneButtonRules.Length; i++)
        {
            SceneButtonRule r = instance.sceneButtonRules[i];
            if (r != null && Normalize(r.sceneName) == n) return r.hideButtonsContaining;
        }
        return null;
    }

    // Hides a button and moves the buttons below it up, so no gap is left in the menu.
    private static void HideButton(Button b)
    {
        RectTransform r = (RectTransform)b.transform;
        Transform parent = b.transform.parent;
        bool stacked = parent != null && parent.GetComponent<LayoutGroup>() == null;

        float gap = 0f;
        System.Collections.Generic.List<RectTransform> below = new System.Collections.Generic.List<RectTransform>();

        if (stacked)
        {
            float nearest = float.MaxValue;
            for (int i = 0; i < parent.childCount; i++)
            {
                RectTransform sibling = parent.GetChild(i) as RectTransform;
                if (sibling == null || sibling == r || !sibling.gameObject.activeSelf) continue;
                if (sibling.GetComponent<Button>() == null) continue;

                float dy = r.anchoredPosition.y - sibling.anchoredPosition.y;
                if (dy > 1f)
                {
                    below.Add(sibling);
                    nearest = Mathf.Min(nearest, dy);
                }
            }
            if (nearest < float.MaxValue) gap = nearest;
        }

        b.gameObject.SetActive(false);

        for (int i = 0; i < below.Count; i++)
        {
            Vector2 p = below[i].anchoredPosition;
            p.y += gap;
            below[i].anchoredPosition = p;
        }
    }

    private static readonly System.Collections.Generic.HashSet<int> wiredButtons = new System.Collections.Generic.HashSet<int>();

    private static SettingsPanelBinder FindBinder(Scene scene)
    {
        SettingsPanelBinder[] binders = Resources.FindObjectsOfTypeAll<SettingsPanelBinder>();
        for (int i = 0; i < binders.Length; i++)
        {
            if (binders[i] != null && binders[i].gameObject.scene == scene) return binders[i];
        }
        return null;
    }

    private static void WireToBinder(Button button, SettingsPanelBinder binder)
    {
        if (binder.openButtons != null)
        {
            for (int i = 0; i < binder.openButtons.Length; i++)
            {
                if (binder.openButtons[i] == button) return;   // you already listed it yourself
            }
        }

        int id = button.GetInstanceID();
        if (wiredButtons.Contains(id)) return;
        wiredButtons.Add(id);

        button.onClick.AddListener(binder.Open);
    }

    private static bool LooksLikeSettingsButton(Button b)
    {
        string n = b.name.ToLowerInvariant();
        if (n == "optionsbutton" || n == "fullscreenbutton" || n == "backbutton") return false;   // our own buttons
        if (b.GetComponentInParent<PauseOptionsMarker>(true) != null && b.transform.parent != null &&
            b.transform.parent.name == "OptionsPage") return false;

        if (n.Contains("setting")) return true;

        TMP_Text label = b.GetComponentInChildren<TMP_Text>(true);
        if (label == null) return false;

        string t = (label.text ?? "").Trim().ToLowerInvariant();
        return t == "settings" || t == "setting" || t == "options" || t == "option" || t.Contains("setting");
    }

    // The board is the panel that holds the menu buttons: the nearest parent that has a picture and is clearly bigger than a button.
    private static RectTransform FindBoard(Button b)
    {
        RectTransform buttonRect = (RectTransform)b.transform;
        Transform t = b.transform.parent;
        RectTransform fallback = t as RectTransform;

        while (t != null)
        {
            RectTransform r = t as RectTransform;
            if (r != null && t.GetComponent<Canvas>() == null)
            {
                Image img = t.GetComponent<Image>();
                if (img != null && img.sprite != null && r.rect.height > buttonRect.rect.height * 2f) return r;
            }
            t = t.parent;
        }
        return fallback;
    }

    private static void WireExistingButton(Button settingsButton, RectTransform board)
    {
        TMP_Text templateLabel = settingsButton.GetComponentInChildren<TMP_Text>(true);
        TMP_FontAsset font = templateLabel != null ? templateLabel.font : null;

        GameObject page = BuildPage(board, settingsButton, font);
        page.SetActive(false);
        builtPages.Add(page);

        settingsButton.onClick.AddListener(() =>
        {
            page.SetActive(true);
            page.transform.SetAsLastSibling();
        });

        PauseOptionsMarker marker = board.gameObject.AddComponent<PauseOptionsMarker>();
        marker.optionsPage = page;
    }

    private static void Install(RectTransform panel)
    {
        Button[] buttons = panel.GetComponentsInChildren<Button>(true);
        if (buttons.Length < 2) return;

        // Pick a button to copy: prefer "Restart", then "Resume", otherwise the first one.
        Button template = null;
        Button resume = null;
        for (int i = 0; i < buttons.Length; i++)
        {
            string bn = buttons[i].name.ToLowerInvariant();
            if (bn.Contains("restart") && template == null) template = buttons[i];
            if (bn.Contains("resume") && resume == null) resume = buttons[i];
        }
        if (template == null) template = resume != null ? resume : buttons[0];
        if (resume == null) resume = buttons[0];

        TMP_Text templateLabel = template.GetComponentInChildren<TMP_Text>(true);
        TMP_FontAsset font = templateLabel != null ? templateLabel.font : null;

        // 1. The OPTIONS button, placed right after Resume
        Button optionsButton = CloneButton(template, template.transform.parent, "OptionsButton", "OPTIONS");
        LayOutButtons(buttons, template, resume, optionsButton);

        SettingsPanelBinder binder = FindBinder(panel.gameObject.scene);
        if (binder != null)
        {
            optionsButton.onClick.AddListener(binder.Open);   // your own panel
            panel.gameObject.AddComponent<PauseOptionsMarker>();
            return;
        }

        // 2. The options page
        GameObject page = BuildPage(panel, template, font);
        page.SetActive(false);
        builtPages.Add(page);

        optionsButton.onClick.AddListener(() =>
        {
            page.SetActive(true);
            page.transform.SetAsLastSibling();
        });

        PauseOptionsMarker marker = panel.gameObject.AddComponent<PauseOptionsMarker>();
        marker.optionsPage = page;
    }

    private static Button CloneButton(Button template, Transform parent, string objectName, string label)
    {
        GameObject copy = Instantiate(template.gameObject, parent);
        copy.name = objectName;
        copy.SetActive(true);

        Button b = copy.GetComponent<Button>();
        b.onClick = new Button.ButtonClickedEvent();   // drops the old Resume/Restart actions, including the ones set in the Inspector
        b.interactable = true;
        SetLabel(copy, label, template);
        return b;
    }

    private static void SetLabel(GameObject buttonObject, string text, Button template)
    {
        TMP_Text tmp = buttonObject.GetComponentInChildren<TMP_Text>(true);
        if (tmp != null)
        {
            tmp.text = text;
            return;
        }

        Text legacy = buttonObject.GetComponentInChildren<Text>(true);
        if (legacy != null)
        {
            legacy.text = text;
            return;
        }

        // The label is part of the button picture: draw our own text on top.
        GameObject go = new GameObject("Label", typeof(RectTransform));
        go.transform.SetParent(buttonObject.transform, false);
        RectTransform r = go.GetComponent<RectTransform>();
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.offsetMin = Vector2.zero;
        r.offsetMax = Vector2.zero;
        TextMeshProUGUI t = go.AddComponent<TextMeshProUGUI>();
        t.text = text;
        t.alignment = TextAlignmentOptions.Center;
        t.enableAutoSizing = true;
        t.fontSizeMin = 10;
        t.fontSizeMax = 60;
        t.color = Color.white;
        t.raycastTarget = false;
    }

    // Makes room for the extra button inside the same board.
    private static void LayOutButtons(Button[] originals, Button template, Button resume, Button added)
    {
        Transform parent = template.transform.parent;

        if (parent.GetComponent<LayoutGroup>() != null)
        {
            added.transform.SetSiblingIndex(resume.transform.GetSiblingIndex() + 1);
            return;
        }

        // Only the buttons that share the template's parent take part in the stack
        System.Collections.Generic.List<RectTransform> stack = new System.Collections.Generic.List<RectTransform>();
        for (int i = 0; i < originals.Length; i++)
        {
            if (originals[i].transform.parent == parent) stack.Add((RectTransform)originals[i].transform);
        }
        if (stack.Count < 2) return;

        stack.Sort((a, b) => b.anchoredPosition.y.CompareTo(a.anchoredPosition.y));

        float top = stack[0].anchoredPosition.y;
        float bottom = stack[stack.Count - 1].anchoredPosition.y;

        int insertAt = stack.IndexOf((RectTransform)resume.transform) + 1;
        if (insertAt <= 0) insertAt = 1;
        stack.Insert(insertAt, (RectTransform)added.transform);

        float spacing = (top - bottom) / (stack.Count - 1);
        RectTransform templateRect = (RectTransform)template.transform;
        float buttonHeight = Mathf.Max(1f, templateRect.rect.height * templateRect.localScale.y);
        float shrink = Mathf.Min(1f, (spacing * 0.96f) / buttonHeight);

        for (int i = 0; i < stack.Count; i++)
        {
            Vector2 p = stack[i].anchoredPosition;
            p.y = top - spacing * i;
            stack[i].anchoredPosition = p;
            stack[i].localScale = stack[i].localScale * shrink;
        }
    }

    // ---------- Options page ----------

    private static GameObject BuildPage(RectTransform panel, Button template, TMP_FontAsset font)
    {
        float k = Mathf.Clamp(panel.rect.height / 746f, 0.4f, 1.6f);   // scales everything to the board size
        Color ink = new Color(0.22f, 0.15f, 0.1f, 1f);

        GameObject pageGO = new GameObject("OptionsPage", typeof(RectTransform), typeof(Image));
        pageGO.transform.SetParent(panel, false);
        RectTransform page = pageGO.GetComponent<RectTransform>();
        page.anchorMin = new Vector2(0.04f, 0.05f);
        page.anchorMax = new Vector2(0.96f, 0.95f);
        page.offsetMin = Vector2.zero;
        page.offsetMax = Vector2.zero;

        // Same paper look as the pause board
        Image bg = pageGO.GetComponent<Image>();
        Image boardImage = panel.GetComponent<Image>();
        bool paperBoard = boardImage != null && boardImage.sprite != null;
        if (paperBoard)
        {
            bg.sprite = boardImage.sprite;
            bg.type = boardImage.type;
            bg.color = new Color(boardImage.color.r, boardImage.color.g, boardImage.color.b, 1f);
        }
        else
        {
            bg.color = new Color(0.96f, 0.9f, 0.8f, 1f);   // plain cream page; buttons get dark text so they can be read
        }
        bg.raycastTarget = true;   // blocks clicks on the pause buttons behind it

        MakeText(page, "Title", "SETTINGS", 72f * k, ink, font, new Vector2(0.5f, 1f), new Vector2(0f, -85f * k), new Vector2(700f * k, 110f * k), TextAlignmentOptions.Center);

        // Master volume
        float master = PlayerPrefs.GetFloat(MasterKey, 1f);
        TMP_Text masterValue = MakeText(page, "MasterValue", Percent(master), 38f * k, ink, font, new Vector2(0.5f, 0.5f), new Vector2(340f * k, 170f * k), new Vector2(150f * k, 60f * k), TextAlignmentOptions.Center);
        MakeText(page, "MasterLabel", "MASTER", 40f * k, ink, font, new Vector2(0.5f, 0.5f), new Vector2(-340f * k, 170f * k), new Vector2(260f * k, 60f * k), TextAlignmentOptions.MidlineLeft);
        MakeSlider(page, new Vector2(20f * k, 170f * k), new Vector2(380f * k, 50f * k), master, v =>
        {
            AudioListener.volume = v;
            PlayerPrefs.SetFloat(MasterKey, v);
            masterValue.text = Percent(v);
        });

        // Music volume
        float music = PlayerPrefs.GetFloat(MusicKey, 1f);
        TMP_Text musicValue = MakeText(page, "MusicValue", Percent(music), 38f * k, ink, font, new Vector2(0.5f, 0.5f), new Vector2(340f * k, 60f * k), new Vector2(150f * k, 60f * k), TextAlignmentOptions.Center);
        MakeText(page, "MusicLabel", "MUSIC", 40f * k, ink, font, new Vector2(0.5f, 0.5f), new Vector2(-340f * k, 60f * k), new Vector2(260f * k, 60f * k), TextAlignmentOptions.MidlineLeft);
        MakeSlider(page, new Vector2(20f * k, 60f * k), new Vector2(380f * k, 50f * k), music, v =>
        {
            MusicManager.SetVolume(v);
            PlayerPrefs.SetFloat(MusicKey, v);
            musicValue.text = Percent(v);
        });

        // Sound effects volume
        float sfx = TiradorSfx.SfxVolume;
        TMP_Text sfxValue = MakeText(page, "SfxValue", Percent(sfx), 38f * k, ink, font, new Vector2(0.5f, 0.5f), new Vector2(340f * k, -50f * k), new Vector2(150f * k, 60f * k), TextAlignmentOptions.Center);
        MakeText(page, "SfxLabel", "SOUND FX", 40f * k, ink, font, new Vector2(0.5f, 0.5f), new Vector2(-340f * k, -50f * k), new Vector2(260f * k, 60f * k), TextAlignmentOptions.MidlineLeft);
        MakeSlider(page, new Vector2(20f * k, -50f * k), new Vector2(380f * k, 50f * k), sfx, v =>
        {
            TiradorSfx.SetSfxVolume(v);
            sfxValue.text = Percent(v);
        });

        // Fullscreen toggle
        Button fullscreen = CloneButton(template, page, "FullscreenButton", FullscreenText());
        PlaceButton(fullscreen, new Vector2(0f, -170f * k), 0.62f * k);
        StyleButtonLabel(fullscreen, !paperBoard, ink);
        fullscreen.onClick.AddListener(() =>
        {
            bool next = !Screen.fullScreen;
            Screen.fullScreen = next;
            SetLabel(fullscreen.gameObject, next ? "FULLSCREEN: ON" : "FULLSCREEN: OFF", template);
        });

        // Back
        Button back = CloneButton(template, page, "BackButton", "BACK");
        PlaceButton(back, new Vector2(0f, -285f * k), 0.62f * k);
        StyleButtonLabel(back, !paperBoard, ink);
        back.onClick.AddListener(() =>
        {
            PlayerPrefs.Save();
            pageGO.SetActive(false);
        });

        return pageGO;
    }

    // Keeps the label on one line, and gives it dark text on the plain cream page.
    private static void StyleButtonLabel(Button b, bool darkText, Color ink)
    {
        TMP_Text t = b.GetComponentInChildren<TMP_Text>(true);
        if (t == null) return;
        t.enableWordWrapping = false;
        t.overflowMode = TextOverflowModes.Overflow;
        if (darkText) t.color = ink;
    }

    private static string Percent(float v)
    {
        return Mathf.RoundToInt(v * 100f) + "%";
    }

    private static string FullscreenText()
    {
        return Screen.fullScreen ? "FULLSCREEN: ON" : "FULLSCREEN: OFF";
    }

    private static void PlaceButton(Button b, Vector2 centerOffset, float scale)
    {
        RectTransform r = (RectTransform)b.transform;
        r.anchorMin = new Vector2(0.5f, 0.5f);
        r.anchorMax = new Vector2(0.5f, 0.5f);
        r.pivot = new Vector2(0.5f, 0.5f);
        r.anchoredPosition = centerOffset;
        r.localScale = Vector3.one * scale;
    }

    private static TMP_Text MakeText(RectTransform parent, string name, string text, float size, Color color, TMP_FontAsset font,
                                     Vector2 anchor, Vector2 position, Vector2 boxSize, TextAlignmentOptions alignment)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);

        RectTransform r = go.GetComponent<RectTransform>();
        r.anchorMin = anchor;
        r.anchorMax = anchor;
        r.pivot = new Vector2(0.5f, 0.5f);
        r.anchoredPosition = position;
        r.sizeDelta = boxSize;

        TextMeshProUGUI t = go.AddComponent<TextMeshProUGUI>();
        t.text = text;
        t.fontSize = size;
        t.color = color;
        t.alignment = alignment;
        t.enableWordWrapping = false;
        t.raycastTarget = false;
        if (font != null) t.font = font;
        return t;
    }

    private static void MakeSlider(RectTransform parent, Vector2 position, Vector2 size, float value, UnityAction<float> onChange)
    {
        GameObject rootGO = new GameObject("Slider", typeof(RectTransform));
        rootGO.transform.SetParent(parent, false);
        RectTransform root = rootGO.GetComponent<RectTransform>();
        root.anchorMin = new Vector2(0.5f, 0.5f);
        root.anchorMax = new Vector2(0.5f, 0.5f);
        root.pivot = new Vector2(0.5f, 0.5f);
        root.anchoredPosition = position;
        root.sizeDelta = size;

        // Track
        RectTransform track = NewRect("Background", root, new Vector2(0f, 0.3f), new Vector2(1f, 0.7f));
        Image trackImage = track.gameObject.AddComponent<Image>();
        trackImage.color = new Color(0.25f, 0.18f, 0.12f, 0.45f);

        // Fill
        RectTransform fillArea = NewRect("Fill Area", root, new Vector2(0f, 0.3f), new Vector2(1f, 0.7f));
        RectTransform fill = NewRect("Fill", fillArea, Vector2.zero, Vector2.one);
        fill.sizeDelta = new Vector2(10f, 0f);
        Image fillImage = fill.gameObject.AddComponent<Image>();
        fillImage.color = new Color(0.27f, 0.62f, 0.27f, 1f);

        // Handle
        RectTransform handleArea = NewRect("Handle Slide Area", root, Vector2.zero, Vector2.one);
        handleArea.offsetMin = new Vector2(14f, 0f);
        handleArea.offsetMax = new Vector2(-14f, 0f);
        RectTransform handle = NewRect("Handle", handleArea, new Vector2(0f, 0f), new Vector2(0f, 1f));
        handle.sizeDelta = new Vector2(28f, 0f);
        Image handleImage = handle.gameObject.AddComponent<Image>();
        handleImage.color = new Color(1f, 0.96f, 0.9f, 1f);

        Slider slider = rootGO.AddComponent<Slider>();
        slider.fillRect = fill;
        slider.handleRect = handle;
        slider.targetGraphic = handleImage;
        slider.direction = Slider.Direction.LeftToRight;
        slider.minValue = 0f;
        slider.maxValue = 1f;
        slider.wholeNumbers = false;
        slider.value = Mathf.Clamp01(value);
        slider.onValueChanged.AddListener(onChange);
    }

    private static RectTransform NewRect(string name, RectTransform parent, Vector2 anchorMin, Vector2 anchorMax)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        RectTransform r = go.GetComponent<RectTransform>();
        r.anchorMin = anchorMin;
        r.anchorMax = anchorMax;
        r.offsetMin = Vector2.zero;
        r.offsetMax = Vector2.zero;
        return r;
    }
}