using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class SelectionManager : MonoBehaviour
{
    public static SelectionManager Instance { get; private set; }

    [Header("Configuración de Capas")]
    public LayerMask groundLayer;
    public LayerMask unitLayer;
    public LayerMask buildingLayer;

    [Header("Ajustes Visuales de la Caja de Selección")]
    public Color boxFillColor = new Color(0.8f, 0.8f, 0.95f, 0.25f);
    public Color boxBorderColor = new Color(0.8f, 0.8f, 0.95f, 0.8f);

    private bool isMouseDown = false;
    private bool isDragging = false;

    private bool attackMoveArmed = false;
    private Vector3 dragStartPosition;
    private Camera mainCamera;

    private const float DRAG_THRESHOLD_SQR = 100f;

    public List<UnitController> allUnits = new List<UnitController>();
    public List<UnitController> selectedUnits = new List<UnitController>();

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

    private void OnDestroy()
    {
        if (Instance == this)
        {
            ServiceLocator.Unregister<SelectionManager>();
        }
    }

    private void Start()
    {
        mainCamera = Camera.main;
        RefreshUnitList();
    }

    public void RefreshUnitList()
    {
        allUnits.Clear();
        allUnits.AddRange(FindObjectsByType<UnitController>(FindObjectsSortMode.None));
    }

    private void Update()
    {
        if (mainCamera == null) mainCamera = Camera.main;
        if (Pointer.current == null) return;

        HandleHotkeys();

        Vector2 mousePosition = Pointer.current.position.ReadValue();

        if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
        {
            isMouseDown = true;
            isDragging = false;
            dragStartPosition = mousePosition;
        }

        if (isMouseDown && Mouse.current != null && Mouse.current.leftButton.isPressed)
        {
            if ((mousePosition - (Vector2)dragStartPosition).sqrMagnitude >= DRAG_THRESHOLD_SQR)
            {
                isDragging = true;
            }
        }

        if (isMouseDown && Mouse.current != null && Mouse.current.leftButton.wasReleasedThisFrame)
        {
            if (isDragging)
            {
                BoxSelect(mousePosition);
            }
            else
            {
                SingleSelect(mousePosition);
            }

            isMouseDown = false;
            isDragging = false;
        }

        var kb = Keyboard.current;
        if (kb != null && kb.eKey.wasPressedThisFrame && selectedUnits.Count > 0)
        {
            attackMoveArmed = true;
        }

        if (Mouse.current != null && Mouse.current.rightButton.wasPressedThisFrame)
        {
            CommandSelectedUnits(mousePosition);
        }
    }

    private void HandleHotkeys()
    {
        var kb = Keyboard.current;
        if (kb == null) return;

        if (kb.digit1Key.wasPressedThisFrame) SelectPlatoon(1);
        else if (kb.digit2Key.wasPressedThisFrame) SelectPlatoon(2);
        else if (kb.digit3Key.wasPressedThisFrame) SelectPlatoon(3);
        else if (kb.digit4Key.wasPressedThisFrame) SelectPlatoon(4);
    }

    public void SelectPlatoon(int platoonId)
    {
        DeselectAll();
        allUnits.RemoveAll(u => u == null);

        foreach (UnitController unit in allUnits)
        {
            if (unit.PlatoonId == platoonId)
            {
                SelectUnit(unit);
            }
        }
    }

    private void SingleSelect(Vector2 screenPosition)
    {
        DeselectAll();
        allUnits.RemoveAll(u => u == null);

        Ray ray = mainCamera.ScreenPointToRay(screenPosition);

        if (Physics.SphereCast(ray, 0.3f, out RaycastHit hit, 500f, unitLayer))
        {
            UnitController clickedUnit = hit.collider.GetComponentInParent<UnitController>();
            if (clickedUnit != null)
            {
                int targetPlatoon = clickedUnit.PlatoonId;
                foreach (UnitController unit in allUnits)
                {
                    if (unit.PlatoonId == targetPlatoon)
                    {
                        SelectUnit(unit);
                    }
                }
            }
        }
    }

    private void BoxSelect(Vector2 screenPosition)
    {
        DeselectAll();
        allUnits.RemoveAll(u => u == null);

        Bounds viewportBounds = UtilsUI.GetViewportBounds(mainCamera, dragStartPosition, screenPosition);
        HashSet<int> platoonsInBox = new HashSet<int>();

        foreach (UnitController unit in allUnits)
        {
            if (viewportBounds.Contains(mainCamera.WorldToViewportPoint(unit.transform.position)))
            {
                platoonsInBox.Add(unit.PlatoonId);
            }
        }

        if (platoonsInBox.Count == 0) return;

        foreach (UnitController unit in allUnits)
        {
            if (platoonsInBox.Contains(unit.PlatoonId))
            {
                SelectUnit(unit);
            }
        }
    }

    private void CommandSelectedUnits(Vector2 screenPosition)
    {
        selectedUnits.RemoveAll(u => u == null);
        if (selectedUnits.Count == 0) return;

        Ray ray = mainCamera.ScreenPointToRay(screenPosition);

        // PRIORIDAD 1: Clic derecho sobre un edificio atacable
        if (Physics.Raycast(ray, out RaycastHit buildingHit, 500f, buildingLayer))
        {
            BuildingHealth targetHealth = buildingHit.collider.GetComponentInParent<BuildingHealth>();
            if (targetHealth != null)
            {
                attackMoveArmed = false;
                foreach (UnitController unit in selectedUnits)
                {
                    unit.AttackTarget(targetHealth.transform);
                }
                return;
            }
        }

        // PRIORIDAD 2: Clic derecho sobre el suelo (Normal o Attack-Move con 'A')
        if (Physics.Raycast(ray, out RaycastHit groundHit, 500f, groundLayer))
        {
            bool useAttackMove = attackMoveArmed;
            attackMoveArmed = false;

            List<UnitController> ordered = new List<UnitController>(selectedUnits);
            ordered.Sort((a, b) => PlatoonFormationHelper.GetFrontlinePriority(a)
                .CompareTo(PlatoonFormationHelper.GetFrontlinePriority(b)));

            float avgSpeed = PlatoonFormationHelper.CalculateAverageSpeed(ordered);
            Vector3 refOrigin = ordered.Count > 0 ? ordered[0].transform.position : groundHit.point;
            List<Vector3> slots = PlatoonFormationHelper.ComputeRectangleFormation(ordered, refOrigin, groundHit.point);

            for (int i = 0; i < ordered.Count; i++)
            {
                ordered[i].SetPlatoonMarchSpeed(avgSpeed);
                if (useAttackMove)
                {
                    ordered[i].AttackMoveToDestination(slots[i]);
                }
                else
                {
                    ordered[i].MoveToDestination(slots[i]);
                }
            }
        }
    }

    private Vector3 GetFormationOffset(int index, int totalCount)
    {
        if (totalCount <= 1) return Vector3.zero;

        float spacing = 1.2f;
        int rows = Mathf.CeilToInt(Mathf.Sqrt(totalCount));
        int row = index / rows;
        int col = index % rows;

        return new Vector3((col - rows / 2f) * spacing, 0f, (row - rows / 2f) * spacing);
    }

    private void SelectUnit(UnitController unit)
    {
        if (!selectedUnits.Contains(unit))
        {
            selectedUnits.Add(unit);
            unit.SetSelected(true);
        }
    }

    public void DeselectAll()
    {
        foreach (UnitController unit in selectedUnits)
        {
            if (unit != null) unit.SetSelected(false);
        }
        selectedUnits.Clear();
    }

    private void OnGUI()
    {
        if (isDragging && Pointer.current != null)
        {
            Vector2 currentMouse = Pointer.current.position.ReadValue();
            Rect rect = UtilsUI.GetScreenRect(dragStartPosition, currentMouse);

            UtilsUI.DrawScreenRect(rect, boxFillColor);
            UtilsUI.DrawScreenRectBorder(rect, 2f, boxBorderColor);
        }
    }
}