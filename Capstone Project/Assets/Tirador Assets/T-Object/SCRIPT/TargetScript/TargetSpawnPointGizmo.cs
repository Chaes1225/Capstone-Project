using TMPro;
using UnityEngine;

/// <summary>
/// Put this on a target spawn point (an empty GameObject) to SEE it in the Scene view:
///  - Static   : a colored sphere.
///  - Rail     : the sphere plus the line the rail target slides along (it uses the point's local X axis,
///               so rotate the point around Y to change the track direction).
///  - Pendulum : the sphere is the pivot; the rope and the swing arc are drawn below it.
/// Nothing here runs in the game. It only draws gizmos, so it is safe to leave on the objects.
/// </summary>
[ExecuteAlways]
public class TargetSpawnPointGizmo : MonoBehaviour
{
    public enum Kind { Static, Rail, Pendulum }

    [SerializeField] private Kind kind = Kind.Static;
    [SerializeField] private string label = "";

    [Header("Distance Sign (optional)")]
    [Tooltip("The shooting spot. When set, the sign above this point shows the distance from the spot, and it updates by itself when you move the spot or this point (also in the Scene view).")]
    [SerializeField] private Transform distanceFrom;
    [Tooltip("ON: in the game the sign shows the live distance from the PLAYER, wherever they roam (use this when the level has no shooting spot). In the editor it keeps the text it was built with.")]
    [SerializeField] private bool measureFromPlayer = false;
    [Tooltip("The 3D text that shows the distance. The Energy Level builder creates and assigns it.")]
    [SerializeField] private TextMeshPro distanceSign;
    [Tooltip("How high above the point the sign floats (meters).")]
    [SerializeField] private float signHeight = 1.4f;
    [SerializeField] private string distanceSuffix = " m";
    [Tooltip("In the game, show the sign only while a target is at this point. The signs of empty points and of other stations stay hidden, so the player reads the distance of the live target only.")]
    [SerializeField] private bool showOnlyWithTarget = true;
    [Tooltip("Extra meters around the point where a target still counts as 'here' (rail and pendulum targets move away from the point).")]
    [SerializeField] private float extraShowRadius = 0f;

    [Header("Target Placement")]
    [Tooltip("ON: the target is lifted or lowered so its BOTTOM sits exactly on this point. Use it for a point on top of a stand or a shelf, so every target (soda can, brick, armored) rests on it, whatever its own pivot is. OFF: the target's pivot is placed on the point (the old behavior). Not used for Pendulum points.")]
    [SerializeField] private bool snapTargetBase = false;
    [Tooltip("Extra height above the point when Snap Target Base is on (meters). 0 = touching.")]
    [SerializeField] private float baseHeightOffset = 0f;

    public bool ShouldSnapBase => snapTargetBase && kind != Kind.Pendulum;
    public float BaseHeightOffset => baseHeightOffset;

    [Header("Rail preview (match the prefab's values)")]
    [SerializeField] private float railTravel = 5f;

    [Header("Pendulum preview (match the prefab's values)")]
    [SerializeField] private float ropeLength = 2.4f;
    [SerializeField] private float swingAngle = 45f;

    // All live targets, looked up a few times per second and shared by every spawn point
    private static GameObject[] cachedTargets = new GameObject[0];
    private static float cacheTime = -10f;

    // The target standing at this point: the distance is measured to it, exactly like the Target panel does
    private Transform hereTarget;

    private bool TargetIsHere()
    {
        if (Time.unscaledTime < cacheTime || Time.unscaledTime - cacheTime > 0.15f)
        {
            cachedTargets = GameObject.FindGameObjectsWithTag("Target");
            cacheTime = Time.unscaledTime;
        }

        float radius = 1.5f + extraShowRadius;
        if (kind == Kind.Rail) radius += railTravel;
        else if (kind == Kind.Pendulum) radius += ropeLength;

        Vector3 p = transform.position;
        hereTarget = null;
        float best = float.MaxValue;
        for (int i = 0; i < cachedTargets.Length; i++)
        {
            GameObject g = cachedTargets[i];
            if (g == null || !g.activeInHierarchy) continue;
            Vector3 d = g.transform.position - p;
            d.y = 0f;
            float sq = d.sqrMagnitude;
            if (sq <= radius * radius && sq < best) { best = sq; hereTarget = g.transform; }
        }
        if (hereTarget != null) return true;
        return false;
    }

    private PlayerShoot shooterRef;

    private void Update()
    {
        if (distanceSign == null) return;
        bool live = measureFromPlayer && Application.isPlaying;
        if (distanceFrom == null && !live) return;

        // Game: hide the sign when no target is here (always visible in the editor so you can place things)
        bool targetHere = Application.isPlaying && TargetIsHere();
        bool show = !Application.isPlaying || !showOnlyWithTarget || targetHere;
        if (distanceSign.gameObject.activeSelf != show) distanceSign.gameObject.SetActive(show);
        if (!show) return;

        Vector3 from;
        if (live)
        {
            // Same starting point the Target panel uses (the fire point), so both always show the same number
            if (shooterRef == null) shooterRef = FindObjectOfType<PlayerShoot>();
            if (shooterRef != null && shooterRef.gameObject.activeInHierarchy)
                from = shooterRef.firePoint != null ? shooterRef.firePoint.position : shooterRef.transform.position + Vector3.up * 1.2f;
            else
            {
                Camera cam = Camera.main;
                if (cam == null) return;
                from = cam.transform.position;
            }
        }
        else from = distanceFrom.position;
        Vector3 to = transform.position;
        Vector3 flat = new Vector3(to.x - from.x, 0f, to.z - from.z);

        // Text: the horizontal distance from the shooting spot (or the player), rounded to whole meters
        // Real meters, measured exactly like the Target panel (game-manager scale and rules)
        Vector3 measureTo = (targetHere && hereTarget != null) ? hereTarget.position : to;
        float meters = (live && GameManagerTirador.Instance != null)
            ? GameManagerTirador.Instance.MeasureDistance(from, measureTo)
            : flat.magnitude * (GameManagerTirador.Instance != null ? GameManagerTirador.Instance.MetersPerUnit : 1f);
        string text = meters.ToString("0.0") + distanceSuffix;   // same rounding as the Target panel
        if (distanceSign.text != text) distanceSign.text = text;

        // Position: floats above the point, turned toward the shooting spot so it reads from there
        Transform sign = distanceSign.transform;
        Vector3 wantedPos = to + Vector3.up * signHeight;
        if ((sign.position - wantedPos).sqrMagnitude > 0.0001f) sign.position = wantedPos;

        if (flat.sqrMagnitude > 0.0001f)
        {
            Quaternion wantedRot = Quaternion.LookRotation(flat.normalized, Vector3.up);
            if (Quaternion.Angle(sign.rotation, wantedRot) > 0.1f) sign.rotation = wantedRot;
        }
    }

    public Kind PointKind { get => kind; set => kind = value; }
    public string Label { get => label; set => label = value; }
    public bool MeasureFromPlayer { get => measureFromPlayer; set => measureFromPlayer = value; }

    private Color GetColor()
    {
        switch (kind)
        {
            case Kind.Rail: return new Color(1f, 0.55f, 0.1f, 1f);
            case Kind.Pendulum: return new Color(0.75f, 0.35f, 1f, 1f);
            default: return new Color(0.2f, 0.9f, 0.4f, 1f);
        }
    }

    private void OnDrawGizmos()
    {
        Gizmos.color = GetColor();
        Vector3 p = transform.position;
        Gizmos.DrawWireSphere(p, 0.35f);
        Gizmos.DrawSphere(p, 0.12f);

        // Line down to the floor level of the point (helps judge the height)
        Gizmos.color = new Color(GetColor().r, GetColor().g, GetColor().b, 0.25f);
        Gizmos.DrawLine(p, new Vector3(p.x, p.y - 3f, p.z));

        Gizmos.color = GetColor();

        if (kind == Kind.Rail)
        {
            Vector3 axis = Quaternion.Euler(0f, transform.eulerAngles.y, 0f) * Vector3.right;
            Vector3 a = p - axis * (railTravel * 0.5f);
            Vector3 b = p + axis * (railTravel * 0.5f);
            Gizmos.DrawLine(a, b);
            Gizmos.DrawWireCube(a, Vector3.one * 0.5f);
            Gizmos.DrawWireCube(b, Vector3.one * 0.5f);
        }
        else if (kind == Kind.Pendulum)
        {
            // The pendulum swings in the plane of the point's local X axis and world up.
            Quaternion yaw = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);

            Vector3 prev = Vector3.zero;
            const int steps = 16;
            for (int i = 0; i <= steps; i++)
            {
                float angle = Mathf.Lerp(-swingAngle, swingAngle, i / (float)steps);
                Vector3 end = p + (yaw * Quaternion.AngleAxis(angle, Vector3.forward)) * (Vector3.down * ropeLength);
                if (i > 0) Gizmos.DrawLine(prev, end);
                prev = end;
            }

            Gizmos.DrawLine(p, p + Vector3.down * ropeLength);
            Gizmos.DrawWireSphere(p + Vector3.down * ropeLength, 0.3f);
        }

#if UNITY_EDITOR
        string text = string.IsNullOrEmpty(label) ? name : label;
        UnityEditor.Handles.color = GetColor();
        UnityEditor.Handles.Label(p + Vector3.up * 0.7f, text);
#endif
    }
}