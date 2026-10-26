using UnityEngine;

public class MovingTargetPendulum : MonoBehaviour
{
    [Header("Pendulum Settings")]
    [SerializeField] private float swingAngle = 45f;
    [SerializeField] private float swingSpeed = 2f;
    [SerializeField] private Vector3 swingAxis = Vector3.forward;

    private Quaternion initialRotation;

    void Start()
    {
        initialRotation = transform.rotation;
    }

    void Update()
    {
        float angle = Mathf.Sin(Time.time * swingSpeed) * swingAngle;
        transform.rotation = initialRotation * Quaternion.AngleAxis(angle, swingAxis);
    }
}