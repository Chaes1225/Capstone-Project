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

    [Header("Hit FX")]
    [SerializeField] private GameObject hitEffectPrefab;

    private Vector3 initialPosition;
    private bool isHit = false;

    void Start()
    {
        initialPosition = transform.position;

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

        Vector3 moveAxis = moveOnLocalX ? transform.right : transform.forward;
        transform.position = initialPosition + (moveAxis * offset);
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