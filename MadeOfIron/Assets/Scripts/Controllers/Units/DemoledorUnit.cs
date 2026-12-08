using System.Collections.Generic;
using UnityEngine;

// 3. DEMOLEDOR (Espacio 2 - Asedio / Anti-muros: carga de brecha con explosión corta al impactar o caer)

public class DemoledorUnit : UnitController
{
    [Header("Carga de Brecha (Proyectil Explosivo)")]
    public float multiplicadorEstructuras = 1.75f;
    public float radioExplosionCorta = 2.2f;
    public float danoExplosionCorta = 35f;

    private static readonly Collider[] aoeBuffer = new Collider[24];
    private static readonly HashSet<BuildingHealth> hitBuildings = new HashSet<BuildingHealth>();

    protected override void Awake()
    {
        trajectoryMode = ProjectileTrajectoryMode.SlowHeavy;
        projectileSpeedMultiplier = 0.65f;
        arcHeight = 2.0f;
        base.Awake();
    }

    protected override void EjecutarAtaque()
    {
        if (targetBuilding == null || unitData == null) return;

        float danoPrincipal = unitData.attackDamage * multiplicadorEstructuras;
        AplicarDanoAEdificio(targetBuilding, danoPrincipal);

        // Si no tiene prefab de proyectil asignado, detonamos inmediatamente como respaldo
        if (unitData.projectilePrefab == null)
        {
            DetonarAreaCorta(targetBuilding.position, danoExplosionCorta, targetBuilding);
        }
    }

    protected override void ConfigurarProyectil(Projectile proj, Transform building, float damage)
    {
        proj.ConfigureTrajectory(ProjectileTrajectoryMode.SlowHeavy, 0.65f, 2.0f);
        proj.ConfigureSplash(radioExplosionCorta, danoExplosionCorta * 0.5f, buildingLayer);
    }

    protected override void OnUnitDestroyed()
    {
        DetonarAreaCorta(transform.position, danoExplosionCorta * 0.8f, null);
    }

    private void DetonarAreaCorta(Vector3 centro, float dano, Transform excluirObjetivo)
    {
        int mask = buildingLayer.value != 0 ? buildingLayer.value : ~0;
        int count = Physics.OverlapSphereNonAlloc(centro, radioExplosionCorta, aoeBuffer, mask);

        hitBuildings.Clear();
        for (int i = 0; i < count; i++)
        {
            Collider col = aoeBuffer[i];
            if (col == null) continue;

            BuildingHealth bh = col.GetComponentInParent<BuildingHealth>();
            if (bh == null || hitBuildings.Contains(bh)) continue;
            if (excluirObjetivo != null && bh.transform == excluirObjetivo) continue;

            hitBuildings.Add(bh);
            bh.TakeDamage(dano * 0.5f);
        }
    }
}