using UnityEngine;

public enum JolenState
{
    InCircle,    // still a target inside the ring
    KnockedOut   // outside the ring: stored in the inventory
}

public class TargetJolen : MonoBehaviour
{
    [Header("Identity")]
    public int targetIndex = 1;
    [SerializeField] private MeshRenderer meshRenderer;

    [Header("Knock-Out Rules")]
    [Tooltip("The jolen's center must be this far past the ring line to count as out")]
    [SerializeField] private float exitMargin = 0.25f;
    [Tooltip("ON = the jolen disappears the moment it rolls past the ring line. OFF = it must also slow down first")]
    [SerializeField] private bool vanishInstantly = true;
    [Tooltip("Only used when Vanish Instantly is OFF: counts as knocked out once outside AND slower than this")]
    [SerializeField] private float settleSpeed = 0.25f;
    [Tooltip("Counts as knocked out anyway after being outside this long")]
    [SerializeField] private float maxOutsideTime = 1.5f;

    [Header("Rolling & Surface Friction")]
    [SerializeField] private float defaultDrag = 0.4f;
    [SerializeField] private float defaultAngularDrag = 0.4f;
    [SerializeField] private float highFrictionDrag = 2.5f;
    [SerializeField] private float highFrictionAngularDrag = 2.5f;
    [SerializeField] private float lowFrictionDrag = 0.01f;
    [SerializeField] private float lowFrictionAngularDrag = 0.01f;
    [Tooltip("Below this speed the jolen is slowed down so it comes to rest")]
    [SerializeField] private float settleBelowSpeed = 1.5f;
    [SerializeField] private float settleDamping = 3f;

    [Header("Realistic Collision & FX")]
    [SerializeField] private GameObject hitSparksPrefab;     // Sparks Effect
    [SerializeField] private AudioClip clackSound;           // Tunog ng pagtatama ng jolen
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private float minHitForceForSound = 1.0f;
    [SerializeField] private string playerTag = "Player";

    [Header("Boundary")]
    [SerializeField] private string boundaryTag = "OutOfBounds";
    [SerializeField] private float fallLimit = 8f;

    [Header("Knocked-Out Glow")]
    [SerializeField] private Color unlockedGlowColor = new Color(1f, 0.9f, 0.4f);
    [SerializeField] private float unlockedGlowIntensity = 0.7f;

    private Transform playerBall;
    private Camera mainCamera;
    private Rigidbody rb;
    private Collider targetCollider;

    private Vector3 baseScale = Vector3.one;
    private float baseMass = 1f;
    private JolenWeightClass weightClass = JolenWeightClass.Normal;
    private Color baseColor = Color.white;

    private Vector3 circleCenter;
    private float circleRadius = 0f;
    private Vector3 homePosition;
    private Vector3 knockedOutPosition;
    private float outsideTimer = 0f;

    public JolenState State { get; private set; } = JolenState.InCircle;
    public JolenWeightClass WeightClass => weightClass;
    public Color BaseColor => baseColor;

    public bool IsMoving
    {
        get
        {
            return rb != null && !rb.isKinematic && !rb.IsSleeping() && rb.velocity.sqrMagnitude > 0.09f;
        }
    }

    // True while any target/unlocked jolen is still rolling around
    public static bool AnyMoving()
    {
        TargetJolen[] all = Object.FindObjectsByType<TargetJolen>(FindObjectsSortMode.None);
        foreach (TargetJolen t in all)
        {
            if (t != null && t.IsMoving) return true;
        }
        return false;
    }

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        targetCollider = GetComponent<Collider>();
        if (targetCollider == null) targetCollider = GetComponentInChildren<Collider>();
        if (meshRenderer == null) meshRenderer = GetComponent<MeshRenderer>();
        if (meshRenderer == null) meshRenderer = GetComponentInChildren<MeshRenderer>();

        baseScale = transform.localScale;

        if (rb != null)
        {
            baseMass = rb.mass;

            // Real physics all the way: jolens push each other and heavy ones hit harder
            rb.isKinematic = false;
            rb.constraints = RigidbodyConstraints.None;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            rb.drag = defaultDrag;
            rb.angularDrag = defaultAngularDrag;
        }

        if (audioSource == null)
        {
            audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
            audioSource.spatialBlend = 1.0f; // 3D sound effect
        }
    }

    public void SetupTarget(Transform playerTransform, Camera cam, int orderNumber, Color targetColor,
                            JolenWeightClass weight, Vector3 ringCenter, float ringRadius)
    {
        playerBall = playerTransform;
        mainCamera = cam;
        targetIndex = orderNumber;
        circleCenter = ringCenter;
        circleRadius = ringRadius;
        State = JolenState.InCircle;
        outsideTimer = 0f;

        ApplyJolenIdentity(weight, targetColor);

        if (JolenGameManager.Instance != null)
        {
            JolenGameManager.Instance.RegisterTarget();
        }
    }

    // Called by the spawner once the jolen sits on the floor
    public void LockHome()
    {
        homePosition = transform.position;
        knockedOutPosition = transform.position;
        if (rb != null) rb.Sleep();
    }

    // Used when swapping places with the player's shooter jolen
    public void ApplyJolenIdentity(JolenWeightClass weight, Color color)
    {
        weightClass = weight;
        baseColor = color;

        transform.localScale = baseScale * JolenWeightSettings.ScaleMultiplier(weight);
        if (rb != null) rb.mass = baseMass * JolenWeightSettings.MassMultiplier(weight);

        if (meshRenderer != null)
        {
            meshRenderer.material.color = JolenWeightSettings.DisplayColor(color, weight);
        }

        RefreshGlow();
    }

    public float GetBottomY()
    {
        return (targetCollider != null) ? targetCollider.bounds.min.y : transform.position.y;
    }

    // Puts the jolen at a spot with its lowest point resting on the floor
    public void PlaceOnFloor(Vector3 position, float floorY)
    {
        if (rb != null && !rb.isKinematic)
        {
            rb.velocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }

        transform.position = position;
        Physics.SyncTransforms();

        float lift = floorY - GetBottomY();
        transform.position += Vector3.up * lift;

        if (rb != null)
        {
            rb.position = transform.position;
            rb.Sleep();
        }

        Physics.SyncTransforms();
        knockedOutPosition = transform.position;
    }

    private void Update()
    {
        if (homePosition != Vector3.zero && transform.position.y < homePosition.y - fallLimit)
        {
            RespawnHome();
            return;
        }

        if (State != JolenState.InCircle || rb == null || rb.isKinematic || circleRadius <= 0f) return;

        Vector3 fromCenter = transform.position - circleCenter;
        fromCenter.y = 0f;

        if (fromCenter.magnitude <= circleRadius + exitMargin)
        {
            outsideTimer = 0f;
            return;
        }

        outsideTimer += Time.deltaTime;

        if (vanishInstantly || rb.velocity.magnitude < settleSpeed || outsideTimer >= maxOutsideTime)
        {
            ConfirmKnockOut();
        }
    }

    private void FixedUpdate()
    {
        if (rb == null || rb.isKinematic) return;

        float speed = rb.velocity.magnitude;

        // Wind pushes moving jolens (Force mode: heavy jolens resist it more)
        if (speed > 0.3f && JolenWind.Instance != null && JolenWind.Instance.IsActive)
        {
            rb.AddForce(JolenWind.Instance.GetWindForce(), ForceMode.Force);
        }

        // Help slow rolling jolens come to rest instead of drifting forever
        if (speed < settleBelowSpeed)
        {
            float factor = 1f - Mathf.Clamp01(settleDamping * Time.fixedDeltaTime);

            Vector3 v = rb.velocity;
            v.x *= factor;
            v.z *= factor;
            rb.velocity = v;

            rb.angularVelocity *= factor;
        }
    }

    private void ConfirmKnockOut()
    {
        if (State == JolenState.KnockedOut) return;

        State = JolenState.KnockedOut;
        knockedOutPosition = transform.position;
        RefreshGlow();

        if (JolenGameManager.Instance != null)
        {
            JolenGameManager.Instance.OnTargetKnockedOut(this, transform.position);
        }

        // It now lives in the player's inventory, so remove it from the field
        StartCoroutine(CollectRoutine());
    }

    private System.Collections.IEnumerator CollectRoutine()
    {
        // Stop it interfering with other jolens while it shrinks away
        if (targetCollider != null) targetCollider.enabled = false;
        if (rb != null)
        {
            if (!rb.isKinematic)
            {
                rb.velocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }
            rb.isKinematic = true;
        }

        Vector3 startScale = transform.localScale;
        float elapsed = 0f;
        const float duration = 0.25f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);

            transform.localScale = Vector3.Lerp(startScale, Vector3.zero, t);
            transform.position += Vector3.up * (Time.deltaTime * 1.5f);
            yield return null;
        }

        Destroy(gameObject);
    }

    private void RefreshGlow()
    {
        if (meshRenderer == null) return;

        Material mat = meshRenderer.material;
        if (!mat.HasProperty("_EmissionColor")) return;

        if (State == JolenState.KnockedOut)
        {
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", unlockedGlowColor * unlockedGlowIntensity);
        }
        else
        {
            mat.SetColor("_EmissionColor", Color.black);
        }
    }

    // Out of bounds: go back to where it started (or where it was knocked out)
    private void RespawnHome()
    {
        Vector3 destination = (State == JolenState.InCircle) ? homePosition : knockedOutPosition;

        if (rb != null && !rb.isKinematic)
        {
            rb.velocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }

        transform.position = destination;
        if (rb != null)
        {
            rb.position = destination;
            rb.Sleep();
        }

        outsideTimer = 0f;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag(boundaryTag))
        {
            RespawnHome();
        }
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (collision.gameObject.CompareTag(boundaryTag))
        {
            RespawnHome();
            return;
        }

        float impactForce = collision.relativeVelocity.magnitude;

        if (impactForce > minHitForceForSound)
        {
            PlayClackSound(impactForce);
            SpawnHitSparks(collision);

            bool hitByPlayer = collision.gameObject.CompareTag(playerTag) || collision.gameObject.GetComponent<Shoot>() != null;
            if (hitByPlayer)
            {
                TriggerCameraShake(impactForce);
            }
        }
    }

    private void OnTriggerStay(Collider other)
    {
        ApplySurfaceFrictionFromTag(other.gameObject.tag);
    }

    private void OnTriggerExit(Collider other)
    {
        if (other.CompareTag("HighFriction") || other.CompareTag("LowFriction"))
        {
            ResetSurfaceFriction();
        }
    }

    private void OnCollisionStay(Collision collision)
    {
        ApplySurfaceFrictionFromTag(collision.gameObject.tag);
    }

    private void OnCollisionExit(Collision collision)
    {
        if (collision.gameObject.CompareTag("HighFriction") || collision.gameObject.CompareTag("LowFriction"))
        {
            ResetSurfaceFriction();
        }
    }

    private void ApplySurfaceFrictionFromTag(string tagName)
    {
        if (rb == null || rb.isKinematic) return;

        if (tagName == "HighFriction")
        {
            rb.drag = highFrictionDrag;
            rb.angularDrag = highFrictionAngularDrag;
        }
        else if (tagName == "LowFriction")
        {
            rb.drag = lowFrictionDrag;
            rb.angularDrag = lowFrictionAngularDrag;
        }
    }

    private void ResetSurfaceFriction()
    {
        if (rb == null) return;
        rb.drag = defaultDrag;
        rb.angularDrag = defaultAngularDrag;
    }

    private void PlayClackSound(float force)
    {
        if (clackSound != null && audioSource != null)
        {
            // Ang lakas ng tunog at pitch ay umaangkop sa lakas ng impact
            audioSource.volume = Mathf.Clamp01(force / 15f);
            audioSource.pitch = Random.Range(0.9f, 1.1f);
            audioSource.PlayOneShot(clackSound);
        }
    }

    private void SpawnHitSparks(Collision collision)
    {
        if (hitSparksPrefab == null || collision.contactCount == 0) return;

        ContactPoint contact = collision.GetContact(0);
        GameObject sparks = Instantiate(hitSparksPrefab, contact.point, Quaternion.LookRotation(contact.normal));
        Destroy(sparks, 1.0f);
    }

    private void TriggerCameraShake(float force)
    {
        if (mainCamera == null) return;

        // Simple impulse camera shake
        StartCoroutine(CameraShakeRoutine(0.15f, Mathf.Clamp(force * 0.02f, 0.05f, 0.25f)));
    }

    private System.Collections.IEnumerator CameraShakeRoutine(float duration, float magnitude)
    {
        Vector3 originalPos = mainCamera.transform.localPosition;
        float elapsed = 0.0f;

        while (elapsed < duration)
        {
            float x = Random.Range(-1f, 1f) * magnitude;
            float y = Random.Range(-1f, 1f) * magnitude;

            mainCamera.transform.localPosition = originalPos + new Vector3(x, y, 0f);

            elapsed += Time.deltaTime;
            yield return null;
        }

        mainCamera.transform.localPosition = originalPos;
    }
}