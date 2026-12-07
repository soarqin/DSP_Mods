using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using UnityEngine;

internal static class CosmicMessageCruiseTests
{
    private const BindingFlags Static = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

    internal static void Run(Assembly mod, string coordinatePath, Action<bool, string> check)
    {
        var coordinatesType = mod.GetType("UXAssist.Common.CosmicMessageCruise", true);
        var navigation = mod.GetType("UXAssist.Patches.PlayerPatch+AutoNavigation", true);
        var getCoordinates = coordinatesType.GetMethod("GetCoordinates", Static);
        var getPosition = coordinatesType.GetMethod("TryGetPosition", Static);
        var formatNumber = coordinatesType.GetMethod("FormatNumber", Static);
        var formatCoordinates = coordinatesType.GetMethod("FormatCoordinates", Static);
        var getBodyNameKey = coordinatesType.GetMethod("GetBodyNameKey", Static).CreateDelegate<Func<int, DoodadData[], string>>();
        var formatTarget = coordinatesType.GetMethod("FormatTarget", Static).CreateDelegate<Func<int, string, string>>();
        var formatDistance = coordinatesType.GetMethod("FormatRemainingDistance", Static)
            .CreateDelegate<Func<double, string, string, string, string>>();
        var isWithinArrivalRadius = coordinatesType.GetMethod("IsWithinArrivalRadius", Static).CreateDelegate<Func<VectorLF3, VectorLF3, double, bool>>();
        var minDistance = (int)coordinatesType.GetField("MinFollowDistance", Static).GetRawConstantValue();
        var defaultDistance = (int)coordinatesType.GetField("DefaultFollowDistance", Static).GetRawConstantValue();
        var maxDistance = (int)coordinatesType.GetField("MaxFollowDistance", Static).GetRawConstantValue();
        var approachSpeed = coordinatesType.GetMethod("GetApproachSpeedLimit", Static).CreateDelegate<Func<double, double, double, double, double>>();
        var correction = coordinatesType.GetMethod("GetArrivalCorrection", Static).CreateDelegate<Func<VectorLF3, VectorLF3, double, VectorLF3>>();
        var settled = coordinatesType.GetMethod("IsSettled", Static).CreateDelegate<Func<VectorLF3, VectorLF3, bool>>();

        var rows = ReadPositions(coordinatePath);
        var protos = rows.Select(row => new CosmicMessageProto
        {
            ID = row.Key,
            Position = new Vector3((float)row.Value[0], (float)row.Value[1], (float)row.Value[2])
        }).OrderByDescending(p => p.ID).Append(new CosmicMessageProto { ID = 20, Position = Vector3.one })
            .Append(new CosmicMessageProto { ID = 98, Position = Vector3.one }).Append(null).ToArray();
        var sorted = (CosmicMessageProto[])getCoordinates.Invoke(null, [protos]);
        check(rows.Count == 21 && sorted.Select(p => p.ID).SequenceEqual(Enumerable.Range(1, 19).Concat(new[] { 99, 100 })),
            "Coordinate rows are ordered by the original table IDs with no invented gap entries.");
        check(((CosmicMessageProto[])getCoordinates.Invoke(null, [null])).Length == 0, "Unloaded proto table must produce no choices.");
        foreach (var proto in sorted)
        {
            var values = rows[proto.ID];
            var pos = ReadTarget(proto, null, out var found);
            check(found && pos.x == values[0] && pos.y == values[1] && pos.z == values[2], $"#{proto.ID} uses the full original coordinate.");
            var expectedLabel = "#" + proto.ID.ToString(CultureInfo.InvariantCulture);
            check((string)formatNumber.Invoke(null, [proto.ID]) == expectedLabel, $"#{proto.ID} keeps its original table number.");
            string display = (string)formatCoordinates.Invoke(null, [proto, null]);
            string withBody = (string)formatCoordinates.Invoke(null, [proto, "彩虹猫"]);
            check(display.StartsWith(expectedLabel + "   X ", StringComparison.Ordinal) &&
                  values.Select(x => (x > 0 ? "+" : "") + x.ToString("0", CultureInfo.InvariantCulture))
                      .SequenceEqual(display.Split(' ', StringSplitOptions.RemoveEmptyEntries).Where((_, i) => i is 2 or 4 or 6)),
                $"#{proto.ID} displays the full signed X/Y/Z values from the table: {display}.");
            check(withBody == expectedLabel + " 彩虹猫" + display.Substring(expectedLabel.Length),
                $"#{proto.ID} puts the loaded body name after the ID without changing the coordinates.");
        }

        var bodyKeys = new[] { "Daedalus", "Lunar Rover", "Nyan Cat", "Paper Airplane" };
        var loaded = new DoodadData[101];
        for (int prototype = 1; prototype <= bodyKeys.Length; prototype++)
        {
            loaded[99] = new DoodadData { cosmicMsgProtoId = 99, protoId = prototype };
            check(getBodyNameKey(99, loaded) == "UXA cosmic message: " + bodyKeys[prototype - 1],
                $"The live prototype ID {prototype} resolves to {bodyKeys[prototype - 1]} even before orbital updates.");
        }
        var reloaded = new DoodadData[101];
        reloaded[99] = new DoodadData { cosmicMsgProtoId = 99, protoId = 2 };
        check(getBodyNameKey(99, loaded) != getBodyNameKey(99, reloaded) && getBodyNameKey(99, reloaded) == "UXA cosmic message: Lunar Rover",
            "The same table number uses the replacement save's prototype instead of the previous save's label.");
        reloaded[99].protoId = 3;
        check(getBodyNameKey(99, reloaded) == "UXA cosmic message: Nyan Cat",
            "A saved or replaced prototype is authoritative, even at the same table number and pool reference.");
        check(getBodyNameKey(99, null) == null && getBodyNameKey(100, new DoodadData[100]) == null,
            "An unavailable message pool or slot leaves the row unlabeled.");
        reloaded[99].protoId = 5;
        check(getBodyNameKey(99, reloaded) == null, "The Dark Fog communicator is not a cosmic-message body.");
        reloaded[99] = new DoodadData { cosmicMsgProtoId = 100, protoId = 1 };
        reloaded[20] = new DoodadData { cosmicMsgProtoId = 20, protoId = 1 };
        check(getBodyNameKey(99, reloaded) == null && getBodyNameKey(20, reloaded) == null,
            "A mismatched sparse-table entry or unlisted ID never receives a body name.");
        check(formatTarget(100, "月球车") == "#100 月球车" && formatTarget(100, null) == "#100",
            "The selected target caption retains the number with or without a body name.");

        var last = sorted[^1];
        var messages = new DoodadData[101];
        var live = new VectorLF3(81308424, 12765201, 75733501);
        messages[100] = new DoodadData { cosmicMsgProtoId = 100, protoId = 2, uPosition = live };
        check((ReadTarget(last, messages, out var hasLive) - live).sqrMagnitude == 0 && hasLive,
            "Selection uses the current matching message's orbital position.");
        messages[100].cosmicMsgProtoId = 99;
        check((ReadTarget(last, messages, out var hasFallback) - (VectorLF3)last.Position).sqrMagnitude == 0 && hasFallback,
            "Mismatched sparse-slot ID falls back to the game table, not another message.");
        messages[100].cosmicMsgProtoId = 100;
        messages[100].uPosition = default;
        check((ReadTarget(last, messages, out var hasDefaultFallback) - (VectorLF3)last.Position).sqrMagnitude == 0 && hasDefaultFallback,
            "A not-yet-ticked message falls back to its table coordinate.");
        ReadTarget(new CosmicMessageProto { ID = 99, Position = new Vector3(float.NaN, 1, 2) }, [], out var invalid);
        check(!invalid, "Invalid target coordinates are rejected.");
        ReadTarget(new CosmicMessageProto { ID = 20, Position = Vector3.one }, messages, out var unknown);
        check(!unknown, "IDs not listed in the original table are rejected.");
        check(minDistance == 50 && defaultDistance == 200 && maxDistance == 500,
            "The slider has the requested 50–500 m bounds and preserves the 200 m default.");
        foreach (double threshold in new[] { (double)minDistance, defaultDistance, maxDistance })
        {
            check(isWithinArrivalRadius(live + new VectorLF3(threshold - 0.1, 0, 0), live, threshold), $"Inside {threshold} m is eligible for arrival.");
            check(isWithinArrivalRadius(live + new VectorLF3(threshold, 0, 0), live, threshold), $"Arrival includes the {threshold} m boundary.");
            check(!isWithinArrivalRadius(live + new VectorLF3(threshold + 0.1, 0, 0), live, threshold), $"A point outside {threshold} m is not arrival.");
        }

        var moonBypass = coordinatesType.GetMethod("TryGetMoonBypass", Static).CreateDelegate<LocalMoonBypass>();
        check(moonBypass(new VectorLF3(0, 220, 0), 50.0, out var front) && front.x > 70 && front.y > 102.8,
            "A head-on Moon approach to 50 m first clears the front plate sideways.");
        check(moonBypass(new VectorLF3(0, 200, -69), 50.0, out var edge) && edge.z < -68 && edge.y < 70.8,
            "The Moon bypass descends on the chosen side when it has cleared the edge.");
        check(!moonBypass(new VectorLF3(0, -160, 0), 50.0, out _) && !moonBypass(new VectorLF3(100, 0, 0), 50.0, out _),
            "Clear back and side approaches to the Moon keep their direct path.");
        check(!moonBypass(new VectorLF3(0, 360, 0), defaultDistance, out _),
            "A 200 m arrival finishes before the front plate and needs no detour.");
        var moonDirection = coordinatesType.GetMethod("TryGetMoonBypassDirection", Static).CreateDelegate<WorldMoonBypass>();
        messages[100].uPosition = live;
        messages[100].uRotation = new Quaternion(0f, 0f, 0.70710677f, 0.70710677f);
        check(moonDirection(100, messages, live + new VectorLF3(-220, 0, 0), 50.0, out var heading) && Math.Abs(heading.y) > 0.98,
            "The Moon bypass follows the loaded body's rotation, not galaxy Y.");
        messages[100].protoId = 4;
        check(!moonDirection(100, messages, live + new VectorLF3(-220, 0, 0), 50.0, out _),
            "The Moon detour does not apply to smaller cosmic bodies.");
        messages[100].protoId = 2;

        // Measure motion from the live orbit, not the table coordinate or the model's physical radius.
        var message = messages[100];
        message.uPosition = live;
        message.orbitRadius = 1200.0;
        message.orbitalPeriod = 2.0 * Math.PI * message.orbitRadius / 24.0;
        message.center = live - new VectorLF3(message.orbitRadius, 0, 0);
        object[] orbitArgs = [last, messages, null, null];
        check((bool)getPosition.Invoke(null, orbitArgs) && ((VectorLF3)orbitArgs[3] - new VectorLF3(0, 0, 24)).magnitude < 1e-9,
            "Orbit velocity has the correct magnitude and tangent direction.");
        message.orbitInclination = message.orbitPhase = 90.0;
        message.center = live - new VectorLF3(0, message.orbitRadius, 0);
        check((bool)getPosition.Invoke(null, orbitArgs) && ((VectorLF3)orbitArgs[3] - new VectorLF3(24, 0, 0)).magnitude < 1e-9,
            "Inclination and phase rotate the tangent about the native orbit plane.");
        message.orbitalPeriod = 0;
        check((bool)getPosition.Invoke(null, orbitArgs) && ((VectorLF3)orbitArgs[3]).sqrMagnitude == 0,
            "An unavailable period keeps the live position but does not generate a spurious speed.");

        var navigationBrake = (double)navigation.GetField("SailBrakeRatePerTick", Static).GetRawConstantValue();
        var brakeSeconds = (double)navigation.GetField("SailBrakeSecondsPerSpeed", Static).GetRawConstantValue();
        check(approachSpeed(2000, 5000, 200, brakeSeconds) > approachSpeed(2000, 400, 200, brakeSeconds) &&
              approachSpeed(2000, 200, 200, brakeSeconds) <= 12.0 && approachSpeed(4, 200, 200, brakeSeconds) == 4.0 &&
              approachSpeed(2000, 500, 50, brakeSeconds) > approachSpeed(2000, 500, 500, brakeSeconds),
            "Cosmic approach braking uses the same selected distance as the terminal check.");
        var fast = new VectorLF3(800, 60, 0);
        var moving = new VectorLF3(24, 0, 0);
        check((correction(fast, moving, navigationBrake) - (moving - fast) * navigationBrake).magnitude < 1e-9,
            "An unexpectedly fast entry gets incremental native-rate braking, not an abrupt stop.");
        var slow = new VectorLF3(17, 3, 0);
        check(settled(slow + correction(slow, moving, navigationBrake), moving) && !settled(slow, moving),
            "A slow finish matches the moving message, instead of leaving closing velocity or stopping in the wrong frame.");
        foreach (double radius in new[] { (double)minDistance, defaultDistance, maxDistance })
        foreach (var (remaining, initialSpeed) in new[] { (50.0, 0.0), (1200.0, 420.0), (6000.0, 2000.0) })
        foreach (double orbitSpeed in new[] { -24.0, 0.0, 24.0, 100.0 })
        {
            double distance = radius + remaining;
            double gap = distance, relativeSpeed = initialSpeed;
            bool reached = false;
            var drift = new VectorLF3(orbitSpeed, 0, 0);
            for (int tick = 0; tick < 60 * 120; tick++)
            {
                gap -= relativeSpeed / 60.0;
                if (gap <= radius)
                {
                    var speed = new VectorLF3(orbitSpeed + relativeSpeed, 0, 0);
                    speed += correction(speed, drift, navigationBrake);
                    if (settled(speed, drift)) { reached = true; break; }
                    relativeSpeed = speed.x - orbitSpeed;
                    continue;
                }
                double desired = approachSpeed(2000 - Math.Abs(orbitSpeed), gap, radius, brakeSeconds);
                relativeSpeed = desired < relativeSpeed
                    ? Math.Max(desired, relativeSpeed * (1.0 - navigationBrake))
                    : relativeSpeed + 0.16 * Math.Min(desired - relativeSpeed, Math.Clamp(relativeSpeed * 0.02, 7.0, 30.0));
            }
            check(reached && gap >= radius - 1.0 && gap <= radius,
                $"Straight approach from {distance:0} m, closing {initialSpeed:0} m/s and orbit {orbitSpeed:0} m/s, converges at {radius:0} m (settled: {reached}, {gap:F2} m).");
        }

        check(formatDistance(GalaxyData.LY * 12.5, "{0:0.00} ly", "{0:0.00} AU", "{0:0} m") == "12.50 ly", "Interstellar remaining distance uses light-years.");
        check(formatDistance(GalaxyData.AU * 1.5, "{0:0.00} ly", "{0:0.00} AU", "{0:0} m") == "1.50 AU", "Local remaining distance uses AU.");
        check(formatDistance(199.88, "{0:0.00} ly", "{0:0.00} AU", "{0:0} m") == "200 m", "Near remaining distance uses metres.");

        var layout = mod.GetType("UXAssist.Functions.UI.CosmicMessageHudLayout", true);
        var findSlot = layout.GetMethod("GetSlot", Static).CreateDelegate<Func<Rect, Rect, Rect, Rect, int, int, Rect>>();
        var placeButton = layout.GetMethod("PlaceButton", Static).CreateDelegate<Func<Rect, Rect, float, Rect>>();
        var viewport = new Rect(-830f, -550f, 1660f, 1100f);
        var buildHud = new Rect(-390f, -550f, 780f, 168f);
        var sailHud = new Rect(-380f, -550f, 760f, 200f);
        var gameMenu = new Rect(602f, -578f, 256f, 256f);
        var slot = findSlot(viewport, buildHud, default, gameMenu, 0, 1);
        var placed = placeButton(viewport, slot, 156f);
        check(placed.yMin == -544f && placed.xMin == buildHud.xMax + 8f && placed.xMax <= gameMenu.xMin - 8f && placed.height == 30f,
            "The captured HUD layout puts the trigger at the bottom immediately to the right of the build panel.");
        slot = findSlot(viewport, default, sailHud, gameMenu, 0, 1);
        check(slot.yMin == -544f && slot.xMin >= sailHud.xMax + 8f && slot.xMax <= gameMenu.xMin - 8f,
            "The same slot avoids the centered sail HUD.");
        var narrowViewport = new Rect(-640f, -360f, 1280f, 720f);
        var narrow = findSlot(narrowViewport, new Rect(-390f, -360f, 780f, 168f), default,
            new Rect(412f, -388f, 256f, 256f), 0, 1);
        var above = placeButton(narrowViewport, narrow, 220f);
        check(above.yMin >= -192f + 8f && above.xMax == 404f && above.width == 220f,
            "With no bottom gap the selector stays on the right above the centered HUD.");
        var combine = layout.GetMethod("CombinedBounds", Static).CreateDelegate<Func<Rect, Rect, Rect>>();
        var collapsedBuild = combine(new Rect(-390f, -495f, 780f, 168f), new Rect(-386f, -330f, 772f, 50f));
        check(findSlot(narrowViewport, collapsedBuild, default, new Rect(412f, -388f, 256f, 256f), 0, 1).yMin >= -280f + 8f,
            "The narrow fallback clears the build toolbar even when its background retracts below the clickable buttons.");

        var pairMenu = new Rect(412f, -388f, 256f, 256f);
        var pairBuild = new Rect(-390f, -360f, 780f, 168f);
        var narrowCosmic = placeButton(narrowViewport, findSlot(narrowViewport, pairBuild, default, pairMenu, 0, 2), 156f);
        var narrowDoodad = placeButton(narrowViewport, findSlot(narrowViewport, pairBuild, default, pairMenu, 1, 2), 156f);
        check(narrowCosmic.xMax <= narrowDoodad.xMin && narrowDoodad.xMax <= pairMenu.xMin - 8f &&
              narrowCosmic.yMin == narrowDoodad.yMin && narrowCosmic.yMin >= -192f + 8f,
            "With both selectors enabled they take separate columns above the centered HUD instead of covering each other.");
        var wideViewport = new Rect(-960f, -540f, 1920f, 1080f);
        var wideCosmic = placeButton(wideViewport, findSlot(wideViewport, default, default, default, 0, 2), 156f);
        var wideDoodad = placeButton(wideViewport, findSlot(wideViewport, default, default, default, 1, 2), 156f);
        check(wideCosmic.yMin == -534f && wideDoodad.yMin == wideCosmic.yMin && wideCosmic.xMax <= wideDoodad.xMin &&
              wideDoodad.xMax <= wideViewport.xMax - 228f - 8f,
            "At 16:9 the two selectors sit side by side on the resting bottom band without overlapping.");
        check(findSlot(wideViewport, default, default, default, 0, 1).width > findSlot(wideViewport, default, default, default, 0, 2).width,
            "A single selector keeps the whole resting band while two selectors split it.");

        // Run target resolution and reset in the production assembly using the original game types.
        messages[100].uPosition = live;
        GameMain.gameScenario = new GameScenarioLogic(null) { doodadManager = new DoodadManager { messages = messages } };
        var selected = navigation.GetField("_cosmicMessageTarget", Static);
        var guide = navigation.GetField("_cosmicMessageGuideTarget", Static);
        var reset = navigation.GetMethod("ResetTargetState", Static);
        try
        {
            selected.SetValue(null, last);
            guide.SetValue(null, last);
            object[] input = [null, null];  // The cosmic route resolves before reading any native indicator.
            check((bool)navigation.GetMethod("TryResolveNavigationTarget", Static).Invoke(null, input), "A cosmic route needs no native star or planet indicator.");
            var target = input[1];
            var targetType = target.GetType();
            check((int)targetType.GetProperty("Id").GetValue(target) == -100 &&
                  (ESpaceGuideType)targetType.GetProperty("Type").GetValue(target) == ESpaceGuideType.CosmicMessage &&
                  (double)targetType.GetProperty("ArrivalRadius").GetValue(target) == 200.0 &&
                  ((VectorLF3)targetType.GetProperty("Position").GetValue(target) - live).sqrMagnitude == 0,
                "Message #100 has a distinct route identity from the birth star and uses its live position and 200 m threshold.");
            reset.Invoke(null, [true]);
            check(selected.GetValue(null) == null && ReferenceEquals(guide.GetValue(null), last),
                "Manual movement releases flight control but retains the cosmetic guide.");
        }
        finally
        {
            reset.Invoke(null, [false]);
            GameMain.gameScenario = null;
        }
        check(selected.GetValue(null) == null && guide.GetValue(null) == null, "The shared stop/reset path clears flight and guide state.");

        var gameTick = typeof(PlayerController).GetMethod("GameTick", [typeof(long)]);
        var earlyTick = typeof(BuildModel).GetMethod("EarlyGameTickIgnoreActive", Type.EmptyTypes);
        var needle = new byte[] { 0x6f }.Concat(BitConverter.GetBytes(earlyTick.MetadataToken)).ToArray();
        check(gameTick.GetMethodBody().GetILAsByteArray().AsSpan().IndexOf(needle) >= 0 &&
              typeof(PlayerMove_Sail).GetMethod("GameTick", [typeof(long)]) != null &&
              typeof(GameCamera).GetMethod("FrameLogic", Type.EmptyTypes) != null &&
              typeof(LineGizmo).GetMethod("Create", [typeof(int), typeof(Vector3), typeof(Vector3)]) != null &&
              typeof(PlayerController).GetMethod("UpdateRotation", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public) != null,
            "The original game assembly still has the upstream cruise patch targets and the takeoff insertion point.");

        VectorLF3 ReadTarget(CosmicMessageProto proto, DoodadData[] pool, out bool found)
        {
            object[] input = [proto, pool, null, null];
            found = (bool)getPosition.Invoke(null, input);
            return (VectorLF3)input[2];
        }
    }

    private delegate bool LocalMoonBypass(VectorLF3 player, double distance, out VectorLF3 waypoint);
    private delegate bool WorldMoonBypass(int id, DoodadData[] messages, VectorLF3 player, double distance, out VectorLF3 direction);

    private static System.Collections.Generic.Dictionary<int, double[]> ReadPositions(string path)
    {
        // Synthetic fixtures are sufficient to exercise the sparse IDs, float coordinates and formatting.
        if (path == "-")
            return Enumerable.Range(1, 19).Concat(new[] { 99, 100 }).ToDictionary(id => id,
                id => new[] { -1048576.0 * id, id % 3 == 0 ? 0.0 : 16384.0 * id, 524288.0 * id });

        using var document = JsonDocument.Parse(File.ReadAllText(path));
        return document.RootElement.GetProperty("messages").EnumerateArray().ToDictionary(
            row => row.GetProperty("id").GetInt32(),
            row => row.GetProperty("uPosition").EnumerateArray().Select(v => v.GetDouble()).ToArray());
    }
}
