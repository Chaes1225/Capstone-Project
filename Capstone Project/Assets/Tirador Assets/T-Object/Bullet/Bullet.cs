using UnityEngine;

public class Bullet : MonoBehaviour
{
    private void OnCollisionEnter(Collision collision)
    {
        if (collision.gameObject.CompareTag("Target"))
        {
            // Alert the GameManager that a target was destroyed
            if (GameManagerTirador.Instance != null)
            {
                GameManagerTirador.Instance.TargetHit();
            }

            Destroy(collision.gameObject);
            Destroy(gameObject);
        }
        else
        {
            Destroy(gameObject);
        }
    }
}