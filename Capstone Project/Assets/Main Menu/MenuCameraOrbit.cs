using UnityEngine;

public class MenuCameraOrbit : MonoBehaviour
{
    public float speed = 5f;
    public Transform mainCamera;          // i-drag ang Main Camera
    public Transform charSelectCamPoint;  // i-drag ang CharSelectCamPoint

    bool orbiting = true;
    Vector3 orbitLocalPos;
    Quaternion orbitLocalRot;

    void Start()
    {
        orbitLocalPos = mainCamera.localPosition;
        orbitLocalRot = mainCamera.localRotation;
    }

    void Update()
    {
        if (orbiting)
            transform.Rotate(0f, speed * Time.deltaTime, 0f);
    }

    // Tawagin pag pinindot ang PLAY (pumasok sa character select)
    public void EnterCharacterSelect()
    {
        orbiting = false;
        mainCamera.SetParent(null); // alisin sa pivot
        mainCamera.position = charSelectCamPoint.position;
        mainCamera.rotation = charSelectCamPoint.rotation;
    }

    // Tawagin pag pinindot ang BACK (balik sa main menu)
    public void ExitCharacterSelect()
    {
        mainCamera.SetParent(transform);
        mainCamera.localPosition = orbitLocalPos;
        mainCamera.localRotation = orbitLocalRot;
        orbiting = true;
    }
}