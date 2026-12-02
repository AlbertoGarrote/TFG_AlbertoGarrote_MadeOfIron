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
        // Suscribirse a cambios de estado mediante el ServiceLocator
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
        // Si salimos de Exploración, quitamos cualquier selección activa
        if (state != BaseState.Exploration)
        {
            DeselectCurrent();
        }
    }

    private void Update()
    {
        // Solo permitir selección si estamos estrictamente en MODO EXPLORACIÓN
        var gameManager = ServiceLocator.Get<GameManager>();
        if (gameManager != null && !gameManager.IsExploring()) return;

        var mouse = Mouse.current;
        if (mouse == null) return;

        if (mouse.leftButton.wasPressedThisFrame)
        {
            // Ignorar clics sobre elementos de la interfaz de usuario (UI)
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
        Ray ray = Camera.main.ScreenPointToRay(mouseScreenPos);
        RaycastHit hit;

        if (Physics.Raycast(ray, out hit, 1000f))
        {
            // Buscar si el objeto impactado o alguno de sus padres tiene el componente BuildingObject
            BuildingObject clickedBuilding = hit.collider.GetComponentInParent<BuildingObject>();

            if (clickedBuilding != null)
            {
                // Si hacemos clic en el mismo edificio seleccionado, no hacemos nada
                if (currentSelectedBuilding == clickedBuilding) return;

                // Deseleccionar el anterior
                DeselectCurrent();

                // Seleccionar el nuevo y notificar a UIManager para mostrar el botón "Recolocar"
                currentSelectedBuilding = clickedBuilding;
                currentSelectedBuilding.SetSelected(true, selectedMaterial);

                var uiManager = ServiceLocator.Get<UIManager>();
                if (uiManager != null)
                {
                    uiManager.SetSelectedBuildingForRelocation(currentSelectedBuilding);
                }
            }
            else
            {
                // Si hacemos clic en el terreno o suelo sin edificio, deseleccionamos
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
        }
    }
}