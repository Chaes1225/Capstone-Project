using UnityEngine;

// Ginagawang sumasabay sa hangin ang puno: nakahilig sa direksyon ng hangin
// at umuuga-uga. Mas malakas ang hangin, mas hilig at mas mabilis ang uga.
public class TreeWindSway : MonoBehaviour
{
    [Header("Reference")]
    public PlayerThrow player;          // Kung blangko, hahanapin nang kusa

    [Header("Lean (Hilig)")]
    public float leanPerWind = 0.6f;    // Digri ng hilig bawat lakas ng hangin
    public float maxLean = 12f;         // Pinakamataas na hilig (digri)

    [Header("Sway (Uga-uga)")]
    public float swayAmount = 3f;       // Lawak ng uga (digri)
    public float swaySpeed = 1.2f;      // Bilis ng uga
    public float gustVariation = 0.5f;  // Pagiging di-pantay ng ihip (0 = pantay)

    [Header("Smoothing")]
    public float smoothing = 3f;        // Bilis ng pagsunod kapag nagbago ang hangin

    private Quaternion baseRotation;
    private float currentWind;
    private float phase;

    void Start()
    {
        baseRotation = transform.rotation;
        phase = Random.Range(0f, 100f); // Para hindi sabay-sabay kung maraming puno

        if (player == null) player = FindObjectOfType<PlayerThrow>();
    }

    void Update()
    {
        if (player == null) return;

        currentWind = Mathf.Lerp(currentWind, player.windForce.x, Time.deltaTime * smoothing);
        float strength = Mathf.Abs(currentWind);

        // Hilig papunta sa direksyon ng hangin
        float lean = Mathf.Clamp(currentWind * leanPerWind, -maxLean, maxLean);

        // Uga-uga: mas mabilis at mas malawak kapag malakas ang hangin
        float windFactor = Mathf.Clamp(0.3f + strength / 10f, 0.3f, 2f);
        float gust = 1f + (Mathf.PerlinNoise(Time.time * 0.5f + phase, 0f) - 0.5f) * 2f * gustVariation;
        float sway = Mathf.Sin(Time.time * swaySpeed * windFactor + phase) * swayAmount * windFactor * gust;

        // Kapag +X ang hangin, hihilig ang puno sa +X (paikot sa Z axis)
        float angle = -(lean + sway);
        transform.rotation = Quaternion.AngleAxis(angle, Vector3.forward) * baseRotation;
    }
}