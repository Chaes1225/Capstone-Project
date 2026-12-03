#if UNITY_EDITOR
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// One-click setup for the new Level 2, "Power and Weight" (the energy lesson).   Menu:  Tools > Tirador > Build Energy Level (Level 2)
///
/// It builds, inside the scene that is open:
///   - Level_2_Energy_Layout with Zone_1 (Station A) and Zone_2 (Station B) and the target spawn points of each station
///   - the new Level 2 entry in the Game Manager, inserted AFTER the tutorial. Your old Level 2, 3 and 4 move down to 3, 4 and 5.
///       Station A: pull farther, fly farther  (free pull, one kind of rock, targets at about 8, 13 and 18 m)
///       Station B: same pull, different rock  (pull locked at 70%, a light and a heavy rock, targets at about 11 m)
///   - the shooting spot (a painted circle where the player starts) and a distance sign next to every target
///   - the lesson texts: predict question, explain line, and the Physics Report sentences (editable in the Game Manager)
///   - a Level Select button for the new level (the last button is copied) and the numbering of all level buttons
/// (Its helpers are shared with ToughTargetsLevelBuilder, the Level 3 tool, so the spawn points, shooting spot and signs look the same in both levels.)
/// Run it again to rebuild the level (spawn points you moved by hand go back to their default place; it never adds a second level).
/// Everything can be undone with Ctrl+Z.
/// </summary>
public static class EnergyLevelBuilder
{
    // Positions are in meters, in the same frame as Level3Builder:
    //   x = forward (away from the player start), z = sideways, h = height above the floor.
    internal struct Pt
    {
        public string name; public float x, z, h;
        public Pt(string n, float x, float z, float h) { name = n; this.x = x; this.z = z; this.h = h; }
    }

    // Station A: three targets in a line, getting farther
    internal static readonly Pt[] StationA =
    {
        new Pt("A_Near_8m",  12f, -1f, 0f),
        new Pt("A_Mid_13m",  17f, -1f, 0f),
        new Pt("A_Far_18m",  22f, -1f, 0f),
    };

    // Station B: three targets at about the same distance (about 11 m)
    internal static readonly Pt[] StationB =
    {
        new Pt("B_Left",    15f,  4f,  0f),
        new Pt("B_Center",  15f,  0.4f, 0f),
        new Pt("B_Right",   15f, -4f,  0f),
    };

    internal const float PlayerStartX = 3.88f;
    internal const float PlayerStartZ = 0.39f;
    internal const float MinShotDistance = 5f;
    internal const float StationBLockedPullPercent = 70f;

    internal const string LevelName = "Level_2(Power_and_Weight)";
    internal const string LayoutName = "Level_2_Energy_Layout";
    internal const string GeneratedPrefix = "Generated_";
    internal const string MaterialFolder = "Assets/Tirador Assets/Level2 Materials";

    [MenuItem("Tools/Tirador/Build Energy Level (Level 2)")]
    public static void Build()
    {
        Scene scene = SceneManager.GetActiveScene();

        GameManagerTirador gm = Object.FindObjectOfType<GameManagerTirador>();
        UIManagerTirador ui = Object.FindObjectOfType<UIManagerTirador>();
        if (gm == null)
        {
            EditorUtility.DisplayDialog("Energy Level", "Could not find the GameManagerTirador in the open scene. Open the Tirador scene first.", "OK");
            return;
        }

        if (!EditorUtility.DisplayDialog("Build Energy Level (Level 2)",
                "This adds the new Level 2 (Power and Weight) after the tutorial.\n\n" +
                "Your old Level 2, 3 and 4 become Levels 3, 4 and 5, and a new Level Select button is added.\n" +
                "If you ran it before, the level is rebuilt instead of added twice.\n\n" +
                "You can undo everything with Ctrl+Z.",
                "Build", "Cancel"))
            return;

        Undo.IncrementCurrentGroup();
        Undo.SetCurrentGroupName("Build Energy Level");
        int undoGroup = Undo.GetCurrentGroup();

        // Same origin the other level builders use
        Vector3 origin = new Vector3(-9.59f, 0.99f, -0.2f);
        Transform level2Zone = FindInScene("Level_2_Layout/Zone_1");
        if (level2Zone != null) origin = level2Zone.position;

        // 1. Layout and zones
        Transform layout = FindInScene(LayoutName);
        if (layout == null)
        {
            GameObject root = new GameObject(LayoutName);
            Undo.RegisterCreatedObjectUndo(root, "Build Energy Level");
            layout = root.transform;
        }
        SetActiveWithUndo(layout.gameObject, true);
        Transform oldSpot = layout.Find(GeneratedPrefix + "ShootingSpot");
        if (oldSpot != null) Undo.DestroyObjectImmediate(oldSpot.gameObject);

        Transform[] zones = new Transform[2];
        string[] zoneNames = { "Zone_1", "Zone_2" };
        for (int i = 0; i < 2; i++)
        {
            Transform z = layout.Find(zoneNames[i]);
            if (z == null)
            {
                GameObject go = new GameObject(zoneNames[i]);
                Undo.RegisterCreatedObjectUndo(go, "Build Energy Level");
                go.transform.SetParent(layout, false);
                z = go.transform;
            }
            SetActiveWithUndo(z.gameObject, true);
            Transform old = z.Find(GeneratedPrefix + "Station" + (i == 0 ? "A" : "B"));
            if (old != null) Undo.DestroyObjectImmediate(old.gameObject);
            zones[i] = z;
        }

        // 2. Spawn points
        GameObject staticPrefab = FindPrefab("target", "TIRADOR TARGET PREFAB");
        if (staticPrefab == null)
            Debug.LogWarning("[EnergyLevelBuilder] The 'target' prefab was not found. The spawn points are built; assign the target prefab in the Game Manager's Spawn Rules by hand.");

        var report = new StringBuilder();
        report.AppendLine("[EnergyLevelBuilder] Spawn point distance from the player start (minimum shot distance = " + MinShotDistance + " m):");

        Transform spot = BuildShootingSpot(layout, origin);
        List<Transform> pointsA = BuildPoints(StationA, GeneratedPrefix + "StationA", zones[0], origin, report, spot);
        List<Transform> pointsB = BuildPoints(StationB, GeneratedPrefix + "StationB", zones[1], origin, report, spot);

        // 2b. Shooting spot (where the player stands) and the lesson screens
        if (Object.FindObjectOfType<LessonUI>(true) == null)
        {
            GameObject lessonGO = new GameObject("LessonUI");
            lessonGO.AddComponent<LessonUI>();
            Undo.RegisterCreatedObjectUndo(lessonGO, "Build Energy Level");
        }

        // 3. Rocks: medium for Station A, lightest + heaviest for Station B (found by the Mass of each pickup's Ammo Type)
        GameObject light, medium, heavy;
        FindRocks(gm, out light, out medium, out heavy);

        // 4. Game Manager entry
        int levelIndex = ConfigureGameManager(gm, layout, zones, pointsA, pointsB, spot, staticPrefab, light, medium, heavy);
        if (levelIndex < 0)
        {
            EditorUtility.DisplayDialog("Energy Level", "The spawn points were built, but the Game Manager's levels could not be filled in. Check the Console.", "OK");
            return;
        }

        // 5. Level Select buttons
        string buttonNote = "";
        if (ui != null) buttonNote = SetupLevelButtons(ui, gm, levelIndex);
        else buttonNote = "The UIManagerTirador was not found, so no Level Select button was added.";

        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(scene);

        Debug.Log(report.ToString());
        Selection.activeTransform = layout;
        EditorGUIUtility.PingObject(layout);

        EditorUtility.DisplayDialog("Energy Level",
            "Level 2 (Power and Weight) is built.\n\n" +
            "- Spawn points: " + LayoutName + " > Zone_1 / Zone_2. Drag them anywhere (check they are not inside a building).\n" +
            "- Game Manager > Levels > Element 1 holds the level. Zone Setups lists the locked pull and the rocks of each station.\n" +
            "- " + buttonNote + "\n\n" +
            "Your saved progress points at the old level numbers. Use Tools > Tirador > Reset Level Progress once so the unlocks start clean.", "OK");
    }

    [MenuItem("Tools/Tirador/Reset Level Progress")]
    public static void ResetProgress()
    {
        PlayerPrefs.DeleteKey("TiradorUnlockedLevel");
        PlayerPrefs.Save();
        Debug.Log("[EnergyLevelBuilder] Level progress reset: only Level 1 is unlocked.");
    }

    // ---------------------------------------------------------------- spawn points
    internal static List<Transform> BuildPoints(Pt[] data, string containerName, Transform zone, Vector3 origin, StringBuilder report, Transform spot)
    {
        GameObject container = new GameObject(containerName);
        Undo.RegisterCreatedObjectUndo(container, "Build Energy Level");
        container.transform.SetParent(zone, false);

        var result = new List<Transform>();
        for (int i = 0; i < data.Length; i++)
        {
            Pt p = data[i];
            Vector3 pos = new Vector3(origin.x + p.x, origin.y + p.h, origin.z + p.z);

            GameObject go = new GameObject("SP_" + p.name);
            Undo.RegisterCreatedObjectUndo(go, "Build Energy Level");
            go.transform.SetParent(container.transform, false);
            go.transform.SetPositionAndRotation(pos, Quaternion.identity);

            TargetSpawnPointGizmo gizmo = go.AddComponent<TargetSpawnPointGizmo>();
            gizmo.PointKind = TargetSpawnPointGizmo.Kind.Static;
            gizmo.Label = p.name;
            EditorUtility.SetDirty(gizmo);

            float dx = p.x - PlayerStartX;
            float dz = p.z - PlayerStartZ;
            float dist = Mathf.Sqrt(dx * dx + dz * dz);
            report.AppendLine("  " + p.name.PadRight(16) + dist.ToString("0.0") + " m");

            // Distance sign above the point. It is a child of the point and follows the shooting spot by itself
            TextMeshPro sign = MakeWorldText(Mathf.RoundToInt(dist) + " m", go.transform,
                                             pos + Vector3.up * 1.4f, 90f, 5f, new Color(1f, 0.93f, 0.7f, 1f));
            SerializedObject gizmoSO = new SerializedObject(gizmo);
            SerializedProperty fromProp = gizmoSO.FindProperty("distanceFrom");
            SerializedProperty signProp = gizmoSO.FindProperty("distanceSign");
            if (fromProp != null) fromProp.objectReferenceValue = spot;
            if (signProp != null) signProp.objectReferenceValue = sign;
            gizmoSO.ApplyModifiedPropertiesWithoutUndo();

            result.Add(go.transform);
        }
        return result;
    }

    // ---------------------------------------------------------------- rocks
    internal static void FindRocks(GameManagerTirador gm, out GameObject light, out GameObject medium, out GameObject heavy)
    {
        light = medium = heavy = null;
        if (gm.ammoPrefabs == null) return;

        float minMass = float.MaxValue, maxMass = float.MinValue, bestMediumGap = float.MaxValue;
        for (int i = 0; i < gm.ammoPrefabs.Length; i++)
        {
            GameObject prefab = gm.ammoPrefabs[i];
            if (prefab == null) continue;

            AmmoPickup pickup = prefab.GetComponentInChildren<AmmoPickup>(true);
            if (pickup == null || pickup.ammoType == null) continue;

            float mass = pickup.ammoType.mass;
            if (mass < minMass) { minMass = mass; light = prefab; }
            if (mass > maxMass) { maxMass = mass; heavy = prefab; }
            float gap = Mathf.Abs(mass - 1.8f);
            if (gap < bestMediumGap) { bestMediumGap = gap; medium = prefab; }
        }

        if (light == null || medium == null || heavy == null)
            Debug.LogWarning("[EnergyLevelBuilder] Could not read the rock masses from the Game Manager's Ammo Prefabs. Set the rocks by hand in Zone Setups.");
        else if (light == heavy)
            Debug.LogWarning("[EnergyLevelBuilder] The Game Manager has only one kind of rock, so Station B cannot compare a light and a heavy rock.");
    }

    // ---------------------------------------------------------------- game manager
    internal static int ConfigureGameManager(GameManagerTirador gm, Transform layout, Transform[] zones,
        List<Transform> pointsA, List<Transform> pointsB, Transform spot, GameObject staticPrefab,
        GameObject light, GameObject medium, GameObject heavy)
    {
        SerializedObject so = new SerializedObject(gm);
        SerializedProperty levels = so.FindProperty("levels");
        if (levels == null || !levels.isArray || levels.arraySize == 0) return -1;

        // Already built before? Then rebuild that entry. Otherwise insert it right after the tutorial.
        int index = -1;
        for (int i = 0; i < levels.arraySize; i++)
        {
            SerializedProperty n = levels.GetArrayElementAtIndex(i).FindPropertyRelative("levelName");
            if (n != null && n.stringValue == LevelName) { index = i; break; }
        }
        if (index < 0)
        {
            index = 1;
            levels.InsertArrayElementAtIndex(1);   // a copy of the old Level 2; every field is overwritten below
        }

        SerializedProperty level = levels.GetArrayElementAtIndex(index);

        level.FindPropertyRelative("levelName").stringValue = LevelName;
        SetObj(level, "layoutParent", layout.gameObject);
        SetObj(level, "shootingSpot", spot);
        SetInt(level, "targetsNeededToWin", pointsA.Count + pointsB.Count);
        SetBool(level, "isTimedLevel", false);
        SetFloat(level, "timeLimitInSeconds", 300f);
        SetArrayObjects(level, "targetSpawnPoints", new List<Object>());
        SetFloat(level, "ammoSpawnRadius", 8f);
        SetInt(level, "amountOfAmmoToSpawn", 4);
        SetInt(level, "currentZoneIndex", 0);
        SetArrayObjects(level, "zones", new List<Object> { zones[0].gameObject, zones[1].gameObject });
        SetArrayObjects(level, "levelTargetPrefabs", new List<Object>());

        SetBool(level, "useRangeMission", true);
        SetFloat(level, "minimumShotDistance", MinShotDistance);
        SetEnum(level, "rangeFailMode", 0);   // HitDoesNotCount
        SetBool(level, "rangeIgnoreHeight", false);
        SetString(level, "missionText", "Watch the ENERGY bar and the speed.\nHit all the targets.");

        // Spawn rules: one rule per station (kept prefab if you changed it before)
        SerializedProperty rules = level.FindPropertyRelative("spawnRules");
        Dictionary<string, Object> kept = new Dictionary<string, Object>();
        for (int i = 0; i < rules.arraySize; i++)
        {
            SerializedProperty old = rules.GetArrayElementAtIndex(i);
            SerializedProperty l = old.FindPropertyRelative("label");
            SerializedProperty tp = old.FindPropertyRelative("targetPrefab");
            if (l != null && tp != null && tp.objectReferenceValue != null && l.stringValue.StartsWith("Station"))
                kept[l.stringValue] = tp.objectReferenceValue;
        }

        string[] labels = { "Station A - targets getting farther", "Station B - same pull" };
        List<Transform>[] pts = { pointsA, pointsB };
        rules.arraySize = 2;
        for (int i = 0; i < 2; i++)
        {
            SerializedProperty el = rules.GetArrayElementAtIndex(i);
            el.FindPropertyRelative("label").stringValue = labels[i];
            Object keptPrefab;
            el.FindPropertyRelative("targetPrefab").objectReferenceValue =
                kept.TryGetValue(labels[i], out keptPrefab) ? keptPrefab : staticPrefab;
            el.FindPropertyRelative("weight").intValue = 1;
            el.FindPropertyRelative("onlyInZone").intValue = i;
            SerializedProperty sp = el.FindPropertyRelative("spawnPoints");
            sp.arraySize = pts[i].Count;
            for (int j = 0; j < pts[i].Count; j++) sp.GetArrayElementAtIndex(j).objectReferenceValue = pts[i][j];
        }

        // Briefings (shown when each station starts)
        string[,] text =
        {
            { "STATION A: PULL FARTHER",
              "Pulling the sling stores energy. Watch the STORED ENERGY bar. A longer pull stores more, and the rock flies faster. Hit the near, middle and far targets." },
            { "STATION B: SAME PULL, DIFFERENT ROCK",
              "Your pull is locked, so both rocks get the same energy. Try the light rock and the heavy rock and compare the speed. Same energy, more mass, less speed." },
        };
        SerializedProperty ann = level.FindPropertyRelative("zoneAnnouncements");
        ann.arraySize = 2;
        for (int i = 0; i < 2; i++)
        {
            SerializedProperty a = ann.GetArrayElementAtIndex(i);
            SerializedProperty t = a.FindPropertyRelative("zoneTitle");
            SerializedProperty d = a.FindPropertyRelative("zoneDescription");
            SerializedProperty ic = a.FindPropertyRelative("zoneIcon");
            if (t != null) t.stringValue = text[i, 0];
            if (d != null) d.stringValue = text[i, 1];
            if (ic != null) ic.objectReferenceValue = null;
        }

        SetStringArray(level, "takeaways", new[]
        {
            "Pulling the sling stores energy. A longer pull stores more.",
            "When you let go, stored energy turns into motion energy.",
            "With the same energy, a heavier rock moves slower.",
        });

        // Teaching stations: locked pull and rocks per zone
        SerializedProperty setups = level.FindPropertyRelative("zoneSetups");
        if (setups != null)
        {
            setups.arraySize = 2;

            SerializedProperty sa = setups.GetArrayElementAtIndex(0);
            sa.FindPropertyRelative("label").stringValue = "Station A - free pull";
            sa.FindPropertyRelative("lockedPullPercent").floatValue = 0f;
            sa.FindPropertyRelative("clearRocksOnEnter").boolValue = true;
            SetArrayObjects(sa, "rockPrefabs", medium != null ? new List<Object> { medium, medium, medium, medium } : new List<Object>());
            SetString(sa, "predictQuestion", "You pull the sling farther back. What happens to the rock's speed?");
            SetStringArray(sa, "predictChoices", new[] { "It gets slower", "It stays the same", "It gets faster" });
            SetInt(sa, "correctChoice", 2);
            SetString(sa, "explainLine", "A longer pull stores more energy, and more energy gives the rock more speed.");
            SetInt(sa, "explainAfterShots", 3);

            SerializedProperty sb = setups.GetArrayElementAtIndex(1);
            sb.FindPropertyRelative("label").stringValue = "Station B - locked pull";
            sb.FindPropertyRelative("lockedPullPercent").floatValue = StationBLockedPullPercent;
            sb.FindPropertyRelative("clearRocksOnEnter").boolValue = true;
            SetArrayObjects(sb, "rockPrefabs", (light != null && heavy != null) ? new List<Object> { light, heavy, light, heavy } : new List<Object>());
            SetString(sb, "predictQuestion", "The pull is locked, so both rocks get the same energy. Which rock will fly faster?");
            SetStringArray(sb, "predictChoices", new[] { "The light rock", "The heavy rock", "Both the same" });
            SetInt(sb, "correctChoice", 0);
            SetString(sb, "explainLine", "Same energy, more mass, less speed. A heavy rock needs more energy to move as fast.");
            SetInt(sb, "explainAfterShots", 2);
        }

        so.ApplyModifiedProperties();
        EditorUtility.SetDirty(gm);
        return index;
    }

    // ---------------------------------------------------------------- level select buttons
    internal static string SetupLevelButtons(UIManagerTirador ui, GameManagerTirador gm, int levelIndex)
    {
        SerializedObject so = new SerializedObject(ui);
        SerializedProperty arr = so.FindProperty("levelPlayButtons");
        if (arr == null || !arr.isArray || arr.arraySize == 0)
            return "No Level Select buttons were found in the UI Manager, so none was added.";

        var buttons = new List<Button>();
        for (int i = 0; i < arr.arraySize; i++)
        {
            Button b = arr.GetArrayElementAtIndex(i).objectReferenceValue as Button;
            if (b != null) buttons.Add(b);
        }
        if (buttons.Count == 0) return "The Level Select button list is empty, so none was added.";

        string note;
        int totalLevels = gm.levels != null ? gm.levels.Length : buttons.Count;
        // The Game Manager was edited through a SerializedObject, so read the new length from it
        SerializedProperty lv = new SerializedObject(gm).FindProperty("levels");
        if (lv != null) totalLevels = lv.arraySize;

        if (buttons.Count < totalLevels)
        {
            Button source = buttons[buttons.Count - 1];
            Transform parent = source.transform.parent;

            GameObject clone = Object.Instantiate(source.gameObject, parent);
            clone.name = source.name + " (Energy Level)";
            Undo.RegisterCreatedObjectUndo(clone, "Build Energy Level");
            Button cloneButton = clone.GetComponent<Button>();

            int insertAt = Mathf.Min(levelIndex, buttons.Count);
            var original = new List<Button>(buttons);
            buttons.Insert(insertAt, cloneButton);

            bool hasLayout = parent.GetComponent<LayoutGroup>() != null;
            if (hasLayout)
            {
                clone.transform.SetSiblingIndex(original[Mathf.Min(insertAt, original.Count - 1)].transform.GetSiblingIndex());
                note = "A new Level Select button was added (the panel has a layout group, so it is placed in order).";
            }
            else if (original.Count >= 2)
            {
                // Move every button one slot along the line your buttons already follow; the last one goes one step past the end.
                var positions = new List<Vector2>();
                for (int i = 0; i < original.Count; i++) positions.Add(((RectTransform)original[i].transform).anchoredPosition);
                Vector2 step = positions[positions.Count - 1] - positions[positions.Count - 2];
                positions.Add(positions[positions.Count - 1] + step);

                for (int i = 0; i < buttons.Count; i++)
                {
                    RectTransform rt = (RectTransform)buttons[i].transform;
                    Undo.RecordObject(rt, "Build Energy Level");
                    rt.anchoredPosition = positions[i];
                }
                note = "A new Level Select button was added and the buttons were moved one slot along. Check that the last button is inside the panel, and drag it if it is not.";
            }
            else
            {
                note = "A new Level Select button was added on top of the old one. Drag it to its place.";
            }

            arr.arraySize = buttons.Count;
            for (int i = 0; i < buttons.Count; i++) arr.GetArrayElementAtIndex(i).objectReferenceValue = buttons[i];
            so.ApplyModifiedProperties();
        }
        else
        {
            note = "The Level Select buttons already match the number of levels, so none was added.";
        }

        RenumberButtons(buttons);
        EditorUtility.SetDirty(ui);
        return note;
    }

    // Each button plays its own level number, and its label shows the same number.
    internal static void RenumberButtons(List<Button> buttons)
    {
        for (int i = 0; i < buttons.Count; i++)
        {
            SerializedObject bo = new SerializedObject(buttons[i]);
            SerializedProperty calls = bo.FindProperty("m_OnClick.m_PersistentCalls.m_Calls");
            if (calls != null)
            {
                for (int c = 0; c < calls.arraySize; c++)
                {
                    SerializedProperty call = calls.GetArrayElementAtIndex(c);
                    if (call.FindPropertyRelative("m_MethodName").stringValue == "PlayLevelButton")
                        call.FindPropertyRelative("m_Arguments.m_IntArgument").intValue = i;
                }
                bo.ApplyModifiedProperties();
            }

            // Label: replace the first number in the button's text with the level number
            Regex digits = new Regex("\\d+");
            TMP_Text[] tmps = buttons[i].GetComponentsInChildren<TMP_Text>(true);
            for (int t = 0; t < tmps.Length; t++)
            {
                if (!digits.IsMatch(tmps[t].text)) continue;
                Undo.RecordObject(tmps[t], "Build Energy Level");
                tmps[t].text = digits.Replace(tmps[t].text, (i + 1).ToString(), 1);
                EditorUtility.SetDirty(tmps[t]);
                break;
            }
            Text[] legacy = buttons[i].GetComponentsInChildren<Text>(true);
            for (int t = 0; t < legacy.Length; t++)
            {
                if (!digits.IsMatch(legacy[t].text)) continue;
                Undo.RecordObject(legacy[t], "Build Energy Level");
                legacy[t].text = digits.Replace(legacy[t].text, (i + 1).ToString(), 1);
                EditorUtility.SetDirty(legacy[t]);
                break;
            }
        }
    }

    // ---------------------------------------------------------------- helpers
    internal static void SetInt(SerializedProperty parent, string name, int value)
    {
        SerializedProperty p = parent.FindPropertyRelative(name);
        if (p != null && p.propertyType == SerializedPropertyType.Integer) p.intValue = value;
    }

    internal static void SetFloat(SerializedProperty parent, string name, float value)
    {
        SerializedProperty p = parent.FindPropertyRelative(name);
        if (p != null && p.propertyType == SerializedPropertyType.Float) p.floatValue = value;
    }

    internal static void SetBool(SerializedProperty parent, string name, bool value)
    {
        SerializedProperty p = parent.FindPropertyRelative(name);
        if (p != null) p.boolValue = value;
    }

    internal static void SetEnum(SerializedProperty parent, string name, int value)
    {
        SerializedProperty p = parent.FindPropertyRelative(name);
        if (p != null) p.enumValueIndex = value;
    }

    internal static void SetString(SerializedProperty parent, string name, string value)
    {
        SerializedProperty p = parent.FindPropertyRelative(name);
        if (p != null) p.stringValue = value;
    }

    internal static void SetObj(SerializedProperty parent, string name, Object value)
    {
        SerializedProperty p = parent.FindPropertyRelative(name);
        if (p != null) p.objectReferenceValue = value;
    }

    internal static void SetStringArray(SerializedProperty parent, string name, string[] values)
    {
        SerializedProperty arr = parent.FindPropertyRelative(name);
        if (arr == null || !arr.isArray) return;
        arr.arraySize = values.Length;
        for (int i = 0; i < values.Length; i++) arr.GetArrayElementAtIndex(i).stringValue = values[i];
    }

    // ---------------------------------------------------------------- shooting spot and signs
    internal static Transform BuildShootingSpot(Transform layout, Vector3 origin)
    {
        GameObject container = new GameObject(GeneratedPrefix + "ShootingSpot");
        Undo.RegisterCreatedObjectUndo(container, "Build Energy Level");
        container.transform.SetParent(layout, false);

        Vector3 spotPos = new Vector3(origin.x + PlayerStartX, origin.y + 0.02f, origin.z + PlayerStartZ);

        GameObject disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        disc.name = "ShootingSpot_Circle";
        Undo.RegisterCreatedObjectUndo(disc, "Build Energy Level");
        disc.transform.SetParent(container.transform, false);
        disc.transform.position = spotPos;
        disc.transform.localScale = new Vector3(2.4f, 0.01f, 2.4f);
        Collider col = disc.GetComponent<Collider>();
        if (col != null) Object.DestroyImmediate(col);   // never blocks the player or the rocks

        Material mat = GetSpotMaterial();
        if (mat != null) disc.GetComponent<Renderer>().sharedMaterial = mat;

        // A sign ahead of the spot, readable from where the player stands
        MakeWorldText("SHOOT FROM THE CIRCLE", container.transform,
                      new Vector3(spotPos.x + 2.2f, origin.y + 1.5f, spotPos.z + 1.6f), 90f, 4f, new Color(1f, 0.85f, 0.35f, 1f));

        return disc.transform;
    }

    internal static Material GetSpotMaterial()
    {
        string path = MaterialFolder + "/ShootingSpot.mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat != null) return mat;

        if (!AssetDatabase.IsValidFolder(MaterialFolder))
            AssetDatabase.CreateFolder("Assets/Tirador Assets", "Level2 Materials");

        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) shader = Shader.Find("Unlit/Color");
        if (shader == null) shader = Shader.Find("Standard");
        if (shader == null) return null;

        mat = new Material(shader);
        Color c = new Color(1f, 0.78f, 0.25f, 1f);
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", c);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", c);
        AssetDatabase.CreateAsset(mat, path);
        return mat;
    }

    // 3D text in the world (a sign). yaw 90 = readable by a player who looks toward +x.
    internal static TextMeshPro MakeWorldText(string text, Transform parent, Vector3 position, float yaw, float fontSize, Color color)
    {
        GameObject go = new GameObject("Sign_" + text);
        Undo.RegisterCreatedObjectUndo(go, "Build Energy Level");
        go.transform.SetParent(parent, false);
        go.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));

        TextMeshPro tmp = go.AddComponent<TextMeshPro>();
        tmp.text = text;
        tmp.fontSize = fontSize;
        tmp.fontStyle = FontStyles.Bold;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = color;
        tmp.enableWordWrapping = false;
        tmp.outlineWidth = 0.2f;
        tmp.outlineColor = Color.black;

        TMP_FontAsset chalk = FindChalkFontAsset();
        if (chalk != null) tmp.font = chalk;
        return tmp;
    }

    internal static TMP_FontAsset FindChalkFontAsset()
    {
        string[] guids = AssetDatabase.FindAssets("Chalk t:TMP_FontAsset");
        for (int i = 0; i < guids.Length; i++)
        {
            TMP_FontAsset f = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(AssetDatabase.GUIDToAssetPath(guids[i]));
            if (f != null) return f;
        }
        return null;
    }

    internal static void SetArrayObjects(SerializedProperty parent, string name, List<Object> values)
    {
        SerializedProperty arr = parent.FindPropertyRelative(name);
        if (arr == null || !arr.isArray) return;
        arr.arraySize = values.Count;
        for (int i = 0; i < values.Count; i++) arr.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
    }

    internal static void SetActiveWithUndo(GameObject go, bool active)
    {
        if (go.activeSelf == active) return;
        Undo.RecordObject(go, "Build Energy Level");
        go.SetActive(active);
    }

    // Finds an object by path in the open scene, including objects that are switched off.
    internal static Transform FindInScene(string path)
    {
        string[] parts = path.Split('/');
        GameObject[] roots = SceneManager.GetActiveScene().GetRootGameObjects();
        for (int r = 0; r < roots.Length; r++)
        {
            if (roots[r].name != parts[0]) continue;

            Transform t = roots[r].transform;
            for (int i = 1; i < parts.Length && t != null; i++) t = t.Find(parts[i]);
            if (t != null) return t;
        }
        return null;
    }

    internal static GameObject FindPrefab(string prefabName, string preferredFolderPart)
    {
        string[] guids = AssetDatabase.FindAssets(prefabName + " t:Prefab");
        GameObject fallback = null;

        for (int i = 0; i < guids.Length; i++)
        {
            string path = AssetDatabase.GUIDToAssetPath(guids[i]);
            if (System.IO.Path.GetFileNameWithoutExtension(path) != prefabName) continue;

            GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (asset == null) continue;

            if (path.Contains(preferredFolderPart)) return asset;
            if (fallback == null) fallback = asset;
        }
        return fallback;
    }
}
#endif