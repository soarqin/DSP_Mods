using System;
using System.Collections.Generic;
using System.Globalization;

namespace UXAssist.Common;

/// <summary>
/// Helpers for the floating doodads (meteorite / cargo ship / monolith / space station):
/// picking the nearest ones, naming them and resolving their live position and orbit velocity.
/// </summary>
internal static class DoodadCruise
{
    internal const int ListCount = 10;
    internal const int MinProtoId = 6;
    internal const int MaxProtoId = 9;

    internal static bool IsDoodad(DoodadData doodad) =>
        doodad != null && doodad.doodadId > 0 && doodad.cosmicMsgProtoId == 0
        && doodad.protoId >= MinProtoId && doodad.protoId <= MaxProtoId && IsValidPosition(doodad.uPosition);

    /// <summary>
    /// Fills <paramref name="result"/> with the nearest doodads; returns how many were written.
    /// The pool is the manager's doodads array (index 0 unused).
    /// </summary>
    internal static int CollectNearest(DoodadData[] pool, VectorLF3 playerPosition, List<DoodadData> result, int count = ListCount)
    {
        result.Clear();
        if (pool == null) return 0;
        for (int i = 1; i < pool.Length; i++)
        {
            var doodad = pool[i];
            if (!IsDoodad(doodad)) continue;
            double distance = (doodad.uPosition - playerPosition).sqrMagnitude;
            int insert = result.Count;
            while (insert > 0 && (result[insert - 1].uPosition - playerPosition).sqrMagnitude > distance) insert--;
            if (insert >= count) continue;
            result.Insert(insert, doodad);
            if (result.Count > count) result.RemoveAt(result.Count - 1);
        }
        return result.Count;
    }

    internal static string GetNameKey(int protoId) => protoId switch
    {
        6 => I18NKeys.DoodadMeteorite,
        7 => I18NKeys.DoodadCargoShip,
        8 => I18NKeys.DoodadMonolith,
        9 => I18NKeys.DoodadSpaceStation,
        _ => null
    };

    internal static string GetTypeName(DoodadData doodad)
    {
        var proto = doodad == null ? null : LDB.doodads.Select(doodad.protoId);
        if (proto != null)
        {
            // The prototype name is a locale key for vanilla entries.
            var name = proto.Name.Translate();
            if (!string.IsNullOrEmpty(name)) return name;
        }
        return GetNameKey(doodad?.protoId ?? 0)?.Translate() ?? string.Empty;
    }

    internal static string FormatTag(DoodadData doodad) =>
        string.Format(CultureInfo.InvariantCulture, "#{0}", doodad?.doodadId ?? 0);

    internal static string FormatTitle(DoodadData doodad) => GetTypeName(doodad) + " " + FormatTag(doodad);

    internal static string FormatRow(DoodadData doodad, VectorLF3 playerPosition, string ly, string au, string metres)
    {
        double distance = (doodad.uPosition - playerPosition).magnitude;
        return FormatTitle(doodad) + "   " + CosmicMessageCruise.FormatRemainingDistance(distance, ly, au, metres);
    }

    internal static bool TryGetPosition(DoodadData doodad, out VectorLF3 position, out VectorLF3 velocity)
    {
        position = default;
        velocity = default;
        if (!IsDoodad(doodad)) return false;
        position = doodad.uPosition;
        if (!CosmicMessageCruise.TryGetOrbitVelocity(doodad, out velocity)) velocity = default;
        return true;
    }

    private static bool IsValidPosition(VectorLF3 position) =>
        position.sqrMagnitude > 0 && !double.IsInfinity(position.sqrMagnitude);
}
