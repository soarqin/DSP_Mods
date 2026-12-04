using System;
using System.Collections.Generic;
using System.Reflection.Emit;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine.UI;
using UXAssist.Common;
using UXAssist.Common.GameConstants;
using UXAssist.Common.ModFeatures;
using UXAssist.Common.Patching;

namespace UniverseGenTweaks;

[ModFeature("UniverseGenEpicDifficulty", Order = 11)]
public static class EpicDifficulty
{
    public static ConfigEntry<bool> Enabled;
    public static ConfigEntry<float> ResourceMultiplier;
    public static ConfigEntry<float> OilMultiplier;
    private static Harmony _harmony;

    private static readonly float[] ResourceMultipliers = new[] { 0.0001f, 0.0005f, 0.001f, 0.005f, 0.01f, 0.02f, 0.03f, 0.04f, 0.05f };
    private static readonly float[] OilMultipliers = new[] { 0.1f, 0.2f, 0.3f, 0.4f, 0.5f, 0.6f, 0.7f, 0.8f, 0.9f, 1f };

    public static void Init()
    {
        Enabled.SettingChanged += (_, _) => Enable(Enabled.Value);
        Enable(Enabled.Value);
    }

    public static void Uninit()
    {
        Enable(false);
    }

    private static void Enable(bool on)
    {
        if (on)
        {
            _harmony ??= Harmony.CreateAndPatchAll(typeof(EpicDifficulty));
            return;
        }
        _harmony?.UnpatchSelf();
        _harmony = null;
    }

    public static float IndexToResourceMultiplier(int index)
    {
        return ResourceMultipliers[index < 0 ? 0 : index >= ResourceMultipliers.Length ? ResourceMultipliers.Length - 1 : index];
    }

    public static int ResourceMultiplierToIndex(float mult)
    {
        for (var i = ResourceMultipliers.Length - 1; i > 0; i--)
        {
            if (ResourceMultipliers[i] <= mult) return i;
        }
        return 0;
    }

    public static int ResourceMultipliersCount()
    {
        return ResourceMultipliers.Length;
    }

    public static float IndexToOilMultiplier(int index)
    {
        return OilMultipliers[index < 0 ? 0 : index >= OilMultipliers.Length ? OilMultipliers.Length - 1 : index];
    }

    public static int OilMultiplierToIndex(float mult)
    {
        for (var i = OilMultipliers.Length - 1; i > 0; i--)
        {
            if (OilMultipliers[i] <= mult) return i;
        }
        return 0;
    }

    public static int OilMultipliersCount()
    {
        return OilMultipliers.Length;
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(UIGalaxySelect), nameof(UIGalaxySelect._OnInit))]
    private static void PatchGalaxyUI_OnInit(UIGalaxySelect __instance)
    {
        __instance.resourceMultiplierSlider.maxValue = UniverseGenConstants.ResourceMultiplierSliderMax;
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(UIGalaxySelect), nameof(UIGalaxySelect.OnResourceMultiplierValueChange))]
    private static bool UIGalaxySelect_OnResourceMultiplierValueChange_Prefix(UIGalaxySelect __instance)
    {
        var value = __instance.resourceMultiplierSlider.value;
        __instance.gameDesc.resourceMultiplier = value switch
        {
            < 0.5f => ResourceMultiplier.Value,
            < 1.5f => 0.1f,
            < 2.5f => 0.3f,
            < 3.5f => 0.5f,
            < 4.5f => 0.8f,
            < 5.5f => 1f,
            < 6.5f => 1.5f,
            < 7.5f => 2f,
            < 8.5f => 3f,
            < 9.5f => 5f,
            < 10.5f => 8f,
            _ => 100f
        };
        __instance.UpdateParametersUIDisplay();
        return false;
    }

    // Harmony transpiler: UIGalaxySelect_UpdateParametersUIDisplay_Transpiler
    // Target: UIGalaxySelect.UpdateParametersUIDisplay
    // Fallback: TranspilerGuard returns the original instructions if there is no slider setter.
    [HarmonyTranspiler]
    [HarmonyPatch(typeof(UIGalaxySelect), nameof(UIGalaxySelect.UpdateParametersUIDisplay))]
    private static IEnumerable<CodeInstruction> UIGalaxySelect_UpdateParametersUIDisplay_Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        var sliderField = AccessTools.Field(typeof(UIGalaxySelect), nameof(UIGalaxySelect.resourceMultiplierSlider));
        var sliderSetter = AccessTools.PropertySetter(typeof(Slider), nameof(Slider.value));
        var setEpicSliderValue = AccessTools.Method(typeof(EpicDifficulty), nameof(SetEpicSliderValue));
        var matcher = new CodeMatcher(instructions)
            .MatchForward(false,
                new CodeMatch(OpCodes.Ldfld, sliderField),
                new CodeMatch(ci => ci.opcode == OpCodes.Ldc_R4),
                new CodeMatch(ci => ci.Calls(sliderSetter)));
        if (matcher.IsInvalid)
            return matcher.Finish(instructions, UniverseGenTweaks.Logger, nameof(UIGalaxySelect_UpdateParametersUIDisplay_Transpiler));

        matcher.Repeat(m =>
        {
            m.Advance(2).SetAndAdvance(OpCodes.Ldarg_0, null)
                .InsertAndAdvance(new CodeInstruction(OpCodes.Call, setEpicSliderValue));
        });
        return matcher.InstructionEnumeration();
    }

    private const float EpicResourceThreshold = 0.09f;

    private static void SetEpicSliderValue(Slider slider, float vanillaValue, UIGalaxySelect window)
    {
        // Refreshing the display must not apply the slider's value back to the game settings.
        slider.SetValueWithoutNotify(window.gameDesc.resourceMultiplier < EpicResourceThreshold ? 0f : vanillaValue + 1f);
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(UIGalaxySelect), nameof(UIGalaxySelect.UpdateParametersUIDisplay))]
    private static void UIGalaxySelect_UpdateParametersUIDisplay_Postfix(UIGalaxySelect __instance)
    {
        var epic = __instance.gameDesc.resourceMultiplier < EpicResourceThreshold;
        if (epic)
            __instance.resourceMultiplierText.text = Localization.Micro.Translate();
        if (__instance.difficultTipGroup.activeSelf)
            __instance.difficultTipGroup.transform.Find("difficult-tip-text").GetComponent<Text>().text =
                (epic ? Localization.EpicDifficultyLabel : Localization.VeryHard).Translate();
    }

    [HarmonyTranspiler]
    [HarmonyPatch(typeof(GameDesc), nameof(GameDesc.oilAmountMultiplier), MethodType.Getter)]
    private static IEnumerable<CodeInstruction> GameDesc_get_oilAmountMultiplier_Transpiler(IEnumerable<CodeInstruction> instructions, ILGenerator generator)
    {
        var matcher = new CodeMatcher(instructions, generator);
        if (Math.Abs(OilMultiplier.Value - 1f) > 0.00001f)
        {
            var label1 = generator.DefineLabel();
            matcher.Start().InsertAndAdvance(
                new CodeInstruction(OpCodes.Ldarg_0),
                new CodeInstruction(OpCodes.Ldfld, AccessTools.Field(typeof(GameDesc), nameof(GameDesc.resourceMultiplier))),
                new CodeInstruction(OpCodes.Ldc_R4, UniverseGenConstants.OilMultiplierThreshold),
                new CodeInstruction(OpCodes.Ble_S, label1)
            ).End().Advance(1).Insert(
                new CodeInstruction(OpCodes.Ldc_R4, UniverseGenConstants.OilMultiplierBase * OilMultiplier.Value).WithLabels(label1),
                new CodeInstruction(OpCodes.Ret)
            );
        }
        return matcher.InstructionEnumeration();
    }

}
