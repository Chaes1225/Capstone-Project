#if UNITY_EDITOR
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// One-click setup for Level 3 ("Carnival Grounds").   Menu:  Tools > Tirador > Build Level 3 Setup
///
/// It builds, inside the scene that is open:
///   - spawn points (empty GameObjects you can drag anywhere) for every target type, grouped under each Zone
///   - the walls and glass (copied from your Level 2 walls so they bounce / absorb the same way)
///   - the power-up pickups of each zone
///   - a crosswind in Zone 3
///   - the Level 3 entry of the GameManager (target counts, timer, range mission, spawn rules, zone briefings)
/// Everything can be undone with Ctrl+Z. Run it again to rebuild (it replaces what it built before, so
/// spawn points you moved by hand are reset when you run it again).
/// </summary>
public static class Level3Builder
{
    // ---------------------------------------------------------------- design data
    // Positions are in meters, measured from the same origin your Level 2 zones use:
    //   x = forward (away from the player start), z = sideways, h = height above the floor, yaw = Y rotation.
    private struct Pt
    {
        public string name; public float x, z, h, yaw;
        public Pt(string n, float x, float z, float h, float yaw) { name = n; this.x = x; this.z = z; this.h = h; this.yaw = yaw; }
    }

    private struct Wall
    {
        public bool glass; public float x, z, yaw;
        public Wall(bool glass, float x, float z, float yaw) { this.glass = glass; this.x = x; this.z = z; this.yaw = yaw; }
    }

    // ---- Zone 1: BANK SHOTS (static targets hidden behind rubber walls and frosted glass)
    private static readonly Pt[] Z1Static =
    {
        new Pt("Z1_Static_FarRight",   21f, -7f, 0f,   0f),
        new Pt("Z1_Static_Crate",      22f,  6f, 1.5f, 0f),
        new Pt("Z1_Static_BehindGlass",17f, -1f, 0f,   0f),
        new Pt("Z1_Static_HighArc",    26f,  0f, 3f,   0f),
        new Pt("Z1_Static_LeftCorner", 14f, 8.5f, 0f,  0f),
    };
    private static readonly Wall[] Z1Walls =
    {
        new Wall(false, 10f, -4f,    0f),
        new Wall(false, 18f, 6.5f,  40f),
        new Wall(false, 22f, -3.5f, -30f),
        new Wall(true,  14.5f, 0.5f, 0f),
    };

    // ---- Zone 2: THE SHOOTING GALLERY (sliding rails + swinging pendulums)
    private static readonly Pt[] Z2Rail =
    {
        new Pt("Z2_Rail_LowRight",  15f, -7f, 1f,  90f),   // slides sideways
        new Pt("Z2_Rail_LowLeft",   19f,  5f, 1f,  90f),   // slides sideways
        new Pt("Z2_Rail_HighFar",   24f, -2f, 4f,  90f),   // high and far
        new Pt("Z2_Rail_Depth",     17f,  0f, 1f,   0f),   // slides toward / away from the player
    };
    private static readonly Pt[] Z2Pendulum =
    {
        new Pt("Z2_Pendulum_Near",  16f, -4f, 3.6f, 90f),
        new Pt("Z2_Pendulum_Mid",   21f,  3f, 3.6f, 90f),
        new Pt("Z2_Pendulum_Far",   25f, -6f, 5.6f,  0f),
    };
    private static readonly Wall[] Z2Walls =
    {
        new Wall(false, 9f,  5f,   0f),
        new Wall(false, 9f, -4.5f, 0f),
    };

    // ---- Zone 3: BLACKOUT + CROSSWIND (all target types, steel targets, lights cut out)
    private static readonly Pt[] Z3Static =
    {
        new Pt("Z3_Static_Right",  20f, -5f, 0f,   0f),
        new Pt("Z3_Static_Crate",  23f,  6f, 1.5f, 0f),
        new Pt("Z3_Static_Far",    27f,  0f, 0f,   0f),
    };
    private static readonly Pt[] Z3Heavy =
    {
        new Pt("Z3_Heavy_Right",   25f, -4f, 0f, 0f),
        new Pt("Z3_Heavy_Center",  21f, 2.5f, 0f, 0f),
    };
    private static readonly Pt[] Z3Rail =
    {
        new Pt("Z3_Rail_Left",     18f, 3.5f, 1f, 90f),
        new Pt("Z3_Rail_HighRight",24f, -5f,  3f, 90f),
    };
    private static readonly Pt[] Z3Pendulum =
    {
        new Pt("Z3_Pendulum_Center",20f, -0.5f, 3.6f, 90f),
        new Pt("Z3_Pendulum_Far",   26f,  4f,   3.6f,  0f),
    };
    private static readonly Wall[] Z3Walls =
    {
        new Wall(false, 11f, -5f,  20f),
        new Wall(false, 11f,  5f, -20f),
        new Wall(true,  16f,  0f,   0f),
    };

    private const float PlayerStartX = 3.88f;   // player start, measured in the same frame (for the distance report)
    private const float PlayerStartZ = 0.39f;
    private const float MinShotDistance = 12f;

    private const string GeneratedPrefix = "Generated_";

    // ---------------------------------------------------------------- entry point
    [MenuItem("Tools/Tirador/Build Level 3 Setup")]
    public static void Build()
    {
        Scene scene = SceneManager.GetActiveScene();

        Transform layout = FindInScene("Level_3_Layout");
        if (layout == null)
        {
            EditorUtility.DisplayDialog("Level 3 Setup", "Could not find 'Level_3_Layout' in the open scene. Open the Tirador scene first.", "OK");
            return;
        }

        Transform[] zones =
        {
            layout.Find("Zone_1"), layout.Find("Zone_2"), layout.Find("Zone_3")
        };
        for (int i = 0; i < zones.Length; i++)
        {
            if (zones[i] == null)
            {
                EditorUtility.DisplayDialog("Level 3 Setup", "Level_3_Layout needs children named Zone_1, Zone_2 and Zone_3.", "OK");
                return;
            }
        }

        GameManagerTirador gm = Object.FindObjectOfType<GameManagerTirador>();
        if (gm == null)
        {
            EditorUtility.DisplayDialog("Level 3 Setup", "Could not find the GameManagerTirador in the open scene.", "OK");
            return;
        }

        if (!EditorUtility.DisplayDialog("Build Level 3 Setup",
                "This builds the Level 3 spawn points, walls, power-ups and Game Manager settings.\n\n" +
                "If you ran it before, the generated objects are replaced (spawn points you moved by hand go back to their default place).\n" +
                "The two hand-placed 'movingTargetRail' objects in Zone_2 and Zone_3 are removed, because rails now spawn at their own spawn points.\n\n" +
                "You can undo everything with Ctrl+Z.", "Build", "Cancel"))
        {
            return;
        }

        Undo.IncrementCurrentGroup();
        Undo.SetCurrentGroupName("Build Level 3 Setup");
        int undoGroup = Undo.GetCurrentGroup();

        // Where the floor and the origin of the level are: same origin as your Level 2 zones.
        Vector3 origin = new Vector3(-9.59f, 0.99f, -0.2f);
        Transform level2Zone = FindInScene("Level_2_Layout/Zone_1");
        if (level2Zone != null) origin = level2Zone.position;

        // For editing, make the layout and its zones visible. The Game Manager switches them again when you press Play.
        SetActiveWithUndo(layout.gameObject, true);
        for (int i = 0; i < zones.Length; i++) SetActiveWithUndo(zones[i].gameObject, true);

        // 1. Remove what was generated before, and the old hand-placed rails
        for (int i = 0; i < zones.Length; i++)
        {
            Transform old = zones[i].Find(GeneratedPrefix + "Zone" + (i + 1));
            if (old != null) Undo.DestroyObjectImmediate(old.gameObject);
        }
        RemoveOldRails(zones[1]);
        RemoveOldRails(zones[2]);

        // 2. Prefabs
        GameObject staticPrefab = FindPrefab("target", "TIRADOR TARGET PREFAB");
        GameObject railPrefab = FindPrefab("movingTargetRail", "TIRADOR TARGET PREFAB");
        GameObject pendulumPrefab = FindPrefab("Pendulum_Target_Prefab", "TIRADOR TARGET PREFAB");
        GameObject heavyPrefab = staticPrefab != null ? GetOrCreateHeavyVariant(staticPrefab) : null;

        if (staticPrefab == null || railPrefab == null || pendulumPrefab == null)
        {
            Debug.LogWarning("[Level3Builder] Could not find all target prefabs (target, movingTargetRail, Pendulum_Target_Prefab). " +
                             "The spawn points are still built; assign the prefabs in the Game Manager's Spawn Rules by hand.");
        }

        // 3. Templates for walls and glass (copied from Level 2 so they behave the same way)
        Transform wallTemplate = FindInScene("Level_2_Layout/Zone_1/bouncy_Wall");
        Transform glassTemplate = FindInScene("Level_2_Layout/Zone_1/GLASS");

        // 4. Build each zone
        var report = new StringBuilder();
        report.AppendLine("[Level3Builder] Spawn point distance from the player start (minimum shot distance = " + MinShotDistance + " m):");

        Transform[] containers = new Transform[3];
        for (int i = 0; i < 3; i++)
        {
            GameObject c = new GameObject(GeneratedPrefix + "Zone" + (i + 1));
            Undo.RegisterCreatedObjectUndo(c, "Build Level 3 Setup");
            c.transform.SetParent(zones[i], false);
            containers[i] = c.transform;
        }

        // Zone 1
        List<Transform> z1Static = BuildPoints(Z1Static, TargetSpawnPointGizmo.Kind.Static, containers[0], origin, report);
        BuildWalls(Z1Walls, containers[0], origin, wallTemplate, glassTemplate, "Z1");
        PlacePickup("TrajectoryBeam_Pickup", containers[0], origin, 8f, -1f);

        // Zone 2
        List<Transform> z2Rail = BuildPoints(Z2Rail, TargetSpawnPointGizmo.Kind.Rail, containers[1], origin, report);
        List<Transform> z2Pend = BuildPoints(Z2Pendulum, TargetSpawnPointGizmo.Kind.Pendulum, containers[1], origin, report);
        BuildWalls(Z2Walls, containers[1], origin, wallTemplate, glassTemplate, "Z2");
        PlacePickup("ChronoStopwatch", containers[1], origin, 7f, 1.5f);

        // Zone 3
        List<Transform> z3Static = BuildPoints(Z3Static, TargetSpawnPointGizmo.Kind.Static, containers[2], origin, report);
        List<Transform> z3Heavy = BuildPoints(Z3Heavy, TargetSpawnPointGizmo.Kind.Static, containers[2], origin, report);
        List<Transform> z3Rail = BuildPoints(Z3Rail, TargetSpawnPointGizmo.Kind.Rail, containers[2], origin, report);
        List<Transform> z3Pend = BuildPoints(Z3Pendulum, TargetSpawnPointGizmo.Kind.Pendulum, containers[2], origin, report);
        BuildWalls(Z3Walls, containers[2], origin, wallTemplate, glassTemplate, "Z3");
        PlacePickup("Scattershot_Pouch", containers[2], origin, 7f, -2.5f);
        PlacePickup("ChronoStopwatch", containers[2], origin, 7f, 2.5f);
        BuildCrosswind(containers[2]);

        // 5. Game Manager
        var rules = new List<RuleInfo>
        {
            new RuleInfo("Zone 1 - Static (bank shots)",  staticPrefab,   z1Static, 1, 0),
            new RuleInfo("Zone 2 - Rail (sliding)",       railPrefab,     z2Rail,   3, 1),
            new RuleInfo("Zone 2 - Pendulum (swinging)",  pendulumPrefab, z2Pend,   2, 1),
            new RuleInfo("Zone 3 - Static",               staticPrefab,   z3Static, 2, 2),
            new RuleInfo("Zone 3 - Heavy steel target",   heavyPrefab != null ? heavyPrefab : staticPrefab, z3Heavy, 1, 2),
            new RuleInfo("Zone 3 - Rail (sliding)",       railPrefab,     z3Rail,   2, 2),
            new RuleInfo("Zone 3 - Pendulum (swinging)",  pendulumPrefab, z3Pend,   2, 2),
        };
        bool configured = ConfigureGameManager(gm, layout, zones, rules);

        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(scene);

        Debug.Log(report.ToString());
        if (!configured)
        {
            Debug.LogWarning("[Level3Builder] The spawn points were built, but the Level 3 entry of the Game Manager could not be filled in. " +
                             "Check that the Game Manager has a level named 'Level 3...' and add the Spawn Rules by hand.");
        }

        Selection.activeTransform = layout;
        EditorGUIUtility.PingObject(layout);
        EditorUtility.DisplayDialog("Level 3 Setup",
            "Level 3 is built.\n\n" +
            "- Spawn points: open Level_3_Layout > Zone_1/2/3 > Generated_ZoneN. Drag them anywhere.\n" +
            "- Game Manager > Levels > Level 3 > Spawn Rules lists them.\n" +
            "- The Console has the distance report.", "OK");
    }

    // ---------------------------------------------------------------- building blocks
    private struct RuleInfo
    {
        public string label; public GameObject prefab; public List<Transform> points; public int weight; public int zone;
        public RuleInfo(string label, GameObject prefab, List<Transform> points, int weight, int zone)
        {
            this.label = label; this.prefab = prefab; this.points = points; this.weight = weight; this.zone = zone;
        }
    }

    private static List<Transform> BuildPoints(Pt[] data, TargetSpawnPointGizmo.Kind kind, Transform parent, Vector3 origin, StringBuilder report)
    {
        var result = new List<Transform>();
        for (int i = 0; i < data.Length; i++)
        {
            Pt p = data[i];
            Vector3 pos = new Vector3(origin.x + p.x, origin.y + p.h, origin.z + p.z);

            GameObject go = new GameObject("SP_" + p.name);
            Undo.RegisterCreatedObjectUndo(go, "Build Level 3 Setup");
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, p.yaw, 0f));

            TargetSpawnPointGizmo gizmo = go.AddComponent<TargetSpawnPointGizmo>();
            gizmo.PointKind = kind;
            gizmo.Label = p.name;
            EditorUtility.SetDirty(gizmo);

            // A simple stand under static targets that float above the floor
            if (kind == TargetSpawnPointGizmo.Kind.Static && p.h > 0.2f)
            {
                GameObject stand = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Undo.RegisterCreatedObjectUndo(stand, "Build Level 3 Setup");
                stand.name = "Stand_" + p.name;
                stand.transform.SetParent(parent, false);
                stand.transform.position = new Vector3(pos.x, origin.y + p.h * 0.5f, pos.z);
                stand.transform.localScale = new Vector3(1.4f, p.h, 1.4f);
            }

            float dx = p.x - PlayerStartX;
            float dz = p.z - PlayerStartZ;
            float dist = Mathf.Sqrt(dx * dx + dz * dz);
            report.AppendLine("  " + p.name.PadRight(24) + dist.ToString("0.0") + " m" + (dist < MinShotDistance ? "   <-- closer than the minimum shot distance" : ""));

            result.Add(go.transform);
        }
        return result;
    }

    private static void BuildWalls(Wall[] walls, Transform parent, Vector3 origin, Transform wallTemplate, Transform glassTemplate, string zoneTag)
    {
        for (int i = 0; i < walls.Length; i++)
        {
            Wall w = walls[i];
            Transform template = w.glass ? glassTemplate : wallTemplate;
            string baseName = (w.glass ? "Glass_" : "BouncyWall_") + zoneTag + "_" + (i + 1);

            GameObject go;
            if (template != null)
            {
                go = Object.Instantiate(template.gameObject);
                go.name = baseName;
                go.SetActive(true);
            }
            else
            {
                go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.name = baseName;
                go.transform.localScale = w.glass ? new Vector3(0.09f, 4.13f, 4.81f) : new Vector3(0.69f, 4.13f, 4.81f);
            }

            Undo.RegisterCreatedObjectUndo(go, "Build Level 3 Setup");
            go.transform.SetParent(parent, false);
            // The Level 2 walls are centered 1.3 m above the floor.
            go.transform.SetPositionAndRotation(new Vector3(origin.x + w.x, origin.y + 1.3f, origin.z + w.z), Quaternion.Euler(0f, w.yaw, 0f));
        }
    }

    private static void PlacePickup(string prefabName, Transform parent, Vector3 origin, float x, float z)
    {
        GameObject prefab = FindPrefab(prefabName, "Object Prefab");
        if (prefab == null)
        {
            Debug.LogWarning("[Level3Builder] Power-up prefab '" + prefabName + "' was not found, skipped.");
            return;
        }

        GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        Undo.RegisterCreatedObjectUndo(instance, "Build Level 3 Setup");
        instance.transform.position = new Vector3(origin.x + x, origin.y + 0.4f, origin.z + z);
    }

    private static void BuildCrosswind(Transform zone3Container)
    {
        Transform source = FindInScene("Level_2_Layout/WINDAREA");
        if (source == null)
        {
            Debug.LogWarning("[Level3Builder] 'Level_2_Layout/WINDAREA' was not found, so no crosswind was added to Zone 3. " +
                             "You can duplicate your wind area into Zone_3 by hand.");
            return;
        }

        GameObject clone = Object.Instantiate(source.gameObject);
        clone.name = "WINDAREA_Level3_Crosswind";
        clone.SetActive(true);
        Undo.RegisterCreatedObjectUndo(clone, "Build Level 3 Setup");
        clone.transform.SetParent(zone3Container, false);   // inside the generated container, so a rebuild replaces it
        clone.transform.localPosition = source.localPosition;

        Component wind = clone.GetComponent("WindZoneTirador");
        if (wind != null)
        {
            SerializedObject so = new SerializedObject(wind);
            SerializedProperty dir = so.FindProperty("windDirection");
            SerializedProperty strength = so.FindProperty("windStrength");
            if (dir != null) dir.vector3Value = new Vector3(0f, 0f, 1f);   // blows sideways across the shooting lane
            if (strength != null) strength.floatValue = 4f;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }

    private static void RemoveOldRails(Transform zone)
    {
        var toRemove = new List<GameObject>();
        for (int i = 0; i < zone.childCount; i++)
        {
            Transform child = zone.GetChild(i);
            if (child.name.StartsWith("movingTargetRail")) toRemove.Add(child.gameObject);
        }
        for (int i = 0; i < toRemove.Count; i++) Undo.DestroyObjectImmediate(toRemove[i]);
    }

    // ---------------------------------------------------------------- game manager
    private static bool ConfigureGameManager(GameManagerTirador gm, Transform layout, Transform[] zones, List<RuleInfo> rules)
    {
        SerializedObject so = new SerializedObject(gm);
        SerializedProperty levels = so.FindProperty("levels");
        if (levels == null || !levels.isArray) return false;

        int index = -1;
        for (int i = 0; i < levels.arraySize; i++)
        {
            SerializedProperty nameProp = levels.GetArrayElementAtIndex(i).FindPropertyRelative("levelName");
            if (nameProp != null && (nameProp.stringValue.Contains("Level 3") || nameProp.stringValue.Contains("Carnival")))
            {
                index = i;
                break;
            }
        }
        if (index < 0 && levels.arraySize > 2) index = 2;
        if (index < 0) return false;

        SerializedProperty level = levels.GetArrayElementAtIndex(index);

        SetInt(level, "targetsNeededToWin", 15);
        SetBool(level, "isTimedLevel", true);
        SetFloat(level, "timeLimitInSeconds", 270f);
        SetInt(level, "amountOfAmmoToSpawn", 4);

        SetBool(level, "useRangeMission", true);
        SetFloat(level, "minimumShotDistance", MinShotDistance);
        SetEnum(level, "rangeFailMode", 0);          // 0 = HitDoesNotCount
        SetBool(level, "rangeIgnoreHeight", false);

        SerializedProperty layoutProp = level.FindPropertyRelative("layoutParent");
        if (layoutProp != null) layoutProp.objectReferenceValue = layout.gameObject;

        SerializedProperty zoneArray = level.FindPropertyRelative("zones");
        if (zoneArray != null)
        {
            zoneArray.arraySize = zones.Length;
            for (int i = 0; i < zones.Length; i++) zoneArray.GetArrayElementAtIndex(i).objectReferenceValue = zones[i].gameObject;
        }

        SerializedProperty ruleArray = level.FindPropertyRelative("spawnRules");
        if (ruleArray == null) return false;

        ruleArray.arraySize = rules.Count;
        for (int i = 0; i < rules.Count; i++)
        {
            SerializedProperty el = ruleArray.GetArrayElementAtIndex(i);
            el.FindPropertyRelative("label").stringValue = rules[i].label;
            el.FindPropertyRelative("targetPrefab").objectReferenceValue = rules[i].prefab;
            el.FindPropertyRelative("weight").intValue = rules[i].weight;
            el.FindPropertyRelative("onlyInZone").intValue = rules[i].zone;

            SerializedProperty pts = el.FindPropertyRelative("spawnPoints");
            pts.arraySize = rules[i].points.Count;
            for (int j = 0; j < rules[i].points.Count; j++)
                pts.GetArrayElementAtIndex(j).objectReferenceValue = rules[i].points[j];
        }

        SerializedProperty announcements = level.FindPropertyRelative("zoneAnnouncements");
        if (announcements != null)
        {
            string[,] text =
            {
                { "ZONE 1: BANK SHOTS",
                  "Targets hide behind rubber walls and frosted glass. Bounce your shots off the blue walls, and grab the Trajectory Beam to preview the ricochet." },
                { "ZONE 2: THE SHOOTING GALLERY",
                  "Sliding rails and swinging pendulums! Lead your shots, and use the Chrono Stopwatch to slow time." },
                { "ZONE 3: BLACKOUT & CROSSWIND",
                  "The lights cut out and a crosswind pushes your rocks sideways. Steel targets only break with the big rock. Follow the red glow!" },
            };

            if (announcements.arraySize < 3) announcements.arraySize = 3;
            for (int i = 0; i < 3; i++)
            {
                SerializedProperty a = announcements.GetArrayElementAtIndex(i);
                SerializedProperty title = a.FindPropertyRelative("zoneTitle");
                SerializedProperty desc = a.FindPropertyRelative("zoneDescription");
                if (title != null) title.stringValue = text[i, 0];
                if (desc != null) desc.stringValue = text[i, 1];
            }
        }

        so.ApplyModifiedProperties();
        EditorUtility.SetDirty(gm);
        return true;
    }

    private static void SetInt(SerializedProperty parent, string name, int value)
    {
        SerializedProperty p = parent.FindPropertyRelative(name);
        if (p != null) p.intValue = value;
    }

    private static void SetFloat(SerializedProperty parent, string name, float value)
    {
        SerializedProperty p = parent.FindPropertyRelative(name);
        if (p != null) p.floatValue = value;
    }

    private static void SetBool(SerializedProperty parent, string name, bool value)
    {
        SerializedProperty p = parent.FindPropertyRelative(name);
        if (p != null) p.boolValue = value;
    }

    private static void SetEnum(SerializedProperty parent, string name, int value)
    {
        SerializedProperty p = parent.FindPropertyRelative(name);
        if (p != null) p.enumValueIndex = value;
    }

    // ---------------------------------------------------------------- helpers
    private static void SetActiveWithUndo(GameObject go, bool active)
    {
        if (go.activeSelf == active) return;
        Undo.RecordObject(go, "Build Level 3 Setup");
        go.SetActive(active);
    }

    // Finds an object by path in the open scene, including objects that are switched off.
    private static Transform FindInScene(string path)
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

    private static GameObject FindPrefab(string prefabName, string preferredFolderPart)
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

    // Makes (once) a prefab variant of the static target that carries a TargetArmor, so it needs the big rock.
    private static GameObject GetOrCreateHeavyVariant(GameObject basePrefab)
    {
        string basePath = AssetDatabase.GetAssetPath(basePrefab);
        string folder = System.IO.Path.GetDirectoryName(basePath).Replace('\\', '/');
        string heavyPath = folder + "/" + basePrefab.name + "_Heavy.prefab";

        GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(heavyPath);
        if (existing != null) return existing;

        System.Type armorType = System.Type.GetType("TargetArmor, Assembly-CSharp");
        if (armorType == null)
        {
            Debug.LogWarning("[Level3Builder] The TargetArmor script was not found, so no heavy target was made. " +
                             "The 'Zone 3 - Heavy steel target' rule uses the normal static target instead.");
            return null;
        }

        GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(basePrefab);
        Component armor = instance.AddComponent(armorType);

        SerializedObject so = new SerializedObject(armor);
        SerializedProperty minMass = so.FindProperty("minimumBulletMass");
        if (minMass != null) minMass.floatValue = 2f;      // only the big rock (2.5 kg) breaks it
        so.ApplyModifiedPropertiesWithoutUndo();

        GameObject saved = PrefabUtility.SaveAsPrefabAsset(instance, heavyPath);
        Object.DestroyImmediate(instance);
        return saved;
    }
}
#endif