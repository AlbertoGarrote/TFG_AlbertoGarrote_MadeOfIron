using System.Collections.Generic;
using UnityEngine;

public class TurretProjectile : MonoBehaviour
{
    public float speed = 22f;
    public float defaultArcHeight = 3.5f;

    private UnitController targetUnit;
    private float damage;
    private GameObject sourcePrefab;
    private bool isReleased;

    private ProjectileTrajectoryMode trajectoryMode = ProjectileTrajectoryMode.Direct;
    private float speedMultiplier = 1f;
    private float arcHeight = 3.5f;
    private Vector3 startPos;
    private Vector3 lockedTargetPos;
    private float travelProgress;

    private float splashRadius = 0f;
    private float splashDamage = 0f;
    private LayerMask splashLayerMask = ~0;

    private static readonly Collider[] splashBuffer = new Collider[32];
    private static readonly HashSet<UnitController> hitCache = new HashSet<UnitController>();

    public GameObject SourcePrefab => sourcePrefab;

    public void SetSourcePrefab(GameObject prefab)
    {
        sourcePrefab = prefab;
    }

    public void Initialize(UnitController target, float attackDamage)
    {
        targetUnit = target;
        damage = attackDamage;
        isReleased = false;

        trajectoryMode = ProjectileTrajectoryMode.Direct;
        speedMultiplier = 1f;
        arcHeight = defaultArcHeight;
        startPos = transform.position;
        lockedTargetPos = target != null
            ? target.transform.position + Vector3.up * 0.8f
            : transform.position + transform.forward * 5f;
        travelProgress = 0f;
        splashRadius = 0f;
        splashDamage = 0f;
    }

    public void ConfigureTrajectory(ProjectileTrajectoryMode mode, float multSpeed, float customArcHeight)
    {
        trajectoryMode = mode;
        speedMultiplier = Mathf.Max(0.1f, multSpeed);
        arcHeight = customArcHeight > 0f ? customArcHeight : defaultArcHeight;
        startPos = transform.position;
        travelProgress = 0f;

        if (targetUnit != null && targetUnit.gameObject.activeInHierarchy)
        {
            lockedTargetPos = targetUnit.transform.position + Vector3.up * 0.8f;
        }
    }

    public void ConfigureSplash(float radius, float areaDamage, LayerMask layerMask)
    {
        splashRadius = Mathf.Max(0f, radius);
        splashDamage = Mathf.Max(0f, areaDamage);
        splashLayerMask = layerMask.value != 0 ? layerMask : ~0;
    }

    public void ResetState()
    {
        targetUnit = null;
        damage = 0f;
        isReleased = true;
        trajectoryMode = ProjectileTrajectoryMode.Direct;
        speedMultiplier = 1f;
        arcHeight = defaultArcHeight;
        travelProgress = 0f;
        splashRadius = 0f;
        splashDamage = 0f;
    }

    private void Update()
    {
        if (isReleased) return;

        bool tracksLiveTarget = trajectoryMode == ProjectileTrajectoryMode.Direct;

        if (tracksLiveTarget)
        {
            if (targetUnit == null || !targetUnit.gameObject.activeInHierarchy || targetUnit.CurrentHealth <= 0f)
            {
                Release();
                return;
            }
            lockedTargetPos = targetUnit.transform.position + Vector3.up * 0.8f;
        }

        float effectiveSpeed = speed * speedMultiplier;

        if (trajectoryMode == ProjectileTrajectoryMode.Direct)
        {
            transform.position = Vector3.MoveTowards(transform.position, lockedTargetPos, effectiveSpeed * Time.deltaTime);
            transform.LookAt(lockedTargetPos);

            if (Vector3.Distance(transform.position, lockedTargetPos) < 0.25f)
            {
                Impactar(lockedTargetPos);
            }
        }
        else
        {
            float dist = Mathf.Max(0.5f, Vector3.Distance(startPos, lockedTargetPos));
            travelProgress += (effectiveSpeed / dist) * Time.deltaTime;
            float t = Mathf.Clamp01(travelProgress);

            Vector3 pos = Vector3.Lerp(startPos, lockedTargetPos, t);
            float currentArc = trajectoryMode == ProjectileTrajectoryMode.ParabolicArc
                ? arcHeight
                : arcHeight * 0.35f;

            pos.y += Mathf.Sin(t * Mathf.PI) * currentArc;
            transform.LookAt(pos);
            transform.position = pos;

            if (t >= 1f)
            {
                Impactar(lockedTargetPos);
            }
        }
    }

    private void Impactar(Vector3 impactPoint)
    {
        hitCache.Clear();

        // En impacto directo dañamos al objetivo; en mortero/área el splash cubre el punto de impacto
        if (splashRadius <= 0f && targetUnit != null && targetUnit.gameObject.activeInHierarchy && targetUnit.CurrentHealth > 0f)
        {
            targetUnit.TakeDamage(damage, isRangedOrDistant: true);
            hitCache.Add(targetUnit);
        }

        if (splashRadius > 0f && splashDamage > 0f)
        {
            int count = Physics.OverlapSphereNonAlloc(impactPoint, splashRadius, splashBuffer, splashLayerMask);

            for (int i = 0; i < count; i++)
            {
                Collider col = splashBuffer[i];
                if (col == null) continue;

                UnitController u = col.GetComponentInParent<UnitController>();
                if (u == null || hitCache.Contains(u) || !u.gameObject.activeInHierarchy || u.CurrentHealth <= 0f) continue;

                hitCache.Add(u);
                u.TakeDamage(splashDamage, isRangedOrDistant: true);
            }
        }

        Release();
    }

    private void Release()
    {
        if (isReleased) return;
        isReleased = true;

        var pool = ServiceLocator.Get<TurretProjectilePool>();
        if (pool != null)
        {
            pool.ReturnToPool(this);
        }
        else
        {
            Destroy(gameObject);
        }
    }
}