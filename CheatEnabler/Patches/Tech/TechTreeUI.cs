using UnityEngine;
using UIUtil = UXAssist.UI.Util;

namespace CheatEnabler.Patches.Tech;

/// <summary>Owns the cloned native help button, including its lifetime and localized tooltip.</summary>
internal static class TechTreeUI
{
    private static UITechTree _window;
    private static UIButton _helpButton;

    public static void OnTechTreeOpened(UITechTree window)
    {
        if (window == null) return;
        if (_window != window) Reset();
        _window = window;
        if (_helpButton != null) return;

        Transform source = UIRoot.instance?.galaxySelect?.sandboxToggle?.transform.parent?.Find("tip-button");
        if (source == null) return;

        GameObject clone = Object.Instantiate(source.gameObject, window.transform, false);
        clone.name = "TechTweaks-HelpButton";
        _helpButton = clone.GetComponent<UIButton>();
        if (_helpButton == null)
        {
            Object.Destroy(clone);
            return;
        }

        // Reset cloned runtime state while retaining the native tooltip prefab and timing.
        UIButton.TipSettings tipSettings = _helpButton.tips;
        _helpButton.button?.onClick.RemoveAllListeners();
        UIUtil.ResetButton(_helpButton);
        _helpButton.tips = tipSettings;
        _helpButton.tips.topLevel = true;
        _helpButton.tips.corner = 6;
        _helpButton.tips.offset = new Vector2(8f, 0f);
        // Let the native tooltip translate both keys and size itself to the longest line.
        _helpButton.tips.width = 0;
        _helpButton.tips.tipTitle = Localization.TechModifierQuickReferenceTitle;
        _helpButton.tips.tipText = Localization.TechModifierQuickReference;

        var rect = (RectTransform)clone.transform;
        // The native bottom bar reserves 100 UI units; center the compact tip in that strip.
        UIUtil.NormalizeRectWithBottomLeft(rect, 24f, 50f);
        rect.pivot = new Vector2(0f, 0.5f);

        rect.localScale = Vector3.one;
        clone.SetActive(true);
    }

    public static void RefreshText()
    {
        if (_helpButton != null) _helpButton.UpdateTip();
    }

    public static void Reset()
    {
        if (_helpButton != null)
        {
            _helpButton.gameObject.SetActive(false);
            Object.Destroy(_helpButton.gameObject);
        }

        _window = null;
        _helpButton = null;
    }
}
