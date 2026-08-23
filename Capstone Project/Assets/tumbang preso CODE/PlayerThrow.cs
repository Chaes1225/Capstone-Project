using UnityEngine;
using UnityEngine.UI;
using TMPro; // tmp
using System.Collections;

public class PlayerThrow : MonoBehaviour
{
    public Rigidbody tsinelasRb;
    public Transform tsinelasTransform;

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
    public Vector3 windForce = new Vector3(2.3f, 0, 0);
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
    }

    void Update()
    {
        if (isThrown) return;

      
        if (Input.GetKey(KeyCode.A)) transform.Rotate(0, -45f * Time.deltaTime, 0);
        if (Input.GetKey(KeyCode.D)) transform.Rotate(0, 45f * Time.deltaTime, 0);

        
        if (Input.GetKey(KeyCode.W)) throwAngle += 30f * Time.deltaTime;
        if (Input.GetKey(KeyCode.S)) throwAngle -= 30f * Time.deltaTime;
        throwAngle = Mathf.Clamp(throwAngle, 10f, 80f);

        
        if (Input.GetKeyDown(KeyCode.Space))
        {
            isCharging = true;
            currentPower = 5f; 
            if (trajectoryLine != null) trajectoryLine.enabled = true; 
        }

        if (Input.GetKey(KeyCode.Space) && isCharging)
        {
            currentPower += 15f * Time.deltaTime;
            currentPower = Mathf.Clamp(currentPower, 5f, maxPower); 
            
            DrawTrajectory();
        }

       
        if (powerBar != null) powerBar.value = currentPower / maxPower;
        if (angleText != null) angleText.text = Mathf.RoundToInt(throwAngle).ToString() + "°";
        if (tsinelasTextUI != null) tsinelasTextUI.text = "Tsinelas: " + tsinelasLeft + " / " + maxTsinelas;

        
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
        if (isThrown && tsinelasRb.velocity.sqrMagnitude > 0.1f)
        {
            tsinelasRb.AddForce(windForce, ForceMode.Force);
        }
    }
}