using System.Collections;
using UnityEngine;
using TMPro;

public class NPCTopicLabel : MonoBehaviour
{
    [Header("Floating Label (Sa Taas ng NPC)")]
    public GameObject floatingLabelCanvas;
    public TextMeshProUGUI floatingText;
    public string topicTitle = "Trajectory and Friction";

    [Header("Opacity Transition (Pag Lumapit)")]
    [Range(0f, 1f)] public float normalOpacity = 1f;
    [Range(0f, 1f)] public float nearOpacity = 0.2f; // Bumababa sa 20% opacity pag malapit
    public float fadeSpeed = 4f;

    [Header("Floating Effect")]
    public float floatSpeed = 2f;
    public float floatAmount = 0.1f;

    [Header("Topic Panel & Typewriter Effect")]
    public GameObject topicDescriptionPanel;
    public TextMeshProUGUI topicDescriptionText;
    public float typingSpeed = 0.02f; // Mas maliit na number = mas mabilis mag-type

    [TextArea(4, 10)]
    public string topicParagraph = "";

    private Transform cam;
    private Vector3 initialLocalPos;
    private CanvasGroup labelCanvasGroup;
    private float targetOpacity;
    private Coroutine typingCoroutine;

    void Start()
    {
        if (Camera.main != null)
            cam = Camera.main.transform;

        if (floatingLabelCanvas != null)
        {
            initialLocalPos = floatingLabelCanvas.transform.localPosition;
            floatingLabelCanvas.SetActive(true);

            // Kusang kukuha o magdadagdag ng CanvasGroup para sa opacity control
            labelCanvasGroup = floatingLabelCanvas.GetComponent<CanvasGroup>();
            if (labelCanvasGroup == null)
                labelCanvasGroup = floatingLabelCanvas.AddComponent<CanvasGroup>();

            labelCanvasGroup.alpha = normalOpacity;
            targetOpacity = normalOpacity;
        }

        if (floatingText != null && !string.IsNullOrWhiteSpace(topicTitle))
            floatingText.text = topicTitle;

        if (topicDescriptionPanel != null)
            topicDescriptionPanel.SetActive(false);
    }

    void LateUpdate()
    {
        if (floatingLabelCanvas != null && floatingLabelCanvas.activeSelf)
        {
            // Smooth opacity transition
            if (labelCanvasGroup != null)
            {
                labelCanvasGroup.alpha = Mathf.MoveTowards(
                    labelCanvasGroup.alpha,
                    targetOpacity,
                    fadeSpeed * Time.deltaTime
                );
            }

            // Laging nakaharap sa camera
            if (cam != null)
            {
                floatingLabelCanvas.transform.LookAt(
                    floatingLabelCanvas.transform.position + cam.forward
                );
            }

            // Banayad na taas-baba animation
            float newY = initialLocalPos.y + Mathf.Sin(Time.time * floatSpeed) * floatAmount;
            floatingLabelCanvas.transform.localPosition = new Vector3(
                initialLocalPos.x, newY, initialLocalPos.z
            );
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Player"))
        {
            // Bawasan lang ang opacity ng floating banner imbes na itago nang biglaan
            targetOpacity = nearOpacity;

            if (topicDescriptionPanel != null)
            {
                topicDescriptionPanel.SetActive(true);

                if (topicDescriptionText != null)
                {
                    if (typingCoroutine != null)
                        StopCoroutine(typingCoroutine);

                    string textToType = string.IsNullOrWhiteSpace(topicParagraph)
                        ? topicDescriptionText.text
                        : topicParagraph;

                    typingCoroutine = StartCoroutine(TypeText(textToType));
                }
            }
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (other.CompareTag("Player"))
        {
            // Ibalik sa 100% opacity pag lumayo
            targetOpacity = normalOpacity;

            if (typingCoroutine != null)
            {
                StopCoroutine(typingCoroutine);
                typingCoroutine = null;
            }

            if (topicDescriptionText != null)
                topicDescriptionText.maxVisibleCharacters = int.MaxValue;

            if (topicDescriptionPanel != null)
                topicDescriptionPanel.SetActive(false);
        }
    }

    private IEnumerator TypeText(string fullText)
    {
        topicDescriptionText.text = fullText;
        topicDescriptionText.ForceMeshUpdate();

        int totalCharacters = topicDescriptionText.textInfo.characterCount;
        topicDescriptionText.maxVisibleCharacters = 0;

        for (int i = 0; i <= totalCharacters; i++)
        {
            topicDescriptionText.maxVisibleCharacters = i;
            yield return new WaitForSeconds(typingSpeed);
        }

        typingCoroutine = null;
    }
}