using UnityEngine;

// 6. RASTREADOR (Espacio 2 - Flanqueador rápido: reducción de daño lejano mientras se desplaza)
public class RastreadorUnit : UnitController
{
    [Header("Propulsión en Dunas")]
    [Range(0f, 0.8f)] public float reduccionDanoMoviendose = 0.35f;

    protected override float ModificarDanoEntrante(float amount, bool isRangedOrDistant)
    {
        float dmg = base.ModificarDanoEntrante(amount, isRangedOrDistant);
        bool estaMoviendose = agent != null && agent.velocity.sqrMagnitude > 0.25f;
        if (estaMoviendose && isRangedOrDistant)
        {
            dmg *= (1f - reduccionDanoMoviendose);
        }
        return dmg;
    }
}
