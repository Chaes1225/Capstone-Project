using UnityEngine;

// Ipinapasa ang hangin ng PlayerThrow sa WindTree shader,
// at awtomatikong sinusukat ang taas ng puno para sa shader.
public class TreeWindShader : MonoBehaviour
{
    [Header("Reference")]
    public PlayerThrow player;      // Kung blangko, hahanapin nang kusa

    [Header("Smoothing")]
    public float smoothing = 3f;    // Bilis ng pagsunod kapag nagbago ang hangin

    private float currentWind;

    void Start()
    {
        if (player == null) player = FindObjectOfType<PlayerThrow>();

        // Sukatin ang taas ng mesh (object space) at ipasa sa shader
        MeshFilter mf = GetComponent<MeshFilter>();
        Renderer rend = GetComponent<Renderer>();

        if (mf != null && mf.sharedMesh != null && rend != null)
        {
            float height = mf.sharedMesh.bounds.max.y;

            foreach (Material mat in rend.materials)
            {
                if (mat.HasProperty("_TreeHeight"))
                    mat.SetFloat("_TreeHeight", height);
            }
        }
    }

    void Update()
    {
        if (player == null) return;

        currentWind = Mathf.Lerp(currentWind, player.windForce.x, Time.deltaTime * smoothing);
        Shader.SetGlobalFloat("_TreeWindX", currentWind);
    }
}