using UnityEngine;
using UnityEngine.SceneManagement;

public class SceneLoader : MonoBehaviour
{
    // Tawagin ang function na ito gamit ang Button OnClick()
    public void LoadPlazaHubScene()
    {
        // Palitan ang "PLAZA HUB" kung sakaling may ibang eksaktong pangalan o spelling ito sa Build Settings
        SceneManager.LoadScene("PLAZA HUB");
        Time.timeScale = 1.0f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }
}