using System.Collections.Generic;
using UnityEngine;

public static class PlatoonFormationHelper
{
    public static int GetFrontlinePriority(UnitController unit)
    {
        if (unit == null) return 50;
        if (unit is ColosoDeHierroUnit) return 0;
        if (unit is AcorazadoUnit) return 1;
        if (unit is DemoledorUnit) return 2;
        if (unit is ChatarreroUnit) return 3;
        if (unit is RastreadorUnit) return 4;
        if (unit is TiradorDeOxidoUnit) return 5;
        if (unit is ArtilleroUnit) return 6;
        if (unit is MecanicoDeCampoUnit) return 7;

        // Respaldo si no es subclase específica: unidades con poco rango van delante
        float range = unit.unitData != null ? unit.unitData.attackRange : 3f;
        return range <= 3.5f ? 2 : 6;
    }

    public static float CalculateAverageSpeed(List<UnitController> units)
    {
        if (units == null || units.Count == 0) return 3.5f;

        float sum = 0f;
        int count = 0;

        foreach (var u in units)
        {
            if (u == null || u.unitData == null) continue;
            sum += u.unitData.moveSpeed;
            count++;
        }

        return count > 0 ? sum / count : 3.5f;
    }

    /// <summary>
    /// Devuelve posiciones en rectángulo donde las primeras unidades del array ordenado
    /// quedan en la fila delantera (más cercana al sentido de avance).
    /// </summary>
    public static List<Vector3> ComputeRectangleFormation(
        List<UnitController> orderedUnits,
        Vector3 originPos,
        Vector3 destinationPos,
        float colSpacing = 1.4f,
        float rowSpacing = 1.5f)
    {
        List<Vector3> positions = new List<Vector3>(orderedUnits.Count);
        int total = orderedUnits.Count;
        if (total == 0) return positions;

        Vector3 forward = new Vector3(destinationPos.x - originPos.x, 0f, destinationPos.z - originPos.z);
        if (forward.sqrMagnitude < 0.001f) forward = Vector3.forward;
        forward.Normalize();

        Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;

        // Rectángulo ancho (más columnas que filas cuando hay varias unidades)
        int cols = Mathf.Clamp(Mathf.CeilToInt(Mathf.Sqrt(total * 1.5f)), 1, Mathf.Max(1, total));
        int rows = Mathf.CeilToInt((float)total / cols);

        for (int i = 0; i < total; i++)
        {
            int row = i / cols; // row 0 = vanguardia (más adelantada hacia el destino)
            int col = i % cols;

            int itemsInThisRow = (row == rows - 1) ? (total - row * cols) : cols;
            float centeredCol = col - (itemsInThisRow - 1) * 0.5f;

            // Fila 0 va más adelante (+forward), filas posteriores quedan detrás (-forward)
            float forwardOffset = ((rows - 1) * 0.5f - row) * rowSpacing;
            float lateralOffset = centeredCol * colSpacing;

            Vector3 worldOffset = right * lateralOffset + forward * forwardOffset;
            positions.Add(destinationPos + worldOffset);
        }

        return positions;
    }
}