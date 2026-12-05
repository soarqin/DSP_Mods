using System;
using UnityEngine;
using AutoNavigation = UXAssist.Patches.PlayerPatch.AutoNavigation;

namespace UXAssist.Functions.UI;

internal static class CosmicMessageRouteLine
{
    // Match PlayerControlGizmo's layer and scale for its native starmap guide.
    private const int StarmapLayer = 20;
    private const double StarmapScale = 0.00025;
    private static LineGizmo _line;
    private static bool _failed;
    private static long _loggedKey;
    private static int _openedFrame;

    internal static void Refresh()
    {
        if (_failed) return;
        if (!AutoNavigation.HasCosmicMessageGuide && !AutoNavigation.HasDoodadGuide)
        {
            Clear();
            _loggedKey = 0;
            return;
        }
        try
        {
            var uiGame = UIRoot.instance?.uiGame;
            var player = GameMain.mainPlayer;
            var data = GameMain.data;
            if (uiGame == null || uiGame.hideAllUI0 || uiGame.hideAllUI1 || DSPGame.IsCombatCutscene
                || GameMain.inOtherScene || player == null || !player.isAlive || data == null
                || !TryGetGuide(out var id, out var target, out var isDoodad))
            {
                Clear();
                _loggedKey = 0;
                return;
            }

            var starmap = uiGame.starmap;
            if (starmap != null && starmap.active && starmap.screenCameraController != null)
            {
                var origin = starmap.viewTargetUPos;
                var cameraPosition = starmap.screenCameraController.transform.position;
                Draw(id, isDoodad, StarmapLayer, Map((player.uPosition - origin) * StarmapScale, cameraPosition, 100.0),
                    Map((target - origin) * StarmapScale, cameraPosition, 100.0), 0.01f);
                return;
            }

            var camera = GameCamera.main;
            if (!camera || VFInput.inFullscreenGUI)
            {
                Clear();
                return;
            }

            // PlayerControlGizmo anchors its flight guide at the mecha, not at a viewport point.
            var relativeTarget = Maths.QInvRotateLF(data.relativeRot, target - data.relativePos);
            var end = Map(relativeTarget, camera.transform.position, 10000.0);
            Draw(id, isDoodad, 0, player.position, end, 0.6f);
        }
        catch (Exception e)
        {
            Clear();
            _failed = true;
            UXAssist.Logger.LogWarning($"Could not draw the cruise navigation line: {e}");
        }
    }

    private static Vector3 Map(VectorLF3 point, Vector3 camera, double mappingDistance)
    {
        UniverseSimulator.VirtualMapping(point.x, point.y, point.z, camera, out var result, out _, mappingDistance);
        return result;
    }

    private static bool TryGetGuide(out int id, out VectorLF3 target, out bool isDoodad)
    {
        isDoodad = false;
        if (AutoNavigation.TryGetCosmicMessageGuide(out id, out target)) return true;
        isDoodad = true;
        return AutoNavigation.TryGetDoodadGuide(out id, out target);
    }

    private static void Draw(int id, bool isDoodad, int layer, Vector3 start, Vector3 end, float width)
    {
        if ((end - start).sqrMagnitude < 1e-10f) { Clear(); return; }
        if (_line && _line.gameObject.layer != layer) Clear();
        if (!_line)
        {
            _line = LineGizmo.Create(1, start, end);
            _line.gameObject.layer = layer;
            _line.autoRefresh = false;
            _line.spherical = false;
            _line.tiling = true;
            _line.width = width;
            _line.multiplier = 1.5f;
            _line.alphaMultiplier = 0.3f;
            _line.color = Configs.builtin.gizmoColors[4];
            _openedFrame = Time.frameCount;
            _line.Open();
        }
        _line.startPoint = start;
        _line.endPoint = end;
        // Start initializes the pooled line's material; don't call ManualRefresh during its first frame.
        if (Time.frameCount != _openedFrame) _line.ManualRefresh();
        var key = ((long)(isDoodad ? 1 : 0) << 32) | (uint)id;
        if (_loggedKey == key) return;
        _loggedKey = key;
        UXAssist.Logger.LogInfo(isDoodad
            ? $"Auto-cruise: drawing guide for doodad #{id}."
            : $"Auto-cruise: drawing guide for cosmic message #{id}.");
    }

    internal static void Clear()
    {
        if (_line)
        {
            _line.gameObject.layer = 0;
            _line.Close();
        }
        _line = null;
    }
}
