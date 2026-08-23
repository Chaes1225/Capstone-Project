using UnityEngine;
using UnityEngine.SceneManagement;

public class GameManager : MonoBehaviour
{
    [Header("Game Settings")]
    public int totalLata = 3;
    public int tumumbangLata = 0;

    [Header("UI Panels")]
    public GameObject winPanel;
    public GameObject losePanel;

    void Start()
    {
        
        if (winPanel != null) winPanel.SetActive(false);
        if (losePanel != null) losePanel.SetActive(false);
    }

    public void LataTumumba()
    {
        tumumbangLata++;

       
        if (tumumbangLata >= totalLata)
        {
            if (winPanel != null) winPanel.SetActive(true);
        }
    }

    public void CheckGameOver()
    {
        if (tumumbangLata < totalLata)
        {
            
            if (losePanel != null) losePanel.SetActive(true);
        }
    }

    

    public void RetryRound()
    {
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }

    public void NextRound()
    {
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }
}