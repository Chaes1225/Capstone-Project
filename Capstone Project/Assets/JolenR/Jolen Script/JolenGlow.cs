using UnityEngine;
using TMPro;

public class JolenTimerGlow : MonoBehaviour
{
    private TextMeshProUGUI timerText;
    [SerializeField] private float pulseSpeed = 5f;

    private void Start()
    {
        timerText = GetComponent<TextMeshProUGUI>();
    }

    private void Update()
    {
        if (timerText != null)
        {
            // Gumagawa ng smooth glowing/pulsing effect gamit ang Sine wave
            float glowAlpha = Mathf.Lerp(0.3f, 1f, (Mathf.Sin(Time.time * pulseSpeed) + 1f) / 2f);

            Color currentColor = timerText.color;
            currentColor.a = glowAlpha;
            timerText.color = currentColor;
        }
    }
}