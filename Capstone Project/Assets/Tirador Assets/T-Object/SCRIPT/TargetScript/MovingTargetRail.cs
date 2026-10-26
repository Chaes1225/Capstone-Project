using UnityEngine;

public class MovingTargetRail : MonoBehaviour
{
    [Header("Rail Movement Settings")]
    [SerializeField] private float moveDistance = 4f;
    [SerializeField] private float speed = 2.5f;
    [SerializeField] private bool moveOnX = true;

    private Vector3 initialPosition;

    void Start()
    {
        initialPosition = transform.position;
    }

    void Update()
    {
        float offset = Mathf.PingPong(Time.time * speed, moveDistance) - (moveDistance * 0.5f);
        if (moveOnX)
        {
            transform.position = initialPosition + new Vector3(offset, 0f, 0f);
        }
        else
        {
            transform.position = initialPosition + new Vector3(0f, 0f, offset);
        }
    }
}