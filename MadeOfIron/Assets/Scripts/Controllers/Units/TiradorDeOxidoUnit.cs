using UnityEngine;

// 2. TIRADOR DE ÓXIDO (Espacio 2 - Rango medio / DPS: cada 3.er disparo ignora parte del blindaje)
public class TiradorDeOxidoUnit : UnitController
{
    [Header("Disparo Perforante")]
    public float multiplicadorTercerDisparo = 1.6f;
    private int contadorDisparos = 0;

    protected override void EjecutarAtaque()
    {
        if (targetBuilding == null || unitData == null) return;

        contadorDisparos++;
        float dano = unitData.attackDamage;

        if (contadorDisparos % 3 == 0)
        {
            dano *= multiplicadorTercerDisparo;
        }

        AplicarDanoAEdificio(targetBuilding, dano);
    }

    protected override void ConfigurarProyectil(Projectile proj, Transform building, float damage)
    {
        bool tercerDisparo = contadorDisparos % 3 == 0;
        float multVelocidad = tercerDisparo ? 1.55f : 1.2f;
        proj.ConfigureTrajectory(ProjectileTrajectoryMode.Direct, multVelocidad, 0f);
    }
}
