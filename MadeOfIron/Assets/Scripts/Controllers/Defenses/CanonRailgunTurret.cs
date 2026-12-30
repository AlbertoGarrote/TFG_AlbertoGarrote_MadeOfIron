using UnityEngine;

public class CanonRailgunTurret : DefenseTurret
{
    [Header("Balística Railgun")]
    public float projectileSpeedMultiplier = 2.2f;

    public override void InitializeFromData(BuildingItemSO data)
    {
        base.InitializeFromData(data);
        if (data == null || data.fireRate <= 0f) fireRate = 0.4f;
        if (data == null || data.attackDamage <= 0f) attackDamage = 120f;
        if (data == null || data.attackRange <= 0f) attackRange = 20f;
    }

    protected override void ExecuteTurretBehavior()
    {
        UnitController priorityTarget = FindPriorityTarget();
        if (priorityTarget == null)
        {
            OnNoUnitsInRange();
            return;
        }

        if (visualRig != null)
        {
            Vector3 aimPoint = new Vector3(
                priorityTarget.transform.position.x,
                visualRig.yawPivot != null ? visualRig.yawPivot.position.y : 1f,
                priorityTarget.transform.position.z
            );
            visualRig.AimAt(aimPoint, Time.deltaTime);
        }

        if (fireCooldownTimer > 0f) return;

        if (!TrySpawnProjectile(priorityTarget, attackDamage, ProjectileTrajectoryMode.Direct, projectileSpeedMultiplier, 0f))
            DamageUnit(priorityTarget, attackDamage);

        PlayFireVisuals();
        fireCooldownTimer = 1f / Mathf.Max(0.1f, fireRate);
    }

    private UnitController FindPriorityTarget()
    {
        UnitController priorityTarget = null;
        int bestPriority = int.MaxValue;
        float bestDistSqr = float.MaxValue;

        foreach (var unit in candidateUnits)
        {
            if (unit == null) continue;

            int priority = GetSupportAndBacklinePriority(unit);
            float distSqr = (unit.transform.position - transform.position).sqrMagnitude;

            if (priority < bestPriority || (priority == bestPriority && distSqr < bestDistSqr))
            {
                bestPriority = priority;
                bestDistSqr = distSqr;
                priorityTarget = unit;
            }
        }

        return priorityTarget;
    }

    private int GetSupportAndBacklinePriority(UnitController unit)
    {
        if (unit is MecanicoDeCampoUnit) return 0;
        if (unit is ArtilleroUnit) return 1;
        if (unit is TiradorDeOxidoUnit) return 2;
        return 10;
    }
}