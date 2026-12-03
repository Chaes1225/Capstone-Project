using UnityEngine;

[RequireComponent(typeof(Collider))]
public class MovingTargetRail : MonoBehaviour
{
    [Header("Rail Movement Settings")]
    [Tooltip("Total distance the target travels along its track")]
    [SerializeField] private float moveDistance = 4f;
    [Tooltip("Movement speed along the rail")]
    [SerializeField] private float speed = 2.5f;
    [Tooltip("If true, slides along local X (left/right). If false, slides along local Z (forward/backward)")]
    [SerializeField] private bool moveOnLocalX = true;

    [Header("Roll Like A Wheel (optional)")]
    [Tooltip("ON: the target rolls like a real wheel while it slides, and rolls the way it moves. The roll turns it around the CENTER of its mesh, so the model's pivot does not need to be in the middle.")]
    [SerializeField] private bool rollLikeWheel = false;
    [Tooltip("Radius of the wheel in meters. 0 = worked out from the model's size.")]
    [SerializeField] private float wheelRadius = 0f;
    [Tooltip("The line the wheel turns around, in the model's own space (its axle). A wheel facing forward along the model's blue arrow (Z) that slides along local X turns around (0, 0, -1). If it rolls the wrong way, tick Reverse Roll.")]
    [SerializeField] private Vector3 axleLocal = new Vector3(0f, 0f, -1f);
    [Tooltip("Tick if the wheel turns the opposite way to its movement.")]
    [SerializeField] private bool reverseRoll = false;

    [Header("Hit FX")]
    [SerializeField] private GameObject hitEffectPrefab;

    private Vector3 initialPosition;
    private Quaternion initialRotation;
    private bool isHit = false;

    // Wheel roll
    private Vector3 localCenter;       // the middle of the mesh, in the target's own space
    private Vector3 initialCenter;     // the same point in the world at the start
    private float radius = 0.5f;

    void Start()
    {
        initialPosition = transform.position;
        initialRotation = transform.rotation;

        if (rollLikeWheel) SetupWheel();

        // Ensure collider is present and tag is assigned
        if (!CompareTag("Target"))
        {
            gameObject.tag = "Target";
        }

        // Add kinematic rigidbody if missing to ensure accurate projectile collision detection
        Rigidbody rb = GetComponent<Rigidbody>();
        if (rb == null)
        {
            rb = gameObject.AddComponent<Rigidbody>();
        }
        rb.isKinematic = true;
    }

    void Update()
    {
        if (isHit) return;

        // Smooth back-and-forth ping-pong centered around the spawn position
        float offset = Mathf.PingPong(Time.time * speed, moveDistance) - (moveDistance * 0.5f);

        // Use the starting direction (the target may turn while it rolls)
        Vector3 moveAxis = initialRotation * (moveOnLocalX ? Vector3.right : Vector3.forward);

        if (!rollLikeWheel)
        {
            transform.position = initialPosition + (moveAxis * offset);
            return;
        }

        // Rolling: turned by the distance travelled divided by the radius, so the tire never slides on the ground
        float angle = (offset / radius) * Mathf.Rad2Deg * (reverseRoll ? -1f : 1f);
        Vector3 axle = axleLocal.sqrMagnitude > 0.0001f ? axleLocal.normalized : Vector3.back;
        Quaternion rotation = initialRotation * Quaternion.AngleAxis(angle, axle);

        // Turn around the middle of the mesh, while that middle travels along the rail
        Vector3 center = initialCenter + moveAxis * offset;
        transform.rotation = rotation;
        transform.position = center - rotation * Vector3.Scale(localCenter, transform.lossyScale);
    }

    // Finds the middle of the mesh and the wheel radius
    private void SetupWheel()
    {
        Renderer[] renderers = GetComponentsInChildren<Renderer>();
        bool found = false;
        Bounds bounds = new Bounds(transform.position, Vector3.zero);
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer r = renderers[i];
            if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
            if (!found) { bounds = r.bounds; found = true; }
            else bounds.Encapsulate(r.bounds);
        }

        if (!found)
        {
            rollLikeWheel = false;
            return;
        }

        initialCenter = bounds.center;
        // the middle in the target's own space, ignoring its scale (so it stays right while the target turns)
        Vector3 offsetWorld = bounds.center - transform.position;
        Vector3 offsetLocalScaled = Quaternion.Inverse(transform.rotation) * offsetWorld;
        Vector3 s = transform.lossyScale;
        localCenter = new Vector3(
            Mathf.Abs(s.x) > 0.0001f ? offsetLocalScaled.x / s.x : 0f,
            Mathf.Abs(s.y) > 0.0001f ? offsetLocalScaled.y / s.y : 0f,
            Mathf.Abs(s.z) > 0.0001f ? offsetLocalScaled.z / s.z : 0f);

        if (wheelRadius > 0.001f)
        {
            radius = wheelRadius;
        }
        else
        {
            // Radius = half of the larger of the two sizes across the axle
            Vector3 size;
            Renderer own = GetComponent<Renderer>();
            if (own != null)
            {
                // The model's own size in its own space: right whatever angle the target was spawned at
                Vector3 ls = own.localBounds.size;
                Vector3 sc = transform.lossyScale;
                size = new Vector3(Mathf.Abs(ls.x * sc.x), Mathf.Abs(ls.y * sc.y), Mathf.Abs(ls.z * sc.z));
            }
            else
            {
                size = Quaternion.Inverse(transform.rotation) * bounds.size;
                size = new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z));
            }
            Vector3 a = axleLocal.sqrMagnitude > 0.0001f ? axleLocal.normalized : Vector3.back;
            int axleIndex = (Mathf.Abs(a.x) >= Mathf.Abs(a.y) && Mathf.Abs(a.x) >= Mathf.Abs(a.z)) ? 0 : (Mathf.Abs(a.y) >= Mathf.Abs(a.z) ? 1 : 2);
            float d0 = axleIndex == 0 ? 0f : size.x;
            float d1 = axleIndex == 1 ? 0f : size.y;
            float d2 = axleIndex == 2 ? 0f : size.z;
            radius = Mathf.Max(0.05f, 0.5f * Mathf.Max(d0, Mathf.Max(d1, d2)));
        }
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (isHit) return;

        if (collision.gameObject.CompareTag("Ammo"))
        {
            Bullet bullet = FindBullet(collision.collider);
            if (IsBlockedByArmor(bullet, collision.contacts[0].point)) return;

            OnTargetHit(collision.contacts[0].point, bullet);
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (isHit) return;

        if (other.CompareTag("Ammo"))
        {
            Bullet bullet = FindBullet(other);
            if (IsBlockedByArmor(bullet, transform.position)) return;

            OnTargetHit(transform.position, bullet);
        }
    }

    // Heavy targets (TargetArmor): a shot that is too weak bounces off and the target is not hit
    private bool IsBlockedByArmor(Bullet bullet, Vector3 hitPoint)
    {
        if (bullet == null) return false;

        TargetArmor armor = GetComponentInParent<TargetArmor>();
        if (armor == null || armor.CanBreak(bullet.Mass, bullet.LaunchEnergy)) return false;

        armor.OnBlocked(hitPoint, bullet.Mass, bullet.LaunchEnergy);
        return true;
    }

    private static Bullet FindBullet(Collider hitCollider)
    {
        return hitCollider != null ? hitCollider.GetComponentInParent<Bullet>() : null;
    }

    private void OnTargetHit(Vector3 contactPoint, Bullet bullet)
    {
        isHit = true;

        if (hitEffectPrefab != null)
        {
            Instantiate(hitEffectPrefab, contactPoint, Quaternion.identity);
        }

        if (GameManagerTirador.Instance != null)
        {
            // Tell the manager where the shot came from so the level's range mission can check the distance.
            if (bullet != null)
                GameManagerTirador.Instance.TargetHit(bullet.ShotOrigin, transform.position);
            else
                GameManagerTirador.Instance.TargetHit();
        }

        Destroy(gameObject);
    }
}