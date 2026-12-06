using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;
using System.Collections;

public class PlayerThrow : MonoBehaviour
{
    public Rigidbody tsinelasRb;
    public Transform tsinelasTransform;

    [Header("Tutorial Locks")]
    public bool allowA = true;
    public bool allowD = true;
    public bool allowW = true;
    public bool allowS = true;
    public bool allowCharge = true;
    public bool allowThrow = true;

    [Header("Aim Rotation Limit")]
    [Tooltip("Bilis ng paglingon pakaliwa at pakanan gamit ang A at D.")]
    public float turnSpeed = 45f;
    [Tooltip("Hanggang ilang degrees lang pwede lumingon sa magkabilang gilid (hal. 45 hanggang 60).")]
    public float maxTurnAngle = 55f;
    [Tooltip("Kung naka-check, babalik sa gitna ang tingin tuwing bagong level.")]
    public bool resetAimOnNewLevel = true;
    [Tooltip("Kung naka-check, ibabalik din ang child camera position/rotation sa gitna kapag nag-reset ng aim.")]
    public bool resetChildCameraOnAimReset = true;

    private Quaternion startRotation;
    private float currentYaw = 0f;
    private Camera playerCamera;
    private Vector3 camStartLocalPos;
    private Quaternion camStartLocalRot;
    private bool wasTutorialPractice = false;
    private bool wasAllowThrow = true;

    [Header("Wind UI Elements")]
    public GameObject windUIPanel;
    public TextMeshProUGUI windTextUI;
    public RectTransform windArrowUI;

    [Header("UI Elements")]
    public Slider powerBar;
    public TextMeshProUGUI angleText;
    public TextMeshProUGUI tsinelasTextUI;

    [Header("Trajectory Line")]
    public LineRenderer trajectoryLine; // Pwedeng iwan na lang blangko, kukunin sa BouncingTrajectory
    public BouncingTrajectory bouncingTrajectory; // BAGO: i-drag dito ang object na may BouncingTrajectory

    [Header("Throw Settings")]
    public float minPower = 5f;
    public float maxPower = 25f;
    public float currentPower = 0f;
    [Tooltip("Lakas ng dagdag/bawas sa power bar kada ikot ng mouse scroll wheel.")]
    public float scrollPowerStep = 1.5f;
    [Tooltip("Kung naka-check, pwede pa ring i-hold ang Spacebar para mag-charge kapag hindi ginamit ang scroll wheel.")]
    public bool allowSpaceHoldCharge = true;
    private bool isCharging = false;
    private bool hasScrollPower = false;
    public float throwAngle = 45f;

    [Header("Environment")]
    public Vector3 windForce = new Vector3(0f, 0, 0);

    [System.Serializable]
    public class WindRange
    {
        public float min = 1f; // Pinakamahina (m/s)
        public float max = 2f; // Pinakamalakas (m/s)
    }

    [Header("Hangin kada Level: RANDOM sa bawat simula ng level, pero isang direksyon lang habang nilalaro")]
    [Tooltip("Element 0 = Level 1, Element 1 = Level 2, ... Pipili ng random na lakas sa pagitan ng Min at Max.")]
    public WindRange[] levelWind =
    {
        new WindRange { min = 1f, max = 2f },   // Level 1
        new WindRange { min = 2f, max = 4f },   // Level 2
        new WindRange { min = 4f, max = 6f },   // Level 3
        new WindRange { min = 6f, max = 8f },   // Level 4
        new WindRange { min = 8f, max = 10f },  // Level 5
        new WindRange { min = 9f, max = 12f },  // Level 6
    };

    [Tooltip("Kung naka-check, random din kung papuntang kanan o kaliwa ang hangin sa bawat simula ng level.")]
    public bool randomDirection = true;
    private bool isThrown = false;

    [Header("Game Flow")]
    public GameManager gameManager;
    public int maxTsinelas = 3;
    private int tsinelasLeft;

    private Vector3 tsinelasStartPos;
    private Quaternion tsinelasStartRot;

    [Header("Tsinelas Power-Up Stats (kusang binabago ng Quest system)")]
    public float speedMultiplier = 1f; // Bilis ng hagis
    public float windMultiplier = 1f;  // Lakas ng tama ng hangin (0 = hindi tinatablan)
    private Renderer tsinelasRenderer;
    private Material originalMaterial;

    [Header("Hawak na Tsinelas (mga model na child ng Tsinelas)")]
    [Tooltip("0 = Normal, 1 = Spartan, 2 = Dora Light, 3 = Sandugo, 4 = Bakal. Isang model lang ang makikita.")]
    public GameObject[] tsinelasModels;

    // Para sa Quest system at Inventory
    public bool IsBusy => isThrown || isCharging;

    // Para sa 2P mode (kinokontrol ng TwoPlayerManager)
    [HideInInspector] public bool twoPlayerMode = false;       // TRUE = 2P mode
    [HideInInspector] public bool inputLocked = false;         // TRUE = bawal munang gumalaw o bumato
    [HideInInspector] public bool isTutorialPractice = false;  // TRUE = unli-practice habang nasa Solo Tutorial

    public int TsinelasUsed
    {
        get
        {
            int total = maxTsinelas;
            return total - tsinelasLeft;
        }
    }

    void Awake()
    {
        startRotation = transform.localRotation;
        currentYaw = 0f;
        tsinelasLeft = maxTsinelas;

        playerCamera = GetComponentInChildren<Camera>(true);
        if (playerCamera != null && playerCamera.transform != transform)
        {
            camStartLocalPos = playerCamera.transform.localPosition;
            camStartLocalRot = playerCamera.transform.localRotation;
        }

        if (tsinelasTransform != null)
        {
            tsinelasStartPos = tsinelasTransform.localPosition;
            tsinelasStartRot = tsinelasTransform.localRotation;

            tsinelasRenderer = tsinelasTransform.GetComponentInChildren<Renderer>();
            if (tsinelasRenderer != null) originalMaterial = tsinelasRenderer.sharedMaterial;
        }

        if (bouncingTrajectory == null)
            bouncingTrajectory = FindObjectOfType<BouncingTrajectory>(true);

        // Siguraduhing iisang LineRenderer ang gamit
        if (trajectoryLine == null && bouncingTrajectory != null)
            trajectoryLine = bouncingTrajectory.lineRenderer;
    }

    void Start()
    {
        wasTutorialPractice = isTutorialPractice;
        wasAllowThrow = allowThrow;

        SetTrajectoryVisible(false);
        ApplyTsinelasStats();
    }

    void SetTrajectoryVisible(bool visible)
    {
        if (trajectoryLine == null && bouncingTrajectory != null)
            trajectoryLine = bouncingTrajectory.lineRenderer;

        if (trajectoryLine != null)
        {
            trajectoryLine.enabled = visible;
            if (!visible) trajectoryLine.positionCount = 0;
        }

        if (bouncingTrajectory != null && bouncingTrajectory.lineRenderer != null)
        {
            bouncingTrajectory.lineRenderer.enabled = visible;
            if (!visible) bouncingTrajectory.lineRenderer.positionCount = 0;
        }
    }

    bool IsPointerOverUI()
    {
        return EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
    }

    void Update()
    {
        // Kusang ibalik sa harap (gitna) ang camera at aim kapag tapos na ang tutorial
        if ((wasTutorialPractice && !isTutorialPractice) || (!wasAllowThrow && allowThrow))
        {
            ResetAimRotation();
        }
        wasTutorialPractice = isTutorialPractice;
        wasAllowThrow = allowThrow;

        if (isThrown || inputLocked || PauseManager.isPaused || QuestUI.IsOpen || LevelSelectUI.IsOpen || ModeSelectUI.IsOpen)
            return;

        float turnInput = 0f;
        if (allowA && Input.GetKey(KeyCode.A)) turnInput -= 1f;
        if (allowD && Input.GetKey(KeyCode.D)) turnInput += 1f;

        if (turnInput != 0f)
        {
            currentYaw += turnInput * turnSpeed * Time.deltaTime;
            currentYaw = Mathf.Clamp(currentYaw, -maxTurnAngle, maxTurnAngle);
            transform.localRotation = startRotation * Quaternion.Euler(0f, currentYaw, 0f);
        }

        if (allowW && Input.GetKey(KeyCode.W)) throwAngle += 30f * Time.deltaTime;
        if (allowS && Input.GetKey(KeyCode.S)) throwAngle -= 30f * Time.deltaTime;

        throwAngle = Mathf.Clamp(throwAngle, 0f, 80f);

        // 1. MOUSE SCROLL WHEEL CONTROL PARA SA POWER BAR
        float scroll = Input.mouseScrollDelta.y;
        if (allowCharge && !isCharging && Mathf.Abs(scroll) > 0.01f && !IsPointerOverUI())
        {
            if (!hasScrollPower)
            {
                hasScrollPower = true;
                currentPower = Mathf.Clamp(currentPower < minPower ? minPower : currentPower, minPower, maxPower);
            }

            currentPower += scroll * scrollPowerStep;
            currentPower = Mathf.Clamp(currentPower, minPower, maxPower);
            SetTrajectoryVisible(true);
        }

        // Tuloy-tuloy na i-update ang trajectory habang naka-set ang power sa scroll wheel
        if (hasScrollPower && !isCharging)
        {
            SetTrajectoryVisible(true);
            DrawTrajectory();

            // Right-click para i-reset/itago ang preview kung gusto
            if (Input.GetMouseButtonDown(1))
            {
                hasScrollPower = false;
                currentPower = 0f;
                SetTrajectoryVisible(false);
            }
        }

        // 2. SPACEBAR: Ibato agad kung naka-set sa scroll wheel, o i-hold para mag-charge kung hindi pa
        if (Input.GetKeyDown(KeyCode.Space))
        {
            if (hasScrollPower)
            {
                if (allowThrow)
                {
                    ThrowTsinelas();
                }
            }
            else if (allowCharge && allowSpaceHoldCharge)
            {
                isCharging = true;
                currentPower = minPower;
                SetTrajectoryVisible(true);
            }
        }

        if (allowCharge && allowSpaceHoldCharge && Input.GetKey(KeyCode.Space) && isCharging)
        {
            currentPower += 15f * Time.deltaTime;
            currentPower = Mathf.Clamp(currentPower, minPower, maxPower);
            DrawTrajectory();
        }

        if (powerBar != null) powerBar.value = currentPower / maxPower;
        if (angleText != null) angleText.text = Mathf.RoundToInt(throwAngle).ToString() + "°";

        if (tsinelasTextUI != null && gameManager != null && !twoPlayerMode)
            tsinelasTextUI.text = "Tsinelas: " + tsinelasLeft + " / " + maxTsinelas;

        if (Input.GetKeyUp(KeyCode.Space) && isCharging)
        {
            if (allowThrow)
            {
                ThrowTsinelas();
            }
            else
            {
                // I-cancel lang ang charge para hindi matapon sa tutorial
                isCharging = false;
                hasScrollPower = false;
                SetTrajectoryVisible(false);
                currentPower = 0f;
                if (powerBar != null) powerBar.value = 0f;
            }
        }
    }

    void DrawTrajectory()
    {
        if (bouncingTrajectory == null)
            bouncingTrajectory = FindObjectOfType<BouncingTrajectory>(true);

        if (bouncingTrajectory == null || tsinelasTransform == null || tsinelasRb == null)
            return;

        Vector3 startPosition = tsinelasTransform.position;
        float angleRad = throwAngle * Mathf.Deg2Rad;
        Vector3 throwDirection = transform.forward * Mathf.Cos(angleRad) + transform.up * Mathf.Sin(angleRad);
        float mass = Mathf.Max(0.001f, tsinelasRb.mass);
        Vector3 initialVelocity = (throwDirection.normalized * currentPower * speedMultiplier) / mass;

        // Walang wind sa preview, para straight ang trajectory line
        bouncingTrajectory.DrawBouncingTrajectory(startPosition, initialVelocity, Vector3.zero);
    }

    void ThrowTsinelas()
    {
        if (tsinelasTransform == null || tsinelasRb == null) return;

        isThrown = true;
        isCharging = false;
        hasScrollPower = false;
        SetTrajectoryVisible(false);
        if (!isTutorialPractice) tsinelasLeft--;

        tsinelasTransform.SetParent(null);
        tsinelasRb.isKinematic = false;

        float angleRad = throwAngle * Mathf.Deg2Rad;
        Vector3 throwDirection = transform.forward * Mathf.Cos(angleRad) + transform.up * Mathf.Sin(angleRad);
        tsinelasRb.AddForce(throwDirection.normalized * currentPower * speedMultiplier, ForceMode.Impulse);

        if (GameAudioManager.Instance != null)
            GameAudioManager.Instance.PlayThrow();

        if (QuestManager.Instance != null) QuestManager.Instance.NotifyThrow();

        StartCoroutine(ResetTsinelasTimer());
    }

    IEnumerator ResetTsinelasTimer()
    {
        yield return new WaitForSeconds(3f);

        // Solo Tutorial practice: ibalik lang ang tsinelas nang hindi nag-Game Over
        if (isTutorialPractice)
        {
            ReturnTsinelasToHand();
            yield break;
        }

        // 2P mode: ang TwoPlayerManager ang magpapasya kung ano ang susunod
        if (twoPlayerMode)
        {
            if (TwoPlayerManager.Instance != null)
                TwoPlayerManager.Instance.OnThrowSettled(tsinelasTransform.position);
            yield break;
        }

        if (tsinelasLeft > 0)
        {
            ReturnTsinelasToHand();
        }
        else
        {
            if (gameManager != null) gameManager.CheckGameOver();
        }
    }

    // Ibinabalik ang tsinelas sa kamay ng player
    public void ReturnTsinelasToHand()
    {
        if (tsinelasRb != null)
        {
            if (!tsinelasRb.isKinematic)
            {
                tsinelasRb.velocity = Vector3.zero;
                tsinelasRb.angularVelocity = Vector3.zero;
            }
            tsinelasRb.isKinematic = true;
        }

        if (tsinelasTransform != null)
        {
            tsinelasTransform.SetParent(this.transform);
            tsinelasTransform.localPosition = tsinelasStartPos;
            tsinelasTransform.localRotation = tsinelasStartRot;
        }

        currentPower = 0f;
        isThrown = false;
        isCharging = false;
        hasScrollPower = false;
        SetTrajectoryVisible(false);
    }

    // Tinatawag ng SoloInGameTutorial para tanggalin ang naka-stuck na
    // trajectory line at i-reset ang charging state.
    public void ForceResetAim()
    {
        isCharging = false;
        hasScrollPower = false;
        currentPower = 0f;
        SetTrajectoryVisible(false);

        if (powerBar != null) powerBar.value = 0f;

        ResetAimRotation();
    }

    public void ResetAimRotation()
    {
        currentYaw = 0f;
        transform.localRotation = startRotation;

        if (resetChildCameraOnAimReset && playerCamera != null && playerCamera.transform != transform)
        {
            playerCamera.transform.localPosition = camStartLocalPos;
            playerCamera.transform.localRotation = camStartLocalRot;
        }
    }

    // Kinukuha ang stats ng napiling tsinelas mula sa QuestManager
    public void ApplyTsinelasStats()
    {
        speedMultiplier = 1f;
        windMultiplier = 1f;

        // 2P mode: Normal na tsinelas lang
        if (twoPlayerMode)
        {
            if (tsinelasModels != null)
            {
                for (int i = 0; i < tsinelasModels.Length; i++)
                {
                    if (tsinelasModels[i] != null) tsinelasModels[i].SetActive(i == 0);
                }
            }
            else if (tsinelasRenderer != null)
            {
                tsinelasRenderer.material = originalMaterial;
            }
            return;
        }

        if (QuestManager.Instance == null || gameManager == null) return;

        var t = QuestManager.Instance.GetActiveTsinelas(gameManager.currentLevelIndex);
        speedMultiplier = t.speedMultiplier;
        windMultiplier = t.windMultiplier;

        bool hasModels = false;
        if (tsinelasModels != null)
        {
            foreach (var m in tsinelasModels)
            {
                if (m != null) { hasModels = true; break; }
            }
        }

        // Palitan ang mismong model na hawak
        if (hasModels)
        {
            int active = QuestManager.Instance.tsinelasTypes.IndexOf(t);
            for (int i = 0; i < tsinelasModels.Length; i++)
            {
                if (tsinelasModels[i] != null) tsinelasModels[i].SetActive(i == active);
            }
        }
        // Kung walang models, kulay/material na lang ang papalitan
        else if (tsinelasRenderer != null)
        {
            tsinelasRenderer.material = t.material != null ? t.material : originalMaterial;
        }
    }

    void FixedUpdate()
    {
        if (isThrown && tsinelasRb != null && tsinelasRb.velocity.sqrMagnitude > 0.1f)
        {
            tsinelasRb.AddForce(windForce * windMultiplier, ForceMode.Force);
        }
    }

    public void ResetPlayerForNewLevel()
    {
        allowA = true;
        allowD = true;
        allowW = true;
        allowS = true;
        allowCharge = true;
        allowThrow = true;

        if (resetAimOnNewLevel)
        {
            ResetAimRotation();
        }

        tsinelasLeft = maxTsinelas;

        if (tsinelasRb != null)
        {
            if (!tsinelasRb.isKinematic)
            {
                tsinelasRb.velocity = Vector3.zero;
                tsinelasRb.angularVelocity = Vector3.zero;
            }
            tsinelasRb.isKinematic = true;
        }

        if (tsinelasTransform != null)
        {
            tsinelasTransform.SetParent(this.transform);
            tsinelasTransform.localPosition = tsinelasStartPos;
            tsinelasTransform.localRotation = tsinelasStartRot;
        }

        currentPower = 0f;
        isThrown = false;
        isCharging = false;
        hasScrollPower = false;
        SetTrajectoryVisible(false);

        ApplyLevelWind();
        ApplyTsinelasStats();
    }

    // Isang hangin lang kada level. Pareho ang direksyon at lakas sa lahat ng tsinelas ng level.
    void ApplyLevelWind()
    {
        float wind = 0f;

        if (levelWind != null && levelWind.Length > 0 && gameManager != null)
        {
            int level = Mathf.Clamp(gameManager.currentLevelIndex, 0, levelWind.Length - 1);
            WindRange range = levelWind[level];

            wind = Random.Range(Mathf.Min(range.min, range.max), Mathf.Max(range.min, range.max));
            wind = Mathf.Round(wind * 10f) / 10f; // isang decimal lang, mas malinis sa UI

            if (randomDirection && Random.value > 0.5f) wind = -wind;
        }

        windForce = new Vector3(wind, 0, 0);
        UpdateWindUI();
    }

    void UpdateWindUI()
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