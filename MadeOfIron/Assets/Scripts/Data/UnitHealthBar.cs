using UnityEngine;
using UnityEngine.UI;

public class UnitHealthBar : MonoBehaviour
{
    [Header("Dimensiones y Posición")]
    public Vector2 barSize = new Vector2(1.1f, 0.14f);
    public float heightOffset = 1.9f;
    public bool hideWhenFull = true;

    [Header("Colores")]
    public Color backgroundColor = new Color(0.1f, 0.1f, 0.1f, 0.8f);
    public Color highHealthColor = new Color(0.2f, 0.85f, 0.35f, 1f);
    public Color midHealthColor = new Color(0.95f, 0.75f, 0.15f, 1f);
    public Color lowHealthColor = new Color(0.9f, 0.2f, 0.2f, 1f);

    private UnitController unit;
    private Canvas worldCanvas;
    private Image fillImage;
    private Transform cameraTransform;

    private void Awake()
    {
        unit = GetComponent<UnitController>();
        if (Camera.main != null)
        {
            cameraTransform = Camera.main.transform;
        }
        CreateHealthBarUI();
    }

    private void CreateHealthBarUI()
    {
        if (transform.Find("UnitHealthCanvas") != null) return;

        GameObject canvasObj = new GameObject("UnitHealthCanvas");
        canvasObj.transform.SetParent(transform, false);
        canvasObj.transform.localPosition = new Vector3(0f, heightOffset, 0f);

        worldCanvas = canvasObj.AddComponent<Canvas>();
        worldCanvas.renderMode = RenderMode.WorldSpace;

        RectTransform canvasRect = canvasObj.GetComponent<RectTransform>();
        canvasRect.sizeDelta = barSize;
        canvasObj.transform.localScale = Vector3.one;

        // Fondo
        GameObject bgObj = new GameObject("Background");
        bgObj.transform.SetParent(canvasObj.transform, false);
        Image bgImage = bgObj.AddComponent<Image>();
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
        fillImage.color = highHealthColor;
        fillImage.type = Image.Type.Filled;
        fillImage.fillMethod = Image.FillMethod.Horizontal;
        fillImage.fillOrigin = (int)Image.OriginHorizontal.Left;
        fillImage.fillAmount = 1f;

        RectTransform fillRect = fillObj.GetComponent<RectTransform>();
        fillRect.anchorMin = Vector2.zero;
        fillRect.anchorMax = Vector2.one;
        fillRect.offsetMin = new Vector2(0.02f, 0.02f);
        fillRect.offsetMax = new Vector2(-0.02f, -0.02f);

        if (hideWhenFull)
        {
            canvasObj.SetActive(false);
        }
    }

    private void LateUpdate()
    {
        if (unit == null || worldCanvas == null || fillImage == null) return;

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

        fillImage.fillAmount = ratio;

        if (ratio > 0.5f)
            fillImage.color = highHealthColor;
        else if (ratio > 0.25f)
            fillImage.color = midHealthColor;
        else
            fillImage.color = lowHealthColor;

        if (cameraTransform == null && Camera.main != null)
        {
            cameraTransform = Camera.main.transform;
        }

        if (cameraTransform != null)
        {
            worldCanvas.transform.rotation = Quaternion.LookRotation(
                worldCanvas.transform.position - cameraTransform.position
            );
        }
    }
}