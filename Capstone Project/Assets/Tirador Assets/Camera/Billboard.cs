using UnityEngine;

public class Billboard : MonoBehaviour
{
    private Camera mainCamera;

    [Header("Win State Handling")]
    [Tooltip("Drag the child 'Canvas' that holds the weight text here")]
    public GameObject canvasToHideOnWin;

    void Start()
    {
        mainCamera = Camera.main;

        // Safety check to ensure the canvas variable is assigned automatically 
        // if you forget (assuming the script is on the Canvas parent/child)
        if (canvasToHideOnWin == null)
            canvasToHideOnWin = this.gameObject;
    }

    void LateUpdate()
    {
        // The weight display shouldn't be active if game is paused by WinManager
        if (mainCamera == null || Time.timeScale == 0) return;

        transform.forward = mainCamera.transform.forward;
    }
}