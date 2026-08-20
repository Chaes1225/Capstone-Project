using UnityEngine;
using UnityEngine.UI;
using TMPro; // Para sa TextMeshPro mo

public class PlayerThrow : MonoBehaviour
{
    public Rigidbody tsinelasRb;
    public Transform tsinelasTransform;

    [Header("UI Elements")]
    public Slider powerBar;
    public TextMeshProUGUI angleText; // Naka-setup na para sa TMP

    [Header("Trajectory Line")]
    public LineRenderer trajectoryLine;
    public int linePoints = 30;
    public float timeBetweenPoints = 0.1f;

    [Header("Throw Settings")]
    public float maxPower = 25f;
    public float currentPower = 0f;
    private bool isCharging = false;
    public float throwAngle = 45f;

    [Header("Environment")]
    public Vector3 windForce = new Vector3(2.3f, 0, 0);
    private bool isThrown = false;

    void Update()
    {
        if (isThrown) return;

        // 1. Aiming (A/D)
        if (Input.GetKey(KeyCode.A)) transform.Rotate(0, -45f * Time.deltaTime, 0);
        if (Input.GetKey(KeyCode.D)) transform.Rotate(0, 45f * Time.deltaTime, 0);

        // 2. Adjust Angle (W/S)
        if (Input.GetKey(KeyCode.W)) throwAngle += 30f * Time.deltaTime;
        if (Input.GetKey(KeyCode.S)) throwAngle -= 30f * Time.deltaTime;
        throwAngle = Mathf.Clamp(throwAngle, 10f, 80f);

        // 3. Power Up (Space)
        if (Input.GetKeyDown(KeyCode.Space)) isCharging = true;

        if (Input.GetKey(KeyCode.Space) && isCharging)
        {
            currentPower += 15f * Time.deltaTime;
            currentPower = Mathf.Clamp(currentPower, 0, maxPower);
        }

        // --- UI UPDATE ---
        if (powerBar != null) powerBar.value = currentPower / maxPower;
        if (angleText != null) angleText.text = Mathf.RoundToInt(throwAngle).ToString() + "°";

        // --- TRAJECTORY UPDATE ---
        DrawTrajectory(); // Ibinalik natin yung pag-drawing ng linya!

        // 4. Throw (Release Space)
        if (Input.GetKeyUp(KeyCode.Space) && isCharging)
        {
            ThrowTsinelas();
        }
    }

    void DrawTrajectory()
    {
        trajectoryLine.positionCount = linePoints;
        Vector3 startPosition = tsinelasTransform.position;

        float angleRad = throwAngle * Mathf.Deg2Rad;
        Vector3 throwDirection = transform.forward * Mathf.Cos(angleRad) + transform.up * Mathf.Sin(angleRad);

        Vector3 initialVelocity = (throwDirection.normalized * currentPower) / tsinelasRb.mass;
        Vector3 gravity = Physics.gravity;
        Vector3 windAcceleration = windForce / tsinelasRb.mass;
        Vector3 totalAcceleration = gravity + windAcceleration;

        for (int i = 0; i < linePoints; i++)
        {
            float t = i * timeBetweenPoints;
            Vector3 pointPosition = startPosition + (initialVelocity * t) + (0.5f * totalAcceleration * t * t);
            trajectoryLine.SetPosition(i, pointPosition);
        }
    }

    void ThrowTsinelas()
    {
        isThrown = true;
        isCharging = false;

        trajectoryLine.enabled = false; // Itatago ang linya pag naihagis na

        tsinelasTransform.SetParent(null);
        tsinelasRb.isKinematic = false;

        float angleRad = throwAngle * Mathf.Deg2Rad;
        Vector3 throwDirection = transform.forward * Mathf.Cos(angleRad) + transform.up * Mathf.Sin(angleRad);

        tsinelasRb.AddForce(throwDirection.normalized * currentPower, ForceMode.Impulse);
    }

    void FixedUpdate()
    {
        if (isThrown && tsinelasRb.velocity.sqrMagnitude > 0.1f)
        {
            tsinelasRb.AddForce(windForce, ForceMode.Force);
        }
    }
}