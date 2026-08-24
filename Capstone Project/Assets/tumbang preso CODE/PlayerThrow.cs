using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections;

public class PlayerThrow : MonoBehaviour
{
    public Rigidbody tsinelasRb;
    public Transform tsinelasTransform;

    public TextMeshProUGUI windTextUI;
    public RectTransform windArrowUI;

    [Header("UI Elements")]
    public Slider powerBar;
    public TextMeshProUGUI angleText;
    public TextMeshProUGUI tsinelasTextUI;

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
    public Vector3 windForce = new Vector3(0f, 0, 0); // Random na ito ngayon
    private bool isThrown = false;

    [Header("Game Flow")]
    public GameManager gameManager;
    public int maxTsinelas = 3;
    private int tsinelasLeft;

    private Vector3 tsinelasStartPos;
    private Quaternion tsinelasStartRot;

    void Start()
    {
        tsinelasLeft = maxTsinelas;
        tsinelasStartPos = tsinelasTransform.localPosition;
        tsinelasStartRot = tsinelasTransform.localRotation;

        if (trajectoryLine != null) trajectoryLine.enabled = false;

        // Ito na ang tatawagin para may random na hangin agad pag-load ng laro
        RandomizeWind();
    }

    void Update()
    {
        if (isThrown) return;

        // Aiming Kaliwa Kanan
        if (Input.GetKey(KeyCode.A)) transform.Rotate(0, -45f * Time.deltaTime, 0);
        if (Input.GetKey(KeyCode.D)) transform.Rotate(0, 45f * Time.deltaTime, 0);

        // Adjust Angle
        if (Input.GetKey(KeyCode.W)) throwAngle += 30f * Time.deltaTime;
        if (Input.GetKey(KeyCode.S)) throwAngle -= 30f * Time.deltaTime;
        throwAngle = Mathf.Clamp(throwAngle, 10f, 80f);

        // Start Charge
        if (Input.GetKeyDown(KeyCode.Space))
        {
            isCharging = true;
            currentPower = 5f;
            if (trajectoryLine != null) trajectoryLine.enabled = true;
        }

        // Holding Charge
        if (Input.GetKey(KeyCode.Space) && isCharging)
        {
            currentPower += 15f * Time.deltaTime;
            currentPower = Mathf.Clamp(currentPower, 5f, maxPower);

            DrawTrajectory();
        }

        // Update UI
        if (powerBar != null) powerBar.value = currentPower / maxPower;
        if (angleText != null) angleText.text = Mathf.RoundToInt(throwAngle).ToString() + "°";
        if (tsinelasTextUI != null) tsinelasTextUI.text = "Tsinelas: " + tsinelasLeft + " / " + maxTsinelas;

        // Release Throw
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

        // TINANGGAL ANG WIND DITO PARA MANATILING TUWID ANG LINYA
        Vector3 totalAcceleration = gravity;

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

        trajectoryLine.enabled = false;
        tsinelasLeft--;

        tsinelasTransform.SetParent(null);
        tsinelasRb.isKinematic = false;

        float angleRad = throwAngle * Mathf.Deg2Rad;
        Vector3 throwDirection = transform.forward * Mathf.Cos(angleRad) + transform.up * Mathf.Sin(angleRad);

        tsinelasRb.AddForce(throwDirection.normalized * currentPower, ForceMode.Impulse);

        StartCoroutine(ResetTsinelasTimer());
    }

    IEnumerator ResetTsinelasTimer()
    {
        yield return new WaitForSeconds(3f);

        if (tsinelasLeft > 0)
        {
            tsinelasRb.isKinematic = true;
            tsinelasRb.velocity = Vector3.zero;
            tsinelasRb.angularVelocity = Vector3.zero;

            tsinelasTransform.SetParent(this.transform);
            tsinelasTransform.localPosition = tsinelasStartPos;
            tsinelasTransform.localRotation = tsinelasStartRot;

            currentPower = 0f;
            isThrown = false;

            // Mag-iiba ang hangin bawat bagong hagis
            RandomizeWind();
        }
        else
        {
            if (gameManager != null)
            {
                gameManager.CheckGameOver();
            }
        }
    }

    void FixedUpdate()
    {
        // ITO ANG MAGTUTULAK SA TSINELAS HABANG NASA ERE
        if (isThrown && tsinelasRb != null && tsinelasRb.velocity.sqrMagnitude > 0.1f)
        {
            tsinelasRb.AddForce(windForce, ForceMode.Force);
        }
    }

    // --- MGA WIND FUNCTIONS ---

    void RandomizeWind()
    {
        // Random lakas mula -10 (sagad kaliwa) hanggang 10 (sagad kanan)
        float randomLakas = Random.Range(-10f, 10f);
        windForce = new Vector3(randomLakas, 0, 0);

        UpdateWindUI();
    }

    void UpdateWindUI()
    {
        if (windTextUI != null)
        {
            windTextUI.text = Mathf.Abs(windForce.x).ToString("F1") + " m/s";
        }

        if (windArrowUI != null)
        {
            // Dahil nakaturo pakaliwa ang original Arrow.png mo:
            if (windForce.x > 0)
            {
                // Kung positive (pakanan ang hangin), iikot natin ng 180 degrees para humarap sa kanan
                windArrowUI.localEulerAngles = new Vector3(0, 0, 180);
            }
            else
            {
                // Kung negative (pakaliwa ang hangin), 0 degrees lang kasi pakaliwa naman talaga siya
                windArrowUI.localEulerAngles = Vector3.zero;
            }
        }
    }
}