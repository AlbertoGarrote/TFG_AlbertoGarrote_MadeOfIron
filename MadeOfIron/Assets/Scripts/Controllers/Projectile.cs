using UnityEngine;

public class Projectile : MonoBehaviour
{
    public float speed = 15f;
    private Transform target;
    private float damage;
    private GameObject sourcePrefab;
    private bool isReleased;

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
    }

    public void ResetState()
    {
        target = null;
        damage = 0f;
        isReleased = true;
    }

    private void Update()
    {
        if (isReleased) return;

        // Si el edificio ya fue destruido por otra tropa mientras la flecha volaba, devolvemos el proyectil al pool
        if (target == null || !target.gameObject.activeInHierarchy)
        {
            Release();
            return;
        }

        Vector3 targetCenter = target.position + Vector3.up * 1f;
        transform.position = Vector3.MoveTowards(transform.position, targetCenter, speed * Time.deltaTime);
        transform.LookAt(targetCenter);

        if (Vector3.Distance(transform.position, targetCenter) < 0.25f)
        {
            BuildingHealth health = target.GetComponentInParent<BuildingHealth>();
            if (health != null)
            {
                health.TakeDamage(damage);
            }
            Release();
        }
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