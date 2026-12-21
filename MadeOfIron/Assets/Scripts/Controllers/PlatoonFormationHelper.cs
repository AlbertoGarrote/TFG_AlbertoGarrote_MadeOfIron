using System.Collections.Generic;
using UnityEngine;

public enum FormationSlotRole
{
    FrontTank = 0, // Delante: ColosoDeHierro, Acorazado
    MidMelee = 1, // Centro: Demoledor, Chatarrero
    Flank = 2, // Laterales: Rastreador
    Ranged = 3, // Atrás daño: TiradorDeOxido, Artillero
    Support = 4  // Retaguardia: MecanicoDeCampo
}

public struct FormationSlotOffset
{
    public UnitController unit;
    public Vector2 localXZ; // x = derecha/izquierda, y = adelante/atrás
}

public static class PlatoonFormationHelper
{
    public static FormationSlotRole GetSlotRole(UnitController unit)
    {
        if (unit == null) return FormationSlotRole.MidMelee;
        if (unit is ColosoDeHierroUnit || unit is AcorazadoUnit) return FormationSlotRole.FrontTank;
        if (unit is RastreadorUnit) return FormationSlotRole.Flank;
        if (unit is DemoledorUnit || unit is ChatarreroUnit) return FormationSlotRole.MidMelee;
        if (unit is TiradorDeOxidoUnit || unit is ArtilleroUnit) return FormationSlotRole.Ranged;
        if (unit is MecanicoDeCampoUnit) return FormationSlotRole.Support;

        float range = unit.unitData != null ? unit.unitData.attackRange : 3f;
        return range <= 3.5f ? FormationSlotRole.MidMelee : FormationSlotRole.Ranged;
    }

    public static int GetFrontlinePriority(UnitController unit) => (int)GetSlotRole(unit);

    public static int GetPrefabFrontlinePriority(GameObject prefab)
    {
        if (prefab == null) return 50;
        return GetFrontlinePriority(prefab.GetComponent<UnitController>());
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
    /// Calcula el rectángulo local rígido del pelotón (sin depender de la rotación actual).
    /// </summary>
    public static List<FormationSlotOffset> ComputeImperiumLocalOffsets(
        List<UnitController> units,
        float spacing = 1.55f)
    {
        var result = new List<FormationSlotOffset>(units.Count);
        if (units.Count == 0) return result;

        var front = new List<UnitController>();
        var mid = new List<UnitController>();
        var flanks = new List<UnitController>();
        var ranged = new List<UnitController>();
        var support = new List<UnitController>();

        foreach (var u in units)
        {
            switch (GetSlotRole(u))
            {
                case FormationSlotRole.FrontTank: front.Add(u); break;
                case FormationSlotRole.MidMelee: mid.Add(u); break;
                case FormationSlotRole.Flank: flanks.Add(u); break;
                case FormationSlotRole.Ranged: ranged.Add(u); break;
                case FormationSlotRole.Support: support.Add(u); break;
            }
        }

        var map = new Dictionary<UnitController, Vector2>(units.Count);

        void FillRow(List<UnitController> group, float zOffset, float widthMult = 1f)
        {
            int n = group.Count;
            for (int i = 0; i < n; i++)
            {
                float centered = i - (n - 1) * 0.5f;
                map[group[i]] = new Vector2(centered * spacing * widthMult, zOffset);
            }
        }

        FillRow(front, +spacing * 1.4f);
        FillRow(mid, 0f);
        FillRow(ranged, -spacing * 1.3f);
        FillRow(support, -spacing * 2.3f);

        float flankSpread = Mathf.Max(2.2f, (mid.Count * 0.5f + 1.4f) * spacing);
        for (int i = 0; i < flanks.Count; i++)
        {
            float side = (i % 2 == 0) ? -1f : 1f;
            float depth = (i / 2) * spacing * 1.1f;
            map[flanks[i]] = new Vector2(side * flankSpread, spacing * 0.5f - depth);
        }

        foreach (var u in units)
        {
            result.Add(new FormationSlotOffset
            {
                unit = u,
                localXZ = map.TryGetValue(u, out Vector2 v) ? v : Vector2.zero
            });
        }

        return result;
    }

    public static List<Vector3> ComputeImperiumFormation(
        List<UnitController> units,
        Vector3 anchorPos,
        Vector3 forwardDir,
        float spacing = 1.55f)
    {
        var offsets = ComputeImperiumLocalOffsets(units, spacing);
        var positions = new List<Vector3>(offsets.Count);

        Vector3 forward = new Vector3(forwardDir.x, 0f, forwardDir.z);
        if (forward.sqrMagnitude < 0.001f) forward = Vector3.forward;
        forward.Normalize();
        Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;

        for (int i = 0; i < offsets.Count; i++)
        {
            Vector2 xz = offsets[i].localXZ;
            positions.Add(anchorPos + right * xz.x + forward * xz.y);
        }

        return positions;
    }

    public static List<Vector3> ComputeSpawnFormation(
        List<GameObject> orderedPrefabs,
        Vector3 anchorPos,
        Vector3 forwardDir,
        float colSpacing = 1.4f,
        float rowSpacing = 1.5f)
    {
        var positions = new List<Vector3>(orderedPrefabs.Count);
        int total = orderedPrefabs.Count;
        if (total == 0) return positions;

        Vector3 forward = new Vector3(forwardDir.x, 0f, forwardDir.z);
        if (forward.sqrMagnitude < 0.001f) forward = Vector3.forward;
        forward.Normalize();
        Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;

        int cols = Mathf.Clamp(Mathf.CeilToInt(Mathf.Sqrt(total * 1.5f)), 1, Mathf.Max(1, total));
        int rows = Mathf.CeilToInt((float)total / cols);

        for (int i = 0; i < total; i++)
        {
            int row = i / cols;
            int col = i % cols;
            int itemsInRow = (row == rows - 1) ? (total - row * cols) : cols;
            float centeredCol = col - (itemsInRow - 1) * 0.5f;
            float forwardOffset = ((rows - 1) * 0.5f - row) * rowSpacing;
            positions.Add(anchorPos + right * (centeredCol * colSpacing) + forward * forwardOffset);
        }
        return positions;
    }
}