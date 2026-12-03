using UnityEngine;
using UnityEngine.InputSystem;

public class BuildingSelectionManager : MonoBehaviour
{
    public static BuildingSelectionManager Instance { get; private set; }

    [Header("Configuración de Selección")]
    public LayerMask buildingLayer;
    public Material selectedMaterial; // Opcional: Material Morado para aplicar

    private BuildingObject currentSelectedBuilding;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        ServiceLocator.Register(this);
    }

    private void Start()
    {
        var gameManager = ServiceLocator.Get<GameManager>();
        if (gameManager != null)
        {
            gameManager.OnStateChanged += HandleStateChanged;
        }
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            ServiceLocator.Unregister<BuildingSelectionManager>();
            Instance = null;
        }

        var gameManager = ServiceLocator.Get<GameManager>();
        if (gameManager != null)
        {
            gameManager.OnStateChanged -= HandleStateChanged;
        }
    }

    private void HandleStateChanged(BaseState state)
    {
        if (state != BaseState.Exploration)
        {
            DeselectCurrent();
        }
    }

    private void Update()
    {
        var gameManager = ServiceLocator.Get<GameManager>();
        if (gameManager != null && !gameManager.IsExploring()) return;

        var mouse = Mouse.current;
        if (mouse == null) return;

        if (mouse.leftButton.wasPressedThisFrame)
        {
            if (UnityEngine.EventSystems.EventSystem.current != null &&
                UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject())
            {
                return;
            }

            TrySelectBuilding(mouse.position.ReadValue());
        }
    }

    private void TrySelectBuilding(Vector2 mouseScreenPos)
    {
        if (Camera.main == null) return;

        Ray ray = Camera.main.ScreenPointToRay(mouseScreenPos);
        RaycastHit hit;

        bool hasHit = buildingLayer.value != 0
            ? Physics.Raycast(ray, out hit, 1000f, buildingLayer)
            : Physics.Raycast(ray, out hit, 1000f);

        if (hasHit)
        {
            BuildingObject clickedBuilding = hit.collider.GetComponentInParent<BuildingObject>();

            if (clickedBuilding != null)
            {
                if (currentSelectedBuilding == clickedBuilding) return;

                DeselectCurrent();

                currentSelectedBuilding = clickedBuilding;
                currentSelectedBuilding.SetSelected(true, selectedMaterial);

                var uiManager = ServiceLocator.Get<UIManager>();
                if (uiManager != null)
                {
                    uiManager.SetSelectedBuildingForRelocation(currentSelectedBuilding);
                    uiManager.SetSelectedBuildingForCollect(currentSelectedBuilding.GetComponent<ResourceGeneratorBuilding>());
                }
            }
            else
            {
                DeselectCurrent();
            }
        }
        else
        {
            DeselectCurrent();
        }
    }

    public void DeselectCurrent()
    {
        if (currentSelectedBuilding != null)
        {
            currentSelectedBuilding.SetSelected(false);
            currentSelectedBuilding = null;
        }

        var uiManager = ServiceLocator.Get<UIManager>();
        if (uiManager != null)
        {
            uiManager.ClearSelectedBuildingForRelocation();
            uiManager.ClearSelectedBuildingForCollect();
        }
    }
}