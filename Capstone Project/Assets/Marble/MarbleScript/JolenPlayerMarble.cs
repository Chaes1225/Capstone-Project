using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Rigidbody), typeof(SphereCollider))]
public class JolenPlayerMarble : MonoBehaviour
{
    [HideInInspector] public bool isTayaTarget = false;
    [HideInInspector] public bool isCaptured = false;

    [HideInInspector] public int playerIndex;
    [HideInInspector] public string playerName;
    [HideInInspector] public float lastPamanoDistance;

    [Header("Mode 1: Bilog / Tatsing State")]
    [HideInInspector] public int capturedTayaCount = 0;
    [HideInInspector] public bool wasKulong = false;

    [Header("Mode 2: Tatlong Butas State")]
    [HideInInspector] public int sequenceStepIndex = 0;
    [HideInInspector] public bool isKiller = false;
    [HideInInspector] public bool isEliminated = false;
    [HideInInspector] public int tayaStakesWon = 0;

    [Header("Rolling & Landing Physics")]
    public float rollingDeceleration = 1.6f;
    public float stopThreshold = 0.05f;
    [Range(0f, 1f)] public float landingBounciness = 0.2f;

    public Rigidbody Rb { get; private set; }
    public readonly HashSet<JolenPlayerMarble> hitMarblesThisShot = new HashSet<JolenPlayerMarble>();

    private SphereCollider sphereCol;
    private bool contactThisStep;
    private GameObject killerAuraRing;

    private void Awake()
    {
        Rb = GetComponent<Rigidbody>();
        sphereCol = GetComponent<SphereCollider>();

        Rb.mass = isTayaTarget ? 0.12f : 0.22f;
        Rb.drag = 0.25f;
        Rb.angularDrag = 0.8f;
        Rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        Rb.interpolation = RigidbodyInterpolation.Interpolate;

        if (sphereCol.sharedMaterial == null)
        {
            PhysicMaterial marbleMat = new PhysicMaterial("JolenDirtImpact")
            {
                bounciness = landingBounciness,
                dynamicFriction = 0.45f,
                staticFriction = 0.45f,
                bounceCombine = PhysicMaterialCombine.Average,
                frictionCombine = PhysicMaterialCombine.Average
            };
            sphereCol.sharedMaterial = marbleMat;
        }
    }

    public void ConfigureAsTaya(bool asTaya)
    {
        isTayaTarget = asTaya;
        if (Rb != null)
        {
            Rb.mass = asTaya ? 0.12f : 0.22f;
        }
    }

    public void ClearShotContacts()
    {
        hitMarblesThisShot.Clear();
    }

    public void SetKillerState(bool active)
    {
        isKiller = active;

        if (active && killerAuraRing == null)
        {
            killerAuraRing = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            killerAuraRing.name = "KillerAuraRing";
            killerAuraRing.transform.SetParent(transform, false);
            killerAuraRing.transform.localPosition = new Vector3(0f, -0.35f, 0f);
            killerAuraRing.transform.localScale = new Vector3(1.85f, 0.04f, 1.85f);
            Destroy(killerAuraRing.GetComponent<Collider>());

            Renderer rend = killerAuraRing.GetComponent<Renderer>();
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            Material mat = new Material(shader);
            mat.color = new Color(1f, 0.15f, 0.15f, 0.95f);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", mat.color);
            rend.material = mat;
        }

        if (killerAuraRing != null)
        {
            killerAuraRing.SetActive(active);
        }
    }

    private void Update()
    {
        if (killerAuraRing != null && killerAuraRing.activeSelf)
        {
            killerAuraRing.transform.rotation = Quaternion.identity;
            killerAuraRing.transform.position = transform.position + Vector3.down * (transform.lossyScale.y * 0.42f);
        }
    }

    private void FixedUpdate()
    {
        if (isEliminated || isCaptured || Rb.isKinematic || Rb.IsSleeping()) return;

        bool grounded = contactThisStep || CheckGroundRay();

        if (grounded && Rb.velocity.sqrMagnitude > 0.0001f)
        {
            Vector3 horizontalVel = new Vector3(Rb.velocity.x, 0f, Rb.velocity.z);
            if (horizontalVel.magnitude < stopThreshold && Mathf.Abs(Rb.velocity.y) < 0.05f)
            {
                Rb.velocity = Vector3.zero;
                Rb.angularVelocity = Vector3.zero;
                Rb.Sleep();
            }
            else
            {
                Vector3 frictionForce = -horizontalVel.normalized * rollingDeceleration;
                Rb.AddForce(frictionForce, ForceMode.Acceleration);
            }
        }

        contactThisStep = false;
    }

    private bool CheckGroundRay()
    {
        float radius = sphereCol != null ? sphereCol.radius * transform.lossyScale.y : 0.07f;
        return Physics.SphereCast(transform.position, radius * 0.85f, Vector3.down, out _, radius * 0.35f);
    }

    private void OnCollisionEnter(Collision collision)
    {
        contactThisStep = true;

        JolenPlayerMarble otherMarble = collision.gameObject.GetComponentInParent<JolenPlayerMarble>();
        if (otherMarble != null && otherMarble != this && !otherMarble.isTayaTarget && !isTayaTarget)
        {
            hitMarblesThisShot.Add(otherMarble);
            otherMarble.hitMarblesThisShot.Add(this);
        }
    }

    private void OnCollisionStay(Collision collision)
    {
        contactThisStep = true;
    }

    public bool IsStopped()
    {
        if (isEliminated || isCaptured || Rb.isKinematic || Rb.IsSleeping()) return true;
        bool grounded = contactThisStep || CheckGroundRay();
        return grounded && Rb.velocity.magnitude <= stopThreshold;
    }

    public void ForceStop()
    {
        Rb.isKinematic = false;
        Rb.velocity = Vector3.zero;
        Rb.angularVelocity = Vector3.zero;
        Rb.Sleep();
    }

    public void TeleportTo(Vector3 worldPos)
    {
        Rb.isKinematic = false;
        Rb.WakeUp();
        Rb.velocity = Vector3.zero;
        Rb.angularVelocity = Vector3.zero;
        contactThisStep = false;
        transform.position = worldPos;
    }
}