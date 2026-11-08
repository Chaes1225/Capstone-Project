using UnityEngine;
using UnityEngine.EventSystems;
using TMPro;

public class MenuButtonHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    public TMP_Text label;
    public Color normalColor = Color.white;
    public Color hoverColor = new Color(1f, 0.85f, 0.2f);
    public float slideDistance = 20f;   // gaano kalayo ang slide pakanan
    public float hoverScale = 1.1f;
    public float speed = 12f;

    RectTransform rect;
    Vector2 originalPos;
    Vector3 originalScale;
    Vector2 targetPos;
    Vector3 targetScale;

    void Start()
    {
        if (label == null) label = GetComponentInChildren<TMP_Text>();
        rect = GetComponent<RectTransform>();
        originalPos = rect.anchoredPosition;
        originalScale = rect.localScale;
        targetPos = originalPos;
        targetScale = originalScale;
        label.color = normalColor;
    }

    void Update()
    {
        rect.anchoredPosition = Vector2.Lerp(rect.anchoredPosition, targetPos, speed * Time.unscaledDeltaTime);
        rect.localScale = Vector3.Lerp(rect.localScale, targetScale, speed * Time.unscaledDeltaTime);
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        label.color = hoverColor;
        targetPos = originalPos + new Vector2(slideDistance, 0f);
        targetScale = originalScale * hoverScale;
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        label.color = normalColor;
        targetPos = originalPos;
        targetScale = originalScale;
    }
}