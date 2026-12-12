using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Serialization;
using TMPro;


public static class TransformDeepChildExtension
{
    public static Transform FindDeepChild(this Transform parent, string name)
    {
        foreach (Transform child in parent)
        {
            if (child.name == name) return child;
            Transform result = child.FindDeepChild(name);
            if (result != null) return result;
        }
        return null;
    }
}
public class PlayerShoot : MonoBehaviour
{
    [Header("References")]
    [SerializeField] public Transform firePoint;
    [SerializeField] private Camera mainCamera;
    [SerializeField] private Slider forceBar;
    [Tooltip("OFF = the old flat power bar is hidden, and the battery bar in the Energy Panel is the only power meter. The slider is still used behind the scenes, so leave it assigned.")]
    [SerializeField] private bool showOldPowerBar = false;

    [Header("Slingshot Settings")]
    [SerializeField] private float minForce = 10f;
    [SerializeField] private float maxForce = 40f;
    [SerializeField] private float chargeSpeed = 2f; // Adjusted for PingPong (lower is better, e.g., 2 or 3)

    [Header("Physics Model (energy)")]
    [Tooltip("Energy stored in the sling at a FULL pull, in joules. The stored energy follows E = 1/2 k x^2, so a pull of half the distance stores a quarter of the energy. Raise it for faster rocks, lower it for slower ones.")]
    [SerializeField] private float maxPullEnergy = 8f;
    [Tooltip("The small upward push that lifts every shot (it is your old Upward Arc, kept at the same value). A heavy rock gets less lift than a light one, exactly like before. Lower = flatter and shorter shots.")]
    [FormerlySerializedAs("upwardArc")]
    [SerializeField] private float loftSpeed = 0.05f;

    [Header("Energy Goal (armored targets)")]
    [Tooltip("While you pull, the energy panel shows a marker for the energy the armored target you are aiming at needs.")]
    [SerializeField] private bool showTargetGoal = true;
    [Tooltip("How wide the aim check is (meters). Bigger = the marker appears even if the crosshair is a little off the target.")]
    [SerializeField] private float goalAimRadius = 0.8f;
    [Tooltip("How far ahead the aim check looks (meters).")]
    [SerializeField] private float goalAimDistance = 60f;

    [Header("Trajectory Visuals")]
    [SerializeField] private LineRenderer trajectoryLine;
    [SerializeField] private int trajectoryPointCount = 30;
    [SerializeField] private float timeBetweenPoints = 0.05f;
    [SerializeField] private LayerMask trajectoryCollisionMask;
    [Tooltip("Normal shots: the guide line is always this long (meters), for every bullet weight, so heavy and light bullets get the same help. The full, accurate line with bounce only shows while the Trajectory Beam power-up is active.")]
    [SerializeField] private float guideLineLength = 3f;

    [Header("Inventory")]
    [Tooltip("Max rocks the player can carry. Keep this equal to how many icons fit in the ammo HUD panel.")]
    [SerializeField] private int maxAmmo = 5;
    [Tooltip("Read-only mirror of the inventory size. Do not set this by hand.")]
    public int ammoCount = 0;

    [Header("Rock Selection")]
    [Tooltip("Scroll the mouse wheel to switch to the previous / next rock in the ammo panel.")]
    [SerializeField] private bool useMouseWheel = true;
    [SerializeField] private bool invertMouseWheel = false;
    [SerializeField] private KeyCode previousRockKey = KeyCode.Q;
    [SerializeField] private KeyCode nextRockKey = KeyCode.E;
    [Tooltip("Keys 1-5 jump straight to that slot in the ammo panel (top slot = 1).")]
    [SerializeField] private bool useNumberKeys = true;

    // The actual list of ammo being carried, in pickup order. Slot 0 = top icon in the ammo panel.
    private readonly List<AmmoData> ammoInventory = new List<AmmoData>();
    // Which slot will be fired next. The player changes this with the wheel / Q / E / number keys.
    private int selectedIndex = 0;
    // The ammo that will be fired next (always derived from ammoInventory + selectedIndex).
    private AmmoData currentAmmo;

    public int SelectedIndex => selectedIndex;
    public AmmoData CurrentAmmo => currentAmmo;

    [Header("Level 1: Power-Up State")]
    public bool isScattershotActive = false;
    [SerializeField] private float spreadAngle = 12f;
    private Coroutine scattershotCoroutine;

    [Header("Level 2: Trajectory Beam Power-Up")]
    public bool isTrajectoryBeamActive = false;
    [SerializeField] private int maxBounces = 2;
    private Coroutine trajectoryBeamCoroutine;

    [Header("Level 3: Chronos Stopwatch Buff")]
    public bool isChronosActive = false;
    private Coroutine chronosCoroutine;

    private float currentForce;
    private float lockedPull = 0f;   // 0 = free pull. 0.7 = the pull is locked at 70% of the bar (teaching stations)
    private bool isCharging = false;
    private float chargeTimer = 0f; // Tracks the ping-pong timing

    [Header("Animation (optional)")]
    [Tooltip("Found automatically on the active character model. Leave empty.")]
    [SerializeField] private Animator animator;
    [Tooltip("Animator Bool: ON while the player pulls the slingshot (aim pose). Ignored if the Animator has no parameter with this name.")]
    [SerializeField] private string aimBool = "IsAiming";
    [Tooltip("Animator Trigger: fired once when the rock is released (shoot animation). Ignored if it doesn't exist.")]
    [SerializeField] private string shootTrigger = "Shoot";
    [Tooltip("OPTIONAL. Name of an Animator layer that has an Avatar Mask for the arms/upper body (for example 'UpperBody'). The script fades this layer in while aiming, so the legs keep walking. Leave empty if aim and shoot are in the Base Layer.")]
    [SerializeField] private string upperBodyLayer = "";
    [Tooltip("How fast the upper body layer fades in and out.")]
    [SerializeField] private float layerBlendSpeed = 10f;
    [Tooltip("Seconds the upper body layer stays on after the shot, so the shoot animation can finish.")]
    [SerializeField] private float shootLayerHold = 0.6f;

    private bool hasAimBool, hasShootTrigger;
    private int upperLayerIndex = -1;
    private float layerWeight, layerHoldUntil, nextAnimatorSearch;

    public int MaxAmmo => maxAmmo;
    public bool IsAmmoFull => ammoInventory.Count >= maxAmmo;

    void Start()
    {
        if (mainCamera == null) mainCamera = Camera.main;

        if (forceBar != null)
        {
            forceBar.minValue = minForce;
            forceBar.maxValue = maxForce;
            forceBar.value = minForce;
            forceBar.gameObject.SetActive(false);

            // Only one power meter: hide the flat bar's pictures (the slider keeps working as a number holder)
            if (!showOldPowerBar)
            {
                Graphic[] parts = forceBar.GetComponentsInChildren<Graphic>(true);
                for (int i = 0; i < parts.Length; i++) parts[i].enabled = false;
            }
        }

        if (trajectoryLine != null) trajectoryLine.enabled = false;

        SyncAmmoState();
    }

    /// <summary>
    /// Adds ammo to the inventory. Returns false (and does nothing) if the slingshot is full or the ammo is invalid,
    /// so the caller knows NOT to add a HUD icon or destroy the pickup.
    /// </summary>
    public bool LoadAmmo(AmmoData pickedUpAmmo, Sprite fallbackIcon = null)
    {
        if (pickedUpAmmo == null) return false;
        if (IsAmmoFull) return false;

        bool wasEmpty = ammoInventory.Count == 0;
        ammoInventory.Add(pickedUpAmmo);
        if (wasEmpty) selectedIndex = 0;

        // The HUD icon is added here, in the same place as the inventory, so the two can never get out of step
        // (this also covers pickups that grant several rocks at once, like the scattershot pouch).
        if (AmmoHUDManager.Instance != null)
        {
            Sprite icon = pickedUpAmmo.Icon != null ? pickedUpAmmo.Icon : fallbackIcon;
            if (icon == null)
            {
                Debug.LogWarning("[PlayerShoot] '" + pickedUpAmmo.ammoName + "' has no Icon on its AmmoData. The HUD slot will be blank.", this);
            }
            AmmoHUDManager.Instance.AddAmmoIcon(icon, pickedUpAmmo.mass);
        }

        SyncAmmoState();

        Debug.Log("Picked up: " + pickedUpAmmo.ammoName + " | Mass: " + pickedUpAmmo.mass + " | Ammo: " + ammoCount + "/" + maxAmmo);
        return true;
    }

    private void SyncAmmoState()
    {
        ammoCount = ammoInventory.Count;

        if (ammoCount == 0)
        {
            selectedIndex = 0;
            currentAmmo = null;
        }
        else
        {
            selectedIndex = Mathf.Clamp(selectedIndex, 0, ammoCount - 1);
            currentAmmo = ammoInventory[selectedIndex];
        }

        if (AmmoHUDManager.Instance != null)
        {
            AmmoHUDManager.Instance.SetSelectedIndex(ammoCount == 0 ? -1 : selectedIndex);
        }
    }

    /// <summary>
    /// Empties the slingshot completely: every rock in the inventory AND every icon in the ammo panel.
    /// Called by the game manager when a level starts, ends or is left, so no ammo carries over to the next level.
    /// </summary>
    public void ClearAmmo()
    {
        // Empty the inventory and the icons first, so nothing below can stop them being cleared
        ammoInventory.Clear();
        selectedIndex = 0;

        if (AmmoHUDManager.Instance != null)
        {
            AmmoHUDManager.Instance.ClearAllIcons();
        }

        CancelCharge();
        SyncAmmoState();
    }

    /// <summary>Selects the rock in this slot (0 = top of the ammo panel) as the next one to fire.</summary>
    public void SelectSlot(int index)
    {
        if (ammoInventory.Count == 0) return;
        selectedIndex = Mathf.Clamp(index, 0, ammoInventory.Count - 1);
        SyncAmmoState();
    }

    private void CycleSelection(int direction)
    {
        int count = ammoInventory.Count;
        if (count < 2) return;
        selectedIndex = (selectedIndex + direction + count) % count;
        SyncAmmoState();
    }

    private void HandleRockSelection()
    {
        // Can't switch rocks while pulling back the slingshot, or when there is nothing to choose between
        if (isCharging || ammoInventory.Count < 2) return;

        int step = 0;

        if (useMouseWheel)
        {
            float wheel = Input.GetAxis("Mouse ScrollWheel");
            if (Mathf.Abs(wheel) > 0.01f)
            {
                step = wheel > 0f ? -1 : 1; // wheel up = slot above
                if (invertMouseWheel) step = -step;
            }
        }

        if (Input.GetKeyDown(previousRockKey)) step = -1;
        if (Input.GetKeyDown(nextRockKey)) step = 1;

        if (step != 0)
        {
            CycleSelection(step);
            return;
        }

        if (useNumberKeys)
        {
            for (int i = 0; i < ammoInventory.Count && i < 9; i++)
            {
                if (Input.GetKeyDown(KeyCode.Alpha1 + i))
                {
                    SelectSlot(i);
                    return;
                }
            }
        }
    }

    private void CancelCharge(bool playSound = false)
    {
        if (!isCharging)
        {
            TiradorSfx.StopDraw();
            HideForceBar();
            return;
        }

        isCharging = false;
        if (AmmoHUDManager.Instance != null) AmmoHUDManager.Instance.HideEnergyPanel();
        if (playSound) TiradorSfx.PlayCancel();
        else TiradorSfx.StopDraw();
        HideForceBar();
        if (trajectoryLine != null) trajectoryLine.enabled = false;
    }

    /// <summary>Hides the power bar and resets it to empty, so it never stays on screen between shots or levels.</summary>
    private void HideForceBar()
    {
        if (forceBar == null) return;
        forceBar.value = forceBar.minValue;
        if (forceBar.gameObject.activeSelf) forceBar.gameObject.SetActive(false);
    }

    void Update()
    {
        // Safety net: the power bar only exists while you are actually pulling the slingshot
        if (!isCharging) HideForceBar();

        // Don't aim or shoot while paused or while a menu has the cursor (prevents firing when clicking Resume)
        if (Time.timeScale <= 0f || Cursor.lockState != CursorLockMode.Locked)
        {
            CancelCharge();
            return;
        }

        if (ammoCount <= 0 || currentAmmo == null)
        {
            // Nothing to shoot: no aim, no stretch sound, no shot sound.
            if (isCharging) CancelCharge();
            else TiradorSfx.StopDraw();
            return;
        }

        HandleRockSelection();
        if (currentAmmo == null) return;

        AimFirePoint();

        if (Input.GetMouseButtonDown(0) && AllowedToShootHere(true))
        {
            isCharging = true;
            chargeTimer = 0f; // Reset the timer on click
            currentForce = lockedPull > 0f ? LockedForce() : minForce;

            if (forceBar != null)
            {
                forceBar.gameObject.SetActive(true);
                forceBar.value = currentForce;
            }

            if (trajectoryLine != null) trajectoryLine.enabled = true;

            TiradorSfx.PlayDraw();
        }

        // Stepped out of the shooting circle while pulling back = the shot is cancelled (the rock is kept)
        if (isCharging && !AllowedToShootHere(true))
        {
            CancelCharge(true);
            return;
        }

        // Right click while pulling back = cancel the shot (the rock is kept)
        if (isCharging && Input.GetMouseButtonDown(1))
        {
            CancelCharge(true);
            return;
        }

        if (Input.GetMouseButton(0) && isCharging)
        {
            // PingPong logic to make the bar fill up and then empty back out smoothly
            chargeTimer += Time.unscaledDeltaTime * chargeSpeed;

            float fillPercentage = Mathf.PingPong(chargeTimer, 1f);

            // Map that percentage (0 to 1) to your actual shooting force (10 to 40)
            currentForce = Mathf.Lerp(minForce, maxForce, fillPercentage);

            // Teaching stations: the pull is locked on a marked line, so every rock gets the same energy
            if (lockedPull > 0f) currentForce = LockedForce();

            if (forceBar != null) forceBar.value = currentForce;

            DrawTrajectory(currentForce);

            if (AmmoHUDManager.Instance != null && currentAmmo != null)
            {
                AmmoHUDManager.Instance.ShowPull(EnergyForPull(currentForce), maxPullEnergy, currentAmmo.mass, LaunchSpeedFor(currentForce, currentAmmo.mass), AimedRequiredEnergy(), lockedPull > 0f);
            }
            TiradorSfx.UpdateDraw(fillPercentage);
        }

        if (Input.GetMouseButtonUp(0) && isCharging)
        {
            Shoot(currentForce);
            isCharging = false;

            if (forceBar != null) forceBar.gameObject.SetActive(false);
            if (trajectoryLine != null) trajectoryLine.enabled = false;
        }
    }

    // ------------------------------------------------------------------ animation
    /// <summary>Finds the Animator of the active character model and checks which parameters it has.</summary>
    public void RefreshAnimator()
    {
        animator = GetComponentInChildren<Animator>();
        hasAimBool = hasShootTrigger = false;
        upperLayerIndex = -1;
        layerWeight = 0f;
        if (animator == null || animator.runtimeAnimatorController == null) return;

        foreach (AnimatorControllerParameter p in animator.parameters)
        {
            if (p.name == aimBool && p.type == AnimatorControllerParameterType.Bool) hasAimBool = true;
            if (p.name == shootTrigger && p.type == AnimatorControllerParameterType.Trigger) hasShootTrigger = true;
        }

        if (!string.IsNullOrEmpty(upperBodyLayer)) upperLayerIndex = animator.GetLayerIndex(upperBodyLayer);   // -1 if not found
    }

    private void LateUpdate()
    {
        if (animator == null || !animator.gameObject.activeInHierarchy)
        {
            if (Time.unscaledTime < nextAnimatorSearch) return;   // do not search every frame
            nextAnimatorSearch = Time.unscaledTime + 0.5f;
            RefreshAnimator();
            if (animator == null) return;
        }

        if (hasAimBool) animator.SetBool(aimBool, isCharging);

        if (upperLayerIndex >= 0)
        {
            float target = (isCharging || Time.time < layerHoldUntil) ? 1f : 0f;
            layerWeight = Mathf.MoveTowards(layerWeight, target, layerBlendSpeed * Time.unscaledDeltaTime);
            animator.SetLayerWeight(upperLayerIndex, layerWeight);
        }
    }

    private void PlayShootAnimation()
    {
        layerHoldUntil = Time.time + shootLayerHold;
        if (animator != null && hasShootTrigger) animator.SetTrigger(shootTrigger);
    }

    /// <summary>
    /// Searches the newly spawned character model for an anchor named "FirePoint" or "Hand_R"
    /// </summary>
    public void RefreshFirePoint()
    {
        RefreshAnimator();   // a new model was spawned: use its Animator
        // 1. Look for a designated FirePoint child on the new character model
        Transform customFirePoint = transform.FindDeepChild("FirePoint");
        if (customFirePoint != null)
        {
            firePoint = customFirePoint;
            return;
        }

        // 2. Fallback: If no FirePoint object is placed, shoot from standard eye/chest height
        if (firePoint == null)
        {
            GameObject autoPoint = new GameObject("Auto_FirePoint");
            autoPoint.transform.SetParent(this.transform);
            autoPoint.transform.localPosition = new Vector3(0.2f, 1.2f, 0.4f);
            firePoint = autoPoint.transform;
        }
    }


    private void AimFirePoint()
    {
        Ray ray = mainCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        Vector3 targetPoint;

        if (Physics.Raycast(ray, out RaycastHit hit))
        {
            targetPoint = hit.point;
        }
        else
        {
            targetPoint = ray.GetPoint(75f);
        }

        firePoint.LookAt(targetPoint);
    }

    // ---------- PHYSICS MODEL (the one place where pull, energy and speed are worked out) ----------
    // pull       : the value on the power bar (minForce..maxForce); it stands for how far the sling is stretched
    // energy     : E = maxPullEnergy * (pull / maxForce)^2   (like E = 1/2 k x^2, so double the pull = four times the energy)
    // speed      : v = sqrt(2 E / m)                          (all the energy becomes motion energy)

    // Some levels mark a circle on the ground where the player has to stand to shoot (so distances are exact)
    private float nextSpotWarning;

    private bool AllowedToShootHere(bool warn)
    {
        GameManagerTirador gm = GameManagerTirador.Instance;
        if (gm == null || gm.IsInShootingSpot(transform.position)) return true;

        if (warn && Time.unscaledTime >= nextSpotWarning)
        {
            nextSpotWarning = Time.unscaledTime + 1.5f;
            LessonUI.Get().ShowToast("Step into the yellow circle to shoot.");
        }
        return false;
    }

    /// <summary>Locks the pull at a fraction of the power bar (0 = free pull again). Used by the teaching stations.</summary>
    public void SetLockedPull(float fraction)
    {
        lockedPull = Mathf.Clamp01(fraction);
        UpdateLockMarker();
    }

    // A white tick on the power bar at the locked pull, with a "PULL LOCKED" label above it
    private GameObject lockMarker;

    private void UpdateLockMarker()
    {
        if (forceBar == null || !showOldPowerBar) return;   // the battery bar shows the lock in its own label

        if (lockedPull <= 0f)
        {
            if (lockMarker != null) lockMarker.SetActive(false);
            return;
        }

        // The power bar is switched off while you are not pulling. TextMeshPro must be created while its parent is
        // active (otherwise it throws "ArgumentNullException: source"), so it is switched on for a moment.
        bool barWasActive = forceBar.gameObject.activeSelf;
        if (!barWasActive) forceBar.gameObject.SetActive(true);

        try
        {
            BuildLockMarker();
        }
        catch (System.Exception e)
        {
            // This is only decoration: it must never stop the level from working
            Debug.LogWarning("[PlayerShoot] Could not build the pull-lock marker: " + e.Message);
        }

        if (!barWasActive) forceBar.gameObject.SetActive(false);
    }

    private void BuildLockMarker()
    {
        if (lockMarker == null)
        {
            lockMarker = new GameObject("LockMarker", typeof(RectTransform), typeof(Image));
            lockMarker.transform.SetParent(forceBar.transform, false);
            lockMarker.GetComponent<Image>().raycastTarget = false;

            GameObject labelGO = new GameObject("LockLabel", typeof(RectTransform));
            labelGO.transform.SetParent(lockMarker.transform, false);
            TextMeshProUGUI label = labelGO.AddComponent<TextMeshProUGUI>();
            label.text = "PULL LOCKED";
            label.fontSize = 22f;
            label.fontStyle = FontStyles.Bold;
            label.alignment = TextAlignmentOptions.Center;
            label.color = Color.white;
            label.enableWordWrapping = false;
            label.raycastTarget = false;
            label.outlineWidth = 0.25f;
            label.outlineColor = Color.black;
            TMP_FontAsset chalk = LessonUI.FindChalkFont();
            if (chalk != null) label.font = chalk;

            RectTransform lr = label.rectTransform;
            lr.anchorMin = lr.anchorMax = new Vector2(0.5f, 1f);
            lr.pivot = new Vector2(0.5f, 0f);
            lr.sizeDelta = new Vector2(220f, 30f);
            lr.anchoredPosition = new Vector2(0f, 4f);
        }

        float t = Mathf.InverseLerp(minForce, maxForce, LockedForce());
        RectTransform rt = (RectTransform)lockMarker.transform;
        rt.anchorMin = new Vector2(t, 0f);
        rt.anchorMax = new Vector2(t, 1f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(6f, 14f);
        rt.anchoredPosition = Vector2.zero;
        lockMarker.SetActive(true);
    }

    private float LockedForce()
    {
        return Mathf.Clamp(maxForce * lockedPull, minForce, maxForce);
    }

    /// <summary>Energy (joules) stored in the sling for this pull.</summary>
    // The energy (J) the armored target under the crosshair needs, or 0 when you are not aiming at one.
    private float AimedRequiredEnergy()
    {
        if (!showTargetGoal) return 0f;
        Camera cam = mainCamera != null ? mainCamera : Camera.main;
        if (cam == null) return 0f;

        RaycastHit[] hits = Physics.SphereCastAll(cam.transform.position, goalAimRadius, cam.transform.forward, goalAimDistance, ~0, QueryTriggerInteraction.Ignore);
        float bestDistance = float.MaxValue;
        float need = 0f;
        for (int i = 0; i < hits.Length; i++)
        {
            TargetArmor armor = hits[i].collider.GetComponentInParent<TargetArmor>();
            if (armor == null || !armor.UsesEnergy) continue;
            if (hits[i].distance < 0.01f) continue;   // the sphere starts inside something (for example the player)
            if (hits[i].distance < bestDistance) { bestDistance = hits[i].distance; need = armor.RequiredEnergy; }
        }
        return need;
    }

    public float EnergyForPull(float pull)
    {
        float x = Mathf.Clamp01(pull / Mathf.Max(0.0001f, maxForce));
        return maxPullEnergy * x * x;
    }

    /// <summary>The aim angle in degrees: 0 = level, positive = aiming up, negative = aiming down. Shown by the Angle Gauge.</summary>
    public float CurrentAimAngle
    {
        get
        {
            if (firePoint == null) return 0f;
            float pitch = firePoint.eulerAngles.x;
            if (pitch > 180f) pitch -= 360f;
            return -pitch;
        }
    }

    /// <summary>True while the player holds the pull (the aiming state). The camera zooms in while this is true.</summary>
    public bool IsPulling => isCharging;

    /// <summary>Launch speed (m/s) a rock of this mass gets from this pull.</summary>
    public float LaunchSpeedFor(float pull, float mass)
    {
        return Mathf.Sqrt(2f * EnergyForPull(pull) / Mathf.Max(0.001f, mass));
    }

    /// <summary>Launch speed (m/s) of a rock of this mass at a pull given as a percent of the full pull (0 to 100). For the wind HUD.</summary>
    public float LaunchSpeedAtPullPercent(float percent, float mass)
    {
        float x = Mathf.Clamp01(percent / 100f);
        return Mathf.Sqrt(2f * maxPullEnergy * x * x / Mathf.Max(0.001f, mass));
    }

    /// <summary>Energy stored right now while pulling (0 when not pulling). For the energy HUD.</summary>
    public float CurrentPullEnergy => isCharging ? EnergyForPull(currentForce) : 0f;

    /// <summary>Launch speed of the selected rock at the current pull (0 when not pulling or no rock).</summary>
    public float CurrentLaunchSpeed => (isCharging && currentAmmo != null) ? LaunchSpeedFor(currentForce, currentAmmo.mass) : 0f;

    /// <summary>The starting velocity of a rock: forward at the energy speed, plus the small upward push (push / mass, as in the old shot).</summary>
    private Vector3 LaunchVelocity(Vector3 forward, Vector3 up, float pull, float mass)
    {
        return (forward * LaunchSpeedFor(pull, mass)) + (up * (loftSpeed / Mathf.Max(0.001f, mass)));
    }

    private void DrawTrajectory(float forceToApply)
    {
        if (trajectoryLine == null || currentAmmo == null) return;

        UpdateLandingSpot(forceToApply);

        if (isTrajectoryBeamActive) DrawFullTrajectory(forceToApply);
        else DrawGuideTrajectory(forceToApply);
    }

    // ------------------------------------------------------------------ landing ring
    [Header("Landing Ring (aim with the ring, not the crosshair)")]
    [Tooltip("ON: a ring shows where THIS rock will land with the current pull. A light rock flies higher than the crosshair, a heavy rock drops below it, so the ring is what players should aim with. The ring itself is drawn by the Trajectory Line Style component.")]
    [SerializeField] private bool showLandingRing = true;
    [Tooltip("ON: the guide line follows the whole arc to the landing spot. OFF: it is a short line of 'Guide Line Length'.")]
    [SerializeField] private bool fullArcGuide = true;

    private bool landingValid;
    private Vector3 landingPoint, landingNormal;

    /// <summary>True while pulling and the current rock's path hits something.</summary>
    public bool LandingValid => showLandingRing && isCharging && landingValid;
    public Vector3 LandingPoint => landingPoint;
    public Vector3 LandingNormal => landingNormal;

    // Follows the real path of the current rock (same speed, same gravity) until it meets a surface
    private void UpdateLandingSpot(float force)
    {
        landingValid = false;
        if (!showLandingRing || currentAmmo == null || firePoint == null) return;

        Vector3 start = firePoint.position;
        Vector3 v0 = LaunchVelocity(firePoint.forward, firePoint.up, force, currentAmmo.mass);
        int mask = trajectoryCollisionMask.value != 0 ? trajectoryCollisionMask.value : ~0;
        const float step = 0.03f;

        Vector3 prev = start;
        for (int i = 1; i <= 260; i++)
        {
            float t = i * step;
            Vector3 cur = start + (v0 * t) + (Physics.gravity * 0.5f * t * t);
            Vector3 seg = cur - prev;
            float len = seg.magnitude;
            if (len > 0.0001f && Physics.Raycast(prev, seg / len, out RaycastHit hit, len, mask, QueryTriggerInteraction.Ignore))
            {
                landingPoint = hit.point;
                landingNormal = hit.normal;
                landingValid = true;
                return;
            }
            prev = cur;
        }
    }

    // Normal shots: a short guide of fixed length that follows the real path but never shows where the bullet lands.
    private void DrawGuideTrajectory(float forceToApply)
    {
        Vector3 startPosition = firePoint.position;
        Vector3 initialVelocity = LaunchVelocity(firePoint.forward, firePoint.up, forceToApply, currentAmmo.mass);

        float step = Mathf.Max(0.01f, timeBetweenPoints * 0.5f);
        float remaining = fullArcGuide ? 1000f : Mathf.Max(0.5f, guideLineLength);

        guidePoints.Clear();
        guidePoints.Add(startPosition);
        Vector3 prev = startPosition;

        for (int i = 1; i <= 200 && remaining > 0f; i++)
        {
            float t = i * step;
            Vector3 cur = startPosition + (initialVelocity * t) + (Physics.gravity * 0.5f * t * t);

            Vector3 seg = cur - prev;
            float len = seg.magnitude;
            if (len < 0.0001f) continue;

            // Stop at a surface so the line never goes through walls.
            if (Physics.Raycast(prev, seg / len, out RaycastHit hit, len, trajectoryCollisionMask))
            {
                guidePoints.Add(hit.point);
                break;
            }

            if (len >= remaining)
            {
                guidePoints.Add(prev + (seg / len) * remaining);
                break;
            }

            guidePoints.Add(cur);
            remaining -= len;
            prev = cur;
        }

        trajectoryLine.positionCount = guidePoints.Count;
        for (int i = 0; i < guidePoints.Count; i++) trajectoryLine.SetPosition(i, guidePoints[i]);
    }

    private readonly System.Collections.Generic.List<Vector3> guidePoints = new System.Collections.Generic.List<Vector3>();

    // Trajectory Beam power-up: the full accurate line with the ricochet.
    private void DrawFullTrajectory(float forceToApply)
    {
        if (trajectoryLine == null || currentAmmo == null) return;

        Vector3 startPosition = firePoint.position;

        // Same launch velocity the real shot uses (energy model)
        Vector3 initialVelocity = LaunchVelocity(firePoint.forward, firePoint.up, forceToApply, currentAmmo.mass);

        trajectoryLine.positionCount = trajectoryPointCount;
        Vector3 previousPosition = startPosition;
        trajectoryLine.SetPosition(0, previousPosition);

        for (int i = 1; i < trajectoryPointCount; i++)
        {
            float time = i * timeBetweenPoints;
            Vector3 currentPosition = startPosition + (initialVelocity * time) + (Physics.gravity * 0.5f * Mathf.Pow(time, 2));

            Vector3 direction = currentPosition - previousPosition;
            float distance = direction.magnitude;

            if (Physics.Raycast(previousPosition, direction.normalized, out RaycastHit hit, distance, trajectoryCollisionMask))
            {
                trajectoryLine.positionCount = i + 1;
                trajectoryLine.SetPosition(i, hit.point);

                // If the Trajectory Beam power-up is active, simulate and draw the bounce ricochet
                if (isTrajectoryBeamActive)
                {
                    Vector3 reflectDir = Vector3.Reflect(direction.normalized, hit.normal);
                    int extraPoints = 15;
                    int currentCount = trajectoryLine.positionCount;
                    trajectoryLine.positionCount = currentCount + extraPoints;

                    Vector3 bounceStart = hit.point;
                    // Approximate retained velocity after impact (~80% speed)
                    Vector3 bounceVel = reflectDir * (initialVelocity.magnitude * 0.8f);

                    Vector3 prevBouncePos = bounceStart;
                    for (int b = 0; b < extraPoints; b++)
                    {
                        float bTime = (b + 1) * timeBetweenPoints;
                        Vector3 bPos = bounceStart + (bounceVel * bTime) + (Physics.gravity * 0.5f * Mathf.Pow(bTime, 2));

                        Vector3 bDir = bPos - prevBouncePos;
                        float bDist = bDir.magnitude;

                        // Stop ricochet line if it impacts a second surface
                        if (Physics.Raycast(prevBouncePos, bDir.normalized, out RaycastHit secondHit, bDist, trajectoryCollisionMask))
                        {
                            trajectoryLine.positionCount = currentCount + b + 1;
                            trajectoryLine.SetPosition(currentCount + b, secondHit.point);
                            break;
                        }

                        trajectoryLine.SetPosition(currentCount + b, bPos);
                        prevBouncePos = bPos;
                    }
                }
                break;
            }

            trajectoryLine.SetPosition(i, currentPosition);
            previousPosition = currentPosition;
        }
    }

    private void Shoot(float forceToApply)
    {
        if (currentAmmo == null || ammoInventory.Count == 0)
        {
            TiradorSfx.StopDraw();
            return;
        }

        TiradorSfx.PlayShot(Mathf.InverseLerp(minForce, maxForce, forceToApply), isScattershotActive);
        PlayShootAnimation();

        // Energy panel: the stored energy turns into motion energy
        if (AmmoHUDManager.Instance != null)
        {
            AmmoHUDManager.Instance.ShowRelease(EnergyForPull(forceToApply), maxPullEnergy, currentAmmo.mass, LaunchSpeedFor(forceToApply, currentAmmo.mass));
        }

        // Lesson screens (explain card, physics report) learn from every shot
        if (LessonUI.Instance != null)
        {
            LessonUI.Instance.RecordShot(currentAmmo.mass, EnergyForPull(forceToApply), LaunchSpeedFor(forceToApply, currentAmmo.mass));
        }

        // Combo streak: a rock fired without breaking a target since the last shot ends the streak
        if (GameManagerTirador.Instance != null)
        {
            GameManagerTirador.Instance.ShotFired();
        }

        if (isScattershotActive)
        {
            // Center shot, Left (-spreadAngle), Right (+spreadAngle)
            FireSingleBullet(forceToApply, 0f);
            FireSingleBullet(forceToApply, -spreadAngle);
            FireSingleBullet(forceToApply, spreadAngle);
        }
        else
        {
            FireSingleBullet(forceToApply, 0f);
        }

        // Remove the exact rock that was just fired, together with its HUD icon.
        // The selection stays on the same slot, so the next rock slides into place (or the last one is selected).
        int firedIndex = selectedIndex;
        ammoInventory.RemoveAt(firedIndex);

        if (AmmoHUDManager.Instance != null)
        {
            AmmoHUDManager.Instance.RemoveAmmoIcon(firedIndex);
        }

        SyncAmmoState();
    }

    private void FireSingleBullet(float forceToApply, float angleOffset)
    {
        Quaternion bulletRotation = firePoint.rotation * Quaternion.Euler(0f, angleOffset, 0f);
        GameObject newBullet = Instantiate(currentAmmo.ammoPrefab, firePoint.position, bulletRotation);
        Rigidbody rb = newBullet.GetComponent<Rigidbody>();

        // Tell the rock how much energy the sling gave it (armored targets compare it with what they need)
        Bullet bulletScript = newBullet.GetComponentInChildren<Bullet>();
        if (bulletScript != null) bulletScript.LaunchEnergy = EnergyForPull(forceToApply);

        if (rb != null)
        {
            rb.mass = currentAmmo.mass;
            Vector3 fireDir = bulletRotation * Vector3.forward;
            rb.velocity = LaunchVelocity(fireDir, firePoint.up, forceToApply, currentAmmo.mass);
        }

        Destroy(newBullet, 5f);
    }

    public void ActivateScattershot(float duration)
    {
        if (scattershotCoroutine != null) StopCoroutine(scattershotCoroutine);
        scattershotCoroutine = StartCoroutine(ScattershotRoutine(duration));
    }

    private IEnumerator ScattershotRoutine(float duration)
    {
        isScattershotActive = true;
        yield return new WaitForSeconds(duration);
        isScattershotActive = false;
    }

    public void ActivateTrajectoryBeam(float duration)
    {
        if (trajectoryBeamCoroutine != null) StopCoroutine(trajectoryBeamCoroutine);
        trajectoryBeamCoroutine = StartCoroutine(TrajectoryBeamRoutine(duration));
    }

    private IEnumerator TrajectoryBeamRoutine(float duration)
    {
        isTrajectoryBeamActive = true;
        yield return new WaitForSeconds(duration);
        isTrajectoryBeamActive = false;
    }

    public void ActivateChronosStopwatch(float duration, float timeDilation)
    {
        if (chronosCoroutine != null) StopCoroutine(chronosCoroutine);
        chronosCoroutine = StartCoroutine(ChronosRoutine(duration, timeDilation));
    }

    private IEnumerator ChronosRoutine(float duration, float timeDilation)
    {
        isChronosActive = true;
        Time.timeScale = timeDilation;
        Time.fixedDeltaTime = 0.02f * Time.timeScale;

        // Use realtime so the buff duration does not get stretched by the slowdown
        yield return new WaitForSecondsRealtime(duration);

        Time.timeScale = 1f;
        Time.fixedDeltaTime = 0.02f;
        isChronosActive = false;
    }
}