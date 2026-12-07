using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UXAssist.Common;
using AutoNavigation = UXAssist.Patches.PlayerPatch.AutoNavigation;
using Util = UXAssist.UI.Util;

namespace UXAssist.Functions.UI;

internal sealed class CosmicMessageCruisePicker
{
    private readonly UIComboBox _combo;
    private readonly CosmicMessageProto[] _coordinates;
    private readonly Text _rowText;
    private readonly string[] _bodyNames;
    private readonly RectTransform _buildHud;
    private readonly RectTransform _buildToolbar;
    private readonly RectTransform _sailHud;
    private readonly RectTransform _gameMenuHud;
    private readonly RectTransform _gameMenuDetails;
    private readonly Vector3[] _hudCorners = new Vector3[4];
    private string _caption;
    private string _displayCaption;
    private float _captionWidthLimit;
    private float _captionWidth;
    private float _popupWidth;

    private CosmicMessageCruisePicker(UIComboBox combo, CosmicMessageProto[] coordinates, Text rowText, UIGame uiGame)
    {
        _combo = combo;
        _coordinates = coordinates;
        _rowText = rowText;
        _bodyNames = new string[coordinates.Length];
        _buildHud = uiGame.functionPanel?.bgTrans;
        _buildToolbar = uiGame.buildMenu?.transform.Find("main-group") as RectTransform;
        _sailHud = uiGame.sailPanel?.transform.Find("bg") as RectTransform;
        _gameMenuHud = uiGame.gameMenu?.transform.Find("trsl-bg") as RectTransform;
        _gameMenuDetails = uiGame.gameMenu?.detailFuncGroup;
    }

    internal static CosmicMessageCruisePicker Create(UIGame uiGame)
    {
        var coordinates = CosmicMessageCruise.GetCoordinates(LDB.cosmicMessages?.dataArray);
        if (coordinates.Length == 0) return null;
        var combo = UnityEngine.Object.Instantiate(UIRoot.instance.optionWindow.resolutionComp, uiGame.lowGroup, false);
        try
        {
            combo.gameObject.name = "uxassist-cosmic-message-cruise";
            combo.gameObject.SetActive(false);
            foreach (var button in combo.GetComponentsInChildren<UIButton>(true)) Util.ResetButton(button);
            foreach (var localizer in combo.GetComponentsInChildren<Localizer>(true))
                UnityEngine.Object.DestroyImmediate(localizer);
            // Remove cloned resolution rows, but keep the template and its native item-click binding.
            for (var i = combo.m_DropDownContent.childCount - 1; i >= 0; i--)
            {
                var button = combo.m_DropDownContent.GetChild(i).GetComponent<Button>();
                if (!button || button == combo.m_ListItemRes) continue;
                button.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(button.gameObject);
            }
            combo.Items = new List<string>(coordinates.Length);
            combo.ItemsData = new List<int>();
            combo.onSubmit = new UIComboBox.SubmitEvent();
            combo.onItemIndexChange = new UIComboBox.ChangeEvent();
            combo.CanInput = combo.DoubleClickChange = combo.InitItemIndexSelf = false;
            combo.autoWidth = combo.parentSibling = combo.mouseWheelScroll = false;
            combo.translated = combo.mainButtonTextEllipsis = true;
            combo.itemIndex = -1;
            combo.DropDownCount = 8;
            combo.m_DropDownContent.anchoredPosition = Vector2.zero;
            combo.m_EmptyItemRes.gameObject.SetActive(false);
            combo.m_SelectionBG.gameObject.SetActive(false);
            combo.m_Scrollbar.gameObject.SetActive(false);

            var rect = (RectTransform)combo.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(1f, 0f);
            rect.pivot = new Vector2(1f, 0f);
            rect.localScale = Vector3.one;
            var popup = combo.m_DropDownList;
            popup.anchorMin = popup.anchorMax = new Vector2(0f, 1f);
            popup.pivot = Vector2.zero;
            popup.anchoredPosition = new Vector2(0f, 4f);
            var background = popup.Find("Background")?.GetComponent<Image>();
            if (background != null) background.raycastTarget = true;
            if (!popup.GetComponent<UIScrollZone>()) popup.gameObject.AddComponent<UIScrollZone>();

            SetupCaption(combo.m_Text);
            var rowText = combo.m_ListItemRes.GetComponentInChildren<Text>(true);
            ConfigureRowLabel(rowText);
            var picker = new CosmicMessageCruisePicker(combo, coordinates, rowText, uiGame);
            picker.RefreshRows();
            picker.Close();
            combo.onSubmit.AddListener(picker.Select);
            return picker;
        }
        catch
        {
            UnityEngine.Object.Destroy(combo.gameObject);
            throw;
        }
    }

    private static void SetupCaption(Text text)
    {
        text.alignment = TextAnchor.MiddleLeft;
        text.fontSize = 14;
        text.resizeTextForBestFit = false;
        Util.NormalizeRectWithMargin(text, 2f, 8f, 2f, 30f);
    }

    private static void ConfigureRowLabel(Text text)
    {
        // The native label is taller than its button. Do not inset it: a 16-unit label with
        // vertical truncation can drop the first line entirely, leaving a clickable blank row.
        // The popup's native viewport still clips scrolled rows.
        text.alignment = TextAnchor.MiddleLeft;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.truncateWithEllipsis = false;
    }

    private static float MeasureRows(List<string> rows, Text text)
    {
        var oldText = text.text;
        float width = 310f;
        foreach (var row in rows)
        {
            text.text = row;
            width = Mathf.Max(width, Util.GetPreferredWidth(text) + 32f);
        }
        text.text = oldText;
        return width;
    }

    private void RefreshRows()
    {
        var manager = GameMain.gameScenario?.doodadManager;
        var messages = manager != null && ReferenceEquals(manager.gameData, GameMain.data) ? manager.messages : null;
        var rows = _combo.Items;
        bool changed = false;
        for (int i = 0; i < _coordinates.Length; i++)
        {
            var coordinate = _coordinates[i];
            var key = CosmicMessageCruise.GetBodyNameKey(coordinate.ID, messages);
            var bodyName = key?.Translate();
            if (i < rows.Count && _bodyNames[i] == bodyName) continue;

            _bodyNames[i] = bodyName;
            var label = CosmicMessageCruise.FormatCoordinates(coordinate, bodyName);
            if (i < rows.Count) rows[i] = label;
            else rows.Add(label);
            changed = true;
        }
        if (!changed) return;
        _popupWidth = MeasureRows(rows, _rowText);
    }

    internal void Refresh(int index = 0, int count = 1)
    {
        var rect = (RectTransform)_combo.transform;
        var parent = (RectTransform)rect.parent;
        var viewport = parent.rect;
        var build = CosmicMessageHudLayout.CombinedBounds(GetHudRect(_buildHud, parent), GetHudRect(_buildToolbar, parent));
        var gameMenu = CosmicMessageHudLayout.CombinedBounds(GetHudRect(_gameMenuHud, parent), GetHudRect(_gameMenuDetails, parent));
        var slot = CosmicMessageHudLayout.GetSlot(viewport, build, GetHudRect(_sailHud, parent), gameMenu, index, count);
        if (slot.width <= 0f)
        {
            Hide();
            return;
        }
        RefreshRows();
        SyncSelection(slot.width);
        var button = CosmicMessageHudLayout.PlaceButton(viewport, slot, _captionWidth);
        rect.anchoredPosition3D = new Vector3(button.xMax - viewport.xMax, button.yMin - viewport.yMin, 0f);
        rect.sizeDelta = new Vector2(button.width, button.height);
        var popup = _combo.m_DropDownList;
        var width = Mathf.Max(0f, Mathf.Min(_popupWidth, viewport.width - CosmicMessageHudLayout.Margin * 2f));
        var popupLeft = Mathf.Max(viewport.xMin + CosmicMessageHudLayout.Margin, button.xMax - width);
        popup.anchoredPosition = new Vector2(popupLeft - button.xMin, 4f);
        popup.sizeDelta = new Vector2(width, popup.sizeDelta.y);
        _combo.gameObject.SetActive(true);
    }

    private Rect GetHudRect(RectTransform panel, RectTransform parent)
    {
        if (!panel || !panel.gameObject.activeInHierarchy) return default;
        panel.GetWorldCorners(_hudCorners);
        var first = parent.InverseTransformPoint(_hudCorners[0]);
        Vector2 min = first, max = first;
        for (int i = 1; i < _hudCorners.Length; i++)
        {
            var point = parent.InverseTransformPoint(_hudCorners[i]);
            min = Vector2.Min(min, point);
            max = Vector2.Max(max, point);
        }
        return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
    }

    private void SyncSelection(float availableWidth)
    {
        var index = -1;
        string compactCaption = null;
        var caption = I18NKeys.CosmicMessageCruisePicker.Translate();
        if (AutoNavigation.TryGetCosmicMessageGuide(out var targetId, out var targetPosition))
        {
            for (var i = 0; i < _coordinates.Length; i++)
                if (_coordinates[i].ID == targetId)
                {
                    index = i;
                    break;
                }
            var distance = (targetPosition - GameMain.mainPlayer.uPosition).magnitude;
            var remaining = CosmicMessageCruise.FormatRemainingDistance(distance,
                I18NKeys.CosmicMessageCruiseLy.Translate(), I18NKeys.CosmicMessageCruiseAu.Translate(),
                I18NKeys.CosmicMessageCruiseMetres.Translate());
            var progressKey = AutoNavigation.CosmicMessageTargetId == targetId
                ? I18NKeys.CosmicMessageCruiseProgress : I18NKeys.CosmicMessageCruiseManualProgress;
            var title = CosmicMessageCruise.FormatTarget(targetId, index >= 0 ? _bodyNames[index] : null);
            caption = string.Format(progressKey.Translate(), title, remaining);
            compactCaption = $"{CosmicMessageCruise.FormatNumber(targetId)} · {remaining}";
        }
        if (_combo.itemIndex != index) _combo.itemIndex = index;
        var text = _combo.m_Text;
        if (_caption != caption || _captionWidthLimit != availableWidth)
        {
            _caption = caption;
            _captionWidthLimit = availableWidth;
            text.text = caption;
            _captionWidth = Mathf.Max(156f, Util.GetPreferredWidth(text) + 42f);
            // On small HUDs keep the number and distance visible; the open list still shows the body and XYZ.
            if (_captionWidth > availableWidth && compactCaption != null)
            {
                text.text = compactCaption;
                _captionWidth = Mathf.Max(156f, Util.GetPreferredWidth(text) + 42f);
            }
            _displayCaption = text.text;
        }
        if (_combo.m_Input.text != _displayCaption) _combo.m_Input.SetTextWithoutNotify(_displayCaption);
        text.text = _displayCaption;
    }

    private void Select(string _)
    {
        var index = _combo.itemIndex;
        Close();
        if ((uint)index < (uint)_coordinates.Length) AutoNavigation.CruiseToCosmicMessage(_coordinates[index]);
        SyncSelection(_captionWidthLimit);
    }

    internal void HandleInput()
    {
        if (!_combo || !_combo.isActiveAndEnabled || !_combo.isDroppedDown || !VFInput.escape) return;
        Close();
        VFInput.UseEscape();
    }

    private void Close()
    {
        _combo.isDroppedDown = false;
        _combo.m_DropDownList.gameObject.SetActive(false);
    }

    internal void Hide()
    {
        if (_combo && _combo.gameObject.activeSelf) _combo.gameObject.SetActive(false);
    }

    internal void Destroy()
    {
        if (_combo) UnityEngine.Object.Destroy(_combo.gameObject);
    }
}
