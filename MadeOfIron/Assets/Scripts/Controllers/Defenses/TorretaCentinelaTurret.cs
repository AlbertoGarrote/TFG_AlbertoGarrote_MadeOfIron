using UnityEngine;

public class TorretaCentinelaTurret : DefenseTurret
{
    [Header("Balística Centinela")]
    public float projectileSpeedMultiplier = 1.35f;

    public override void InitializeFromData(BuildingItemSO data)
    {
        base.InitializeFromData(data);
        if (data == null || data.fireRate <= 0f) fireRate = 4.5f;
        if (data == null || data.attackDamage <= 0f) attackDamage = 8f;
        if (data == null || data.attackRange <= 0f) attackRange = 11f;
    }

    protected override void ExecuteTurretBehavior()
    {
        if (fireCooldownTimer > 0f) return;

        UnitController bestTarget = null;
        int bestPriority = int.MaxValue;
        float bestDistSqr = float.MaxValue;

        foreach (var unit in candidateUnits)
        {
            int priority = GetLightFastPriority(unit);
            float distSqr = (unit.transform.position - transform.position).sqrMagnitude;

            if (priority < bestPriority || (priority == bestPriority && distSqr < bestDistSqr))
            {
                bestPriority = priority;
                bestDistSqr = distSqr;
                bestTarget = unit;
            }
        }

        if (bestTarget != null)
        {
            if (!TrySpawnProjectile(bestTarget, attackDamage, ProjectileTrajectoryMode.Direct, projectileSpeedMultiplier, 0f))
            {
                DamageUnit(bestTarget, attackDamage);
            }

            fireCooldownTimer = 1f / Mathf.Max(0.1f, fireRate);
        }
    }

    private int GetLightFastPriority(UnitController unit)
    {
        if (unit is RastreadorUnit) return 0;
        if (unit is ChatarreroUnit) return 1;
        if (unit is DemoledorUnit) return 2;
        return 10;
    }
}