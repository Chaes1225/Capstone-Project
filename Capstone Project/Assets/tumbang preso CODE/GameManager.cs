using UnityEngine;

public class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }

    [Header("Game State")]
    public bool isGameOver = false;
    public int currentLevelIndex = 0;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    // Called by LataDetector.cs
    public void LataTumumba()
    {
        Debug.Log("Lata tumumba!");
        CheckGameOver();
    }

    // Called by PlayerThrow.cs
    public void CheckGameOver()
    {
        // Add win/loss or round completion logic here
    }
}
