#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// One-click post processing for the warm sunset Tirador look (URP).
/// Menu: Tools > Tirador > Setup Post Processing
/// Creates (or updates) a Volume Profile asset and a Global Volume in the open scene,
/// and switches Post Processing + SMAA anti-aliasing on for the Main Camera.
/// Run it again any time to reset the look; then tweak the profile in the Inspector.
/// </summary>
public static class TiradorPostProcessingSetup
{
    private const string Folder = "Assets/Tirador Assets/Post Processing";
    private const string ProfilePath = Folder + "/TiradorVolumeProfile.asset";
    private const string VolumeName = "Tirador Post Processing";

    [MenuItem("Tools/Tirador/Setup Post Processing")]
    public static void Setup()
    {
        if (GraphicsSettings.currentRenderPipeline == null)
        {
            EditorUtility.DisplayDialog("Post Processing",
                "No render pipeline asset is assigned (Project Settings > Graphics > Default Render Pipeline).\n\n" +
                "Assign your URP asset there first, then run this again.", "OK");
            return;
        }

        VolumeProfile profile = CreateProfile();

        // Global Volume in the scene
        Volume volume = null;
        Volume[] existing = Object.FindObjectsOfType<Volume>(true);
        for (int i = 0; i < existing.Length; i++)
        {
            if (existing[i].gameObject.name == VolumeName) { volume = existing[i]; break; }
        }

        if (volume == null)
        {
            GameObject go = new GameObject(VolumeName);
            Undo.RegisterCreatedObjectUndo(go, "Create Post Processing Volume");
            volume = go.AddComponent<Volume>();
        }

        volume.isGlobal = true;
        volume.priority = 0f;
        volume.weight = 1f;
        volume.sharedProfile = profile;
        EditorUtility.SetDirty(volume);

        // Camera: post processing + SMAA
        string cameraNote = "";
        Camera cam = Camera.main;
        if (cam != null)
        {
            UniversalAdditionalCameraData data = cam.GetUniversalAdditionalCameraData();
            Undo.RecordObject(data, "Enable Post Processing");
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            data.antialiasingQuality = AntialiasingQuality.High;
            EditorUtility.SetDirty(data);
        }
        else
        {
            cameraNote = "\n\nNo camera tagged MainCamera was found: tick Post Processing on your camera by hand.";
        }

        EditorSceneManager.MarkSceneDirty(volume.gameObject.scene);
        AssetDatabase.SaveAssets();

        EditorUtility.DisplayDialog("Post Processing",
            "Done. Look in the Game view.\n\nVolume: '" + VolumeName + "' in the Hierarchy\nProfile: " + ProfilePath +
            "\n\nSave the scene (Ctrl+S)." + cameraNote, "OK");

        Selection.activeObject = volume.gameObject;
    }

    private static VolumeProfile CreateProfile()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Tirador Assets/Post Processing"))
        {
            AssetDatabase.CreateFolder("Assets/Tirador Assets", "Post Processing");
        }

        // Start fresh so re-running resets the look
        if (AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath) != null)
        {
            AssetDatabase.DeleteAsset(ProfilePath);
        }

        VolumeProfile profile = ScriptableObject.CreateInstance<VolumeProfile>();
        AssetDatabase.CreateAsset(profile, ProfilePath);

        // Tonemapping: filmic look, richer contrast
        Tonemapping tone = AddComponent<Tonemapping>(profile);
        tone.mode.Override(TonemappingMode.ACES);

        // Bloom: soft glow on bright things (sky, wind dust, target outline, trajectory line)
        Bloom bloom = AddComponent<Bloom>(profile);
        bloom.threshold.Override(1.0f);
        bloom.intensity.Override(0.55f);
        bloom.scatter.Override(0.7f);
        bloom.tint.Override(new Color(1f, 0.88f, 0.75f));

        // Color grading: a little more punch, warm overall
        ColorAdjustments color = AddComponent<ColorAdjustments>(profile);
        color.postExposure.Override(0.1f);
        color.contrast.Override(14f);
        color.saturation.Override(10f);
        color.colorFilter.Override(new Color(1f, 0.96f, 0.9f));

        // Split toning: cool shadows + warm highlights = colour depth
        SplitToning split = AddComponent<SplitToning>(profile);
        split.shadows.Override(new Color(0.36f, 0.42f, 0.62f));
        split.highlights.Override(new Color(1f, 0.78f, 0.55f));
        split.balance.Override(-10f);

        // Vignette: pulls the eye to the centre / crosshair
        Vignette vig = AddComponent<Vignette>(profile);
        vig.intensity.Override(0.28f);
        vig.smoothness.Override(0.45f);
        vig.rounded.Override(false);
        vig.color.Override(new Color(0.12f, 0.05f, 0.04f));

        // Depth of field: only softens the far distance, targets stay sharp
        DepthOfField dof = AddComponent<DepthOfField>(profile);
        dof.mode.Override(DepthOfFieldMode.Gaussian);
        dof.gaussianStart.Override(60f);
        dof.gaussianEnd.Override(180f);
        dof.gaussianMaxRadius.Override(0.9f);
        dof.highQualitySampling.Override(false);

        EditorUtility.SetDirty(profile);
        AssetDatabase.SaveAssets();
        return profile;
    }

    private static T AddComponent<T>(VolumeProfile profile) where T : VolumeComponent
    {
        T component = profile.Add<T>(false);
        component.name = typeof(T).Name;
        AssetDatabase.AddObjectToAsset(component, profile);
        return component;
    }
}
#endif