using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Comfort.Common;
using EFT;
using EFT.InventoryLogic;
using EFT.Quests;
using EFT.UI;
using EFT.UI.DragAndDrop;
using ObjectsPreview.Conditions;
using ObjectsPreview.Integrations;
using ObjectsPreview.Models;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ObjectsPreview.UI
{
    internal sealed partial class ObjectivePreviewController
    {
        private sealed class LocationRenderer : Renderer
        {
            private readonly List<ObjectiveTooltipVisualPage> _mapPreviewPages = new List<ObjectiveTooltipVisualPage>();
            private int _mapCandidateIndex;

            internal LocationRenderer(ObjectivePreviewController row) : base(row) { }

            internal override void Render(ObjectivePreviewKind kind)
            {
                if (kind == ObjectivePreviewKind.Map) BindMapPreview();
                else BindActionPreview();
            }

            internal override void Reset()
            {
                _mapPreviewPages.Clear();
                _mapCandidateIndex = 0;
            }

            internal void PrepareMapPin(bool forceAvailable = false)
            {
                if (!forceAvailable && !DynamicMapsBridge.CanOfferLocations(Row._condition))
                {
                    Row.SetChildActive(MapPinName, false);
                    Row._mapPin = null;
                    Row._mapPinInput = null;
                    return;
                }

                GameObject pinObject = Row.EnsureAuxiliaryButton(MapPinName);

                // Independent sibling hit areas avoid nested item/map pointer events.
                float cellSize = Row._hostIcon.rectTransform.sizeDelta.x;
                if (cellSize <= 0f)
                {
                    cellSize = Settings.CellSize;
                }

                float pinSize = ObjectiveButtonLayout.ButtonSize(cellSize);

                Row._mapPin = pinObject.GetComponent<Image>();
                Row._mapPin.sprite = null;
                Row._mapPin.color = new Color(0.16f, 0.22f, 0.19f, 0.95f);
                Row._mapPin.type = Image.Type.Simple;
                Row._mapPin.preserveAspect = false;
                Row._mapPin.raycastTarget = true;
                Row._mapPin.enabled = true;

                Transform existingText = pinObject.transform.Find(MapPinTextName);
                GameObject textObject = existingText != null
                    ? existingText.gameObject
                    : RuntimeApi.Create(MapPinTextName, typeof(RectTransform), typeof(TextMeshProUGUI));
                textObject.transform.SetParent(pinObject.transform, false);
                textObject.SetActive(true);
                RectTransform textRect = (RectTransform)textObject.transform;
                textRect.anchorMin = Vector2.zero;
                textRect.anchorMax = Vector2.one;
                textRect.offsetMin = Vector2.zero;
                textRect.offsetMax = Vector2.zero;

                var pinText = textObject.GetComponent<TMP_Text>();
                if (Row._view._description != null)
                {
                    pinText.font = Row._view._description.font;
                }

                pinText.text = "◎";
                pinText.fontSize = pinSize * 0.62f;
                pinText.alignment = TextAlignmentOptions.Center;
                pinText.color = new Color(0.78f, 0.95f, 0.82f, 0.95f);
                pinText.raycastTarget = false;

                Row._mapPinInput = pinObject.GetComponent<ObjectiveCellInput>();
                if (Row._mapPinInput == null)
                {
                    Row._mapPinInput = pinObject.AddComponent<ObjectiveCellInput>();
                }

                Row._mapPinInput.Configure(FocusMap, FocusMap,
                    () => Row.BuildComposedTooltip(BuildLocationPreviewTooltip()),
                    OnMapPinEnter, OnMapPinExit, () => _mapPreviewPages);

                pinObject.SetActive(true);
                Row.ReflowAuxiliaryButtons();
            }

            internal bool ShouldForceMapPinForAction()
            {
                return DynamicMapsBridge.IsAvailable &&
                    Row._model != null &&
                    Row._model.Action != null &&
                    Row._model.Action.ZoneIds.Count > 0 &&
                    Row._model.MapInternalNames.Count > 0;
            }

            private void OnMapPinEnter()
            {
                if (Row._active is ItemRenderer items) items.PauseRotation(true);
                if (Row._mapPinInput != null)
                {
                    Row._mapPinInput.ShowTooltip();
                }
            }

            private void OnMapPinExit()
            {
                if (Row._active is ItemRenderer items) items.PauseRotation(false);
            }

            private void BindMapPreview()
            {
                if (!DynamicMapsBridge.IsAvailable)
                {
                    BindActionPreview();
                    return;
                }

                Row.PrepareTypeButton(GetActionSymbol(true), GetActionBackground(true));
                ApplyNativeActionIcon();
                Row._input.Configure(FocusMap, FocusMap,
                    () => Row.BuildComposedTooltip(BuildLocationPreviewTooltip()),
                    tooltipVisualPages: () => _mapPreviewPages);
            }

            private void BindActionPreview()
            {
                Row.PrepareTypeButton(GetActionSymbol(false), GetActionBackground(false));
                ApplyNativeActionIcon();
                Row._input.Configure(Row.ShowCurrentTooltip, null,
                    () => Row.BuildComposedTooltip(
                        IsTravelPreview ? BuildTravelTooltip() : BuildActionTooltip()),
                    tooltipVisualPages: () => _mapPreviewPages);
            }

            private bool IsTravelPreview => Row._model != null && Row._model.Action != null &&
                Row._model.Action.Kind == ObjectiveActionKind.Extraction;

            private string BuildLocationPreviewTooltip()
            {
                if (IsTravelPreview) return BuildTravelTooltip();
                _mapPreviewPages.Clear();
                if (Row._artilleryAreas.Count > 0)
                {
                    foreach (ObjectiveAreaPreview area in Row._artilleryAreas) AddMapPreviewPage(area);
                }
                else if (Row._model != null && Row._model.Combat != null && Row._model.Combat.ZoneIds.Count > 0 &&
                    AreaGeometryProvider.TryResolveAll(Row._model.Combat.ZoneIds, Row._model.MapInternalNames,
                        out List<ObjectiveAreaPreview> areas))
                {
                    foreach (ObjectiveAreaPreview area in areas) AddMapPreviewPage(area);
                }
                else
                {
                    List<string> spatialZones = Conditions.SpatialObjectiveResolver.GetZoneIds(Row._condition);
                    if (spatialZones.Count > 0 &&
                        !StaticObjectiveLocationProvider.TryGetLocations(Row._condition, out _) &&
                        AreaGeometryProvider.TryResolveAll(spatialZones,
                            Row._model != null ? Row._model.MapInternalNames : null, out List<ObjectiveAreaPreview> spatialAreas))
                    {
                        foreach (ObjectiveAreaPreview area in spatialAreas) AddMapPreviewPage(area);
                        return BuildMapTooltip();
                    }
                    foreach (ObjectiveMapPreviewPoint point in DynamicMapsBridge.GetObjectivePreviewPoints(
                        Row._quest, Row._condition, Row._model != null ? Row._model.MapInternalNames : null))
                    {
                        AddMapPreviewPage(AreaMapPreviewFactory.CreatePointMarker(point));
                    }
                }
                return BuildMapTooltip();
            }

            private void AddMapPreviewPage(ObjectiveAreaPreview area)
            {
                if (area != null && DynamicMapsBridge.TryGetPreviewLayer(area.MapInternalName, area.MapCenter,
                    out DynamicMapPreviewLayer layer))
                {
                    _mapPreviewPages.Add(new ObjectiveTooltipVisualPage { MapArea = area, MapLayer = layer });
                }
            }

            private string BuildTravelTooltip()
            {
                _mapPreviewPages.Clear();
                if (IsTravelPreview)
                {
                    foreach (ObjectiveMapPreviewPoint point in DynamicMapsBridge.GetTravelPreviewPoints(
                        Row._condition, Row._model.MapInternalNames))
                    {
                        AddMapPreviewPage(AreaMapPreviewFactory.CreateExtractionMarker(point));
                    }
                }
                if (_mapPreviewPages.Count == 0)
                {
                    return DynamicMapsBridge.IsAvailable ? BuildMapTooltip() : BuildActionTooltip();
                }
                bool transit = Row._model.Action.ExitStatuses.Exists(status =>
                    string.Equals(status, "Transit", StringComparison.OrdinalIgnoreCase));
                return "地图要求：" + DynamicMapsBridge.BuildMapDisplayNames(Row._model.MapInternalNames) +
                    "\n地图收录" + (transit ? "转移点：" : "撤离点：") + _mapPreviewPages.Count + " 个" +
                    (_mapPreviewPages.Count > 1 ? "，左侧自动轮播" : string.Empty) +
                    "\n开放情况取决于出生点、阵营及撤离条件。\n" + BuildActionTooltip();
            }

            private Color GetActionBackground(bool mapFallback)
            {
                if (Row._model != null && Row._model.Action != null &&
                    Row._model.Action.Kind == ObjectiveActionKind.Extraction)
                {
                    return new Color(0.12f, 0.29f, 0.17f, 0.96f);
                }

                return mapFallback
                    ? new Color(0.22f, 0.27f, 0.24f, 0.96f)
                    : new Color(0.24f, 0.22f, 0.18f, 0.96f);
            }

            private void ApplyNativeActionIcon()
            {
                if (Row._model == null || Row._model.Action == null ||
                    Row._model.Action.Kind != ObjectiveActionKind.Extraction ||
                    !ExitIconResolver.TryGetSprite(out Sprite sprite))
                {
                    return;
                }

                Row._actionIcon = Row.EnsureImage(ActionIconName, 4f);
                Row._actionIcon.sprite = sprite;
                Row._actionIcon.color = Color.white;
                Row._actionIcon.preserveAspect = true;
                Row._actionIcon.raycastTarget = false;
                Row._actionIcon.enabled = true;
                if (Row._typeText != null)
                {
                    Row._typeText.gameObject.SetActive(false);
                }
            }

            private string GetActionSymbol(bool mapFallback)
            {
                if (Row._model == null || Row._model.Action == null)
                {
                    return mapFallback ? "◎" : "i";
                }

                switch (Row._model.Action.Kind)
                {
                    case ObjectiveActionKind.LaunchFlare:
                        return "↑";
                    case ObjectiveActionKind.Extraction:
                        return "✓";
                    case ObjectiveActionKind.PlaceBeacon:
                        return "+";
                    case ObjectiveActionKind.LeaveItemAtLocation:
                        return "↓";
                    default:
                        return mapFallback ? "◎" : "i";
                }
            }

            private void FocusMap()
            {
                if (Row._model != null && Row._model.Special != null &&
                    Row._model.Special.Kind == SpecialObjectiveKind.UnderArtilleryFire &&
                    Row._artilleryAreas.Count > 0)
                {
                    int selectedIndex = Math.Abs(_mapCandidateIndex) % Row._artilleryAreas.Count;
                    Row._areaPreview = Row._artilleryAreas[selectedIndex];
                    bool artilleryStarted = DynamicMapsBridge.TryFocusAreas(
                        Row._quest,
                        Row._condition,
                        Row._artilleryAreas,
                        selectedIndex,
                        out int nextAreaIndex,
                        out string artilleryMessage);
                    if (artilleryStarted)
                    {
                        _mapCandidateIndex = nextAreaIndex;
                    }
                    else
                    {
                        Row.ShowMessageTooltip(artilleryMessage);
                    }
                    return;
                }

                if (Row._model != null && Row._model.Combat != null && Row._model.Combat.ZoneIds.Count > 0 &&
                    AreaGeometryProvider.TryResolveAll(
                        Row._model.Combat.ZoneIds,
                        Row._model.MapInternalNames,
                        out Row._combatAreas))
                {
                    Row._areaPreview = Row._combatAreas[0];
                }

                if (Row._combatAreas.Count > 0 && Row._model != null && Row._model.Combat != null &&
                    Row._model.Combat.ZoneIds.Count > 0)
                {
                    bool areaStarted = DynamicMapsBridge.TryFocusAreas(
                        Row._quest,
                        Row._condition,
                        Row._combatAreas,
                        _mapCandidateIndex,
                        out int nextAreaIndex,
                        out string areaMessage);
                    if (areaStarted)
                    {
                        _mapCandidateIndex = nextAreaIndex;
                    }
                    else
                    {
                        Row.ShowMessageTooltip(areaMessage);
                    }
                    return;
                }

                bool started = DynamicMapsBridge.TryFocus(
                    Row._quest,
                    Row._condition,
                    Row._model != null ? Row._model.MapInternalNames : null,
                    _mapCandidateIndex,
                    out _mapCandidateIndex,
                    out string message);
                if (!started)
                {
                    Row.ShowMessageTooltip(message);
                }
            }

            private string BuildMapTooltip()
            {
                if (Row._model != null && Row._model.Special != null &&
                    Row._model.Special.Kind == SpecialObjectiveKind.UnderArtilleryFire &&
                    Row._artilleryAreas.Count > 0)
                {
                    var maps = new List<string>();
                    int zones = 0;
                    for (int i = 0; i < Row._artilleryAreas.Count; i++)
                    {
                        maps.Add(Row._artilleryAreas[i].MapInternalName);
                        zones += Row._artilleryAreas[i].ZoneCount;
                    }
                    return string.Format(
                        "点击在 动态地图 中查看炮击区\n" +
                        "地图：{0}\n共 {1} 个计划炮击区\n" +
                        "进入后点击“下一炮击地图”，或使用地图下拉框查看全部范围{2}{3}",
                        DynamicMapsBridge.BuildMapDisplayNames(maps),
                        zones,
                        Row.BuildFailureDetails(),
                        string.IsNullOrEmpty(Row._model.Description)
                            ? string.Empty
                            : "\n\n" + Row._model.Description);
                }

                if (Row._areaPreview != null)
                {
                    string areaDescription = "点击在 动态地图 中查看\n" +
                        "打开对应区域、显示边界并自动居中\n" +
                        Row._areaPreview.DisplaySource;
                    return areaDescription + Row.BuildStatusDetails() + Row.BuildFailureDetails() +
                        (string.IsNullOrEmpty(Row._model.Description) ? string.Empty : "\n" + Row._model.Description);
                }

                string prefix = DynamicMapsBridge.DescribeTarget(
                    Row._quest,
                    Row._condition,
                    Row._model != null ? Row._model.MapInternalNames : null,
                    Row._model != null && Row._model.LocationMapInferred);
                string action = BuildActionDetails();
                string status = Row.BuildStatusDetails();
                return prefix + action + status + Row.BuildFailureDetails() +
                    (string.IsNullOrEmpty(Row._model.Description) ? string.Empty : "\n" + Row._model.Description);
            }

            private string BuildActionTooltip()
            {
                string action = BuildActionDetails() + Row.BuildStatusDetails() + Row.BuildFailureDetails();
                if (action.StartsWith("\n", StringComparison.Ordinal))
                {
                    action = action.Substring(1);
                }

                string description = Row._model != null ? Row._model.Description : string.Empty;
                if (string.IsNullOrEmpty(action))
                {
                    return description;
                }

                return action + (string.IsNullOrEmpty(description) ? string.Empty : "\n" + description);
            }

            internal string BuildActionDetails()
            {
                if (Row._model == null || Row._model.Action == null)
                {
                    return string.Empty;
                }

                ActionObjectivePreview action = Row._model.Action;
                var lines = new List<string>();
                switch (action.Kind)
                {
                    case ObjectiveActionKind.LeaveItemAtLocation:
                        lines.Add("操作：在指定地点放置任务物品");
                        break;
                    case ObjectiveActionKind.PlaceBeacon:
                        lines.Add("操作：在指定地点安装标记器");
                        break;
                    case ObjectiveActionKind.LaunchFlare:
                        lines.Add("操作：在指定区域发射信号弹");
                        break;
                    case ObjectiveActionKind.Extraction:
                        lines.Add("操作：按指定条件撤离");
                        break;
                }

                if (action.DurationSeconds > 0f)
                {
                    lines.Add(string.Format("持续时间：{0:0.#} 秒", action.DurationSeconds));
                }

                if (!string.IsNullOrEmpty(action.ExitName))
                {
                    lines.Add("撤离点：" + SafeLocalize(action.ExitName));
                }

                if (action.ExitStatuses.Count > 0)
                {
                    var statuses = new List<string>();
                    for (int i = 0; i < action.ExitStatuses.Count; i++)
                    {
                        statuses.Add(LocalizeExitStatus(action.ExitStatuses[i]));
                    }
                    lines.Add("允许结果：" + string.Join(" / ", statuses.ToArray()));
                }

                return lines.Count > 0 ? "\n" + string.Join("\n", lines.ToArray()) : string.Empty;
            }

            private static string LocalizeExitStatus(string status)
            {
                switch (status)
                {
                    case "Survived":
                        return "幸存";
                    case "Killed":
                        return "阵亡";
                    case "Left":
                        return "离开";
                    case "Runner":
                        return "匆忙撤离";
                    case "MissingInAction":
                        return "战斗中失踪";
                    case "Transit":
                        return "转移";
                    default:
                        return status;
                }
            }
        }
    }
}
