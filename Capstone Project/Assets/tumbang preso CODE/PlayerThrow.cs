using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections;

public class PlayerThrow : MonoBehaviour
{
    public Rigidbody tsinelasRb;
    public Transform tsinelasTransform;

    [Header("Wind UI Elements")]
    public GameObject windUIPanel;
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
    public Vector3 windForce = new Vector3(0f, 0, 0);
    private bool isThrown = false;
    private Coroutine dynamicWindCoroutine; // Para sa Level 10 timer

    [Header("Game Flow")]
    public GameManager gameManager;
    public int maxTsinelas = 3;
    private int tsinelasLeft;

    private Vector3 tsinelasStartPos;
    private Quaternion tsinelasStartRot;

    void Awake()
    {
        tsinelasStartPos = tsinelasTransform.localPosition;
        tsinelasStartRot = tsinelasTransform.localRotation;
    }

    void Start()
    {
        if (trajectoryLine != null) trajectoryLine.enabled = false;
    }

    void Update()
    {
        if (isThrown) return;

        if (Input.GetKey(KeyCode.A)) transform.Rotate(0, -45f * Time.deltaTime, 0);
        if (Input.GetKey(KeyCode.D)) transform.Rotate(0, 45f * Time.deltaTime, 0);

        if (Input.GetKey(KeyCode.W)) throwAngle += 30f * Time.deltaTime;
        if (Input.GetKey(KeyCode.S)) throwAngle -= 30f * Time.deltaTime;

        // BAGO: Binaba natin ang limit mula 10f papuntang 0f para sa low pass
        throwAngle = Mathf.Clamp(throwAngle, 0f, 80f);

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
        if (tsinelasTextUI != null) tsinelasTextUI.text = "Tsinelas: " + tsinelasLeft + " / " + (gameManager.currentLevelIndex == 9 ? 1 : maxTsinelas);
        // Note: Sa Level 10 (index 9), 1 tsinelas lang!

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
        Vector3 totalAcceleration = Physics.gravity;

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
            if (gameManager != null) gameManager.CheckGameOver();
        }
    }

    void FixedUpdate()
    {
        if (isThrown && tsinelasRb != null && tsinelasRb.velocity.sqrMagnitude > 0.1f)
        {
            tsinelasRb.AddForce(windForce, ForceMode.Force);
        }
    }

    public void ResetPlayerForNewLevel()
    {
        // 1 Tsinelas lang kung Level 10 (index 9)
        tsinelasLeft = (gameManager.currentLevelIndex == 9) ? 1 : maxTsinelas;

        tsinelasRb.isKinematic = true;
        tsinelasRb.velocity = Vector3.zero;
        tsinelasRb.angularVelocity = Vector3.zero;

        tsinelasTransform.SetParent(this.transform);
        tsinelasTransform.localPosition = tsinelasStartPos;
        tsinelasTransform.localRotation = tsinelasStartRot;

        currentPower = 0f;
        isThrown = false;

        // I-stop ang dynamic wind kung umalis na sa Level 10
        if (dynamicWindCoroutine != null) StopCoroutine(dynamicWindCoroutine);

        if (gameManager != null && gameManager.currentLevelIndex <= 2)
        {
            windForce = Vector3.zero;
            UpdateWindUI();
        }
        else if (gameManager != null && gameManager.currentLevelIndex == 9)
        {
            // Level 10 Dynamic Wind
            dynamicWindCoroutine = StartCoroutine(DynamicWindRoutine());
        }
        else
        {
            RandomizeWind();
        }
    }

    void RandomizeWind()
    {
        int level = gameManager.currentLevelIndex;
        float randomLakas = 0f;

        if (level == 5 || level == 8 || level == 9)
        {
            // Heavy Wind (Level 6, 9, 10)
            randomLakas = Random.Range(15f, 25f);
        }
        else
        {
            // Moderate Wind (Level 4, 5, 7)
            randomLakas = Random.Range(5f, 12f);
        }

        // 50/50 chance kung pakanan o pakaliwa ang hangin
        if (Random.value > 0.5f) randomLakas = -randomLakas;

        windForce = new Vector3(randomLakas, 0, 0);
        UpdateWindUI();
    }

    // Timer para sa Final Boss (Level 10)
    IEnumerator DynamicWindRoutine()
    {
        while (true)
        {
            RandomizeWind();
            yield return new WaitForSeconds(3f); // Mag-iiba hangin bawat 3 seconds
        }
    }

    void UpdateWindUI()
    {
        if (gameManager != null && gameManager.currentLevelIndex <= 2)
        {
            if (windUIPanel != null) windUIPanel.SetActive(false);
        }
        else
        {
            if (windUIPanel != null) windUIPanel.SetActive(true);
            if (windTextUI != null) windTextUI.text = Mathf.Abs(windForce.x).ToString("F1") + " m/s";

            if (windArrowUI != null)
            {
                if (windForce.x > 0) windArrowUI.localEulerAngles = new Vector3(0, 0, 180);
                else windArrowUI.localEulerAngles = Vector3.zero;
            }
        }
    }
}