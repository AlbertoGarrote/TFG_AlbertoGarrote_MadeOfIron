using UnityEngine;

[RequireComponent(typeof(LineRenderer))]
public class BobinaArcoTurret : DefenseTurret
{
    [Header("Descarga Eléctrica Continua")]
    public LineRenderer arcLineRenderer;
    public float beamWidth = 0.12f;

    protected void Awake()
    {
        if (arcLineRenderer == null)
        {
            arcLineRenderer = GetComponent<LineRenderer>();
        }

        if (arcLineRenderer != null)
        {
            arcLineRenderer.positionCount = 2;
            arcLineRenderer.startWidth = beamWidth;
            arcLineRenderer.endWidth = beamWidth;
            arcLineRenderer.enabled = false;
        }
    }

    public override void InitializeFromData(BuildingItemSO data)
    {
        base.InitializeFromData(data);
        if (data == null || data.attackDamage <= 0f) attackDamage = 28f;
        if (data == null || data.attackRange <= 0f) attackRange = 9.5f;
    }

    protected override void OnNoUnitsInRange()
    {
        DisableBeam();
    }

    protected override void ExecuteTurretBehavior()
    {
        UnitController tankTarget = null;
        float highestMaxHealth = -1f;
        float bestDistSqr = float.MaxValue;

        foreach (var unit in candidateUnits)
        {
            float maxHp = unit.MaxHealth;
            bool isHeavyTank = unit is ColosoDeHierroUnit || unit is AcorazadoUnit;
            float scoreHp = isHeavyTank ? maxHp + 10000f : maxHp;
            float distSqr = (unit.transform.position - transform.position).sqrMagnitude;

            if (scoreHp > highestMaxHealth || (Mathf.Approximately(scoreHp, highestMaxHealth) && distSqr < bestDistSqr))
            {
                highestMaxHealth = scoreHp;
                bestDistSqr = distSqr;
                tankTarget = unit;
            }
        }

        if (tankTarget != null)
        {
            DamageUnit(tankTarget, attackDamage * Time.deltaTime);
            UpdateBeam(tankTarget);
        }
        else
        {
            DisableBeam();
        }
    }

    private void UpdateBeam(UnitController target)
    {
        if (arcLineRenderer == null || target == null) return;

        Vector3 startPos = firePoint != null ? firePoint.position : transform.position + Vector3.up * 1.5f;
        Vector3 endPos = target.transform.position + Vector3.up * 0.8f;

        arcLineRenderer.enabled = true;
        arcLineRenderer.positionCount = 2;
        arcLineRenderer.startWidth = beamWidth;
        arcLineRenderer.endWidth = beamWidth;
        arcLineRenderer.SetPosition(0, startPos);
        arcLineRenderer.SetPosition(1, endPos);
    }

    private void DisableBeam()
    {
        if (arcLineRenderer != null && arcLineRenderer.enabled)
        {
            arcLineRenderer.enabled = false;
        }
    }

    private void OnDisable()
    {
        DisableBeam();
    }
}