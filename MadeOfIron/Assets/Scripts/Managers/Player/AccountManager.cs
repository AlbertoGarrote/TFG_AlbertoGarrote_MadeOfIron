using System.Collections.Generic;
using System.IO;
using UnityEngine;

public class AccountManager : MonoBehaviour
{
    public static AccountManager Instance { get; private set; }

    // Almacenará los datos del jugador que ha iniciado sesión actualmente
    public PlayerData CurrentPlayerData { get; private set; }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);

        // Registrar en el ServiceLocator para poder pedirlo desde cualquier escena
        ServiceLocator.Register(this);
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            ServiceLocator.Unregister<AccountManager>();
        }
    }

    /// <summary>
    /// Intenta registrar una cuenta nueva. Si el usuario ya existe, devuelve falso.
    /// </summary>
    public bool RegistrarCuenta(string username, string password)
    {
        if (string.IsNullOrEmpty(username) || string.IsNullOrEmpty(password))
        {
            Debug.LogWarning("[AccountManager] El usuario y la contraseña no pueden estar vacíos.");
            return false;
        }

        string filePath = GetUserFilePath(username);

        if (File.Exists(filePath))
        {
            Debug.LogWarning($"[AccountManager] El usuario '{username}' ya existe. No se puede registrar de nuevo.");
            return false; // Error: Ya existe la cuenta
        }

        // Creamos el perfil nuevo
        CurrentPlayerData = new PlayerData
        {
            username = username.Trim(),
            password = password, // Guardado en texto plano por ahora
            playerLevel = 1,
            currentExp = 0,
            recursos = 1000, // Recursos iniciales ("Chatarra")
            hasCompletedTutorial = false,
            placedBuildings = new List<PlacedBuildingData>()
        };

        SaveCurrentPlayerData();
        Debug.Log($"[AccountManager] Cuenta nueva registrada con éxito para: {username}");
        return true;
    }

    /// <summary>
    /// Intenta iniciar sesión con una cuenta existente. Si no existe o la contraseña falla, devuelve falso.
    /// </summary>
    public bool IniciarSesion(string username, string password)
    {
        if (string.IsNullOrEmpty(username) || string.IsNullOrEmpty(password))
        {
            Debug.LogWarning("[AccountManager] El usuario y la contraseña no pueden estar vacíos.");
            return false;
        }

        string filePath = GetUserFilePath(username);

        if (!File.Exists(filePath))
        {
            Debug.LogWarning($"[AccountManager] El usuario '{username}' no existe.");
            return false; // Error: La cuenta no existe
        }

        string jsonContent = File.ReadAllText(filePath);
        PlayerData loadedData = JsonUtility.FromJson<PlayerData>(jsonContent);

        if (loadedData.password == password)
        {
            CurrentPlayerData = loadedData;
            Debug.Log($"[AccountManager] Sesión iniciada con éxito para: {username}");
            return true;
        }
        else
        {
            Debug.LogWarning("[AccountManager] Contraseña incorrecta.");
            return false; // Error: Contraseña incorrecta
        }
    }

    /// <summary>
    /// Guarda el progreso actual y el diseño de la base del usuario activo.
    /// </summary>
    public void SaveCurrentPlayerData()
    {
        if (CurrentPlayerData == null) return;

        // SEGURIDAD: Solo exportamos y guardamos la grilla si estamos en la escena de construcción/exploración (BaseScene)
        // NUNCA debemos exportar la grilla si estamos en la escena de ataque ("AttackScene")
        string escenaActual = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
        bool esEscenaDeBase = escenaActual.Contains("Base") || escenaActual.Contains("Exploration");

        if (esEscenaDeBase)
        {
            var gridPlacement = ServiceLocator.Get<GridPlacementManager>();
            if (gridPlacement != null)
            {
                GridSaveData currentGrid = gridPlacement.ExportGridState();
                CurrentPlayerData.placedBuildings = currentGrid.placedBuildings;
            }
        }
        else
        {
            Debug.LogWarning("[AccountManager] Intento de guardado de base bloqueado: No estás en la escena de la base (Estás en " + escenaActual + "). Se conservarán tus edificios originales.");
        }

        string filePath = GetUserFilePath(CurrentPlayerData.username);
        string jsonOutput = JsonUtility.ToJson(CurrentPlayerData, true);
        File.WriteAllText(filePath, jsonOutput);

        Debug.Log($"[AccountManager] Datos del usuario '{CurrentPlayerData.username}' guardados correctamente.");
    }

    /// <summary>
    /// Devuelve la ruta local del archivo JSON para un usuario específico.
    /// </summary>
    private string GetUserFilePath(string username)
    {
        string safeUsername = username.Trim().ToLower();
        return Path.Combine(Application.persistentDataPath, $"save_{safeUsername}.json");
    }

    public int GetExpRequiredForLevel(int level)
    {
        return (Mathf.Max(1, level) * 100)/2;
    }

    public void AddExperience(int amount)
    {
        if (CurrentPlayerData == null || amount <= 0) return;

        CurrentPlayerData.currentExp = Mathf.Max(0, CurrentPlayerData.currentExp) + amount;

        while (CurrentPlayerData.playerLevel < 10)
        {
            int needed = GetExpRequiredForLevel(CurrentPlayerData.playerLevel);
            if (CurrentPlayerData.currentExp < needed) break;

            CurrentPlayerData.currentExp -= needed;
            CurrentPlayerData.playerLevel++;
        }

        SaveCurrentPlayerData();
        UIManager.Instance?.RefreshPlayerInfo();
    }
}