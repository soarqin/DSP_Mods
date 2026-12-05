using System;
using System.Globalization;
using System.Linq;

namespace UXAssist.Common;

internal static class CosmicMessageCruise
{
    // Distances use the starmap's center-to-center measurement.
    internal const int MinFollowDistance = 50;
    internal const int MaxFollowDistance = 500;
    internal const int DefaultFollowDistance = 200;
    private const double FinalApproachSpeed = 8.0;
    private const double MaxSettleSpeed = 12.0;
    private const double SettledSpeed = 0.5;
    private const int LunarRoverProtoId = 2;
    internal const double MoonBypassSpeed = 30.0;

    private static bool IsListedId(int id) => id is >= 1 and <= 19 or 99 or 100;

    internal static CosmicMessageProto[] GetCoordinates(CosmicMessageProto[] protos) =>
        protos?.Where(proto => proto != null && IsListedId(proto.ID) && IsValidPosition(proto.Position))
            .OrderBy(proto => proto.ID).ToArray() ?? Array.Empty<CosmicMessageProto>();

    internal static string FormatNumber(int id) => "#" + id.ToString(CultureInfo.InvariantCulture);

    internal static string FormatTarget(int id, string bodyName) => string.IsNullOrEmpty(bodyName)
        ? FormatNumber(id) : FormatNumber(id) + " " + bodyName;

    internal static string FormatCoordinates(CosmicMessageProto proto, string bodyName) => string.Format(CultureInfo.InvariantCulture,
        "{0}   X {1:+0;-0;0}   Y {2:+0;-0;0}   Z {3:+0;-0;0}",
        FormatTarget(proto.ID, bodyName), (double)proto.Position.x, (double)proto.Position.y, (double)proto.Position.z);

    // Read the loaded object: its prototype already accounts for both the seed and any saved override.
    internal static string GetBodyNameKey(int id, DoodadData[] messages) => FindMessage(id, messages)?.protoId switch
    {
        1 => I18NKeys.CosmicMessageDaedalus,
        LunarRoverProtoId => I18NKeys.CosmicMessageLunarRover,
        3 => I18NKeys.CosmicMessageNyanCat,
        4 => I18NKeys.CosmicMessagePaperAirplane,
        _ => null
    };

    private static DoodadData FindMessage(int id, DoodadData[] messages) =>
        IsListedId(id) && messages != null && id < messages.Length && messages[id] is { } message
        && message.cosmicMsgProtoId == id && message.protoId > 0 ? message : null;

    internal static string FormatRemainingDistance(double distance, string lightYears, string au, string metres)
    {
        if (distance >= GalaxyData.LY) return string.Format(CultureInfo.InvariantCulture, lightYears, distance / GalaxyData.LY);
        if (distance >= GalaxyData.AU) return string.Format(CultureInfo.InvariantCulture, au, distance / GalaxyData.AU);
        return string.Format(CultureInfo.InvariantCulture, metres, distance);
    }

    internal static bool TryGetPosition(CosmicMessageProto proto, DoodadData[] messages, out VectorLF3 position, out VectorLF3 velocity)
    {
        position = default;
        velocity = default;
        if (proto == null || !IsListedId(proto.ID)) return false;

        // Use the live orbit position when available. Messages can orbit a nearby star in some seeds.
        var live = FindMessage(proto.ID, messages);
        if (live != null && IsValidPosition(live.uPosition))
        {
            position = live.uPosition;
            if (!TryGetOrbitVelocity(live, out velocity)) velocity = default;
            return true;
        }

        position = proto.Position;
        return IsValidPosition(position);
    }

    // DoodadLogic rotates its circular orbit by yaw (orbitPhase) after roll (orbitInclination).
    // Its position uses (cos, 0, sin), so the tangent is radial × pole, not pole × radial.
    internal static bool TryGetOrbitVelocity(DoodadData live, out VectorLF3 velocity)
    {
        velocity = default;
        if (!(live.orbitalPeriod > 0.0) || !(live.orbitRadius > 0.0)) return false;
        const double degreesToRadians = Math.PI / 180.0;
        double yaw = live.orbitPhase * degreesToRadians;
        double roll = live.orbitInclination * degreesToRadians;
        double sinRoll = Math.Sin(roll);
        var pole = new VectorLF3(-sinRoll * Math.Cos(yaw), Math.Cos(roll), sinRoll * Math.Sin(yaw));
        velocity = VectorLF3.Cross(live.uPosition - live.center, pole) * (2.0 * Math.PI / live.orbitalPeriod);
        if (!IsValidPosition(velocity)) velocity = default;
        return true;
    }

    internal static bool TryGetMoonBypassDirection(int id, DoodadData[] messages, VectorLF3 player, double arrivalRadius,
        out VectorLF3 direction)
    {
        direction = default;
        var live = FindMessage(id, messages);
        if (live?.protoId != LunarRoverProtoId || !IsValidPosition(live.uPosition)) return false;
        var playerOffset = Maths.QInvRotateLF(live.uRotation, player - live.uPosition);
        if (!TryGetMoonBypass(playerOffset, arrivalRadius, out var waypoint)) return false;
        direction = Maths.QRotateLF(live.uRotation, waypoint - playerOffset).normalized;
        return true;
    }

    internal static bool TryGetMoonBypass(VectorLF3 player, double arrivalRadius, out VectorLF3 waypoint)
    {
        waypoint = default;
        // The 29642 Moon prefab has a box at local (0, 86.8, 0) with half-extents (50, 10, 50).
        // Expand it by 6 m for the mecha's 1.4 m collision probe and the steering transition.
        const double halfWidth = 56.0;
        const double lowY = 70.8;
        const double highY = 102.8;
        const double clearSide = 68.0;
        const double sideWaypoint = 82.0;
        double distance = player.magnitude;
        if (distance > 400.0 || distance <= arrivalRadius || player.y < lowY) return false;

        // Intersect the radial segment only as far as the configured arrival shell.
        double enter = Math.Max(arrivalRadius / distance, lowY / player.y);
        double exit = Math.Min(Math.Min(1.0, highY / player.y),
            halfWidth / Math.Max(Math.Abs(player.x), Math.Abs(player.z)));
        if (enter > exit) return false;

        bool useX = Math.Abs(player.x) >= Math.Abs(player.z);
        double side = useX ? player.x : player.z;
        // First clear a lateral edge; then go around it without shortening the requested arrival distance.
        double y = Math.Abs(side) < clearSide ? Math.Max(player.y, highY + 16.0) : lowY - 16.0;
        double sideTarget = (side < 0.0 ? -1.0 : 1.0) * Math.Max(sideWaypoint, Math.Abs(side));
        waypoint = useX ? new VectorLF3(sideTarget, y, player.z) : new VectorLF3(player.x, y, sideTarget);
        return true;
    }

    internal static bool IsWithinArrivalRadius(VectorLF3 player, VectorLF3 target, double arrivalRadius) =>
        (player - target).sqrMagnitude <= arrivalRadius * arrivalRadius;

    internal static double GetApproachSpeedLimit(double maxRelativeSpeed, double distance, double arrivalRadius, double brakeSecondsPerSpeed) =>
        Math.Min(maxRelativeSpeed, FinalApproachSpeed + Math.Max(0.0, distance - arrivalRadius) / brakeSecondsPerSpeed);

    internal static VectorLF3 GetArrivalCorrection(VectorLF3 playerVelocity, VectorLF3 targetVelocity, double brakeRate)
    {
        var correction = targetVelocity - playerVelocity;
        // Finish a slow approach immediately. Do not zero a high approach velocity in one tick.
        return correction.sqrMagnitude <= MaxSettleSpeed * MaxSettleSpeed ? correction : correction * brakeRate;
    }

    internal static bool IsSettled(VectorLF3 playerVelocity, VectorLF3 targetVelocity) =>
        (playerVelocity - targetVelocity).sqrMagnitude <= SettledSpeed * SettledSpeed;

    private static bool IsValidPosition(VectorLF3 position) =>
        position.sqrMagnitude > 0 && !double.IsInfinity(position.sqrMagnitude);
}
