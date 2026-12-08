using UnityEngine;

// 8. COLOSO DE HIERRO (Espacio 6 - Tanque pesado: inmune al retroceso y destruye muros al avanzar)
public class ColosoDeHierroUnit : UnitController
{
    [Header("Aplastamiento Sísmico")]
    public float radioAplastamientoMuros = 1.6f;
    public float danoAplastamientoMuros = 999f;

    private static readonly Collider[] wallBuffer = new Collider[12];
    private float stompTimer = 0f;

    protected override void OnUnitUpdate()
    {
        stompTimer -= Time.deltaTime;
        if (stompTimer > 0f || agent == null || agent.velocity.sqrMagnitude < 0.1f) return;

        stompTimer = 0.25f;
        int mask = buildingLayer.value != 0 ? buildingLayer.value : ~0;
        int count = Physics.OverlapSphereNonAlloc(transform.position, radioAplastamientoMuros, wallBuffer, mask);

        for (int i = 0; i < count; i++)
        {
            Collider col = wallBuffer[i];
            if (col == null) continue;

            // Si el nombre o tag corresponde a un muro, lo aplasta al pasar
            if (col.gameObject.name.ToLower().Contains("muro") || col.CompareTag("Wall"))
            {
                BuildingHealth bh = col.GetComponentInParent<BuildingHealth>();
                if (bh != null)
                {
                    bh.TakeDamage(danoAplastamientoMuros);
                }
            }
        }
    }

    protected override float ModificarDanoEntrante(float amount, bool isRangedOrDistant)
    {
        // Inmune a penalizaciones de retroceso / empuje
        return base.ModificarDanoEntrante(amount, isRangedOrDistant);
    }
}
