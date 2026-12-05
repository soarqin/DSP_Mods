using System;
using UnityEngine;
using UXAssist.Common;
using UXAssist.UI;
using Util = UXAssist.UI.Util;

namespace UXAssist.Functions.UI;

internal static class AutoCruiseUI
{
    public static MyCheckButton ToggleAutoCruise;
    private static CosmicMessageCruisePicker _cosmicMessagePicker;
    private static bool _cosmicMessagePickerUnavailable;
    private static DoodadCruisePicker _doodadPicker;
    private static bool _doodadPickerUnavailable;

    internal static void Uninit()
    {
        _cosmicMessagePickerUnavailable = true;
        if (Patches.PlayerPatch.ShowCosmicMessagePicker != null)
            Patches.PlayerPatch.ShowCosmicMessagePicker.SettingChanged -= OnCosmicMessagePickerSettingChanged;
        if (Patches.PlayerPatch.ShowDoodadPicker != null)
            Patches.PlayerPatch.ShowDoodadPicker.SettingChanged -= OnCosmicMessagePickerSettingChanged;
        _cosmicMessagePicker?.Destroy();
        _cosmicMessagePicker = null;
        _doodadPicker?.Destroy();
        _doodadPicker = null;
        CosmicMessageRouteLine.Clear();
    }

    internal static void OnInputUpdate()
    {
        _cosmicMessagePicker?.HandleInput();
        _doodadPicker?.HandleInput();
    }

    public static void OnUpdate()
    {
        if (Time.frameCount % 30 == 0)
        {
            UpdateToggleAutoCruiseCheckButtonVisiblility();
        }
    }

    public static void InitToggleAutoCruiseCheckButton()
    {
        var lowGroup = GameObject.Find("UI Root/Overlay Canvas/In Game/Low Group");
        ToggleAutoCruise = MyCheckButton.CreateCheckButton(0, 0, lowGroup.GetComponent<RectTransform>(), Patches.PlayerPatch.AutoNavigation.IsActive).WithSize(160f, 40f);
        var rectTrans = ToggleAutoCruise.rectTrans;
        rectTrans.anchorMax = new Vector2(0.5f, 0f);
        rectTrans.anchorMin = new Vector2(0.5f, 0f);
        rectTrans.pivot = new Vector2(0f, 0f);
        rectTrans.anchoredPosition3D = new Vector3(-80f, 185f, 0f);
        rectTrans.localScale = new Vector3(1f, 1f, 1f);

        Patches.PlayerPatch.ShowCosmicMessagePicker.SettingChanged += OnCosmicMessagePickerSettingChanged;
        Patches.PlayerPatch.ShowDoodadPicker.SettingChanged += OnCosmicMessagePickerSettingChanged;
        UpdateToggleAutoCruiseCheckButtonVisiblility();
        ToggleAutoCruise.OnChecked += Patches.PlayerPatch.AutoNavigation.Toggle;
        ToggleAutoCruise.OnChecked += UpdateToggleAutoCruiseCheckButtonVisiblility;
    }

    public static void UpdateToggleAutoCruiseCheckButtonVisiblility()
    {
        var hasCosmicGuide = Patches.PlayerPatch.AutoNavigation.HasCosmicMessageGuide;
        var hasDoodadGuide = Patches.PlayerPatch.AutoNavigation.HasDoodadGuide;
        if (!hasCosmicGuide && !hasDoodadGuide) CosmicMessageRouteLine.Clear();
        if (ToggleAutoCruise == null) return;
        var active = Patches.PlayerPatch.AutoCruiseEnabled.Value
                     && (hasCosmicGuide || hasDoodadGuide || Patches.PlayerPatch.AutoNavigation.HasNavigationTarget());
        // MyCheckButton.Checked only refreshes the colours; the label lives on the OnChecked
        // handlers. Auto-cruise can also be toggled by its shortcut or stopped automatically on
        // arrival, so the label has to be refreshed here as well or it goes stale.
        ToggleAutoCruise.Checked = Patches.PlayerPatch.AutoNavigation.IsActive;
        UpdateToggleAutoCruiseLabel();
        ToggleAutoCruise.gameObject.SetActive(active);
        UpdateCosmicMessagePicker();
        UpdateDoodadPicker();
    }

    private static void OnCosmicMessagePickerSettingChanged(object sender, EventArgs args) => UpdateCosmicMessagePicker();

    private static void UpdateCosmicMessagePicker()
    {
        if (Patches.PlayerPatch.ShowCosmicMessagePicker?.Value != true || DSPGame.IsMenuDemo || !GameMain.isRunning || GameMain.mainPlayer == null)
        {
            _cosmicMessagePicker?.Hide();
            return;
        }
        if (_cosmicMessagePickerUnavailable) return;
        var uiGame = UIRoot.instance?.uiGame;
        if (uiGame == null || !uiGame.lowGroup) return;
        try
        {
            _cosmicMessagePicker ??= CosmicMessageCruisePicker.Create(uiGame);
            _cosmicMessagePicker?.Refresh();
        }
        catch (Exception e)
        {
            _cosmicMessagePickerUnavailable = true;
            _cosmicMessagePicker?.Destroy();
            _cosmicMessagePicker = null;
            UXAssist.Logger.LogWarning($"Could not create the cosmic-message cruise picker: {e}");
        }
    }

    private static void UpdateDoodadPicker()
    {
        if (Patches.PlayerPatch.ShowDoodadPicker?.Value != true || DSPGame.IsMenuDemo || !GameMain.isRunning || GameMain.mainPlayer == null)
        {
            _doodadPicker?.Hide();
            return;
        }
        if (_doodadPickerUnavailable) return;
        var uiGame = UIRoot.instance?.uiGame;
        if (uiGame == null || !uiGame.lowGroup) return;
        try
        {
            _doodadPicker ??= DoodadCruisePicker.Create(uiGame);
            _doodadPicker?.Refresh();
        }
        catch (Exception e)
        {
            _doodadPickerUnavailable = true;
            _doodadPicker?.Destroy();
            _doodadPicker = null;
            UXAssist.Logger.LogWarning($"Could not create the doodad cruise picker: {e}");
        }
    }

    private static void UpdateToggleAutoCruiseLabel()
    {
        if (ToggleAutoCruise == null) return;
        var labelKey = ToggleAutoCruise.Checked
            ? I18NKeys.DisableAutoCruise
            : I18NKeys.EnableAutoCruise;
        ToggleAutoCruise.SetLabelText($"{labelKey.Translate()} [{Patches.PlayerPatch.AutoNavigation.ShortcutText}]");
        ToggleAutoCruise.WithSize(Mathf.Max(160f, Util.GetPreferredWidth(ToggleAutoCruise.labelText) + 20f), 40f);
    }
}
