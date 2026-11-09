using System.Collections.Generic;
using UnityEngine;

public class TargetJolen : MonoBehaviour
{
    [Header("Sequence & Color Settings")]
    public int targetIndex = 1;
    [SerializeField] private MeshRenderer meshRenderer;

    [Header("Realistic Collision & FX")]
    [SerializeField] private GameObject hitSparksPrefab;     // Sparks Effect
    [SerializeField] private AudioClip clackSound;           // Tunog ng pagtatama ng jolen
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private float minHitForceForSound = 1.0f;

    [Header("Score & Hit Settings")]
    [SerializeField] private int pointsOnHit = 100;
    [SerializeField] private string playerTag = "Player";

    private Transform playerBall;
    private Camera mainCamera;
    private Rigidbody rb;
    private Collider targetCollider;
    private bool isDestroyed = false;

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        targetCollider = GetComponent<Collider>();

        if (rb != null)
        {
            // Naka-kinematic muna para manatili sa pwesto hanggang sa matamaan
            rb.isKinematic = true;
        }

        if (audioSource == null)
        {
            audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
            audioSource.spatialBlend = 1.0f; // 3D sound effect
        }
    }

    public void SetupTarget(Transform playerTransform, Camera cam, int orderNumber, Color targetColor)
    {
        playerBall = playerTransform;
        mainCamera = cam;
        targetIndex = orderNumber;

        if (meshRenderer == null) meshRenderer = GetComponent<MeshRenderer>();
        if (meshRenderer != null)
        {
            meshRenderer.material.color = targetColor;
        }

        if (JolenGameManager.Instance != null)
        {
            JolenGameManager.Instance.RegisterTarget();
        }
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (isDestroyed) return;

        // 1. Kalkulahin ang lakas ng tama para sa tunog at nakakalat na particles
        float impactForce = collision.relativeVelocity.magnitude;

        if (impactForce > minHitForceForSound)
        {
            PlayClackSound(impactForce);
            SpawnHitSparks(collision);
            TriggerCameraShake(impactForce);
        }

        // 2. Suriin kung ang tumama ay ang Player Jolen
        if (collision.gameObject.CompareTag(playerTag) || collision.gameObject.GetComponent<Shoot>() != null)
        {
            Shoot shooter = collision.gameObject.GetComponent<Shoot>();
            CheckHitSequence(shooter, collision);
        }
    }

    private void CheckHitSequence(Shoot shooter, Collision collision)
    {
        int requiredIndex = (JolenGameManager.Instance != null) ? JolenGameManager.Instance.GetCurrentRequiredIndex() : 1;

        if (targetIndex == requiredIndex)
        {
            // TAMANG TARGET: I-apply ang totoong physics reaction
            if (shooter != null)
            {
                shooter.OnTargetHitSuccess();
            }

            ApplyRealisticPhysicsImpact(collision);

            isDestroyed = true;

            if (JolenGameManager.Instance != null)
            {
                JolenGameManager.Instance.TargetDestroyed(pointsOnHit);
            }

            // Burahin matapos tumalsik nang kaunti para makita ang salpukan
            Destroy(gameObject, 0.4f);
        }
        else
        {
            // MALI ANG NALATAYAN: Parusa at realistic bounce-off
            if (shooter != null)
            {
                shooter.IncreaseWeightPenalty();
            }

            if (JolenGameManager.Instance != null)
            {
                JolenGameManager.Instance.AddScore(-50);
            }

            ApplyRealisticPhysicsImpact(collision);
        }
    }

    private void ApplyRealisticPhysicsImpact(Collision collision)
    {
        if (rb != null)
        {
            // I-off ang Kinematic para gumana ang Rigidbody physics
            rb.isKinematic = false;
            rb.constraints = RigidbodyConstraints.None;

            Rigidbody incomingRb = collision.rigidbody;
            if (incomingRb != null)
            {
                // Transfer ng momentum mula sa tumamang jolen
                Vector3 impactVelocity = incomingRb.velocity;
                rb.AddForce(impactVelocity * 1.2f, ForceMode.Impulse);

                // Magdagdag ng kasamang pag-ikot (torque) para totoong talsik ng jolen
                Vector3 randomTorque = Random.insideUnitSphere * impactVelocity.magnitude * 5f;
                rb.AddTorque(randomTorque, ForceMode.Impulse);
            }
        }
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
        if (hitSparksPrefab == null) return;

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