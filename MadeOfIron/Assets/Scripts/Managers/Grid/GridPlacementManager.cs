using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class GridPlacementManager : MonoBehaviour
{
    public static GridPlacementManager Instance { get; private set; }

    [Header("Configuración de Cuadrícula")]
    public float cellSize = 1.0f;
    public int gridWidth = 50;
    public int gridLength = 50;

    [Header("Capas y Selección")]
    public LayerMask groundLayer;

    [Header("Catálogo de Edificios (ScriptableObjects)")]
    public List<BuildingItemSO> buildingCatalog = new List<BuildingItemSO>();

    [Header("Materiales para la Vista Previa (Ghost)")]
    public Material validPlacementMaterial;
    public Material invalidPlacementMaterial;

    private BuildingItemSO selectedBuilding;
    private Transform gridContainer;
    private bool[,] occupiedCells;

    // Compra al colocar: unidades restantes del cupo disponible para este lote
    private int purchaseRemainingToPlace = 0;

    // Cola de edificios retirados para recolocar: buildingId -> cantidad pendiente
    private readonly Dictionary<string, int> pendingRelocations = new Dictionary<string, int>();
    private bool currentPlacementFromRelocation = false;

    public event Action OnPendingRelocationsChanged;
    public event Action<int, BuildingItemSO> OnPurchasePlacementChanged;

    // Control del Ghost/Preview
    private GameObject ghostContainer;
    private List<Renderer> ghostRenderers = new List<Renderer>();

    [Header("Zona de Spawn Restringida (No construible)")]
    public bool restrictSpawnArea = true;
    [Tooltip("Coordenada X inicial del área bloqueada")]
    public int spawnBlockStartX = 0;
    [Tooltip("Coordenada Z inicial del área bloqueada")]
    public int spawnBlockStartZ = 13;
    [Tooltip("Ancho de la zona prohibida en celdas")]
    public int spawnBlockWidth = 15;
    [Tooltip("Largo de la zona prohibida en celdas")]
    public int spawnBlockLength = 25;

    private GameObject spawnBlockVisualContainer;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        ServiceLocator.Register(this);

        GameObject containerObj = new GameObject("PlacedObjectsContainer");
        gridContainer = containerObj.transform;
        occupiedCells = new bool[gridWidth, gridLength];
        Debug.Log("[DEBUG GridPlacementManager] Awake completado y registrado en ServiceLocator.");
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            ServiceLocator.Unregister<GridPlacementManager>();
        }
    }

    void Start()
    {
        CreateDefaultMaterialsIfNeeded();

        if (restrictSpawnArea)
        {
            BloquearZonaSpawn();
            CreateSpawnBlockVisual();
        }
        Debug.Log($"[DEBUG GridPlacementManager] Start completado. Catálogo: {buildingCatalog.Count} edificios.");
    }

    public static string GetBuildingKey(BuildingItemSO buildingSO)
    {
        if (buildingSO == null) return string.Empty;
        return !string.IsNullOrEmpty(buildingSO.buildingId) ? buildingSO.buildingId : buildingSO.name;
    }

    public int GetPlacedCount(BuildingItemSO buildingSO)
    {
        if (buildingSO == null || gridContainer == null) return 0;
        string targetKey = GetBuildingKey(buildingSO);
        int count = 0;

        foreach (Transform child in gridContainer)
        {
            BuildingObject bObj = child.GetComponent<BuildingObject>();
            if (bObj != null && bObj.buildingData != null)
            {
                if (GetBuildingKey(bObj.buildingData) == targetKey)
                {
                    count++;
                }
            }
        }
        return count;
    }

    public int GetPendingRelocationCount(BuildingItemSO buildingSO)
    {
        if (buildingSO == null) return 0;
        string key = GetBuildingKey(buildingSO);
        return pendingRelocations.TryGetValue(key, out int count) ? count : 0;
    }

    public int GetTotalOwnedCount(BuildingItemSO buildingSO)
    {
        return GetPlacedCount(buildingSO) + GetPendingRelocationCount(buildingSO);
    }

    public bool IsPlacingPurchasedBatch() => purchaseRemainingToPlace > 0;
    public int GetPurchasedRemainingCount() => purchaseRemainingToPlace;

    public bool HasPendingRelocations()
    {
        foreach (var kvp in pendingRelocations)
        {
            if (kvp.Value > 0) return true;
        }
        return false;
    }

    public Dictionary<BuildingItemSO, int> GetPendingRelocationsSnapshot()
    {
        Dictionary<BuildingItemSO, int> result = new Dictionary<BuildingItemSO, int>();
        foreach (var item in buildingCatalog)
        {
            if (item == null) continue;
            int count = GetPendingRelocationCount(item);
            if (count > 0)
            {
                result[item] = count;
            }
        }
        return result;
    }

    // ==========================================
    // COMPRA AL COLOCAR
    // ==========================================

    public void BeginPurchasePlacementQueue(BuildingItemSO buildingSO, int maxQuantityToPlace)
    {
        Debug.Log($"[DEBUG GridPlacementManager] BeginPurchasePlacementQueue -> Edificio: {(buildingSO != null ? buildingSO.buildingName : "NULL")}, Cantidad: {maxQuantityToPlace}");
        if (buildingSO == null || maxQuantityToPlace <= 0)
        {
            Debug.LogWarning("[DEBUG GridPlacementManager] BeginPurchasePlacementQueue abortado: buildingSO nulo o cantidad <= 0.");
            return;
        }
        if (HasPendingRelocations())
        {
            Debug.LogWarning("[GridPlacementManager] Termina de recolocar tus edificios pendientes antes de comprar.");
            return;
        }

        selectedBuilding = buildingSO;
        purchaseRemainingToPlace = maxQuantityToPlace;
        currentPlacementFromRelocation = false;

        RebuildGhost();
        Debug.Log($"[DEBUG GridPlacementManager] Ghost creado: {(ghostContainer != null)}");
        OnPurchasePlacementChanged?.Invoke(purchaseRemainingToPlace, selectedBuilding);
    }

    private void ExitPurchasePlacementToExploration(bool saveBase)
    {
        Debug.Log($"[DEBUG GridPlacementManager] ExitPurchasePlacementToExploration(saveBase={saveBase})");
        purchaseRemainingToPlace = 0;
        selectedBuilding = null;
        DestroyGhost();
        OnPurchasePlacementChanged?.Invoke(0, null);

        if (saveBase)
        {
            var saveLoad = ServiceLocator.Get<GridSaveLoadManager>();
            if (saveLoad != null) saveLoad.GuardarBaseDelUsuario();
        }

        var gameManager = ServiceLocator.Get<GameManager>();
        if (gameManager != null)
        {
            gameManager.ChangeState(BaseState.Exploration);
        }
    }

    // ==========================================
    // RECOLOCACIÓN
    // ==========================================

    public void StartRelocatingBuilding(BuildingObject buildingObj)
    {
        Debug.Log($"[DEBUG GridPlacementManager] StartRelocatingBuilding -> {(buildingObj != null ? buildingObj.name : "NULL")}");
        if (buildingObj == null || buildingObj.buildingData == null)
        {
            Debug.LogWarning("[DEBUG GridPlacementManager] StartRelocatingBuilding abortado: buildingObj o buildingData nulo.");
            return;
        }
        if (IsPlacingPurchasedBatch())
        {
            Debug.LogWarning("[DEBUG GridPlacementManager] StartRelocatingBuilding bloqueado: colocando lote de compra.");
            return;
        }

        BuildingItemSO data = buildingObj.buildingData;
        string key = GetBuildingKey(data);

        MarkCellsOccupied(buildingObj.gridX, buildingObj.gridZ, data.width, data.length, false);
        Destroy(buildingObj.gameObject);

        if (!pendingRelocations.ContainsKey(key))
        {
            pendingRelocations[key] = 0;
        }
        pendingRelocations[key]++;

        Debug.Log($"[DEBUG GridPlacementManager] Edificio '{data.buildingName}' añadido a pendientes ({pendingRelocations[key]}).");
        OnPendingRelocationsChanged?.Invoke();
    }

    public void SelectRelocationBuilding(BuildingItemSO buildingSO)
    {
        int pendingCount = GetPendingRelocationCount(buildingSO);
        Debug.Log($"[DEBUG GridPlacementManager] SelectRelocationBuilding -> {(buildingSO != null ? buildingSO.buildingName : "NULL")}, Pendientes: {pendingCount}");
        if (buildingSO == null || pendingCount <= 0) return;

        var gameManager = ServiceLocator.Get<GameManager>();
        if (gameManager != null && !gameManager.IsEditing())
        {
            Debug.Log("[DEBUG GridPlacementManager] Cambiando estado a Editing para recolocar.");
            gameManager.ChangeState(BaseState.Editing);
        }

        selectedBuilding = buildingSO;
        currentPlacementFromRelocation = true;
        RebuildGhost();
        Debug.Log($"[DEBUG GridPlacementManager] Modo recolocación activo para '{selectedBuilding.buildingName}'. Ghost={(ghostContainer != null)}");
    }

    private void ConsumeOnePendingRelocation(BuildingItemSO buildingSO)
    {
        if (buildingSO == null) return;
        string key = GetBuildingKey(buildingSO);
        if (pendingRelocations.TryGetValue(key, out int count) && count > 0)
        {
            count--;
            if (count <= 0)
            {
                pendingRelocations.Remove(key);
            }
            else
            {
                pendingRelocations[key] = count;
            }
            Debug.Log($"[DEBUG GridPlacementManager] Consumido 1 pendiente de '{buildingSO.buildingName}'. Restantes: {Mathf.Max(0, count)}");
            OnPendingRelocationsChanged?.Invoke();
        }
    }

    private void CreateSpawnBlockVisual()
    {
        if (spawnBlockVisualContainer != null) return;

        spawnBlockVisualContainer = new GameObject("SpawnBlockVisualContainer");
        spawnBlockVisualContainer.transform.SetParent(transform);

        for (int x = spawnBlockStartX; x < spawnBlockStartX + spawnBlockWidth; x++)
        {
            for (int z = spawnBlockStartZ; z < spawnBlockStartZ + spawnBlockLength; z++)
            {
                if (x >= 0 && x < gridWidth && z >= 0 && z < gridLength)
                {
                    Vector3 pos = new Vector3(
                        (x * cellSize) + (cellSize / 2.0f),
                        0.02f,
                        (z * cellSize) + (cellSize / 2.0f)
                    );

                    GameObject marker = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    marker.transform.SetParent(spawnBlockVisualContainer.transform);
                    marker.transform.position = pos;
                    marker.transform.localScale = new Vector3(cellSize * 0.95f, 0.05f, cellSize * 0.95f);

                    if (marker.TryGetComponent<Collider>(out Collider col))
                    {
                        Destroy(col);
                    }

                    Renderer rend = marker.GetComponent<Renderer>();
                    if (rend != null)
                    {
                        Material warningMat = new Material(Shader.Find("Standard"));
                        warningMat.color = new Color(1f, 0f, 0f, 0.35f);
                        SetMaterialTransparent(warningMat);
                        rend.material = warningMat;
                    }
                }
            }
        }

        spawnBlockVisualContainer.SetActive(false);
    }

    private void BloquearZonaSpawn()
    {
        for (int x = spawnBlockStartX; x < spawnBlockStartX + spawnBlockWidth; x++)
        {
            for (int z = spawnBlockStartZ; z < spawnBlockStartZ + spawnBlockLength; z++)
            {
                if (x >= 0 && x < gridWidth && z >= 0 && z < gridLength)
                {
                    occupiedCells[x, z] = true;
                }
            }
        }
    }

    void Update()
    {
        bool isEditing = GameManager.Instance == null || GameManager.Instance.IsEditing();

        if (spawnBlockVisualContainer != null)
        {
            if (spawnBlockVisualContainer.activeSelf != isEditing)
            {
                spawnBlockVisualContainer.SetActive(isEditing);
            }
        }

        if (!isEditing)
        {
            if (selectedBuilding != null || ghostContainer != null)
            {
                Debug.Log("[DEBUG GridPlacementManager] Update: no estamos en Editing, limpiando ghost y selectedBuilding.");
            }
            purchaseRemainingToPlace = 0;
            currentPlacementFromRelocation = false;
            selectedBuilding = null;
            DestroyGhost();
            return;
        }

        var keyboard = Keyboard.current;
        var mouse = Mouse.current;

        if (keyboard == null || mouse == null) return;

        if (keyboard.spaceKey.wasPressedThisFrame && !HasPendingRelocations() && !IsPlacingPurchasedBatch())
        {
            ClearGrid();
        }

        UpdateGhostPreview(mouse.position.ReadValue());

        if (mouse.leftButton.wasPressedThisFrame)
        {
            if (UnityEngine.EventSystems.EventSystem.current != null &&
                UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject())
            {
                Debug.Log("[DEBUG GridPlacementManager] Clic izquierdo ignorado porque está sobre UI.");
                return;
            }

            TryPlaceObject(mouse.position.ReadValue());
        }
    }

    public void SelectBuildingIndex(int index)
    {
        if (IsPlacingPurchasedBatch() || HasPendingRelocations())
        {
            return;
        }

        if (index >= 0 && index < buildingCatalog.Count)
        {
            selectedBuilding = buildingCatalog[index];
            currentPlacementFromRelocation = false;
            RebuildGhost();
        }
        else
        {
            Debug.LogWarning($"[PlacementManager] Índice {index} fuera de rango.");
        }
    }

    private void RebuildGhost()
    {
        DestroyGhost();

        if (selectedBuilding == null) return;

        ghostContainer = new GameObject("GhostPreview");
        ghostRenderers.Clear();

        int width = selectedBuilding.width;
        int length = selectedBuilding.length;

        for (int x = 0; x < width; x++)
        {
            for (int z = 0; z < length; z++)
            {
                Vector3 localPos = new Vector3(
                    (x * cellSize) + (cellSize / 2.0f),
                    0.5f,
                    (z * cellSize) + (cellSize / 2.0f)
                );

                GameObject ghostCube = GameObject.CreatePrimitive(PrimitiveType.Cube);
                ghostCube.transform.SetParent(ghostContainer.transform);
                ghostCube.transform.localPosition = localPos;
                ghostCube.transform.localScale = Vector3.one * (cellSize * 0.98f);

                if (ghostCube.TryGetComponent<Collider>(out Collider col))
                {
                    Destroy(col);
                }

                Renderer rend = ghostCube.GetComponent<Renderer>();
                if (rend != null)
                {
                    ghostRenderers.Add(rend);
                }
            }
        }
    }

    private void UpdateGhostPreview(Vector2 mouseScreenPosition)
    {
        if (ghostContainer == null || selectedBuilding == null) return;

        if (Camera.main == null)
        {
            Debug.LogWarning("[DEBUG GridPlacementManager] Camera.main es NULL en UpdateGhostPreview.");
            return;
        }

        Ray ray = Camera.main.ScreenPointToRay(mouseScreenPosition);
        RaycastHit hit;

        if (Physics.Raycast(ray, out hit, 1000f, groundLayer))
        {
            if (!ghostContainer.activeSelf) ghostContainer.SetActive(true);

            int width = selectedBuilding.width;
            int length = selectedBuilding.length;

            Vector2Int gridCoord = GetGridCoordinates(hit.point, width, length);
            bool canPlace = CanPlaceObject(gridCoord.x, gridCoord.y, width, length);

            ghostContainer.transform.position = new Vector3(gridCoord.x * cellSize, 0f, gridCoord.y * cellSize);

            Material targetMaterial = canPlace ? validPlacementMaterial : invalidPlacementMaterial;
            foreach (Renderer rend in ghostRenderers)
            {
                if (rend != null) rend.material = targetMaterial;
            }
        }
        else
        {
            if (ghostContainer.activeSelf) ghostContainer.SetActive(false);
        }
    }

    private void DestroyGhost()
    {
        if (ghostContainer != null)
        {
            Destroy(ghostContainer);
            ghostContainer = null;
            ghostRenderers.Clear();
        }
    }

    private void CreateDefaultMaterialsIfNeeded()
    {
        if (validPlacementMaterial == null)
        {
            validPlacementMaterial = new Material(Shader.Find("Standard"));
            validPlacementMaterial.color = new Color(0f, 1f, 0f, 0.4f);
            SetMaterialTransparent(validPlacementMaterial);
        }

        if (invalidPlacementMaterial == null)
        {
            invalidPlacementMaterial = new Material(Shader.Find("Standard"));
            invalidPlacementMaterial.color = new Color(1f, 0f, 0f, 0.4f);
            SetMaterialTransparent(invalidPlacementMaterial);
        }
    }

    private void SetMaterialTransparent(Material mat)
    {
        mat.SetFloat("_Mode", 3);
        mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        mat.SetInt("_ZWrite", 0);
        mat.DisableKeyword("_ALPHATEST_ON");
        mat.EnableKeyword("_ALPHABLEND_ON");
        mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
    }

    void TryPlaceObject(Vector2 mouseScreenPosition)
    {
        Debug.Log($"[DEBUG GridPlacementManager] TryPlaceObject -> selectedBuilding: {(selectedBuilding != null ? selectedBuilding.buildingName : "NULL")}, purchaseRemaining: {purchaseRemainingToPlace}, fromRelocation: {currentPlacementFromRelocation}");
        if (selectedBuilding == null) return;

        if (Camera.main == null)
        {
            Debug.LogWarning("[DEBUG GridPlacementManager] Camera.main es NULL en TryPlaceObject.");
            return;
        }

        Ray ray = Camera.main.ScreenPointToRay(mouseScreenPosition);
        RaycastHit hit;

        if (Physics.Raycast(ray, out hit, 1000f, groundLayer))
        {
            int width = selectedBuilding.width;
            int length = selectedBuilding.length;

            Vector2Int gridCoord = GetGridCoordinates(hit.point, width, length);

            if (!CanPlaceObject(gridCoord.x, gridCoord.y, width, length))
            {
                Debug.LogWarning($"[Placement] Espacio ocupado o fuera de límites en ({gridCoord.x}, {gridCoord.y}).");
                return;
            }

            BuildingItemSO placedType = selectedBuilding;
            bool isPurchasing = purchaseRemainingToPlace > 0;

            if (isPurchasing)
            {
                var gameManager = GameManager.Instance;
                if (gameManager == null || !gameManager.ConsumirRecursos(placedType.cost))
                {
                    Debug.LogWarning("[GridPlacementManager] No hay suficientes recursos para colocar este edificio.");
                    ExitPurchasePlacementToExploration(saveBase: true);
                    return;
                }
            }

            if (placedType.prefab != null)
            {
                Vector3 worldPos = CalculateWorldPosition(gridCoord.x, gridCoord.y, width, length);
                GameObject newObject = Instantiate(placedType.prefab, worldPos, Quaternion.identity);
                newObject.transform.SetParent(gridContainer);

                BuildingObject buildingComp = newObject.AddComponent<BuildingObject>();
                buildingComp.Initialize(placedType, gridCoord.x, gridCoord.y);
            }
            else
            {
                SpawnTemporaryCubes(gridCoord.x, gridCoord.y, width, length);
            }

            MarkCellsOccupied(gridCoord.x, gridCoord.y, width, length, true);
            Debug.Log($"[DEBUG GridPlacementManager] Colocado '{placedType.buildingName}' en ({gridCoord.x}, {gridCoord.y}).");

            if (isPurchasing)
            {
                purchaseRemainingToPlace--;
                OnPurchasePlacementChanged?.Invoke(purchaseRemainingToPlace, placedType);

                if (purchaseRemainingToPlace > 0)
                {
                    RebuildGhost();
                    UpdateGhostPreview(mouseScreenPosition);
                }
                else
                {
                    ExitPurchasePlacementToExploration(saveBase: true);
                }
                return;
            }

            if (currentPlacementFromRelocation)
            {
                ConsumeOnePendingRelocation(placedType);

                int remainingOfThisType = GetPendingRelocationCount(placedType);
                if (remainingOfThisType > 0)
                {
                    RebuildGhost();
                    UpdateGhostPreview(mouseScreenPosition);
                }
                else
                {
                    BuildingItemSO nextPending = FindNextPendingBuilding();
                    if (nextPending != null)
                    {
                        SelectRelocationBuilding(nextPending);
                        UpdateGhostPreview(mouseScreenPosition);
                    }
                    else
                    {
                        currentPlacementFromRelocation = false;
                        selectedBuilding = null;
                        DestroyGhost();
                        var saveLoad = ServiceLocator.Get<GridSaveLoadManager>();
                        if (saveLoad != null) saveLoad.GuardarBaseDelUsuario();
                    }
                }
                return;
            }

            UpdateGhostPreview(mouseScreenPosition);
        }
        else
        {
            Debug.LogWarning("[DEBUG GridPlacementManager] Raycast no impactó en groundLayer al intentar colocar.");
        }
    }

    private BuildingItemSO FindNextPendingBuilding()
    {
        foreach (var item in buildingCatalog)
        {
            if (item != null && GetPendingRelocationCount(item) > 0)
            {
                return item;
            }
        }
        return null;
    }

    void SpawnTemporaryCubes(int startX, int startZ, int width, int length)
    {
        GameObject buildingGroup = new GameObject($"BuildingPrototipo_{width}x{length}");
        buildingGroup.transform.SetParent(gridContainer);

        for (int x = startX; x < startX + width; x++)
        {
            for (int z = startZ; z < startZ + length; z++)
            {
                Vector3 cubePos = new Vector3(
                    (x * cellSize) + (cellSize / 2.0f),
                    0.5f,
                    (z * cellSize) + (cellSize / 2.0f)
                );

                GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
                cube.transform.position = cubePos;
                cube.transform.localScale = Vector3.one * (cellSize * 0.95f);
                cube.transform.SetParent(buildingGroup.transform);
            }
        }

        BuildingObject buildingComp = buildingGroup.AddComponent<BuildingObject>();
        buildingComp.Initialize(selectedBuilding, startX, startZ);
    }

    Vector2Int GetGridCoordinates(Vector3 hitPoint, int width, int length)
    {
        int x = Mathf.FloorToInt(hitPoint.x / cellSize) - (width - 1) / 2;
        int z = Mathf.FloorToInt(hitPoint.z / cellSize) - (length - 1) / 2;
        return new Vector2Int(x, z);
    }

    bool CanPlaceObject(int startX, int startZ, int width, int length)
    {
        for (int x = startX; x < startX + width; x++)
        {
            for (int z = startZ; z < startZ + length; z++)
            {
                if (x < 0 || x >= gridWidth || z < 0 || z >= gridLength) return false;
                if (occupiedCells[x, z]) return false;
            }
        }
        return true;
    }

    void MarkCellsOccupied(int startX, int startZ, int width, int length, bool isOccupied)
    {
        for (int x = startX; x < startX + width; x++)
        {
            for (int z = startZ; z < startZ + length; z++)
            {
                occupiedCells[x, z] = isOccupied;
            }
        }
    }

    Vector3 CalculateWorldPosition(int startX, int startZ, int width, int length)
    {
        float xPos = (startX * cellSize) + (width * cellSize / 2.0f);
        float zPos = (startZ * cellSize) + (length * cellSize / 2.0f);
        return new Vector3(xPos, 0f, zPos);
    }

    public void ClearGrid()
    {
        if (gridContainer == null) return;

        for (int i = gridContainer.childCount - 1; i >= 0; i--)
        {
            Destroy(gridContainer.GetChild(i).gameObject);
        }
        occupiedCells = new bool[gridWidth, gridLength];
        pendingRelocations.Clear();
        OnPendingRelocationsChanged?.Invoke();

        var mouse = Mouse.current;
        if (mouse != null) UpdateGhostPreview(mouse.position.ReadValue());
    }

    public GridSaveData ExportGridState()
    {
        GridSaveData saveData = new GridSaveData();

        if (gridContainer == null) return saveData;

        foreach (Transform child in gridContainer)
        {
            BuildingObject buildingObj = child.GetComponent<BuildingObject>();
            if (buildingObj != null && buildingObj.buildingData != null)
            {
                PlacedBuildingData data = new PlacedBuildingData
                {
                    buildingId = GetBuildingKey(buildingObj.buildingData),
                    gridX = buildingObj.gridX,
                    gridZ = buildingObj.gridZ
                };

                saveData.placedBuildings.Add(data);
            }
        }

        return saveData;
    }

    public void PlaceBuildingFromData(BuildingItemSO buildingSO, int startX, int startZ)
    {
        int width = buildingSO.width;
        int length = buildingSO.length;

        if (CanPlaceObject(startX, startZ, width, length))
        {
            Vector3 worldPos = CalculateWorldPosition(startX, startZ, width, length);
            GameObject newObject;

            if (buildingSO.prefab != null)
            {
                newObject = Instantiate(buildingSO.prefab, worldPos, Quaternion.identity);
            }
            else
            {
                newObject = new GameObject($"BuildingPrototipo_{width}x{length}");
                newObject.transform.position = worldPos;

                for (int x = startX; x < startX + width; x++)
                {
                    for (int z = startZ; z < startZ + length; z++)
                    {
                        Vector3 cubePos = new Vector3(
                            (x * cellSize) + (cellSize / 2.0f),
                            0.5f,
                            (z * cellSize) + (cellSize / 2.0f)
                        );

                        GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        cube.transform.position = cubePos;
                        cube.transform.localScale = Vector3.one * (cellSize * 0.95f);
                        cube.transform.SetParent(newObject.transform);
                    }
                }
            }

            newObject.transform.SetParent(gridContainer);

            BuildingObject buildingComp = newObject.AddComponent<BuildingObject>();
            buildingComp.Initialize(buildingSO, startX, startZ);

            MarkCellsOccupied(startX, startZ, width, length, true);
        }
    }
}