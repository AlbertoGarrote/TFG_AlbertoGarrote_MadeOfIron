using UnityEngine;

// 4. ACORAZADO (Espacio 3 - Tanque de línea: absorbe parte del daño de aliados cercanos del mismo pelotón)
public class AcorazadoUnit : UnitController
{
    [Header("Placa de Intercepción")]
    public float radioIntercepcion = 4.0f;
    [Range(0f, 0.6f)] public float porcentajeAbsorcionAliados = 0.25f;

    public bool TryAbsorbAllyDamage(UnitController ally, float incomingDamage, out float absorbedAmount)
    {
        absorbedAmount = 0f;
        if (ally == null || ally == this || ally.PlatoonId != PlatoonId) return false;
        if (currentHealth <= 5f) return false;

        float dist = Vector3.Distance(transform.position, ally.transform.position);
        if (dist > radioIntercepcion) return false;

        absorbedAmount = incomingDamage * porcentajeAbsorcionAliados;
        currentHealth -= absorbedAmount;
        if (currentHealth <= 0f)
        {
            currentHealth = 0f;
            OnUnitDestroyed();
            Destroy(gameObject);
        }
        return true;
    }

    public override void TakeDamage(float amount)
    {
        base.TakeDamage(amount);
    }
}