using UnityEngine;

public class TargetCollision : MonoBehaviour
{
    [Header("Hit Effects")]
    public CustomHitFeedback hitFeedback;

    private bool hasBeenHit = false;

    private void OnCollisionEnter(Collision collision)
    {
        // Check if hit by the rock (Ammo) and prevent double-counting hits
        if (collision.gameObject.CompareTag("Bullet") && !hasBeenHit)
        {
            hasBeenHit = true;

            // 1. Play our custom feedback exactly where the rock touched the target
            if (hitFeedback != null)
            {
                // collision.contacts[0].point gives us the exact 3D coordinate of the impact
                hitFeedback.PlayFeedback(collision.contacts[0].point);
            }

            // 2. Tell the GameManager we scored
            GameManagerTirador.Instance.TargetHit();
        }
    }
}