using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public struct LevelLimitRule
{
    [Tooltip("Nivel mínimo del jugador para aplicar este límite")]
    public int minPlayerLevel;
    [Tooltip("Cantidad máxima permitida de este edificio a partir de este nivel")]
    public int maxCount;
}

[CreateAssetMenu(fileName = "NewBuildingItem", menuName = "Grid System/Building Item")]
public class BuildingItemSO : ScriptableObject
{
    [Header("Información Básica")]
    public string buildingId;
    public string buildingName = "Nuevo Edificio";
    public Sprite icon;

    [Header("Dimensiones en Cuadrícula")]
    public int width = 1;
    public int length = 1;

    [Header("Configuración de Batalla")]
    public bool ignoraPorcentajeDestruccion = false;

    [Header("Combate y Defensa")]
    public float maxHealth = 300f;

    [Header("Modelo 3D")]
    public GameObject prefab;

    [Header("Tienda, Nivel y Límites")]
    public int cost = 100;
    public int requiredLevel = 1;
    [Tooltip("Define cuántas unidades de este edificio se pueden tener según el nivel del jugador")]
    public List<LevelLimitRule> limitsByLevel = new List<LevelLimitRule>
    {
        new LevelLimitRule { minPlayerLevel = 1, maxCount = 2 }
    };
    public float buildTimeSeconds = 10f;

    [Header("Generación de Recursos")]
    public bool generaRecursos = false;
    [Min(0f)] public float recursosPorSegundo = 5f;
    [Min(1)] public int capacidadMaximaRecursos = 200;

    public enum TurretType
    {
        None,
        Centinela,
        MorteroChatarra,
        BobinaArco,
        CanonRailgun
    }

    [Header("Defensa / Torreta")]
    public TurretType turretType = TurretType.None;
    public float attackRange = 10f;
    public float minAttackRange = 0f;      // Para zona muerta del Mortero
    public float attackDamage = 20f;
    public float fireRate = 1.5f;          // Disparos por segundo (o ticks en continua)
    public float splashRadius = 3f;        // Para Mortero de Chatarra
    public GameObject turretProjectilePrefab;

    public bool IsUnlockedForLevel(int playerLevel)
    {
        return playerLevel >= requiredLevel;
    }

    public int GetMaxAllowedForLevel(int playerLevel)
    {
        if (playerLevel < requiredLevel) return 0;

        int maxAllowed = 0;
        bool matchedAny = false;

        foreach (var rule in limitsByLevel)
        {
            if (playerLevel >= rule.minPlayerLevel)
            {
                if (!matchedAny || rule.maxCount > maxAllowed)
                {
                    maxAllowed = rule.maxCount;
                    matchedAny = true;
                }
            }
        }

        return matchedAny ? maxAllowed : 1;
    }
}