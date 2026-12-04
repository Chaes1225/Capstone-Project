using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Sticks this object (for example the slingshot) to the hand bone that REALLY moves in the animation.
/// Blender rigs often have extra skeletons and control bones that never move in the game, so an object placed under
/// the wrong bone just floats. This script only looks at the bones the body meshes are skinned to, watches them for a
/// moment, and picks the hand bone that moves the most.
///
/// SETUP: put this on the Slingshot Model (anywhere under the character). Press Play.
/// The Console prints which bones moved and which one was chosen. Then tune Local Position / Rotation / Scale live.
/// Play mode values are not kept: right-click the component > Copy Component, stop Play, right-click > Paste Component Values.
/// </summary>
public class AttachToBone : MonoBehaviour
{
    [Header("Which bone")]
    [Tooltip("ON: watch every bone whose name contains 'Name Contains' and 'Side', and use the one that moves the most. OFF: use 'Bone Name' as typed.")]
    [SerializeField] private bool pickMovingBone = true;
    [Tooltip("Part of the bone name to look for (not case sensitive).")]
    [SerializeField] private string nameContains = "hand";
    [Tooltip("The side of the body, for example .R for the right hand or .L for the left. Leave empty for both.")]
    [SerializeField] private string side = ".R";
    [Tooltip("How long to watch the bones before choosing (seconds).")]
    [SerializeField] private float watchSeconds = 1.5f;
    [Tooltip("Used when 'Pick Moving Bone' is OFF. Exact name first, then any bone whose name ends with this text.")]
    [SerializeField] private string boneName = "hand.R";
    [Tooltip("The character this belongs to. Leave empty to use the object that has the Animator above this one.")]
    [SerializeField] private Transform characterRoot;

    [Header("Where it sits in the hand (relative to the bone)")]
    [SerializeField] private Vector3 localPosition = Vector3.zero;
    [SerializeField] private Vector3 localEulerAngles = Vector3.zero;
    [Tooltip("Multiplied on the bone's own scale, so it may need to be small (for example 0.01) or large. Tune it while playing.")]
    [SerializeField] private Vector3 localScale = new Vector3(0.01f, 0.01f, 0.01f);

    private Transform root;
    private Transform bone;
    private readonly List<Transform> candidates = new List<Transform>();
    private readonly List<Vector3> lastPos = new List<Vector3>();
    private readonly List<float> travelled = new List<float>();
    private float watchTimer;
    private bool watching;

    private void Start()
    {
        root = characterRoot;
        if (root == null)
        {
            Animator anim = GetComponentInParent<Animator>(true);
            root = anim != null ? anim.transform : transform.root;
        }

        if (pickMovingBone) BeginWatching();
        else AttachTo(FindByName());
    }

    // ---------------------------------------------------------------- pick the bone that moves
    private void BeginWatching()
    {
        SkinnedMeshRenderer[] meshes = root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        string key = (nameContains ?? "").ToLowerInvariant();
        string sd = (side ?? "").ToLowerInvariant();

        for (int m = 0; m < meshes.Length; m++)
        {
            Transform[] bones = meshes[m].bones;
            for (int b = 0; b < bones.Length; b++)
            {
                Transform t = bones[b];
                if (t == null || candidates.Contains(t)) continue;
                string n = t.name.ToLowerInvariant();
                if (key.Length > 0 && !n.Contains(key)) continue;
                if (sd.Length > 0 && !n.Contains(sd)) continue;
                candidates.Add(t);
                lastPos.Add(root.InverseTransformPoint(t.position));
                travelled.Add(0f);
            }
        }

        if (candidates.Count == 0)
        {
            Debug.LogWarning("[AttachToBone] No skinned bone of " + root.name + " contains '" + nameContains + "' and '" + side +
                             "'. Check the Skinned Mesh Renderer > Bones list of a body mesh (for example Shirt) for the right names.", this);
            return;
        }

        watching = true;
        watchTimer = 0f;
    }

    private void Update()
    {
        if (!watching) return;

        for (int i = 0; i < candidates.Count; i++)
        {
            Vector3 p = root.InverseTransformPoint(candidates[i].position);
            travelled[i] += Vector3.Distance(p, lastPos[i]);   // movement relative to the character, so walking does not count
            lastPos[i] = p;
        }

        watchTimer += Time.deltaTime;
        if (watchTimer < watchSeconds) return;

        watching = false;
        int best = 0;
        for (int i = 1; i < candidates.Count; i++) if (travelled[i] > travelled[best]) best = i;

        // Report everything so you can see what the rig really does
        string report = "[AttachToBone] Hand bones and how far each moved in " + watchSeconds + " s:\n";
        for (int i = 0; i < candidates.Count; i++) report += "  " + candidates[i].name + "  =  " + travelled[i].ToString("0.0000") + (i == best ? "   <-- chosen" : "") + "\n";
        Debug.Log(report, this);

        if (travelled[best] < 0.0005f)
        {
            Animator a = root.GetComponentInChildren<Animator>(true);
            Debug.LogWarning("[AttachToBone] None of these bones moved. The character is probably not being animated: " +
                (a == null ? "there is no Animator." : (a.runtimeAnimatorController == null ? "the Animator has no controller." : "check that the Animator Controller's default state plays an animation that moves the hand, and that the Animator is enabled.")), this);
        }

        AttachTo(candidates[best]);
    }

    // ---------------------------------------------------------------- manual name
    private Transform FindByName()
    {
        SkinnedMeshRenderer[] meshes = root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        Transform exact = null, ends = null;
        for (int m = 0; m < meshes.Length && exact == null; m++)
        {
            Transform[] bones = meshes[m].bones;
            for (int b = 0; b < bones.Length; b++)
            {
                Transform t = bones[b];
                if (t == null) continue;
                if (t.name == boneName) { exact = t; break; }
                if (ends == null && t.name.EndsWith(boneName)) ends = t;
            }
        }
        Transform found = exact != null ? exact : ends;
        if (found == null) Debug.LogWarning("[AttachToBone] No bone named '" + boneName + "' is used by the body meshes of " + root.name + ".", this);
        return found;
    }

    private void AttachTo(Transform target)
    {
        if (target == null) return;
        bone = target;
        transform.SetParent(bone, false);
        Apply();
    }

    private void LateUpdate()
    {
        // Applied every frame so values changed in the Inspector during Play show up at once
        if (bone != null) Apply();
    }

    private void Apply()
    {
        transform.localPosition = localPosition;
        transform.localRotation = Quaternion.Euler(localEulerAngles);
        transform.localScale = localScale;
    }
}