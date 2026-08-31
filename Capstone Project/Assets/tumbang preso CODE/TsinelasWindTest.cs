using UnityEngine;

public class TsinelasWindTest : MonoBehaviour
{
    [Header("Test Settings")]
    public float lakasNgHangin = 5f; // Positive number = Pakanan ang tulak
    public bool isFlying = false;

    private Rigidbody rb;

    void Start()
    {
        rb = GetComponent<Rigidbody>();
    }

    void FixedUpdate()
    {
        // Kapag nasa ere na ang tsinelas, doon lang siya tutulakin ng hangin
        if (isFlying && rb != null)
        {
            // Vector3(X, Y, Z) - sa X-axis (sideways) lang tayo magdadagdag ng force
            rb.AddForce(new Vector3(lakasNgHangin, 0, 0), ForceMode.Force);
        }
    }
}