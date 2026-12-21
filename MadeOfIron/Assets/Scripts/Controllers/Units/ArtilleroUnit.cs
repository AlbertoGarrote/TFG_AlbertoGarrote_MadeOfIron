using UnityEngine;

// 5. ARTILLERO (Espacio 4 - Artillería de área: proyectiles explosivos en área sobre estructuras)
public class ArtilleroUnit : UnitController
{
    [Header("Salva de Fragmentación")]
    public float radioSplash = 3.0f;
    [Range(0.2f, 1f)] public float danoSplashRelativo = 0.65f;

    private static readonly Collider[] splashBuffer = new Collider[24];

    protected override void EjecutarAtaque()
    {
        if (targetBuilding == null || unitData == null) return;

        bool tieneProyectilConPool = unitData.projectilePrefab != null && ServiceLocator.Get<ProjectilePool>() != null;

        // Si usa proyectil del pool, ConfigurarProyectil ya le pasa el splash:
        // el daño directo y el daño en área se aplicarán al impactar, no al disparar.
        AplicarDanoAEdificio(targetBuilding, unitData.attackDamage);
        if (tieneProyectilConPool) return;

        // Respaldo solo para ataques instantáneos sin proyectil
        int mask = buildingLayer.value != 0 ? buildingLayer.value : ~0;
        int count = Physics.OverlapSphereNonAlloc(targetBuilding.position, radioSplash, splashBuffer, mask);

        for (int i = 0; i < count; i++)
        {
            Collider col = splashBuffer[i];
            if (col == null) continue;
            BuildingHealth bh = col.GetComponentInParent<BuildingHealth>();
            if (bh != null && bh.transform != targetBuilding)
            {
                bh.TakeDamage(unitData.attackDamage * danoSplashRelativo);
            }
        }
    }

    protected override void ConfigurarProyectil(Projectile proj, Transform building, float damage)
    {
        proj.ConfigureTrajectory(ProjectileTrajectoryMode.ParabolicArc, 0.75f, 3.8f);
        proj.ConfigureSplash(radioSplash, unitData.attackDamage * danoSplashRelativo, buildingLayer);
    }
}