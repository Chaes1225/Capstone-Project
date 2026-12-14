using System.Collections;
using UnityEngine;

[RequireComponent(typeof(Rigidbody), typeof(Animator))]
public class FlickLauncher : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Rigidbody rb;
    [SerializeField] private Animator animator;

    [Header("Launch Settings")]
    [SerializeField] private Vector3 launchForce = new Vector3(0f, 5f, 12f);
    [SerializeField] private string flickTriggerName = "Flick";

    [Header("Timing Sync")]
    [SerializeField] private bool useAnimationEvent = false;
    [SerializeField] private int flickFrame = 9;
    [SerializeField] private float animationFps = 60f;

    private bool isFlicking;
    private Coroutine launchRoutine;

    private void Reset()
    {
        rb = GetComponent<Rigidbody>();
        animator = GetComponent<Animator>();
    }

    private void Update()
    {
        // Example input: Left mouse button or Spacebar
        if (Input.GetMouseButtonDown(0) || Input.GetKeyDown(KeyCode.Space))
        {
            TryStartFlick(launchForce);
        }
    }

    public void TryStartFlick(Vector3 force)
    {
        if (isFlicking) return;

        isFlicking = true;
        launchForce = force;
        animator.ResetTrigger(flickTriggerName);
        animator.SetTrigger(flickTriggerName);

        if (!useAnimationEvent)
        {
            float delay = Mathf.Max(0f, flickFrame / Mathf.Max(1f, animationFps));
            launchRoutine = StartCoroutine(DelayedLaunch(delay));
        }
    }

    private IEnumerator DelayedLaunch(float delay)
    {
        yield return new WaitForSeconds(delay);
        ApplyLaunchForce();
    }

    // Call this from a Unity Animation Event on the flick frame,
    // or let the coroutine call it automatically.
    public void ApplyLaunchForce()
    {
        if (!isFlicking) return;

        rb.AddForce(launchForce, ForceMode.Impulse);
        isFlicking = false;
        launchRoutine = null;
    }

    // Optional: call if the animation is canceled/interrupted mid-windup
    public void CancelFlick()
    {
        if (launchRoutine != null)
        {
            StopCoroutine(launchRoutine);
            launchRoutine = null;
        }
        isFlicking = false;
    }
}