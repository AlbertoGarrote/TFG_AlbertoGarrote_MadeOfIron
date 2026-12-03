using System.Collections.Generic;
using UnityEngine;

public class ProjectilePool : MonoBehaviour
{
    [System.Serializable]
    public struct PoolEntry
    {
        public GameObject prefab;
        [Min(0)] public int initialSize;
    }

    [Header("Pre-calentamiento Opcional")]
    public List<PoolEntry> prewarmEntries = new List<PoolEntry>();

    private readonly Dictionary<GameObject, Queue<Projectile>> pools = new Dictionary<GameObject, Queue<Projectile>>();
    private readonly Dictionary<Projectile, GameObject> instanceToPrefab = new Dictionary<Projectile, GameObject>();
    private Transform poolContainer;

    private void Awake()
    {
        ServiceLocator.Register(this);

        GameObject containerObj = new GameObject("ProjectilePoolContainer");
        containerObj.transform.SetParent(transform);
        poolContainer = containerObj.transform;

        Prewarm();
    }

    private void OnDestroy()
    {
        ServiceLocator.Unregister<ProjectilePool>();
    }

    private void Prewarm()
    {
        foreach (var entry in prewarmEntries)
        {
            if (entry.prefab == null || entry.initialSize <= 0) continue;

            Queue<Projectile> queue = GetOrCreateQueue(entry.prefab);
            for (int i = 0; i < entry.initialSize; i++)
            {
                Projectile instance = CreateNewInstance(entry.prefab);
                instance.gameObject.SetActive(false);
                queue.Enqueue(instance);
            }
        }
    }

    private Queue<Projectile> GetOrCreateQueue(GameObject prefab)
    {
        if (!pools.TryGetValue(prefab, out Queue<Projectile> queue))
        {
            queue = new Queue<Projectile>();
            pools[prefab] = queue;
        }
        return queue;
    }

    private Projectile CreateNewInstance(GameObject prefab)
    {
        GameObject obj = Instantiate(prefab, poolContainer);
        Projectile proj = obj.GetComponent<Projectile>();
        if (proj == null)
        {
            proj = obj.AddComponent<Projectile>();
        }
        proj.SetSourcePrefab(prefab);
        instanceToPrefab[proj] = prefab;
        return proj;
    }

    public Projectile Spawn(GameObject prefab, Vector3 position, Quaternion rotation, Transform targetBuilding, float attackDamage)
    {
        if (prefab == null) return null;

        Queue<Projectile> queue = GetOrCreateQueue(prefab);
        Projectile proj = null;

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
        proj.Initialize(targetBuilding, attackDamage);

        return proj;
    }

    public void ReturnToPool(Projectile proj)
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

        Queue<Projectile> queue = GetOrCreateQueue(prefab);
        queue.Enqueue(proj);
    }
}