using UnityEngine;
using UnityEditor;
using System.IO;
using System.Linq;

public class AutoAssignTextures : EditorWindow
{
    [MenuItem("Tools/Extract & Auto-Assign Map Textures")]
    public static void ExtractAndAssign()
    {
        string fbxPath = "Assets/Map/Environment - Remake v3.fbx";
        string extractFolder = "Assets/Map/ExtractedMaterials";

        if (!AssetDatabase.IsValidFolder(extractFolder))
        {
            AssetDatabase.CreateFolder("Assets/Map", "ExtractedMaterials");
        }

        // 1. Extract locked sub-asset materials from the FBX so they become editable
        Object[] subAssets = AssetDatabase.LoadAllAssetsAtPath(fbxPath);
        AssetImporter fbxImporter = AssetImporter.GetAtPath(fbxPath);

        foreach (Object obj in subAssets)
        {
            if (obj is Material mat)
            {
                string destPath = $"{extractFolder}/{mat.name}.mat";
                if (AssetDatabase.LoadAssetAtPath<Material>(destPath) == null)
                {
                    string err = AssetDatabase.ExtractAsset(mat, destPath);
                    if (string.IsNullOrEmpty(err))
                    {
                        Material extractedMat = AssetDatabase.LoadAssetAtPath<Material>(destPath);
                        fbxImporter.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), mat.name), extractedMat);
                    }
                }
            }
        }

        AssetDatabase.WriteImportSettingsIfDirty(fbxPath);
        AssetDatabase.ImportAsset(fbxPath, ImportAssetOptions.ForceUpdate);

        // 2. Gather all textures inside Assets/Map/textures
        string[] texGuids = AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Map/textures" });
        var textures = texGuids
            .Select(g => AssetDatabase.GUIDToAssetPath(g))
            .Select(p => new { Path = p, Name = Path.GetFileNameWithoutExtension(p).ToLower() })
            .ToList();

        // 3. Assign textures into the unlocked .mat files
        string[] matGuids = AssetDatabase.FindAssets("t:Material", new[] { extractFolder });
        int updatedCount = 0;

        foreach (string guid in matGuids)
        {
            string matPath = AssetDatabase.GUIDToAssetPath(guid);
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null) continue;

            // Strip prefixes/numbers (e.g., "Stylized Wood.002" -> "wood", "Roofings.011" -> "roofings")
            string cleanName = mat.name.ToLower()
                .Replace("stylized", "").Replace("realistic", "")
                .Split('.')[0].Trim();

            if (string.IsNullOrEmpty(cleanName)) continue;

            // Match Base Color / Diffuse texture and assign to Base Map
            var baseTexEntry = textures.FirstOrDefault(t =>
                t.Name.Contains(cleanName) &&
                (t.Name.Contains("basecolor") || t.Name.Contains("diff") || t.Name.Contains("albedo") || t.Name.Contains("color")));

            if (baseTexEntry != null)
            {
                Texture2D baseTex = AssetDatabase.LoadAssetAtPath<Texture2D>(baseTexEntry.Path);
                mat.SetTexture("_BaseMap", baseTex);
                EditorUtility.SetDirty(mat);
                updatedCount++;
            }

            // Match Normal / Bump texture, convert to Normal Map if needed, and assign
            var normTexEntry = textures.FirstOrDefault(t =>
                t.Name.Contains(cleanName) &&
                (t.Name.Contains("normal") || t.Name.Contains("bump")));

            if (normTexEntry != null)
            {
                TextureImporter importer = AssetImporter.GetAtPath(normTexEntry.Path) as TextureImporter;
                if (importer != null && importer.textureType != TextureImporterType.NormalMap)
                {
                    importer.textureType = TextureImporterType.NormalMap;
                    if (normTexEntry.Name.Contains("bump")) importer.convertToNormalmap = true;
                    importer.SaveAndReimport();
                }

                Texture2D normTex = AssetDatabase.LoadAssetAtPath<Texture2D>(normTexEntry.Path);
                mat.SetTexture("_BumpMap", normTex);
                mat.EnableKeyword("_NORMALMAP");
                EditorUtility.SetDirty(mat);
            }
        }

        AssetDatabase.SaveAssets();
        Debug.Log($"Extracted materials and assigned textures to {updatedCount} materials!");
    }
}