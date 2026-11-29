using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(RectTransform))]
public class TutorialUIHighlighter : MonoBehaviour
{
    [Header("Target UI na Iha-highlight")]
    [Tooltip("I-drag dito ang UI box na ituturo (hal. TsinelasInventory o WindUIPanel). Pwede ring i-set via code.")]
    public RectTransform currentTarget;

    [Header("Highlight Border Images")]
    public Image innerBorderImage;
    public Image outerRippleImage;

    [Header("Glow & Ripple Animation Settings")]
    public Color glowColor = new Color(1f, 0.85f, 0.1f, 1f);
    [Tooltip("Layo ng yellow frame mula sa gilid ng target UI box (in pixels).")]
    public float padding = 10f;
    [Tooltip("Bilis ng pag-pulse / ripple palabas.")]
    public float pulseSpeed = 1.35f;
    [Tooltip("Gaano kalayo lalawak ang outer ripple border bago mag-fade out (in pixels).")]
    public float rippleExpandPixels = 18f;

    private RectTransform rectTransform;
    private RectTransform innerRect;
    private RectTransform outerRect;
    private Sprite fallbackBorderSprite;

    void Awake()
    {
        rectTransform = GetComponent<RectTransform>();
        rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
        rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        rectTransform.pivot = new Vector2(0.5f, 0.5f);

        SetupBorderImage(innerBorderImage, out innerRect);
        SetupBorderImage(outerRippleImage, out outerRect);
    }

    void SetupBorderImage(Image img, out RectTransform rt)
    {
        rt = null;
        if (img == null) return;

        rt = img.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = Vector2.zero;

        // Kung wala pang naka-assign na outline sprite, gagawa ng malinis na 9-slice border kusa
        if (img.sprite == null)
        {
            if (fallbackBorderSprite == null)
                fallbackBorderSprite = CreateHollowBorderSprite(64, 4);

            img.sprite = fallbackBorderSprite;
        }

        img.type = Image.Type.Sliced;
        img.raycastTarget = false; // Para hindi humarang sa clicks ng inventory/buttons
    }

    void LateUpdate()
    {
        if (currentTarget == null || !currentTarget.gameObject.activeInHierarchy)
        {
            SetVisualsActive(false);
            return;
        }

        SetVisualsActive(true);

        // I-center at ipantay ang sukat sa target UI box
        Vector3[] corners = new Vector3[4];
        currentTarget.GetWorldCorners(corners);
        rectTransform.position = (corners[0] + corners[2]) * 0.5f;
        rectTransform.rotation = currentTarget.rotation;

        float scaleRatio = 1f;
        if (rectTransform.parent != null && rectTransform.parent.lossyScale.x > 0.0001f)
            scaleRatio = currentTarget.lossyScale.x / rectTransform.parent.lossyScale.x;

        Vector2 baseSize = (currentTarget.rect.size * scaleRatio) + new Vector2(padding * 2f, padding * 2f);
        rectTransform.sizeDelta = baseSize;

        // 1. Inner Border: subtle breathing glow
        if (innerBorderImage != null && innerRect != null)
        {
            innerRect.sizeDelta = baseSize;
            float breath = (Mathf.Sin(Time.unscaledTime * pulseSpeed * Mathf.PI * 2f) + 1f) * 0.5f;
            Color innerCol = glowColor;
            innerCol.a = Mathf.Lerp(0.75f, 1f, breath);
            innerBorderImage.color = innerCol;
        }

        // 2. Outer Ripple Border: lumalawak nang pantay sa 4 na gilid habang nagfe-fade out
        if (outerRippleImage != null && outerRect != null)
        {
            float cycle = (Time.unscaledTime * pulseSpeed) % 1f;
            float eased = 1f - Mathf.Pow(1f - cycle, 2f);

            outerRect.sizeDelta = baseSize + Vector2.one * (eased * rippleExpandPixels * 2f);

            Color outerCol = glowColor;
            outerCol.a = Mathf.Lerp(0.75f, 0f, cycle);
            outerRippleImage.color = outerCol;
        }
    }

    // Tawagin ito sa SoloInGameTutorial para ituro ang isang UI element
    public void HighlightTarget(RectTransform target)
    {
        currentTarget = target;
        gameObject.SetActive(target != null);
        if (target != null) transform.SetAsLastSibling();
    }

    // Tawagin ito kapag tapos na ang step o itatago na ang highlight
    public void ClearHighlight()
    {
        currentTarget = null;
        SetVisualsActive(false);
    }

    void SetVisualsActive(bool active)
    {
        if (innerBorderImage != null && innerBorderImage.enabled != active)
            innerBorderImage.enabled = active;

        if (outerRippleImage != null && outerRippleImage.enabled != active)
            outerRippleImage.enabled = active;
    }

    // Procedural hollow border sprite (9-slice) para gumana agad kahit walang PNG asset
    Sprite CreateHollowBorderSprite(int size, int thickness)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                bool isEdge = x < thickness || x >= size - thickness || y < thickness || y >= size - thickness;
                tex.SetPixel(x, y, isEdge ? Color.white : Color.clear);
            }
        }

        tex.Apply();
        Vector4 borders = new Vector4(thickness + 2, thickness + 2, thickness + 2, thickness + 2);
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, borders);
    }
}