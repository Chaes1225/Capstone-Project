using UnityEngine;

public class WindZoneTirador : MonoBehaviour
{
    [Header("Wind Settings")]
    public Vector3 windDirection = new Vector3(5f, 0f, 0f);
    public float gustInterval = 6f;
    public float gustDuration = 2.5f;

    [Header("Visual Indicator (Optional)")]
    public ParticleSystem windParticles;

    private bool isGusting = false;
    private float timer = 0f;

    void Update()
    {
        timer += Time.deltaTime;

        if (!isGusting && timer >= gustInterval)
        {
            StartGust();
        }
        else if (isGusting && timer >= gustDuration)
        {
            EndGust();
        }
    }

    private void StartGust()
    {
        isGusting = true;
        timer = 0f;
        if (windParticles != null) windParticles.Play();
    }

    private void EndGust()
    {
        isGusting = false;
        timer = 0f;
        if (windParticles != null) windParticles.Stop();
    }

    private void OnTriggerStay(Collider other)
    {
        if (isGusting && other.CompareTag("Bullet"))
        {
            Rigidbody rb = other.GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.AddForce(windDirection, ForceMode.Acceleration);
            }
        }
    }
}