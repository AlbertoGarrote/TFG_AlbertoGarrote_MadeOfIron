using System.Collections.Generic;
using UnityEngine;

public enum ProjectileTrajectoryMode
{
    Direct,
    ParabolicArc,
    SlowHeavy
}

public class Projectile : MonoBehaviour
{
    public float speed = 15f;
    public float defaultArcHeight = 2.5f;

    private Transform target;
    private Vector3 lastTargetPos;
    private bool hasLastTargetPos;

    private float damage;
    private GameObject sourcePrefab;
    private bool isReleased;

    private ProjectileTrajectoryMode trajectoryMode = ProjectileTrajectoryMode.Direct;
    private float speedMultiplier = 1f;
    private float arcHeight = 2.5f;
    private Vector3 startPos;
    private float travelProgress;

    private float splashRadius = 0f;
    private float splashDamage = 0f;
    private LayerMask splashLayerMask = ~0;

    private static readonly Collider[] splashBuffer = new Collider[24];
    private static readonly HashSet<BuildingHealth> hitCache = new HashSet<BuildingHealth>();

    public GameObject SourcePrefab => sourcePrefab;

    public void SetSourcePrefab(GameObject prefab)
    {
        sourcePrefab = prefab;
    }

    public void Initialize(Transform targetBuilding, float attackDamage)
    {
        target = targetBuilding;
        damage = attackDamage;
        isReleased = false;

        if (target != null)
        {
            lastTargetPos = target.position + Vector3.up * 1f;
            hasLastTargetPos = true;
        }
        else
        {
            hasLastTargetPos = false;
        }

        trajectoryMode = ProjectileTrajectoryMode.Direct;
        speedMultiplier = 1f;
        arcHeight = defaultArcHeight;
        startPos = transform.position;
        travelProgress = 0f;
        splashRadius = 0f;
        splashDamage = 0f;
        splashLayerMask = ~0;
    }

    public void ConfigureTrajectory(ProjectileTrajectoryMode mode, float multSpeed, float customArcHeight)
    {
        trajectoryMode = mode;
        speedMultiplier = Mathf.Max(0.1f, multSpeed);
        arcHeight = customArcHeight > 0f ? customArcHeight : defaultArcHeight;
        startPos = transform.position;
        travelProgress = 0f;
    }

    public void ConfigureSplash(float radius, float areaDamage, LayerMask layerMask)
    {
        splashRadius = Mathf.Max(0f, radius);
        splashDamage = Mathf.Max(0f, areaDamage);
        splashLayerMask = layerMask.value != 0 ? layerMask : ~0;
    }

    public void ResetState()
    {
        target = null;
        hasLastTargetPos = false;
        damage = 0f;
        isReleased = true;
        trajectoryMode = ProjectileTrajectoryMode.Direct;
        speedMultiplier = 1f;
        arcHeight = defaultArcHeight;
        travelProgress = 0f;
        splashRadius = 0f;
        splashDamage = 0f;
        splashLayerMask = ~0;
    }

    private void Update()
    {
        if (isReleased) return;

        bool targetAlive = target != null && target.gameObject.activeInHierarchy;
        Vector3 aimPoint;

        if (targetAlive)
        {
            aimPoint = target.position + Vector3.up * 1f;
            lastTargetPos = aimPoint;
            hasLastTargetPos = true;
        }
        else if (hasLastTargetPos)
        {
            aimPoint = lastTargetPos;
        }
        else
        {
            Release();
            return;
        }

        float effectiveSpeed = speed * speedMultiplier;

        if (trajectoryMode == ProjectileTrajectoryMode.Direct)
        {
            Vector3 nextPos = Vector3.MoveTowards(transform.position, aimPoint, effectiveSpeed * Time.deltaTime);
            Vector3 dir = nextPos - transform.position;
            if (dir.sqrMagnitude > 0.0001f)
            {
                transform.rotation = Quaternion.LookRotation(dir.normalized);
            }
            transform.position = nextPos;

            if (Vector3.Distance(transform.position, aimPoint) < 0.25f)
            {
                Impactar(aimPoint, targetAlive);
            }
        }
        else
        {
            float dist = Mathf.Max(0.5f, Vector3.Distance(startPos, aimPoint));
            travelProgress += (effectiveSpeed / dist) * Time.deltaTime;
            float t = Mathf.Clamp01(travelProgress);

            Vector3 pos = Vector3.Lerp(startPos, aimPoint, t);
            float currentArc = trajectoryMode == ProjectileTrajectoryMode.ParabolicArc
                ? arcHeight
                : arcHeight * 0.35f;

            pos.y += Mathf.Sin(t * Mathf.PI) * currentArc;

            Vector3 delta = pos - transform.position;
            if (delta.sqrMagnitude > 0.0001f)
            {
                transform.rotation = Quaternion.LookRotation(delta.normalized);
            }
            transform.position = pos;

            if (t >= 1f)
            {
                Impactar(aimPoint, targetAlive);
            }
        }
    }

    private void Impactar(Vector3 impactPoint, bool targetAlive)
    {
        BuildingHealth primaryHealth = null;
        if (targetAlive && target != null)
        {
            primaryHealth = target.GetComponentInParent<BuildingHealth>();
            if (primaryHealth != null)
            {
                primaryHealth.TakeDamage(damage);
            }
        }

        if (splashRadius > 0f && splashDamage > 0f)
        {
            int count = Physics.OverlapSphereNonAlloc(impactPoint, splashRadius, splashBuffer, splashLayerMask);
            hitCache.Clear();
            if (primaryHealth != null) hitCache.Add(primaryHealth);

            for (int i = 0; i < count; i++)
            {
                Collider col = splashBuffer[i];
                if (col == null) continue;

                BuildingHealth bh = col.GetComponentInParent<BuildingHealth>();
                if (bh == null || !bh.gameObject.activeInHierarchy || hitCache.Contains(bh)) continue;

                hitCache.Add(bh);
                bh.TakeDamage(splashDamage);
            }
        }

        Release();
    }

    private void Release()
    {
        if (isReleased) return;
        isReleased = true;

        var pool = ServiceLocator.Get<ProjectilePool>();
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