using System.Collections;
using UnityEngine;

public class Bullet : MonoBehaviour
{
    [Header("Bullet Hit Effect")]
    public GameObject particlePrefab;
    int bounceCount;

    private void FixedUpdate()
    {
        Debug.Log("Bounce Counting: " + bounceCount);
    }
    private void OnCollisionEnter(Collision collision)
    {
        if (collision.gameObject.CompareTag("Target"))
        {
            Vector3 impactPoint = collision.contacts[0].point;
            if (particlePrefab != null)
            {
                GameObject.Instantiate(particlePrefab, impactPoint, Quaternion.identity);
            }

            TargetDestruction targetScript = collision.gameObject.GetComponent<TargetDestruction>();
            if(targetScript != null)
            {
                targetScript.TriggerExplosion();
            }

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
            StartCoroutine(BounceCount());
        }
    }
    private IEnumerator BounceCount()
    {
        bounceCount++;
        yield return new WaitForSeconds(0.1f);
    }
}