using UnityEngine;

public class LataDetector : MonoBehaviour
{
    public GameManager gameManager;
    private bool isTumba = false;

    void Update()
    {
        if (!isTumba)
        {
            float tiltX = Mathf.Abs(transform.eulerAngles.x);
            float tiltZ = Mathf.Abs(transform.eulerAngles.z);

            if ((tiltX > 45f && tiltX < 315f) || (tiltZ > 45f && tiltZ < 315f))
            {
                isTumba = true; 

                if (gameManager != null)
                {
                    gameManager.LataTumumba(); 
                }
            }
        }
    }
}