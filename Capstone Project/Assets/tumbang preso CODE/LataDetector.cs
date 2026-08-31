using UnityEngine;

public class LataDetector : MonoBehaviour
{
    public GameManager gameManager;
    private bool isTumba = false;

    // BAGO: Variables para i-save ang orihinal na pwesto
    private Vector3 startPos;
    private Quaternion startRot;
    private Rigidbody rb;

    void Awake()
    {
        // BAGO: I-save ang pwesto at tayo bago pa mag-start ang laro
        startPos = transform.localPosition;
        startRot = transform.localRotation;
        rb = GetComponent<Rigidbody>();
    }

    void Start()
    {
        // Awtomatikong hahanapin ang GameManager para iwas pagod sa pag-drag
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

    // BAGO: Tatawagin ito ng GameManager kapag nag-Retry para tumayo ulit ang lata
    public void ResetLata()
    {
        isTumba = false; // I-reset ang pagka-tumba

        // Ibalik sa orihinal na pwesto at tayo
        transform.localPosition = startPos;
        transform.localRotation = startRot;

        // Patigilin ang paggulong o pagtalbog ng lata
        if (rb != null)
        {
            rb.velocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }
    }
}