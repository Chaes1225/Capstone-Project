using System.Collections;
using UnityEngine;

public class CarnivalBlackoutHazard : MonoBehaviour
{
    [Header("Light Group")]
    [SerializeField] private GameObject carnivalLightsGroup;

    [Header("Timing Configuration")]
    [SerializeField] private float litDuration = 15f;
    [SerializeField] private float blackoutDuration = 3f;

    [Header("Audio (Optional)")]
    [SerializeField] private AudioSource powerBuzzAudio;

    private Coroutine blackoutLoop;

    void OnEnable()
    {
        blackoutLoop = StartCoroutine(BlackoutCycle());
    }

    void OnDisable()
    {
        if (blackoutLoop != null) StopCoroutine(blackoutLoop);
        if (carnivalLightsGroup != null) carnivalLightsGroup.SetActive(true);
    }

    private IEnumerator BlackoutCycle()
    {
        while (true)
        {
            // Lights on
            if (carnivalLightsGroup != null) carnivalLightsGroup.SetActive(true);
            yield return new WaitForSeconds(litDuration);

            // Lights out
            if (carnivalLightsGroup != null) carnivalLightsGroup.SetActive(false);
            if (powerBuzzAudio != null) powerBuzzAudio.Play();

            yield return new WaitForSeconds(blackoutDuration);
        }
    }
}