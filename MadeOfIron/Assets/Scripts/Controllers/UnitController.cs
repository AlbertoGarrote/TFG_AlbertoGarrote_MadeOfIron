using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(NavMeshAgent))]
public class UnitController : MonoBehaviour
{
    [Header("Datos de la Tropa")]
    public UnitDataSO unitData;

    [Header("Pelotón")]
    [SerializeField] private int platoonId = 0;
    public int PlatoonId => platoonId;

    private NavMeshAgent agent;
    private Camera mainCamera;

    [Header("Referencias Visuales y Audio")]
    public SpriteRenderer spriteRenderer;
    public GameObject selectionIndicator;
    public Transform firePoint;
    public bool lockYRotation = true;

    private MusicSoundManager soundController;

    [Header("Configuración de Movimiento")]
    public LayerMask groundLayer;
    public float movementThreshold = 0.1f;

    public bool IsSelected { get; private set; }

    private float currentHealth;
    private float attackTimer;
    private Transform targetBuilding;

    private void Awake()
    {
        agent = GetComponent<NavMeshAgent>();

        if (spriteRenderer == null)
        {
            spriteRenderer = GetComponentInChildren<SpriteRenderer>();
        }

        soundController = ServiceLocator.Get<MusicSoundManager>();

        InicializarEstadisticas();
        SetSelected(false);
    }

    private void Start()
    {
        mainCamera = Camera.main;
    }

    public void SetPlatoon(int id)
    {
        platoonId = id;
    }

    private void InicializarEstadisticas()
    {
        if (unitData != null)
        {
            currentHealth = unitData.maxHealth;

            if (agent != null)
            {
                agent.speed = unitData.moveSpeed;
            }
        }
        else
        {
            Debug.LogWarning($"[UnitController] La unidad {gameObject.name} no tiene un UnitDataSO asignado.");
        }
    }

    private void Update()
    {
        if (mainCamera == null)
        {
            mainCamera = Camera.main;
            if (mainCamera == null) return;
        }

        if (attackTimer > 0f)
        {
            attackTimer -= Time.deltaTime;
        }

        if (targetBuilding != null)
        {
            GestionarOrdenAtaque();
        }

        HandleSpriteFlip();
    }

    public void SetSelected(bool selected)
    {
        IsSelected = selected;

        if (selected && soundController != null)
        {
            soundController.ReproducirSFX3D("Selected", transform.position);
        }

        if (selectionIndicator != null)
        {
            selectionIndicator.SetActive(selected);
        }
    }

    public void MoveToDestination(Vector3 destination)
    {
        targetBuilding = null;

        if (agent != null && agent.isActiveAndEnabled)
        {
            agent.stoppingDistance = 0.1f;
            agent.isStopped = false;
            agent.SetDestination(destination);
        }
    }

    public void AttackTarget(Transform building)
    {
        if (building == null || unitData == null) return;

        targetBuilding = building;

        if (agent != null && agent.isActiveAndEnabled)
        {
            agent.stoppingDistance = Mathf.Max(0.5f, unitData.attackRange * 0.85f);
            agent.isStopped = false;
            agent.SetDestination(targetBuilding.position);
        }
    }

    private void GestionarOrdenAtaque()
    {
        if (unitData == null) return;

        Vector3 posUnidad = new Vector3(transform.position.x, 0f, transform.position.z);
        Vector3 posEdificio = new Vector3(targetBuilding.position.x, 0f, targetBuilding.position.z);

        Collider buildingCollider = targetBuilding.GetComponentInChildren<Collider>();
        if (buildingCollider != null)
        {
            Vector3 closestPoint = buildingCollider.ClosestPoint(transform.position);
            posEdificio = new Vector3(closestPoint.x, 0f, closestPoint.z);
        }

        float distance = Vector3.Distance(posUnidad, posEdificio);

        if (distance <= unitData.attackRange)
        {
            if (agent != null && agent.isActiveAndEnabled && !agent.isStopped)
            {
                agent.isStopped = true;
                agent.ResetPath();
            }

            if (attackTimer <= 0f)
            {
                EjecutarAtaque();
                attackTimer = unitData.attackCooldown;
            }
        }
        else
        {
            if (agent != null && agent.isActiveAndEnabled && agent.isStopped)
            {
                agent.isStopped = false;
                agent.SetDestination(posEdificio);
            }
        }
    }

    private void EjecutarAtaque()
    {
        if (targetBuilding == null) return;

        if (unitData.projectilePrefab != null)
        {
            Vector3 spawnPos = firePoint != null ? firePoint.position : transform.position + Vector3.up * 0.5f;
            var pool = ServiceLocator.Get<ProjectilePool>();

            if (pool != null)
            {
                pool.Spawn(unitData.projectilePrefab, spawnPos, Quaternion.identity, targetBuilding, unitData.attackDamage);
            }
            else
            {
                AplicarDanoDirectoAlEdificio();
            }
        }
        else
        {
            AplicarDanoDirectoAlEdificio();
        }
    }

    private void AplicarDanoDirectoAlEdificio()
    {
        if (targetBuilding == null) return;

        BuildingHealth health = targetBuilding.GetComponentInParent<BuildingHealth>();
        if (health != null)
        {
            health.TakeDamage(unitData.attackDamage);
        }
        else
        {
            Debug.LogWarning($"[UnitController] El edificio '{targetBuilding.name}' no tiene componente BuildingHealth.");
        }
    }

    public void TakeDamage(float amount)
    {
        currentHealth -= amount;
        if (currentHealth <= 0f)
        {
            Destroy(gameObject);
        }
    }

    private void HandleSpriteFlip()
    {
        if (spriteRenderer == null || agent == null) return;

        Vector3 worldVelocity = new Vector3(agent.velocity.x, 0f, agent.velocity.z);

        if (worldVelocity.sqrMagnitude > movementThreshold * movementThreshold)
        {
            Vector3 cameraRelativeVelocity = mainCamera.transform.InverseTransformDirection(worldVelocity);
            if (cameraRelativeVelocity.x > 0.05f) spriteRenderer.flipX = false;
            else if (cameraRelativeVelocity.x < -0.05f) spriteRenderer.flipX = true;
        }
        else if (targetBuilding != null)
        {
            Vector3 dirToTarget = targetBuilding.position - transform.position;
            Vector3 cameraRelativeDir = mainCamera.transform.InverseTransformDirection(dirToTarget);
            if (cameraRelativeDir.x > 0.05f) spriteRenderer.flipX = false;
            else if (cameraRelativeDir.x < -0.05f) spriteRenderer.flipX = true;
        }
    }

    private void LateUpdate()
    {
        if (mainCamera == null)
        {
            mainCamera = Camera.main;
            if (mainCamera == null) return;
        }

        Vector3 targetPosition = transform.position + mainCamera.transform.rotation * Vector3.forward;
        Vector3 targetUp = mainCamera.transform.rotation * Vector3.up;

        if (lockYRotation)
        {
            targetPosition.y = transform.position.y;
            targetUp = Vector3.up;
        }

        transform.LookAt(targetPosition, targetUp);
    }
}