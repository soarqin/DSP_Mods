using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.Loader;

// Checks the auto-cruise obstacle avoidance of a built UXAssist.dll without Unity. The avoidance math and
// its inputs are private to PlayerPatch.AutoNavigation, so they are reached through reflection.
internal static class AutoCruiseAvoidanceTests
{
    private const BindingFlags Members =
        BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    private const double PlanetRadius = 200.0;
    private const double GasGiantRadius = 800.0;
    private const double TakeoffAltitude = 49.0;

    private static readonly VectorLF3 Up = new(0.0, 1.0, 0.0);
    private static readonly VectorLF3 East = new(1.0, 0.0, 0.0);
    private static readonly VectorLF3 North = new(0.0, 0.0, 1.0);

    // A mecha that has just left a planet centred on the origin, still moving along the ground, with a
    // destination far away in a direction that no obstacle of these checks blocks.
    private static readonly VectorLF3 Mecha = Up * (PlanetRadius + TakeoffAltitude);
    private static readonly VectorLF3 Target = North * (100.0 * GalaxyData.AU);

    private static Type _navigation;
    private static Type _obstacle;
    private static int _checks;
    private static int _failures;

    private static void Check(bool condition, string message)
    {
        _checks++;
        if (condition) return;
        _failures++;
        Console.WriteLine("FAIL  " + message);
    }

    private static MemberInfo Member(string name)
    {
        MemberInfo[] members = _navigation.GetMember(name, Members);
        if (members.Length != 1)
            throw new MissingMemberException($"PlayerPatch.AutoNavigation.{name} was not found; update this check to match the renamed member.");
        return members[0];
    }

    private static double Constant(string name) => (double)((FieldInfo)Member(name)).GetRawConstantValue();

    private static object Obstacle(VectorLF3 position, double radius, double safetyMargin) =>
        Activator.CreateInstance(_obstacle, Members, null, [position, radius, safetyMargin], null);

    private static VectorLF3 Direction(VectorLF3 heading, params object[] obstacles)
    {
        ((FieldInfo)Member("_targetUniversePosition")).SetValue(null, Target);
        ((FieldInfo)Member("_targetUniverseVelocity")).SetValue(null, default(VectorLF3));
        ((FieldInfo)Member("_targetArriveThresholdRadius")).SetValue(null, 4000.0);
        var list = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(_obstacle));
        foreach (object obstacle in obstacles) list.Add(obstacle);
        return (VectorLF3)((MethodInfo)Member("ComputeDirection")).Invoke(null, [Mecha, heading, list]);
    }

    private static double Call(string name, params object[] arguments) =>
        (double)((MethodInfo)Member(name)).Invoke(null, arguments);

    // Flies a straight warp at a fixed target with the tick order of the game: PlayerController.UpdateEnvironment
    // moves warpState, PlayerMove_Sail.GameTick moves the mecha at the warp speed, and the auto-cruise postfix
    // then decides on the warp exit and the warp speed control. Returns the distance left when the warp ends.
    private static double SimulateWarpArrival(double startDistance, double maxWarpSpeed, double targetAtten, double stopDistance,
        double? starOffsetAU = null)
    {
        double distance = startDistance;
        float warpState = 0f;
        double control = 1.0;
        bool warpCommand = true;
        for (int tick = 0; tick < 60 * 3600; tick++)
        {
            warpState = warpCommand ? Math.Min(1f, warpState + 0.0055655558f) : warpState - 0.06667667f;
            if (warpState <= 0.0)
                return distance;
            // Native movement includes ordinary sail velocity as well as warp velocity. Re-evaluate
            // attenuation after moving, just as the postfix's getter does.
            double attenuation = Attenuation(distance);
            double warpSpeed = maxWarpSpeed * (Math.Pow(1001.0, warpState * attenuation * control) - 1.0) / 1000.0;
            distance -= (warpSpeed + (starOffsetAU.HasValue ? 2000.0 : 0.0)) / 60.0;
            attenuation = Attenuation(distance);
            if (warpCommand && distance <= Call("GetWarpExitDistance", maxWarpSpeed, (double)warpState, attenuation * control, stopDistance))
                warpCommand = false;
            double limit = warpCommand
                ? Call("GetApproachWarpSpeedControl", maxWarpSpeed, (double)warpState, attenuation, distance - stopDistance)
                : control;
            control = Call("StepWarpSpeedControl", control, Math.Min(1.0, limit));
        }
        return double.NaN;

        double Attenuation(double remaining)
        {
            if (!starOffsetAU.HasValue)
                return targetAtten;
            // Native targetAtten for a planet at the origin and a star five AU off the flight path.
            double starAlongPath = remaining + starOffsetAU.Value * GalaxyData.AU;
            double starDistance = Math.Sqrt(starAlongPath * starAlongPath + Math.Pow(5.0 * GalaxyData.AU, 2.0));
            double stellar = Math.Pow(Math.Clamp(1.0 - (starDistance - 80000.0) / 2400000.0, 0.0, 1.0), 2.0)
                             * 0.36 * Math.Clamp(starAlongPath / starDistance + 0.7, 0.0, 1.0);
            double planetary = Math.Pow(Math.Clamp(1.0 - (remaining - PlanetRadius - 3000.0) / 160000.0, 0.0, 1.0), 2.5) * 0.68;
            return 1.0 - Math.Max(stellar, planetary);
        }
    }

    private static int Main(string[] args)
    {
        try { return Run(args); }
        catch (Exception e)
        {
            Console.Error.WriteLine(e);
            return 1;
        }
    }

    private static int Run(string[] args)
    {
        if (args.Length is not (1 or 4))
            throw new ArgumentException("Usage: AutoCruiseAvoidanceTests <UXAssist.dll> [coordinates.json game-managed BepInEx.dll]");
        if (args.Length == 4)
            AssemblyLoadContext.Default.Resolving += (context, name) =>
            {
                var path = name.Name == "BepInEx" ? args[3] : Path.Combine(args[2], name.Name + ".dll");
                return File.Exists(path) ? context.LoadFromAssemblyPath(path) : null;
            };
        Assembly mod = Assembly.LoadFrom(args[0]);
        _navigation = mod.GetType("UXAssist.Patches.PlayerPatch+AutoNavigation", true);
        _obstacle = mod.GetType("UXAssist.Patches.PlayerPatch+Obstacle", true);
        double planetMargin = Constant("PlanetSafeRadius");
        double hiveMargin = Constant("HiveSafeRadius");

        object planet = Obstacle(default, PlanetRadius, planetMargin);

        Check(VectorLF3.Dot(Direction(East), North) > 0.999,
            "With nothing in the way the mecha must head straight for the target.");

        VectorLF3 takeoff = Direction(East, planet);
        Check(VectorLF3.Dot(takeoff, Up) > 0.85,
            $"Taking off from a planet must climb away from it (heading vs. local up {VectorLF3.Dot(takeoff, Up):0.000}).");

        // A hive's range is wide enough to cover a planet next to its orbit. Here the hive is straight
        // overhead, so "away from the hive" points into the ground.
        object hive = Obstacle(Mecha + Up * 8000.0, 0.0, hiveMargin);
        VectorLF3 underHive = Direction(East, planet, hive);
        Check((underHive - takeoff).magnitude < 1e-9,
            $"A hive range that overlaps the planet must not change the take-off heading (heading vs. local up {VectorLF3.Dot(underHive, Up):0.000}).");

        // A moon close to its gas giant: on the ground of the moon's giant-facing side the mecha is inside
        // the giant's range too, and "away from the giant" points into the ground. The giant is listed
        // first, as the planets are in orbit order.
        VectorLF3 toGiant = (Up * 0.5 + East * Math.Sqrt(0.75)) * 2520.0;
        object giant = Obstacle(Mecha + toGiant, GasGiantRadius, planetMargin);
        foreach (VectorLF3 heading in new[] { East, -East, North })
        {
            VectorLF3 fromMoon = Direction(heading, giant, planet);
            Check(VectorLF3.Dot(fromMoon, Up) > 0.75,
                $"Taking off from a moon inside its gas giant's range must climb away from the moon (heading vs. local up {VectorLF3.Dot(fromMoon, Up):0.000}).");
        }

        // Away from any surface a hive is still left behind.
        object nearbyHive = Obstacle(Mecha + East * 8000.0, 0.0, hiveMargin);
        VectorLF3 fromHive = Direction(North, nearbyHive);
        Check(VectorLF3.Dot(fromHive, -East) > 0.85,
            $"Inside a hive's range alone the mecha must fly away from the hive (heading vs. away {VectorLF3.Dot(fromHive, -East):0.000}).");

        // A warp toward a fixed target must end between the sail-brake point and the default 2 AU warp
        // distance, or auto-cruise stops short and spends another warper on a second warp.
        const double planetArrival = 6000.0 + 100.0;
        const double maxSailSpeed = 2000.0;
        double stopDistance = planetArrival + maxSailSpeed * Constant("SailBrakeSecondsPerSpeed");
        foreach (double maxWarpSpeed in new[] { 240000.0, 1000000.0, 3960000.0, 24000000.0 })
        foreach (double targetAtten in new[] { 1.0, 0.64 })
        foreach (double startAU in new[] { 2.5, 10.0, 80.0, 600.0 })
        {
            double stop = SimulateWarpArrival(startAU * GalaxyData.AU, maxWarpSpeed, targetAtten, stopDistance);
            Check(stop >= stopDistance && stop < stopDistance + 0.5 * GalaxyData.AU,
                $"A warp from {startAU} AU at {maxWarpSpeed / 2400000.0:0.###} ly/s (attenuation {targetAtten}) must end just outside the sail-brake point ({(stop - stopDistance) / GalaxyData.AU:0.###} AU past it).");
        }

        // Passing a star removes its attenuation before arrival. At high drive-engine levels the
        // approach control must start slowing early enough to avoid another warp after wind-down.
        const double arrivalRadius = PlanetRadius + 100.0;
        double planetStopDistance = arrivalRadius + maxSailSpeed * Constant("SailBrakeSecondsPerSpeed");
        foreach (double maxWarpSpeed in new[] { 3960000.0, 12000000.0, 24000000.0 })
        foreach (double starOffsetAU in new[] { -60.0, -40.0, -20.0, 20.0 })
        foreach (double startAU in new[] { 10.0, 80.0, 600.0 })
        {
            double stop = SimulateWarpArrival(startAU * GalaxyData.AU, maxWarpSpeed, 1.0, planetStopDistance, starOffsetAU);
            Check(stop > arrivalRadius && stop < 2.0 * GalaxyData.AU,
                $"A warp from {startAU} AU at {maxWarpSpeed / 2400000.0:0.###} ly/s past a star at {starOffsetAU} AU must end outside the planet and inside the default warp restart distance ({stop / GalaxyData.AU:0.###} AU remaining).");
        }

        // While auto-cruise runs, the target planet is moved to the front of the planet loading queues, keeping the
        // order of the others. The patched coroutine and the queues must exist in the original game assembly.
        var planets = new PlanetData[4];
        for (int i = 0; i < planets.Length; i++)
            planets[i] = (PlanetData)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(PlanetData));
        var queue = new Queue<PlanetData>(planets);
        ((MethodInfo)Member("MoveToFront")).Invoke(null, [queue, planets[2]]);
        PlanetData[] order = queue.ToArray();
        Check(order.Length == 4 && order[0] == planets[2] && order[1] == planets[0] && order[2] == planets[1] && order[3] == planets[3],
            "The auto-cruise target planet must move to the front of the loading queue, the others keeping their order.");
        var unrelated = (PlanetData)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(PlanetData));
        ((MethodInfo)Member("MoveToFront")).Invoke(null, [queue, unrelated]);
        Check(queue.Count == 4 && queue.Peek() == planets[2],
            "A planet that is not queued must leave the loading queue unchanged.");
        const BindingFlags gameStatics = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        MethodInfo coroutine = typeof(PlanetModelingManager).GetMethod("ModelingPlanetCoroutine", gameStatics, null, Type.EmptyTypes, null);
        Check(coroutine != null && coroutine.ReturnType == typeof(void),
            "PlanetModelingManager.ModelingPlanetCoroutine() must exist in the game assembly.");
        foreach (string field in new[] { "currentModelingPlanet", "modPlanetReqList", "genPlanetReqList" })
        {
            FieldInfo info = typeof(PlanetModelingManager).GetField(field, gameStatics);
            Check(info != null && (info.FieldType == typeof(PlanetData) || info.FieldType == typeof(Queue<PlanetData>)),
                $"PlanetModelingManager.{field} must exist in the game assembly.");
        }

        if (args.Length == 4) CosmicMessageCruiseTests.Run(mod, args[1], Check);

        Console.WriteLine(_failures == 0
            ? $"Auto-cruise avoidance checks passed ({_checks} checks)."
            : $"Auto-cruise avoidance checks: {_failures} of {_checks} failed.");
        return _failures == 0 ? 0 : 1;
    }
}
