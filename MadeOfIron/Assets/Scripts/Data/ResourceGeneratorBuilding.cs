using System;
using UnityEngine;

[RequireComponent(typeof(BuildingObject))]
public class ResourceGeneratorBuilding : MonoBehaviour
{
    private BuildingObject buildingObject;
    private float storedResources;

    public event Action<int> OnStoredResourcesChanged;

    public int StoredInt => Mathf.FloorToInt(storedResources);

    public int Capacity
    {
        get
        {
            if (buildingObject != null && buildingObject.buildingData != null)
            {
                return Mathf.Max(1, buildingObject.buildingData.capacidadMaximaRecursos);
            }
            return 100;
        }
    }

    public bool CanGenerate
    {
        get
        {
            var data = buildingObject != null ? buildingObject.buildingData : null;
            return data != null && data.generaRecursos && data.recursosPorSegundo > 0f;
        }
    }

    private void Awake()
    {
        buildingObject = GetComponent<BuildingObject>();
    }

    private void Update()
    {
        if (!CanGenerate) return;

        int maxCap = Capacity;
        if (storedResources >= maxCap) return;

        int previousInt = StoredInt;
        float rate = buildingObject.buildingData.recursosPorSegundo;
        storedResources = Mathf.Min(maxCap, storedResources + rate * Time.deltaTime);

        int currentInt = StoredInt;
        if (currentInt != previousInt)
        {
            OnStoredResourcesChanged?.Invoke(currentInt);
        }
    }

    public void AddOfflineResources(float amount)
    {
        if (!CanGenerate || amount <= 0f) return;

        int previousInt = StoredInt;
        storedResources = Mathf.Min(Capacity, storedResources + amount);

        if (StoredInt != previousInt)
        {
            OnStoredResourcesChanged?.Invoke(StoredInt);
        }
    }

    public int CollectResources()
    {
        int amountToCollect = StoredInt;
        if (amountToCollect <= 0) return 0;

        storedResources = Mathf.Max(0f, storedResources - amountToCollect);
        OnStoredResourcesChanged?.Invoke(StoredInt);
        return amountToCollect;
    }
}