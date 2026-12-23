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
        private sealed class ItemRenderer : Renderer
        {
            private bool _inventoryDirty;
            // The IL2CPP wrapper exposes managed event accessors. Keep the same delegates for removal.
            private Action<AddItemEventArgs> _added;
            private Action<RemoveItemEventArgs> _removed;
            private Action<RefreshItemEventArgs> _refreshed;
            private Item _item;
            private readonly List<Item> _previewItems = new List<Item>();
            private int _previewItemIndex;
            private float _itemRotationElapsed;
            private bool _itemRotationPaused;
            private bool _usingRecommendedWeaponPreview;
            private WeaponBuildReport _weaponBuildReport;

            internal ItemRenderer(ObjectivePreviewController row) : base(row) { }

            internal void PauseRotation(bool paused)
            {
                _itemRotationPaused = paused;
                if (!paused) _itemRotationElapsed = 0f;
            }

            internal override void Render(ObjectivePreviewKind kind)
            {
                if (kind == ObjectivePreviewKind.WeaponAssembly) BindWeaponAssemblyPreview();
                else BindItemPreview();
            }

            internal override void Reset()
            {
                UnsubscribeInventoryEvents();
                PauseRotation(false);
                _usingRecommendedWeaponPreview = false;
                _weaponBuildReport = null;
                _item = null;
                _previewItems.Clear();
                _previewItemIndex = 0;
            }

            internal override void Tick()
            {
                // One inventory operation can raise several events for the same row.
                if (_inventoryDirty)
                {
                    _inventoryDirty = false;
                    RefreshInventoryProgress();
                }
                if (Row._model == null || (Row._model.Kind != ObjectivePreviewKind.Item &&
                    Row._model.Kind != ObjectivePreviewKind.WeaponAssembly) ||
                    _previewItems.Count <= 1 || _itemRotationPaused)
                {
                    return;
                }

                _itemRotationElapsed += Time.unscaledDeltaTime;
                if (_itemRotationElapsed < Settings.ItemRotationInterval)
                {
                    return;
                }

                _itemRotationElapsed = 0f;
                _previewItemIndex = (_previewItemIndex + 1) % _previewItems.Count;
                ApplyCurrentPreviewItem();
            }

            private void BindItemPreview()
            {
                _usingRecommendedWeaponPreview = false;
                _previewItems.Clear();
                for (int i = 0; i < Row._model.ItemTemplateIds.Count; i++)
                {
                    if (TryCreateItem(Row._model.ItemTemplateIds[i], out Item previewItem))
                    {
                        _previewItems.Add(previewItem);
                    }
                }

                CompleteItemPreviewBinding(false);
            }

            private void CompleteItemPreviewBinding(bool renderCurrentItemInstance)
            {

                if (_previewItems.Count == 0)
                {
                    Row.BindInfoPreview();
                    return;
                }

                _previewItemIndex = 0;
                _itemRotationElapsed = 0f;
                _itemRotationPaused = false;
                _item = _previewItems[0];
                Row.PrepareRewardStyleCell();
                Row.ApplyFirIcon();
                RefreshItemRotationIndicator();

                Row._input.Configure(
                    ShowItemTooltip,
                    InspectItem,
                    () => Row.BuildComposedTooltip(BuildItemTooltip()),
                    OnItemPointerEnter,
                    OnItemPointerExit);
                Row.LocationView.PrepareMapPin(Row.LocationView.ShouldForceMapPinForAction());
                SubscribeInventoryEvents();
                RefreshInventoryProgress();
                int version = Row._bindVersion;
                if (renderCurrentItemInstance)
                {
                    RequestItemInstanceIcon(_item, version);
                    return;
                }
                string currentTemplate = _item.TemplateId;
                ItemIconCache.Request(currentTemplate,
                    sprite => OnItemIconLoaded(currentTemplate, sprite, version), true);
                PrefetchUpcomingItems();
            }

            private void BindWeaponAssemblyPreview()
            {
                bool recommendationRendered = false;
                _usingRecommendedWeaponPreview = false;
                _previewItems.Clear();
                if (Row._model != null && Row._model.WeaponBuild != null)
                {
                    try
                    {
                        Item recommendedBuild = WeaponBuildLauncher.CreateRecommendedBuild(
                            Row._model.WeaponBuild,
                            out _weaponBuildReport);
                        if (recommendedBuild != null)
                        {
                            _previewItems.Add(recommendedBuild);
                            _usingRecommendedWeaponPreview = true;
                            recommendationRendered = true;
                            ObjectsPreviewPlugin.LogDebug(string.Format(
                                "Prepared recommended WeaponAssembly preview quest={0}: installed={1}, unresolved={2}",
                                Row._model.QuestId,
                                _weaponBuildReport.InstalledCount,
                                _weaponBuildReport.Issues.Count));
                        }
                    }
                    catch (Exception ex)
                    {
                        if (_weaponBuildReport != null)
                        {
                            _weaponBuildReport.Failure = "组装过程中发生异常，详见插件日志";
                        }
                        ObjectsPreviewPlugin.LogWarning(
                            "Unable to create recommended WeaponAssembly preview; using the default preset: " + ex.Message);
                    }
                }

                if (recommendationRendered)
                {
                    CompleteItemPreviewBinding(true);
                }
                else
                {
                    BindItemPreview();
                }
                if (Row._model != null && Row._model.WeaponBuild != null)
                {
                    PrepareBuildButton();
                }
            }

            private void RequestItemInstanceIcon(Item item, int version)
            {
                ItemIconCache.RequestInstance(item, sprite =>
                {
                    if (Row == null || version != Row._bindVersion || Row._itemImage == null || _item != item)
                        return;
                    if (sprite != null)
                    {
                        Row._itemImage.sprite = sprite;
                        Row._itemImage.color = Color.white;
                        Row._itemImage.enabled = true;
                        return;
                    }
                    _usingRecommendedWeaponPreview = false;
                    if (item != null)
                    {
                        string templateId = item.TemplateId;
                        ItemIconCache.Request(templateId,
                            loaded => OnItemIconLoaded(templateId, loaded, version), true);
                    }
                });
            }

            private void PrepareBuildButton()
            {
                GameObject buttonObject = Row.EnsureAuxiliaryButton(BuildButtonName);

                float cellSize = Mathf.Max(1f, Row._hostIcon.rectTransform.sizeDelta.x);
                float buttonSize = ObjectiveButtonLayout.ButtonSize(cellSize);

                Row._buildButton = buttonObject.GetComponent<Image>();
                Row._buildButton.sprite = null;
                Row._buildButton.color = new Color(0.25f, 0.20f, 0.11f, 0.97f);
                Row._buildButton.raycastTarget = true;
                Row._buildButton.enabled = true;

                Transform existingText = buttonObject.transform.Find(BuildButtonTextName);
                GameObject textObject = existingText != null
                    ? existingText.gameObject
                    : RuntimeApi.Create(BuildButtonTextName, typeof(RectTransform), typeof(TextMeshProUGUI));
                textObject.transform.SetParent(buttonObject.transform, false);
                textObject.SetActive(true);
                RectTransform textRect = (RectTransform)textObject.transform;
                textRect.anchorMin = Vector2.zero;
                textRect.anchorMax = Vector2.one;
                textRect.offsetMin = Vector2.zero;
                textRect.offsetMax = Vector2.zero;
                TMP_Text text = textObject.GetComponent<TMP_Text>();
                if (Row._view._description != null)
                {
                    text.font = Row._view._description.font;
                }
                text.text = "⚙";
                text.fontSize = buttonSize * 0.64f;
                text.alignment = TextAlignmentOptions.Center;
                text.color = new Color(0.96f, 0.83f, 0.42f, 1f);
                text.raycastTarget = false;

                Row._buildButtonInput = buttonObject.GetComponent<ObjectiveCellInput>();
                if (Row._buildButtonInput == null)
                {
                    Row._buildButtonInput = buttonObject.AddComponent<ObjectiveCellInput>();
                }
                Row._buildButtonInput.Configure(OpenRecommendedBuild, OpenRecommendedBuild, BuildWeaponBuildTooltip,
                    OnBuildButtonEnter, OnItemPointerExit);
                buttonObject.SetActive(true);
                Row.ReflowAuxiliaryButtons();
            }

            private void OnBuildButtonEnter()
            {
                PauseRotation(true);
                if (Row._buildButtonInput != null)
                {
                    Row._buildButtonInput.ShowTooltip();
                }
            }

            private void OpenRecommendedBuild()
            {
                if (Row._model == null || Row._model.WeaponBuild == null)
                {
                    return;
                }
                if (!WeaponBuildLauncher.TryOpen(Row._model.WeaponBuild, Row._itemController, out string message))
                {
                    Row.ShowMessageTooltip(message);
                }
            }

            private string BuildWeaponBuildTooltip()
            {
                WeaponBuildRecommendation recommendation = Row._model != null ? Row._model.WeaponBuild : null;
                if (recommendation == null)
                {
                    return "没有为该目标配置推荐配装。";
                }
                string name = string.IsNullOrEmpty(recommendation.Name) ? "推荐配装" : recommendation.Name;
                return string.Format(
                    "{0}\n推荐配件：{1} 个\n单击打开武器构建界面；需要藏身处工作台。{2}",
                    name,
                    _weaponBuildReport != null ? _weaponBuildReport.RequiredCount : recommendation.RequiredParts.Count,
                    WeaponBuildDiagnosticsSuffix());
            }

            private string WeaponBuildDiagnosticsSuffix()
            {
                return _weaponBuildReport != null
                    ? "\n\n" + _weaponBuildReport.Format(LocalizeBuildPart)
                    : string.Empty;
            }

            private static string LocalizeBuildPart(string templateId)
            {
                try
                {
                    string key = templateId + " Name";
                    string name = key.Localized(null);
                    return string.IsNullOrEmpty(name) || name == key ? templateId : name;
                }
                catch
                {
                    return templateId;
                }
            }

            private void OnItemIconLoaded(string templateId, Sprite sprite, int version)
            {
                if (Row == null || version != Row._bindVersion || sprite == null || Row._itemImage == null)
                {
                    return;
                }

                if (_item != null && _item.TemplateId == templateId)
                {
                    Row._itemImage.sprite = sprite;
                    Row._itemImage.color = Color.white;
                    Row._itemImage.enabled = true;
                    Row.ApplyFirIcon();
                    _itemRotationElapsed = 0f;
                }
            }

            private void OnItemPointerEnter()
            {
                PauseRotation(true);
                ShowItemTooltip();
            }

            private void OnItemPointerExit()
            {
                PauseRotation(false);
            }

            private void ApplyCurrentPreviewItem()
            {
                if (_previewItemIndex < 0 || _previewItemIndex >= _previewItems.Count || Row._itemImage == null)
                {
                    return;
                }

                _item = _previewItems[_previewItemIndex];
                RefreshItemRotationIndicator();
                PrefetchUpcomingItems();
                if (ItemIconCache.TryGet(_item.TemplateId, out Sprite sprite))
                {
                    Row._itemImage.sprite = sprite;
                    Row._itemImage.color = Color.white;
                    Row._itemImage.enabled = true;
                }
                else
                {
                    Row._itemImage.sprite = null;
                    Row._itemImage.enabled = false;
                    int version = Row._bindVersion;
                    string templateId = _item.TemplateId;
                    ItemIconCache.Request(templateId, loaded => OnItemIconLoaded(templateId, loaded, version), true);
                }
            }

            private void PrefetchUpcomingItems()
            {
                if (_previewItems.Count <= 1) return;
                int next = (_previewItemIndex + 1) % _previewItems.Count;
                ItemIconCache.Request(_previewItems[next].TemplateId, null, false);
            }

            private void RefreshItemRotationIndicator()
            {
                if (Row._moreText == null)
                {
                    return;
                }

                Row._moreText.text = _previewItems.Count > 1
                    ? string.Format("{0}/{1}", _previewItemIndex + 1, _previewItems.Count)
                    : string.Empty;
            }

            private void SubscribeInventoryEvents()
            {
                if (Row._itemController == null)
                {
                    return;
                }

                _added = OnInventoryItemAdded;
                _removed = OnInventoryItemRemoved;
                _refreshed = OnInventoryItemRefreshed;
                Row._itemController.AddItemEvent += _added;
                Row._itemController.RemoveItemEvent += _removed;
                Row._itemController.RefreshItemEvent += _refreshed;
            }

            internal void UnsubscribeInventoryEvents()
            {
                _inventoryDirty = false;
                if (Row._itemController == null || _added == null)
                {
                    return;
                }

                Row._itemController.AddItemEvent -= _added;
                Row._itemController.RemoveItemEvent -= _removed;
                Row._itemController.RefreshItemEvent -= _refreshed;
                _added = null;
                _removed = null;
                _refreshed = null;
            }

            private void OnInventoryItemAdded(AddItemEventArgs args)
            {
                _inventoryDirty = true;
            }

            private void OnInventoryItemRemoved(RemoveItemEventArgs args)
            {
                _inventoryDirty = true;
            }

            private void OnInventoryItemRefreshed(RefreshItemEventArgs args)
            {
                _inventoryDirty = true;
            }

            private void RefreshInventoryProgress()
            {
                if (Row._countText == null || Row._doneText == null || Row._model == null)
                {
                    return;
                }

                int current = CountMatchingInventoryItems();
                int required = Math.Max(1, Row._model.RequiredCount);
                Row._countText.text = string.Format("{0}/{1}", current, required);
                // Having a beacon or placement item is only a readiness signal; it does
                // not mean the in-raid action itself has been completed. Keep the large
                // completion overlay exclusive to ordinary item acquisition/handover.
                bool isActionItem = Row._model.Action != null &&
                    (Row._model.Action.Kind == ObjectiveActionKind.LeaveItemAtLocation ||
                     Row._model.Action.Kind == ObjectiveActionKind.PlaceBeacon);
                Row._doneText.gameObject.SetActive(!isActionItem && current >= required);
                if (Row._doneText.gameObject.activeSelf)
                {
                    Row._doneText.transform.SetAsLastSibling();
                }
            }

            private int CountMatchingInventoryItems()
            {
                ConditionItem itemCondition = Row._condition as ConditionItem;
                if (Row._questController == null)
                {
                    return 0;
                }

                try
                {
                    ConditionWeaponAssembly assemblyCondition = Row._condition as ConditionWeaponAssembly;
                    if (assemblyCondition != null)
                    {
                        return CountMatchingWeaponAssemblies(assemblyCondition);
                    }

                    if (itemCondition != null)
                    {
                        return CountItemStacks(Row._questController.GetItemsForCondition(itemCondition));
                    }

                    // LeaveItemAtLocation and PlaceBeacon contain item template targets but
                    // derive from ConditionZone rather than ConditionItem in SPT 4.1. Count
                    // their exact templates directly so the composite cell does not show 0/N.
                    if (Row._model == null || Row._model.ItemTemplateIds.Count == 0 ||
                        Row._questController.InventoryController == null ||
                        Row._questController.InventoryController.Inventory == null)
                    {
                        return 0;
                    }

                    long total = 0;
                    for (int i = 0; i < Row._model.ItemTemplateIds.Count; i++)
                    {
                        IEnumerable<Item> matchingItems =
                            Row._questController.InventoryController.Inventory.GetAllItemByTemplate(
                                Row._model.ItemTemplateIds[i]);
                        if (matchingItems == null)
                        {
                            continue;
                        }

                        foreach (Item matchingItem in matchingItems)
                        {
                            if (matchingItem != null)
                            {
                                total += Math.Max(1, matchingItem.StackObjectsCount);
                            }
                        }
                    }

                    return total > int.MaxValue ? int.MaxValue : (int)total;
                }
                catch (Exception ex)
                {
                    ObjectsPreviewPlugin.LogWarning("Unable to count matching quest items: " + ex.Message);
                    return 0;
                }
            }

            private int CountMatchingWeaponAssemblies(ConditionWeaponAssembly condition)
            {
                InventoryController controller = Row._itemController as InventoryController ??
                    (Row._questController != null ? Row._questController.InventoryController : null);
                if (controller == null || controller.Inventory == null || condition == null ||
                    condition.target == null || condition.target.Length == 0 ||
                    string.IsNullOrEmpty(condition.target[0]))
                {
                    return 0;
                }

                int total = 0;
                IEnumerable<Item> items = controller.Inventory.GetAllItemByTemplate(condition.target[0]);
                if (items == null)
                {
                    return 0;
                }
                foreach (Weapon weapon in items.OfType<Weapon>())
                {
                    if (!weapon.MissingVitalParts.Any() &&
                        Inventory.IsWeaponFitsCondition(weapon, condition, false))
                    {
                        total++;
                    }
                }
                return total;
            }

            private static int CountItemStacks(IEnumerable<Item> items)
            {
                if (items == null)
                {
                    return 0;
                }

                long total = 0;
                foreach (Item item in items)
                {
                    if (item != null)
                    {
                        total += Math.Max(1, item.StackObjectsCount);
                    }
                }

                return total > int.MaxValue ? int.MaxValue : (int)total;
            }

            private bool TryCreateItem(string templateId, out Item item)
            {
                try
                {
                    ItemFactory factory = Singleton<ItemFactory>.Instance;
                    item = factory.GetPresetItem(templateId);
                    if (item != null)
                    {
                        item.StackObjectsCount = Row._model.RequiredCount;
                        return true;
                    }
                }
                catch (Exception ex)
                {
                    ObjectsPreviewPlugin.LogWarning(string.Format(
                        "Unable to create preview item template={0}: {1}",
                        templateId,
                        ex.Message));
                }

                item = null;
                return false;
            }

            private void InspectItem()
            {
                if (_item == null || ItemUiContext.Instance == null)
                {
                    Row.ShowCurrentTooltip();
                    return;
                }

                try
                {
                    // The hover panel must not remain above the original inspector after
                    // the latter has successfully opened.
                    UnifiedObjectiveTooltip.Hide();
                    var context = new DefaultItemContext(_item, EItemViewType.Quest);
                    var interactions = context.GetItemContextInteractions(null);
                    ItemUiContext.Instance.Inspect(context, interactions);
                }
                catch (Exception ex)
                {
                    // GetPresetItem creates a detached read-only preset. EFT opens the
                    // specification window first, then some weapon mod slot views ask the
                    // inventory controller whether the detached parent can be removed.
                    // That late owner check throws even though the inspector is already
                    // visible and usable; treating it as an open failure produced the
                    // misleading tooltip reported by users.
                    if (IsDetachedPreviewOwnerException(ex))
                    {
                        ObjectsPreviewPlugin.LogDebug(
                            "Original item inspector opened a detached preview preset; ignored its late owner check.");
                        UnifiedObjectiveTooltip.Hide();
                        return;
                    }
                    ObjectsPreviewPlugin.LogWarning("Unable to inspect objective item: " + ex);
                    Row.ShowMessageTooltip("无法打开原生物品详情，详细原因已写入日志。\n" + BuildItemTooltip());
                }
            }

            private static bool IsDetachedPreviewOwnerException(Exception exception)
            {
                for (Exception current = exception; current != null; current = current.InnerException)
                {
                    if (!string.IsNullOrEmpty(current.Message) &&
                        current.Message.IndexOf(
                            "Trying to get owner of discarded item",
                            StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        return true;
                    }
                }
                return false;
            }

            private string BuildItemTooltip()
            {
                if (_item == null)
                {
                    return Row._model != null ? Row._model.Description : string.Empty;
                }

                string localizedName;
                try
                {
                    localizedName = _item.Name.Localized(null);
                }
                catch
                {
                    localizedName = _item.Name;
                }

                string fir = Row._model.FoundInRaid
                    ? "\n" + UnifiedObjectiveTooltip.FirRequirementToken
                    : string.Empty;
                string more = Row._model.ItemTemplateIds.Count > 1
                    ? "\n可选物品：共 " + Row._model.ItemTemplateIds.Count + " 种，符合条件的数量合计"
                    : string.Empty;
                string action = Row.LocationView.BuildActionDetails();
                action += ItemRequirementFormatter.Build(Row._condition as ConditionItem,
                    _previewItems.Exists(item => item is IRecodableItem));
                if (Row._model.Action != null &&
                    (Row._model.Action.Kind == ObjectiveActionKind.LeaveItemAtLocation ||
                     Row._model.Action.Kind == ObjectiveActionKind.PlaceBeacon))
                    action += "\n仓库持有仅供备货参考，放置 / 安装后才计入任务进度";
                int matchingCount = CountMatchingInventoryItems();
                if (Row._model != null && Row._model.Kind == ObjectivePreviewKind.WeaponAssembly)
                {
                    return string.Format(
                        "{0}\n可提交：{1}/{2}\n{3}\n{4}{5}",
                        localizedName,
                        matchingCount,
                        Row._model.RequiredCount,
                        BuildWeaponAssemblyChecks(),
                        _usingRecommendedWeaponPreview
                            ? "双击查看推荐配装详情"
                            : "双击查看默认武器详情",
                        ItemDescriptionSuffix() + WeaponBuildDiagnosticsSuffix());
                }
                return string.Format(
                    "{0}{1}\n仓库符合 / 需求：{2} / {3}{4}{5}\n双击任务行物品格查看详情{6}",
                    localizedName,
                    action,
                    matchingCount,
                    Row._model.RequiredCount,
                    fir,
                    more,
                    ItemDescriptionSuffix());
            }

            private string ItemDescriptionSuffix()
            {
                return Row._model != null && !string.IsNullOrWhiteSpace(Row._model.Description)
                    ? "\n\n" + Row._model.Description.Trim()
                    : string.Empty;
            }

            private void ShowItemTooltip()
            {
                if (Row._input == null || Row._hostIcon == null || Row._view == null ||
                    _previewItems.Count <= 1)
                {
                    Row.ShowCurrentTooltip();
                    return;
                }

                var pages = new List<ObjectiveTooltipVisualPage>();
                for (int offset = 0; offset < _previewItems.Count; offset++)
                {
                    int index = (_previewItemIndex + offset) % _previewItems.Count;
                    Item previewItem = _previewItems[index];
                    if (previewItem == null) continue;
                    ItemIconCache.TryGet(previewItem.TemplateId, out Sprite sprite);
                    pages.Add(new ObjectiveTooltipVisualPage
                    {
                        Sprite = sprite,
                        TemplateId = previewItem.TemplateId,
                        Title = SafeItemName(previewItem)
                    });
                }

                UnifiedObjectiveTooltip.Show(
                    Row.BuildComposedTooltip(BuildItemTooltip()),
                    Row._hostIcon.rectTransform,
                    Row._view._description,
                    pages,
                    true);
            }

            private string BuildWeaponAssemblyChecks()
            {
                ConditionWeaponAssembly condition = Row._condition as ConditionWeaponAssembly;
                if (condition == null)
                {
                    return Row._model != null ? Row._model.Description : string.Empty;
                }

                Weapon candidate = FindBestAssemblyCandidate(condition, out int candidateCount);
                List<AssemblyCheckLine> checks = CreateAssemblyChecks(condition, candidate);
                int passed = 0;
                var rendered = new List<string>();
                for (int i = 0; i < checks.Count; i++)
                {
                    AssemblyCheckLine check = checks[i];
                    if (check.Passed)
                    {
                        passed++;
                        rendered.Add("<color=#80D85A>" + check.Text + "</color>");
                    }
                    else
                    {
                        rendered.Add(check.Text);
                    }
                }

                string header = candidate != null
                    ? string.Format("当前对比：{0}（仓库候选 {1} 把，达标 {2}/{3}）",
                        SafeItemName(candidate), candidateCount, passed, checks.Count)
                    : "仓库中没有目标枪械；参数尚无法达标判定";
                return header + (rendered.Count > 0 ? "\n" + string.Join("\n", rendered.ToArray()) : string.Empty);
            }

            private Weapon FindBestAssemblyCandidate(
                ConditionWeaponAssembly condition,
                out int candidateCount)
            {
                candidateCount = 0;
                InventoryController controller = Row._itemController as InventoryController;
                if (controller == null || controller.Inventory == null ||
                    condition.target == null || condition.target.Length == 0)
                {
                    return null;
                }

                Weapon best = null;
                int bestScore = -1;
                try
                {
                    IEnumerable<string> targetIds = condition.target
                        .Where(targetId => !string.IsNullOrEmpty(targetId))
                        .Distinct(StringComparer.OrdinalIgnoreCase);
                    foreach (string targetId in targetIds)
                    {
                        IEnumerable<Item> items = controller.Inventory.GetAllItemByTemplate(targetId);
                        if (items == null)
                        {
                            continue;
                        }
                        foreach (Item item in items)
                        {
                            Weapon weapon = item as Weapon;
                            if (weapon == null)
                            {
                                continue;
                            }
                            candidateCount++;
                            List<AssemblyCheckLine> checks = CreateAssemblyChecks(condition, weapon);
                            int score = checks.Count(check => check.Passed);
                            if (score > bestScore)
                            {
                                best = weapon;
                                bestScore = score;
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    ObjectsPreviewPlugin.LogWarning("Unable to evaluate WeaponAssembly inventory candidates: " + ex.Message);
                }
                return best;
            }

            private static List<AssemblyCheckLine> CreateAssemblyChecks(
                ConditionWeaponAssembly condition,
                Weapon weapon)
            {
                var checks = new List<AssemblyCheckLine>();
                AddAssemblyParameter(checks, "耐久", weapon != null ? weapon.Repairable.Durability : 0f,
                    condition.durability, weapon, string.Empty);
                AddAssemblyParameter(checks, "人机工效", weapon != null ? weapon.ErgonomicsTotal : 0f,
                    condition.ergonomics, weapon, string.Empty);
                AddAssemblyParameter(checks, "精度", weapon != null ? weapon.TotalAccuracy : 0f,
                    condition.baseAccuracy, weapon, string.Empty);
                AddAssemblyParameter(checks, "后坐力", weapon != null ? weapon.RecoilTotal : 0f,
                    condition.recoil, weapon, string.Empty);
                AddAssemblyParameter(checks, "枪口初速", weapon != null ? weapon.TotalVelocity : 0f,
                    condition.muzzleVelocity, weapon, " m/s");
                AddAssemblyParameter(checks, "重量", weapon != null ? weapon.TotalWeight : 0f,
                    condition.weight, weapon, " kg");
                AddAssemblyParameter(checks, "弹匣容量", weapon != null ? weapon.GetMaxMagazineCount() : 0f,
                    condition.magazineCapacity, weapon, string.Empty);
                AddAssemblyParameter(checks, "有效射程", weapon != null ? weapon.GetSightingRange() : 0f,
                    condition.effectiveDistance, weapon, " m");
                AddAssemblyParameter(checks, "空战术槽", weapon != null ? weapon.EmptyTacticalSlotCount : 0f,
                    condition.emptyTacticalSlot, weapon, string.Empty);

                IntVec2 size = weapon != null ? weapon.CalculateCellSize() : new IntVec2();
                AddAssemblyParameter(checks, "宽度", size.X, condition.width, weapon, " 格");
                AddAssemblyParameter(checks, "高度", size.Y, condition.height, weapon, " 格");

                bool vitalParts = weapon != null && !weapon.MissingVitalParts.Any();
                checks.Add(new AssemblyCheckLine("关键部件完整", vitalParts));

                if (condition.hasItemFromCategory != null)
                {
                    for (int i = 0; i < condition.hasItemFromCategory.Length; i++)
                    {
                        string categoryId = condition.hasItemFromCategory[i];
                        bool passed = weapon != null && Inventory.AllSlotsOfCategory(weapon, new[] { categoryId });
                        checks.Add(new AssemblyCheckLine(
                            "包含类别：" + SafeLocalize(categoryId + " Name"), passed));
                    }
                }
                if (condition.containsItems != null)
                {
                    for (int i = 0; i < condition.containsItems.Length; i++)
                    {
                        string templateId = condition.containsItems[i];
                        bool passed = weapon != null && Inventory.AllSlotsContainItem(weapon, new[] { templateId });
                        checks.Add(new AssemblyCheckLine(
                            "包含配件：" + SafeLocalize(templateId + " Name"), passed));
                    }
                }
                return checks;
            }

            private static void AddAssemblyParameter(
                List<AssemblyCheckLine> checks,
                string label,
                float current,
                WeaponAssemblyParameter parameter,
                Weapon weapon,
                string unit)
            {
                if (!IsMeaningfulAssemblyParameter(parameter))
                {
                    return;
                }
                bool passed = weapon != null && Inventory.Test(current, parameter, weapon, label, false);
                string currentText = weapon != null ? FormatAssemblyNumber(current) : "—";
                string text = string.Format(
                    "{0}：{1}{2} {3} {4}{2}",
                    label,
                    currentText,
                    unit,
                    CompareSymbol(parameter.compareMethod),
                    FormatAssemblyNumber(parameter.value));
                checks.Add(new AssemblyCheckLine(text, passed));
            }

            private static bool IsMeaningfulAssemblyParameter(WeaponAssemblyParameter parameter)
            {
                if (parameter == null)
                {
                    return false;
                }
                if (Mathf.Abs(parameter.value) > 0.0001f)
                {
                    return true;
                }
                return parameter.compareMethod == ECompareMethod.Equal ||
                       parameter.compareMethod == ECompareMethod.NotEqual ||
                       parameter.compareMethod == ECompareMethod.Less ||
                       parameter.compareMethod == ECompareMethod.LessOrEqual;
            }

            private static string CompareSymbol(ECompareMethod method)
            {
                return StatusObjectiveFormatter.CompareSymbol(method.ToString()).TrimEnd();
            }

            private static string FormatAssemblyNumber(float value)
            {
                return Mathf.Approximately(value, Mathf.Round(value))
                    ? Mathf.RoundToInt(value).ToString()
                    : value.ToString("0.##");
            }

            private static string SafeItemName(Item item)
            {
                if (item == null)
                {
                    return string.Empty;
                }
                try
                {
                    return item.Name.Localized(null);
                }
                catch
                {
                    return item.Name;
                }
            }

            private sealed class AssemblyCheckLine
            {
                internal readonly string Text;
                internal readonly bool Passed;

                internal AssemblyCheckLine(string text, bool passed)
                {
                    Text = text;
                    Passed = passed;
                }
            }
        }
    }
}
