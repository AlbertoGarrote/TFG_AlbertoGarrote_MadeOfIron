using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class TropaCatalogoEntry
{
    public string idTropa;
    public GameObject prefabTropa;
    [Min(1)] public int costeEspacio = 1;
    public int nivelDesbloqueo = 1;
}

[Serializable]
public class TropaEnPeloton
{
    public string idTropa;
    public int cantidad;
}

[Serializable]
public class PelotonConfig
{
    public int platoonId = 1;
    public string nombrePeloton = "Pelotón 1";
    public List<TropaEnPeloton> tropas = new List<TropaEnPeloton>();
}

[Serializable]
public class PelotonDespliegueData
{
    public int platoonId;
    public Dictionary<string, int> tropas = new Dictionary<string, int>();
}

public class ArmyManager : MonoBehaviour
{
    [Header("Catálogo de Tropas")]
    public List<TropaCatalogoEntry> catalogoTropas = new List<TropaCatalogoEntry>();

    [Header("Pelotones (Hasta 4)")]
    public List<PelotonConfig> pelotones = new List<PelotonConfig>();
    [SerializeField] private int pelotonActivoIndex = 0;

    [Header("Reglas de Progresión por Nivel")]
    [Min(1)] public int capacidadBasePorPeloton = 10;
    [Min(0)] public int incrementoCapacidadPorNivel = 2;

    public event Action OnPelotonesChanged;

    private void Awake()
    {
        ServiceLocator.Register(this);
        EnsureDefaultPlatoons();
    }

    private void Start()
    {
        if (!IsPlatoonUnlocked(pelotonActivoIndex))
        {
            pelotonActivoIndex = 0;
        }
        NotificarCambio();
    }

    private void OnDestroy()
    {
        ServiceLocator.Unregister<ArmyManager>();
    }

    private void EnsureDefaultPlatoons()
    {
        if (pelotones.Count == 0)
        {
            for (int i = 1; i <= 4; i++)
            {
                pelotones.Add(new PelotonConfig
                {
                    platoonId = i,
                    nombrePeloton = $"Pelotón {i}"
                });
            }
        }
    }

    public int GetPlayerLevel()
    {
        var gm = ServiceLocator.Get<GameManager>();
        return gm != null ? Mathf.Max(1, gm.GetPlayerLevel()) : 1;
    }

    public int GetMaxUnlockedPlatoons()
    {
        int level = GetPlayerLevel();
        if (level >= 5) return 4;
        if (level >= 3) return 3;
        return 2;
    }

    public int GetMaxCapacityPerPlatoon()
    {
        int level = GetPlayerLevel();
        return capacidadBasePorPeloton + Mathf.Max(0, level - 1) * incrementoCapacidadPorNivel;
    }

    public bool IsPlatoonUnlocked(int platoonIndex)
    {
        return platoonIndex >= 0 && platoonIndex < GetMaxUnlockedPlatoons();
    }

    public int GetPelotonActivoIndex() => pelotonActivoIndex;

    public void SeleccionarPelotonActivo(int platoonIndex)
    {
        if (IsPlatoonUnlocked(platoonIndex))
        {
            pelotonActivoIndex = platoonIndex;
            NotificarCambio();
        }
    }

    public int GetEspacioTropa(string idTropa)
    {
        foreach (var entry in catalogoTropas)
        {
            if (entry != null && entry.idTropa == idTropa)
            {
                return Mathf.Max(1, entry.costeEspacio);
            }
        }
        return 1;
    }

    public int GetEspacioUsado(int platoonIndex)
    {
        if (platoonIndex < 0 || platoonIndex >= pelotones.Count) return 0;

        int total = 0;
        foreach (var t in pelotones[platoonIndex].tropas)
        {
            if (t != null && t.cantidad > 0)
            {
                total += t.cantidad * GetEspacioTropa(t.idTropa);
            }
        }
        return total;
    }

    public int GetCantidadEnPeloton(int platoonIndex, string idTropa)
    {
        if (platoonIndex < 0 || platoonIndex >= pelotones.Count) return 0;

        var existente = pelotones[platoonIndex].tropas.Find(t => t != null && t.idTropa == idTropa);
        return existente != null ? existente.cantidad : 0;
    }

    public bool PuedeAnadirTropa(int platoonIndex, string idTropa)
    {
        if (!IsPlatoonUnlocked(platoonIndex)) return false;

        var entry = catalogoTropas.Find(e => e != null && e.idTropa == idTropa);
        if (entry == null) return false;
        if (GetPlayerLevel() < entry.nivelDesbloqueo) return false;

        int coste = Mathf.Max(1, entry.costeEspacio);
        return GetEspacioUsado(platoonIndex) + coste <= GetMaxCapacityPerPlatoon();
    }

    public bool PuedeQuitarTropa(int platoonIndex, string idTropa)
    {
        if (!IsPlatoonUnlocked(platoonIndex)) return false;
        return GetCantidadEnPeloton(platoonIndex, idTropa) > 0;
    }

    public void IncrementarTropaEnPeloton(int platoonIndex, string idTropa)
    {
        if (!PuedeAnadirTropa(platoonIndex, idTropa)) return;

        var peloton = pelotones[platoonIndex];
        var existente = peloton.tropas.Find(t => t.idTropa == idTropa);
        if (existente != null)
        {
            existente.cantidad++;
        }
        else
        {
            peloton.tropas.Add(new TropaEnPeloton { idTropa = idTropa, cantidad = 1 });
        }

        NotificarCambio();
    }

    public void DecrementarTropaEnPeloton(int platoonIndex, string idTropa)
    {
        if (!PuedeQuitarTropa(platoonIndex, idTropa)) return;

        var peloton = pelotones[platoonIndex];
        var existente = peloton.tropas.Find(t => t.idTropa == idTropa);
        if (existente != null && existente.cantidad > 0)
        {
            existente.cantidad--;
            if (existente.cantidad == 0)
            {
                peloton.tropas.Remove(existente);
            }

            NotificarCambio();
        }
    }

    private void NotificarCambio()
    {
        ServiceLocator.Get<UIManager>()?.ActualizarEstadoBotonAtaque();
        OnPelotonesChanged?.Invoke();
    }

    public bool TieneTropasSeleccionadas()
    {
        int maxUnlocked = GetMaxUnlockedPlatoons();
        for (int i = 0; i < maxUnlocked && i < pelotones.Count; i++)
        {
            if (GetEspacioUsado(i) > 0) return true;
        }
        return false;
    }

    public List<PelotonDespliegueData> ObtenerPelotonesParaBatalla()
    {
        List<PelotonDespliegueData> resultado = new List<PelotonDespliegueData>();
        int maxUnlocked = GetMaxUnlockedPlatoons();

        for (int i = 0; i < maxUnlocked && i < pelotones.Count; i++)
        {
            var p = pelotones[i];
            var data = new PelotonDespliegueData { platoonId = p.platoonId };

            foreach (var t in p.tropas)
            {
                if (t != null && t.cantidad > 0)
                {
                    data.tropas[t.idTropa] = t.cantidad;
                }
            }

            if (data.tropas.Count > 0)
            {
                resultado.Add(data);
            }
        }

        return resultado;
    }

    public Dictionary<string, int> ObtenerTropasSeleccionadas()
    {
        Dictionary<string, int> resultado = new Dictionary<string, int>();
        foreach (var peloton in ObtenerPelotonesParaBatalla())
        {
            foreach (var kvp in peloton.tropas)
            {
                if (resultado.ContainsKey(kvp.Key)) resultado[kvp.Key] += kvp.Value;
                else resultado[kvp.Key] = kvp.Value;
            }
        }
        return resultado;
    }
}