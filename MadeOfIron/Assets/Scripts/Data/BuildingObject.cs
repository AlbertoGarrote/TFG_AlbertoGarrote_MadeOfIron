using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using static BuildingItemSO;

public class BuildingObject : MonoBehaviour
{
    [Header("Información del Edificio")]
    public BuildingItemSO buildingData;

    // Guardamos las coordenadas exactas de la grilla
    public int gridX { get; private set; }
    public int gridZ { get; private set; }

    private Canvas worldCanvas;
    private TextMeshProUGUI infoText;

    private Renderer[] renderers;
    private readonly Dictionary<Renderer, Material[]> originalMaterials = new Dictionary<Renderer, Material[]>();
    private readonly Dictionary<Renderer, Color[]> originalColors = new Dictionary<Renderer, Color[]>();

    public void Initialize(BuildingItemSO data, int startX, int startZ)
    {
        buildingData = data;
        gridX = startX;
        gridZ = startZ;

        // 1. Asignar capa "Building" automáticamente a todo el árbol del edificio
        int buildingLayerIndex = LayerMask.NameToLayer("Building");
        if (buildingLayerIndex != -1)
        {
            Transform[] allTransforms = GetComponentsInChildren<Transform>(true);
            foreach (Transform t in allTransforms)
            {
                t.gameObject.layer = buildingLayerIndex;
            }
        }

        // 2. COMPROBAR SI ESTAMOS EN LA ESCENA DE ATAQUE
        string escenaActual = SceneManager.GetActiveScene().name;

        // CAMBIA "Attack" aquí abajo por el nombre exacto de tu escena de batalla si es diferente
        bool esEscenaDeAtaque = escenaActual.Contains("Attack") || escenaActual.Contains("Battle");

        if (esEscenaDeAtaque)
        {
            ConfigurarFisicasYCombateParaBatalla();
        }

        // 3. Cachear materiales y colores originales antes de tocar nada
        CacheOriginalVisuals();

        if (data != null && data.generaRecursos && GetComponent<ResourceGeneratorBuilding>() == null)
        {
            gameObject.AddComponent<ResourceGeneratorBuilding>();
        }

        CreateWorldTextUI();
    }

    private void CacheOriginalVisuals()
    {
        originalMaterials.Clear();
        originalColors.Clear();

        renderers = GetComponentsInChildren<Renderer>(true);

        foreach (Renderer rend in renderers)
        {
            if (rend == null) continue;

            Material[] sharedMats = rend.sharedMaterials;
            // Guardamos una copia del array de referencias de materiales
            Material[] matsCopy = new Material[sharedMats.Length];
            Color[] colsCopy = new Color[sharedMats.Length];

            for (int i = 0; i < sharedMats.Length; i++)
            {
                matsCopy[i] = sharedMats[i];
                colsCopy[i] = Color.white;

                if (sharedMats[i] != null)
                {
                    if (sharedMats[i].HasProperty("_BaseColor"))
                        colsCopy[i] = sharedMats[i].GetColor("_BaseColor");
                    else if (sharedMats[i].HasProperty("_Color"))
                        colsCopy[i] = sharedMats[i].color;
                }
            }

            originalMaterials[rend] = matsCopy;
            originalColors[rend] = colsCopy;
        }
    }

    private void ConfigurarFisicasYCombateParaBatalla()
    {
        if (buildingData == null) return;

        float cellSize = GridPlacementManager.Instance != null ? GridPlacementManager.Instance.cellSize : 1f;
        float totalWidth = buildingData.width * cellSize;
        float totalLength = buildingData.length * cellSize;

        // A) Asegurar que el edificio tiene un BoxCollider en el padre que cubre toda su huella
        BoxCollider boxCol = GetComponent<BoxCollider>();
        if (boxCol == null)
        {
            boxCol = gameObject.AddComponent<BoxCollider>();
        }

        if (buildingData.prefab == null)
        {
            float centerX = (gridX * cellSize) + (totalWidth / 2f);
            float centerZ = (gridZ * cellSize) + (totalLength / 2f);
            boxCol.center = new Vector3(centerX, 0.5f, centerZ);
        }
        else
        {
            boxCol.center = new Vector3(0f, 1f, 0f);
        }
        boxCol.size = new Vector3(totalWidth * 0.98f, 2f, totalLength * 0.98f);

        // B) Configurar NavMeshObstacle con Carve = true para que las tropas lo rodeen
        NavMeshObstacle obstacle = GetComponent<NavMeshObstacle>();
        if (obstacle == null)
        {
            obstacle = gameObject.AddComponent<NavMeshObstacle>();
        }
        obstacle.shape = NavMeshObstacleShape.Box;
        obstacle.center = boxCol.center;
        obstacle.size = boxCol.size;
        obstacle.carving = true;

        // C) Añadir componente de salud
        BuildingHealth health = GetComponent<BuildingHealth>();
        if (health == null)
        {
            health = gameObject.AddComponent<BuildingHealth>();
        }
        health.InitializeHealth(buildingData.maxHealth);

        // D) Añadir la barra de vida visual automática
        BuildingHealthBar healthBar = GetComponent<BuildingHealthBar>();
        if (healthBar == null)
        {
            gameObject.AddComponent<BuildingHealthBar>();
        }

        // E) Añadir componente de torreta según el tipo configurado en BuildingItemSO
        AgregarTorretaDeDefensa();
    }

    private void AgregarTorretaDeDefensa()
    {
        if (buildingData == null || buildingData.turretType == TurretType.None) return;
        if (GetComponent<DefenseTurret>() != null) return;

        DefenseTurret turret = null;
        switch (buildingData.turretType)
        {
            case TurretType.Centinela:
                turret = gameObject.AddComponent<TorretaCentinelaTurret>();
                break;
            case TurretType.MorteroChatarra:
                turret = gameObject.AddComponent<MorteroChatarraTurret>();
                break;
            case TurretType.BobinaArco:
                turret = gameObject.AddComponent<BobinaArcoTurret>();
                break;
            case TurretType.CanonRailgun:
                turret = gameObject.AddComponent<CanonRailgunTurret>();
                break;
        }

        if (turret != null)
        {
            turret.InitializeFromData(buildingData);
        }
    }

    private void CreateWorldTextUI()
    {
        // Evitar duplicar el Canvas si ya existe
        Transform existingCanvas = transform.Find("BuildingUI");
        if (existingCanvas != null)
        {
            worldCanvas = existingCanvas.GetComponent<Canvas>();
            infoText = existingCanvas.GetComponentInChildren<TextMeshProUGUI>();
            PositionCanvasAboveBuilding();
            existingCanvas.gameObject.SetActive(false);
            return;
        }

        // 1. Crear el objeto Canvas
        GameObject canvasObj = new GameObject("BuildingUI");
        canvasObj.transform.SetParent(transform);

        worldCanvas = canvasObj.AddComponent<Canvas>();
        worldCanvas.renderMode = RenderMode.WorldSpace;

        // Ajustar el tamaño y escala para World Space
        RectTransform canvasRect = canvasObj.GetComponent<RectTransform>();
        canvasRect.sizeDelta = new Vector2(5f, 2f);
        canvasObj.transform.localScale = Vector3.one;

        // 2. Posicionar el Canvas exactamente encima del centro geométrico del edificio
        PositionCanvasAboveBuilding();

        // 3. Crear el componente de Texto
        GameObject textObj = new GameObject("InfoText");
        textObj.transform.SetParent(canvasObj.transform, false);

        infoText = textObj.AddComponent<TextMeshProUGUI>();

        if (infoText.font == null)
        {
            infoText.font = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
        }

        infoText.alignment = TextAlignmentOptions.Center;
        infoText.fontSize = 0.5f;
        infoText.color = Color.yellow;
        infoText.rectTransform.sizeDelta = new Vector2(5f, 2f);

        string nameText = buildingData != null ? buildingData.buildingName : "Edificio";
        int w = buildingData != null ? buildingData.width : 1;
        int l = buildingData != null ? buildingData.length : 1;

        infoText.text = $"<b>{nameText}</b>\nOcupa: {w}x{l}";

        // Ocultar al inicio
        canvasObj.SetActive(false);
    }

    private void PositionCanvasAboveBuilding()
    {
        if (worldCanvas == null) return;

        Bounds combinedBounds = new Bounds(transform.position, Vector3.zero);
        bool hasBounds = false;

        if (renderers != null)
        {
            foreach (Renderer rend in renderers)
            {
                if (rend != null && rend.transform != worldCanvas.transform && !rend.transform.IsChildOf(worldCanvas.transform))
                {
                    if (!hasBounds)
                    {
                        combinedBounds = rend.bounds;
                        hasBounds = true;
                    }
                    else
                    {
                        combinedBounds.Encapsulate(rend.bounds);
                    }
                }
            }
        }

        Vector3 topCenter = hasBounds
            ? new Vector3(combinedBounds.center.x, combinedBounds.max.y + 0.8f, combinedBounds.center.z)
            : transform.position + new Vector3(0, 2.5f, 0);

        worldCanvas.transform.position = topCenter;
    }

    public void SetSelected(bool isSelected, Material highlightMaterial = null)
    {
        if (worldCanvas != null)
        {
            worldCanvas.gameObject.SetActive(isSelected);

            if (isSelected)
            {
                PositionCanvasAboveBuilding();

                if (Camera.main != null)
                {
                    worldCanvas.transform.rotation = Quaternion.LookRotation(worldCanvas.transform.position - Camera.main.transform.position);
                }
            }
        }

        if (renderers == null || renderers.Length == 0)
        {
            CacheOriginalVisuals();
        }

        foreach (Renderer rend in renderers)
        {
            if (rend == null) continue;
            if (!originalMaterials.TryGetValue(rend, out Material[] baseMats)) continue;

            if (isSelected)
            {
                if (highlightMaterial != null)
                {
                    Material[] selectedMats = new Material[baseMats.Length];
                    for (int i = 0; i < selectedMats.Length; i++)
                    {
                        selectedMats[i] = highlightMaterial;
                    }
                    rend.sharedMaterials = selectedMats;
                }
                else
                {
                    // Si no hay material de resaltado, teñimos temporalmente sin perder la textura
                    Material[] tintedMats = new Material[baseMats.Length];
                    for (int i = 0; i < baseMats.Length; i++)
                    {
                        if (baseMats[i] == null) continue;
                        Material tempMat = new Material(baseMats[i]);
                        if (tempMat.HasProperty("_BaseColor"))
                            tempMat.SetColor("_BaseColor", Color.magenta);
                        else if (tempMat.HasProperty("_Color"))
                            tempMat.color = Color.magenta;
                        tintedMats[i] = tempMat;
                    }
                    rend.sharedMaterials = tintedMats;
                }
            }
            else
            {
                // Restaurar exactamente los materiales originales y sus colores base
                rend.sharedMaterials = baseMats;

                for (int i = 0; i < baseMats.Length; i++)
                {
                    if (baseMats[i] == null) continue;
                    Color baseColor = originalColors.ContainsKey(rend) && i < originalColors[rend].Length
                        ? originalColors[rend][i]
                        : Color.white;

                    if (baseMats[i].HasProperty("_BaseColor"))
                        baseMats[i].SetColor("_BaseColor", baseColor);
                    else if (baseMats[i].HasProperty("_Color"))
                        baseMats[i].color = baseColor;
                }
            }
        }
    }
}