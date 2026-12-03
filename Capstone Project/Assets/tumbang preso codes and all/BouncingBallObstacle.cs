using UnityEngine;

public class BouncingBallObstacle : MonoBehaviour
{
    [Header("Left-Right Movement")]
    public Vector3 moveAxis = Vector3.right;  // (1,0,0) = kaliwa-kanan. Palitan ng (0,0,1) kung papasok-palabas
    public float moveDistance = 5f;           // Layo mula sa gitna papunta sa bawat gilid
    public float moveSpeed = 2f;              // Bilis ng paggalaw pakaliwa/pakanan

    [Header("Bounce")]
    public float bounceHeight = 2f;           // Taas ng talbog
    public float bounceSpeed = 3f;            // Bilis ng talbog (mas mataas = mas mabilis)

    private Vector3 startPos;
    private Rigidbody rb;

    void Awake()
    {
        startPos = transform.position;
        rb = GetComponent<Rigidbody>();

        if (rb != null)
        {
            rb.isKinematic = true; // Script ang gumagalaw, hindi physics
        }
    }

    void FixedUpdate()
    {
        float t = Time.time;

        // Pabalik-balik sa gilid (nagsisimula sa gitna)
        float side = Mathf.PingPong(t * moveSpeed + moveDistance, moveDistance * 2f) - moveDistance;

        // Talbog pataas-pababa (laging nasa taas ng panimulang posisyon)
        float bounce = Mathf.Abs(Mathf.Sin(t * bounceSpeed)) * bounceHeight;

        Vector3 target = startPos + moveAxis.normalized * side + Vector3.up * bounce;

        if (rb != null) rb.MovePosition(target);
        else transform.position = target;
    }
}