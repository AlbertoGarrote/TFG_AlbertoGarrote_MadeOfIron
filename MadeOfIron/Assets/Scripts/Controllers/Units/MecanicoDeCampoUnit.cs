using UnityEngine;

// 7. MECÁNICO DE CAMPO (Espacio 3 - Soporte: repara progresivamente aliados de su pelotón)
public class MecanicoDeCampoUnit : UnitController
{
    [Header("Arco de Soldadura")]
    public float radioReparacion = 4.5f;
    public float curacionPorSegundo = 12f;
    [Range(0f, 0.5f)] public float autoReparacionRelativa = 0.15f;

    private float healTickTimer = 0f;

    protected override void OnUnitUpdate()
    {
        healTickTimer += Time.deltaTime;
        if (healTickTimer < 0.5f) return;

        float dt = healTickTimer;
        healTickTimer = 0f;

        UnitController[] units = FindObjectsByType<UnitController>(FindObjectsSortMode.None);
        foreach (var u in units)
        {
            if (u == null || u.PlatoonId != PlatoonId) continue;
            if (u.CurrentHealth <= 0f || u.CurrentHealth >= u.MaxHealth) continue;

            float dist = Vector3.Distance(transform.position, u.transform.position);
            if (dist <= radioReparacion)
            {
                float healAmount = curacionPorSegundo * dt;
                if (u == this) healAmount *= autoReparacionRelativa;
                u.Heal(healAmount);
            }
        }
    }
}
