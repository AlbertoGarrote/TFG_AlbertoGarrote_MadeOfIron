using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.AI;
using Unity.AI.Navigation;
using TMPro;
using UnityEngine.SceneManagement;

[System.Serializable]
public struct TropaPrefabData
{
    public string idTropa;
    public GameObject prefab;
}

public class AttackSceneManager : MonoBehaviour
{
    private const int ExpPorEdificioObjetivo = 5;

    [Header("Catálogo de Prefabs de Tropas para la Batalla")]
    [SerializeField] private List<TropaPrefabData> catalogoPrefabsTropas = new List<TropaPrefabData>();

    [Header("UI de Batalla y Progreso")]
    [SerializeField] private TextMeshProUGUI textoTemporizador;
    [SerializeField] private TextMeshProUGUI textoPorcentajeDestruccion;
    [SerializeField] private TextMeshProUGUI textoBotinActual;
    [SerializeField] private TextMeshProUGUI textoBotinMaximo;

    [SerializeField] private GameObject panelFinBatalla;
    [SerializeField] private TextMeshProUGUI textoResultadoFinBatalla;
    [SerializeField] private TextMeshProUGUI textoBotiginRobadoFinal;
    [SerializeField] private float duracionBatallaSegundos = 60f;

    [Header("Economía de Ataque Real")]
    private int recursosTotalesBaseEnemiga = 0;
    private string usernameDefensor = "";

    private float tiempoRestante;
    private bool batallaTerminada = false;

    private int totalEdificiosObjetivo = 0;
    private int edificiosDestruidos = 0;
    private int expGanadaEnBatalla = 0;

    private int botinMaximoPosible = 0;

    private int unidadesVivas = 0;
    private bool unidadesYaSpawneadas = false;

    [Header("Formación de Spawn por Pelotón")]
    [SerializeField] private float formationUnitSpacing = 1.55f;
    [SerializeField] private float platoonAnchorSpacing = 6.5f;
    [SerializeField] private bool aplicarVelocidadMediaPelotonAlSpawn = false;

    private GridPlacementManager GetPlacementManager()
    {
        return ServiceLocator.Get<GridPlacementManager>();
    }

    private NavMeshSurface GetNavMeshSurface()
    {
        NavMeshSurface surface = GetComponent<NavMeshSurface>();
        if (surface == null)
        {
            surface = FindFirstObjectByType<NavMeshSurface>();
        }
        return surface;
    }

    private IEnumerator Start()
    {
        if (panelFinBatalla != null) panelFinBatalla.SetActive(false);
        tiempoRestante = duracionBatallaSegundos;
        expGanadaEnBatalla = 0;

        yield return null;

        BakeNavMesh();

        string jsonToLoad = "";
        var gameManager = ServiceLocator.Get<GameManager>();
        if (gameManager != null && !string.IsNullOrEmpty(gameManager.BaseToAttackJson))
        {
            jsonToLoad = gameManager.BaseToAttackJson;
        }

        if (!string.IsNullOrEmpty(jsonToLoad))
        {
            LoadBaseAndEconomyFromJSON(jsonToLoad);
        }
        else
        {
            recursosTotalesBaseEnemiga = 2000;
        }

        botinMaximoPosible = Mathf.RoundToInt(recursosTotalesBaseEnemiga * 0.30f);

        CalcularEdificiosObjetivo();

        GridPlacementManager pManager = GetPlacementManager();
        if (pManager != null)
        {
            pManager.enabled = false;
        }

        SpawnUnitsFromSelection();
        StartCoroutine(BucleTemporizador());
    }

    private void LoadBaseAndEconomyFromJSON(string jsonContent)
    {
        try
        {
            PlayerData playerDataEnemigo = JsonUtility.FromJson<PlayerData>(jsonContent);
            if (playerDataEnemigo != null)
            {
                recursosTotalesBaseEnemiga = playerDataEnemigo.recursos;
                usernameDefensor = playerDataEnemigo.username;
                Debug.Log($"[AttackSceneManager] Base enemiga cargada de '{usernameDefensor}'. Recursos totales del rival: {recursosTotalesBaseEnemiga}");
            }
        }
        catch (System.Exception e)
        {
            Debug.LogError($"[AttackSceneManager] Error al leer los datos de economía del enemigo: {e.Message}");
            recursosTotalesBaseEnemiga = 2000;
        }

        GridPlacementManager pManager = GetPlacementManager();
        if (pManager == null) return;

        GridSaveData saveDataGrid = JsonUtility.FromJson<GridSaveData>(jsonContent);
        if (saveDataGrid == null || saveDataGrid.placedBuildings == null) return;

        pManager.ClearGrid();

        var catalogMap = new Dictionary<string, BuildingItemSO>();
        foreach (var item in pManager.buildingCatalog)
        {
            if (item == null) continue;
            string key = !string.IsNullOrEmpty(item.buildingId) ? item.buildingId : item.name;
            if (!catalogMap.ContainsKey(key)) catalogMap.Add(key, item);
        }

        foreach (var bData in saveDataGrid.placedBuildings)
        {
            if (catalogMap.TryGetValue(bData.buildingId, out BuildingItemSO buildingSO))
            {
                pManager.PlaceBuildingFromData(buildingSO, bData.gridX, bData.gridZ);
            }
        }
    }

    private void CalcularEdificiosObjetivo()
    {
        totalEdificiosObjetivo = 0;
        edificiosDestruidos = 0;

        BuildingHealth[] todosLosEdificios = FindObjectsByType<BuildingHealth>(FindObjectsSortMode.None);

        foreach (var edificio in todosLosEdificios)
        {
            BuildingObject bObj = edificio.GetComponent<BuildingObject>();
            if (bObj != null && bObj.buildingData != null)
            {
                if (!bObj.buildingData.ignoraPorcentajeDestruccion)
                {
                    totalEdificiosObjetivo++;
                    edificio.OnBuildingDestroyed += RegistrarEdificioDestruido;
                }
            }
        }

        ActualizarUIProgresoYBotin();
    }

    private void RegistrarEdificioDestruido(BuildingHealth edificioRoto)
    {
        edificioRoto.OnBuildingDestroyed -= RegistrarEdificioDestruido;
        edificiosDestruidos++;
        expGanadaEnBatalla += ExpPorEdificioObjetivo;
        ActualizarUIProgresoYBotin();

        if (totalEdificiosObjetivo > 0 && edificiosDestruidos >= totalEdificiosObjetivo)
        {
            CompletarVictoria();
        }
    }

    private float ObtenerPorcentajeActual()
    {
        if (totalEdificiosObjetivo <= 0) return 0f;
        return ((float)edificiosDestruidos / totalEdificiosObjetivo) * 100f;
    }

    private int CalcularBotinActual()
    {
        float porcentaje = ObtenerPorcentajeActual();
        float proporcionRobo = (porcentaje / 100f) * 0.30f;
        return Mathf.RoundToInt(recursosTotalesBaseEnemiga * proporcionRobo);
    }

    private void ActualizarUIProgresoYBotin()
    {
        float porcentaje = ObtenerPorcentajeActual();
        int botinActual = CalcularBotinActual();

        if (textoPorcentajeDestruccion != null)
        {
            textoPorcentajeDestruccion.text = $"Destrucción: {Mathf.RoundToInt(porcentaje)}%";
        }

        if (textoBotinActual != null)
        {
            textoBotinActual.text = $"Robado: {botinActual}";
        }

        if (textoBotinMaximo != null)
        {
            textoBotinMaximo.text = $"Máximo a robar: {botinMaximoPosible}";
        }
    }

    private void CompletarVictoria()
    {
        if (batallaTerminada) return;
        batallaTerminada = true;

        if (textoResultadoFinBatalla != null)
        {
            textoResultadoFinBatalla.text = "¡Victoria Total!";
        }

        FinalizarBatallaConBotin();
    }

    private void FinalizarBatallaConBotin()
    {
        DefenseTurret[] turrets = FindObjectsByType<DefenseTurret>(FindObjectsSortMode.None);
        foreach (var turret in turrets)
        {
            if (turret != null)
            {
                turret.enabled = false;
            }
        }

        int recursosRobados = CalcularBotinActual();

        var gameManager = GameManager.Instance;
        if (gameManager != null)
        {
            gameManager.AñadirRecursos(recursosRobados);
            gameManager.AñadirExp(expGanadaEnBatalla);
        }

        if (!string.IsNullOrEmpty(usernameDefensor) && recursosRobados > 0)
        {
            RestarRecursosAJugadorDefensor(usernameDefensor, recursosRobados);
        }

        if (textoBotiginRobadoFinal != null)
        {
            textoBotiginRobadoFinal.text = $"¡Has conseguido {recursosRobados} recursos robados y {expGanadaEnBatalla} XP!";
        }

        if (panelFinBatalla != null)
        {
            panelFinBatalla.SetActive(true);
        }
    }

    private void RestarRecursosAJugadorDefensor(string username, int cantidadRestar)
    {
        string safeUsername = username.Trim().ToLower();
        string filePath = Path.Combine(Application.persistentDataPath, $"save_{safeUsername}.json");

        if (File.Exists(filePath))
        {
            string jsonContent = File.ReadAllText(filePath);
            PlayerData defensorData = JsonUtility.FromJson<PlayerData>(jsonContent);

            if (defensorData != null)
            {
                defensorData.recursos = Mathf.Max(0, defensorData.recursos - cantidadRestar);

                string jsonOutput = JsonUtility.ToJson(defensorData, true);
                File.WriteAllText(filePath, jsonOutput);

                Debug.Log($"[AttackSceneManager] Se han descontado {cantidadRestar} recursos al defensor '{username}'. Le quedan: {defensorData.recursos}");
            }
        }
    }

    private void BakeNavMesh()
    {
        NavMeshSurface surface = GetNavMeshSurface();
        if (surface != null)
        {
            surface.overrideTileSize = true;
            surface.tileSize = 256;
            surface.overrideVoxelSize = true;
            surface.voxelSize = 0.1f;
            surface.BuildNavMesh();
        }
    }

    private void SpawnUnitsFromSelection()
    {
        var gameManager = GameManager.Instance;
        if (gameManager == null) return;

        bool tienePelotones = gameManager.pelotonesParaAtaque != null && gameManager.pelotonesParaAtaque.Count > 0;
        bool tieneTropasDiccionario = gameManager.tropasSeleccionadasParaAtaque != null && gameManager.tropasSeleccionadasParaAtaque.Count > 0;

        if (!tienePelotones && !tieneTropasDiccionario) return;

        Dictionary<string, GameObject> prefabMap = new Dictionary<string, GameObject>();
        foreach (var item in catalogoPrefabsTropas)
        {
            if (!string.IsNullOrEmpty(item.idTropa) && item.prefab != null && !prefabMap.ContainsKey(item.idTropa))
            {
                prefabMap.Add(item.idTropa, item.prefab);
            }
        }

        var pManager = GetPlacementManager();
        Vector3 spawnCenter = Vector3.zero;
        float spawnAreaSizeX = 12f;

        if (pManager != null && pManager.restrictSpawnArea)
        {
            float minX = pManager.spawnBlockStartX * pManager.cellSize;
            float minZ = pManager.spawnBlockStartZ * pManager.cellSize;
            float maxX = (pManager.spawnBlockStartX + pManager.spawnBlockWidth) * pManager.cellSize;
            float maxZ = (pManager.spawnBlockStartZ + pManager.spawnBlockLength) * pManager.cellSize;

            spawnCenter = new Vector3((minX + maxX) * 0.5f, 0f, (minZ + maxZ) * 0.5f);
            spawnAreaSizeX = Mathf.Max(4f, maxX - minX);
        }

        Vector3 formationForward = CalcularDireccionAvanceHaciaBase(spawnCenter);
        Vector3 formationRight = Vector3.Cross(Vector3.up, formationForward).normalized;
        Quaternion formationRot = Quaternion.LookRotation(formationForward, Vector3.up);

        if (tienePelotones)
        {
            int totalPelotones = gameManager.pelotonesParaAtaque.Count;

            for (int pIdx = 0; pIdx < totalPelotones; pIdx++)
            {
                PelotonDespliegueData peloton = gameManager.pelotonesParaAtaque[pIdx];
                if (peloton == null || peloton.tropas == null) continue;

                // 1. Recolectar prefabs del pelotón ordenados por rol de vanguardia
                List<GameObject> prefabsOrdenados = new List<GameObject>();
                foreach (KeyValuePair<string, int> pair in peloton.tropas)
                {
                    if (!prefabMap.TryGetValue(pair.Key, out GameObject prefabTropa) || prefabTropa == null) continue;
                    int cantidad = Mathf.Max(0, pair.Value);
                    for (int i = 0; i < cantidad; i++)
                    {
                        prefabsOrdenados.Add(prefabTropa);
                    }
                }

                if (prefabsOrdenados.Count == 0) continue;

                prefabsOrdenados.Sort((a, b) =>
                    PlatoonFormationHelper.GetPrefabFrontlinePriority(a)
                        .CompareTo(PlatoonFormationHelper.GetPrefabFrontlinePriority(b)));

                // 2. Calcular el ancla del pelotón dentro del área de spawn
                float centeredPlatoonIdx = pIdx - (totalPelotones - 1) * 0.5f;
                float maxSpread = Mathf.Max(0f, spawnAreaSizeX * 0.5f - formationUnitSpacing * 2f);
                float anchorOffset = totalPelotones > 1
                    ? Mathf.Clamp(centeredPlatoonIdx * platoonAnchorSpacing, -maxSpread, maxSpread)
                    : 0f;

                Vector3 platoonAnchor = spawnCenter + formationRight * anchorOffset;
                Vector3 anchorOnNavMesh = NavMesh.SamplePosition(platoonAnchor, out NavMeshHit anchorHit, 4f, NavMesh.AllAreas)
                    ? anchorHit.position
                    : platoonAnchor;

                // 3. Instanciar unidades del pelotón y asignar su platoonId
                List<UnitController> unitsInPlatoon = new List<UnitController>(prefabsOrdenados.Count);
                foreach (GameObject prefab in prefabsOrdenados)
                {
                    GameObject spawned = Instantiate(prefab, anchorOnNavMesh, formationRot);
                    RegistrarUnidadSpawneada(spawned, peloton.platoonId);

                    UnitController uc = spawned.GetComponent<UnitController>();
                    if (uc != null) unitsInPlatoon.Add(uc);
                }

                if (unitsInPlatoon.Count == 0) continue;

                // 4. Calcular formación Imperium real y warpear cada unidad a su slot
                List<Vector3> slots = PlatoonFormationHelper.ComputeImperiumFormation(
                    unitsInPlatoon,
                    anchorOnNavMesh,
                    formationForward,
                    formationUnitSpacing
                );

                for (int i = 0; i < unitsInPlatoon.Count; i++)
                {
                    UnitController uc = unitsInPlatoon[i];
                    Vector3 desiredSlot = slots[i];
                    Vector3 finalSlot = NavMesh.SamplePosition(desiredSlot, out NavMeshHit hit, 2.0f, NavMesh.AllAreas)
                        ? hit.position
                        : desiredSlot;

                    NavMeshAgent agent = uc.GetComponent<NavMeshAgent>();
                    if (agent != null && agent.isOnNavMesh)
                    {
                        agent.Warp(finalSlot);
                        agent.isStopped = true;
                        agent.ResetPath();
                    }
                    else
                    {
                        uc.transform.position = finalSlot;
                    }
                }

                if (aplicarVelocidadMediaPelotonAlSpawn)
                {
                    float avgSpeed = PlatoonFormationHelper.CalculateAverageSpeed(unitsInPlatoon);
                    foreach (var uc in unitsInPlatoon)
                    {
                        uc.SetPlatoonMarchSpeed(avgSpeed);
                    }
                }
            }
        }
        else if (tieneTropasDiccionario)
        {
            List<GameObject> prefabsOrdenados = new List<GameObject>();
            foreach (KeyValuePair<string, int> pair in gameManager.tropasSeleccionadasParaAtaque)
            {
                if (!prefabMap.TryGetValue(pair.Key, out GameObject prefabTropa) || prefabTropa == null) continue;
                int cantidad = Mathf.Max(0, pair.Value);
                for (int i = 0; i < cantidad; i++)
                {
                    prefabsOrdenados.Add(prefabTropa);
                }
            }

            List<UnitController> units = new List<UnitController>(prefabsOrdenados.Count);
            foreach (GameObject prefab in prefabsOrdenados)
            {
                GameObject spawned = Instantiate(prefab, spawnCenter, formationRot);
                RegistrarUnidadSpawneada(spawned, 1);
                UnitController uc = spawned.GetComponent<UnitController>();
                if (uc != null) units.Add(uc);
            }

            List<Vector3> slots = PlatoonFormationHelper.ComputeImperiumFormation(
                units,
                spawnCenter,
                formationForward,
                formationUnitSpacing
            );

            for (int i = 0; i < units.Count; i++)
            {
                Vector3 finalSlot = NavMesh.SamplePosition(slots[i], out NavMeshHit hit, 2.0f, NavMesh.AllAreas)
                    ? hit.position
                    : slots[i];

                NavMeshAgent agent = units[i].GetComponent<NavMeshAgent>();
                if (agent != null && agent.isOnNavMesh) agent.Warp(finalSlot);
                else units[i].transform.position = finalSlot;
            }
        }

        unidadesYaSpawneadas = true;

        var selectionManager = ServiceLocator.Get<SelectionManager>();
        if (selectionManager != null) selectionManager.RefreshUnitList();

        if (!batallaTerminada && unidadesVivas <= 0)
        {
            DerrotaPorSinTropas();
        }
    }

    private Vector3 CalcularDireccionAvanceHaciaBase(Vector3 spawnCenter)
    {
        BuildingHealth[] edificios = FindObjectsByType<BuildingHealth>(FindObjectsSortMode.None);
        if (edificios == null || edificios.Length == 0) return Vector3.forward;

        Vector3 sum = Vector3.zero;
        int count = 0;
        foreach (var b in edificios)
        {
            if (b == null || !b.gameObject.activeInHierarchy) continue;
            sum += b.transform.position;
            count++;
        }

        if (count == 0) return Vector3.forward;

        Vector3 baseCenter = sum / count;
        Vector3 dir = new Vector3(baseCenter.x - spawnCenter.x, 0f, baseCenter.z - spawnCenter.z);
        return dir.sqrMagnitude > 0.01f ? dir.normalized : Vector3.forward;
    }

    private void RegistrarUnidadSpawneada(GameObject spawned, int platoonId)
    {
        if (spawned == null) return;

        UnitController uc = spawned.GetComponent<UnitController>();
        if (uc != null)
        {
            uc.SetPlatoon(platoonId);
        }

        unidadesVivas++;
        StartCoroutine(VigilarMuerteUnidad(spawned));
    }

    private IEnumerator VigilarMuerteUnidad(GameObject unidadObj)
    {
        while (unidadObj != null && unidadObj.activeInHierarchy)
        {
            yield return null;
        }

        unidadesVivas = Mathf.Max(0, unidadesVivas - 1);

        if (!batallaTerminada && unidadesYaSpawneadas && unidadesVivas <= 0)
        {
            DerrotaPorSinTropas();
        }
    }

    private void DerrotaPorSinTropas()
    {
        if (batallaTerminada) return;
        batallaTerminada = true;

        if (textoResultadoFinBatalla != null)
        {
            textoResultadoFinBatalla.text = "¡Todas las tropas eliminadas!";
        }

        FinalizarBatallaConBotin();
    }

    private IEnumerator BucleTemporizador()
    {
        while (tiempoRestante > 0 && !batallaTerminada)
        {
            yield return new WaitForSeconds(1f);
            tiempoRestante -= 1f;

            if (textoTemporizador != null)
            {
                textoTemporizador.text = $"Tiempo: {Mathf.CeilToInt(tiempoRestante)}s";
            }
        }

        if (!batallaTerminada)
        {
            batallaTerminada = true;
            if (textoResultadoFinBatalla != null)
            {
                textoResultadoFinBatalla.text = "¡Tiempo Agotado!";
            }
            FinalizarBatallaConBotin();
        }
    }

    public void OnClickVolverABase()
    {
        if (GameManager.Instance != null)
        {
            GameManager.Instance.ReturnToBuildMode("BaseScene");
        }
        else
        {
            SceneManager.LoadScene("BaseScene");
        }
    }
}