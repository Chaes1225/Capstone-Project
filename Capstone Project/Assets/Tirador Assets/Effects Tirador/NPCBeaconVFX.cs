using UnityEngine;

public class NPCBeaconVFX : MonoBehaviour
{
    [Header("Hovering Marker Settings")]
    [SerializeField] private Transform markerTransform;
    [SerializeField] private float bobSpeed = 2.5f;
    [SerializeField] private float bobHeight = 0.2f;
    [SerializeField] private float rotationSpeed = 60f;

    [Header("Ground Pulse Settings")]
    [SerializeField] private Transform groundRingTransform;
    [SerializeField] private SpriteRenderer groundRingRenderer;
    [SerializeField] private float minScale = 0.8f;
    [SerializeField] private float maxScale = 3.5f;
    [SerializeField] private float pulseSpeed = 1.2f;

    [Header("Fade & Distance Settings")]
    [Tooltip("Target player to measure distance from")]
    public Transform playerTarget;
    [SerializeField] private float closeFadeDistance = 1.5f;

    private Vector3 initialMarkerLocalPos;
    private Vector3 originalMarkerScale; // Stores your custom Inspector scale
    private float pulseProgress = 0f;

    private void Start()
    {
        if (markerTransform != null)
        {
            initialMarkerLocalPos = markerTransform.localPosition;
            originalMarkerScale = markerTransform.localScale; // Remembers the size you designed
        }

        if (playerTarget == null && Camera.main != null)
        {
            playerTarget = Camera.main.transform;
        }
    }

    private void Update()
    {
        AnimateMarker();
        AnimateGroundPulse();
        HandleDistanceFade();
    }

    private void AnimateMarker()
    {
        if (markerTransform == null) return;

        // Bob up and down relative to its initial height
        float newY = initialMarkerLocalPos.y + Mathf.Sin(Time.time * bobSpeed) * bobHeight;
        markerTransform.localPosition = new Vector3(initialMarkerLocalPos.x, newY, initialMarkerLocalPos.z);

        // Rotate around Y axis
        markerTransform.Rotate(Vector3.up, rotationSpeed * Time.deltaTime, Space.World);
    }

    private void AnimateGroundPulse()
    {
        if (groundRingTransform == null) return;

        pulseProgress += Time.deltaTime * pulseSpeed;
        if (pulseProgress > 1f) pulseProgress = 0f;

        float currentScale = Mathf.Lerp(minScale, maxScale, Mathf.SmoothStep(0f, 1f, pulseProgress));
        groundRingTransform.localScale = new Vector3(currentScale, currentScale, currentScale);

        if (groundRingRenderer != null)
        {
            Color c = groundRingRenderer.color;
            c.a = Mathf.Lerp(0.85f, 0.0f, pulseProgress);
            groundRingRenderer.color = c;
        }
    }

    private void HandleDistanceFade()
    {
        if (playerTarget == null || markerTransform == null) return;

        float distance = Vector3.Distance(transform.position, playerTarget.position);

        // Shrink when the player is right in front of the NPC to clear view
        if (distance < closeFadeDistance)
        {
            markerTransform.localScale = Vector3.Lerp(markerTransform.localScale, Vector3.zero, Time.deltaTime * 6f);
        }
        else
        {
            // Restore to YOUR configured scale instead of (1, 1, 1)
            markerTransform.localScale = Vector3.Lerp(markerTransform.localScale, originalMarkerScale, Time.deltaTime * 6f);
        }
    }
}