using UnityEngine;

public class TsinelasWindTest : MonoBehaviour
{
    [Header("Test Settings")]
    public float lakasNgHangin = 5f; 
    public bool isFlying = false;

    private Rigidbody rb;

    void Start()
    {
        rb = GetComponent<Rigidbody>();
    }

    void FixedUpdate()
    {
       
        if (isFlying && rb != null)
        {
            
            rb.AddForce(new Vector3(lakasNgHangin, 0, 0), ForceMode.Force);
        }
    }
}