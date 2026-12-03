#if UNITY_EDITOR
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// One-click setup for Level 5, "The Final Test" (blueprint section 4: combine everything, timed, mixed targets, no hints).
/// Menu:  Tools > Tirador > Build Final Test Level (Level 5)
///
/// It builds, inside the scene that is open (it shares its helpers with the other level tools):
///   - a layout, Level_5_Final_Layout, with Zone_1, Zone_2 and Zone_3. Every spawn point is an ordinary empty GameObject you can drag.
///     The player roams freely (no shooting spot) and every sign shows the live distance from the player.
///   - MIXED targets, a few kinds per zone (the game picks one at random each time):
///       Zone 1: plain targets and swinging PENDULUM targets (the first time the player sees a pendulum)
///       Zone 2: sliding rail targets, pendulums and armored 225 J targets
///       Zone 3: armored 324 J targets, rail targets, pendulums and plain targets
///   - a copy of your WindArea for this level (it keeps your wind VFX), with stronger wind that changes direction all the time
///   - the Level 5 entry of the Game Manager: a TIMER, 12 targets (4 per zone), the 5 m shot-distance rule,
///     NO predict questions, NO explain cards and NO miss hints ("no hints unless the player asks"), and the Physics Report lines.
/// Run it again to rebuild: points you moved by hand go back to the positions in this file.
/// Levels 1 to 4 are not touched. Everything except new files can be undone with Ctrl+Z.
/// </summary>
public static class FinalTestLevelBuilder
{
    // ---------------------------------------------------------------- the layout (meters)
    // Same frame as the other level tools: x = forward from the player start, z = sideways, h = height of the point.
    // A pendulum point is where the rope is tied (the target hangs below it), so it is high; a plain or rail point is on the ground.
    private const float PendulumHeight = 3.4f;

    // Zone 1: warm-up. Plain targets and the first pendulum.
    private static readonly EnergyLevelBuilder.Pt[] Z1Plain =
    {
        new EnergyLevelBuilder.Pt("Z1_Plain_Left",  16f,  5f,   0f),
        new EnergyLevelBuilder.Pt("Z1_Plain_Right", 16f, -5f,   0f),
    };
    private static readonly EnergyLevelBuilder.Pt[] Z1Pendulum =
    {
        new EnergyLevelBuilder.Pt("Z1_Pendulum_Center", 19f,  0.4f, PendulumHeight),
        new EnergyLevelBuilder.Pt("Z1_Pendulum_Left",   18f,  4.5f, PendulumHeight),
    };

    // Zone 2: sliding targets, pendulums and the first armored targets.
    private static readonly EnergyLevelBuilder.Pt[] Z2Rail =
    {
        new EnergyLevelBuilder.Pt("Z2_Rail_Left",  21f,  5.5f, 0f),
        new EnergyLevelBuilder.Pt("Z2_Rail_Right", 21f, -5.5f, 0f),
    };
    private static readonly EnergyLevelBuilder.Pt[] Z2Pendulum =
    {
        new EnergyLevelBuilder.Pt("Z2_Pendulum_Left",  22f,  4f,  PendulumHeight),
        new EnergyLevelBuilder.Pt("Z2_Pendulum_Right", 22f, -4f,  PendulumHeight),
    };
    private static readonly EnergyLevelBuilder.Pt[] Z2Armored =
    {
        new EnergyLevelBuilder.Pt("Z2_Armored_Center", 24f,  0.4f, 0f),
        new EnergyLevelBuilder.Pt("Z2_Armored_Left",   18f,  6.5f, 0f),
    };

    // Zone 3: everything together, farthest.
    private static readonly EnergyLevelBuilder.Pt[] Z3Armored =
    {
        new EnergyLevelBuilder.Pt("Z3_Armored_Left",  24f,  5f,  0f),
        new EnergyLevelBuilder.Pt("Z3_Armored_Right", 24f, -5f,  0f),
    };
    private static readonly EnergyLevelBuilder.Pt[] Z3Rail =
    {
        new EnergyLevelBuilder.Pt("Z3_Rail_Center", 25f,  0.4f, 0f),
        new EnergyLevelBuilder.Pt("Z3_Rail_Right",  22f, -6.5f, 0f),
    };
    private static readonly EnergyLevelBuilder.Pt[] Z3Pendulum =
    {
        new EnergyLevelBuilder.Pt("Z3_Pendulum_Center", 23f,  0.4f, PendulumHeight),
    };
    private static readonly EnergyLevelBuilder.Pt[] Z3Plain =
    {
        new EnergyLevelBuilder.Pt("Z3_Plain_Far",  26f,  3f,  0f),
    };

    // ---------------------------------------------------------------- settings (the pressure and the wind)
    private const string LevelName = "Level_5(Final_Test)";
    private const string WindyLevelName = "Level_4(Windy_Day)";
    private const string NewLayoutName = "Level_5_Final_Layout";
    private const string WindName = "WindArea_Level5";
    private const string ArmoredFolder = "Assets/Tirador Assets/Level3 Targets";
    private const int TargetsPerZone = 4;                      // the level is won after 3 x 4 = 12 targets (the "target score")
    private const float TimeLimitSeconds = 210f;               // Game Manager > Levels > Time Limit In Seconds
    private const float EnergyMedium = 225f;
    private const float EnergyHeavy = 324f;

    private const float WindStrength = 4f;
    private const float GustMultiplier = 2f;
    private const float GustInterval = 6f;
    private const float GustDuration = 2.5f;
    private const float DirectionShiftInterval = 10f;
    private static readonly float[] DirectionAngles = { 0f, 180f, 90f };   // right, left, then along the shot

    [MenuItem("Tools/Tirador/Build Final Test Level (Level 5)")]
    public static void Build()
    {
        Scene scene = SceneManager.GetActiveScene();

        GameManagerTirador gm = Object.FindObjectOfType<GameManagerTirador>();
        if (gm == null)
        {
            EditorUtility.DisplayDialog("Final Test", "Could not find the GameManagerTirador in the open scene. Open the Tirador scene first.", "OK");
            return;
        }

        if (!EditorUtility.DisplayDialog("Build Final Test Level (Level 5)",
                "This builds Level 5, The Final Test:\n\n" +
                "- a new layout (" + NewLayoutName + ") with 3 zones of mixed targets (plain, pendulum, rail, armored)\n" +
                "- a copy of your WindArea with a changing wind\n" +
                "- the Level 5 entry of the Game Manager, with a " + TimeLimitSeconds + " second timer and no hints\n\n" +
                "Levels 1 to 4 are not touched.\n" +
                "You can undo the scene changes with Ctrl+Z.",
                "Build", "Cancel"))
            return;

        Undo.IncrementCurrentGroup();
        Undo.SetCurrentGroupName("Build Final Test Level");
        int undoGroup = Undo.GetCurrentGroup();

        Vector3 origin = FindOrigin();

        // 1. Layout and zones (rebuilt clean on every run)
        Transform layout = EnergyLevelBuilder.FindInScene(NewLayoutName);
        if (layout == null)
        {
            GameObject root = new GameObject(NewLayoutName);
            Undo.RegisterCreatedObjectUndo(root, "Build Final Test Level");
            layout = root.transform;
        }
        EnergyLevelBuilder.SetActiveWithUndo(layout.gameObject, true);

        Transform[] zones = new Transform[3];
        for (int i = 0; i < 3; i++)
        {
            string zoneName = "Zone_" + (i + 1);
            Transform z = layout.Find(zoneName);
            if (z == null)
            {
                GameObject go = new GameObject(zoneName);
                Undo.RegisterCreatedObjectUndo(go, "Build Final Test Level");
                go.transform.SetParent(layout, false);
                z = go.transform;
            }
            EnergyLevelBuilder.SetActiveWithUndo(z.gameObject, true);

            // remove everything this tool made before
            for (int c = z.childCount - 1; c >= 0; c--)
            {
                Transform child = z.GetChild(c);
                if (child.name.StartsWith(EnergyLevelBuilder.GeneratedPrefix)) Undo.DestroyObjectImmediate(child.gameObject);
            }
            zones[i] = z;
        }

        // 2. Spawn points (no shooting spot: the player roams, the signs show the live distance from the player)
        var report = new StringBuilder();
        report.AppendLine("[FinalTestLevelBuilder] Spawn point distance from the player start (minimum shot distance = " + EnergyLevelBuilder.MinShotDistance + " m):");

        string g = EnergyLevelBuilder.GeneratedPrefix;
        List<Transform> z1Plain = EnergyLevelBuilder.BuildPoints(Z1Plain, g + "Z1_Plain", zones[0], origin, report, null);
        List<Transform> z1Pend = EnergyLevelBuilder.BuildPoints(Z1Pendulum, g + "Z1_Pendulum", zones[0], origin, report, null);
        List<Transform> z2Rail = EnergyLevelBuilder.BuildPoints(Z2Rail, g + "Z2_Rail", zones[1], origin, report, null);
        List<Transform> z2Pend = EnergyLevelBuilder.BuildPoints(Z2Pendulum, g + "Z2_Pendulum", zones[1], origin, report, null);
        List<Transform> z2Arm = EnergyLevelBuilder.BuildPoints(Z2Armored, g + "Z2_Armored", zones[1], origin, report, null);
        List<Transform> z3Arm = EnergyLevelBuilder.BuildPoints(Z3Armored, g + "Z3_Armored", zones[2], origin, report, null);
        List<Transform> z3Rail = EnergyLevelBuilder.BuildPoints(Z3Rail, g + "Z3_Rail", zones[2], origin, report, null);
        List<Transform> z3Pend = EnergyLevelBuilder.BuildPoints(Z3Pendulum, g + "Z3_Pendulum", zones[2], origin, report, null);
        List<Transform> z3Plain = EnergyLevelBuilder.BuildPoints(Z3Plain, g + "Z3_Plain", zones[2], origin, report, null);

        // 3. Target prefabs
        GameObject plainPrefab = EnergyLevelBuilder.FindPrefab("target", "TIRADOR TARGET PREFAB");
        GameObject railPrefab = EnergyLevelBuilder.FindPrefab("movingTargetRail", "TIRADOR TARGET PREFAB");
        GameObject pendulumPrefab = EnergyLevelBuilder.FindPrefab("Pendulum_Target_Prefab", "TIRADOR TARGET PREFAB");
        GameObject armoredMedium = AssetDatabase.LoadAssetAtPath<GameObject>(ArmoredFolder + "/Armored_" + Mathf.RoundToInt(EnergyMedium) + "J.prefab");
        GameObject armoredHeavy = AssetDatabase.LoadAssetAtPath<GameObject>(ArmoredFolder + "/Armored_" + Mathf.RoundToInt(EnergyHeavy) + "J.prefab");

        if (plainPrefab == null) Debug.LogWarning("[FinalTestLevelBuilder] The 'target' prefab was not found. Set the plain target prefabs in the Game Manager's Spawn Rules by hand.");
        if (railPrefab == null) Debug.LogWarning("[FinalTestLevelBuilder] The 'movingTargetRail' prefab was not found, so plain targets are used for the rail points.");
        if (pendulumPrefab == null) Debug.LogWarning("[FinalTestLevelBuilder] The 'Pendulum_Target_Prefab' prefab was not found, so plain targets are used for the pendulum points.");
        if (armoredMedium == null || armoredHeavy == null)
            Debug.LogWarning("[FinalTestLevelBuilder] The armored prefabs (Armored_225J, Armored_324J) were not found in " + ArmoredFolder + ". Run Tools > Tirador > Build Tough Targets first, or plain targets are used for the armored points.");

        // 4. Point setup: signs measure from the player, and rail / pendulum points turn so the target moves ACROSS the player's view
        SetupPoints(z1Plain, false, null, 0f);
        SetupPoints(z1Pend, true, pendulumPrefab, 0f);
        SetupPointsAll(new[] { z2Rail, z3Rail }, railPrefab, true);
        SetupPoints(z2Pend, true, pendulumPrefab, 0f);
        SetupPoints(z2Arm, false, null, 0f);
        SetupPoints(z3Arm, false, null, 0f);
        SetupPoints(z3Pend, true, pendulumPrefab, 0f);
        SetupPoints(z3Plain, false, null, 0f);

        // 5. Wind (a copy of your WindArea)
        SetupWindArea(layout, origin, report);

        // 6. Lesson screens must exist (they show nothing in this level, but the Game Manager expects them)
        if (Object.FindObjectOfType<LessonUI>(true) == null)
        {
            GameObject lessonGO = new GameObject("LessonUI");
            lessonGO.AddComponent<LessonUI>();
            Undo.RegisterCreatedObjectUndo(lessonGO, "Build Final Test Level");
        }

        // 7. Game Manager entry
        TypeSet types = new TypeSet
        {
            plain = plainPrefab,
            rail = railPrefab != null ? railPrefab : plainPrefab,
            pendulum = pendulumPrefab != null ? pendulumPrefab : plainPrefab,
            armoredMedium = armoredMedium != null ? armoredMedium : plainPrefab,
            armoredHeavy = armoredHeavy != null ? armoredHeavy : plainPrefab,
        };
        int levelIndex = ConfigureGameManager(gm, layout, zones, types,
            z1Plain, z1Pend, z2Rail, z2Pend, z2Arm, z3Arm, z3Rail, z3Pend, z3Plain);
        if (levelIndex < 0)
        {
            EditorUtility.DisplayDialog("Final Test",
                "The layout and the wind were built, but the Game Manager entry could not be found. Build Level 4 first (Tools > Tirador), then run this again. " +
                "It looks for a level named '" + LevelName + "', one whose Layout Parent is 'Level_5_Layout', or the slot after Level 4.", "OK");
            return;
        }

        // 8. An old Level 5 layout (if there was one) is not used any more
        Transform oldLayout = EnergyLevelBuilder.FindInScene("Level_5_Layout");
        if (oldLayout != null && oldLayout != layout) EnergyLevelBuilder.SetActiveWithUndo(oldLayout.gameObject, false);

        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(scene);
        AssetDatabase.SaveAssets();

        Debug.Log(report.ToString());
        Selection.activeTransform = layout;
        EditorGUIUtility.PingObject(layout);

        EditorUtility.DisplayDialog("Final Test",
            "Level 5 (The Final Test) is built.\n\n" +
            "- Spawn points: " + NewLayoutName + " > Zone_1 / Zone_2 / Zone_3. Drag them anywhere (check they are not inside a building). " +
            "Pendulum points are the HEIGHT of the rope knot, so keep them high.\n" +
            "- Wind: select '" + WindName + "' inside " + NewLayoutName + ".\n" +
            "- Game Manager > Levels > Element " + levelIndex + " holds the level. Time Limit In Seconds is the pressure.\n" +
            "- If the Level Select panel has no Level 5 button, add one: UI Manager > Level Play Buttons Element 4, OnClick PlayLevelButton(4).\n\n" +
            "The level is won after " + (TargetsPerZone * 3) + " targets (" + TargetsPerZone + " per zone).", "OK");
    }

    // The same origin the other level tools use, so the player starts in the same circle
    private static Vector3 FindOrigin()
    {
        string[] circles =
        {
            EnergyLevelBuilder.LayoutName + "/" + EnergyLevelBuilder.GeneratedPrefix + "ShootingSpot/ShootingSpot_Circle",
            "Level_3_Tough_Layout/" + EnergyLevelBuilder.GeneratedPrefix + "ShootingSpot/ShootingSpot_Circle",
        };
        for (int i = 0; i < circles.Length; i++)
        {
            Transform circle = EnergyLevelBuilder.FindInScene(circles[i]);
            if (circle != null)
                return new Vector3(circle.position.x - EnergyLevelBuilder.PlayerStartX, circle.position.y - 0.02f, circle.position.z - EnergyLevelBuilder.PlayerStartZ);
        }
        return new Vector3(-9.59f, 0.99f, -0.2f);
    }

    // ---------------------------------------------------------------- spawn points
    private static void SetupPointsAll(List<Transform>[] lists, GameObject prefab, bool rail)
    {
        for (int i = 0; i < lists.Length; i++) SetupPoints(lists[i], !rail, null, 0f, rail, prefab);
    }

    private static void SetupPoints(List<Transform> points, bool pendulum, GameObject pendulumPrefab, float unused)
    {
        SetupPoints(points, pendulum, pendulumPrefab, unused, false, null);
    }

    private static void SetupPoints(List<Transform> points, bool pendulum, GameObject pendulumPrefab, float unused, bool rail, GameObject railPrefab)
    {
        // The rail's track length and the pendulum's swing angle are copied from the prefabs, so the editor preview matches the game
        float railTravel = 4f;
        if (rail && railPrefab != null)
        {
            MovingTargetRail rs = railPrefab.GetComponent<MovingTargetRail>();
            if (rs != null)
            {
                SerializedProperty md = new SerializedObject(rs).FindProperty("moveDistance");
                if (md != null) railTravel = md.floatValue;
            }
        }
        float swing = 45f;
        if (pendulum && pendulumPrefab != null)
        {
            MovingTargetPendulum ps = pendulumPrefab.GetComponent<MovingTargetPendulum>();
            if (ps != null)
            {
                SerializedProperty sa = new SerializedObject(ps).FindProperty("swingAngle");
                if (sa != null) swing = sa.floatValue;
            }
        }

        for (int j = 0; j < points.Count; j++)
        {
            TargetSpawnPointGizmo gizmo = points[j].GetComponent<TargetSpawnPointGizmo>();
            if (gizmo == null) continue;

            gizmo.MeasureFromPlayer = true;

            SerializedObject gso = new SerializedObject(gizmo);
            if (rail)
            {
                gizmo.PointKind = TargetSpawnPointGizmo.Kind.Rail;
                points[j].rotation = Quaternion.Euler(0f, 90f, 0f);   // slides sideways across the player's view
                SerializedProperty rt = gso.FindProperty("railTravel");
                if (rt != null) rt.floatValue = railTravel;
            }
            else if (pendulum)
            {
                gizmo.PointKind = TargetSpawnPointGizmo.Kind.Pendulum;
                points[j].rotation = Quaternion.Euler(0f, 90f, 0f);   // swings sideways across the player's view
                SerializedProperty sw = gso.FindProperty("swingAngle");
                if (sw != null) sw.floatValue = swing;
            }
            gso.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(gizmo);
        }
    }

    // ---------------------------------------------------------------- the wind area
    // A copy of the WindArea of Level 4 (so the wind VFX comes with it), with stronger wind that keeps changing direction.
    // The copy is only active while Level 5 plays, so Level 4 keeps its own settings.
    private static void SetupWindArea(Transform layout, Vector3 origin, StringBuilder report)
    {
        WindZoneTirador wind = null;
        WindZoneTirador source = null;

        WindZoneTirador[] all = Object.FindObjectsOfType<WindZoneTirador>(true);
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i].transform.IsChildOf(layout)) { wind = all[i]; break; }
        }
        if (wind == null)
        {
            // the copy source: the Level 4 wind area if there is one, else any wind area
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i].name == WindName) continue;
                if (source == null) source = all[i];
                Transform l4 = EnergyLevelBuilder.FindInScene("Level_4_Windy_Layout");
                if (l4 != null && all[i].transform.IsChildOf(l4)) { source = all[i]; break; }
            }

            if (source != null)
            {
                GameObject copy = Object.Instantiate(source.gameObject, layout);
                Undo.RegisterCreatedObjectUndo(copy, "Build Final Test Level");
                copy.name = WindName;
                wind = copy.GetComponent<WindZoneTirador>();
                report.AppendLine("[FinalTestLevelBuilder] Copied '" + source.name + "' into " + NewLayoutName + " as '" + WindName + "'.");
            }
            else
            {
                GameObject go = new GameObject(WindName);
                Undo.RegisterCreatedObjectUndo(go, "Build Final Test Level");
                go.transform.SetParent(layout, false);
                wind = go.AddComponent<WindZoneTirador>();
                report.AppendLine("[FinalTestLevelBuilder] No WindArea was found, so a new one was made (add your wind VFX to its Wind Visuals list).");
            }
        }

        Undo.RecordObject(wind.gameObject, "Build Final Test Level");
        wind.gameObject.SetActive(true);
        Undo.RecordObject(wind.transform, "Build Final Test Level");
        wind.transform.SetPositionAndRotation(new Vector3(origin.x + 14f, origin.y + 5f, origin.z + 0.4f), Quaternion.identity);
        wind.transform.localScale = Vector3.one;

        BoxCollider box = wind.GetComponent<BoxCollider>();
        if (box != null)
        {
            Undo.RecordObject(box, "Build Final Test Level");
            box.isTrigger = true;
            box.center = Vector3.zero;
            box.size = new Vector3(60f, 14f, 50f);
        }

        SerializedObject so = new SerializedObject(wind);
        SerializedProperty dir = so.FindProperty("windDirection");
        if (dir != null) dir.vector3Value = new Vector3(0f, 0f, -1f);
        SetFloat(so, "windStrength", WindStrength);
        SetFloat(so, "gustInterval", GustInterval);
        SetFloat(so, "gustDuration", GustDuration);
        SetFloat(so, "gustMultiplier", GustMultiplier);
        SetBool(so, "massAffectsWind", true);
        SetInt(so, "gustsFromZone", 1);                      // wind from the first zone: this is a test, not a lesson
        SetBool(so, "changeDirection", true);
        SetInt(so, "directionShiftFromZone", 1);
        SetFloat(so, "directionShiftInterval", DirectionShiftInterval);
        SetBool(so, "showMissHints", false);                 // no hints in the final test
        SerializedProperty angles = so.FindProperty("directionAngles");
        if (angles != null)
        {
            angles.arraySize = DirectionAngles.Length;
            for (int i = 0; i < DirectionAngles.Length; i++) angles.GetArrayElementAtIndex(i).floatValue = DirectionAngles[i];
        }
        so.ApplyModifiedProperties();
        EditorUtility.SetDirty(wind);
    }

    private static void SetFloat(SerializedObject so, string name, float v) { SerializedProperty p = so.FindProperty(name); if (p != null) p.floatValue = v; }
    private static void SetInt(SerializedObject so, string name, int v) { SerializedProperty p = so.FindProperty(name); if (p != null) p.intValue = v; }
    private static void SetBool(SerializedObject so, string name, bool v) { SerializedProperty p = so.FindProperty(name); if (p != null) p.boolValue = v; }

    // ---------------------------------------------------------------- game manager
    private class TypeSet
    {
        public GameObject plain, rail, pendulum, armoredMedium, armoredHeavy;
    }

    private static int ConfigureGameManager(GameManagerTirador gm, Transform layout, Transform[] zones, TypeSet t,
        List<Transform> z1Plain, List<Transform> z1Pend, List<Transform> z2Rail, List<Transform> z2Pend, List<Transform> z2Arm,
        List<Transform> z3Arm, List<Transform> z3Rail, List<Transform> z3Pend, List<Transform> z3Plain)
    {
        SerializedObject so = new SerializedObject(gm);
        SerializedProperty levels = so.FindProperty("levels");
        if (levels == null || !levels.isArray || levels.arraySize == 0) return -1;

        // The entry: built before (by name), or the one that used an old Level 5 layout (never the Level 2, 3 or 4 entries)
        int index = -1;
        for (int i = 0; i < levels.arraySize && index < 0; i++)
        {
            SerializedProperty n = levels.GetArrayElementAtIndex(i).FindPropertyRelative("levelName");
            if (n != null && n.stringValue == LevelName) index = i;
        }
        Transform candidate = EnergyLevelBuilder.FindInScene("Level_5_Layout");
        if (candidate != null)
        {
            for (int i = 0; i < levels.arraySize && index < 0; i++)
            {
                SerializedProperty entry = levels.GetArrayElementAtIndex(i);
                SerializedProperty n = entry.FindPropertyRelative("levelName");
                if (n != null && (n.stringValue == WindyLevelName || n.stringValue == "Level_3(Tough_Targets)" || n.stringValue == EnergyLevelBuilder.LevelName)) continue;
                SerializedProperty lp = entry.FindPropertyRelative("layoutParent");
                if (lp != null && lp.objectReferenceValue == candidate.gameObject) index = i;
            }
        }

        // Still not found: Level 5 is the slot right after the Level 4 entry made by the Level 4 tool
        if (index < 0)
        {
            int level4 = -1;
            for (int i = 0; i < levels.arraySize && level4 < 0; i++)
            {
                SerializedProperty n = levels.GetArrayElementAtIndex(i).FindPropertyRelative("levelName");
                if (n != null && n.stringValue == WindyLevelName) level4 = i;
            }
            if (level4 < 0) return -1;      // build Level 4 first

            index = level4 + 1;
            if (index >= levels.arraySize)
                levels.InsertArrayElementAtIndex(levels.arraySize - 1);   // a copy of the last level; every field is overwritten below
            index = Mathf.Min(index, levels.arraySize - 1);
            Debug.Log("[FinalTestLevelBuilder] No old Level 5 entry was found, so Game Manager > Levels > Element " + index + " was used for Level 5.");
        }
        else
        {
            Debug.Log("[FinalTestLevelBuilder] Rewrote Game Manager > Levels > Element " + index + " as Level 5.");
        }

        SerializedProperty level = levels.GetArrayElementAtIndex(index);

        EnergyLevelBuilder.SetString(level, "levelName", LevelName);
        EnergyLevelBuilder.SetObj(level, "layoutParent", layout.gameObject);
        EnergyLevelBuilder.SetObj(level, "shootingSpot", null);                   // free roaming
        EnergyLevelBuilder.SetInt(level, "targetsNeededToWin", TargetsPerZone * 3);
        EnergyLevelBuilder.SetBool(level, "isTimedLevel", true);
        EnergyLevelBuilder.SetFloat(level, "timeLimitInSeconds", TimeLimitSeconds);
        EnergyLevelBuilder.SetInt(level, "currentZoneIndex", 0);
        EnergyLevelBuilder.SetFloat(level, "ammoSpawnRadius", 8f);
        EnergyLevelBuilder.SetInt(level, "amountOfAmmoToSpawn", 5);
        EnergyLevelBuilder.SetArrayObjects(level, "zones", new List<Object> { zones[0].gameObject, zones[1].gameObject, zones[2].gameObject });
        EnergyLevelBuilder.SetArrayObjects(level, "targetSpawnPoints", new List<Object>());
        EnergyLevelBuilder.SetArrayObjects(level, "levelTargetPrefabs", new List<Object>());

        EnergyLevelBuilder.SetBool(level, "useRangeMission", true);
        EnergyLevelBuilder.SetFloat(level, "minimumShotDistance", EnergyLevelBuilder.MinShotDistance);
        EnergyLevelBuilder.SetEnum(level, "rangeFailMode", 0);   // HitDoesNotCount
        EnergyLevelBuilder.SetBool(level, "rangeIgnoreHeight", false);
        EnergyLevelBuilder.SetString(level, "missionText", "FINAL TEST\nBreak every target before time runs out.");

        // Spawn rules: each entry is one kind of target with its own spawn points; the game picks one at random each time.
        // Weights: more of the new or harder kinds, so the pendulum is seen early.
        string[] labels =
        {
            "Zone 1 - plain",         "Zone 1 - pendulum",
            "Zone 2 - rail",          "Zone 2 - pendulum",       "Zone 2 - armored 225 J",
            "Zone 3 - armored 324 J", "Zone 3 - rail",           "Zone 3 - pendulum",       "Zone 3 - plain",
        };
        GameObject[] prefabs =
        {
            t.plain,                  t.pendulum,
            t.rail,                   t.pendulum,                t.armoredMedium,
            t.armoredHeavy,           t.rail,                    t.pendulum,                t.plain,
        };
        List<Transform>[] pts =
        {
            z1Plain,                  z1Pend,
            z2Rail,                   z2Pend,                    z2Arm,
            z3Arm,                    z3Rail,                    z3Pend,                    z3Plain,
        };
        int[] zoneOf = { 0, 0, 1, 1, 1, 2, 2, 2, 2 };
        int[] weight = { 1, 2, 2, 2, 1, 2, 2, 2, 1 };

        SerializedProperty rules = level.FindPropertyRelative("spawnRules");
        Dictionary<string, Object> kept = new Dictionary<string, Object>();
        for (int i = 0; i < rules.arraySize; i++)
        {
            SerializedProperty old = rules.GetArrayElementAtIndex(i);
            SerializedProperty l = old.FindPropertyRelative("label");
            SerializedProperty tp = old.FindPropertyRelative("targetPrefab");
            if (l != null && tp != null && tp.objectReferenceValue != null && System.Array.IndexOf(labels, l.stringValue) >= 0)
                kept[l.stringValue] = tp.objectReferenceValue;
        }

        rules.arraySize = labels.Length;
        for (int i = 0; i < labels.Length; i++)
        {
            SerializedProperty el = rules.GetArrayElementAtIndex(i);
            el.FindPropertyRelative("label").stringValue = labels[i];
            Object keptPrefab;
            el.FindPropertyRelative("targetPrefab").objectReferenceValue = kept.TryGetValue(labels[i], out keptPrefab) ? keptPrefab : prefabs[i];
            el.FindPropertyRelative("weight").intValue = weight[i];
            el.FindPropertyRelative("onlyInZone").intValue = zoneOf[i];
            SerializedProperty sp = el.FindPropertyRelative("spawnPoints");
            sp.arraySize = pts[i].Count;
            for (int j = 0; j < pts[i].Count; j++) sp.GetArrayElementAtIndex(j).objectReferenceValue = pts[i][j];
        }

        // Briefings: names only, no teaching (the final test gives no hints)
        string[,] text =
        {
            { "THE FINAL TEST", "Mixed targets, changing wind and a timer." },
            { "ZONE 2",         "Armored targets ahead." },
            { "LAST ZONE",      "Break them all before time runs out." },
        };
        SerializedProperty ann = level.FindPropertyRelative("zoneAnnouncements");
        ann.arraySize = 3;
        for (int i = 0; i < 3; i++)
        {
            SerializedProperty a = ann.GetArrayElementAtIndex(i);
            SerializedProperty ti = a.FindPropertyRelative("zoneTitle");
            SerializedProperty d = a.FindPropertyRelative("zoneDescription");
            SerializedProperty ic = a.FindPropertyRelative("zoneIcon");
            if (ti != null) ti.stringValue = text[i, 0];
            if (d != null) d.stringValue = text[i, 1];
            if (ic != null) ic.objectReferenceValue = null;
        }

        // Physics Report (the win panel shows one of these)
        EnergyLevelBuilder.SetStringArray(level, "takeaways", new[]
        {
            "More pull stores more energy. Pull decides if armor breaks.",
            "At the same energy, a heavier rock flies slower.",
            "Wind is a force. It pushes light rocks more.",
        });
        EnergyLevelBuilder.SetString(level, "nextLevelTeaser", "");

        // No predict questions, no explain cards, nothing locked, random rocks
        SerializedProperty setups = level.FindPropertyRelative("zoneSetups");
        if (setups != null)
        {
            setups.arraySize = 3;
            for (int i = 0; i < 3; i++)
            {
                SerializedProperty z = setups.GetArrayElementAtIndex(i);
                z.FindPropertyRelative("label").stringValue = "Zone " + (i + 1) + " - final test";
                z.FindPropertyRelative("lockedPullPercent").floatValue = 0f;
                z.FindPropertyRelative("clearRocksOnEnter").boolValue = false;
                EnergyLevelBuilder.SetArrayObjects(z, "rockPrefabs", new List<Object>());
                EnergyLevelBuilder.SetString(z, "predictQuestion", "");
                EnergyLevelBuilder.SetStringArray(z, "predictChoices", new string[0]);
                EnergyLevelBuilder.SetInt(z, "correctChoice", 0);
                EnergyLevelBuilder.SetString(z, "explainLine", "");
                EnergyLevelBuilder.SetInt(z, "explainAfterShots", 2);
            }
        }

        so.ApplyModifiedProperties();
        EditorUtility.SetDirty(gm);
        return index;
    }
}
#endif