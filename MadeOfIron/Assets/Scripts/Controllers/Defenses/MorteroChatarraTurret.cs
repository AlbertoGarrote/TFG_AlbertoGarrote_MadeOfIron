using UnityEngine;

public class MorteroChatarraTurret : DefenseTurret
{
    [Header("Área y Zona Muerta")]
    public float splashRadius = 3.2f;
    public float projectileSpeedMultiplier = 0.75f;
    public float arcHeight = 4.0f;

    public override void InitializeFromData(BuildingItemSO data)
    {
        base.InitializeFromData(data);
        if (minAttackRange <= 0f) minAttackRange = 3.5f;
        if (data != null && data.splashRadius > 0f) splashRadius = data.splashRadius;
        if (data == null || data.fireRate <= 0f) fireRate = 0.55f;
        if (data == null || data.attackDamage <= 0f) attackDamage = 45f;
        if (data == null || data.attackRange <= 0f) attackRange = 15f;
    }

    protected override void ExecuteTurretBehavior()
    {
        UnitController bestCenter = FindBestClusterCenter();
        if (bestCenter == null)
        {
            OnNoUnitsInRange();
            return;
        }

        AimRigAt(bestCenter.transform.position);

        if (fireCooldownTimer > 0f) return;

        if (!TrySpawnProjectile(
            bestCenter,
            attackDamage,
            ProjectileTrajectoryMode.ParabolicArc,
            projectileSpeedMultiplier,
            arcHeight,
            splashRadius,
            attackDamage))
        {
            Vector3 impactPos = bestCenter.transform.position;
            foreach (var unit in candidateUnits)
            {
                if (unit == null) continue;
                if (Vector3.Distance(impactPos, unit.transform.position) <= splashRadius)
                {
                    DamageUnit(unit, attackDamage);
                }
            }
        }

        PlayFireVisuals();
        fireCooldownTimer = 1f / Mathf.Max(0.1f, fireRate);
    }

    private UnitController FindBestClusterCenter()
    {
        UnitController bestCenter = null;
        int maxClusterCount = -1;
        float bestDistSqr = float.MaxValue;

        foreach (var centerUnit in candidateUnits)
        {
            if (centerUnit == null) continue;

            int clusterCount = 0;
            foreach (var otherUnit in candidateUnits)
            {
                if (otherUnit == null) continue;
                if (Vector3.Distance(centerUnit.transform.position, otherUnit.transform.position) <= splashRadius)
                {
                    clusterCount++;
                }
            }

            float distSqr = (centerUnit.transform.position - transform.position).sqrMagnitude;
            if (clusterCount > maxClusterCount || (clusterCount == maxClusterCount && distSqr < bestDistSqr))
            {
                maxClusterCount = clusterCount;
                bestDistSqr = distSqr;
                bestCenter = centerUnit;
            }
        }

        return bestCenter;
    }

    private void AimRigAt(Vector3 targetWorldPos)
    {
        if (visualRig == null) return;

        float aimY = visualRig.yawPivot != null ? visualRig.yawPivot.position.y : targetWorldPos.y;
        Vector3 aimPoint = new Vector3(targetWorldPos.x, aimY, targetWorldPos.z);
        visualRig.AimAt(aimPoint, Time.deltaTime);
    }
}