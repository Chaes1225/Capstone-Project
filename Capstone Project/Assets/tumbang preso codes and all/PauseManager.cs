using UnityEngine;
using UnityEngine.SceneManagement;

public class PauseManager : MonoBehaviour
{
    public GameObject pauseMenuUI;
    public static bool isPaused = false;

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            if (isPaused)
            {
                Resume();
            }
            else
            {
                Pause();
            }
        }
    }

    // Function para sa Resume Button
    public void Resume()
    {
        pauseMenuUI.SetActive(false); // Itatago ang Pause UI
        Time.timeScale = 1f;          // Babalik sa normal ang galaw at physics
        isPaused = false;
    }

    void Pause()
    {
        pauseMenuUI.SetActive(true);  // Ipapakita ang Pause UI
        Time.timeScale = 0f;          // Ihihinto ang lahat ng galaw at hangin
        isPaused = true;
    }

    // Function para sa Main Plaza Hub Button
    public void GoToMainPlazaHub()
    {
        Time.timeScale = 1f; // IMPORTANTE: Ibalik sa 1 ang oras bago lumipat ng scene!
        isPaused = false;

        // Palitan ang "MainPlazaHub" ng EKSAKTONG pangalan ng scene file mo
        SceneManager.LoadScene("PLAZA HUB");
    }
}