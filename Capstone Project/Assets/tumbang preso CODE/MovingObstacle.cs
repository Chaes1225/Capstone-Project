using UnityEngine;

public class MovingObstacle : MonoBehaviour
{
    public float speed = 3f;      // Bilis ng pag-ikot/paggulong
    public float distance = 4f;   // Gaano kalayo ang aabutin pakaliwa't pakanan
    private Vector3 startPos;

    void Start()
    {
        startPos = transform.position;
    }

    void Update()
    {
        // Awtomatikong gagalaw pakaliwa at pakanan gamit ang Math (Sine wave)
        float offset = Mathf.Sin(Time.time * speed) * distance;
        transform.position = startPos + new Vector3(offset, 0, 0);
    }
}