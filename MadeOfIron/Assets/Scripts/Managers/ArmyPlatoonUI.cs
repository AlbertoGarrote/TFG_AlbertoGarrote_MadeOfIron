using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class ArmyPlatoonUI : MonoBehaviour
{
    [Header("Subvistas del Menú")]
    public GameObject platoonsListView;    // Contenedor de los 4 botones de pelotones
    public GameObject platoonDetailView;   // Vista del pelotón (empieza desactivada en escena)

    [Header("Botones de los 4 Pelotones")]
    public List<Button> platoonButtons = new List<Button>();

    [Header("Cabecera de la Vista de Pelotón")]
    public TextMeshProUGUI selectedPlatoonTitleText; // Ej. "Pelotón 1"
    public TextMeshProUGUI capacityText;             // Ej. "15/20"
    public Button backToPlatoonsButton;              // Botón para volver atrás

    [Header("Lista Dinámica de Tropas")]
    public Transform troopRowsContainer;
    public GameObject troopRowPrefab;

    private readonly List<GameObject> spawnedRows = new List<GameObject>();
    private readonly Dictionary<string, TextMeshProUGUI> nameTextsByTroop = new Dictionary<string, TextMeshProUGUI>();
    private readonly Dictionary<string, TextMeshProUGUI> countTextsByTroop = new Dictionary<string, TextMeshProUGUI>();
    private readonly Dictionary<string, Button> addButtonsByTroop = new Dictionary<string, Button>();
    private readonly Dictionary<string, Button> removeButtonsByTroop = new Dictionary<string, Button>();

    private bool isInsidePlatoonDetail = false;
    private Coroutine rebuildCoroutine;

    private void Awake()
    {
        if (backToPlatoonsButton != null)
        {
            backToPlatoonsButton.onClick.RemoveAllListeners();
            backToPlatoonsButton.onClick.AddListener(ShowPlatoonsList);
        }
    }

    private void OnEnable()
    {
        var armyManager = ServiceLocator.Get<ArmyManager>();
        if (armyManager != null)
        {
            armyManager.OnPelotonesChanged += RefreshAll;
        }

        isInsidePlatoonDetail = false;

        SetupPlatoonButtons();
        BuildTroopRows();
        UpdateViewVisibility();
        RefreshAll();
    }

    private void OnDisable()
    {
        var armyManager = ServiceLocator.Get<ArmyManager>();
        if (armyManager != null)
        {
            armyManager.OnPelotonesChanged -= RefreshAll;
        }

        if (rebuildCoroutine != null)
        {
            StopCoroutine(rebuildCoroutine);
            rebuildCoroutine = null;
        }
    }

    public void ShowPlatoonsList()
    {
        isInsidePlatoonDetail = false;
        UpdateViewVisibility();
        RefreshAll();
    }

    public void OpenPlatoonDetail(int platoonIndex)
    {
        var armyManager = ServiceLocator.Get<ArmyManager>();
        if (armyManager == null || !armyManager.IsPlatoonUnlocked(platoonIndex)) return;

        armyManager.SeleccionarPelotonActivo(platoonIndex);
        isInsidePlatoonDetail = true;
        UpdateViewVisibility();
        RefreshAll();
        TriggerLayoutRebuild();
    }

    private void UpdateViewVisibility()
    {
        if (platoonsListView != null)
        {
            platoonsListView.SetActive(!isInsidePlatoonDetail);
        }

        if (platoonDetailView != null)
        {
            platoonDetailView.SetActive(isInsidePlatoonDetail);
        }
    }

    private void TriggerLayoutRebuild()
    {
        if (!isActiveAndEnabled) return;

        if (rebuildCoroutine != null)
        {
            StopCoroutine(rebuildCoroutine);
        }
        rebuildCoroutine = StartCoroutine(RebuildLayoutNextFrame());
    }

    private IEnumerator RebuildLayoutNextFrame()
    {
        yield return null;

        Canvas.ForceUpdateCanvases();

        if (troopRowsContainer is RectTransform containerRect)
        {
            LayoutRebuilder.ForceRebuildLayoutImmediate(containerRect);
        }

        if (platoonDetailView != null && platoonDetailView.transform is RectTransform detailRect)
        {
            LayoutRebuilder.ForceRebuildLayoutImmediate(detailRect);
        }

        rebuildCoroutine = null;
    }

    private void SetupPlatoonButtons()
    {
        for (int i = 0; i < platoonButtons.Count; i++)
        {
            Button btn = platoonButtons[i];
            if (btn == null) continue;

            int capturedIndex = i;
            btn.onClick.RemoveAllListeners();
            btn.onClick.AddListener(() => OpenPlatoonDetail(capturedIndex));
        }
    }

    private void BuildTroopRows()
    {
        foreach (var go in spawnedRows)
        {
            if (go != null) Destroy(go);
        }
        spawnedRows.Clear();
        nameTextsByTroop.Clear();
        countTextsByTroop.Clear();
        addButtonsByTroop.Clear();
        removeButtonsByTroop.Clear();

        var armyManager = ServiceLocator.Get<ArmyManager>();
        if (armyManager == null || troopRowsContainer == null || troopRowPrefab == null) return;

        foreach (var entry in armyManager.catalogoTropas)
        {
            if (entry == null || string.IsNullOrEmpty(entry.idTropa)) continue;

            GameObject row = Instantiate(troopRowPrefab, troopRowsContainer);
            spawnedRows.Add(row);

            TextMeshProUGUI nameText = row.transform.Find("TroopNameText")?.GetComponent<TextMeshProUGUI>();
            if (nameText == null)
            {
                nameText = row.GetComponentInChildren<TextMeshProUGUI>();
            }
            if (nameText != null)
            {
                nameTextsByTroop[entry.idTropa] = nameText;
            }

            TextMeshProUGUI countText = row.transform.Find("CountText")?.GetComponent<TextMeshProUGUI>();
            if (countText != null)
            {
                countTextsByTroop[entry.idTropa] = countText;
            }

            Button addBtn = row.transform.Find("AddButton")?.GetComponent<Button>();
            if (addBtn != null)
            {
                string id = entry.idTropa;
                addBtn.onClick.RemoveAllListeners();
                addBtn.onClick.AddListener(() =>
                {
                    var am = ServiceLocator.Get<ArmyManager>();
                    if (am != null)
                    {
                        am.IncrementarTropaEnPeloton(am.GetPelotonActivoIndex(), id);
                    }
                });
                addButtonsByTroop[entry.idTropa] = addBtn;
            }

            Button removeBtn = row.transform.Find("RemoveButton")?.GetComponent<Button>();
            if (removeBtn != null)
            {
                string id = entry.idTropa;
                removeBtn.onClick.RemoveAllListeners();
                removeBtn.onClick.AddListener(() =>
                {
                    var am = ServiceLocator.Get<ArmyManager>();
                    if (am != null)
                    {
                        am.DecrementarTropaEnPeloton(am.GetPelotonActivoIndex(), id);
                    }
                });
                removeButtonsByTroop[entry.idTropa] = removeBtn;
            }
        }
    }

    public void RefreshAll()
    {
        var armyManager = ServiceLocator.Get<ArmyManager>();
        if (armyManager == null) return;

        int playerLevel = armyManager.GetPlayerLevel();
        int activeIdx = armyManager.GetPelotonActivoIndex();
        int maxCap = armyManager.GetMaxCapacityPerPlatoon();
        int usedCap = armyManager.GetEspacioUsado(activeIdx);
        bool activeUnlocked = armyManager.IsPlatoonUnlocked(activeIdx);

        if (isInsidePlatoonDetail && !activeUnlocked)
        {
            isInsidePlatoonDetail = false;
            UpdateViewVisibility();
        }

        for (int i = 0; i < platoonButtons.Count; i++)
        {
            Button btn = platoonButtons[i];
            if (btn == null) continue;

            bool unlocked = armyManager.IsPlatoonUnlocked(i);
            btn.interactable = unlocked;

            TextMeshProUGUI btnLabel = btn.GetComponentInChildren<TextMeshProUGUI>();
            if (btnLabel != null)
            {
                int pUsed = armyManager.GetEspacioUsado(i);
                btnLabel.text = unlocked
                    ? $"Pelotón {i + 1} ({pUsed}/{maxCap})"
                    : $"Pelotón {i + 1} (Bloqueado)";
            }
        }

        if (selectedPlatoonTitleText != null)
        {
            selectedPlatoonTitleText.text = $"Pelotón {activeIdx + 1}";
        }

        if (capacityText != null)
        {
            capacityText.text = $"{usedCap}/{maxCap}";
        }

        foreach (var entry in armyManager.catalogoTropas)
        {
            if (entry == null || string.IsNullOrEmpty(entry.idTropa)) continue;

            string id = entry.idTropa;
            bool troopUnlocked = playerLevel >= entry.nivelDesbloqueo;
            int qty = armyManager.GetCantidadEnPeloton(activeIdx, id);

            if (nameTextsByTroop.TryGetValue(id, out TextMeshProUGUI nText) && nText != null)
            {
                nText.text = troopUnlocked
                    ? $"{id} (Espacio: {entry.costeEspacio})"
                    : $"{id} [Bloqueada - Nv.{entry.nivelDesbloqueo}]";
            }

            if (countTextsByTroop.TryGetValue(id, out TextMeshProUGUI cText) && cText != null)
            {
                cText.text = qty.ToString();
            }

            if (addButtonsByTroop.TryGetValue(id, out Button addBtn) && addBtn != null)
            {
                addBtn.interactable = troopUnlocked && armyManager.PuedeAnadirTropa(activeIdx, id);
            }

            if (removeButtonsByTroop.TryGetValue(id, out Button remBtn) && remBtn != null)
            {
                remBtn.interactable = armyManager.PuedeQuitarTropa(activeIdx, id);
            }
        }
    }
}