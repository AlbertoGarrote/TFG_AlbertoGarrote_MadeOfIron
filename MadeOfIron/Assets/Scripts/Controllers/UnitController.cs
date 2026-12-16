using System.Collections;
using System.Collections.Generic;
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

    protected NavMeshAgent agent;
    protected Camera mainCamera;

    [Header("Referencias Visuales y Audio")]
    public SpriteRenderer spriteRenderer;
    public GameObject selectionIndicator;
    public Transform firePoint;
    public bool lockYRotation = true;

    [Header("Animación y Sincronización de Ataque")]
    public Animator animator;
    public string isWalkingParam = "isWalking";
    public string attackTriggerParam = "Attack";
    [Tooltip("Segundos desde que empieza la animación de ataque hasta que se aplica el daño/disparo.")]
    public float attackImpactDelay = 0.15f;
    [Tooltip("Segundos totales que la unidad permanece quieta y firme durante su animación de ataque.")]
    public float attackLockDuration = 0.35f;

    protected MusicSoundManager soundController;

    [Header("Configuración de Movimiento y Combate")]
    public LayerMask groundLayer;
    public LayerMask buildingLayer;
    public float movementThreshold = 0.1f;
    public float extraAutoEngageRange = 1.5f;
    public float maxAttackMoveLateralOffset = 2.5f;
    public float surroundRepositionInterval = 1.1f;
    public float surroundRadiusPadding = 0.6f;

    public bool IsSelected { get; private set; }
    public bool IsAttacking { get; private set; }

    protected float currentHealth;
    public float CurrentHealth => currentHealth;
    public float MaxHealth => unitData != null ? unitData.maxHealth : 100f;

    protected float attackTimer;
    private float scanTimer;
    private float surroundTimer;

    protected Transform targetBuilding;
    protected Transform forcedTargetBuilding;
    private bool isAttackMoving = false;
    private Vector3 attackMoveStartPos;
    private Vector3 attackMoveDestination;
    private bool hasAttackMoveDestination = false;
    private Vector3 currentSurroundOffset = Vector3.zero;
    private bool hasSurroundOffset = false;

    private float? platoonMarchSpeedOverride = null;
    private static readonly Collider[] overlapBuffer = new Collider[32];

    private Coroutine pendingAttackCoroutine;
    private int defaultAvoidancePriority = 50;

    [Header("Balística de Proyectiles")]
    public ProjectileTrajectoryMode trajectoryMode = ProjectileTrajectoryMode.Direct;
    public float projectileSpeedMultiplier = 1f;
    public float arcHeight = 2.5f;

    protected virtual void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        if (agent != null)
        {
            defaultAvoidancePriority = agent.avoidancePriority;
        }

        if (spriteRenderer == null)
        {
            spriteRenderer = GetComponentInChildren<SpriteRenderer>();
        }

        if (animator == null)
        {
            animator = GetComponentInChildren<Animator>();
        }

        soundController = ServiceLocator.Get<MusicSoundManager>();

        InicializarEstadisticas();
        SetSelected(false);
    }

    protected virtual void Start()
    {
        mainCamera = Camera.main;
    }

    public void SetPlatoon(int id)
    {
        platoonId = id;
    }

    public void SetPlatoonMarchSpeed(float speed)
    {
        platoonMarchSpeedOverride = Mathf.Max(0.2f, speed);
        AplicarVelocidadAgent();
    }

    public void ResetToBaseSpeed()
    {
        platoonMarchSpeedOverride = null;
        AplicarVelocidadAgent();
    }

    protected void AplicarVelocidadAgent()
    {
        if (agent == null) return;
        float baseSpeed = unitData != null ? unitData.moveSpeed : 3.5f;
        agent.speed = platoonMarchSpeedOverride ?? baseSpeed;
    }

    protected virtual void InicializarEstadisticas()
    {
        if (unitData != null)
        {
            currentHealth = unitData.maxHealth;
            AplicarVelocidadAgent();
        }
        else
        {
            Debug.LogWarning($"[UnitController] La unidad {gameObject.name} no tiene un UnitDataSO asignado.");
        }
    }

    protected float GetAutoEngageRadius()
    {
        float baseRange = unitData != null ? unitData.attackRange : 3f;
        return baseRange + Mathf.Max(0.25f, extraAutoEngageRange);
    }

    protected virtual void Update()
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

        if (IsAttacking)
        {
            // Mientras ataca, permanece anclada en su sitio
            if (agent != null && agent.isActiveAndEnabled)
            {
                agent.isStopped = true;
                agent.velocity = Vector3.zero;
            }
        }
        else
        {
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
            else if (agent != null && !agent.pathPending && agent.remainingDistance <= agent.stoppingDistance + 0.05f)
            {
                ResetToBaseSpeed();
            }
        }

        ActualizarAnimacionMovimiento();
        OnUnitUpdate();
        HandleSpriteFlip();
    }

    protected virtual void OnUnitUpdate() { }

    private void ActualizarAnimacionMovimiento()
    {
        if (animator == null || string.IsNullOrEmpty(isWalkingParam)) return;

        bool moving = !IsAttacking &&
                      agent != null &&
                      agent.isActiveAndEnabled &&
                      !agent.isStopped &&
                      agent.velocity.sqrMagnitude > movementThreshold * movementThreshold;

        animator.SetBool(isWalkingParam, moving);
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

    public virtual void MoveToDestination(Vector3 destination)
    {
        CancelarAtaqueEnCurso();

        isAttackMoving = false;
        hasAttackMoveDestination = false;
        targetBuilding = null;
        forcedTargetBuilding = null;
        hasSurroundOffset = false;

        if (agent != null && agent.isActiveAndEnabled)
        {
            AplicarVelocidadAgent();
            agent.stoppingDistance = 0.1f;
            agent.isStopped = false;
            agent.SetDestination(destination);
        }
    }

    public virtual void AttackMoveToDestination(Vector3 destination)
    {
        CancelarAtaqueEnCurso();

        isAttackMoving = true;
        hasAttackMoveDestination = true;
        attackMoveStartPos = transform.position;
        attackMoveDestination = destination;
        targetBuilding = null;
        forcedTargetBuilding = null;
        hasSurroundOffset = false;

        if (agent != null && agent.isActiveAndEnabled)
        {
            AplicarVelocidadAgent();
            agent.stoppingDistance = 0.1f;
            agent.isStopped = false;
            agent.SetDestination(destination);
        }
    }

    public virtual void AttackTarget(Transform building)
    {
        if (building == null || unitData == null) return;

        if (forcedTargetBuilding != building)
        {
            CancelarAtaqueEnCurso();
        }

        isAttackMoving = false;
        hasAttackMoveDestination = false;
        forcedTargetBuilding = building;
        targetBuilding = building;
        hasSurroundOffset = false;
        surroundTimer = 0f;

        if (!IsAttacking && agent != null && agent.isActiveAndEnabled)
        {
            AplicarVelocidadAgent();
            agent.stoppingDistance = Mathf.Max(0.4f, unitData.attackRange * 0.85f);
            agent.isStopped = false;
            agent.SetDestination(CalcularPuntoDeAproximacion(building));
        }
    }

    private void EvaluarAutoAtaque()
    {
        if (unitData == null) return;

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
            if (lineLength > 0.01f) lineDir = flatDelta / lineLength;
        }

        for (int i = 0; i < count; i++)
        {
            Collider col = overlapBuffer[i];
            if (col == null) continue;

            BuildingHealth bh = col.GetComponentInParent<BuildingHealth>();
            if (bh == null || !bh.gameObject.activeInHierarchy) continue;

            Vector3 closest = col.ClosestPoint(transform.position);
            float distSqr = (closest - transform.position).sqrMagnitude;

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
            ResetToBaseSpeed();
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
                agent.velocity = Vector3.zero;
                agent.ResetPath();
            }

            if (attackTimer <= 0f && !IsAttacking)
            {
                attackTimer = unitData.attackCooldown;
                IniciarAtaqueConDelay();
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

    protected virtual void IniciarAtaqueConDelay()
    {
        if (pendingAttackCoroutine != null)
        {
            StopCoroutine(pendingAttackCoroutine);
        }

        pendingAttackCoroutine = StartCoroutine(RutinaAtaqueFirmes());
    }

    private IEnumerator RutinaAtaqueFirmes()
    {
        IsAttacking = true;

        // Bloquear desplazamiento y subir prioridad para que aliados no la empujen
        if (agent != null && agent.isActiveAndEnabled)
        {
            agent.isStopped = true;
            agent.velocity = Vector3.zero;
            agent.avoidancePriority = 1;
        }

        if (animator != null && !string.IsNullOrEmpty(attackTriggerParam))
        {
            animator.SetTrigger(attackTriggerParam);
        }

        float delay = Mathf.Max(0f, attackImpactDelay);
        if (delay > 0f)
        {
            yield return new WaitForSeconds(delay);
        }

        if (targetBuilding != null && targetBuilding.gameObject.activeInHierarchy && unitData != null)
        {
            EjecutarAtaque();
        }

        float extraLock = Mathf.Max(0f, attackLockDuration - delay);
        if (extraLock > 0f)
        {
            yield return new WaitForSeconds(extraLock);
        }

        FinalizarEstadoAtaque();
    }

    protected void CancelarAtaqueEnCurso()
    {
        if (pendingAttackCoroutine != null)
        {
            StopCoroutine(pendingAttackCoroutine);
            pendingAttackCoroutine = null;
        }

        FinalizarEstadoAtaque();
    }

    private void FinalizarEstadoAtaque()
    {
        IsAttacking = false;
        pendingAttackCoroutine = null;

        if (agent != null)
        {
            agent.avoidancePriority = defaultAvoidancePriority;
        }
    }

    protected Vector3 ObtenerPuntoMasCercanoEdificio(Transform building)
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

    protected virtual void EjecutarAtaque()
    {
        if (targetBuilding == null) return;
        AplicarDanoAEdificio(targetBuilding, unitData.attackDamage);
    }

    protected void AplicarDanoAEdificio(Transform building, float damage)
    {
        if (building == null || unitData == null) return;

        if (unitData.projectilePrefab != null)
        {
            Vector3 spawnPos = firePoint != null ? firePoint.position : transform.position + Vector3.up * 0.5f;
            var pool = ServiceLocator.Get<ProjectilePool>();

            if (pool != null)
            {
                Projectile proj = pool.Spawn(unitData.projectilePrefab, spawnPos, Quaternion.identity, building, damage);
                if (proj != null)
                {
                    ConfigurarProyectil(proj, building, damage);
                }
                return;
            }
        }

        BuildingHealth health = building.GetComponentInParent<BuildingHealth>();
        if (health != null)
        {
            health.TakeDamage(damage);
        }
    }

    protected virtual void ConfigurarProyectil(Projectile proj, Transform building, float damage)
    {
        proj.ConfigureTrajectory(trajectoryMode, projectileSpeedMultiplier, arcHeight);
    }

    public virtual void TakeDamage(float amount)
    {
        TakeDamage(amount, isRangedOrDistant: false);
    }

    public virtual void TakeDamage(float amount, bool isRangedOrDistant)
    {
        if (amount <= 0f) return;

        float damageToApply = amount;

        if (!(this is AcorazadoUnit))
        {
            AcorazadoUnit[] acorazados = FindObjectsByType<AcorazadoUnit>(FindObjectsSortMode.None);
            foreach (var acorazado in acorazados)
            {
                if (acorazado == null || acorazado == this) continue;

                if (acorazado.TryAbsorbAllyDamage(this, damageToApply, out float absorbed))
                {
                    damageToApply = Mathf.Max(0f, damageToApply - absorbed);
                    break;
                }
            }
        }

        float finalDamage = ModificarDanoEntrante(damageToApply, isRangedOrDistant);
        currentHealth -= finalDamage;

        if (currentHealth <= 0f)
        {
            currentHealth = 0f;
            OnUnitDestroyed();
            Destroy(gameObject);
        }
    }

    protected virtual float ModificarDanoEntrante(float amount, bool isRangedOrDistant)
    {
        return Mathf.Max(0f, amount);
    }

    protected virtual void OnUnitDestroyed() { }

    public virtual void Heal(float amount)
    {
        if (amount <= 0f || unitData == null) return;
        currentHealth = Mathf.Min(unitData.maxHealth, currentHealth + amount);
    }

    private void HandleSpriteFlip()
    {
        if (spriteRenderer == null || agent == null) return;

        Vector3 worldVelocity = new Vector3(agent.velocity.x, 0f, agent.velocity.z);

        if (!IsAttacking && worldVelocity.sqrMagnitude > movementThreshold * movementThreshold)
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