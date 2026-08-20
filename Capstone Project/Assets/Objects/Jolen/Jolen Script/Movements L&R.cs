using UnityEngine;

public class MoveBetweenPoints : MonoBehaviour
{
    [Header("Target Positions")]
    [SerializeField] private Transform pointA;
    [SerializeField] private Transform pointB;

    [Header("Movement Settings")]
    [SerializeField] private float speed = 5f;
    [SerializeField] private bool loop = true;

    private Transform currentTarget;

    private void Start()
    {
        // Start at Point A and set the initial destination to Point B
        if (pointA != null)
        {
            transform.position = pointA.position;
        }

        currentTarget = pointB;
    }

    private void Update()
    {
        if (currentTarget == null) return;

        // Move towards the target position at a constant speed
        transform.position = Vector3.MoveTowards(
            transform.position,
            currentTarget.position,
            speed * Time.deltaTime
        );

        // Check if the object has reached the target position
        if (Vector3.Distance(transform.position, currentTarget.position) < 0.001f)
        {
            if (loop)
            {
                // Switch target between Point A and Point B
                currentTarget = (currentTarget == pointB) ? pointA : pointB;
            }
            else
            {
                // Stop movement after reaching Point B
                currentTarget = null;
            }
        }
    }
}