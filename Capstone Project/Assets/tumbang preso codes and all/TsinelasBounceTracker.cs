using UnityEngine;

// I-attach sa TSINELAS (yung may Rigidbody).
// Kapag tumama sa layer na pinili mo, mabibilang itong Trick Shot
// kung matutumba ang lata sa parehong hagis.
public class TsinelasBounceTracker : MonoBehaviour
{
    [Tooltip("Piliin ang layer ng gulong, pader, cylinder at iba pang harang. HUWAG isama ang lupa at ang lata.")]
    public LayerMask trickShotLayers;

    void OnCollisionEnter(Collision collision)
    {
        if (QuestManager.Instance == null) return;

        int layerBit = 1 << collision.gameObject.layer;
        if ((trickShotLayers.value & layerBit) != 0)
        {
            QuestManager.Instance.NotifyTrickBounce();
        }
    }
}