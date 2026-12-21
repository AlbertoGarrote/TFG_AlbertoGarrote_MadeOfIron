using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

public class PlatoonMarchController : MonoBehaviour
{
    [Header("Ajustes Estilo Imperium")]
    public float turnSpeedDegPerSec = 240f;
    public float updateInterval = 0.06f;
    public float minSpeedMultiplier = 0.85f;
    public float maxSpeedMultiplier = 2.25f;
    public float arrivalRadius = 0.85f;
    public float navMeshSampleRadius = 1.2f;

    private readonly List<FormationSlotOffset> slots = new List<FormationSlotOffset>();
    private Vector3 currentAnchor;
    private Vector3 targetAnchor;
    private Vector3 currentForward = Vector3.forward;
    private Vector3 targetForward = Vector3.forward;
    private float baseSpeed = 3.5f;
    private float timer;
    private bool active;
    private bool activeAttackMove;

    public void IssueFormationOrder(
        List<UnitController> units,
        Vector3 destinationAnchor,
        Vector3 desiredForward,
        float spacing,
        bool attackMove)
    {
        slots.Clear();
        if (units == null || units.Count == 0)
        {
            active = false;
            return;
        }

        Vector3 sum = Vector3.zero;
        Vector3 forwardSum = Vector3.zero;
        int validCount = 0;

        foreach (var u in units)
        {
            if (u == null) continue;
            u.CancelarAtaqueEnCurso();
            sum += u.transform.position;

            Vector3 f = u.transform.forward;
            f.y = 0f;
            if (f.sqrMagnitude > 0.001f) forwardSum += f.normalized;

            validCount++;
        }

        if (validCount == 0)
        {
            active = false;
            return;
        }

        currentAnchor = sum / validCount;
        targetAnchor = destinationAnchor;
        activeAttackMove = attackMove;

        if (forwardSum.sqrMagnitude > 0.001f)
        {
            currentForward = forwardSum.normalized;
        }
        else
        {
            Vector3 toDest = targetAnchor - currentAnchor;
            toDest.y = 0f;
            currentForward = toDest.sqrMagnitude > 0.001f ? toDest.normalized : Vector3.forward;
        }

        Vector3 flatTargetFwd = new Vector3(desiredForward.x, 0f, desiredForward.z);
        targetForward = flatTargetFwd.sqrMagnitude > 0.001f ? flatTargetFwd.normalized : currentForward;

        baseSpeed = PlatoonFormationHelper.CalculateAverageSpeed(units);
        slots.AddRange(PlatoonFormationHelper.ComputeImperiumLocalOffsets(units, spacing));

        active = true;
        timer = 0f;
        StepFormation(0f, forceOrder: true);
    }

    private void Update()
    {
        if (!active) return;

        timer -= Time.deltaTime;
        if (timer > 0f) return;
        timer = updateInterval;

        StepFormation(updateInterval, forceOrder: false);
    }

    private void StepFormation(float dt, bool forceOrder)
    {
        slots.RemoveAll(s => s.unit == null);
        if (slots.Count == 0)
        {
            active = false;
            return;
        }

        // 1. Girar el bloque rígido
        float angleDiff = Vector3.SignedAngle(currentForward, targetForward, Vector3.up);
        float maxStepDeg = turnSpeedDegPerSec * Mathf.Max(dt, 0.016f);
        float stepDeg = Mathf.Clamp(angleDiff, -maxStepDeg, maxStepDeg);
        currentForward = (Quaternion.Euler(0f, stepDeg, 0f) * currentForward).normalized;
        Vector3 currentRight = Vector3.Cross(Vector3.up, currentForward).normalized;

        // 2. Avanzar el ancla del bloque
        Vector3 toTarget = targetAnchor - currentAnchor;
        toTarget.y = 0f;
        float distToTarget = toTarget.magnitude;

        if (distToTarget <= arrivalRadius && Mathf.Abs(angleDiff) < 8f)
        {
            active = false;
            foreach (var s in slots)
            {
                if (s.unit != null) s.unit.ResetToBaseSpeed();
            }
            return;
        }

        float stepDist = Mathf.Min(distToTarget, baseSpeed * Mathf.Max(dt, updateInterval));
        if (distToTarget > 0.001f)
        {
            currentAnchor += toTarget.normalized * stepDist;
        }

        float remainingTime = Mathf.Max(0.25f, (distToTarget - stepDist) / Mathf.Max(0.5f, baseSpeed));

        // 3. Asignar slots y compensar velocidad del ala exterior/interior
        foreach (var s in slots)
        {
            UnitController u = s.unit;
            if (u == null) continue;

            // En modo ataque normal, si una unidad ya entró en combate tras el forceOrder, no la sacamos a la fuerza
            if (!forceOrder && !activeAttackMove && (u.IsAttacking || u.HasActiveCombatTarget))
            {
                continue;
            }

            Vector3 desiredSlot = currentAnchor + currentRight * s.localXZ.x + currentForward * s.localXZ.y;
            if (NavMesh.SamplePosition(desiredSlot, out NavMeshHit hit, navMeshSampleRadius, NavMesh.AllAreas))
            {
                desiredSlot = hit.position;
            }

            float unitDist = Vector3.Distance(
                new Vector3(u.transform.position.x, 0f, u.transform.position.z),
                new Vector3(desiredSlot.x, 0f, desiredSlot.z)
            );

            float unitBase = u.unitData != null ? Mathf.Max(0.5f, u.unitData.moveSpeed) : baseSpeed;
            float neededSpeed = unitDist / remainingTime;
            float clampedSpeed = Mathf.Clamp(neededSpeed, unitBase * minSpeedMultiplier, unitBase * maxSpeedMultiplier);

            u.SetPlatoonMarchSpeed(clampedSpeed);

            if (forceOrder)
            {
                if (activeAttackMove) u.AttackMoveToDestination(desiredSlot);
                else u.MoveToDestination(desiredSlot);
            }
            else
            {
                u.UpdateFormationSlotDestination(desiredSlot);
            }
        }
    }
}