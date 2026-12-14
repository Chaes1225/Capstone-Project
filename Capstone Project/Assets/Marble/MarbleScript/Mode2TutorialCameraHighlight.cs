using System.Reflection;
using UnityEngine;
using UnityEngine.UI;

public class Mode2TutorialCameraHighlight : MonoBehaviour
{
    [Header("References")]
    public Camera targetCamera;
    public GameObject mode2TutorialPanel;
    public RectTransform highlightRect;

    [Header("The Three Holes (In Order)")]
    public Transform hole1;
    public Transform hole2;
    public Transform hole3;

    [Header("Top-Down Camera Framing")]
    [Tooltip("Height above the three holes when viewing from the top.")]
    public float topDownHeight = 4.2f;

    [Tooltip("Camera movement smoothness.")]
    public float cameraMoveSpeed = 6f;

    [Tooltip("Extra screen-pixel padding around the three holes for the highlight.")]
    public Vector2 highlightPadding = new Vector2(90f, 90f);

    [Tooltip("Minimum width/height of the highlight in UI pixels.")]
    public Vector2 minHighlightSize = new Vector2(180f, 180f);

    [Header("Step Detection")]
    [Tooltip("Only move camera above the 3 holes on Tutorial Step 1.")]
    public bool onlyOnStep1 = true;

    private bool _isFramingHoles;
    private Vector3 _savedCamPos;
    private Quaternion _savedCamRot;
    private bool _hasSavedCamTransform;

    private void Awake()
    {
        if (targetCamera == null)
        {
            targetCamera = Camera.main;
        }
    }

    private void LateUpdate()
    {
        if (targetCamera == null || hole1 == null || hole2 == null || hole3 == null)
        {
            return;
        }

        bool shouldFrame = IsTutorialStep1Active();

        if (shouldFrame)
        {
            if (!_isFramingHoles)
            {
                _savedCamPos = targetCamera.transform.position;
                _savedCamRot = targetCamera.transform.rotation;
                _hasSavedCamTransform = true;
                _isFramingHoles = true;
            }

            MoveCameraAboveThreeHoles();
            UpdateHighlightOverThreeHoles();
        }
        else if (_isFramingHoles)
        {
            _isFramingHoles = false;
            if (_hasSavedCamTransform)
            {
                targetCamera.transform.SetPositionAndRotation(_savedCamPos, _savedCamRot);
                _hasSavedCamTransform = false;
            }
        }
    }

    private bool IsTutorialStep1Active()
    {
        if (mode2TutorialPanel == null || !mode2TutorialPanel.activeInHierarchy)
        {
            return false;
        }

        if (!onlyOnStep1)
        {
            return true;
        }

        // Check tutorial title/body text so we only override camera on Step (1/3)
        string combinedText = GetAllTextInChildren(mode2TutorialPanel);
        if (string.IsNullOrEmpty(combinedText))
        {
            return true;
        }

        return combinedText.Contains("(1/3)") || combinedText.Contains("Target Hole Sequence");
    }

    private void MoveCameraAboveThreeHoles()
    {
        Vector3 center = (hole1.position + hole2.position + hole3.position) / 3f;
        Vector3 desiredPos = center + Vector3.up * topDownHeight;

        // Align camera 'up' along the line from Hole 1 to Hole 3 so the 3 circles sit neatly horizontal/vertical
        Vector3 holeAxis = hole3.position - hole1.position;
        holeAxis.y = 0f;
        Vector3 screenUp = holeAxis.sqrMagnitude > 0.001f ? Vector3.Cross(Vector3.up, holeAxis.normalized) : Vector3.forward;
        if (screenUp.sqrMagnitude < 0.001f)
        {
            screenUp = Vector3.forward;
        }

        Quaternion desiredRot = Quaternion.LookRotation(Vector3.down, screenUp.normalized);

        float t = 1f - Mathf.Exp(-cameraMoveSpeed * Time.deltaTime);
        targetCamera.transform.position = Vector3.Lerp(targetCamera.transform.position, desiredPos, t);
        targetCamera.transform.rotation = Quaternion.Slerp(targetCamera.transform.rotation, desiredRot, t);
    }

    private void UpdateHighlightOverThreeHoles()
    {
        if (highlightRect == null)
        {
            return;
        }

        if (!highlightRect.gameObject.activeSelf)
        {
            highlightRect.gameObject.SetActive(true);
        }

        Vector3 s1 = targetCamera.WorldToScreenPoint(hole1.position);
        Vector3 s2 = targetCamera.WorldToScreenPoint(hole2.position);
        Vector3 s3 = targetCamera.WorldToScreenPoint(hole3.position);

        float minX = Mathf.Min(s1.x, Mathf.Min(s2.x, s3.x));
        float maxX = Mathf.Max(s1.x, Mathf.Max(s2.x, s3.x));
        float minY = Mathf.Min(s1.y, Mathf.Min(s2.y, s3.y));
        float maxY = Mathf.Max(s1.y, Mathf.Max(s2.y, s3.y));

        Vector2 screenCenter = new Vector2((minX + maxX) * 0.5f, (minY + maxY) * 0.5f);
        float width = Mathf.Max(minHighlightSize.x, (maxX - minX) + highlightPadding.x);
        float height = Mathf.Max(minHighlightSize.y, (maxY - minY) + highlightPadding.y);

        RectTransform parentRect = highlightRect.parent as RectTransform;
        Canvas rootCanvas = highlightRect.GetComponentInParent<Canvas>();
        Camera uiCam = (rootCanvas != null && rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay)
            ? rootCanvas.worldCamera
            : null;

        if (parentRect != null &&
            RectTransformUtility.ScreenPointToLocalPointInRectangle(parentRect, screenCenter, uiCam, out Vector2 localPoint))
        {
            highlightRect.anchoredPosition = localPoint;
            highlightRect.sizeDelta = new Vector2(width, height);
        }
    }

    private string GetAllTextInChildren(GameObject root)
    {
        string result = string.Empty;

        Text[] uiTexts = root.GetComponentsInChildren<Text>(true);
        for (int i = 0; i < uiTexts.Length; i++)
        {
            if (uiTexts[i] != null && !string.IsNullOrEmpty(uiTexts[i].text))
            {
                result += uiTexts[i].text + " ";
            }
        }

        Component[] components = root.GetComponentsInChildren<Component>(true);
        for (int i = 0; i < components.Length; i++)
        {
            Component c = components[i];
            if (c == null) continue;

            string typeName = c.GetType().Name;
            if (typeName.Contains("TMP_Text") || typeName.Contains("TextMeshPro"))
            {
                PropertyInfo prop = c.GetType().GetProperty("text");
                if (prop != null)
                {
                    string val = prop.GetValue(c, null) as string;
                    if (!string.IsNullOrEmpty(val))
                    {
                        result += val + " ";
                    }
                }
            }
        }

        return result;
    }
}