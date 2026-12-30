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
        UnitController bestTarget = FindBestTarget();
        if (bestTarget == null)
        {
            OnNoUnitsInRange();
            return;
        }

        AimRigAt(bestTarget.transform.position);

        if (fireCooldownTimer > 0f) return;

        if (!TrySpawnProjectile(bestTarget, attackDamage, ProjectileTrajectoryMode.Direct, projectileSpeedMultiplier, 0f))
        {
            DamageUnit(bestTarget, attackDamage);
        }

        PlayFireVisuals();
        fireCooldownTimer = 1f / Mathf.Max(0.1f, fireRate);
    }

    private UnitController FindBestTarget()
    {
        UnitController bestTarget = null;
        int bestPriority = int.MaxValue;
        float bestDistSqr = float.MaxValue;

        foreach (var unit in candidateUnits)
        {
            if (unit == null) continue;

            int priority = GetLightFastPriority(unit);
            float distSqr = (unit.transform.position - transform.position).sqrMagnitude;

            if (priority < bestPriority || (priority == bestPriority && distSqr < bestDistSqr))
            {
                bestPriority = priority;
                bestDistSqr = distSqr;
                bestTarget = unit;
            }
        }

        return bestTarget;
    }

    private void AimRigAt(Vector3 targetWorldPos)
    {
        if (visualRig == null) return;

        float aimY = visualRig.yawPivot != null ? visualRig.yawPivot.position.y : targetWorldPos.y;
        Vector3 aimPoint = new Vector3(targetWorldPos.x, aimY, targetWorldPos.z);
        visualRig.AimAt(aimPoint, Time.deltaTime);
    }

    private int GetLightFastPriority(UnitController unit)
    {
        if (unit is RastreadorUnit) return 0;
        if (unit is ChatarreroUnit) return 1;
        if (unit is DemoledorUnit) return 2;
        return 10;
    }
}