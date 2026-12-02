using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using UnityEngine.SceneManagement;

public class UIManager : MonoBehaviour
{
    public static UIManager Instance { get; private set; }

    [Header("Paneles de la UI")]
    public GameObject shopPanel;
    public GameObject armyPanel;

    [Header("Botones de UI")]
    public GameObject armyButton;
    public Button attackButton;
    public Button openShopButton;
    [Tooltip("Botón para salir de Modo Edición a Exploración (bloqueado si quedan edificios por recolocar o colocar tras comprar)")]
    public Button exitExplorationButton;
    [Tooltip("Botón que aparece en Exploración al seleccionar un edificio para recolocarlo")]
    public Button relocateSelectedButton;
    [Tooltip("Botón opcional para cancelar colocación pendiente")]
    public Button cancelPurchasePlacementButton;

    [Header("Tienda Dinámica")]
    public Transform shopItemsContainer;
    public GameObject shopItemButtonPrefab;

    [Header("Cola de Recolocación")]
    public Transform relocationQueueContainer;
    public GameObject relocationItemButtonPrefab;

    [Header("Textos de UI")]
    [SerializeField] private TextMeshProUGUI textoRecursosGlobales;
    [SerializeField] private TextMeshProUGUI textoPendientesColocar;

    [Header("Referencias a Managers")]
    public GridPlacementManager placementManager;

    private BuildingObject selectedBuildingForRelocation;
    private readonly List<GameObject> spawnedShopButtons = new List<GameObject>();
    private readonly List<GameObject> spawnedRelocationButtons = new List<GameObject>();

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        ServiceLocator.Register(this);
        Debug.Log("[DEBUG UIManager] Awake completado y registrado en ServiceLocator.");
    }

    private GridPlacementManager GetPlacementManager()
    {
        if (placementManager != null) return placementManager;
        placementManager = ServiceLocator.Get<GridPlacementManager>();
        return placementManager;
    }

    private void Start()
    {
        var gameManager = ServiceLocator.Get<GameManager>();
        if (gameManager != null)
        {
            gameManager.OnStateChanged += HandleStateChanged;
            gameManager.OnResourcesChanged += HandleResourcesChanged;
            HandleStateChanged(gameManager.CurrentState);
            ActualizarTextoRecursos(gameManager.GetPlayerResources());
        }

        var pManager = GetPlacementManager();
        if (pManager != null)
        {
            pManager.OnPendingRelocationsChanged += RefreshRelocationUI;
            pManager.OnPurchasePlacementChanged += HandlePurchasePlacementChanged;
        }

        if (relocateSelectedButton != null)
        {
            relocateSelectedButton.gameObject.SetActive(false);
            relocateSelectedButton.onClick.RemoveAllListeners();
            relocateSelectedButton.onClick.AddListener(OnClickRelocateSelectedBuilding);
        }

        if (cancelPurchasePlacementButton != null)
        {
            cancelPurchasePlacementButton.gameObject.SetActive(false);
            cancelPurchasePlacementButton.onClick.RemoveAllListeners();
        }

        if (textoPendientesColocar != null)
        {
            textoPendientesColocar.gameObject.SetActive(false);
        }

        var saveLoadManager = ServiceLocator.Get<GridSaveLoadManager>();
        if (saveLoadManager != null)
        {
            saveLoadManager.CargarBaseDelUsuario();
        }

        RefreshShopUI();
        RefreshRelocationUI();
        ActualizarEstadoBotonAtaque();
        Debug.Log("[DEBUG UIManager] Start completado.");
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            ServiceLocator.Unregister<UIManager>();
            Instance = null;
        }

        var gameManager = ServiceLocator.Get<GameManager>();
        if (gameManager != null)
        {
            gameManager.OnStateChanged -= HandleStateChanged;
            gameManager.OnResourcesChanged -= HandleResourcesChanged;
        }

        var pManager = GetPlacementManager();
        if (pManager != null)
        {
            pManager.OnPendingRelocationsChanged -= RefreshRelocationUI;
            pManager.OnPurchasePlacementChanged -= HandlePurchasePlacementChanged;
        }
    }

    private void HandleResourcesChanged(int cantidadActual)
    {
        ActualizarTextoRecursos(cantidadActual);
        RefreshShopUI();
    }

    private void ActualizarTextoRecursos(int cantidadActual)
    {
        if (textoRecursosGlobales != null)
        {
            textoRecursosGlobales.text = $"Recursos: {cantidadActual}";
        }
    }

    private void HandlePurchasePlacementChanged(int remaining, BuildingItemSO building)
    {
        Debug.Log($"[DEBUG UIManager] HandlePurchasePlacementChanged -> remaining={remaining}, building={(building != null ? building.buildingName : "NULL")}");
        bool active = remaining > 0 && building != null;

        if (textoPendientesColocar != null)
        {
            textoPendientesColocar.gameObject.SetActive(active);
            if (active)
            {
                textoPendientesColocar.text = $"Colocando {building.buildingName}: quedan {remaining}";
            }
        }

        if (cancelPurchasePlacementButton != null)
        {
            cancelPurchasePlacementButton.gameObject.SetActive(active);
        }

        RefreshRelocationUI();
    }

    private void HandleStateChanged(BaseState state)
    {
        Debug.Log($"[DEBUG UIManager] HandleStateChanged -> {state}");
        bool isEditing = (state == BaseState.Editing);
        bool isExploring = (state == BaseState.Exploration);

        if (!isEditing && shopPanel != null)
        {
            shopPanel.SetActive(false);
        }

        if (openShopButton != null) openShopButton.gameObject.SetActive(isExploring);
        if (armyButton != null) armyButton.SetActive(isExploring);
        if (armyPanel != null && !isExploring) armyPanel.SetActive(false);

        if (!isExploring)
        {
            ClearSelectedBuildingForRelocation();
        }

        RefreshRelocationUI();

        if (isExploring)
        {
            ActualizarEstadoBotonAtaque();
        }
    }

    // ==========================================
    // SELECCIÓN PARA RECOLOCAR EN EXPLORACIÓN
    // ==========================================

    public void SetSelectedBuildingForRelocation(BuildingObject buildingObj)
    {
        selectedBuildingForRelocation = buildingObj;
        var gameManager = ServiceLocator.Get<GameManager>();
        var pManager = GetPlacementManager();
        bool placingPurchase = pManager != null && pManager.IsPlacingPurchasedBatch();
        bool canShow = buildingObj != null && gameManager != null && gameManager.IsExploring() && !placingPurchase;

        Debug.Log($"[DEBUG UIManager] SetSelectedBuildingForRelocation -> obj={(buildingObj != null ? buildingObj.name : "NULL")}, canShow={canShow}, relocateBtn={(relocateSelectedButton != null)}");
        if (relocateSelectedButton != null)
        {
            relocateSelectedButton.gameObject.SetActive(canShow);
        }
    }

    public void ClearSelectedBuildingForRelocation()
    {
        selectedBuildingForRelocation = null;
        if (relocateSelectedButton != null)
        {
            relocateSelectedButton.gameObject.SetActive(false);
        }
    }

    public void OnClickRelocateSelectedBuilding()
    {
        Debug.Log($"[DEBUG UIManager] OnClickRelocateSelectedBuilding -> selected={(selectedBuildingForRelocation != null ? selectedBuildingForRelocation.name : "NULL")}");
        if (selectedBuildingForRelocation == null) return;

        var pManager = GetPlacementManager();
        if (pManager == null)
        {
            Debug.LogWarning("[DEBUG UIManager] OnClickRelocateSelectedBuilding: placementManager es NULL.");
            return;
        }

        if (shopPanel != null) shopPanel.SetActive(false);

        BuildingObject target = selectedBuildingForRelocation;
        ClearSelectedBuildingForRelocation();
        ServiceLocator.Get<BuildingSelectionManager>()?.DeselectCurrent();
        pManager.StartRelocatingBuilding(target);
    }

    // ==========================================
    // TIENDA DE EDIFICIOS
    // ==========================================

    public void ToggleShopPanel()
    {
        var gameManager = ServiceLocator.Get<GameManager>();
        var pManager = GetPlacementManager();
        Debug.Log($"[DEBUG UIManager] ToggleShopPanel -> gm={(gameManager != null)}, shopPanel={(shopPanel != null)}");
        if (gameManager == null || shopPanel == null) return;

        if (pManager != null && (pManager.HasPendingRelocations() || pManager.IsPlacingPurchasedBatch()))
        {
            Debug.LogWarning("[UIManager] Debes recolocar todos los edificios pendientes antes de abrir la tienda.");
            return;
        }

        bool willOpen = !shopPanel.activeSelf;
        shopPanel.SetActive(willOpen);
        Debug.Log($"[DEBUG UIManager] shopPanel.activeSelf = {willOpen}");

        if (willOpen)
        {
            RefreshShopUI();
        }
    }

    public void RefreshShopUI()
    {
        foreach (var go in spawnedShopButtons)
        {
            if (go != null) Destroy(go);
        }
        spawnedShopButtons.Clear();

        var pManager = GetPlacementManager();
        var gameManager = GameManager.Instance;
        if (pManager == null || gameManager == null || shopItemsContainer == null || shopItemButtonPrefab == null)
        {
            Debug.LogWarning($"[DEBUG UIManager] RefreshShopUI omitido: pManager={(pManager != null)}, gm={(gameManager != null)}, container={(shopItemsContainer != null)}, prefab={(shopItemButtonPrefab != null)}");
            return;
        }

        int playerLevel = gameManager.GetPlayerLevel();
        int playerResources = gameManager.GetPlayerResources();

        foreach (var item in pManager.buildingCatalog)
        {
            if (item == null) continue;

            GameObject btnObj = Instantiate(shopItemButtonPrefab, shopItemsContainer);
            spawnedShopButtons.Add(btnObj);

            int ownedCount = pManager.GetTotalOwnedCount(item);
            int maxAllowed = item.GetMaxAllowedForLevel(playerLevel);
            int availableQuantity = Mathf.Max(0, maxAllowed - ownedCount);

            bool unlocked = item.IsUnlockedForLevel(playerLevel);
            bool hasAvailable = availableQuantity > 0;
            bool canBuy = unlocked && hasAvailable;

            Debug.Log($"[DEBUG UIManager] Botón tienda '{item.buildingName}': lvl={playerLevel} (req={item.requiredLevel}, unlocked={unlocked}), owned={ownedCount}/{maxAllowed} (disp={availableQuantity}), canBuy={canBuy}");

            TextMeshProUGUI label = btnObj.GetComponentInChildren<TextMeshProUGUI>();
            if (label != null)
            {
                if (!unlocked)
                {
                    label.text = $"{item.buildingName} | Bloqueado (Nv.{item.requiredLevel})";
                }
                else
                {
                    label.text = $"{item.buildingName} | Coste: {item.cost} | Disponibles: {availableQuantity}/{maxAllowed}";
                }
            }

            Image iconImg = btnObj.GetComponentInChildren<Image>();
            if (iconImg != null && item.icon != null && iconImg.gameObject != btnObj)
            {
                iconImg.sprite = item.icon;
            }

            Button btn = btnObj.GetComponent<Button>();
            if (btn != null)
            {
                btn.interactable = canBuy;
                BuildingItemSO capturedItem = item;
                btn.onClick.AddListener(() => OnClickBuyBuilding(capturedItem));
            }
            else
            {
                Debug.LogWarning($"[DEBUG UIManager] El prefab '{shopItemButtonPrefab.name}' no tiene componente Button en su raíz.");
            }
        }
    }

    public void OnClickBuyBuilding(BuildingItemSO item)
    {
        Debug.Log($"[DEBUG UIManager] OnClickBuyBuilding -> {(item != null ? item.buildingName : "NULL")}");
        if (item == null) return;

        var pManager = GetPlacementManager();
        var gameManager = GameManager.Instance;
        if (pManager == null || gameManager == null) return;

        if (pManager.HasPendingRelocations() || pManager.IsPlacingPurchasedBatch())
        {
            Debug.LogWarning("[UIManager] Termina tus edificios pendientes antes de comprar.");
            return;
        }

        int playerLevel = gameManager.GetPlayerLevel();
        if (!item.IsUnlockedForLevel(playerLevel))
        {
            Debug.LogWarning($"[DEBUG UIManager] '{item.buildingName}' bloqueado para nivel {playerLevel} (requiere {item.requiredLevel}).");
            return;
        }

        int ownedCount = pManager.GetTotalOwnedCount(item);
        int maxAllowed = item.GetMaxAllowedForLevel(playerLevel);
        int availableQuantity = Mathf.Max(0, maxAllowed - ownedCount);
        Debug.Log($"[DEBUG UIManager] OnClickBuyBuilding cálculo: owned={ownedCount}, maxAllowed={maxAllowed}, available={availableQuantity}");
        if (availableQuantity <= 0) return;

        if (shopPanel != null)
        {
            shopPanel.SetActive(false);
        }

        gameManager.ChangeState(BaseState.Editing);
        pManager.BeginPurchasePlacementQueue(item, availableQuantity);
        RefreshShopUI();
    }

    // ==========================================
    // COLA DE RECOLOCACIÓN Y SALIDA DE EDICIÓN
    // ==========================================

    public void RefreshRelocationUI()
    {
        foreach (var go in spawnedRelocationButtons)
        {
            if (go != null) Destroy(go);
        }
        spawnedRelocationButtons.Clear();

        var pManager = GetPlacementManager();
        var gameManager = GameManager.Instance;
        bool hasPendingRelocation = pManager != null && pManager.HasPendingRelocations();
        bool hasPendingPurchase = pManager != null && pManager.IsPlacingPurchasedBatch();
        bool hasAnyPending = hasPendingRelocation || hasPendingPurchase;

        Debug.Log($"[DEBUG UIManager] RefreshRelocationUI -> pendingReloc={hasPendingRelocation}, pendingPurchase={hasPendingPurchase}, container={(relocationQueueContainer != null)}, prefab={(relocationItemButtonPrefab != null)}");

        if (relocationQueueContainer != null)
        {
            relocationQueueContainer.gameObject.SetActive(hasPendingRelocation);
        }

        if (hasPendingRelocation && relocationQueueContainer != null && relocationItemButtonPrefab != null)
        {
            Dictionary<BuildingItemSO, int> pendingMap = pManager.GetPendingRelocationsSnapshot();
            foreach (var kvp in pendingMap)
            {
                BuildingItemSO buildingSO = kvp.Key;
                int count = kvp.Value;

                GameObject btnObj = Instantiate(relocationItemButtonPrefab, relocationQueueContainer);
                spawnedRelocationButtons.Add(btnObj);

                TextMeshProUGUI label = btnObj.GetComponentInChildren<TextMeshProUGUI>();
                if (label != null)
                {
                    label.text = $"Recolocar {buildingSO.buildingName} (x{count})";
                }

                Button btn = btnObj.GetComponent<Button>();
                if (btn != null)
                {
                    BuildingItemSO captured = buildingSO;
                    btn.onClick.AddListener(() =>
                    {
                        Debug.Log($"[DEBUG UIManager] Clic en botón cola recolocación: {captured.buildingName}");
                        pManager.SelectRelocationBuilding(captured);
                    });
                }
                else
                {
                    Debug.LogWarning($"[DEBUG UIManager] El prefab '{relocationItemButtonPrefab.name}' no tiene componente Button.");
                }
            }
        }

        if (openShopButton != null)
        {
            Button shopBtn = openShopButton.GetComponent<Button>();
            if (shopBtn != null) shopBtn.interactable = !hasAnyPending;
        }

        if (exitExplorationButton != null)
        {
            bool isEditing = gameManager != null && gameManager.IsEditing();
            exitExplorationButton.interactable = isEditing && !hasAnyPending;
        }

        ActualizarEstadoBotonAtaque();
    }

    public void TryExitEditingToExploration()
    {
        var gameManager = ServiceLocator.Get<GameManager>();
        var pManager = GetPlacementManager();
        Debug.Log($"[DEBUG UIManager] TryExitEditingToExploration -> gm={(gameManager != null)}, pManager={(pManager != null)}");
        if (gameManager == null) return;

        if (pManager != null && (pManager.HasPendingRelocations() || pManager.IsPlacingPurchasedBatch()))
        {
            Debug.LogWarning("[UIManager] No puedes volver a Exploración hasta recolocar todos los edificios pendientes.");
            return;
        }

        if (shopPanel != null) shopPanel.SetActive(false);

        var saveLoadManager = ServiceLocator.Get<GridSaveLoadManager>();
        if (saveLoadManager != null) saveLoadManager.GuardarBaseDelUsuario();

        gameManager.ChangeState(BaseState.Exploration);
    }

    public void ToggleEditMode()
    {
        var gameManager = ServiceLocator.Get<GameManager>();
        var pManager = GetPlacementManager();
        if (gameManager == null) return;

        if (gameManager.IsEditing())
        {
            TryExitEditingToExploration();
        }
        else
        {
            if (pManager != null && (pManager.HasPendingRelocations() || pManager.IsPlacingPurchasedBatch()))
            {
                Debug.LogWarning("[UIManager] Usa el menú vertical para recolocar los edificios pendientes.");
                return;
            }
            gameManager.ChangeState(BaseState.Editing);
        }
    }

    public void ToggleArmyPanel()
    {
        if (armyPanel != null)
        {
            bool willBeOpen = !armyPanel.activeSelf;
            armyPanel.SetActive(willBeOpen);

            if (!willBeOpen)
            {
                ActualizarEstadoBotonAtaque();
            }
        }
    }

    private bool TieneTropasSeleccionadas()
    {
        var armyManager = ServiceLocator.Get<ArmyManager>();
        if (armyManager == null) return false;

        Dictionary<string, int> tropasElegidas = armyManager.ObtenerTropasSeleccionadas();
        int totalUnidades = 0;

        foreach (var par in tropasElegidas)
        {
            totalUnidades += par.Value;
        }

        return totalUnidades > 0;
    }

    public void ActualizarEstadoBotonAtaque()
    {
        if (attackButton != null)
        {
            var pManager = GetPlacementManager();
            bool blockedByPending = pManager != null && (pManager.HasPendingRelocations() || pManager.IsPlacingPurchasedBatch());
            attackButton.interactable = !blockedByPending && TieneTropasSeleccionadas();
        }
    }

    public void OnClickAttackButton()
    {
        var pManager = GetPlacementManager();
        if (pManager != null && (pManager.HasPendingRelocations() || pManager.IsPlacingPurchasedBatch()))
        {
            Debug.LogWarning("[UIManager] Termina de recolocar tus edificios antes de atacar.");
            return;
        }

        if (!TieneTropasSeleccionadas())
        {
            Debug.LogWarning("[UIManager] No se puede atacar: Se necesita al menos 1 unidad en el ejército.");
            return;
        }

        if (pManager == null) return;

        var armyManager = ServiceLocator.Get<ArmyManager>();
        Dictionary<string, int> tropasElegidas = armyManager != null
            ? armyManager.ObtenerTropasSeleccionadas()
            : new Dictionary<string, int>();

        string enemyJson = SimulatedMatchmakingManager.ObtenerBaseEnemigaAleatoria();

        var gameManager = ServiceLocator.Get<GameManager>();
        if (gameManager != null)
        {
            gameManager.StartAttackSequence(enemyJson, tropasElegidas, "AttackScene");
        }
    }

    public void OnClickLogoutButton()
    {
        var pManager = GetPlacementManager();
        if (pManager != null && (pManager.HasPendingRelocations() || pManager.IsPlacingPurchasedBatch()))
        {
            Debug.LogWarning("[UIManager] Recoloca tus edificios pendientes antes de cerrar sesión.");
            return;
        }

        var saveLoadManager = ServiceLocator.Get<GridSaveLoadManager>();
        if (saveLoadManager != null) saveLoadManager.GuardarBaseDelUsuario();

        SceneManager.LoadScene("LoginScene");
    }

    public void OnSelectBuilding1x1Pressed() => GetPlacementManager()?.SelectBuildingIndex(0);
    public void OnSelectBuilding3x1Pressed() => GetPlacementManager()?.SelectBuildingIndex(1);
    public void OnSelectBuilding2x2Pressed() => GetPlacementManager()?.SelectBuildingIndex(2);
}