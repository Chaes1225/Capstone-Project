using UnityEngine;

public class LataDetector : MonoBehaviour
{
    public GameManager gameManager;
    private bool isTumba = false;

    
    private Vector3 startPos;
    private Quaternion startRot;
    private Rigidbody rb;

    void Awake()
    {
       
        startPos = transform.localPosition;
        startRot = transform.localRotation;
        rb = GetComponent<Rigidbody>();
    }

    void Start()
    {
        
        if (gameManager == null)
        {
            gameManager = FindObjectOfType<GameManager>();
        }
    }

    void Update()
    {
        if (!isTumba)
        {
            float tiltX = Mathf.Abs(transform.eulerAngles.x);
            float tiltZ = Mathf.Abs(transform.eulerAngles.z);

            if ((tiltX > 45f && tiltX < 315f) || (tiltZ > 45f && tiltZ < 315f))
            {
                isTumba = true;

                if (gameManager != null)
                {
                    gameManager.LataTumumba();
                }
            }
        }
    }

   
    public void ResetLata()
    {
        isTumba = false; 

       
        transform.localPosition = startPos;
        transform.localRotation = startRot;

        
        if (rb != null)
        {
            rb.velocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }
    }
}