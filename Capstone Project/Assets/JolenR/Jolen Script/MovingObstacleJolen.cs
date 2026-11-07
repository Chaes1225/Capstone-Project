using UnityEngine;

public class JolenMovingObstacle : MonoBehaviour
{
    [Header("Movement Settings")]
    [SerializeField] private Vector3 moveDirection = Vector3.right; // Direksyon (hal. X: 1, Y: 0, Z: 0)
    [SerializeField] private float moveDistance = 4f;               // Gaano kalayo ang lalakbayin
    [SerializeField] private float moveSpeed = 2f;                  // Bilis ng paggalaw

    private Vector3 startPosition;
    private bool isMoving = false;

    private void Start()
    {
        startPosition = transform.position;
    }

    private void Update()
    {
        if (!isMoving) return;

        // Tuluy-tuloy na Ping-Pong movement
        float pingPongValue = Mathf.PingPong(Time.time * moveSpeed, moveDistance);
        transform.position = startPosition + (moveDirection.normalized * pingPongValue);
    }

    public void SetMoving(bool enable)
    {
        isMoving = enable;
        if (!enable)
        {
            // Babalik sa orihinal na pwesto kapag hindi naka-activate ang paggalaw
            transform.position = startPosition;
        }
    }
}