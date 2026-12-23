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
        private sealed class ProgressRenderer : Renderer
        {
            private bool _progressIconPending;
            private bool _progressIconRequestInFlight;
            private float _nextProgressIconRetry;
            private bool _sellIconPending;
            private bool _sellIconRequestInFlight;
            private float _nextSellIconRetry;
            private float _nextProgressRefresh;

            internal ProgressRenderer(ObjectivePreviewController row) : base(row) { }

            internal override void Render(ObjectivePreviewKind kind)
            {
                switch (kind)
                {
                    case ObjectivePreviewKind.Progress: BindProgressPreview(); break;
                    case ObjectivePreviewKind.Quest: BindQuestPreview(); break;
                    case ObjectivePreviewKind.Arena: BindArenaPreview(); break;
                    case ObjectivePreviewKind.Special: BindSpecialPreview(); break;
                    case ObjectivePreviewKind.Sell: BindSellPreview(); break;
                    case ObjectivePreviewKind.Status: BindStatusPreview(); break;
                    default: Row.BindInfoPreview(); break;
                }
            }

            internal override void Reset()
            {
                HideArtilleryTooltip();
                _sellIconPending = false;
                _sellIconRequestInFlight = false;
                _progressIconPending = false;
                _progressIconRequestInFlight = false;
                _nextProgressRefresh = 0f;
            }

            internal override void Tick()
            {
                if (Row._model != null &&
                    (Row._model.Kind == ObjectivePreviewKind.Progress ||
                     Row._model.Kind == ObjectivePreviewKind.Quest) &&
                    _progressIconPending && !_progressIconRequestInFlight &&
                    Time.unscaledTime >= _nextProgressIconRetry)
                {
                    RequestProgressIcon();
                }
                if (Row._model != null && Row._model.Kind == ObjectivePreviewKind.Sell &&
                    _sellIconPending && !_sellIconRequestInFlight &&
                    Time.unscaledTime >= _nextSellIconRetry)
                {
                    RequestSellIcon();
                }
                if (Row._model == null || Time.unscaledTime < _nextProgressRefresh) return;
                switch (Row._model.Kind)
                {
                    case ObjectivePreviewKind.Sell: RefreshSellProgress(); break;
                    case ObjectivePreviewKind.Arena: RefreshArenaProgress(); break;
                    case ObjectivePreviewKind.Special: RefreshSpecialProgress(); break;
                    default: return;
                }
                _nextProgressRefresh = Time.unscaledTime + 0.5f;
            }

            private void BindStatusPreview()
            {
                Row.PrepareTypeButton(
                    "状态",
                    new Color(0.24f, 0.15f, 0.13f, 0.96f),
                    Settings.ProgressCellSize);

                Sprite questIcon = Row.TryGetNativeQuestIcon();
                Sprite nativeIcon;
                if (!HealthEffectIconResolver.TryGetPrimaryStatusSprite(
                    Row._model.Status,
                    questIcon,
                    out nativeIcon))
                {
                    nativeIcon = questIcon;
                }
                if (nativeIcon != null)
                {
                    Row._actionIcon = Row.EnsureImage(ActionIconName, 4f);
                    Row._actionIcon.sprite = nativeIcon;
                    Row._actionIcon.color = new Color(0.92f, 0.84f, 0.66f, 1f);
                    Row._actionIcon.preserveAspect = true;
                    Row._actionIcon.raycastTarget = false;
                    Row._actionIcon.enabled = true;
                    if (Row._typeText != null)
                    {
                        Row._typeText.gameObject.SetActive(false);
                    }
                }

                Row._input.Configure(Row.ShowCurrentTooltip, null, () => Row.BuildComposedTooltip(BuildStatusTooltip()));
            }

            private string BuildStatusTooltip()
            {
                string details = Row._model != null
                    ? StatusObjectiveFormatter.Build(Row._model.Status, true)
                    : string.Empty;
                string description = Row._model != null ? Row._model.Description : string.Empty;
                return "状态条件" +
                    (string.IsNullOrEmpty(details) ? string.Empty : "\n" + details) +
                    Row.BuildFailureDetails() +
                    (string.IsNullOrEmpty(description) ? string.Empty : "\n\n" + description);
            }

            private void BindProgressPreview()
            {
                string fallback;
                Color background;
                switch (Row._model.Progress.Kind)
                {
                    case ProgressObjectiveKind.Skill:
                        fallback = "技";
                        background = new Color(0.16f, 0.23f, 0.26f, 0.96f);
                        break;
                    case ProgressObjectiveKind.TraderLoyalty:
                    case ProgressObjectiveKind.TraderStanding:
                        fallback = "商";
                        background = new Color(0.24f, 0.21f, 0.15f, 0.96f);
                        break;
                    case ProgressObjectiveKind.Level:
                    case ProgressObjectiveKind.PrestigeLevel:
                        fallback = Row._model.Progress.Kind == ProgressObjectiveKind.Level ? "等" : "转";
                        background = new Color(0.24f, 0.16f, 0.27f, 0.96f);
                        break;
                    default:
                        fallback = "⌂";
                        background = new Color(0.17f, 0.24f, 0.19f, 0.96f);
                        break;
                }

                Row.PrepareTypeButton(fallback, background, Settings.ProgressCellSize);
                Row._progressIcon = Row.EnsureImage(ProgressIconName, 2f);
                Row._progressIcon.sprite = null;
                Row._progressIcon.color = Color.white;
                Row._progressIcon.preserveAspect = true;
                Row._progressIcon.raycastTarget = false;
                Row._progressIcon.enabled = false;
                _progressIconPending = true;
                if (Row._model.Progress.Kind == ProgressObjectiveKind.Level ||
                    Row._model.Progress.Kind == ProgressObjectiveKind.PrestigeLevel)
                {
                    ApplyProgressIcon(Row.TryGetNativeQuestIcon(), Row._bindVersion);
                }
                RequestProgressIcon();
                Action openDestination = Row._model.Progress.Kind == ProgressObjectiveKind.HideoutArea ||
                    Row._model.Progress.Kind == ProgressObjectiveKind.TraderLoyalty ||
                    Row._model.Progress.Kind == ProgressObjectiveKind.TraderStanding
                    ? (Action)OpenProgressDestination
                    : null;
                Row._input.Configure(Row.ShowCurrentTooltip, openDestination,
                    () => Row.BuildComposedTooltip(BuildProgressTooltip()));
            }

            private void BindQuestPreview()
            {
                float previewSize = Settings.ProgressCellSize;
                Row.PrepareTypeButton(string.Empty, new Color(0.18f, 0.21f, 0.24f, 0.96f), previewSize);

                Row._progressIcon = Row.EnsureImage(ProgressIconName, 2f);
                Row._progressIcon.sprite = null;
                Row._progressIcon.color = Color.white;
                Row._progressIcon.preserveAspect = true;
                Row._progressIcon.raycastTarget = false;
                Row._progressIcon.enabled = false;

                QuestObjectiveState initialState = QuestObjectiveResolver.Resolve(
                    Row._model != null ? Row._model.Quest : null,
                    Row._questController,
                    Row._model != null ? Row._model.Description : null);
                Sprite initialFallback = initialState != null && initialState.QuestSprite != null
                    ? initialState.QuestSprite
                    : Row.TryGetNativeQuestIcon();
                if (initialFallback != null)
                {
                    ApplyQuestIcon(initialFallback, Row._bindVersion);
                }

                Row._questBadgeIcon = Row.EnsureImage(QuestBadgeIconName, 0f);
                RectTransform badgeRect = Row._questBadgeIcon.rectTransform;
                badgeRect.anchorMin = Vector2.zero;
                badgeRect.anchorMax = Vector2.zero;
                badgeRect.pivot = Vector2.zero;
                float badgeSize = Mathf.Clamp(previewSize * 0.30f, 12f, 19f);
                badgeRect.sizeDelta = new Vector2(badgeSize, badgeSize);
                badgeRect.anchoredPosition = new Vector2(1f, 1f);
                Row._questBadgeIcon.sprite = Row.TryGetNativeQuestIcon();
                Row._questBadgeIcon.color = new Color(0.96f, 0.83f, 0.42f, 1f);
                Row._questBadgeIcon.preserveAspect = true;
                Row._questBadgeIcon.raycastTarget = false;
                Row._questBadgeIcon.enabled = Row._questBadgeIcon.sprite != null;

                _progressIconPending = true;
                RequestProgressIcon();
                Row._input.Configure(Row.ShowCurrentTooltip, OpenQuestTrader,
                    () => Row.BuildComposedTooltip(BuildQuestTooltip()));
            }

            private void BindArenaPreview()
            {
                float previewSize = Settings.ProgressCellSize;
                Row.PrepareTypeButton("竞", new Color(0.13f, 0.18f, 0.25f, 0.96f), previewSize);

                Sprite nativeIcon = Row.TryGetNativeQuestIcon();
                if (nativeIcon != null)
                {
                    Row._actionIcon = Row.EnsureImage(ActionIconName, 3f);
                    Row._actionIcon.sprite = nativeIcon;
                    Row._actionIcon.color = Color.white;
                    Row._actionIcon.preserveAspect = true;
                    Row._actionIcon.raycastTarget = false;
                    Row._actionIcon.enabled = true;
                    if (Row._typeText != null)
                    {
                        Row._typeText.gameObject.SetActive(false);
                    }
                }

                Row._countText = Row.EnsureText(
                    CountTextName,
                    Row._view._description,
                    TextAlignmentOptions.BottomRight,
                    Mathf.Clamp(previewSize * 0.22f, 10f, 14f),
                    Color.white);
                RefreshArenaProgress();
                _nextProgressRefresh = Time.unscaledTime + 0.5f;
                Row._input.Configure(Row.ShowCurrentTooltip, null, () => Row.BuildComposedTooltip(BuildArenaTooltip()));
            }

            private void RefreshArenaProgress()
            {
                if (Row._countText == null || Row._model == null || Row._model.Kind != ObjectivePreviewKind.Arena)
                {
                    return;
                }
                Row._countText.text = string.Format(
                    "{0}/{1}",
                    Math.Floor(GetConditionProgress()),
                    Math.Max(1, Row._model.RequiredCount));
            }

            private string BuildArenaTooltip()
            {
                if (Row._model == null || Row._model.Arena == null)
                {
                    return string.Empty;
                }

                var lines = new List<string>
                {
                    "竞技场目标",
                    "允许模式：" + ArenaObjectiveFormatter.BuildModes(Row._model.Arena),
                    string.Format(
                        "当前进度：{0}/{1}",
                        Math.Floor(GetConditionProgress()),
                        Math.Max(1, Row._model.RequiredCount))
                };
                lines.AddRange(ArenaObjectiveFormatter.BuildPlacementLines(Row._model.Arena));
                if (!string.IsNullOrEmpty(Row._model.Description))
                {
                    lines.Add(string.Empty);
                    lines.Add(Row._model.Description);
                }
                return string.Join("\n", lines.ToArray());
            }

            private void BindSpecialPreview()
            {
                float previewSize = Settings.ProgressCellSize;
                bool artillery = Row._model.Special.Kind == SpecialObjectiveKind.UnderArtilleryFire;
                Row.PrepareTypeButton(
                    artillery ? "炮" : "进",
                    artillery
                        ? new Color(0.28f, 0.16f, 0.10f, 0.96f)
                        : new Color(0.16f, 0.20f, 0.24f, 0.96f),
                    previewSize);

                Sprite nativeIcon = Row.TryGetNativeQuestIcon();
                if (nativeIcon != null)
                {
                    Row._actionIcon = Row.EnsureImage(ActionIconName, 3f);
                    Row._actionIcon.sprite = nativeIcon;
                    Row._actionIcon.color = artillery
                        ? new Color(0.96f, 0.72f, 0.36f, 1f)
                        : Color.white;
                    Row._actionIcon.preserveAspect = true;
                    Row._actionIcon.raycastTarget = false;
                    Row._actionIcon.enabled = true;
                    if (Row._typeText != null)
                    {
                        Row._typeText.gameObject.SetActive(false);
                    }
                }

                Row._countText = Row.EnsureText(
                    CountTextName,
                    Row._view._description,
                    TextAlignmentOptions.BottomRight,
                    Mathf.Clamp(previewSize * 0.22f, 10f, 14f),
                    Color.white);
                RefreshSpecialProgress();
                _nextProgressRefresh = Time.unscaledTime + 0.5f;
                if (artillery)
                {
                    Row._artilleryAreas.Clear();
                    if (ArtilleryAreaProvider.TryResolveAll(
                        out List<ObjectiveAreaPreview> resolvedAreas))
                    {
                        Row._artilleryAreas.AddRange(resolvedAreas);
                        Row._areaPreview = Row._artilleryAreas[0];
                        if (DynamicMapsBridge.IsAvailable)
                        {
                            Row.LocationView.PrepareMapPin(true);
                        }
                    }
                    Row._input.Configure(
                        ShowArtilleryTooltip,
                        null,
                        () => Row.BuildComposedTooltip(BuildSpecialTooltip()),
                        ShowArtilleryTooltip,
                        HideArtilleryTooltip);
                }
                else
                {
                    Row._input.Configure(Row.ShowCurrentTooltip, null,
                        () => Row.BuildComposedTooltip(BuildSpecialTooltip()));
                }
            }

            private void RefreshSpecialProgress()
            {
                if (Row._countText == null || Row._model == null || Row._model.Kind != ObjectivePreviewKind.Special)
                {
                    return;
                }
                Row._countText.text = string.Format(
                    "{0}/{1}",
                    Math.Floor(GetConditionProgress()),
                    Math.Max(1, Row._model.RequiredCount));
            }

            private string BuildSpecialTooltip()
            {
                if (Row._model == null || Row._model.Special == null)
                {
                    return string.Empty;
                }

                bool artillery = Row._model.Special.Kind == SpecialObjectiveKind.UnderArtilleryFire;
                string title = artillery ? "特殊环境条件" : "系统进度目标";
                string requirement = artillery
                    ? "要求：处于炮击影响范围内"
                    : string.Format(
                        "当前值：{0} / 要求：{1} {2}",
                        Math.Floor(GetConditionProgress()),
                        ProgressObjectiveResolver.CompareSymbol(Row._model.Special.CompareMethod),
                        Row._model.Special.RequiredValue.ToString("0.##"));
                return string.Format(
                    "{0}\n{1}\n当前进度：{2}/{3}{4}",
                    title,
                    requirement,
                    Math.Floor(GetConditionProgress()),
                    Math.Max(1, Row._model.RequiredCount),
                    string.IsNullOrEmpty(Row._model.Description)
                        ? string.Empty
                        : "\n\n" + Row._model.Description);
            }

            private void ShowArtilleryTooltip()
            {
                if (Row._model == null || Row._hostIcon == null || Row._view == null)
                {
                    return;
                }
                AreaObjectiveTooltip.Show(
                    Row.BuildComposedTooltip(BuildSpecialTooltip()),
                    Row._view._description,
                    Row._hostIcon.rectTransform,
                    Row.TryGetNativeQuestIcon(),
                    Row._artilleryAreas);
            }

            private static void HideArtilleryTooltip()
            {
                AreaObjectiveTooltip.Hide();
            }

            private void BindSellPreview()
            {
                float previewSize = Settings.ProgressCellSize;
                Row.PrepareTypeButton("售", new Color(0.22f, 0.20f, 0.14f, 0.96f), previewSize);
                Row._progressIcon = Row.EnsureImage(ProgressIconName, 1f);
                Row._progressIcon.sprite = null;
                Row._progressIcon.color = Color.white;
                Row._progressIcon.preserveAspect = true;
                Row._progressIcon.raycastTarget = false;
                Row._progressIcon.enabled = false;

                Row._sellBadgeIcon = Row.EnsureImage(SellBadgeIconName, 0f);
                RectTransform badgeRect = Row._sellBadgeIcon.rectTransform;
                badgeRect.anchorMin = Vector2.zero;
                badgeRect.anchorMax = Vector2.zero;
                badgeRect.pivot = Vector2.zero;
                float badgeSize = Mathf.Clamp(previewSize * 0.28f, 11f, 18f);
                badgeRect.sizeDelta = new Vector2(badgeSize, badgeSize);
                badgeRect.anchoredPosition = new Vector2(1f, 1f);
                Row._sellBadgeIcon.sprite = Row.TryGetNativeQuestIcon();
                Row._sellBadgeIcon.color = new Color(0.96f, 0.83f, 0.42f, 1f);
                Row._sellBadgeIcon.preserveAspect = true;
                Row._sellBadgeIcon.raycastTarget = false;
                Row._sellBadgeIcon.enabled = Row._sellBadgeIcon.sprite != null;

                Row._countText = Row.EnsureText(
                    CountTextName,
                    Row._view._description,
                    TextAlignmentOptions.BottomRight,
                    Mathf.Clamp(previewSize * 0.22f, 10f, 14f),
                    Color.white);
                RefreshSellProgress();
                _nextProgressRefresh = Time.unscaledTime + 0.5f;
                _sellIconPending = true;
                RequestSellIcon();
                Row._input.Configure(Row.ShowCurrentTooltip, OpenSellTrader,
                    () => Row.BuildComposedTooltip(BuildSellTooltip()));
            }

            private void RequestSellIcon()
            {
                _nextSellIconRetry = Time.unscaledTime + 1f;
                if (Row._model == null || Row._model.Sell == null || Row._progressIcon == null)
                {
                    return;
                }

                ProgressObjectivePreview traderPreview = CreateSellTraderPreview();
                if (ProgressObjectiveResolver.TryGetIcon(traderPreview, out Sprite cached))
                {
                    ApplySellIcon(cached, Row._bindVersion);
                    return;
                }

                _sellIconRequestInFlight = true;
                int version = Row._bindVersion;
                ProgressObjectiveResolver.RequestTraderIcon(traderPreview, sprite =>
                {
                    if (Row == null || version != Row._bindVersion)
                    {
                        return;
                    }
                    _sellIconRequestInFlight = false;
                    ApplySellIcon(sprite, version);
                });
            }

            private ProgressObjectivePreview CreateSellTraderPreview()
            {
                return new ProgressObjectivePreview
                {
                    Kind = ProgressObjectiveKind.TraderStanding,
                    TargetId = Row._model != null && Row._model.Sell != null
                        ? Row._model.Sell.TraderId
                        : string.Empty
                };
            }

            private void ApplySellIcon(Sprite sprite, int version)
            {
                if (Row == null || version != Row._bindVersion || sprite == null ||
                    Row._progressIcon == null || Row._model == null ||
                    Row._model.Kind != ObjectivePreviewKind.Sell)
                {
                    return;
                }
                Row._progressIcon.sprite = sprite;
                Row._progressIcon.color = Color.white;
                Row._progressIcon.enabled = true;
                _sellIconPending = false;
                _sellIconRequestInFlight = false;
                if (Row._typeText != null)
                {
                    Row._typeText.gameObject.SetActive(false);
                }
            }

            private void RefreshSellProgress()
            {
                if (Row._countText == null || Row._model == null || Row._model.Kind != ObjectivePreviewKind.Sell)
                {
                    return;
                }
                double current = GetConditionProgress();
                Row._countText.text = string.Format(
                    "{0}/{1}",
                    Math.Floor(current),
                    Math.Max(1, Row._model.RequiredCount));
            }

            private double GetConditionProgress()
            {
                try
                {
                    if (Row._quest != null && Row._condition != null &&
                        Row._quest.ProgressCheckers.TryGetValue(
                            Row._condition,
                            out ConditionProgressChecker checker))
                    {
                        return checker.CurrentValue;
                    }
                }
                catch (Exception ex)
                {
                    ObjectsPreviewPlugin.LogDebug("Unable to read objective progress: " + ex.Message);
                }
                return 0d;
            }

            private string BuildSellTooltip()
            {
                if (Row._model == null || Row._model.Sell == null)
                {
                    return string.Empty;
                }

                string traderName = Row._model.Sell.TraderId;
                ProgressObjectiveResolver.TryGetCurrent(
                    CreateSellTraderPreview(),
                    out double ignored,
                    out traderName);
                return string.Format(
                    "出售给：{0}\n已出售：{1}/{2}\n任务接受的物品模板：{3}\n{4}\n双击前往商人交易界面{5}",
                    traderName,
                    Math.Floor(GetConditionProgress()),
                    Math.Max(1, Row._model.RequiredCount),
                    Row._model.Sell.AcceptedTemplateCount,
                    BuildOwnedSellItemsTooltip(),
                    string.IsNullOrEmpty(Row._model.Description)
                        ? string.Empty
                        : "\n\n" + Row._model.Description);
            }

            private string BuildOwnedSellItemsTooltip()
            {
                if (Row._model == null || Row._model.Sell == null ||
                    Row._model.Sell.AcceptedTemplateIds.Count == 0)
                {
                    return "仓库中符合条件：暂无";
                }

                Inventory inventory = Row._questController != null &&
                    Row._questController.InventoryController != null
                    ? Row._questController.InventoryController.Inventory
                    : null;
                if (inventory == null)
                {
                    return "仓库中符合条件：读取中";
                }

                try
                {
                    var accepted = new HashSet<string>(
                        Row._model.Sell.AcceptedTemplateIds,
                        StringComparer.OrdinalIgnoreCase);
                    var owned = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                    IEnumerable<Item> items = inventory.GetPlayerItems(
                        EPlayerItems.Stash | EPlayerItems.SortingTable);
                    foreach (Item item in items)
                    {
                        if (item == null || !accepted.Contains(item.StringTemplateId))
                        {
                            continue;
                        }

                        string name = SafeLocalize(item.Name);
                        if (string.IsNullOrEmpty(name))
                        {
                            name = item.StringTemplateId;
                        }
                        int count = Math.Max(1, item.StackObjectsCount);
                        owned[name] = owned.TryGetValue(name, out int existing)
                            ? existing + count
                            : count;
                    }

                    if (owned.Count == 0)
                    {
                        return "仓库中符合条件：暂无";
                    }

                    const int displayLimit = 8;
                    KeyValuePair<string, int>[] visible = owned
                        .OrderByDescending(pair => pair.Value)
                        .ThenBy(pair => pair.Key)
                        .Take(displayLimit)
                        .ToArray();
                    string lines = string.Join(
                        "\n",
                        visible.Select(pair => "  • " + pair.Key + " × " + pair.Value).ToArray());
                    string omitted = owned.Count > displayLimit
                        ? "\n  ……另有 " + (owned.Count - displayLimit) + " 种"
                        : string.Empty;
                    return "仓库中符合条件：\n" + lines + omitted;
                }
                catch (Exception ex)
                {
                    ObjectsPreviewPlugin.LogDebug("Unable to enumerate sell objective inventory matches: " + ex.Message);
                    return "仓库中符合条件：读取失败";
                }
            }

            private void RequestProgressIcon()
            {
                _nextProgressIconRetry = Time.unscaledTime + 0.75f;
                if (Row._model == null || Row._progressIcon == null)
                {
                    return;
                }

                if (Row._model.Kind == ObjectivePreviewKind.Quest)
                {
                    RequestQuestIcon();
                    return;
                }
                if (Row._model.Progress == null)
                {
                    return;
                }

                if (ProgressObjectiveResolver.TryGetIcon(Row._model.Progress, out Sprite sprite))
                {
                    ApplyProgressIcon(sprite, Row._bindVersion);
                    return;
                }

                if (Row._model.Progress.Kind != ProgressObjectiveKind.TraderLoyalty &&
                    Row._model.Progress.Kind != ProgressObjectiveKind.TraderStanding)
                {
                    return;
                }

                _progressIconRequestInFlight = true;
                int version = Row._bindVersion;
                ProgressObjectiveResolver.RequestTraderIcon(
                    Row._model.Progress,
                    loaded =>
                    {
                        if (Row == null || version != Row._bindVersion)
                        {
                            return;
                        }
                        _progressIconRequestInFlight = false;
                        ApplyProgressIcon(loaded, version);
                    });
            }

            private void RequestQuestIcon()
            {
                QuestObjectiveState state = QuestObjectiveResolver.Resolve(
                    Row._model != null ? Row._model.Quest : null,
                    Row._questController,
                    Row._model != null ? Row._model.Description : null);
                ProgressObjectivePreview traderPreview =
                    QuestObjectiveResolver.CreateTraderPreview(state);
                if (traderPreview == null)
                {
                    ApplyQuestIcon(
                        state != null && state.QuestSprite != null
                            ? state.QuestSprite
                            : Row.TryGetNativeQuestIcon(),
                        Row._bindVersion);
                    return;
                }

                if (ProgressObjectiveResolver.TryGetIcon(traderPreview, out Sprite cached))
                {
                    ApplyQuestIcon(cached, Row._bindVersion);
                    return;
                }

                _progressIconRequestInFlight = true;
                int version = Row._bindVersion;
                Sprite fallback = state != null && state.QuestSprite != null
                    ? state.QuestSprite
                    : Row.TryGetNativeQuestIcon();
                ProgressObjectiveResolver.RequestTraderIcon(
                    traderPreview,
                    loaded =>
                    {
                        if (Row == null || version != Row._bindVersion)
                        {
                            return;
                        }
                        _progressIconRequestInFlight = false;
                        ApplyQuestIcon(loaded != null ? loaded : fallback, version);
                        if (loaded == null && fallback != null)
                        {
                            // Keep the useful quest artwork visible while retrying the
                            // trader avatar after the profile/trader catalogue is ready.
                            _progressIconPending = true;
                            _nextProgressIconRetry = Time.unscaledTime + 1f;
                        }
                    });
            }

            private void ApplyQuestIcon(Sprite sprite, int version)
            {
                if (Row == null || version != Row._bindVersion || Row._progressIcon == null ||
                    Row._model == null || Row._model.Kind != ObjectivePreviewKind.Quest)
                {
                    return;
                }

                _progressIconRequestInFlight = false;
                if (sprite == null)
                {
                    return;
                }
                Row._progressIcon.sprite = sprite;
                Row._progressIcon.color = Color.white;
                Row._progressIcon.enabled = true;
                _progressIconPending = false;
                if (Row._typeText != null)
                {
                    Row._typeText.gameObject.SetActive(false);
                }
            }

            private void ApplyProgressIcon(Sprite sprite, int version)
            {
                if (Row == null || version != Row._bindVersion || sprite == null ||
                    Row._progressIcon == null || Row._model == null ||
                    Row._model.Kind != ObjectivePreviewKind.Progress)
                {
                    return;
                }

                Row._progressIcon.sprite = sprite;
                Row._progressIcon.enabled = true;
                _progressIconPending = false;
                _progressIconRequestInFlight = false;
                _sellIconPending = false;
                _sellIconRequestInFlight = false;
                if (Row._typeText != null)
                {
                    Row._typeText.gameObject.SetActive(false);
                }
            }

            private string BuildProgressTooltip()
            {
                if (Row._model == null || Row._model.Progress == null)
                {
                    return string.Empty;
                }

                ProgressObjectivePreview preview = Row._model.Progress;
                bool available = ProgressObjectiveResolver.TryGetCurrent(
                    preview,
                    out double current,
                    out string displayName);
                if (preview.Kind == ProgressObjectiveKind.Level ||
                    preview.Kind == ProgressObjectiveKind.PrestigeLevel)
                {
                    // The active quest checker is authoritative for profile-wide
                    // conditions and avoids depending on version-specific Profile APIs.
                    current = GetConditionProgress();
                    displayName = "当前档案";
                    available = true;
                }
                string kind;
                switch (preview.Kind)
                {
                    case ProgressObjectiveKind.Skill:
                        kind = "技能等级";
                        break;
                    case ProgressObjectiveKind.TraderLoyalty:
                        kind = "商人忠诚等级";
                        break;
                    case ProgressObjectiveKind.TraderStanding:
                        kind = "商人信誉";
                        break;
                    case ProgressObjectiveKind.PrestigeLevel:
                        kind = "转生等级";
                        break;
                    case ProgressObjectiveKind.Level:
                        kind = "角色等级";
                        break;
                    default:
                        kind = "藏身处设施等级";
                        break;
                }

                string currentText = available ? FormatProgressValue(current, preview.Kind) : "读取中";
                string requiredText = FormatProgressValue(preview.RequiredValue, preview.Kind);
                bool satisfied = available && ProgressObjectiveResolver.IsSatisfied(preview, current);
                string state = satisfied
                    ? "<color=#80D85A>已达标</color>"
                    : "<color=#D9B45A>未达标</color>";
                string navigation = preview.Kind == ProgressObjectiveKind.HideoutArea
                    ? "\n双击前往对应藏身处设施"
                    : preview.Kind == ProgressObjectiveKind.TraderLoyalty ||
                      preview.Kind == ProgressObjectiveKind.TraderStanding
                        ? "\n双击前往商人交易界面"
                        : string.Empty;
                return string.Format(
                    "{0}：{1}\n当前：{2} / 要求：{3}{4}\n{5}{6}{7}",
                    kind,
                    displayName,
                    currentText,
                    ProgressObjectiveResolver.CompareSymbol(preview.CompareMethod),
                    requiredText,
                    state,
                    navigation,
                    string.IsNullOrEmpty(Row._model.Description) ? string.Empty : "\n\n" + Row._model.Description);
            }

            private string BuildQuestTooltip()
            {
                if (Row._model == null || Row._model.Quest == null)
                {
                    return string.Empty;
                }

                QuestObjectiveState state = QuestObjectiveResolver.Resolve(
                    Row._model.Quest,
                    Row._questController,
                    Row._model.Description);
                string satisfied = state.IsSatisfied
                    ? "<color=#80D85A>已符合</color>"
                    : "<color=#D9B45A>未符合</color>";
                string delay = Row._model.Quest.AvailableAfterSeconds > 0
                    ? "\n状态保持后等待：" + FormatDuration(Row._model.Quest.AvailableAfterSeconds)
                    : string.Empty;
                string explanation = QuestObjectiveResolver.BuildConstraintExplanation(Row._model.Quest);
                return string.Format(
                    "任务关联：{0}\n发布商人：{1}\n当前状态：{2}\n要求状态：{3}{4}\n{5}{6}\n双击前往发布商人交易界面{7}{8}",
                    state.QuestName,
                    state.TraderName,
                    state.CurrentStatus,
                    QuestObjectiveResolver.BuildRequiredStatusText(Row._model.Quest),
                    delay,
                    state.CurrentStatusAvailable ? satisfied : "<color=#D9B45A>状态暂不可读取</color>",
                    string.IsNullOrEmpty(explanation) ? string.Empty : "\n" + explanation,
                    Row.BuildFailureDetails(),
                    string.IsNullOrEmpty(Row._model.Description)
                        ? string.Empty
                        : "\n\n" + Row._model.Description);
            }

            private static string FormatDuration(int seconds)
            {
                if (seconds < 60)
                {
                    return seconds + " 秒";
                }
                if (seconds % 3600 == 0)
                {
                    return (seconds / 3600) + " 小时";
                }
                if (seconds % 60 == 0)
                {
                    return (seconds / 60) + " 分钟";
                }
                return (seconds / 60) + " 分 " + (seconds % 60) + " 秒";
            }

            private static string FormatProgressValue(double value, ProgressObjectiveKind kind)
            {
                return kind == ProgressObjectiveKind.TraderStanding
                    ? value.ToString("0.##")
                    : Math.Round(value).ToString("0");
            }

            private void OpenProgressDestination()
            {
                if (Row._model == null || Row._model.Progress == null)
                {
                    return;
                }

                UnifiedObjectiveTooltip.Hide();
                ProgressObjectivePreview preview = Row._model.Progress;
                bool started;
                string message;
                if (preview.Kind == ProgressObjectiveKind.HideoutArea)
                {
                    started = ObjectiveNavigationBridge.TryOpenHideoutArea(
                        Row._quest,
                        preview.HideoutAreaType,
                        out message);
                }
                else
                {
                    started = ObjectiveNavigationBridge.TryOpenTrader(
                        Row._quest,
                        preview.TargetId,
                        out message);
                }

                if (!started)
                {
                    Row.ShowMessageTooltip(message);
                }
            }

            private void OpenSellTrader()
            {
                if (Row._model == null || Row._model.Sell == null)
                {
                    return;
                }

                UnifiedObjectiveTooltip.Hide();
                if (!ObjectiveNavigationBridge.TryOpenTrader(
                    Row._quest,
                    Row._model.Sell.TraderId,
                    out string message))
                {
                    Row.ShowMessageTooltip(message);
                }
            }

            private void OpenQuestTrader()
            {
                if (Row._model == null || Row._model.Quest == null)
                {
                    return;
                }

                QuestObjectiveState state = QuestObjectiveResolver.Resolve(
                    Row._model.Quest,
                    Row._questController,
                    Row._model.Description);
                UnifiedObjectiveTooltip.Hide();
                if (!ObjectiveNavigationBridge.TryOpenTrader(
                    Row._quest,
                    state.TraderId,
                    out string message))
                {
                    Row.ShowMessageTooltip(message);
                }
            }
        }
    }
}
