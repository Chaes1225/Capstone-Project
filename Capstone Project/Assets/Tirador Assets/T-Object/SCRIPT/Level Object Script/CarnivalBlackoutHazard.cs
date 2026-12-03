using System.Collections;
using UnityEngine;

public class CarnivalBlackoutHazard : MonoBehaviour
{
    [Header("Carnival Group")]
    [Tooltip("Drag Lighting_Carnival here")]
    [SerializeField] private GameObject carnivalLightsGroup;

    [Header("Sun / Scene Directional Light")]
    [Tooltip("Drag the main Directional Light from the top of your Hierarchy here")]
    [SerializeField] private Light mainSunLight;

    [Header("Blackout Settings")]
    [SerializeField] private float litDuration = 10f;
    [SerializeField] private float blackoutDuration = 3.5f;
    [SerializeField] private float blackoutSunIntensity = 0.05f;

    [Header("Audio (Optional)")]
    [SerializeField] private AudioSource powerBuzzAudio;

    private Coroutine blackoutLoop;
    private float originalSunIntensity = 1f;

    void OnEnable()
    {
        // 1. Memorize whatever normal sunlight brightness was before Zone 3 started
        if (mainSunLight != null)
        {
            originalSunIntensity = mainSunLight.intensity;
        }

        // 2. Start the blackout cycle
        if (blackoutLoop != null) StopCoroutine(blackoutLoop);
        blackoutLoop = StartCoroutine(BlackoutCycle());
    }

    void OnDisable()
    {
        // Stop the routine
        if (blackoutLoop != null)
        {
            StopCoroutine(blackoutLoop);
            blackoutLoop = null;
        }

        // Always restore both carnival lights and the global sun to normal
        if (carnivalLightsGroup != null) carnivalLightsGroup.SetActive(true);
        if (mainSunLight != null) mainSunLight.intensity = originalSunIntensity;
    }

    private IEnumerator BlackoutCycle()
    {
        while (true)
        {
            // --- LIGHTS ON PHASE ---
            if (carnivalLightsGroup != null) carnivalLightsGroup.SetActive(true);
            if (mainSunLight != null) mainSunLight.intensity = originalSunIntensity;

            yield return new WaitForSeconds(litDuration);

            // --- BLACKOUT PHASE ---
            if (carnivalLightsGroup != null) carnivalLightsGroup.SetActive(false);
            if (mainSunLight != null) mainSunLight.intensity = blackoutSunIntensity;
            if (powerBuzzAudio != null) powerBuzzAudio.Play();

            yield return new WaitForSeconds(blackoutDuration);
        }
    }
}