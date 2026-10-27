using UnityEngine;

public class TutorialManager : MonoBehaviour
{
    public GameObject tutorialPanel; 

    void Update()
    {
       
        if (Input.GetKeyDown(KeyCode.Space))
        {
            if (tutorialPanel != null)
            {
                tutorialPanel.SetActive(false);
            }
        }
    }
}