#if UNITY_EDITOR
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// One-click setup for Level 4, "Windy Day" (blueprint section 4: the same wind force pushes a light rock more, F = ma).
/// Menu:  Tools > Tirador > Build Windy Day Level (Level 4)
///
/// It builds, inside the scene that is open (it shares its helpers with the Level 2 and Level 3 tools):
///   - a layout, Level_4_Windy_Layout, with Zone_1, Zone_2 and Zone_3 and the target spawn points of each zone
///     (every point is an ordinary empty GameObject you can drag), a distance sign by every target (live distance from the player; there is NO shooting spot, the player roams freely)
///   - your existing WindArea (the object with the WindZoneTirador script) is MOVED into the new layout, resized to cover the range and set up:
///       Zone 1: steady wind, no gusts          the player learns to read the arrow and the drift number
///       Zone 2: gusts start                    the wind blows harder for a moment
///       Zone 3: the wind also turns around     right, then left, every few seconds ("Wind turning!" warning), and the targets MOVE (rail targets)
///     If the scene has no WindArea, a new one is made.
///   - the Level 4 entry of the Game Manager: a TIMER (the pressure), 9 targets (3 per zone), the 5 m shot-distance rule,
///     the predict questions, explain lines, briefings (all under 15 words), the Physics Report lines and the teaser.
/// Your old windy layout is switched off, not deleted. Delete it when you are happy.
/// Run it again to rebuild: points you moved by hand go back to the positions in this file; the wind numbers in the Inspector are kept
/// only until you run it again, so change them in the Inspector after the last run.
/// Everything except new files can be undone with Ctrl+Z.
/// </summary>
public static class WindyDayLevelBuilder
{
    // ---------------------------------------------------------------- the layout (meters)
    // Same frame as the Level 2 and Level 3 tools:  x = forward (away from the player start), z = sideways, h = height above the floor.
    // The player stands in the circle at x = 3.88, z = 0.39, so a point at x = 15 is about 11 m away.
    // Targets are spread sideways so the wind decides which side the player aims at.

    // Zone 1: about 11 to 12 m. Steady wind.
    private static readonly EnergyLevelBuilder.Pt[] Zone1 =
    {
        new EnergyLevelBuilder.Pt("Z1_Left",    15f,  4f,   0f),
        new EnergyLevelBuilder.Pt("Z1_Center",  16f,  0.4f, 0f),
        new EnergyLevelBuilder.Pt("Z1_Right",   15f, -4f,   0f),
    };

    // Zone 2: about 15 to 17 m. Gusts. Four points for three targets, so it is not always the same.
    private static readonly EnergyLevelBuilder.Pt[] Zone2 =
    {
        new EnergyLevelBuilder.Pt("Z2_Left",    19f,  5f,   0f),
        new EnergyLevelBuilder.Pt("Z2_Right",   19f, -5f,   0f),
        new EnergyLevelBuilder.Pt("Z2_Mid",     21f, -2f,   0f),
        new EnergyLevelBuilder.Pt("Z2_Center",  20f,  0.4f, 0f),
    };

    // Zone 3: about 19 to 21 m. Gusts, the wind changes direction, and the targets MOVE (they slide sideways on a rail).
    // Three points for three targets, spaced so the sliding paths never cross.
    private static readonly EnergyLevelBuilder.Pt[] Zone3 =
    {
        new EnergyLevelBuilder.Pt("Z3_Left",   23f,  5.5f, 0f),
        new EnergyLevelBuilder.Pt("Z3_Center", 25f,  0.4f, 0f),
        new EnergyLevelBuilder.Pt("Z3_Right",  23f, -5.5f, 0f),
    };

    // ---------------------------------------------------------------- settings (the pressure and the wind)
    private const string LevelName = "Level_4(Windy_Day)";
    private const string ToughLevelName = "Level_3(Tough_Targets)";
    private const string NewLayoutName = "Level_4_Windy_Layout";
    private const int TargetsPerZone = 3;                      // the level is won after 3 x 3 = 9 targets
    private const float TimeLimitSeconds = 180f;               // the pressure. Change it in Game Manager > Levels > Time Limit In Seconds

    private const float WindStrength = 3f;                     // m/s^2 for a rock of the reference mass (the Wind Area's Wind Strength)
    private const float GustMultiplier = 1.8f;
    private const float GustInterval = 7f;
    private const float GustDuration = 2.5f;
    private const float DirectionShiftInterval = 12f;
    private const float ReferenceMass = 2f;

    [MenuItem("Tools/Tirador/Build Windy Day Level (Level 4)")]
    public static void Build()
    {
        Scene scene = SceneManager.GetActiveScene();

        GameManagerTirador gm = Object.FindObjectOfType<GameManagerTirador>();
        if (gm == null)
        {
            EditorUtility.DisplayDialog("Windy Day", "Could not find the GameManagerTirador in the open scene. Open the Tirador scene first.", "OK");
            return;
        }

        if (!EditorUtility.DisplayDialog("Build Windy Day Level (Level 4)",
                "This builds Level 4, Windy Day:\n\n" +
                "- a new layout (" + NewLayoutName + ") with 3 zones and distance signs (no shooting spot, the player roams freely)\n" +
                "- moves your WindArea into it and sets up the gusts and the changing wind\n" +
                "- rewrites the Level 4 entry of the Game Manager, with a " + TimeLimitSeconds + " second timer\n\n" +
                "Your old windy layout is switched off, not deleted.\n" +
                "You can undo the scene changes with Ctrl+Z.",
                "Build", "Cancel"))
            return;

        Undo.IncrementCurrentGroup();
        Undo.SetCurrentGroupName("Build Windy Day Level");
        int undoGroup = Undo.GetCurrentGroup();

        Vector3 origin = FindOrigin();

        // 1. Layout and zones (rebuilt clean on every run)
        Transform layout = EnergyLevelBuilder.FindInScene(NewLayoutName);
        if (layout == null)
        {
            GameObject root = new GameObject(NewLayoutName);
            Undo.RegisterCreatedObjectUndo(root, "Build Windy Day Level");
            layout = root.transform;
        }
        EnergyLevelBuilder.SetActiveWithUndo(layout.gameObject, true);
        Transform oldSpot = layout.Find(EnergyLevelBuilder.GeneratedPrefix + "ShootingSpot");
        if (oldSpot != null) Undo.DestroyObjectImmediate(oldSpot.gameObject);

        Transform[] zones = new Transform[3];
        for (int i = 0; i < 3; i++)
        {
            string zoneName = "Zone_" + (i + 1);
            Transform z = layout.Find(zoneName);
            if (z == null)
            {
                GameObject go = new GameObject(zoneName);
                Undo.RegisterCreatedObjectUndo(go, "Build Windy Day Level");
                go.transform.SetParent(layout, false);
                z = go.transform;
            }
            EnergyLevelBuilder.SetActiveWithUndo(z.gameObject, true);
            Transform old = z.Find(EnergyLevelBuilder.GeneratedPrefix + "Zone" + (i + 1));
            if (old != null) Undo.DestroyObjectImmediate(old.gameObject);
            zones[i] = z;
        }

        // 2. Shooting spot, spawn points and distance signs
        var report = new StringBuilder();
        report.AppendLine("[WindyDayLevelBuilder] Spawn point distance from the player start (minimum shot distance = " + EnergyLevelBuilder.MinShotDistance + " m):");

        // No shooting spot in this level: the player roams freely, and the signs show the live distance from the player
        Transform spot = null;
        List<Transform>[] points = new List<Transform>[3];
        EnergyLevelBuilder.Pt[][] data = { Zone1, Zone2, Zone3 };
        for (int i = 0; i < 3; i++)
            points[i] = EnergyLevelBuilder.BuildPoints(data[i], EnergyLevelBuilder.GeneratedPrefix + "Zone" + (i + 1), zones[i], origin, report, spot);

        // The rail target prefab (Zone 3). Its track length is copied to the spawn points so the editor preview and the signs match.
        GameObject railPrefab = EnergyLevelBuilder.FindPrefab("movingTargetRail", "TIRADOR TARGET PREFAB");
        if (railPrefab == null)
            Debug.LogWarning("[WindyDayLevelBuilder] The 'movingTargetRail' prefab was not found, so Zone 3 uses plain targets. Set the Zone 3 spawn rule's target prefab by hand.");
        float railTravel = 4f;
        MovingTargetRail railScript = railPrefab != null ? railPrefab.GetComponent<MovingTargetRail>() : null;
        if (railScript != null)
        {
            SerializedProperty md = new SerializedObject(railScript).FindProperty("moveDistance");
            if (md != null) railTravel = md.floatValue;
        }

        for (int i = 0; i < 3; i++)
        {
            for (int j = 0; j < points[i].Count; j++)
            {
                TargetSpawnPointGizmo gizmo = points[i][j].GetComponent<TargetSpawnPointGizmo>();
                if (gizmo == null) continue;
                gizmo.MeasureFromPlayer = true;

                if (i == 2 && railPrefab != null)
                {
                    // Rail target: it slides along the point's own left-right. Turned 90 degrees it slides sideways across the player's view.
                    gizmo.PointKind = TargetSpawnPointGizmo.Kind.Rail;
                    points[i][j].rotation = Quaternion.Euler(0f, 90f, 0f);
                    SerializedObject gso = new SerializedObject(gizmo);
                    SerializedProperty rt = gso.FindProperty("railTravel");
                    if (rt != null) rt.floatValue = railTravel;
                    gso.ApplyModifiedPropertiesWithoutUndo();
                }
                EditorUtility.SetDirty(gizmo);
            }
        }

        // 3. The wind area (your existing one is reused)
        Transform oldLayout = SetupWindArea(layout, origin, report);

        // 4. Lesson screens
        if (Object.FindObjectOfType<LessonUI>(true) == null)
        {
            GameObject lessonGO = new GameObject("LessonUI");
            lessonGO.AddComponent<LessonUI>();
            Undo.RegisterCreatedObjectUndo(lessonGO, "Build Windy Day Level");
        }

        // 5. Target prefab and rocks
        GameObject targetPrefab = EnergyLevelBuilder.FindPrefab("target", "TIRADOR TARGET PREFAB");
        if (targetPrefab == null)
            Debug.LogWarning("[WindyDayLevelBuilder] The 'target' prefab was not found. Assign the target prefabs in the Game Manager's Spawn Rules by hand.");

        GameObject light, medium, heavy;
        EnergyLevelBuilder.FindRocks(gm, out light, out medium, out heavy);

        // 6. Game Manager entry
        int levelIndex = ConfigureGameManager(gm, layout, zones, points, spot, targetPrefab, railPrefab, light, heavy);
        if (levelIndex < 0)
        {
            EditorUtility.DisplayDialog("Windy Day",
                "The layout and the wind were built, but the Game Manager entry could not be found. Build Level 3 first (Tools > Tirador), then run this again. " +
                "It looks for a level named '" + LevelName + "', one whose Layout Parent is 'Level_3_Layout' or 'Level_4_Layout', or the slot after Level 3.", "OK");
            return;
        }

        // 7. The old windy layout is not used any more
        Transform oldA = EnergyLevelBuilder.FindInScene("Level_3_Layout");
        Transform oldB = EnergyLevelBuilder.FindInScene("Level_4_Layout");
        if (oldA != null && oldA != layout) EnergyLevelBuilder.SetActiveWithUndo(oldA.gameObject, false);
        if (oldB != null && oldB != layout) EnergyLevelBuilder.SetActiveWithUndo(oldB.gameObject, false);
        if (oldLayout != null && oldLayout != layout) EnergyLevelBuilder.SetActiveWithUndo(oldLayout.gameObject, false);

        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(scene);
        AssetDatabase.SaveAssets();

        Debug.Log(report.ToString());
        Selection.activeTransform = layout;
        EditorGUIUtility.PingObject(layout);

        EditorUtility.DisplayDialog("Windy Day",
            "Level 4 (Windy Day) is built.\n\n" +
            "- Spawn points: " + NewLayoutName + " > Zone_1 / Zone_2 / Zone_3. Drag them anywhere (check they are not inside a building). The Console lists their distances.\n" +
            "- Wind: select 'WindArea' inside " + NewLayoutName + ". Wind Strength, gusts and the direction changes are in its Inspector.\n" +
            "- Game Manager > Levels > Element " + levelIndex + " holds the level. Time Limit In Seconds is the pressure.\n" +
            "- Your old windy layout is switched off. Delete it when you are happy.\n\n" +
            "The level is won after " + (TargetsPerZone * 3) + " targets (" + TargetsPerZone + " per zone).", "OK");
    }

    // The same origin the Level 2 and 3 tools use, so the player starts in the same circle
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

    // ---------------------------------------------------------------- the wind area
    // Reuses the WindZoneTirador already in the scene (even if it is switched off with an old layout), moves it into the new layout,
    // makes its box cover the whole range and sets the numbers. Returns the layout it was taken from (or null).
    private static Transform SetupWindArea(Transform layout, Vector3 origin, StringBuilder report)
    {
        // Use the wind area already in the Level 4 layout; otherwise the first one that is not the Level 5 copy
        WindZoneTirador wind = null;
        WindZoneTirador[] allWinds = Object.FindObjectsOfType<WindZoneTirador>(true);
        for (int i = 0; i < allWinds.Length; i++)
        {
            if (allWinds[i].transform.IsChildOf(layout)) { wind = allWinds[i]; break; }
        }
        for (int i = 0; wind == null && i < allWinds.Length; i++)
        {
            if (!allWinds[i].name.StartsWith("WindArea_Level5")) wind = allWinds[i];
        }

        if (wind == null)
        {
            GameObject go = new GameObject("WindArea");
            Undo.RegisterCreatedObjectUndo(go, "Build Windy Day Level");
            go.transform.SetParent(layout, false);
            wind = go.AddComponent<WindZoneTirador>();   // adds the trigger BoxCollider by itself
            report.AppendLine("[WindyDayLevelBuilder] No WindArea was found in the scene, so a new one was made.");
        }
        else if (wind.transform.parent != layout)
        {
            Undo.SetTransformParent(wind.transform, layout, "Build Windy Day Level");
            report.AppendLine("[WindyDayLevelBuilder] Moved the existing '" + wind.name + "' into " + NewLayoutName + ".");
        }

        Undo.RecordObject(wind.gameObject, "Build Windy Day Level");
        wind.gameObject.SetActive(true);
        Undo.RecordObject(wind.transform, "Build Windy Day Level");
        wind.transform.SetPositionAndRotation(
            new Vector3(origin.x + 14f, origin.y + 5f, origin.z + 0.4f), Quaternion.identity);
        wind.transform.localScale = Vector3.one;

        BoxCollider box = wind.GetComponent<BoxCollider>();
        if (box != null)
        {
            Undo.RecordObject(box, "Build Windy Day Level");
            box.isTrigger = true;
            box.center = Vector3.zero;
            box.size = new Vector3(60f, 14f, 50f);     // big, so the wind still blows wherever the player roams
        }

        // The numbers. The player faces +x, so the right-hand side is -z: the wind starts out pushing RIGHT.
        SerializedObject so = new SerializedObject(wind);
        SerializedProperty dir = so.FindProperty("windDirection");
        if (dir != null) dir.vector3Value = new Vector3(0f, 0f, -1f);
        SetFloatDirect(so, "windStrength", WindStrength);
        SetFloatDirect(so, "gustInterval", GustInterval);
        SetFloatDirect(so, "gustDuration", GustDuration);
        SetFloatDirect(so, "gustMultiplier", GustMultiplier);
        SetBoolDirect(so, "massAffectsWind", true);
        SetFloatDirect(so, "referenceMass", ReferenceMass);
        SetIntDirect(so, "gustsFromZone", 2);
        SetBoolDirect(so, "changeDirection", true);
        SetIntDirect(so, "directionShiftFromZone", 3);
        SetFloatDirect(so, "directionShiftInterval", DirectionShiftInterval);
        SerializedProperty angles = so.FindProperty("directionAngles");
        if (angles != null) angles.arraySize = 0;      // empty = flips between right and left
        so.ApplyModifiedProperties();
        EditorUtility.SetDirty(wind);

        return null;
    }

    private static void SetFloatDirect(SerializedObject so, string name, float v) { SerializedProperty p = so.FindProperty(name); if (p != null) p.floatValue = v; }
    private static void SetIntDirect(SerializedObject so, string name, int v) { SerializedProperty p = so.FindProperty(name); if (p != null) p.intValue = v; }
    private static void SetBoolDirect(SerializedObject so, string name, bool v) { SerializedProperty p = so.FindProperty(name); if (p != null) p.boolValue = v; }

    // ---------------------------------------------------------------- game manager
    private static int ConfigureGameManager(GameManagerTirador gm, Transform layout, Transform[] zones, List<Transform>[] points,
        Transform spot, GameObject targetPrefab, GameObject railPrefab, GameObject light, GameObject heavy)
    {
        SerializedObject so = new SerializedObject(gm);
        SerializedProperty levels = so.FindProperty("levels");
        if (levels == null || !levels.isArray || levels.arraySize == 0) return -1;

        // The entry: built before (by name), or the one that used the old windy layout (never the Level 2 or Level 3 entries)
        int index = -1;
        for (int i = 0; i < levels.arraySize && index < 0; i++)
        {
            SerializedProperty n = levels.GetArrayElementAtIndex(i).FindPropertyRelative("levelName");
            if (n != null && n.stringValue == LevelName) index = i;
        }
        string[] oldNames = { "Level_3_Layout", "Level_4_Layout" };
        for (int k = 0; k < oldNames.Length && index < 0; k++)
        {
            Transform candidate = EnergyLevelBuilder.FindInScene(oldNames[k]);
            if (candidate == null) continue;
            for (int i = 0; i < levels.arraySize && index < 0; i++)
            {
                SerializedProperty entry = levels.GetArrayElementAtIndex(i);
                SerializedProperty n = entry.FindPropertyRelative("levelName");
                if (n != null && (n.stringValue == ToughLevelName || n.stringValue == EnergyLevelBuilder.LevelName)) continue;
                SerializedProperty lp = entry.FindPropertyRelative("layoutParent");
                if (lp != null && lp.objectReferenceValue == candidate.gameObject) index = i;
            }
        }

        // Still not found: Level 4 is the slot right after the Level 3 entry made by the Level 3 tool
        if (index < 0)
        {
            int level3 = -1;
            for (int i = 0; i < levels.arraySize && level3 < 0; i++)
            {
                SerializedProperty n = levels.GetArrayElementAtIndex(i).FindPropertyRelative("levelName");
                if (n != null && n.stringValue == ToughLevelName) level3 = i;
            }
            if (level3 < 0) return -1;      // build Level 3 first

            index = level3 + 1;
            if (index >= levels.arraySize)
                levels.InsertArrayElementAtIndex(levels.arraySize - 1);   // a copy of the last level; every field is overwritten below
            index = Mathf.Min(index, levels.arraySize - 1);
            Debug.Log("[WindyDayLevelBuilder] No old Level 4 entry was found, so Game Manager > Levels > Element " + index + " was used for Level 4.");
        }
        else
        {
            Debug.Log("[WindyDayLevelBuilder] Rewrote Game Manager > Levels > Element " + index + " as Level 4.");
        }

        SerializedProperty level = levels.GetArrayElementAtIndex(index);

        EnergyLevelBuilder.SetString(level, "levelName", LevelName);
        EnergyLevelBuilder.SetObj(level, "layoutParent", layout.gameObject);
        EnergyLevelBuilder.SetObj(level, "shootingSpot", spot);
        EnergyLevelBuilder.SetInt(level, "targetsNeededToWin", TargetsPerZone * 3);
        EnergyLevelBuilder.SetBool(level, "isTimedLevel", true);                 // the pressure
        EnergyLevelBuilder.SetFloat(level, "timeLimitInSeconds", TimeLimitSeconds);
        EnergyLevelBuilder.SetInt(level, "currentZoneIndex", 0);
        EnergyLevelBuilder.SetFloat(level, "ammoSpawnRadius", 8f);
        EnergyLevelBuilder.SetInt(level, "amountOfAmmoToSpawn", 4);
        EnergyLevelBuilder.SetArrayObjects(level, "zones", new List<Object> { zones[0].gameObject, zones[1].gameObject, zones[2].gameObject });
        EnergyLevelBuilder.SetArrayObjects(level, "targetSpawnPoints", new List<Object>());
        EnergyLevelBuilder.SetArrayObjects(level, "levelTargetPrefabs", new List<Object>());

        // The distance rule of the blueprint: close hits do not count
        EnergyLevelBuilder.SetBool(level, "useRangeMission", true);
        EnergyLevelBuilder.SetFloat(level, "minimumShotDistance", EnergyLevelBuilder.MinShotDistance);
        EnergyLevelBuilder.SetEnum(level, "rangeFailMode", 0);   // HitDoesNotCount
        EnergyLevelBuilder.SetBool(level, "rangeIgnoreHeight", false);
        EnergyLevelBuilder.SetString(level, "missionText", "Hit every target before time runs out.\nRead the wind arrow before each shot.");

        // Spawn rules: one plain target type per zone (a prefab you swapped by hand is kept)
        string[] labels = { "Zone 1 - steady wind", "Zone 2 - gusts", "Zone 3 - moving targets, changing wind" };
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
            el.FindPropertyRelative("targetPrefab").objectReferenceValue =
                kept.TryGetValue(labels[i], out keptPrefab) ? keptPrefab : ((i == 2 && railPrefab != null) ? railPrefab : targetPrefab);
            el.FindPropertyRelative("weight").intValue = 1;
            el.FindPropertyRelative("onlyInZone").intValue = i;
            List<Transform> pts = points[i];
            SerializedProperty sp = el.FindPropertyRelative("spawnPoints");
            sp.arraySize = pts.Count;
            for (int j = 0; j < pts.Count; j++) sp.GetArrayElementAtIndex(j).objectReferenceValue = pts[j];
        }

        // Briefings (shown when each zone starts). Teaching text stays under 15 words, as the blueprint asks.
        string[,] text =
        {
            { "WINDY DAY",
              "Wind pushes your rock sideways. Check the arrow and the drift number." },
            { "GUSTS",
              "Gusts blow harder for a moment. Aim into the wind." },
            { "CHANGING WIND",
              "Targets slide and the wind turns. Lead your shot, check the arrow." },
        };
        SerializedProperty ann = level.FindPropertyRelative("zoneAnnouncements");
        ann.arraySize = 3;
        for (int i = 0; i < 3; i++)
        {
            SerializedProperty a = ann.GetArrayElementAtIndex(i);
            SerializedProperty t = a.FindPropertyRelative("zoneTitle");
            SerializedProperty d = a.FindPropertyRelative("zoneDescription");
            SerializedProperty ic = a.FindPropertyRelative("zoneIcon");
            if (t != null) t.stringValue = text[i, 0];
            if (d != null) d.stringValue = text[i, 1];
            if (ic != null) ic.objectReferenceValue = null;
        }

        // Physics Report (the win panel shows one of these at random)
        EnergyLevelBuilder.SetStringArray(level, "takeaways", new[]
        {
            "Wind is a force. The same force speeds up a light rock more.",
            "A stronger pull arrives sooner, so the wind has less time to push.",
            "Read the wind arrow before every shot.",
        });
        EnergyLevelBuilder.SetString(level, "nextLevelTeaser", "Level 5 - The Final Test");

        // Teaching zones: nothing is locked, the player chooses the pull
        SerializedProperty setups = level.FindPropertyRelative("zoneSetups");
        if (setups != null)
        {
            setups.arraySize = 3;

            SerializedProperty z1 = setups.GetArrayElementAtIndex(0);
            z1.FindPropertyRelative("label").stringValue = "Zone 1 - steady wind";
            z1.FindPropertyRelative("lockedPullPercent").floatValue = 0f;
            z1.FindPropertyRelative("clearRocksOnEnter").boolValue = true;
            EnergyLevelBuilder.SetArrayObjects(z1, "rockPrefabs", (light != null && heavy != null) ? new List<Object> { light, heavy, light, heavy } : new List<Object>());
            EnergyLevelBuilder.SetString(z1, "predictQuestion", "The same wind pushes both rocks. Which one speeds up more sideways?");
            EnergyLevelBuilder.SetStringArray(z1, "predictChoices", new[] { "The light rock", "The heavy rock", "Both the same" });
            EnergyLevelBuilder.SetInt(z1, "correctChoice", 0);
            EnergyLevelBuilder.SetString(z1, "explainLine", "Same push, less mass, more acceleration. That is F = ma.");
            EnergyLevelBuilder.SetInt(z1, "explainAfterShots", 2);

            SerializedProperty z2 = setups.GetArrayElementAtIndex(1);
            z2.FindPropertyRelative("label").stringValue = "Zone 2 - gusts";
            z2.FindPropertyRelative("lockedPullPercent").floatValue = 0f;
            z2.FindPropertyRelative("clearRocksOnEnter").boolValue = false;
            EnergyLevelBuilder.SetArrayObjects(z2, "rockPrefabs", new List<Object>());
            EnergyLevelBuilder.SetString(z2, "predictQuestion", "If the wind arrow points right, where do you aim?");
            EnergyLevelBuilder.SetStringArray(z2, "predictChoices", new[] { "Left of the target", "Right of the target", "At the target" });
            EnergyLevelBuilder.SetInt(z2, "correctChoice", 0);
            EnergyLevelBuilder.SetString(z2, "explainLine", "Aim into the wind. It pushes the rock back onto the target.");
            EnergyLevelBuilder.SetInt(z2, "explainAfterShots", 2);

            SerializedProperty z3 = setups.GetArrayElementAtIndex(2);
            z3.FindPropertyRelative("label").stringValue = "Zone 3 - moving targets, changing wind";
            z3.FindPropertyRelative("lockedPullPercent").floatValue = 0f;
            z3.FindPropertyRelative("clearRocksOnEnter").boolValue = false;
            EnergyLevelBuilder.SetArrayObjects(z3, "rockPrefabs", new List<Object>());
            EnergyLevelBuilder.SetString(z3, "predictQuestion", "If the wind arrow turns left, where do you aim?");
            EnergyLevelBuilder.SetStringArray(z3, "predictChoices", new[] { "Left of the target", "Right of the target", "At the target" });
            EnergyLevelBuilder.SetInt(z3, "correctChoice", 1);
            EnergyLevelBuilder.SetString(z3, "explainLine", "The wind changed. Read the arrow, then aim the other way.");
            EnergyLevelBuilder.SetInt(z3, "explainAfterShots", 2);
        }

        so.ApplyModifiedProperties();
        EditorUtility.SetDirty(gm);
        return index;
    }
}
#endif