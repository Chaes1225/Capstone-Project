#if UNITY_EDITOR
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// One-click setup for Level 3, "Tough Targets" (blueprint section 4: armored targets need ENERGY, and the PULL decides the energy).
/// Menu:  Tools > Tirador > Build Tough Targets Level (Level 3)
///
/// It builds, inside the scene that is open, the same way the Level 2 tool does (they share their helpers):
///   - a NEW layout, Level_3_Tough_Layout, with Zone_1, Zone_2 and Zone_3 and the target spawn points of each zone.
///     The positions are written in this file (Zone1 / Zone2 / Zone3 below) and every point is an ordinary empty GameObject you can drag.
///     No bouncy walls, no glass, no wind: bank shots and wind are not part of this lesson (wind is Level 4).
///   - the shooting spot (the painted circle where the player stands, the same place as in Level 2) and a distance sign next to every target
///   - 3 armored target prefabs in Assets/Tirador Assets/Level3 Targets: Armored_100J, Armored_225J, Armored_324J
///     (copies of your 'target' prefab with the Target Armor script; open one to change its Required Energy)
///   - the Level 3 entry of the Game Manager. It rewrites the entry that used your OLD Level 2 layout (Level_2_Layout), or the one named
///     Level_3(Tough_Targets). It never adds or moves a level and it does not touch the Level Select buttons.
///       Zone 1: 100 J targets, about 8 m       a short pull bounces off, a medium pull breaks them
///       Zone 2: 225 J targets, about 13 m      a light and a heavy rock: the rock does not matter, the pull does
///       Zone 3: 225 J and 324 J, 16 to 21 m    the tough ones, nearly a full pull
///     with the predict question, the explain line and the briefing of each zone (all under 15 words, as the blueprint asks),
///     the Physics Report lines, the teaser, and the 5 m minimum shot distance rule that Level 2 uses.
/// Your old Level_2_Layout is left alone (switched off, unused). Delete it when you are happy with Level 3.
/// Run it again to rebuild: points you moved by hand go back to the positions in this file; prefabs you edited are kept.
/// Everything except the new prefab files can be undone with Ctrl+Z.
/// </summary>
public static class ToughTargetsLevelBuilder
{
    // ---------------------------------------------------------------- the layout (meters)
    // Same frame as the Level 2 tool:  x = forward (away from the player start), z = sideways, h = height above the floor.
    // The player stands in the circle at x = 3.88, z = 0.39, so the sign above each target shows its distance from the circle.

    // Zone 1: 100 J armor, about 8 m away. Intro: a short pull bounces off, a medium pull breaks it.
    private static readonly EnergyLevelBuilder.Pt[] Zone1 =
    {
        new EnergyLevelBuilder.Pt("Z1_Left",    11f,  4f,   0f),
        new EnergyLevelBuilder.Pt("Z1_Center",  12f,  0.4f, 0f),
        new EnergyLevelBuilder.Pt("Z1_Right",   11f, -4f,   0f),
    };

    // Zone 2: 225 J armor, about 13 to 14 m away, side by side so a light and a heavy rock can be compared.
    private static readonly EnergyLevelBuilder.Pt[] Zone2 =
    {
        new EnergyLevelBuilder.Pt("Z2_Left",    17f,  5f,   0f),
        new EnergyLevelBuilder.Pt("Z2_Center",  17f,  0.4f, 0f),
        new EnergyLevelBuilder.Pt("Z2_Right",   17f, -5f,   0f),
    };

    // Zone 3: 225 J and 324 J armor, 16 to 21 m away. Four points for three targets, so it is not always the same.
    private static readonly EnergyLevelBuilder.Pt[] Zone3 =
    {
        new EnergyLevelBuilder.Pt("Z3_NearLeft",  20f,  5f,   0f),
        new EnergyLevelBuilder.Pt("Z3_NearRight", 20f, -5f,   0f),
        new EnergyLevelBuilder.Pt("Z3_Mid",       23f, -1f,   0f),
        new EnergyLevelBuilder.Pt("Z3_Far",       25f,  0.4f, 0f),
    };

    // ---------------------------------------------------------------- settings
    private const string LevelName = "Level_3(Tough_Targets)";
    private const string OldLayoutName = "Level_2_Layout";          // your old Level 2 layout (kept, switched off)
    private const string NewLayoutName = "Level_3_Tough_Layout";
    private const string PrefabFolder = "Assets/Tirador Assets/Level3 Targets";
    private const int TargetsPerZone = 3;                           // the level is won after 3 x 3 = 9 broken targets

    // Energy each armor tier needs (joules). A full pull stores 400 J (E = 1/2 k x^2, so 400 * (pull / max pull)^2).
    private const float EnergyLight = 100f;     // about a third of the bar
    private const float EnergyMedium = 225f;    // about two thirds of the bar
    private const float EnergyHeavy = 324f;     // nearly a full pull

    [MenuItem("Tools/Tirador/Build Tough Targets Level (Level 3)")]
    public static void Build()
    {
        Scene scene = SceneManager.GetActiveScene();

        GameManagerTirador gm = Object.FindObjectOfType<GameManagerTirador>();
        if (gm == null)
        {
            EditorUtility.DisplayDialog("Tough Targets", "Could not find the GameManagerTirador in the open scene. Open the Tirador scene first.", "OK");
            return;
        }

        if (!EditorUtility.DisplayDialog("Build Tough Targets Level (Level 3)",
                "This builds Level 3, Tough Targets:\n\n" +
                "- a new layout (" + NewLayoutName + ") with 3 zones, the shooting circle and distance signs\n" +
                "- 3 armored target prefabs (100 J, 225 J, 324 J)\n" +
                "- rewrites the Game Manager entry that used your old Level 2 layout\n\n" +
                "Your old " + OldLayoutName + " is not changed. No walls, glass or wind are built.\n" +
                "You can undo the scene changes with Ctrl+Z.",
                "Build", "Cancel"))
            return;

        Undo.IncrementCurrentGroup();
        Undo.SetCurrentGroupName("Build Tough Targets Level");
        int undoGroup = Undo.GetCurrentGroup();

        Transform oldLayout = EnergyLevelBuilder.FindInScene(OldLayoutName);
        Vector3 origin = FindOrigin(oldLayout);

        // 1. Layout and zones (rebuilt clean on every run)
        Transform layout = EnergyLevelBuilder.FindInScene(NewLayoutName);
        if (layout == null)
        {
            GameObject root = new GameObject(NewLayoutName);
            Undo.RegisterCreatedObjectUndo(root, "Build Tough Targets Level");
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
                Undo.RegisterCreatedObjectUndo(go, "Build Tough Targets Level");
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
        report.AppendLine("[ToughTargetsLevelBuilder] Spawn point distance from the player start (minimum shot distance = " + EnergyLevelBuilder.MinShotDistance + " m):");

        Transform spot = EnergyLevelBuilder.BuildShootingSpot(layout, origin);
        List<Transform>[] points = new List<Transform>[3];
        EnergyLevelBuilder.Pt[][] data = { Zone1, Zone2, Zone3 };
        for (int i = 0; i < 3; i++)
            points[i] = EnergyLevelBuilder.BuildPoints(data[i], EnergyLevelBuilder.GeneratedPrefix + "Zone" + (i + 1), zones[i], origin, report, spot);

        // 3. The old layout is not used any more (the Game Manager now points at the new one)
        if (oldLayout != null) EnergyLevelBuilder.SetActiveWithUndo(oldLayout.gameObject, false);

        // 4. Lesson screens
        if (Object.FindObjectOfType<LessonUI>(true) == null)
        {
            GameObject lessonGO = new GameObject("LessonUI");
            lessonGO.AddComponent<LessonUI>();
            Undo.RegisterCreatedObjectUndo(lessonGO, "Build Tough Targets Level");
        }

        // 5. Armored prefabs
        GameObject basePrefab = EnergyLevelBuilder.FindPrefab("target", "TIRADOR TARGET PREFAB");
        GameObject armoredLight = GetOrCreateArmoredPrefab(basePrefab, EnergyLight);
        GameObject armoredMedium = GetOrCreateArmoredPrefab(basePrefab, EnergyMedium);
        GameObject armoredHeavy = GetOrCreateArmoredPrefab(basePrefab, EnergyHeavy);
        if (basePrefab == null)
            Debug.LogWarning("[ToughTargetsLevelBuilder] The 'target' prefab was not found. Assign the target prefabs in the Game Manager's Spawn Rules by hand.");

        // 6. Rocks (found by the mass of each pickup)
        GameObject light, medium, heavy;
        EnergyLevelBuilder.FindRocks(gm, out light, out medium, out heavy);

        // 7. Game Manager entry
        int levelIndex = ConfigureGameManager(gm, layout, oldLayout, zones, points, spot, armoredLight, armoredMedium, armoredHeavy, medium, light, heavy);
        if (levelIndex < 0)
        {
            EditorUtility.DisplayDialog("Tough Targets",
                "The layout was built, but the Game Manager entry could not be found. Build Level 2 first (Tools > Tirador), then run this again. " +
                "It looks for a level named '" + LevelName + "', one whose Layout Parent is '" + OldLayoutName + "' or 'Level_3_Layout', or the slot after Level 2.", "OK");
            return;
        }

        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(scene);
        AssetDatabase.SaveAssets();

        Debug.Log(report.ToString());
        Selection.activeTransform = layout;
        EditorGUIUtility.PingObject(layout);

        EditorUtility.DisplayDialog("Tough Targets",
            "Level 3 (Tough Targets) is built.\n\n" +
            "- Spawn points: " + NewLayoutName + " > Zone_1 / Zone_2 / Zone_3. Drag them anywhere (check they are not inside a building). The Console lists their distances.\n" +
            "- Game Manager > Levels > Element " + levelIndex + " holds the level. Zone Setups has the questions and explain lines.\n" +
            "- Armored prefabs are in " + PrefabFolder + ". Open one to change its Required Energy.\n" +
            "- The old " + OldLayoutName + " is switched off and unused. Delete it when you are happy.\n\n" +
            "The level is won after " + (TargetsPerZone * 3) + " targets (" + TargetsPerZone + " per zone).", "OK");
    }

    // The same origin the Level 2 tool uses, so the player starts in the same circle: taken from the Level 2 circle if it exists,
    // else from the old Level 2 layout, else the default.
    private static Vector3 FindOrigin(Transform oldLayout)
    {
        Transform circle = EnergyLevelBuilder.FindInScene(EnergyLevelBuilder.LayoutName + "/" + EnergyLevelBuilder.GeneratedPrefix + "ShootingSpot/ShootingSpot_Circle");
        if (circle != null)
            return new Vector3(circle.position.x - EnergyLevelBuilder.PlayerStartX, circle.position.y - 0.02f, circle.position.z - EnergyLevelBuilder.PlayerStartZ);

        Transform oldZone = EnergyLevelBuilder.FindInScene(OldLayoutName + "/Zone_1");
        if (oldZone != null) return oldZone.position;

        return new Vector3(-9.59f, 0.99f, -0.2f);
    }

    // ---------------------------------------------------------------- armored prefabs
    // A copy of the normal target with the Target Armor script. If the file already exists it is left alone (so your edits stay).
    private static GameObject GetOrCreateArmoredPrefab(GameObject basePrefab, float energy)
    {
        if (basePrefab == null) return null;

        if (!AssetDatabase.IsValidFolder(PrefabFolder))
            AssetDatabase.CreateFolder("Assets/Tirador Assets", "Level3 Targets");

        string path = PrefabFolder + "/Armored_" + Mathf.RoundToInt(energy) + "J.prefab";
        GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (existing != null) return existing;

        GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(basePrefab);
        TargetArmor armor = instance.GetComponent<TargetArmor>();
        if (armor == null) armor = instance.AddComponent<TargetArmor>();

        SerializedObject so = new SerializedObject(armor);
        SerializedProperty useEnergy = so.FindProperty("useEnergy");
        SerializedProperty required = so.FindProperty("requiredEnergy");
        if (useEnergy != null) useEnergy.boolValue = true;
        if (required != null) required.floatValue = energy;
        so.ApplyModifiedPropertiesWithoutUndo();

        GameObject saved = PrefabUtility.SaveAsPrefabAsset(instance, path);
        Object.DestroyImmediate(instance);
        return saved;
    }

    // ---------------------------------------------------------------- game manager
    private static int ConfigureGameManager(GameManagerTirador gm, Transform layout, Transform oldLayout, Transform[] zones, List<Transform>[] points,
        Transform spot, GameObject armoredLight, GameObject armoredMedium, GameObject armoredHeavy,
        GameObject medium, GameObject light, GameObject heavy)
    {
        SerializedObject so = new SerializedObject(gm);
        SerializedProperty levels = so.FindProperty("levels");
        if (levels == null || !levels.isArray || levels.arraySize == 0) return -1;

        // The entry: built before (by name), or the one that used the old Level 2 layout
        int index = -1;
        for (int i = 0; i < levels.arraySize && index < 0; i++)
        {
            SerializedProperty n = levels.GetArrayElementAtIndex(i).FindPropertyRelative("levelName");
            if (n != null && n.stringValue == LevelName) index = i;
        }
        // The old windy level: its layout may still be called Level_2_Layout, or you may have renamed it to Level_3_Layout
        string[] oldNames = { OldLayoutName, "Level_3_Layout" };
        for (int k = 0; k < oldNames.Length && index < 0; k++)
        {
            Transform candidate = EnergyLevelBuilder.FindInScene(oldNames[k]);
            if (candidate == null) continue;
            for (int i = 0; i < levels.arraySize && index < 0; i++)
            {
                SerializedProperty lp = levels.GetArrayElementAtIndex(i).FindPropertyRelative("layoutParent");
                if (lp != null && lp.objectReferenceValue == candidate.gameObject) index = i;
            }
        }

        // Still not found: Level 3 is the slot right after the Level 2 entry made by the Level 2 tool
        if (index < 0)
        {
            int level2 = -1;
            for (int i = 0; i < levels.arraySize && level2 < 0; i++)
            {
                SerializedProperty n = levels.GetArrayElementAtIndex(i).FindPropertyRelative("levelName");
                if (n != null && n.stringValue == EnergyLevelBuilder.LevelName) level2 = i;
            }
            if (level2 < 0) return -1;      // build Level 2 first

            index = level2 + 1;
            if (index >= levels.arraySize)
                levels.InsertArrayElementAtIndex(levels.arraySize - 1);   // a copy of the last level; every field is overwritten below
            index = Mathf.Min(index, levels.arraySize - 1);
            Debug.Log("[ToughTargetsLevelBuilder] No old Level 3 entry was found, so Game Manager > Levels > Element " + index + " was used for Level 3.");
        }

        SerializedProperty level = levels.GetArrayElementAtIndex(index);

        EnergyLevelBuilder.SetString(level, "levelName", LevelName);
        EnergyLevelBuilder.SetObj(level, "layoutParent", layout.gameObject);
        EnergyLevelBuilder.SetObj(level, "shootingSpot", spot);
        EnergyLevelBuilder.SetInt(level, "targetsNeededToWin", TargetsPerZone * 3);
        EnergyLevelBuilder.SetBool(level, "isTimedLevel", false);
        EnergyLevelBuilder.SetFloat(level, "timeLimitInSeconds", 300f);
        EnergyLevelBuilder.SetInt(level, "currentZoneIndex", 0);
        EnergyLevelBuilder.SetFloat(level, "ammoSpawnRadius", 8f);
        EnergyLevelBuilder.SetInt(level, "amountOfAmmoToSpawn", 4);
        EnergyLevelBuilder.SetArrayObjects(level, "zones", new List<Object> { zones[0].gameObject, zones[1].gameObject, zones[2].gameObject });
        EnergyLevelBuilder.SetArrayObjects(level, "targetSpawnPoints", new List<Object>());
        EnergyLevelBuilder.SetArrayObjects(level, "levelTargetPrefabs", new List<Object>());

        // The distance rule of the blueprint: close hits do not count, so the player has to use enough energy
        EnergyLevelBuilder.SetBool(level, "useRangeMission", true);
        EnergyLevelBuilder.SetFloat(level, "minimumShotDistance", EnergyLevelBuilder.MinShotDistance);
        EnergyLevelBuilder.SetEnum(level, "rangeFailMode", 0);   // HitDoesNotCount
        EnergyLevelBuilder.SetBool(level, "rangeIgnoreHeight", false);
        EnergyLevelBuilder.SetString(level, "missionText", "Break every armored target.\nMatch your pull to the energy it needs.");

        // Spawn rules: zone 1 = 100 J, zone 2 = 225 J, zone 3 = 225 J and 324 J (prefabs you swapped by hand are kept)
        string[] labels =
        {
            "Zone 1 - 100 J armor",
            "Zone 2 - 225 J armor",
            "Zone 3 - 225 J armor",
            "Zone 3 - 324 J armor",
        };
        GameObject[] prefabs = { armoredLight, armoredMedium, armoredMedium, armoredHeavy };
        int[] zoneOf = { 0, 1, 2, 2 };
        int[] weights = { 1, 1, 1, 2 };

        SerializedProperty rules = level.FindPropertyRelative("spawnRules");
        Dictionary<string, Object> kept = new Dictionary<string, Object>();
        for (int i = 0; i < rules.arraySize; i++)
        {
            SerializedProperty old = rules.GetArrayElementAtIndex(i);
            SerializedProperty l = old.FindPropertyRelative("label");
            SerializedProperty tp = old.FindPropertyRelative("targetPrefab");
            if (l != null && tp != null && tp.objectReferenceValue != null && l.stringValue.StartsWith("Zone ") && l.stringValue.Contains("armor"))
                kept[l.stringValue] = tp.objectReferenceValue;
        }

        rules.arraySize = labels.Length;
        for (int i = 0; i < labels.Length; i++)
        {
            SerializedProperty el = rules.GetArrayElementAtIndex(i);
            el.FindPropertyRelative("label").stringValue = labels[i];
            Object keptPrefab;
            el.FindPropertyRelative("targetPrefab").objectReferenceValue =
                kept.TryGetValue(labels[i], out keptPrefab) ? keptPrefab : prefabs[i];
            el.FindPropertyRelative("weight").intValue = weights[i];
            el.FindPropertyRelative("onlyInZone").intValue = zoneOf[i];
            List<Transform> pts = points[zoneOf[i]];
            SerializedProperty sp = el.FindPropertyRelative("spawnPoints");
            sp.arraySize = pts.Count;
            for (int j = 0; j < pts.Count; j++) sp.GetArrayElementAtIndex(j).objectReferenceValue = pts[j];
        }

        // Briefings (shown when each zone starts). Teaching text stays under 15 words, as the blueprint asks.
        string[,] text =
        {
            { "ARMORED TARGETS",
              "The number above a target is the energy it needs. Pull farther to store more." },
            { "ANY ROCK, SAME ENERGY",
              "Try both rocks. At the same pull they carry the same energy." },
            { "TOUGH TARGETS",
              "Match your pull to the number above each target." },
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
            "An armored target needs enough energy to break.",
            "The pull decides the energy. A longer pull stores more.",
            "At the same pull, light and heavy rocks carry the same energy.",
        });
        EnergyLevelBuilder.SetString(level, "nextLevelTeaser", "Level 4 - Windy Day");

        // Teaching zones: nothing is locked, the player chooses the pull
        SerializedProperty setups = level.FindPropertyRelative("zoneSetups");
        if (setups != null)
        {
            setups.arraySize = 3;

            SerializedProperty z1 = setups.GetArrayElementAtIndex(0);
            z1.FindPropertyRelative("label").stringValue = "Zone 1 - 100 J armor";
            z1.FindPropertyRelative("lockedPullPercent").floatValue = 0f;
            z1.FindPropertyRelative("clearRocksOnEnter").boolValue = true;
            EnergyLevelBuilder.SetArrayObjects(z1, "rockPrefabs", medium != null ? new List<Object> { medium, medium, medium, medium } : new List<Object>());
            EnergyLevelBuilder.SetString(z1, "predictQuestion", "A 100 J target. You shoot with a very short pull. What happens?");
            EnergyLevelBuilder.SetStringArray(z1, "predictChoices", new[] { "It breaks", "It bounces off", "Only a heavy rock breaks it" });
            EnergyLevelBuilder.SetInt(z1, "correctChoice", 1);
            EnergyLevelBuilder.SetString(z1, "explainLine", "A short pull stores too little energy, so the shot bounces off.");
            EnergyLevelBuilder.SetInt(z1, "explainAfterShots", 2);

            SerializedProperty z2 = setups.GetArrayElementAtIndex(1);
            z2.FindPropertyRelative("label").stringValue = "Zone 2 - any rock";
            z2.FindPropertyRelative("lockedPullPercent").floatValue = 0f;
            z2.FindPropertyRelative("clearRocksOnEnter").boolValue = true;
            EnergyLevelBuilder.SetArrayObjects(z2, "rockPrefabs", (light != null && heavy != null) ? new List<Object> { light, heavy, light, heavy } : new List<Object>());
            EnergyLevelBuilder.SetString(z2, "predictQuestion", "A 225 J target. Your pull stores 225 J. Which rock breaks it?");
            EnergyLevelBuilder.SetStringArray(z2, "predictChoices", new[] { "Only the heavy rock", "Only the light rock", "Either rock" });
            EnergyLevelBuilder.SetInt(z2, "correctChoice", 2);
            EnergyLevelBuilder.SetString(z2, "explainLine", "Same pull, same energy. The rock's weight does not change it.");
            EnergyLevelBuilder.SetInt(z2, "explainAfterShots", 2);

            SerializedProperty z3 = setups.GetArrayElementAtIndex(2);
            z3.FindPropertyRelative("label").stringValue = "Zone 3 - tough targets";
            z3.FindPropertyRelative("lockedPullPercent").floatValue = 0f;
            z3.FindPropertyRelative("clearRocksOnEnter").boolValue = false;
            EnergyLevelBuilder.SetArrayObjects(z3, "rockPrefabs", new List<Object>());
            EnergyLevelBuilder.SetString(z3, "predictQuestion", "A 324 J target. How much of the pull bar do you need?");
            EnergyLevelBuilder.SetStringArray(z3, "predictChoices", new[] { "About a third", "About two thirds", "Almost full" });
            EnergyLevelBuilder.SetInt(z3, "correctChoice", 2);
            EnergyLevelBuilder.SetString(z3, "explainLine", "Energy grows with the square of the pull, so pull nearly full.");
            EnergyLevelBuilder.SetInt(z3, "explainAfterShots", 2);
        }

        so.ApplyModifiedProperties();
        EditorUtility.SetDirty(gm);
        return index;
    }
}
#endif