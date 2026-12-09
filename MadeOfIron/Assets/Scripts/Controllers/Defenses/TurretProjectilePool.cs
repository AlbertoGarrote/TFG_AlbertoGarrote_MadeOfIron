using System.Collections.Generic;
using UnityEngine;

public class TurretProjectilePool : MonoBehaviour
{
    [System.Serializable]
    public struct PoolEntry
    {
        public GameObject prefab;
        [Min(0)] public int initialSize;
    }

    [Header("Pre-calentamiento Opcional")]
    public List<PoolEntry> prewarmEntries = new List<PoolEntry>();

    private readonly Dictionary<GameObject, Queue<TurretProjectile>> pools = new Dictionary<GameObject, Queue<TurretProjectile>>();
    private readonly Dictionary<TurretProjectile, GameObject> instanceToPrefab = new Dictionary<TurretProjectile, GameObject>();
    private Transform poolContainer;

    private void Awake()
    {
        ServiceLocator.Register(this);

        GameObject containerObj = new GameObject("TurretProjectilePoolContainer");
        containerObj.transform.SetParent(transform);
        poolContainer = containerObj.transform;

        Prewarm();
    }

    private void OnDestroy()
    {
        ServiceLocator.Unregister<TurretProjectilePool>();
    }

    private void Prewarm()
    {
        foreach (var entry in prewarmEntries)
        {
            if (entry.prefab == null || entry.initialSize <= 0) continue;

            Queue<TurretProjectile> queue = GetOrCreateQueue(entry.prefab);
            for (int i = 0; i < entry.initialSize; i++)
            {
                TurretProjectile instance = CreateNewInstance(entry.prefab);
                instance.gameObject.SetActive(false);
                queue.Enqueue(instance);
            }
        }
    }

    private Queue<TurretProjectile> GetOrCreateQueue(GameObject prefab)
    {
        if (!pools.TryGetValue(prefab, out Queue<TurretProjectile> queue))
        {
            queue = new Queue<TurretProjectile>();
            pools[prefab] = queue;
        }
        return queue;
    }

    private TurretProjectile CreateNewInstance(GameObject prefab)
    {
        GameObject obj = Instantiate(prefab, poolContainer);
        TurretProjectile proj = obj.GetComponent<TurretProjectile>();
        if (proj == null)
        {
            proj = obj.AddComponent<TurretProjectile>();
        }
        proj.SetSourcePrefab(prefab);
        instanceToPrefab[proj] = prefab;
        return proj;
    }

    public TurretProjectile Spawn(GameObject prefab, Vector3 position, Quaternion rotation, UnitController targetUnit, float attackDamage)
    {
        if (prefab == null) return null;

        Queue<TurretProjectile> queue = GetOrCreateQueue(prefab);
        TurretProjectile proj = null;

        while (queue.Count > 0 && proj == null)
        {
            proj = queue.Dequeue();
        }

        if (proj == null)
        {
            proj = CreateNewInstance(prefab);
        }

        proj.transform.SetParent(poolContainer);
        proj.transform.SetPositionAndRotation(position, rotation);
        proj.gameObject.SetActive(true);
        proj.Initialize(targetUnit, attackDamage);

        return proj;
    }

    public void ReturnToPool(TurretProjectile proj)
    {
        if (proj == null) return;

        proj.ResetState();
        proj.gameObject.SetActive(false);
        proj.transform.SetParent(poolContainer);

        GameObject prefab = proj.SourcePrefab;
        if (prefab == null && !instanceToPrefab.TryGetValue(proj, out prefab))
        {
            Destroy(proj.gameObject);
            return;
        }

        Queue<TurretProjectile> queue = GetOrCreateQueue(prefab);
        queue.Enqueue(proj);
    }
}