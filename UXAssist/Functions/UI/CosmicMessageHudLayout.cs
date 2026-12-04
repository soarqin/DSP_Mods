using System;
using UnityEngine;

namespace UXAssist.Functions.UI;

internal static class CosmicMessageHudLayout
{
    internal const float Margin = 8f;
    internal const float ButtonHeight = 30f;
    private const float Bottom = 6f;
    private const float MinimumSlotWidth = 160f;
    // Resting 29642 HUD extents: centered menu backgrounds and the right-side game menu's painted background.
    private const float CenterReserve = 380f;
    private const float RightReserve = 228f;

    internal static Rect GetSlot(Rect viewport, Rect build, Rect sail, Rect gameMenu)
    {
        float bottom = viewport.yMin + Bottom;
        float left = viewport.center.x + CenterReserve + Margin;
        float right = viewport.xMax - RightReserve - Margin;
        float hudTop = bottom;
        if (IntersectsBottom(build, bottom))
        {
            left = Math.Max(left, build.xMax + Margin);
            hudTop = Math.Max(hudTop, build.yMax);
        }
        if (IntersectsBottom(sail, bottom))
        {
            left = Math.Max(left, sail.xMax + Margin);
            hudTop = Math.Max(hudTop, sail.yMax);
        }
        if (IntersectsBottom(gameMenu, bottom)) right = Math.Min(right, gameMenu.xMin - Margin);

        // At narrow aspect ratios, rise just above the centered HUD instead of covering its controls.
        if (right - left < MinimumSlotWidth)
        {
            left = viewport.xMin + Margin;
            bottom = Math.Max(bottom, hudTop + Margin);
            if (right - left < MinimumSlotWidth)
            {
                right = viewport.xMax - Margin;
                if (IntersectsBottom(gameMenu, viewport.yMin + Bottom))
                    bottom = Math.Max(bottom, gameMenu.yMax + Margin);
            }
        }
        return new Rect(left, bottom, Math.Max(0f, right - left), ButtonHeight);
    }

    internal static Rect CombinedBounds(Rect first, Rect second)
    {
        if (first.width <= 0f) return second;
        if (second.width <= 0f) return first;
        return Rect.MinMaxRect(Math.Min(first.xMin, second.xMin), Math.Min(first.yMin, second.yMin),
            Math.Max(first.xMax, second.xMax), Math.Max(first.yMax, second.yMax));
    }

    internal static Rect PlaceButton(Rect viewport, Rect slot, float preferredWidth)
    {
        float width = Math.Min(slot.width, preferredWidth);
        // The screenshot marks the space immediately to the right of the centered HUD, not the far-right edge.
        float left = slot.yMin == viewport.yMin + Bottom ? slot.xMin : slot.xMax - width;
        return new Rect(left, slot.yMin, width, ButtonHeight);
    }

    private static bool IntersectsBottom(Rect area, float bottom) =>
        area.width > 0f && area.yMax > bottom && area.yMin < bottom + ButtonHeight;
}
