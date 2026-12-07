using System;
using UnityEngine;

namespace UXAssist.Functions.UI;

internal static class CosmicMessageHudLayout
{
    internal const float Margin = 8f;
    internal const float ButtonHeight = 30f;
    internal const float ColumnGap = 8f;
    // Preferred width of one selector column. Narrower bands fall back to half the band.
    private const float ColumnWidth = 240f;
    private const float Bottom = 6f;
    private const float MinimumSlotWidth = 160f;
    // Resting 29642 HUD extents: centered menu backgrounds and the right-side game menu's painted background.
    private const float CenterReserve = 380f;
    private const float RightReserve = 228f;

    /// <summary>
    /// Returns the band the selectors may use. The lower-right band is raised when it is narrower than
    /// <paramref name="count"/> side-by-side columns, so two selectors keep a usable width each.
    /// With more than one caller, each receives its own column inside that band.
    /// </summary>
    internal static Rect GetSlot(Rect viewport, Rect build, Rect sail, Rect gameMenu, int index = 0, int count = 1)
    {
        int columns = Math.Max(1, count);
        float required = MinimumSlotWidth * columns + ColumnGap * (columns - 1);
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
        if (right - left < required)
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
        var band = new Rect(left, bottom, Math.Max(0f, right - left), ButtonHeight);
        if (columns == 1) return band;

        // Both selectors share the band. Keep them adjacent inside a block that follows the same
        // resting (left) and raised (right) edge as a single selector, so they never cover each other.
        float block = Math.Min(band.width, ColumnWidth * columns + ColumnGap * (columns - 1));
        float column = Math.Max(0f, (block - ColumnGap * (columns - 1)) / columns);
        float blockLeft = IsRaised(band, viewport) ? band.xMax - block : band.xMin;
        return new Rect(blockLeft + index * (column + ColumnGap), band.yMin, column, ButtonHeight);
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
        float left = IsRaised(slot, viewport) ? slot.xMax - width : slot.xMin;
        return new Rect(left, slot.yMin, width, ButtonHeight);
    }

    private static bool IsRaised(Rect slot, Rect viewport) => slot.yMin != viewport.yMin + Bottom;

    private static bool IntersectsBottom(Rect area, float bottom) =>
        area.width > 0f && area.yMax > bottom && area.yMin < bottom + ButtonHeight;
}
