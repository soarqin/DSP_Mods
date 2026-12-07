using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using BepInEx.Configuration;
using CommonAPI.Systems;
using HarmonyLib;
using UnityEngine;
using UXAssist.Common;
using UXAssist.Common.Patching;

namespace UXAssist.Patches;

public class PlayerPatch : PatchImpl<PlayerPatch>
{
    public static ConfigEntry<bool> EnhancedMechaForgeCountControlEnabled;
    public static ConfigEntry<bool> HideTipsForSandsChangesEnabled;
    public static ConfigEntry<bool> ShortcutKeysForStarsNameEnabled;
    private static PressKeyBind _showAllStarsNameKey;
    private static PressKeyBind _toggleAllStarsNameKey;
    private static PressKeyBind _autoDriveKey;

    public static ConfigEntry<bool>   AutoCruiseEnabled         { get; set; } = null!;
    public static ConfigEntry<bool>   StopOnArrivalAndInput     { get; set; } = null!;
    public static ConfigEntry<bool>   UseWarper                 { get; set; } = null!;
    public static ConfigEntry<double> UseWarperMinimalEnergy    { get; set; } = null!;
    public static ConfigEntry<double> UseWarperDistance         { get; set; } = null!;
    public static ConfigEntry<bool>   UseSpeedUp                { get; set; } = null!;
    public static ConfigEntry<double> UseSpeedUpMinimalEnergy   { get; set; } = null!;
    public static ConfigEntry<double> DFHiveFollowDistance      { get; set; } = null!;
    public static ConfigEntry<double> DFCarrierFollowDistance   { get; set; } = null!;
    internal static ConfigEntry<bool> ShowCosmicMessagePicker { get; private set; } = null!;
    internal static ConfigEntry<bool> ShowDoodadPicker { get; private set; } = null!;
    internal static ConfigEntry<int> CosmicMessageFollowDistance { get; private set; } = null!;

    public static void Init()
    {
        _showAllStarsNameKey = KeyBindings.RegisterKeyBinding(new BuiltinKey
        {
            key = new CombineKey(0, CombineKey.ALT_COMB, ECombineKeyAction.OnceClick, false),
            conflictGroup = KeyBindConflict.UI | KeyBindConflict.KEYBOARD_KEYBIND,
            name = "ShowAllStarsName",
            canOverride = true
        }
        );
        _toggleAllStarsNameKey = KeyBindings.RegisterKeyBinding(new BuiltinKey
        {
            key = new CombineKey((int)KeyCode.Tab, 0, ECombineKeyAction.OnceClick, false),
            conflictGroup = KeyBindConflict.UI | KeyBindConflict.KEYBOARD_KEYBIND,
            name = "ToggleAllStarsName",
            canOverride = true
        }
        );
        _autoDriveKey = KeyBindings.RegisterKeyBinding(new BuiltinKey
        {
            key = new CombineKey((int)KeyCode.K, 0, ECombineKeyAction.OnceClick, true),
            conflictGroup = KeyBindConflict.MOVEMENT | KeyBindConflict.FLYING | KeyBindConflict.SAILING | KeyBindConflict.BUILD_MODE_1 | KeyBindConflict.KEYBOARD_KEYBIND,
            name = "ToggleAutoCruise",
            canOverride = true
        });
        EnhancedMechaForgeCountControlEnabled.SettingChanged += (_, _) => EnhancedMechaForgeCountControl.Enable(EnhancedMechaForgeCountControlEnabled.Value);
        HideTipsForSandsChangesEnabled.SettingChanged += (_, _) => HideTipsForSandsChanges.Enable(HideTipsForSandsChangesEnabled.Value);
        ShortcutKeysForStarsNameEnabled.SettingChanged += (_, _) => ShortcutKeysForStarsName.Enable(ShortcutKeysForStarsNameEnabled.Value);
        AutoNavigation.Init();
    }

    public static void Start()
    {
        EnhancedMechaForgeCountControl.Enable(EnhancedMechaForgeCountControlEnabled.Value);
        HideTipsForSandsChanges.Enable(HideTipsForSandsChangesEnabled.Value);
        ShortcutKeysForStarsName.Enable(ShortcutKeysForStarsNameEnabled.Value);
        AutoNavigation.Enable(AutoCruiseEnabled.Value);
        Enable(true);
    }

    public static void OnInputUpdate()
    {
        ShortcutKeysForStarsName.OnInputUpdate();
        if (_autoDriveKey.keyValue)
            AutoNavigation.Toggle();
    }

    public static void Uninit()
    {
        Enable(false);
        EnhancedMechaForgeCountControl.Enable(false);
        HideTipsForSandsChanges.Enable(false);
        ShortcutKeysForStarsName.Enable(false);
        AutoNavigation.Enable(false);
    }
    // Harmony transpiler: UIStarmapStar__OnLateUpdate_Transpiler
    // Target: UIStarmapStar._OnLateUpdate
    // Fallback: None — patch will fail loudly if the target method body changes.
    [HarmonyTranspiler]
    [HarmonyPatch(typeof(UIStarmapStar), nameof(UIStarmapStar._OnLateUpdate))]
    private static IEnumerable<CodeInstruction> UIStarmapStar__OnLateUpdate_Transpiler(IEnumerable<CodeInstruction> instructions, ILGenerator generator)
    {
        var matcher = new CodeMatcher(instructions, generator);
        Label? jumpPos = null;
        matcher.MatchForward(false,
            new CodeMatch(OpCodes.Stfld, AccessTools.Field(typeof(UIStarmapStar), nameof(UIStarmapStar.projectedCoord))),
            new CodeMatch(OpCodes.Ldarg_0)
        ).Advance(2).MatchForward(false,
            new CodeMatch(ci => ci.IsStloc()),
            new CodeMatch(ci => ci.IsLdloc()),
            new CodeMatch(ci => ci.Branches(out jumpPos))
        ).Advance(3);
        var labels = matcher.Labels;
        matcher.Labels = [];
        matcher.CreateLabel(out var jumpPos2);
        matcher.InsertAndAdvance(
            new CodeInstruction(OpCodes.Ldsfld, AccessTools.Field(typeof(ShortcutKeysForStarsName), nameof(ShortcutKeysForStarsName.ShowAllStarsNameStatus))).WithLabels(labels),
            new CodeInstruction(OpCodes.Ldc_I4_1),
            new CodeInstruction(OpCodes.Ceq),
            new CodeInstruction(OpCodes.Brtrue, jumpPos.Value),
            new CodeInstruction(OpCodes.Ldsfld, AccessTools.Field(typeof(PlayerPatch.ShortcutKeysForStarsName), nameof(ShortcutKeysForStarsName.ForceShowAllStarsName))),
            new CodeInstruction(OpCodes.Brtrue, jumpPos.Value),
            new CodeInstruction(OpCodes.Ldsfld, AccessTools.Field(typeof(Functions.UI.StarmapFilterUI), nameof(Functions.UI.StarmapFilterUI.ShowStarName))),
            new CodeInstruction(OpCodes.Ldarg_0),
            new CodeInstruction(OpCodes.Ldfld, AccessTools.Field(typeof(UIStarmapStar), nameof(UIStarmapStar.star))),
            new CodeInstruction(OpCodes.Ldfld, AccessTools.Field(typeof(StarData), nameof(StarData.index))),
            new CodeInstruction(OpCodes.Ldelem_I1),
            new CodeInstruction(OpCodes.Brtrue, jumpPos.Value),
            new CodeInstruction(OpCodes.Ldsfld, AccessTools.Field(typeof(ShortcutKeysForStarsName), nameof(ShortcutKeysForStarsName.ShowAllStarsNameStatus))),
            new CodeInstruction(OpCodes.Ldc_I4_2),
            new CodeInstruction(OpCodes.Ceq),
            new CodeInstruction(OpCodes.Brfalse, jumpPos2),
            new CodeInstruction(OpCodes.Ldc_I4_0),
            new CodeInstruction(OpCodes.Stloc_1),
            new CodeInstruction(OpCodes.Br, jumpPos.Value)
        );
        return matcher.InstructionEnumeration();
    }


    private class EnhancedMechaForgeCountControl : PatchImpl<EnhancedMechaForgeCountControl>
    {
        // Harmony transpiler: UIReplicatorWindow_OnOkButtonClick_Transpiler
        // Target: UIReplicatorWindow.OnOkButtonClick
        // Fallback: None — patch will fail loudly if the target method body changes.
        [HarmonyTranspiler]
        [HarmonyPatch(typeof(UIReplicatorWindow), nameof(UIReplicatorWindow.OnOkButtonClick))]
        private static IEnumerable<CodeInstruction> UIReplicatorWindow_OnOkButtonClick_Transpiler(IEnumerable<CodeInstruction> instructions, ILGenerator generator)
        {
            var matcher = new CodeMatcher(instructions, generator);
            matcher.MatchForward(false,
                new CodeMatch(ci => ci.opcode == OpCodes.Ldc_I4_S && ci.OperandIs(10))
            );
            matcher.Repeat(m => m.SetAndAdvance(OpCodes.Ldc_I4, 1000));
            return matcher.InstructionEnumeration();
        }
        [HarmonyPrefix]
        [HarmonyPatch(typeof(UIReplicatorWindow), nameof(UIReplicatorWindow.OnPlusButtonClick))]
        [HarmonyPatch(typeof(UIReplicatorWindow), nameof(UIReplicatorWindow.OnMinusButtonClick))]
        private static bool UIReplicatorWindow_ChangeMultiplier_Prefix(UIReplicatorWindow __instance, RecipeProto ___selectedRecipe, MethodBase __originalMethod)
        {
            var recipe = ___selectedRecipe;
            if (recipe == null) return false;
            var multiplier = __instance.multipliers.TryGetValue(recipe.ID, out var current) ? current : 1;
            var step = VFInput.control ? 10 : VFInput.shift ? 100 : VFInput.alt ? 1000 : 1;
            var direction = __originalMethod.Name == nameof(UIReplicatorWindow.OnPlusButtonClick) ? 1 : -1;
            __instance.multipliers[recipe.ID] = Math.Max(1, Math.Min(1000, multiplier + direction * step));
            return false;
        }
    }

    private class HideTipsForSandsChanges : PatchImpl<HideTipsForSandsChanges>
    {
        [HarmonyPrefix]
        [HarmonyPatch(typeof(UIGame), nameof(UIGame.OnSandCountChanged))]
        private static bool UIGame_OnSandCountChanged_Prefix()
        {
            return false;
        }
    }

    public class ShortcutKeysForStarsName : PatchImpl<ShortcutKeysForStarsName>
    {
        public static int ShowAllStarsNameStatus;
        public static bool ForceShowAllStarsName;
        public static bool ForceShowAllStarsNameExternal;

        public static void ToggleAllStarsName()
        {
            ShowAllStarsNameStatus = (ShowAllStarsNameStatus + 1) % 3;
        }

        public static void OnInputUpdate()
        {
            if (!UIRoot.instance.uiGame.starmap.active) return;
            var enabled = ShortcutKeysForStarsNameEnabled.Value;
            if (!enabled)
            {
                ForceShowAllStarsName = ForceShowAllStarsNameExternal;
                return;
            }
            if (_toggleAllStarsNameKey.keyValue)
            {
                ToggleAllStarsName();
            }
            ForceShowAllStarsName = ForceShowAllStarsNameExternal || _showAllStarsNameKey.IsKeyPressing();
        }

        [HarmonyPrefix]
        [HarmonyPatch(typeof(UIStarmap), nameof(UIStarmap._OnOpen))]
        private static void UIStarmap__OnOpen_Prefix()
        {
            ShowAllStarsNameStatus = 0;
        }
    }


    #region Auto-cruise navigation

    public class AutoNavigation : PatchImpl<AutoNavigation>
    {
        private const double Epsilon                     = 1e-12;
        private const int    DarkFogAstroIdStart         = 1000000;
        private const int    StarArriveThresholdRadius   = 4000;
        private const int    PlanetArriveThresholdRadius = 100;
        private const double StarSafeRadius              = 2000;
        private const double PlanetSafeRadius            = 2000;
        private const double HiveSafeRadius              = GalaxyData.AU * 0.5;
        private const double FollowModeUseWarpDistance       = GalaxyData.AU * 1.5;
        private const double ResidualCompensationMaxDistance = GalaxyData.AU * 0.5;
        private const double ResidualCompensationSpeedRatio  = 0.5;
        private const double ResidualCompensationMinSpeed    = 100;
        private const float  WarpTurnDegreesPerTick          = 1.6f;

        // Warp wind-down, mirroring PlayerController.UpdateEnvironment and PlayerMove_Sail.GameTick: once
        // warpCommand is cleared, every tick first lowers warpState by this step and then still moves the
        // mecha at the warp speed of the lowered state, so leaving full warp covers several AU.
        private const double TickSeconds                 = 1.0 / 60.0;
        private const double WarpStateFallPerTick        = 0.06667667f;
        // PlayerMove_Sail clamps warpSpeedControl to this range while warping.
        private const double MinWarpSpeedControl         = 0.2;
        private const double WarpSpeedControlStepPerTick = 0.02;
        // Toward a fixed target, warp speed is eased off so the distance left to the warp exit point stays
        // about this many seconds of flight. Leave time for the 0.02-per-tick control to catch up when
        // native attenuation falls after passing a star.
        private const double WarpApproachLeadSeconds     = 1.0;

        // Reference-frame blending, mirroring PlayerMove_Sail.GameTick: the planet frame velocity
        // fades out between 150 m and 600 m of altitude and is fully gone above that.
        private const double ReferenceFrameFadeAltitude = 600.0;
        private const double ReferenceFrameFadeRange    = 450.0;

        // Approach braking. PlayerMove_Sail decelerates by 0.8% of the current velocity per tick, so
        // slowing from v to a standstill covers v / (0.008 * 60) = 2.08 * v metres. The constant below
        // carries a safety margin on top of that so the brake starts early enough.
        private const double SailBrakeRatePerTick        = 0.008;
        private const double SailBrakeSecondsPerSpeed    = 2.6;
        // PlayerMove_Sail only hands over to PlayerMove_Fly below 75 m/s of planet-relative speed, so
        // a planet approach has to end well under that or the mecha can never land.
        private const double PlanetApproachArrivalSpeed  = 60.0;
        private const double StarApproachArrivalSpeed    = 300.0;

        private static bool _enabled;
        private static CosmicMessageProto _cosmicMessageTarget;
        private static CosmicMessageProto _cosmicMessageGuideTarget;
        private static DoodadData          _doodadTarget;
        private static DoodadData          _doodadGuideTarget;

        private static int             _targetId;
        private static VectorLF3       _targetUniversePosition;
        private static VectorLF3       _targetUniverseVelocity;
        private static ESpaceGuideType _targetType;
        private static double          _targetArriveThresholdRadius;

        private static readonly List<Obstacle> Obstacles = new(64);
        private static bool _wasSailing;
        private static bool _followModeLock;
        private static bool _warpSteeringPending;
        private static Quaternion _warpHeadingBeforeRotation;
        private static VectorLF3 _warpTargetDirection;


        public static bool IsActive => _enabled;
        internal static int CosmicMessageTargetId => _cosmicMessageTarget?.ID ?? 0;
        internal static int DoodadTargetId => _doodadTarget?.doodadId ?? 0;
        internal static bool HasCosmicMessageGuide => _cosmicMessageGuideTarget != null;
        internal static bool HasDoodadGuide => _doodadGuideTarget != null;
        internal static DoodadData DoodadGuide => _doodadGuideTarget;

        internal static bool TryGetCosmicMessageGuide(out int id, out VectorLF3 position)
        {
            id = 0;
            position = default;
            var message = _cosmicMessageGuideTarget;
            if (message == null || !GameMain.isRunning || DSPGame.IsMenuDemo || GameMain.mainPlayer?.navigation?.navigating != false)
                return false;
            var messages = GameMain.gameScenario?.doodadManager?.messages;
            if (!CosmicMessageCruise.TryGetPosition(message, messages, out position, out _)) return false;
            id = message.ID;
            return true;
        }
        internal static bool TryGetDoodadGuide(out int id, out VectorLF3 position)
        {
            id = 0;
            position = default;
            var doodad = _doodadGuideTarget;
            if (doodad == null || !GameMain.isRunning || DSPGame.IsMenuDemo || GameMain.mainPlayer?.navigation?.navigating != false)
                return false;
            if (!DoodadCruise.TryGetPosition(doodad, out position, out _)) return false;
            id = doodad.doodadId;
            return true;
        }
        internal static string ShortcutText => KeyBindings.GetKeyBindingText(_autoDriveKey);

        protected override void OnEnable()
        {
            global::UXAssist.Common.GameLogic.OnGameEnd += ResetState;
        }

        protected override void OnDisable()
        {
            global::UXAssist.Common.GameLogic.OnGameEnd -= ResetState;
            ResetState();
        }

        public static void Awake(ConfigFile config)
        {
            AutoCruiseEnabled = config.Bind(
                "Player",
                "AutoCruise",
                true,
                "Enable auto-cruise");
            StopOnArrivalAndInput = config.Bind("Player", nameof(StopOnArrivalAndInput), true, "Stop auto-cruise on arrival or manual input");
            UseWarper             = config.Bind("Player", nameof(UseWarper),             true, "Use warp during auto-cruise");
            UseWarperMinimalEnergy = config.Bind<double>(
                "Player",
                nameof(UseWarperMinimalEnergy),
                800,
                new ConfigDescription("Minimum energy required to use warp (MJ)", new AcceptableValueRange<double>(50, 1000)));
            UseWarperDistance = config.Bind("Player", nameof(UseWarperDistance), 2.0,
                new ConfigDescription("Minimum distance to use warp (AU)", new AcceptableValueRange<double>(0.5, 20)));
            UseSpeedUp        = config.Bind("Player", nameof(UseSpeedUp), true, "Use automatic acceleration during auto-cruise");
            UseSpeedUpMinimalEnergy = config.Bind<double>(
                "Player",
                nameof(UseSpeedUpMinimalEnergy),
                100,
                new ConfigDescription("Minimum energy required for automatic acceleration (MJ)", new AcceptableValueRange<double>(50, 1000)));
            DFHiveFollowDistance = config.Bind(
                "Player",
                nameof(DFHiveFollowDistance),
                0.5,
                new ConfigDescription("Dark Fog Hive follow distance (AU)", new AcceptableValueRange<double>(0.1, 5)));
            DFCarrierFollowDistance = config.Bind<double>(
                "Player",
                nameof(DFCarrierFollowDistance),
                1000,
                new ConfigDescription("Dark Fog Carrier follow distance (m)", new AcceptableValueRange<double>(100, 3000)));
            ShowCosmicMessagePicker = config.Bind("Player", nameof(ShowCosmicMessagePicker), false,
                "Show the cosmic message selector in the lower-right HUD");
            ShowDoodadPicker = config.Bind("Player", nameof(ShowDoodadPicker), false,
                "Show the nearest-doodad selector in the lower-right HUD");
            CosmicMessageFollowDistance = config.Bind("Player", nameof(CosmicMessageFollowDistance), CosmicMessageCruise.DefaultFollowDistance,
                new ConfigDescription("Cosmic message follow distance in metres",
                    new AcceptableValueRange<int>(CosmicMessageCruise.MinFollowDistance, CosmicMessageCruise.MaxFollowDistance)));
        }

        public static void Init()
        {
            AutoCruiseEnabled.SettingChanged += NavigationModeChanged;
        }

        public static void Toggle()
        {
            if (!AutoCruiseEnabled.Value)
                return;
            if (_enabled)
                StopAutoNavigation();
            else
                StartAutoNavigation();
        }

        internal static void CruiseToCosmicMessage(CosmicMessageProto message)
        {
            if (message == null) return;
            if (!AutoCruiseEnabled.Value)
            {
                UIRealtimeTip.Popup(I18NKeys.CosmicMessageCruiseRequiresAutoCruise.Translate(), sound: false);
                return;
            }
            if (GetHarmony() == null)
            {
                UIRealtimeTip.Popup(I18NKeys.AutoCruiseUnavailable.Translate(), sound: false);
                return;
            }
            StartAutoNavigation(message);
        }

        internal static void CruiseToDoodad(DoodadData doodad)
        {
            if (doodad == null) return;
            if (!AutoCruiseEnabled.Value)
            {
                UIRealtimeTip.Popup(I18NKeys.DoodadCruiseRequiresAutoCruise.Translate(), sound: false);
                return;
            }
            if (GetHarmony() == null)
            {
                UIRealtimeTip.Popup(I18NKeys.AutoCruiseUnavailable.Translate(), sound: false);
                return;
            }
            StartAutoNavigation(doodad: doodad);
        }

        private static void StartAutoNavigation(CosmicMessageProto message = null, DoodadData doodad = null)
        {
            if (DSPGame.IsMenuDemo || !GameMain.isRunning)
                return;

            var player = GameMain.mainPlayer;
            if (player?.navigation == null)
                return;
            if (player.navigation.navigating)
            {
                if (message != null)
                    UIRealtimeTip.Popup(I18NKeys.CosmicMessageCruiseNativeNavigation.Translate(), sound: false);
                return;
            }

            // A retained guide can resume via the shortcut without displacing a native navigation target.
            if (message == null && doodad == null && _cosmicMessageGuideTarget != null && !HasNavigationTarget())
                message = _cosmicMessageGuideTarget;
            if (message == null && doodad == null && _doodadGuideTarget != null && !HasNavigationTarget())
                doodad = _doodadGuideTarget;

            // Resolve before starting so an unavailable destination cannot replace a valid active route.
            if (message == null && doodad == null)
            {
                if (!HasNavigationTarget())
                {
                    UIRealtimeTip.Popup(I18NKeys.AutoCruiseNoTarget.Translate(), sound: false);
                    return;
                }
            }
            else
            {
                if (player.mecha.thrusterLevel < 2)
                {
                    var needsSailing = doodad != null ? I18NKeys.DoodadCruiseNeedsSailing : I18NKeys.CosmicMessageCruiseNeedsSailing;
                    UIRealtimeTip.Popup(needsSailing.Translate(), sound: false);
                    return;
                }
                bool resolved = doodad != null
                    ? TryResolveDoodadTarget(doodad, out var target)
                    : TryResolveCosmicMessageTarget(message, out target);
                if (!resolved)
                {
                    UIRealtimeTip.Popup(I18NKeys.AutoCruiseNoTarget.Translate(), sound: false);
                    return;
                }
                if (!player.warping && CosmicMessageCruise.IsWithinArrivalRadius(player.uPosition, target.Position, target.ArrivalRadius)
                    && (!player.sailing || CosmicMessageCruise.IsSettled(player.uVelocity, target.Velocity)))
                {
                    if (doodad != null) ArriveAtDoodad(doodad.doodadId, (player.uPosition - target.Position).magnitude);
                    else ArriveAtCosmicMessage(message.ID, (player.uPosition - target.Position).magnitude);
                    return;
                }
            }

            ResetTargetState();
            _cosmicMessageTarget = message;
            _cosmicMessageGuideTarget = message;
            _doodadTarget = doodad;
            _doodadGuideTarget = doodad;
            _enabled = true;
            string startTip;
            if (doodad != null)
                startTip = string.Format(I18NKeys.DoodadCruiseStarted.Translate(), DoodadCruise.FormatTitle(doodad));
            else if (message != null)
                startTip = string.Format(I18NKeys.CosmicMessageCruiseStarted.Translate(), message.ID);
            else
                startTip = I18NKeys.AutoCruiseStarted.Translate();
            UIRealtimeTip.Popup(startTip, sound: false);
            if (doodad != null)
                UXAssist.Logger.LogInfo($"Auto-cruise: doodad {DoodadCruise.FormatTitle(doodad)} selected; follow distance {CosmicMessageFollowDistance.Value} m.");
            else if (message != null)
                UXAssist.Logger.LogInfo($"Auto-cruise: cosmic message #{message.ID} selected; follow distance {CosmicMessageFollowDistance.Value} m.");
            global::UXAssist.Functions.UIFunctions.UpdateToggleAutoCruiseCheckButtonVisiblility();
        }

        private static void ArriveAtCosmicMessage(int id, double distance)
        {
            StopAutoNavigation(false);
            UIRealtimeTip.Popup(string.Format(I18NKeys.CosmicMessageCruiseArrived.Translate(), id, distance), sound: false);
            UXAssist.Logger.LogInfo($"Auto-cruise: arrived near cosmic message #{id} at {distance:F2} m.");
        }

        private static void ArriveAtDoodad(int id, double distance)
        {
            StopAutoNavigation(false);
            UIRealtimeTip.Popup(string.Format(I18NKeys.DoodadCruiseArrived.Translate(), "#" + id), sound: false);
            UXAssist.Logger.LogInfo($"Auto-cruise: arrived near doodad #{id} at {distance:F2} m.");
        }

        private static bool TrySettleAtCosmicMessage(PlayerController controller)
        {
            var player = controller.player;
            var sail = controller.actionSail;
            var correction = CosmicMessageCruise.GetArrivalCorrection(player.uVelocity, _targetUniverseVelocity, SailBrakeRatePerTick);
            sail.UseSailEnergy(ref correction, 1.5);
            player.uVelocity += correction;
            UpdateSailVisualVelocity(player, sail, player.uVelocity);
            return CosmicMessageCruise.IsSettled(player.uVelocity, _targetUniverseVelocity);
        }

        private static void StopAutoNavigation(bool showTip = true, bool keepCosmicGuide = false)
        {
            bool wasEnabled = _enabled;
            _enabled = false;
            ResetTargetState(keepCosmicGuide);
            if (wasEnabled && showTip && !DSPGame.IsMenuDemo && GameMain.isRunning)
            {
                UIRealtimeTip.Popup((keepCosmicGuide ? I18NKeys.CosmicMessageCruiseManual : I18NKeys.AutoCruiseStopped).Translate(), sound: false);
                if (keepCosmicGuide)
                    UXAssist.Logger.LogInfo(_cosmicMessageGuideTarget != null
                        ? $"Auto-cruise: manual input stopped cosmic-message cruise #{_cosmicMessageGuideTarget.ID}; guide retained."
                        : $"Auto-cruise: manual input stopped doodad cruise #{_doodadGuideTarget?.doodadId}; guide retained.");
            }
            global::UXAssist.Functions.UIFunctions.UpdateToggleAutoCruiseCheckButtonVisiblility();
        }

        private static void ResetTargetState(bool keepCosmicGuide = false)
        {
            _cosmicMessageTarget          = null;
            _doodadTarget                 = null;
            if (!keepCosmicGuide)
            {
                _cosmicMessageGuideTarget = null;
                _doodadGuideTarget        = null;
            }
            _targetId                    = 0;
            _wasSailing                  = false;
            _followModeLock              = false;
            _warpSteeringPending         = false;
            _warpHeadingBeforeRotation   = Quaternion.identity;
            _warpTargetDirection         = default;
            _targetUniversePosition      = default;
            _targetUniverseVelocity      = default;
            _targetType                  = default;
            _targetArriveThresholdRadius = 0;
            Obstacles.Clear();
        }

        private static void ResetState()
        {
            StopAutoNavigation(false);
        }

        private static void NavigationModeChanged(object sender, EventArgs args)
        {
            if (!AutoCruiseEnabled.Value)
                StopAutoNavigation(false);
            // Follow the config with the Harmony patches themselves, so a user who turns auto-cruise off
            // does not keep a transpiler on PlayerController.GameTick and two postfixes installed.
            Enable(AutoCruiseEnabled.Value);
            global::UXAssist.Functions.UIFunctions.UpdateToggleAutoCruiseCheckButtonVisiblility();
        }

        public static bool HasNavigationTarget()
        {
            Player player = GameMain.mainPlayer;
            if (player == null || !TryResolveNavigationTarget(player, out NavigationTarget target))
                return false;

            return target.Type != ESpaceGuideType.Planet || GameMain.localPlanet == null || target.Id != GameMain.localPlanet.astroId;
        }

        /// <summary>
        /// Performs precondition checks and refreshes the current navigation target.
        /// </summary>
        /// <returns>True when auto-cruise may drive the mecha this tick.</returns>
        private static bool TryRefreshNavigationTarget(Player player)
        {
            if (!AutoCruiseEnabled.Value)
            {
                StopAutoNavigation();
                return false;
            }
            if (!_enabled)
                return false;
            if (player.mecha.thrusterLevel < 2)
            {
                StopAutoNavigation();
                return false;
            }
            // The game's own autopilot zeroes the movement input inside PlayerMove_Sail/PlayerMove_Fly
            // and drives uVelocity itself. Yield to it instead of fighting over the same state, the same
            // way AutoConstructPatch does.
            if (player.navigation.navigating)
            {
                StopAutoNavigation();
                return false;
            }
            if (global::UXAssist.Common.Utils.PlayerInputUtil.HasManualMovementInput())
            {
                if (StopOnArrivalAndInput.Value)
                    StopAutoNavigation(keepCosmicGuide: _cosmicMessageTarget != null || _doodadTarget != null);
                return false;
            }

            if (!TryResolveNavigationTarget(player, out NavigationTarget target))
            {
                StopAutoNavigation();
                return false;
            }

            bool targetChanged = _targetId != target.Id || _targetType != target.Type;
            _targetId                    = target.Id;
            _targetType                  = target.Type;
            _targetUniversePosition      = target.Position;
            _targetUniverseVelocity      = target.Velocity;
            _targetArriveThresholdRadius = target.ArrivalRadius;
            if (targetChanged)
            {
                _followModeLock = false;
            }
            return true;
        }

        private static bool TryResolveCosmicMessageTarget(CosmicMessageProto message, out NavigationTarget target)
        {
            target = default;
            var messages = GameMain.gameScenario?.doodadManager?.messages;
            if (!CosmicMessageCruise.TryGetPosition(message, messages, out var position, out var velocity)) return false;

            // Keep this identity disjoint from astro IDs: cosmic message #100 is not the birth star.
            target = new NavigationTarget(-message.ID, ESpaceGuideType.CosmicMessage, position, velocity,
                CosmicMessageFollowDistance?.Value ?? CosmicMessageCruise.DefaultFollowDistance);
            return true;
        }

        private static bool TryResolveDoodadTarget(DoodadData doodad, out NavigationTarget target)
        {
            target = default;
            if (!DoodadCruise.TryGetPosition(doodad, out var position, out var velocity)) return false;
            // Keep the identity disjoint from astro IDs and from negative cosmic-message IDs.
            target = new NavigationTarget(-1000000 - doodad.doodadId, ESpaceGuideType.Doodad, position, velocity,
                CosmicMessageFollowDistance?.Value ?? CosmicMessageCruise.DefaultFollowDistance);
            return true;
        }

        private static bool TryResolveNavigationTarget(Player player, out NavigationTarget target)
        {
            if (_doodadTarget != null)
                return TryResolveDoodadTarget(_doodadTarget, out target);
            if (_cosmicMessageTarget != null)
                return TryResolveCosmicMessageTarget(_cosmicMessageTarget, out target);

            target = default;
            PlayerNavigation navigation = player.navigation;
            int indicatorAstroId = navigation.indicatorAstroId;
            if (indicatorAstroId > DarkFogAstroIdStart)
            {
                int astroIndex = indicatorAstroId - DarkFogAstroIdStart;
                if (astroIndex < 0 || astroIndex >= GameMain.spaceSector.astros.Length)
                    return false;

                AstroData astro = GameMain.spaceSector.astros[astroIndex];
                VectorLF3 localPosition = default;
                astro.VelocityU(ref localPosition, out Vector3 velocity);
                target = new NavigationTarget(
                    indicatorAstroId,
                    ESpaceGuideType.DFHive,
                    astro.uPos,
                    velocity,
                    DFHiveFollowDistance.Value * GalaxyData.AU);
                return true;
            }

            if (indicatorAstroId != 0)
            {
                if (indicatorAstroId < 0 || indicatorAstroId >= GameMain.galaxy.astrosData.Length)
                    return false;
                if (indicatorAstroId % 100 == 0)
                {
                    StarData star = GameMain.galaxy.StarById(indicatorAstroId / 100);
                    if (star == null)
                        return false;
                    target = new NavigationTarget(
                        indicatorAstroId,
                        ESpaceGuideType.Star,
                        star.uPosition,
                        default,
                        GameMain.galaxy.astrosData[indicatorAstroId].uRadius + StarArriveThresholdRadius);
                } else
                {
                    PlanetData planet = GameMain.galaxy.PlanetById(indicatorAstroId);
                    if (planet == null)
                        return false;
                    target = new NavigationTarget(
                        indicatorAstroId,
                        ESpaceGuideType.Planet,
                        planet.uPosition,
                        default,
                        planet.realRadius + PlanetArriveThresholdRadius);
                }
                return true;
            }

            int enemyId = navigation.indicatorEnemyId;
            if (enemyId <= 0 || enemyId >= GameMain.data.spaceSector.enemyPool.Length)
                return false;
            EnemyData enemy = GameMain.data.spaceSector.enemyPool[enemyId];
            if (enemy.id != enemyId)
                return false;

            VectorLF3 localPositionForVelocity = enemy.pos;
            Vector3 localVelocity = enemy.vel;
            GameMain.data.spaceSector.TransformVelocityFromAstro_ref(
                enemy.astroId,
                out Vector3 enemyVelocity,
                ref localPositionForVelocity,
                ref localVelocity);
            GameMain.data.spaceSector.TransformFromAstro_ref(enemy.astroId, out VectorLF3 position, ref enemy.pos);
            target = new NavigationTarget(enemyId, ESpaceGuideType.DFCarrier, position, enemyVelocity, DFCarrierFollowDistance.Value);
            return true;
        }

        /// <summary>
        /// Steers toward the target while avoiding nearby obstacles.
        /// </summary>
        private static void SailToTarget(PlayerController controller, double distance)
        {
            CollectObstacles();

            Player    player       = controller.player;
            double    currentSpeed = player.uVelocity.magnitude;
            VectorLF3 preliminaryDir = SafeNorm(_targetUniversePosition - player.uPosition, default);
            VectorLF3 currentDir     = SafeNorm(player.uVelocity, preliminaryDir);
            VectorLF3 targetDir    = ComputeDirection(player.uPosition, currentDir, Obstacles);
            if (player.warping)
            {
                // Leave warp where the wind-down ends just outside the point from which the ordinary sail
                // brake can still settle the mecha before the arrival radius. Ending the warp further out
                // leaves the mecha beyond UseWarperDistance, which starts a second warp and spends another
                // warper. The game's own planet warp guard does not cover star targets at all.
                PlayerMove_Sail sail = controller.actionSail;
                double maxWarpSpeed  = sail.maxWarpSpeed;
                double targetAtten   = sail.targetAtten;
                double brakeDistance = _targetArriveThresholdRadius + player.mecha.maxSailSpeed * SailBrakeSecondsPerSpeed;
                double warpExitDistance = GetWarpExitDistance(
                    maxWarpSpeed, player.warpState, targetAtten * sail.warpSpeedControl, brakeDistance);
                if (distance <= warpExitDistance)
                    player.warpCommand = false;
                // Hold the warp speed control during the wind-down so it cannot outrun the exit estimate.
                double warpControlLimit = player.warpCommand
                    ? GetApproachWarpSpeedControl(maxWarpSpeed, player.warpState, targetAtten, distance - brakeDistance)
                    : sail.warpSpeedControl;
                UpdateSailVelocity(controller, currentDir, currentSpeed, targetDir, currentSpeed, warpControlLimit);
                return;
            }

            Mecha mecha = player.mecha;
            bool canWarp = UseWarper.Value
                           && mecha.coreEnergy           > UseWarperMinimalEnergy.Value * 1000 * 1000
                           && mecha.coreEnergy           > mecha.warpStartPowerPerSpeed * controller.actionSail.maxWarpSpeed
                           && player.mecha.thrusterLevel >= 3
                           && player.mecha.HasWarper()
                           && GameMain.localPlanet == null
                           && distance             > GalaxyData.AU * UseWarperDistance.Value;
            if (canWarp && player.mecha.UseWarper())
            {
                UpdateSailVelocity(controller, currentDir, currentSpeed, targetDir, currentSpeed);
                player.warpCommand = true;
                VFAudio.Create("warp-begin", player.transform, Vector3.zero, true);
                return;
            }

            // Orbiting targets (cosmic messages and doodads) settle inside a follow-distance sphere of
            // at most 500 m, so brake relative to their own motion. A star-style fixed approach would
            // arrive at 300 m/s and cross that sphere before the settle can start.
            if (_targetType is ESpaceGuideType.CosmicMessage or ESpaceGuideType.Doodad)
            {
                VectorLF3 relativeVelocity = player.uVelocity - _targetUniverseVelocity;
                double maxRelativeSpeed = Math.Max(0.0, mecha.maxSailSpeed - _targetUniverseVelocity.magnitude);
                double speedLimit = CosmicMessageCruise.GetApproachSpeedLimit(maxRelativeSpeed, distance, _targetArriveThresholdRadius, SailBrakeSecondsPerSpeed);
                // The bypass box belongs to the Lunar Rover, which is cosmic message #2 only.
                if (_targetType == ESpaceGuideType.CosmicMessage
                    && distance <= 400.0 && _targetArriveThresholdRadius < 130.0 && GameMain.localPlanet == null
                    && VectorLF3.Dot(targetDir, preliminaryDir) > 0.9999
                    && CosmicMessageCruise.TryGetMoonBypassDirection(CosmicMessageTargetId, GameMain.gameScenario?.doodadManager?.messages,
                        player.uPosition, _targetArriveThresholdRadius, out var bypassDir))
                {
                    targetDir = bypassDir;
                    speedLimit = Math.Min(speedLimit, CosmicMessageCruise.MoonBypassSpeed);
                }
                UpdateSailVelocity(controller, SafeNorm(relativeVelocity, targetDir), relativeVelocity.magnitude,
                    targetDir, speedLimit, referenceVelocity: _targetUniverseVelocity);
                return;
            }

            UpdateSailVelocity(controller, currentDir, currentSpeed, targetDir, GetApproachSpeedLimit(mecha, distance));
        }

        /// <summary>
        /// Warp speed for a warp state and exponent scale (target attenuation times warp speed control),
        /// as <c>PlayerMove_Sail.currentWarpSpeed</c> computes it.
        /// </summary>
        private static double GetWarpSpeed(double maxWarpSpeed, double warpState, double exponentScale) =>
            maxWarpSpeed * (Math.Pow(1001.0, warpState * exponentScale) - 1.0) / 1000.0;

        /// <summary>
        /// Distance from the target at which clearing warpCommand this tick lets the warp wind down to a
        /// stop no closer than <paramref name="stopDistance"/>, allowing one more warp tick for the
        /// decision to land on.
        /// </summary>
        private static double GetWarpExitDistance(double maxWarpSpeed, double warpState, double exponentScale, double stopDistance)
        {
            double distance = stopDistance + GetWarpSpeed(maxWarpSpeed, warpState, exponentScale) * TickSeconds;
            for (double state = warpState - WarpStateFallPerTick; state > 0.0; state -= WarpStateFallPerTick)
                distance += GetWarpSpeed(maxWarpSpeed, state, exponentScale) * TickSeconds;
            return distance;
        }

        /// <summary>
        /// Highest warp speed control that keeps the distance left to the warp exit point about
        /// <see cref="WarpApproachLeadSeconds"/> of flight away.
        /// </summary>
        private static double GetApproachWarpSpeedControl(double maxWarpSpeed, double warpState, double targetAtten, double remaining)
        {
            double exponent = warpState * targetAtten;
            if (exponent <= Epsilon || maxWarpSpeed <= Epsilon)
                return 1.0;
            double desiredSpeed = Math.Max(remaining, 0.0) / WarpApproachLeadSeconds;
            double control = Math.Log(1.0 + 1000.0 * desiredSpeed / maxWarpSpeed) / (Math.Log(1001.0) * exponent);
            return Clamp(control, MinWarpSpeedControl, 1.0);
        }

        /// <summary>
        /// Moves the warp speed control toward <paramref name="targetControl"/> by at most one step per tick.
        /// </summary>
        private static double StepWarpSpeedControl(double currentControl, double targetControl) =>
            Clamp(
                currentControl + Clamp(targetControl - currentControl, -WarpSpeedControlStepPerTick, WarpSpeedControlStepPerTick),
                MinWarpSpeedControl,
                1.0);

        /// <summary>
        /// Caps the cruise speed so the sail brake can still bring the mecha down to a usable arrival
        /// speed by the time it reaches the arrival radius of a fixed target.
        /// </summary>
        private static double GetApproachSpeedLimit(Mecha mecha, double distance)
        {
            double arrivalSpeed = _targetType == ESpaceGuideType.Planet
                ? PlanetApproachArrivalSpeed
                : StarApproachArrivalSpeed;
            double remaining = distance - _targetArriveThresholdRadius;
            if (remaining <= 0.0)
                return arrivalSpeed;
            return Math.Min(mecha.maxSailSpeed, arrivalSpeed + remaining / SailBrakeSecondsPerSpeed);
        }

        /// <summary>
        /// Planet frame velocity blended by altitude, matching <c>PlayerMove_Sail.GameTick</c> and
        /// <c>PlayerNavigation.DetermineSailVelocity</c>. Subtracting the unblended planet velocity
        /// would corrupt <c>visual_uvel</c>, which the game turns into the mecha's heading and the
        /// speed readout.
        /// </summary>
        private static VectorLF3 GetReferenceFrameVelocity(Player player)
        {
            PlanetData localPlanet = GameMain.localPlanet;
            if (localPlanet == null)
                return default;

            double altitude = (player.uPosition - localPlanet.uPosition).magnitude - localPlanet.realRadius;
            double weight = Clamp((ReferenceFrameFadeAltitude - altitude) / ReferenceFrameFadeRange, 0.0, 1.0);
            if (weight <= 0.0)
                return default;

            return localPlanet.GetUniversalVelocityAtLocalPoint(GameMain.gameTime, player.position) * weight;
        }

        private static void CollectObstacles()
        {
            Obstacles.Clear();
            StarData localStar = GameMain.localStar;
            if (localStar == null)
                return;

            if (localStar.astroId != _targetId)
                Obstacles.Add(new Obstacle(
                    localStar.uPosition,
                    GameMain.galaxy.astrosData[localStar.astroId].uRadius,
                    StarSafeRadius));

            foreach (PlanetData planet in localStar.planets)
            {
                if (planet.astroId != _targetId)
                    Obstacles.Add(new Obstacle(planet.uPosition, planet.realRadius, PlanetSafeRadius));
            }

            if (_targetType == ESpaceGuideType.DFHive)
                return;

            // SpaceSector.Init does not allocate dfHives; only SetForNewGame does, and Import only does
            // so when the save actually carries hive data. The game null-checks it everywhere for that
            // reason, and this runs on every sailing tick.
            SpaceSector sector = GameMain.spaceSector;
            EnemyDFHiveSystem[] hives = sector.dfHives;
            if (hives == null || localStar.index < 0 || localStar.index >= hives.Length)
                return;

            AstroData[] astros = sector.astros;
            for (EnemyDFHiveSystem hiveSys = hives[localStar.index]; hiveSys != null; hiveSys = hiveSys.nextSibling)
            {
                if (hiveSys is not { realized: true, hiveAstroId: > DarkFogAstroIdStart }
                    || hiveSys.hiveAstroId == _targetId)
                    continue;

                int astroIndex = hiveSys.hiveAstroId - DarkFogAstroIdStart;
                if (astros == null || astroIndex >= astros.Length)
                    continue;

                Obstacles.Add(new Obstacle(astros[astroIndex].uPos, 0, HiveSafeRadius));
            }
        }

        /// <summary>
        /// Computes a target direction with obstacle avoidance.
        /// </summary>
        /// <param name="playerPos">Player position.</param>
        /// <param name="obstacles">Nearby obstacles.</param>
        /// <returns></returns>
        private static VectorLF3 ComputeDirection(VectorLF3 playerPos, VectorLF3 currentDirection, List<Obstacle> obstacles)
        {
            VectorLF3 toTarget = _targetUniversePosition - playerPos;
            double    toTargetSqr = toTarget.sqrMagnitude;
            if (toTargetSqr < Epsilon)
                return default;

            VectorLF3 baseDir = toTarget.normalized;

            // The mecha can be inside several path radii at once. Stars and planets keep priority over
            // hives: a hive's range is wide enough to cover a whole planet, and leaving the hive first
            // can steer a mecha that has just taken off back into the ground.
            // Among stars and planets, a moon close to its gas giant puts a mecha on the moon inside both
            // ranges, and the giant comes first in the list. Leaving only the giant sends a mecha that
            // takes off from the moon's giant-facing side back into the ground, because "away from the
            // giant" points down there. Leave all of them together, each weighted by how deep the mecha
            // is inside its range: their safety margins are equal, so the nearest surface dominates.
            VectorLF3 bodiesInward = default;
            VectorLF3 hiveInward = default;
            bool insideBody = false;
            bool insideHive = false;
            foreach (Obstacle obstacle in obstacles)
            {
                double pathRadius = GetReachablePathRadius(obstacle);
                if (pathRadius <= 0.0)
                    continue;

                VectorLF3 toObstacle = obstacle.Position - playerPos;
                double obstacleDistance = toObstacle.magnitude;
                if (obstacleDistance >= pathRadius)
                    continue;

                if (obstacle.HasSurface)
                {
                    bodiesInward += SafeNorm(toObstacle, baseDir) * (pathRadius - obstacleDistance);
                    insideBody = true;
                }
                else if (!insideHive)
                {
                    hiveInward = toObstacle;
                    insideHive = true;
                }
            }

            if (insideBody)
                return ComputeEscapeDirection(currentDirection, bodiesInward, baseDir);
            if (insideHive)
                return ComputeEscapeDirection(currentDirection, hiveInward, baseDir);

            foreach (Obstacle obstacle in obstacles)
            {
                double pathRadius = GetReachablePathRadius(obstacle);
                if (pathRadius <= 0.0)
                    continue;

                if (IsSegmentBlocked(playerPos, _targetUniversePosition, obstacle.Position, pathRadius))
                    return ComputeTangentDirection(currentDirection, obstacle.Position - playerPos, pathRadius, baseDir);
            }

            return baseDir;
        }

        private static double GetReachablePathRadius(Obstacle obstacle)
        {
            double targetClearance = (obstacle.Position - _targetUniversePosition).magnitude - _targetArriveThresholdRadius;
            return Math.Min(obstacle.PathRadius, targetClearance);
        }

        private static bool IsSegmentBlocked(
            VectorLF3 start,
            VectorLF3 end,
            VectorLF3 center,
            double    pathRadius)
        {
            VectorLF3 segment = end - start;
            double    segmentLength = segment.magnitude;
            if (segmentLength < Epsilon)
                return false;

            VectorLF3 toCenter = center - start;
            double    projection = VectorLF3.Dot(toCenter, segment) / segmentLength;
            double    closestDistance = projection <= 0.0
                ? toCenter.magnitude
                : projection >= segmentLength
                    ? (center - end).magnitude
                    : Math.Sqrt(Math.Max(0.0, toCenter.sqrMagnitude - projection * projection));
            return closestDistance < pathRadius;
        }

        private static VectorLF3 ComputeEscapeDirection(VectorLF3 currentDirection, VectorLF3 toObstacle, VectorLF3 fallback)
        {
            VectorLF3 outward = SafeNorm(-toObstacle, -fallback);
            VectorLF3 tangent = currentDirection - outward * VectorLF3.Dot(currentDirection, outward);
            tangent = SafeNorm(tangent, GetPerpendicularDirection(outward, VectorLF3.unit_y));
            return SafeNorm(outward + tangent * 0.5, outward);
        }

        private static VectorLF3 ComputeTangentDirection(
            VectorLF3 currentDirection,
            VectorLF3 toObstacle,
            double    pathRadius,
            VectorLF3 fallback)
        {
            double obstacleDistance = toObstacle.magnitude;
            if (obstacleDistance < Epsilon)
                return ComputeEscapeDirection(currentDirection, toObstacle, fallback);

            VectorLF3 radial = toObstacle / obstacleDistance;
            double    cosAngle = Clamp(pathRadius / obstacleDistance, 0.0, 1.0);
            double    sinAngle = Math.Sqrt(Math.Max(0.0, 1.0 - cosAngle * cosAngle));
            VectorLF3 side = currentDirection - radial * VectorLF3.Dot(currentDirection, radial);
            if (side.sqrMagnitude < Epsilon)
                side = _targetUniverseVelocity - radial * VectorLF3.Dot(_targetUniverseVelocity, radial);
            if (side.sqrMagnitude < Epsilon)
                side = fallback - radial * VectorLF3.Dot(fallback, radial);
            if (side.sqrMagnitude < Epsilon)
                side = GetPerpendicularDirection(radial, VectorLF3.unit_y);

            return SafeNorm(radial * cosAngle + side.normalized * sinAngle, fallback);
        }

        /// <summary>
        /// Steers toward and follows a moving target without avoidance after close-range lock.
        /// <param name="distance">Distance to the target.</param>
        /// </summary>
        private static void FollowMovingTarget(PlayerController controller, double distance)
        {
            double arriveRadius            = _targetArriveThresholdRadius;
            double exitLockRadius          = arriveRadius * 1.05;
            double axialTolerance          = arriveRadius * 0.8;
            double lateralTolerance        = arriveRadius * 0.8;
            double axialSlowDownDistance   = arriveRadius * 10;
            double lateralSlowDownDistance = arriveRadius * 5;

            Player    player            = controller.player;
            double    mechaMaxSailSpeed = player.mecha.maxSailSpeed;
            VectorLF3 playerPos         = player.uPosition;
            VectorLF3 playerVelocity    = player.uVelocity;
            double    playerSpeed       = playerVelocity.magnitude;
            VectorLF3 targetPos         = _targetUniversePosition;
            VectorLF3 targetVelocity    = _targetUniverseVelocity;
            VectorLF3 toTarget          = targetPos - playerPos;
            if (distance < Epsilon)
                return;
            VectorLF3 toTargetDir       = toTarget / distance;
            VectorLF3 targetVelocityDir = SafeNorm(targetVelocity, toTargetDir);

            if (distance > FollowModeUseWarpDistance)
            {
                SailToTarget(controller, distance);
                return;
            }
            if (player.warping)
            {
                player.warpCommand = false;
                return;
            }
            if (distance > exitLockRadius)
                _followModeLock = false;
            else if (distance <= arriveRadius)
                _followModeLock = true;

            // Match the target velocity after entering the follow sphere.
            if (_followModeLock)
            {
                UpdateSailVelocity(
                    controller: controller,
                    currentDir: SafeNorm(playerVelocity, targetVelocityDir),
                    currentSpeed: playerSpeed,
                    targetDir: targetVelocityDir,
                    targetSpeed: targetVelocity.magnitude);
                return;
            }

            // Resolve the position error into axial and lateral components.
            double    axialError    = VectorLF3.Dot(toTarget, targetVelocityDir);
            VectorLF3 lateralVector = toTarget - targetVelocityDir * axialError;
            double    lateralError  = lateralVector.magnitude;
            VectorLF3 lateralDir    = lateralError > Epsilon ? lateralVector / lateralError : default;

            // Axial approach.
            double axialEffectiveError = Math.Max(Math.Abs(axialError) - axialTolerance, 0.0);
            double axialApproachSpeed = mechaMaxSailSpeed * axialEffectiveError / (axialEffectiveError + axialSlowDownDistance);
            VectorLF3 axialDir = axialError >= 0 ? targetVelocityDir : - targetVelocityDir;

            // Lateral approach.
            double lateralEffectiveError = Math.Max(lateralError - lateralTolerance, 0.0);
            double lateralApproachSpeed =
                mechaMaxSailSpeed * lateralEffectiveError / (lateralEffectiveError + lateralSlowDownDistance);

            VectorLF3 relativeVelocityDesired = axialDir * axialApproachSpeed + lateralDir * lateralApproachSpeed;

            // Residual velocity compensation.
            if (distance > arriveRadius)
            {
                double cWeight = (distance - arriveRadius) / ResidualCompensationMaxDistance;
                cWeight = Clamp(cWeight, 0, 1);
                cWeight = cWeight * cWeight * (3.0 - 2.0 * cWeight);
                double cSpeed = player.mecha.maxSailSpeed * cWeight * ResidualCompensationSpeedRatio
                                + ResidualCompensationMinSpeed;
                double dot = VectorLF3.Dot(relativeVelocityDesired, toTargetDir);
                if (dot < cSpeed)
                    relativeVelocityDesired += toTargetDir * cSpeed;
            }

            // Combine target and approach velocities.
            VectorLF3 desiredVelocity  = targetVelocity + relativeVelocityDesired;
            double    desiredSpeed     = Math.Min(desiredVelocity.magnitude, mechaMaxSailSpeed);
            VectorLF3 desiredDirection = SafeNorm(desiredVelocity, toTargetDir);
            VectorLF3 playerDir        = SafeNorm(playerVelocity,  desiredDirection);
            UpdateSailVelocity(
                controller: controller,
                currentDir: playerDir,
                currentSpeed: playerSpeed,
                targetDir: desiredDirection,
                targetSpeed: desiredSpeed);
        }

        private static VectorLF3 SafeNorm(VectorLF3 vector, VectorLF3 fallback) =>
            vector.sqrMagnitude < Epsilon ? fallback : vector.normalized;

        private static VectorLF3 GetPerpendicularDirection(VectorLF3 direction, VectorLF3 reference)
        {
            VectorLF3 perpendicular = reference - direction * VectorLF3.Dot(reference, direction);
            if (perpendicular.sqrMagnitude < Epsilon)
                perpendicular = VectorLF3.Cross(direction, VectorLF3.unit_x);
            if (perpendicular.sqrMagnitude < Epsilon)
                perpendicular = VectorLF3.Cross(direction, VectorLF3.unit_z);
            return perpendicular.sqrMagnitude < Epsilon ? VectorLF3.unit_y : perpendicular.normalized;
        }

        /// <summary>
        /// Updates sail acceleration, braking, steering and the visual velocity the game derives the
        /// mecha heading from.
        /// </summary>
        /// <param name="warpControlLimit">Highest warp speed control allowed while warping.</param>
        private static void UpdateSailVelocity(
            PlayerController controller,
            VectorLF3        currentDir,
            double           currentSpeed,
            VectorLF3        targetDir,
            double           targetSpeed,
            double           warpControlLimit = 1.0,
            VectorLF3        referenceVelocity = default)
        {
            PlayerMove_Sail sail         = controller.actionSail;
            Player          player       = controller.player;
            Mecha           mecha        = player.mecha;
            VectorLF3       currentVel   = currentDir * currentSpeed;
            double          desiredSpeed = Math.Min(targetSpeed, mecha.maxSailSpeed);
            double          stepSpeed    = currentSpeed;
            bool            brake        = desiredSpeed < currentSpeed && !player.warping;

            // Acceleration mirrors PlayerMove_Sail.GameTick: the step is folded into the interpolated
            // target velocity below, so the turn interpolation damps it exactly like the original does.
            bool speedUp = UseSpeedUp.Value && mecha.coreEnergy > UseSpeedUpMinimalEnergy.Value * 1000 * 1000;
            if (speedUp && desiredSpeed > currentSpeed)
            {
                double dSpeed = Clamp(currentSpeed * 0.02, 7.0, sail.max_acc);
                dSpeed = Math.Min(dSpeed, desiredSpeed       - currentSpeed);
                dSpeed = Math.Min(dSpeed, mecha.maxSailSpeed - currentSpeed);
                if (dSpeed > 0)
                    stepSpeed = currentSpeed + dSpeed * sail.UseSailEnergy(dSpeed);
            }

            _warpSteeringPending = player.warping && targetDir.sqrMagnitude > Epsilon;
            _warpHeadingBeforeRotation = player.uRotation;
            _warpTargetDirection = _warpSteeringPending ? targetDir : default;

            AdaptWarpSpeedControl(controller, targetDir, warpControlLimit);

            // Smooth velocity changes.
            VectorLF3 targetVelocity = targetDir * stepSpeed;
            float           angle           = Vector3.Angle(targetVelocity, currentVel);
            var             t               = 1.6f / Mathf.Max(10f, angle);
            VectorLF3       smoothedVelocity = SmoothVelocity(currentVel, targetVelocity, t, sail.sailPoser.targetURot * Vector3.up);
            VectorLF3       dVelocity       = smoothedVelocity - currentVel;
            sail.UseSailEnergy(ref dVelocity, 0.36);
            VectorLF3 newVelocity = currentVel + dVelocity;

            // Braking mirrors PlayerMove_Sail.GameTick's dedicated deceleration branch, which applies the
            // full per-tick decay directly. Folding it into the turn interpolation instead would weaken
            // the brake by a factor of up to 1/t (roughly 6x while flying straight at the target), which
            // is far too weak to settle below the 75 m/s the game requires before it hands over to
            // PlayerMove_Fly.
            if (brake)
            {
                VectorLF3 brakeVelocity = newVelocity * SailBrakeRatePerTick;
                sail.UseSailEnergy(ref brakeVelocity, 1.5);
                VectorLF3 brakedVelocity = newVelocity - brakeVelocity;
                newVelocity = brakedVelocity.magnitude < desiredSpeed
                    ? SafeNorm(brakedVelocity, targetDir) * desiredSpeed
                    : brakedVelocity;
            }

            sail.input_aff_1 = 1.0;
            player.uVelocity = newVelocity + referenceVelocity;
            UpdateSailVisualVelocity(player, sail, player.uVelocity);
        }

        [HarmonyPatch(typeof(PlayerController), "UpdateRotation")]
        [HarmonyPostfix]
        private static void PlayerController_UpdateRotation_Postfix(PlayerController __instance)
        {
            if (!_enabled || !_warpSteeringPending)
                return;

            _warpSteeringPending = false;
            Player player = __instance.player;
            if (player == null || __instance.movementStateInFrame != EMovementState.Sail || !player.warping)
                return;

            Vector3 previousDirection = _warpHeadingBeforeRotation * Vector3.forward;
            Vector3 currentDirection = player.uRotation * Vector3.forward;
            Vector3 targetDirection = (Vector3)_warpTargetDirection;
            float appliedAngle = Vector3.Angle(previousDirection, currentDirection);
            float targetAngle = Vector3.Angle(currentDirection, targetDirection);
            float remainingAngle = Mathf.Min(targetAngle, Mathf.Max(0f, WarpTurnDegreesPerTick - appliedAngle));
            if (remainingAngle < 0.01f)
                return;

            Vector3 turnAxis = GetStableTurnAxis(currentDirection, targetDirection);
            player.uRotation = Quaternion.AngleAxis(remainingAngle, turnAxis) * player.uRotation;
        }

        private static void AdaptWarpSpeedControl(PlayerController controller, VectorLF3 targetDir, double warpControlLimit)
        {
            Player player = controller.player;
            if (!player.warping || VFInput._sailSpeedUp || controller.input0.y < 0f)
                return;

            Vector3 warpDirection = player.uRotation * Vector3.forward;
            float turnAngle = Vector3.Angle(warpDirection, targetDir);
            double turnSeverity = Clamp((turnAngle - 15.0) / 45.0, 0.0, 1.0);
            double targetControl = 1.0 - turnSeverity * turnSeverity * (3.0 - 2.0 * turnSeverity) * (1.0 - MinWarpSpeedControl);
            controller.actionSail.warpSpeedControl = StepWarpSpeedControl(
                controller.actionSail.warpSpeedControl,
                Math.Min(targetControl, warpControlLimit));
        }

        private static VectorLF3 SmoothVelocity(
            VectorLF3 currentVelocity,
            VectorLF3 targetVelocity,
            float     interpolation,
            VectorLF3 turnReference)
        {
            double currentMagnitude = currentVelocity.magnitude;
            double targetMagnitude  = targetVelocity.magnitude;
            if (currentMagnitude < Epsilon && targetMagnitude < Epsilon)
                return VectorLF3.zero;

            Vector3 currentDirection = currentMagnitude >= Epsilon
                ? (Vector3)(currentVelocity / currentMagnitude)
                : (targetMagnitude >= Epsilon ? (Vector3)(targetVelocity / targetMagnitude) : Vector3.forward);
            Vector3 targetDirection = targetMagnitude >= Epsilon
                ? (Vector3)(targetVelocity / targetMagnitude)
                : currentDirection;
            Vector3 direction;
            if (Vector3.Dot(currentDirection, targetDirection) < -0.9999f)
            {
                float angle = Vector3.Angle(currentDirection, targetDirection);
                Vector3 axis = GetStableTurnAxis(currentDirection, (Vector3)turnReference);
                direction = Quaternion.AngleAxis(angle * interpolation, axis) * currentDirection;
            }
            else
            {
                direction = Vector3.Slerp(currentDirection, targetDirection, interpolation);
            }

            double magnitude = currentMagnitude + (targetMagnitude - currentMagnitude) * interpolation;
            return (VectorLF3)(direction.normalized * (float)magnitude);
        }

        private static Vector3 GetStableTurnAxis(Vector3 direction, Vector3 reference)
        {
            Vector3 projectedReference = reference - direction * Vector3.Dot(reference, direction);
            if (projectedReference.sqrMagnitude < 1e-10f)
            {
                projectedReference = Vector3.Cross(direction, Vector3.right);
                if (projectedReference.sqrMagnitude < 1e-10f)
                    projectedReference = Vector3.Cross(direction, Vector3.up);
            }
            return Vector3.Cross(direction, projectedReference).normalized;
        }

        /// <summary>
        /// Keeps <c>PlayerMove_Sail.visual_uvel</c> consistent with the universal velocity we just
        /// wrote.
        /// </summary>
        /// <remarks>
        /// This intentionally does not touch <c>player.uRotation</c>. The game's own
        /// <c>PlayerController.UpdateRotation</c> runs later in the same tick, after the whole action
        /// loop, and recomputes the sailing rotation from <c>visual_uvel</c> anyway, so any rotation
        /// written here would simply be overwritten. The warp heading, which the game does not steer
        /// fast enough on its own, is topped up afterwards in
        /// <see cref="PlayerController_UpdateRotation_Postfix"/>.
        /// </remarks>
        private static void UpdateSailVisualVelocity(Player player, PlayerMove_Sail sail, VectorLF3 newVelocity)
        {
            sail.visual_uvel = newVelocity - GetReferenceFrameVelocity(player);
        }

        private static double Clamp(double value, double min, double max) => value < min ? min : value > max ? max : value;

        // Harmony transpiler: PlayerController_GameTick_Transpiler
        // Target: PlayerController.GameTick
        // Fallback: Return the original instructions if the insertion point cannot be found.
        [HarmonyTranspiler]
        [HarmonyPatch(typeof(PlayerController), nameof(PlayerController.GameTick))]
        private static IEnumerable<CodeInstruction> PlayerController_GameTick_Transpiler(
            IEnumerable<CodeInstruction> instructions,
            ILGenerator                  generator)
        {
            var original = new List<CodeInstruction>(instructions);
            var matcher = new CodeMatcher(original, generator);
            matcher.MatchForward(
                false,
                new CodeMatch(
                    OpCodes.Callvirt,
                    AccessTools.Method(typeof(BuildModel), nameof(BuildModel.EarlyGameTickIgnoreActive)))
            ).Advance(1).InsertAndAdvance(
                new CodeInstruction(OpCodes.Ldarg_0),
                Transpilers.EmitDelegate((PlayerController controller) =>
                {
                    EMovementState movementState = controller.movementStateInFrame;
                    if (movementState is not (EMovementState.Walk or EMovementState.Drift or EMovementState.Fly))
                        return;
                    if (!TryRefreshNavigationTarget(controller.player) || HasArrivedLocally())
                        return;
                    if (movementState == EMovementState.Fly)
                    {
                        // PlayerController.GetInput maps input0.y to forward movement and input1.y to the
                        // vertical thruster, so this is exactly manual "hold forward and climb".
                        controller.input1.y = 1f;
                        controller.input0.y = 1f;
                    }
                    else
                        // input0.z is the jump axis. PlayerMove_Walk turns the first press into a jump and
                        // the next one into SwitchToFly, so holding it lifts off within two ticks.
                        controller.input0.z = 1f;
                })
            );
            return matcher.Finish(original, UXAssist.Logger, nameof(PlayerController_GameTick_Transpiler));

            // Detect arrival while walking or flying.
            static bool HasArrivedLocally()
            {
                if (_targetId != 0 && (_targetType != ESpaceGuideType.Planet || GameMain.localPlanet?.astroId != _targetId))
                    return false;
                StopAutoNavigation();
                return true;
            }
        }

        // Entering a star system, the game builds the planet models of the whole system one planet after another at a
        // fixed two terrain chunks per frame (PlanetModelingManager.ModelingPlanetMain), about 70 frames a planet, and
        // GameData.DetermineLocalPlanet registers no planet of the system as local, so landing is impossible, until
        // all of them are built. At a low frame rate that takes tens of seconds while auto-cruise arrives a few
        // seconds after entering the system, so the target planet is still invisible when the mecha reaches it.
        // While auto-cruise runs, build the target planet first and keep building within a per-frame time budget.
        private const double PlanetModelingFrameBudgetMs = 8.0;
        private static bool _modelingExtraSteps;

        [HarmonyPatch(typeof(PlanetModelingManager), nameof(PlanetModelingManager.ModelingPlanetCoroutine)), HarmonyPrefix]
        private static void ModelingPlanetCoroutinePrefix()
        {
            if (!_enabled || _modelingExtraSteps)
                return;
            PrioritizeTargetPlanetLoading();
        }

        [HarmonyPatch(typeof(PlanetModelingManager), nameof(PlanetModelingManager.ModelingPlanetCoroutine)), HarmonyPostfix]
        private static void ModelingPlanetCoroutinePostfix()
        {
            // Only a planet target is waiting for its models. Cosmic messages and doodads orbit outside the
            // planet queue, so they must not spend the extra modeling budget.
            if (!_enabled || _modelingExtraSteps || _cosmicMessageTarget != null || _doodadTarget != null)
                return;
            _modelingExtraSteps = true;
            try
            {
                long deadline = System.Diagnostics.Stopwatch.GetTimestamp() +
                                (long)(PlanetModelingFrameBudgetMs * System.Diagnostics.Stopwatch.Frequency / 1000.0);
                while (HasPlanetModelingWork() && System.Diagnostics.Stopwatch.GetTimestamp() < deadline)
                {
                    PrioritizeTargetPlanetLoading();
                    PlanetModelingManager.ModelingPlanetCoroutine();
                }
            }
            finally
            {
                _modelingExtraSteps = false;
            }
        }

        private static bool HasPlanetModelingWork()
        {
            if (PlanetModelingManager.currentModelingPlanet != null)
                return true;
            Queue<PlanetData> queue = PlanetModelingManager.modPlanetReqList;
            if (queue == null)
                return false;
            lock (queue)
                return queue.Count > 0;
        }

        // Moves the auto-cruise target planet to the front of the terrain generation queue and, once no planet is
        // being modeled, of the modeling queue. The compute thread and the modeling coroutine take planets from the
        // front of these queues under the same locks.
        private static void PrioritizeTargetPlanetLoading()
        {
            if (_targetType != ESpaceGuideType.Planet || _targetId == 0)
                return;
            PlanetData target = GameMain.galaxy?.PlanetById(_targetId);
            if (target == null || target.loaded)
                return;
            MoveToFront(PlanetModelingManager.genPlanetReqList, target);
            if (PlanetModelingManager.currentModelingPlanet == null)
                MoveToFront(PlanetModelingManager.modPlanetReqList, target);
        }

        private static void MoveToFront(Queue<PlanetData> queue, PlanetData planet)
        {
            if (queue == null)
                return;
            lock (queue)
            {
                if (queue.Count < 2 || queue.Peek() == planet || !queue.Contains(planet))
                    return;
                PlanetData[] waiting = queue.ToArray();
                queue.Clear();
                queue.Enqueue(planet);
                foreach (PlanetData other in waiting)
                {
                    if (other != planet)
                        queue.Enqueue(other);
                }
            }
        }

        [HarmonyPatch(typeof(GameCamera), nameof(GameCamera.FrameLogic)), HarmonyPostfix]
        private static void GameCamera_FrameLogic_Postfix() => global::UXAssist.Functions.UI.CosmicMessageRouteLine.Refresh();

        [HarmonyPatch(typeof(PlayerMove_Sail), nameof(PlayerMove_Sail.GameTick)), HarmonyPostfix]
        // ReSharper disable once InconsistentNaming
        private static void PlayerMoveSailPostfix(PlayerMove_Sail __instance)
        {
            PlayerController controller = __instance.controller;
            Player           player     = __instance.player;
            if (!TryRefreshNavigationTarget(player))
                return;
            bool isSailing = controller.movementStateInFrame == EMovementState.Sail;
            bool enteredSailing = isSailing && !_wasSailing;
            _wasSailing = isSailing;
            if (!isSailing)
                return;
            VectorLF3 playerPos      = player.uPosition;
            VectorLF3 targetVector   = _targetUniversePosition - playerPos;
            double    distance       = targetVector.magnitude;
            if (enteredSailing && targetVector.sqrMagnitude >= Epsilon)
                __instance.sailPoser.targetURotWanted = Quaternion.LookRotation(targetVector);

            // ReSharper disable once SwitchStatementMissingSomeEnumCasesNoDefault
            switch (_targetType)
            {
                case ESpaceGuideType.Star:
                case ESpaceGuideType.Planet:
                    // Stop after reaching a fixed target.
                    if (distance < _targetArriveThresholdRadius)
                    {
                        if (player.warping)
                            player.warpCommand = false;
                        StopAutoNavigation();
                        return;
                    }
                    SailToTarget(controller, distance);
                    break;
                case ESpaceGuideType.CosmicMessage:
                    if (distance <= _targetArriveThresholdRadius)
                    {
                        if (player.warping)
                            player.warpCommand = false;
                        else if (TrySettleAtCosmicMessage(controller))
                            ArriveAtCosmicMessage(CosmicMessageTargetId, distance);
                        return;
                    }
                    SailToTarget(controller, distance);
                    break;
                case ESpaceGuideType.Doodad:
                    if (distance <= _targetArriveThresholdRadius)
                    {
                        if (player.warping)
                            player.warpCommand = false;
                        else if (TrySettleAtCosmicMessage(controller))
                            ArriveAtDoodad(DoodadTargetId, distance);
                        return;
                    }
                    SailToTarget(controller, distance);
                    break;
                case ESpaceGuideType.DFHive:
                case ESpaceGuideType.DFCarrier:
                    FollowMovingTarget(controller, distance);
                    break;
            }
        }
    }

    private readonly struct NavigationTarget(
        int id,
        ESpaceGuideType type,
        VectorLF3 position,
        VectorLF3 velocity,
        double arrivalRadius)
    {
        public int             Id            { get; } = id;
        public ESpaceGuideType Type          { get; } = type;
        public VectorLF3       Position      { get; } = position;
        public VectorLF3       Velocity      { get; } = velocity;
        public double          ArrivalRadius { get; } = arrivalRadius;
    }

    private readonly struct Obstacle(VectorLF3 position, double radius, double safetyMargin)
    {
        public VectorLF3 Position   { get; } = position;
        public double    PathRadius { get; } = radius + safetyMargin;
        public bool      HasSurface { get; } = radius > 0.0;
    }

    #endregion
}
