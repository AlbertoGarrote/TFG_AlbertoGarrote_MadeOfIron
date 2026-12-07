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

    [Header("Configuración de Movimiento y Combate")]
    public LayerMask groundLayer;
    public LayerMask buildingLayer;
    public float movementThreshold = 0.1f;

    [Tooltip("Distancia extra por encima de attackRange para detectar edificios automáticamente.")]
    public float extraAutoEngageRange = 1.5f;

    [Tooltip("Desviación máxima lateral permitida durante un Attack-Move (E + clic derecho) para no dispersarse.")]
    public float maxAttackMoveLateralOffset = 2.5f;

    [Tooltip("Tiempo en segundos antes de buscar un pequeño hueco lateral si está bloqueado.")]
    public float surroundRepositionInterval = 1.1f;

    [Tooltip("Separación corta al rodear un edificio sin dispersarse.")]
    public float surroundRadiusPadding = 0.6f;

    public bool IsSelected { get; private set; }

    private float currentHealth;
    private float attackTimer;
    private float scanTimer;
    private float surroundTimer;

    private Transform targetBuilding;
    private Transform forcedTargetBuilding;
    private bool isAttackMoving = false;
    private Vector3 attackMoveStartPos;
    private Vector3 attackMoveDestination;
    private bool hasAttackMoveDestination = false;
    private Vector3 currentSurroundOffset = Vector3.zero;
    private bool hasSurroundOffset = false;

    private static readonly Collider[] overlapBuffer = new Collider[32];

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

    private float GetAutoEngageRadius()
    {
        float baseRange = unitData != null ? unitData.attackRange : 3f;
        return baseRange + Mathf.Max(0.25f, extraAutoEngageRange);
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

        if (targetBuilding == null || !targetBuilding.gameObject.activeInHierarchy)
        {
            targetBuilding = null;
            forcedTargetBuilding = null;
            hasSurroundOffset = false;
        }

        scanTimer -= Time.deltaTime;
        if (scanTimer <= 0f)
        {
            scanTimer = 0.2f;
            EvaluarAutoAtaque();
        }

        if (targetBuilding != null)
        {
            GestionarOrdenAtaque();
        }
        else if (isAttackMoving && hasAttackMoveDestination)
        {
            GestionarAttackMove();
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
        isAttackMoving = false;
        hasAttackMoveDestination = false;
        targetBuilding = null;
        forcedTargetBuilding = null;
        hasSurroundOffset = false;

        if (agent != null && agent.isActiveAndEnabled)
        {
            agent.stoppingDistance = 0.1f;
            agent.isStopped = false;
            agent.SetDestination(destination);
        }
    }

    public void AttackMoveToDestination(Vector3 destination)
    {
        isAttackMoving = true;
        hasAttackMoveDestination = true;
        attackMoveStartPos = transform.position;
        attackMoveDestination = destination;
        targetBuilding = null;
        forcedTargetBuilding = null;
        hasSurroundOffset = false;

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

        isAttackMoving = false;
        hasAttackMoveDestination = false;
        forcedTargetBuilding = building;
        targetBuilding = building;
        hasSurroundOffset = false;
        surroundTimer = 0f;

        if (agent != null && agent.isActiveAndEnabled)
        {
            agent.stoppingDistance = Mathf.Max(0.4f, unitData.attackRange * 0.85f);
            agent.isStopped = false;
            agent.SetDestination(CalcularPuntoDeAproximacion(building));
        }
    }

    private void EvaluarAutoAtaque()
    {
        if (unitData == null) return;

        // Si es movimiento puro (sin Attack-Move) y no hay objetivo forzado, no interrumpimos la marcha
        if (!isAttackMoving && targetBuilding == null && agent != null && agent.hasPath && !agent.isStopped)
        {
            return;
        }

        if (forcedTargetBuilding != null && forcedTargetBuilding.gameObject.activeInHierarchy)
        {
            targetBuilding = forcedTargetBuilding;
            return;
        }

        Transform cercano = BuscarEdificioAdecuado(GetAutoEngageRadius());
        if (cercano != null)
        {
            if (targetBuilding != cercano)
            {
                targetBuilding = cercano;
                hasSurroundOffset = false;
                surroundTimer = 0f;
            }
        }
        else if (isAttackMoving)
        {
            // Sin edificios en su pasillo/rango: asegurar que sigue avanzando hacia el destino
            targetBuilding = null;
            hasSurroundOffset = false;
            if (agent != null && agent.isActiveAndEnabled && hasAttackMoveDestination)
            {
                agent.stoppingDistance = 0.1f;
                agent.isStopped = false;
                agent.SetDestination(attackMoveDestination);
            }
        }
        else
        {
            targetBuilding = null;
        }
    }

    private Transform BuscarEdificioAdecuado(float radius)
    {
        int mask = buildingLayer.value != 0 ? buildingLayer.value : ~0;
        int count = Physics.OverlapSphereNonAlloc(transform.position, radius, overlapBuffer, mask);

        Transform mejorEdificio = null;
        float mejorScore = float.MaxValue;

        Vector3 lineDir = Vector3.zero;
        float lineLength = 0f;
        if (isAttackMoving && hasAttackMoveDestination)
        {
            Vector3 flatDelta = new Vector3(
                attackMoveDestination.x - attackMoveStartPos.x,
                0f,
                attackMoveDestination.z - attackMoveStartPos.z
            );
            lineLength = flatDelta.magnitude;
            if (lineLength > 0.01f)
            {
                lineDir = flatDelta / lineLength;
            }
        }

        for (int i = 0; i < count; i++)
        {
            Collider col = overlapBuffer[i];
            if (col == null) continue;

            BuildingHealth bh = col.GetComponentInParent<BuildingHealth>();
            if (bh == null || !bh.gameObject.activeInHierarchy) continue;

            Vector3 closest = col.ClosestPoint(transform.position);
            float distSqr = (closest - transform.position).sqrMagnitude;

            // En Attack-Move, filtramos para que no se desvíe mucho del pasillo hacia el destino
            if (isAttackMoving && hasAttackMoveDestination && lineLength > 0.01f)
            {
                Vector3 fromStart = new Vector3(
                    closest.x - attackMoveStartPos.x,
                    0f,
                    closest.z - attackMoveStartPos.z
                );
                float proj = Vector3.Dot(fromStart, lineDir);
                float clampedProj = Mathf.Clamp(proj, 0f, lineLength);
                Vector3 closestOnSegment = attackMoveStartPos + lineDir * clampedProj;
                float lateralDist = Vector3.Distance(
                    new Vector3(closest.x, 0f, closest.z),
                    new Vector3(closestOnSegment.x, 0f, closestOnSegment.z)
                );

                if (lateralDist > maxAttackMoveLateralOffset && distSqr > unitData.attackRange * unitData.attackRange)
                {
                    continue;
                }
            }

            if (distSqr < mejorScore)
            {
                mejorScore = distSqr;
                mejorEdificio = bh.transform;
            }
        }

        return mejorEdificio;
    }

    private void GestionarAttackMove()
    {
        if (agent == null || !agent.isActiveAndEnabled || !hasAttackMoveDestination) return;

        Vector3 posFlat = new Vector3(transform.position.x, 0f, transform.position.z);
        Vector3 destFlat = new Vector3(attackMoveDestination.x, 0f, attackMoveDestination.z);

        if (Vector3.Distance(posFlat, destFlat) <= 0.6f)
        {
            isAttackMoving = false;
            hasAttackMoveDestination = false;
            agent.isStopped = true;
            agent.ResetPath();
            return;
        }

        agent.stoppingDistance = 0.1f;
        agent.isStopped = false;
        if (!agent.hasPath || Vector3.Distance(agent.destination, attackMoveDestination) > 0.2f)
        {
            agent.SetDestination(attackMoveDestination);
        }
    }

    private void GestionarOrdenAtaque()
    {
        if (unitData == null || targetBuilding == null) return;

        Vector3 posUnidad = new Vector3(transform.position.x, 0f, transform.position.z);
        Vector3 closestPoint = ObtenerPuntoMasCercanoEdificio(targetBuilding);
        Vector3 posEdificio = new Vector3(closestPoint.x, 0f, closestPoint.z);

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
            surroundTimer -= Time.deltaTime;
            bool estaAtascado = agent != null && agent.isActiveAndEnabled &&
                                agent.velocity.sqrMagnitude < 0.04f && agent.remainingDistance > 0.25f;

            if (estaAtascado || surroundTimer <= 0f)
            {
                surroundTimer = surroundRepositionInterval;
                hasSurroundOffset = true;
                currentSurroundOffset = CalcularOffsetRodeoCompacto(targetBuilding);
            }

            if (agent != null && agent.isActiveAndEnabled)
            {
                agent.stoppingDistance = Mathf.Max(0.35f, unitData.attackRange * 0.75f);
                agent.isStopped = false;
                agent.SetDestination(CalcularPuntoDeAproximacion(targetBuilding));
            }
        }
    }

    private Vector3 ObtenerPuntoMasCercanoEdificio(Transform building)
    {
        Collider buildingCollider = building.GetComponentInChildren<Collider>();
        if (buildingCollider != null)
        {
            return buildingCollider.ClosestPoint(transform.position);
        }
        return building.position;
    }

    private Vector3 CalcularPuntoDeAproximacion(Transform building)
    {
        Vector3 basePoint = ObtenerPuntoMasCercanoEdificio(building);
        Vector3 finalPoint = hasSurroundOffset ? basePoint + currentSurroundOffset : basePoint;

        // Si estamos en Attack-Move, limitamos el rodeo para que no se salga del pasillo hacia el destino
        if (isAttackMoving && hasAttackMoveDestination)
        {
            Vector3 toDest = new Vector3(
                attackMoveDestination.x - transform.position.x,
                0f,
                attackMoveDestination.z - transform.position.z
            );
            if (toDest.sqrMagnitude > 0.01f)
            {
                Vector3 forward = toDest.normalized;
                Vector3 delta = new Vector3(finalPoint.x - basePoint.x, 0f, finalPoint.z - basePoint.z);
                float along = Vector3.Dot(delta, forward);
                Vector3 lateral = delta - forward * along;
                if (lateral.magnitude > maxAttackMoveLateralOffset * 0.5f)
                {
                    lateral = lateral.normalized * (maxAttackMoveLateralOffset * 0.5f);
                }
                finalPoint = basePoint + forward * Mathf.Max(0f, along) + lateral;
            }
        }

        if (NavMesh.SamplePosition(finalPoint, out NavMeshHit hit, 1.5f, NavMesh.AllAreas))
        {
            return hit.position;
        }
        return basePoint;
    }

    private Vector3 CalcularOffsetRodeoCompacto(Transform building)
    {
        float seed = Mathf.Abs(GetInstanceID()) * 137.5f + Time.time * 30f;
        float angleRad = (seed % 360f) * Mathf.Deg2Rad;
        float radius = Mathf.Min(unitData.attackRange * 0.6f, 0.8f + surroundRadiusPadding);

        return new Vector3(Mathf.Cos(angleRad) * radius, 0f, Mathf.Sin(angleRad) * radius);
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