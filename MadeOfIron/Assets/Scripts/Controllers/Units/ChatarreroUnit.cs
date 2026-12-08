using UnityEngine;

// 1. CHATERERO (Espacio 1 - Enjambre ligero: masa de chatarra, barato y rápido de producir)
public class ChatarreroUnit : UnitController
{
    protected override void EjecutarAtaque()
    {
        if (targetBuilding == null || unitData == null) return;
        AplicarDanoAEdificio(targetBuilding, unitData.attackDamage);
    }
}
