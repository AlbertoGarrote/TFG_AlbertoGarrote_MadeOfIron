using UnityEngine;
using UnityEngine.UI;

public class UnitHealthBar : MonoBehaviour
{
    [Header("Dimensiones y Posición")]
    public Vector2 barSize = new Vector2(0.65f, 0.08f);
    public float heightOffset = 1.65f;
    public Vector3 fixedRotationEuler = new Vector3(30f, 0f, 0f);
    public bool hideWhenFull = true;

    [Header("Colores")]
    public Color backgroundColor = new Color(0.1f, 0.1f, 0.1f, 0.8f);
    public Color highHealthColor = new Color(0.2f, 0.85f, 0.35f, 1f);
    public Color midHealthColor = new Color(0.95f, 0.75f, 0.15f, 1f);
    public Color lowHealthColor = new Color(0.9f, 0.2f, 0.2f, 1f);

    private UnitController unit;
    private Canvas worldCanvas;
    private RectTransform canvasRect;
    private Image fillImage;
    private static Sprite fallbackWhiteSprite;

    private void Awake()
    {
        unit = GetComponent<UnitController>();
        if (unit == null)
        {
            unit = GetComponentInParent<UnitController>();
        }

        CreateHealthBarUI();
    }

    private static Sprite GetFallbackWhiteSprite()
    {
        if (fallbackWhiteSprite != null) return fallbackWhiteSprite;

        Texture2D tex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
        tex.SetPixel(0, 0, Color.white);
        tex.Apply();
        tex.hideFlags = HideFlags.HideAndDontSave;

        fallbackWhiteSprite = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 100f);
        fallbackWhiteSprite.hideFlags = HideFlags.HideAndDontSave;
        return fallbackWhiteSprite;
    }

    private void CreateHealthBarUI()
    {
        Transform existing = transform.Find("UnitHealthCanvas");
        if (existing != null)
        {
            worldCanvas = existing.GetComponent<Canvas>();
            canvasRect = existing.GetComponent<RectTransform>();
            fillImage = existing.Find("Background/Fill")?.GetComponent<Image>();
            existing.localRotation = Quaternion.Euler(fixedRotationEuler);
            return;
        }

        Sprite whiteSprite = GetFallbackWhiteSprite();

        GameObject canvasObj = new GameObject("UnitHealthCanvas");
        canvasObj.transform.SetParent(transform, false);
        canvasObj.transform.localPosition = new Vector3(0f, heightOffset, 0f);
        canvasObj.transform.localRotation = Quaternion.Euler(fixedRotationEuler);

        worldCanvas = canvasObj.AddComponent<Canvas>();
        worldCanvas.renderMode = RenderMode.WorldSpace;
        worldCanvas.sortingOrder = 20;

        canvasRect = canvasObj.GetComponent<RectTransform>();
        canvasRect.sizeDelta = barSize;
        canvasObj.transform.localScale = Vector3.one;

        // Fondo
        GameObject bgObj = new GameObject("Background");
        bgObj.transform.SetParent(canvasObj.transform, false);
        Image bgImage = bgObj.AddComponent<Image>();
        bgImage.sprite = whiteSprite;
        bgImage.color = backgroundColor;

        RectTransform bgRect = bgObj.GetComponent<RectTransform>();
        bgRect.anchorMin = Vector2.zero;
        bgRect.anchorMax = Vector2.one;
        bgRect.offsetMin = Vector2.zero;
        bgRect.offsetMax = Vector2.zero;

        // Relleno
        GameObject fillObj = new GameObject("Fill");
        fillObj.transform.SetParent(bgObj.transform, false);
        fillImage = fillObj.AddComponent<Image>();
        fillImage.sprite = whiteSprite;
        fillImage.color = highHealthColor;
        fillImage.type = Image.Type.Filled;
        fillImage.fillMethod = Image.FillMethod.Horizontal;
        fillImage.fillOrigin = (int)Image.OriginHorizontal.Left;
        fillImage.fillAmount = 1f;

        RectTransform fillRect = fillObj.GetComponent<RectTransform>();
        fillRect.anchorMin = Vector2.zero;
        fillRect.anchorMax = Vector2.one;
        fillRect.offsetMin = new Vector2(0.01f, 0.01f);
        fillRect.offsetMax = new Vector2(-0.01f, -0.01f);

        if (hideWhenFull)
        {
            canvasObj.SetActive(false);
        }
    }

    private void LateUpdate()
    {
        if (unit == null || worldCanvas == null || fillImage == null) return;

        if (canvasRect != null && canvasRect.sizeDelta != barSize)
        {
            canvasRect.sizeDelta = barSize;
        }

        float maxHp = Mathf.Max(1f, unit.MaxHealth);
        float ratio = Mathf.Clamp01(unit.CurrentHealth / maxHp);

        if (hideWhenFull)
        {
            bool shouldShow = ratio < 0.999f && unit.CurrentHealth > 0f;
            if (worldCanvas.gameObject.activeSelf != shouldShow)
            {
                worldCanvas.gameObject.SetActive(shouldShow);
            }
            if (!shouldShow) return;
        }

        worldCanvas.transform.localPosition = new Vector3(0f, heightOffset, 0f);
        worldCanvas.transform.localRotation = Quaternion.Euler(fixedRotationEuler);
        fillImage.fillAmount = ratio;

        if (ratio > 0.5f)
            fillImage.color = highHealthColor;
        else if (ratio > 0.25f)
            fillImage.color = midHealthColor;
        else
            fillImage.color = lowHealthColor;
    }
}