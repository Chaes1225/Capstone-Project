using UnityEngine;
using TMPro;

public class CameraViewSwitcher : MonoBehaviour
{
    [Header("Camera")]
    public Transform cameraTransform;   // Ang Main Camera (naka-child sa Player)

    [Header("3rd Person Settings")]
    public Vector3 thirdPersonOffset = new Vector3(0f, 2f, -4f);        // Layo sa likod at taas ng player
    public Vector3 thirdPersonRotation = new Vector3(15f, 0f, 0f);      // Pagkakatingin pababa

    [Header("Settings")]
    public KeyCode switchKey = KeyCode.V;
    public float transitionSpeed = 8f;
    public bool allowSwitch = true;     // Gawing false sa tutorial kung kailangan

    [Header("UI")]
    public TextMeshProUGUI viewLabel;
    public string firstPersonText = "VIEW: 1ST PERSON  [V]";
    public string thirdPersonText = "VIEW: 3RD PERSON  [V]";

    [Header("Optional")]
    public GameObject[] hideInFirstPerson;   // Mga bagay na makikita lang sa 3rd person

    private bool isFirstPerson = true;
    private Vector3 firstPersonLocalPos;
    private Quaternion firstPersonLocalRot;
    private Quaternion thirdPersonLocalRot;

    void Start()
    {
        if (cameraTransform == null) cameraTransform = Camera.main.transform;

        // Ang kasalukuyang pwesto ng camera ang 1st person view
        firstPersonLocalPos = cameraTransform.localPosition;
        firstPersonLocalRot = cameraTransform.localRotation;
        thirdPersonLocalRot = firstPersonLocalRot * Quaternion.Euler(thirdPersonRotation);

        UpdateUI();
    }

    void Update()
    {
        if (allowSwitch && Input.GetKeyDown(switchKey))
        {
            isFirstPerson = !isFirstPerson;
            UpdateUI();
        }
    }

    void LateUpdate()
    {
        if (cameraTransform == null) return;

        Vector3 targetPos = isFirstPerson ? firstPersonLocalPos : firstPersonLocalPos + thirdPersonOffset;
        Quaternion targetRot = isFirstPerson ? firstPersonLocalRot : thirdPersonLocalRot;

        float t = 1f - Mathf.Exp(-transitionSpeed * Time.deltaTime);
        cameraTransform.localPosition = Vector3.Lerp(cameraTransform.localPosition, targetPos, t);
        cameraTransform.localRotation = Quaternion.Slerp(cameraTransform.localRotation, targetRot, t);
    }

    void UpdateUI()
    {
        if (viewLabel != null)
            viewLabel.text = isFirstPerson ? firstPersonText : thirdPersonText;

        foreach (GameObject obj in hideInFirstPerson)
        {
            if (obj != null) obj.SetActive(!isFirstPerson);
        }
    }
}