using UnityEngine;

public class LataDetector : MonoBehaviour
{
    public GameManager gameManager;
    private bool isTumba = false;

    void Update()
    {
        if (!isTumba)
        {
            // Titignan kung tumagilid nang higit 45 degrees ang lata sa X o Z axis
            float tiltX = Mathf.Abs(transform.eulerAngles.x);
            float tiltZ = Mathf.Abs(transform.eulerAngles.z);

            if ((tiltX > 45f && tiltX < 315f) || (tiltZ > 45f && tiltZ < 315f))
            {
                isTumba = true; // Markahan na tumumba na para isang beses lang bumilang

                if (gameManager != null)
                {
                    gameManager.LataTumumba(); // Sabihan ang tagabilang na may tumumba!
                }
            }
        }
    }
}