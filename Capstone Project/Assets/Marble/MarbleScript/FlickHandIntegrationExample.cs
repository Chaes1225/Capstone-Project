using UnityEngine;

public class FlickHandIntegrationExample : MonoBehaviour
{
    [Header("Hand Reference")]
    public FlickHandController flickHand;

    [Header("Replace These With Your Active Turn State")]
    public Transform activeMarble;
    public float aimYaw = 0f;
    public bool isFlickTurn = true;
    public bool marblesAreMoving = false;
    public bool isMenuOpen = false;

    private void Update()
    {
        UpdateFlickHandVisibility();

        // Example: replace with your actual flick release / launch input
        if (CanTakeFlick() && Input.GetKeyDown(KeyCode.Space))
        {
            ExecuteFlickShot();
        }
    }

    private bool CanTakeFlick()
    {
        return isFlickTurn && !marblesAreMoving && !isMenuOpen && activeMarble != null;
    }

    private void UpdateFlickHandVisibility()
    {
        if (flickHand == null)
        {
            return;
        }

        if (CanTakeFlick())
        {
            flickHand.ShowForFlick(activeMarble, aimYaw);
        }
        else
        {
            flickHand.Hide();
        }
    }

    public void ExecuteFlickShot()
    {
        if (flickHand != null)
        {
            flickHand.PlayFlick();
        }

        // Put your existing marble launch/velocity code here
    }
}