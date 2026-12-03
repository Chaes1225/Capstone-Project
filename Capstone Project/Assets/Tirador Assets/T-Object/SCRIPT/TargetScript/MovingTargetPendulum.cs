using UnityEngine;

[RequireComponent(typeof(Collider))]
public class MovingTargetPendulum : MonoBehaviour
{
    [Header("Pendulum Settings")]
    [SerializeField] private float swingAngle = 45f;
    [SerializeField] private float swingSpeed = 2f;
    [SerializeField] private Vector3 swingAxis = Vector3.forward;

    [Header("Hit FX")]
    [SerializeField] private GameObject hitEffectPrefab;

    private Quaternion initialLocalRotation;
    private bool isHit = false;

    void Start()
    {
        initialLocalRotation = transform.localRotation;

        if (!CompareTag("Target"))
        {
            gameObject.tag = "Target";
        }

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

        float angle = Mathf.Sin(Time.time * swingSpeed) * swingAngle;
        transform.localRotation = initialLocalRotation * Quaternion.AngleAxis(angle, swingAxis);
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