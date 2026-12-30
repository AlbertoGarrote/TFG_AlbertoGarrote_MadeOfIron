using System.Collections.Generic;
using UnityEngine;

public abstract class DefenseTurret : MonoBehaviour
{
    [Header("Configuración de Torreta")]
    public float attackRange = 10f;
    public float minAttackRange = 0f;
    public float attackDamage = 20f;
    public float fireRate = 1.5f;
    public Transform firePoint;
    public LayerMask unitLayer = ~0;

    [Header("Proyectil (Opcional)")]
    public GameObject projectilePrefab;

    protected TurretVisualRig visualRig;
    protected float fireCooldownTimer = 0f;
    protected readonly List<UnitController> candidateUnits = new List<UnitController>();
    private static readonly Collider[] overlapBuffer = new Collider[64];

    protected virtual void Awake()
    {
        RefreshVisualRig();
    }

    public void RefreshVisualRig()
    {
        visualRig = GetComponentInChildren<TurretVisualRig>(true);

        if (firePoint == null && visualRig != null)
            firePoint = visualRig.GetFireOrigin();

        if (firePoint == null)
        {
            Transform found = FindChildRecursive(transform, "FirePoint");
            if (found != null) firePoint = found;
        }
    }

    public virtual void InitializeFromData(BuildingItemSO data)
    {
        if (visualRig == null) RefreshVisualRig();
        if (data == null) return;

        if (data.attackRange > 0f) attackRange = data.attackRange;
        minAttackRange = Mathf.Max(0f, data.minAttackRange);
        if (data.attackDamage > 0f) attackDamage = data.attackDamage;
        if (data.fireRate > 0f) fireRate = data.fireRate;
        if (data.turretProjectilePrefab != null) projectilePrefab = data.turretProjectilePrefab;
    }

    protected virtual void Update()
    {
        if (fireCooldownTimer > 0f)
            fireCooldownTimer -= Time.deltaTime;

        CollectUnitsInRange();
        if (candidateUnits.Count == 0)
        {
            OnNoUnitsInRange();
            return;
        }

        ExecuteTurretBehavior();
    }

    protected virtual void OnNoUnitsInRange()
    {
        if (visualRig != null)
            visualRig.ReturnToIdle(Time.deltaTime);
    }

    protected void CollectUnitsInRange()
    {
        candidateUnits.Clear();

        int mask = unitLayer.value != 0 ? unitLayer.value : ~0;
        int count = Physics.OverlapSphereNonAlloc(transform.position, attackRange, overlapBuffer, mask);

        HashSet<UnitController> uniqueUnits = new HashSet<UnitController>();

        for (int i = 0; i < count; i++)
        {
            Collider col = overlapBuffer[i];
            if (col == null) continue;

            UnitController unit = col.GetComponentInParent<UnitController>();
            if (unit == null || !unit.gameObject.activeInHierarchy || unit.CurrentHealth <= 0f) continue;

            float dist = Vector3.Distance(transform.position, unit.transform.position);
            if (dist < minAttackRange || dist > attackRange) continue;

            if (uniqueUnits.Add(unit))
                candidateUnits.Add(unit);
        }
    }

    protected abstract void ExecuteTurretBehavior();

    protected void DamageUnit(UnitController unit, float amount)
    {
        if (unit == null || amount <= 0f) return;
        unit.TakeDamage(amount, isRangedOrDistant: true);
    }

    protected bool TrySpawnProjectile(
        UnitController target,
        float damage,
        ProjectileTrajectoryMode mode = ProjectileTrajectoryMode.Direct,
        float speedMult = 1f,
        float arcHeight = 3.5f,
        float splashRad = 0f,
        float splashDmg = 0f)
    {
        if (projectilePrefab == null || target == null) return false;

        var pool = ServiceLocator.Get<TurretProjectilePool>();
        if (pool == null) return false;

        if (firePoint == null && visualRig != null)
            firePoint = visualRig.GetFireOrigin();

        Vector3 spawnPos = firePoint != null ? firePoint.position : transform.position + Vector3.up * 1.2f;
        TurretProjectile proj = pool.Spawn(projectilePrefab, spawnPos, Quaternion.identity, target, damage);
        if (proj == null) return false;

        proj.ConfigureTrajectory(mode, speedMult, arcHeight);
        if (splashRad > 0f && splashDmg > 0f)
            proj.ConfigureSplash(splashRad, splashDmg, unitLayer);

        return true;
    }

    protected void PlayFireVisuals()
    {
        if (visualRig != null)
            visualRig.PlayFireEffects();
    }

    private static Transform FindChildRecursive(Transform parent, string targetName)
    {
        for (int i = 0; i < parent.childCount; i++)
        {
            Transform child = parent.GetChild(i);
            if (child.name == targetName) return child;

            Transform nested = FindChildRecursive(child, targetName);
            if (nested != null) return nested;
        }
        return null;
    }
}