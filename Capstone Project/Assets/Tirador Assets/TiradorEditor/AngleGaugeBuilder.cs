#if UNITY_EDITOR
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Adds the Angle Gauge (a curved bar with a marker and the angle as a number, next to the player) to the HUD.
/// Menu:  Tools > Tirador > Add Angle Gauge
///
/// - It is put in the same HUD canvas as the old ANGLE text. The two small pictures it needs (a ring and a dot) are made for you.
/// - Everything is a normal object: move and resize it in the Scene window (Rect Tool) or in the Inspector.
///   Outside Play mode the gauge is always visible so you can place it. At play time it only shows while the player pulls the sling.
/// - It offers to delete the old ANGLE text (and swaps it out of the UI Manager's Gameplay HUD Panels list).
/// - If an Angle Gauge already exists, nothing is rebuilt (so your layout is kept). Delete it first if you want a fresh one.
/// </summary>
public static class AngleGaugeBuilder
{
    private const string Folder = "Assets/Tirador Assets/UI/AngleGauge";
    private const string RingPath = Folder + "/AngleRing.png";
    private const string DotPath = Folder + "/AngleDot.png";

    [MenuItem("Tools/Tirador/Add Angle Gauge")]
    public static void Build()
    {
        if (Object.FindObjectOfType<AngleGaugeUI>(true) != null)
        {
            EditorUtility.DisplayDialog("Angle Gauge", "An Angle Gauge already exists in this scene, so nothing was changed (your layout is kept).\n\nDelete it first if you want a fresh one.", "OK");
            return;
        }

        // Where the old angle text lives
        Transform oldAngle = FindByName("ANGLE");
        Transform parent = oldAngle != null ? oldAngle.parent : null;
        if (parent == null)
        {
            Canvas canvas = Object.FindObjectOfType<Canvas>(true);
            if (canvas != null) parent = canvas.rootCanvas.transform;
        }
        if (parent == null)
        {
            EditorUtility.DisplayDialog("Angle Gauge", "Could not find the HUD canvas in the open scene. Open the Tirador scene first.", "OK");
            return;
        }

        bool deleteOld = false;
        if (oldAngle != null)
        {
            deleteOld = EditorUtility.DisplayDialog("Angle Gauge",
                "Found the old angle text ('" + oldAngle.name + "').\n\nDelete it? (Ctrl+Z brings it back.)",
                "Delete it", "Keep it");
        }

        Sprite ring = EnsureSprite(RingPath, 512, true);
        Sprite dot = EnsureSprite(DotPath, 64, false);

        Undo.IncrementCurrentGroup();
        Undo.SetCurrentGroupName("Add Angle Gauge");
        int undoGroup = Undo.GetCurrentGroup();

        // ---- the gauge
        GameObject root = new GameObject("AngleGauge", typeof(RectTransform), typeof(CanvasGroup), typeof(AngleGaugeUI));
        Undo.RegisterCreatedObjectUndo(root, "Add Angle Gauge");
        root.layer = parent.gameObject.layer;
        root.transform.SetParent(parent, false);
        RectTransform rr = (RectTransform)root.transform;
        rr.anchorMin = rr.anchorMax = new Vector2(0.5f, 0.5f);
        rr.pivot = new Vector2(0.5f, 0.5f);
        rr.anchoredPosition = new Vector2(-390f, -60f);   // next to the character; drag it wherever you like
        rr.sizeDelta = new Vector2(300f, 300f);
        if (oldAngle != null) rr.SetSiblingIndex(Mathf.Min(oldAngle.GetSiblingIndex() + 1, parent.childCount - 1));

        Image bg = MakeImage("Arc_Background", root.transform, ring, new Vector2(300f, 300f));
        Image fill = MakeImage("Arc_Fill", root.transform, ring, new Vector2(300f, 300f));
        Image tick = MakeImage("ZeroTick", root.transform, null, new Vector2(24f, 5f));
        tick.color = new Color(1f, 1f, 1f, 0.8f);
        Image mark = MakeImage("Marker", root.transform, dot, new Vector2(38f, 38f));

        // the number, on a small dark pad so it reads on any background
        Image pad = MakeImage("AngleTextPad", root.transform, null, new Vector2(170f, 60f));
        pad.color = new Color(0f, 0f, 0f, 0.45f);
        ((RectTransform)pad.transform).anchoredPosition = new Vector2(-30f, 0f);

        GameObject textGO = new GameObject("AngleText", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        Undo.RegisterCreatedObjectUndo(textGO, "Add Angle Gauge");
        textGO.layer = root.layer;
        textGO.transform.SetParent(pad.transform, false);
        RectTransform tr = (RectTransform)textGO.transform;
        tr.anchorMin = Vector2.zero;
        tr.anchorMax = Vector2.one;
        tr.offsetMin = tr.offsetMax = Vector2.zero;
        TextMeshProUGUI label = textGO.GetComponent<TextMeshProUGUI>();
        label.alignment = TextAlignmentOptions.Center;
        label.fontSize = 40f;
        label.color = new Color(0.95f, 0.90f, 0.82f, 1f);
        label.raycastTarget = false;
        label.enableWordWrapping = false;
        label.text = "20 deg";
        TMP_FontAsset chalk = LessonUI.FindChalkFont();
        if (chalk != null) label.font = chalk;

        // ---- hook the parts to the script
        AngleGaugeUI gauge = root.GetComponent<AngleGaugeUI>();
        SerializedObject so = new SerializedObject(gauge);
        so.FindProperty("arcBackground").objectReferenceValue = bg;
        so.FindProperty("arcFill").objectReferenceValue = fill;
        so.FindProperty("marker").objectReferenceValue = mark.rectTransform;
        so.FindProperty("zeroTick").objectReferenceValue = tick.rectTransform;
        so.FindProperty("angleLabel").objectReferenceValue = label;
        so.ApplyModifiedPropertiesWithoutUndo();

        // ---- swap the old angle text out of the UI Manager's HUD list, then delete it
        if (oldAngle != null && deleteOld)
        {
            UIManagerTirador ui = Object.FindObjectOfType<UIManagerTirador>(true);
            if (ui != null)
            {
                SerializedObject uso = new SerializedObject(ui);
                SerializedProperty list = uso.FindProperty("gameplayHUDPanels");
                if (list != null && list.isArray)
                {
                    for (int i = 0; i < list.arraySize; i++)
                    {
                        SerializedProperty el = list.GetArrayElementAtIndex(i);
                        if (el.objectReferenceValue == oldAngle.gameObject) el.objectReferenceValue = root;
                    }
                    uso.ApplyModifiedProperties();
                }
            }

            Undo.DestroyObjectImmediate(oldAngle.gameObject);
        }

        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(root.scene);
        Selection.activeGameObject = root;
        EditorGUIUtility.PingObject(root);

        EditorUtility.DisplayDialog("Angle Gauge",
            "The Angle Gauge was added to the HUD" + (deleteOld ? " and the old angle text was removed." : ".") + "\n\n" +
            "- Move and resize it in the Scene window (Rect Tool, press T) or in its Rect Transform. Outside Play mode it is always visible.\n" +
            "- Angle range, colors, fade and the preview angle are in the Angle Gauge UI component.\n" +
            "- In the game it only shows while the player pulls the sling.\n\n" +
            "Paste the new PlayerShoot.cs too: it no longer writes the old angle text.", "OK");
    }

    private static Image MakeImage(string name, Transform parent, Sprite sprite, Vector2 size)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        Undo.RegisterCreatedObjectUndo(go, "Add Angle Gauge");
        go.layer = parent.gameObject.layer;
        go.transform.SetParent(parent, false);
        RectTransform rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = size;
        Image img = go.GetComponent<Image>();
        img.sprite = sprite;
        img.raycastTarget = false;
        return img;
    }

    private static Transform FindByName(string name)
    {
        Transform[] all = Object.FindObjectsOfType<Transform>(true);
        for (int i = 0; i < all.Length; i++)
            if (all[i].name == name && all[i].GetComponentInParent<Canvas>(true) != null) return all[i];
        return null;
    }

    // Makes (once) a soft-edged picture: a thin ring for the curve, or a dot for the marker
    private static Sprite EnsureSprite(string path, int size, bool ring)
    {
        Sprite existing = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        if (existing != null) return existing;

        if (!AssetDatabase.IsValidFolder(Folder))
            AssetDatabase.CreateFolder("Assets/Tirador Assets/UI", "AngleGauge");

        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        Color[] px = new Color[size * size];
        float half = size * 0.5f;
        float edge = 1.5f / half;          // soft edge of about 1.5 pixels
        float inner = 0.86f;               // ring: inner size compared to the outer size (the gauge script uses the same number)

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f - half) / half;
                float dy = (y + 0.5f - half) / half;
                float d = Mathf.Sqrt(dx * dx + dy * dy);

                float a = Mathf.Clamp01((1f - d) / edge);                       // outer edge
                if (ring) a *= Mathf.Clamp01((d - inner) / edge);                // inner edge
                px[y * size + x] = new Color(1f, 1f, 1f, a);
            }
        }
        tex.SetPixels(px);
        tex.Apply();

        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path);

        TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer != null)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Bilinear;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }
}
#endif