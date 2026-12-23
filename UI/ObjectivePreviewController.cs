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
    internal sealed class ObjectivePreviewController : MonoBehaviour
    {
#if IL2CPP
        public ObjectivePreviewController(System.IntPtr pointer) : base(pointer) { }
#endif
        private const string PreviewHostName = "ObjectsPreview.PreviewHost";
        private const string ItemImageName = "ObjectsPreview.ItemImage";
        private const string CountTextName = "ObjectsPreview.Count";
        private const string LegacyFirTextName = "ObjectsPreview.Fir";
        private const string FirIconName = "ObjectsPreview.FirIcon";
        private const string MoreTextName = "ObjectsPreview.More";
        private const string TypeTextName = "ObjectsPreview.Type";
        private const string DoneTextName = "ObjectsPreview.Done";
        private const string BodyDiagramName = "ObjectsPreview.BodyDiagram";
        private const string KillIconName = "ObjectsPreview.KillIcon";
        private const string ActionIconName = "ObjectsPreview.ActionIcon";
        private const string ProgressIconName = "ObjectsPreview.ProgressIcon";
        private const string QuestBadgeIconName = "ObjectsPreview.QuestBadgeIcon";
        private const string SellBadgeIconName = "ObjectsPreview.SellBadgeIcon";
        private const string MapPinName = "ObjectsPreview.MapPin";
        private const string MapPinTextName = "ObjectsPreview.MapPinText";
        private const string BuildButtonName = "ObjectsPreview.BuildButton";
        private const string BuildButtonTextName = "ObjectsPreview.BuildButtonText";
        private const float PreviewSpacing = 8f;

        private static readonly HashSet<ObjectivePreviewController> Instances = new HashSet<ObjectivePreviewController>();

        private QuestObjectiveView _view;
        private Quest _quest;
        private Condition _condition;
        private QuestController _questController;
        private ItemController _itemController;
        private bool _inventoryDirty;
        // The IL2CPP wrapper exposes managed event accessors. Keep the same delegates for removal.
        private Action<AddItemEventArgs> _added;
        private Action<RemoveItemEventArgs> _removed;
        private Action<RefreshItemEventArgs> _refreshed;
        private ObjectivePreviewModel _model;
        private ObjectiveAreaPreview _areaPreview;
        private readonly List<ObjectiveTooltipVisualPage> _mapPreviewPages = new List<ObjectiveTooltipVisualPage>();
        private List<ObjectiveAreaPreview> _combatAreas = new List<ObjectiveAreaPreview>();
        private readonly List<ObjectiveAreaPreview> _artilleryAreas =
            new List<ObjectiveAreaPreview>();
        private Image _hostIcon;
        private Sprite _originalSprite;
        private Color _originalColor;
        private Image.Type _originalImageType;
        private bool _originalPreserveAspect;
        private bool _originalRaycastTarget;
        private bool _originalActiveSelf;
        private Vector2 _originalSizeDelta;
        private LayoutElement _layoutElement;
        private bool _ownsLayoutElement;
        private float _originalLayoutMinWidth;
        private float _originalLayoutPreferredWidth;
        private float _originalLayoutMinHeight;
        private float _originalLayoutPreferredHeight;
        private Outline _outline;
        private bool _ownsOutline;
        private bool _originalOutlineEnabled;
        private Color _originalOutlineColor;
        private Vector2 _originalOutlineDistance;
        private Image _itemImage;
        private Image _firIcon;
        private TMP_Text _countText;
        private TMP_Text _moreText;
        private TMP_Text _typeText;
        private TMP_Text _doneText;
        private Image _killIcon;
        private Image _actionIcon;
        private ObjectiveCellInput _input;
        private Image _mapPin;
        private ObjectiveCellInput _mapPinInput;
        private Image _buildButton;
        private ObjectiveCellInput _buildButtonInput;
        private Item _item;
        private int _bindVersion;
        private int _mapCandidateIndex;
        private readonly List<Item> _previewItems = new List<Item>();
        private int _previewItemIndex;
        private float _itemRotationElapsed;
        private bool _itemRotationPaused;
        private bool _usingRecommendedWeaponPreview;
        private WeaponBuildReport _weaponBuildReport;
        private bool _killIconPending;
        private Action<Sprite> _killIconCallback;
        private float _nextKillIconRetry;
        private bool _bodyIconPending;
        private float _nextBodyIconRetry;
        private GameObject _bodyDiagram;
        private bool _combatThumbnailShowsBody;
        private float _combatThumbnailRotationElapsed;
        private Image _progressIcon;
        private Image _questBadgeIcon;
        private Image _sellBadgeIcon;
        private bool _progressIconPending;
        private bool _progressIconRequestInFlight;
        private float _nextProgressIconRetry;
        private bool _sellIconPending;
        private bool _sellIconRequestInFlight;
        private float _nextSellIconRetry;
        private float _nextSellProgressRefresh;

        internal static void AttachOrRefresh(
            QuestObjectiveView view,
            Quest quest,
            Condition condition,
            QuestController questController,
            ItemController itemController)
        {
            if (view == null)
            {
                return;
            }

            ObjectivePreviewController controller = view.GetComponent<ObjectivePreviewController>();
            if (controller == null)
            {
                controller = view.gameObject.AddComponent<ObjectivePreviewController>();
            }
            controller.Bind(view, quest, condition, questController, itemController);
        }

        internal static void Release(QuestObjectiveView view)
        {
            ObjectivePreviewController controller = view != null ? view.GetComponent<ObjectivePreviewController>() : null;
            if (controller != null)
            {
                controller.ReleaseBinding();
            }
        }

        internal static void RefreshAll()
        {
            var snapshot = new List<ObjectivePreviewController>(Instances);
            for (int i = 0; i < snapshot.Count; i++)
            {
                ObjectivePreviewController controller = snapshot[i];
                if (controller != null && controller._view != null)
                {
                    controller.Bind(
                        controller._view,
                        controller._quest,
                        controller._condition,
                        controller._questController,
                        controller._itemController);
                }
            }
        }

        internal static void Shutdown()
        {
            var snapshot = new List<ObjectivePreviewController>(Instances);
            for (int i = 0; i < snapshot.Count; i++)
            {
                if (snapshot[i] != null)
                {
                    snapshot[i].ReleaseBinding();
                }
            }
            Instances.Clear();
        }

        private void ReleaseBinding()
        {
            Instances.Remove(this);
            ResetPresentation();
            _view = null;
            _quest = null;
            _condition = null;
            _questController = null;
            _itemController = null;
        }

        private void OnDestroy()
        {
            // Unity can destroy a scene without calling QuestObjectiveView.Close.
            Instances.Remove(this);
            _bindVersion++;
            UnsubscribeInventoryEvents();
        }

        private void Update()
        {
            if (_model == null) return;
            // One inventory operation can raise several events for the same row.
            if (_inventoryDirty)
            {
                _inventoryDirty = false;
                RefreshInventoryProgress();
            }
            if (_model != null && _model.Kind == ObjectivePreviewKind.Kill &&
                _killIconPending && Time.unscaledTime >= _nextKillIconRetry)
            {
                RequestKillIcon();
            }
            if (_model != null &&
                (_model.Kind == ObjectivePreviewKind.Shot ||
                 BodyPartDiagramFactory.HasKillBodyPartRequirement(_model)) &&
                _bodyIconPending && Time.unscaledTime >= _nextBodyIconRetry)
            {
                RequestBodyDiagram();
            }
            if (_model != null &&
                (_model.Kind == ObjectivePreviewKind.Progress ||
                 _model.Kind == ObjectivePreviewKind.Quest) &&
                _progressIconPending && !_progressIconRequestInFlight &&
                Time.unscaledTime >= _nextProgressIconRetry)
            {
                RequestProgressIcon();
            }
            if (_model != null && _model.Kind == ObjectivePreviewKind.Sell &&
                _sellIconPending && !_sellIconRequestInFlight &&
                Time.unscaledTime >= _nextSellIconRetry)
            {
                RequestSellIcon();
            }
            if (_model != null && _model.Kind == ObjectivePreviewKind.Sell &&
                Time.unscaledTime >= _nextSellProgressRefresh)
            {
                RefreshSellProgress();
                _nextSellProgressRefresh = Time.unscaledTime + 0.5f;
            }
            if (_model != null && _model.Kind == ObjectivePreviewKind.Arena &&
                Time.unscaledTime >= _nextSellProgressRefresh)
            {
                RefreshArenaProgress();
                _nextSellProgressRefresh = Time.unscaledTime + 0.5f;
            }
            if (_model != null && _model.Kind == ObjectivePreviewKind.Special &&
                Time.unscaledTime >= _nextSellProgressRefresh)
            {
                RefreshSpecialProgress();
                _nextSellProgressRefresh = Time.unscaledTime + 0.5f;
            }

            UpdateCombatThumbnailRotation();

            if (_model == null || (_model.Kind != ObjectivePreviewKind.Item &&
                _model.Kind != ObjectivePreviewKind.WeaponAssembly) ||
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

        private void Bind(
            QuestObjectiveView view,
            Quest quest,
            Condition condition,
            QuestController questController,
            ItemController itemController)
        {
            ResetPresentation();
            Instances.Add(this);
            _view = view;
            _quest = quest;
            _condition = condition;
            _questController = questController;
            _itemController = itemController;
            if (!Settings.Enabled || _view == null || _view._icon == null)
            {
                return;
            }

            _model = ObjectiveClassifier.Classify(quest, condition);
            ObjectiveGuideProvider.Apply(_model);
            _mapCandidateIndex = 0;
            _hostIcon = EnsurePreviewHost(_view._icon);
            if (_hostIcon == null)
            {
                return;
            }

            CaptureOriginalState();

            switch (_model.Kind)
            {
                case ObjectivePreviewKind.Item:
                    BindItemPreview();
                    break;
                case ObjectivePreviewKind.Map:
                    BindMapPreview();
                    break;
                case ObjectivePreviewKind.Action:
                    BindActionPreview();
                    break;
                case ObjectivePreviewKind.Kill:
                    BindCombatPreview(false);
                    break;
                case ObjectivePreviewKind.Shot:
                    BindCombatPreview(true);
                    break;
                case ObjectivePreviewKind.WeaponAssembly:
                    BindWeaponAssemblyPreview();
                    break;
                case ObjectivePreviewKind.Progress:
                    BindProgressPreview();
                    break;
                case ObjectivePreviewKind.Quest:
                    BindQuestPreview();
                    break;
                case ObjectivePreviewKind.Arena:
                    BindArenaPreview();
                    break;
                case ObjectivePreviewKind.Special:
                    BindSpecialPreview();
                    break;
                case ObjectivePreviewKind.Sell:
                    BindSellPreview();
                    break;
                case ObjectivePreviewKind.Status:
                    BindStatusPreview();
                    break;
                default:
                    BindInfoPreview();
                    break;
            }

            ObjectsPreviewPlugin.LogDebug(string.Format(
                "Bound preview quest={0}, condition={1}, kind={2}, targets={3}",
                _model.QuestId,
                _model.ConditionId,
                _model.Kind,
                _model.ItemTemplateIds.Count));
        }

        private void BindItemPreview()
        {
            _usingRecommendedWeaponPreview = false;
            _previewItems.Clear();
            for (int i = 0; i < _model.ItemTemplateIds.Count; i++)
            {
                if (TryCreateItem(_model.ItemTemplateIds[i], out Item previewItem))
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
                BindInfoPreview();
                return;
            }

            _previewItemIndex = 0;
            _itemRotationElapsed = 0f;
            _itemRotationPaused = false;
            _item = _previewItems[0];
            PrepareRewardStyleCell();
            ApplyFirIcon();
            RefreshItemRotationIndicator();

            _input.Configure(
                ShowItemTooltip,
                InspectItem,
                () => BuildComposedTooltip(BuildItemTooltip()),
                OnItemPointerEnter,
                OnItemPointerExit);
            PrepareMapPin(ShouldForceMapPinForAction());
            SubscribeInventoryEvents();
            RefreshInventoryProgress();
            int version = _bindVersion;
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
            if (_model != null && _model.WeaponBuild != null)
            {
                try
                {
                    Item recommendedBuild = WeaponBuildLauncher.CreateRecommendedBuild(
                        _model.WeaponBuild,
                        out _weaponBuildReport);
                    if (recommendedBuild != null)
                    {
                        _previewItems.Add(recommendedBuild);
                        _usingRecommendedWeaponPreview = true;
                        recommendationRendered = true;
                        ObjectsPreviewPlugin.LogDebug(string.Format(
                            "Prepared recommended WeaponAssembly preview quest={0}: installed={1}, unresolved={2}",
                            _model.QuestId,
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
            if (_model != null && _model.WeaponBuild != null)
            {
                PrepareBuildButton();
            }
        }

        private void RequestItemInstanceIcon(Item item, int version)
        {
            ItemIconCache.RequestInstance(item, sprite =>
            {
                if (this == null || version != _bindVersion || _itemImage == null || _item != item)
                    return;
                if (sprite != null)
                {
                    _itemImage.sprite = sprite;
                    _itemImage.color = Color.white;
                    _itemImage.enabled = true;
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
            GameObject buttonObject = EnsureAuxiliaryButton(BuildButtonName);

            float cellSize = Mathf.Max(1f, _hostIcon.rectTransform.sizeDelta.x);
            float buttonSize = ObjectiveButtonLayout.ButtonSize(cellSize);

            _buildButton = buttonObject.GetComponent<Image>();
            _buildButton.sprite = null;
            _buildButton.color = new Color(0.25f, 0.20f, 0.11f, 0.97f);
            _buildButton.raycastTarget = true;
            _buildButton.enabled = true;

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
            if (_view._description != null)
            {
                text.font = _view._description.font;
            }
            text.text = "⚙";
            text.fontSize = buttonSize * 0.64f;
            text.alignment = TextAlignmentOptions.Center;
            text.color = new Color(0.96f, 0.83f, 0.42f, 1f);
            text.raycastTarget = false;

            _buildButtonInput = buttonObject.GetComponent<ObjectiveCellInput>();
            if (_buildButtonInput == null)
            {
                _buildButtonInput = buttonObject.AddComponent<ObjectiveCellInput>();
            }
            _buildButtonInput.Configure(OpenRecommendedBuild, OpenRecommendedBuild, BuildWeaponBuildTooltip,
                OnBuildButtonEnter, OnItemPointerExit);
            buttonObject.SetActive(true);
            ReflowAuxiliaryButtons();
        }

        private void OnBuildButtonEnter()
        {
            _itemRotationPaused = true;
            if (_buildButtonInput != null)
            {
                _buildButtonInput.ShowTooltip();
            }
        }

        private void OpenRecommendedBuild()
        {
            if (_model == null || _model.WeaponBuild == null)
            {
                return;
            }
            if (!WeaponBuildLauncher.TryOpen(_model.WeaponBuild, _itemController, out string message))
            {
                ShowMessageTooltip(message);
            }
        }

        private string BuildWeaponBuildTooltip()
        {
            WeaponBuildRecommendation recommendation = _model != null ? _model.WeaponBuild : null;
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
            if (this == null || version != _bindVersion || sprite == null || _itemImage == null)
            {
                return;
            }

            if (_item != null && _item.TemplateId == templateId)
            {
                _itemImage.sprite = sprite;
                _itemImage.color = Color.white;
                _itemImage.enabled = true;
                ApplyFirIcon();
                _itemRotationElapsed = 0f;
            }
        }

        private void OnItemPointerEnter()
        {
            _itemRotationPaused = true;
            ShowItemTooltip();
        }

        private void OnItemPointerExit()
        {
            _itemRotationPaused = false;
            _itemRotationElapsed = 0f;
        }

        private void PrepareMapPin(bool forceAvailable = false)
        {
            if (!forceAvailable && !DynamicMapsBridge.CanOfferLocations(_condition))
            {
                SetChildActive(MapPinName, false);
                _mapPin = null;
                _mapPinInput = null;
                return;
            }

            GameObject pinObject = EnsureAuxiliaryButton(MapPinName);

            // Independent sibling hit areas avoid nested item/map pointer events.
            float cellSize = _hostIcon.rectTransform.sizeDelta.x;
            if (cellSize <= 0f)
            {
                cellSize = Settings.CellSize;
            }

            float pinSize = ObjectiveButtonLayout.ButtonSize(cellSize);

            _mapPin = pinObject.GetComponent<Image>();
            _mapPin.sprite = null;
            _mapPin.color = new Color(0.16f, 0.22f, 0.19f, 0.95f);
            _mapPin.type = Image.Type.Simple;
            _mapPin.preserveAspect = false;
            _mapPin.raycastTarget = true;
            _mapPin.enabled = true;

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
            if (_view._description != null)
            {
                pinText.font = _view._description.font;
            }

            pinText.text = "◎";
            pinText.fontSize = pinSize * 0.62f;
            pinText.alignment = TextAlignmentOptions.Center;
            pinText.color = new Color(0.78f, 0.95f, 0.82f, 0.95f);
            pinText.raycastTarget = false;

            _mapPinInput = pinObject.GetComponent<ObjectiveCellInput>();
            if (_mapPinInput == null)
            {
                _mapPinInput = pinObject.AddComponent<ObjectiveCellInput>();
            }

            _mapPinInput.Configure(FocusMap, FocusMap,
                () => BuildComposedTooltip(BuildLocationPreviewTooltip()),
                OnMapPinEnter, OnMapPinExit, () => _mapPreviewPages);

            pinObject.SetActive(true);
            ReflowAuxiliaryButtons();
        }

        private GameObject EnsureAuxiliaryButton(string name)
        {
            Transform parent = _hostIcon.transform.parent;
            Transform slot = parent.Find(name + ".Slot");
            if (slot == null)
            {
                slot = RuntimeApi.Create(name + ".Slot", typeof(RectTransform)).transform;
                slot.SetParent(parent, false);
            }
            Transform existing = slot.Find(name) ?? parent.Find(name) ?? _hostIcon.transform.Find(name);
            GameObject button = existing != null ? existing.gameObject :
                RuntimeApi.Create(name, typeof(RectTransform), typeof(Image));
            button.transform.SetParent(slot, false);
            slot.gameObject.SetActive(true);
            return button;
        }

        private void ReflowAuxiliaryButtons()
        {
            int column = 0;
            if (_buildButton != null && _buildButton.gameObject.activeSelf)
                PositionAuxiliaryButton(_buildButton.rectTransform, column++);
            if (_mapPin != null && _mapPin.gameObject.activeSelf)
                PositionAuxiliaryButton(_mapPin.rectTransform, column);
        }

        private void PositionAuxiliaryButton(RectTransform button, int column)
        {
            RectTransform host = _hostIcon.rectTransform;
            RectTransform slot = (RectTransform)button.parent;
            float size = ObjectiveButtonLayout.ButtonSize(host.sizeDelta.x);
            slot.localScale = host.localScale;
            slot.localRotation = host.localRotation;
            slot.anchorMin = host.anchorMin;
            slot.anchorMax = host.anchorMax;
            slot.pivot = new Vector2(0.5f, 0.5f);
            slot.sizeDelta = new Vector2(size, size);
            button.anchorMin = button.anchorMax = new Vector2(0f, 0.5f);
            button.pivot = new Vector2(0f, 0.5f);
            button.anchoredPosition = Vector2.zero;
            button.sizeDelta = new Vector2(size, size);
            int reference = Mathf.Max(0, host.GetSiblingIndex() - column);
            slot.SetSiblingIndex(slot.GetSiblingIndex() < reference ? Mathf.Max(0, reference - 1) : reference);
            if (host.parent.GetComponent<LayoutGroup>() != null)
            {
                LayoutElement layout = slot.GetComponent<LayoutElement>() ?? slot.gameObject.AddComponent<LayoutElement>();
                layout.minWidth = layout.preferredWidth = size + ObjectiveButtonLayout.Gap;
                layout.minHeight = layout.preferredHeight = size;
                layout.flexibleWidth = layout.flexibleHeight = 0f;
            }
            else
            {
                slot.anchoredPosition = ObjectiveButtonLayout.SideButtonCenter(
                    host.anchoredPosition, host.sizeDelta, host.pivot, size, column);
            }
        }

        private bool ShouldForceMapPinForAction()
        {
            return DynamicMapsBridge.IsAvailable &&
                _model != null &&
                _model.Action != null &&
                _model.Action.ZoneIds.Count > 0 &&
                _model.MapInternalNames.Count > 0;
        }

        private void OnMapPinEnter()
        {
            _itemRotationPaused = true;
            if (_mapPinInput != null)
            {
                _mapPinInput.ShowTooltip();
            }
        }

        private void OnMapPinExit()
        {
            _itemRotationPaused = false;
            _itemRotationElapsed = 0f;
        }

        private void ApplyCurrentPreviewItem()
        {
            if (_previewItemIndex < 0 || _previewItemIndex >= _previewItems.Count || _itemImage == null)
            {
                return;
            }

            _item = _previewItems[_previewItemIndex];
            RefreshItemRotationIndicator();
            PrefetchUpcomingItems();
            if (ItemIconCache.TryGet(_item.TemplateId, out Sprite sprite))
            {
                _itemImage.sprite = sprite;
                _itemImage.color = Color.white;
                _itemImage.enabled = true;
            }
            else
            {
                _itemImage.sprite = null;
                _itemImage.enabled = false;
                int version = _bindVersion;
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
            if (_moreText == null)
            {
                return;
            }

            _moreText.text = _previewItems.Count > 1
                ? string.Format("{0}/{1}", _previewItemIndex + 1, _previewItems.Count)
                : string.Empty;
        }

        private void BindMapPreview()
        {
            if (!DynamicMapsBridge.IsAvailable)
            {
                BindActionPreview();
                return;
            }

            PrepareTypeButton(GetActionSymbol(true), GetActionBackground(true));
            ApplyNativeActionIcon();
            _input.Configure(FocusMap, FocusMap,
                () => BuildComposedTooltip(BuildLocationPreviewTooltip()),
                tooltipVisualPages: () => _mapPreviewPages);
        }

        private void BindActionPreview()
        {
            PrepareTypeButton(GetActionSymbol(false), GetActionBackground(false));
            ApplyNativeActionIcon();
            _input.Configure(ShowCurrentTooltip, null,
                () => BuildComposedTooltip(
                    IsTravelPreview ? BuildTravelTooltip() : BuildActionTooltip()),
                tooltipVisualPages: () => _mapPreviewPages);
        }

        private bool IsTravelPreview => _model != null && _model.Action != null &&
            _model.Action.Kind == ObjectiveActionKind.Extraction;

        private string BuildLocationPreviewTooltip()
        {
            if (IsTravelPreview) return BuildTravelTooltip();
            _mapPreviewPages.Clear();
            if (_artilleryAreas.Count > 0)
            {
                foreach (ObjectiveAreaPreview area in _artilleryAreas) AddMapPreviewPage(area);
            }
            else if (_model != null && _model.Combat != null && _model.Combat.ZoneIds.Count > 0 &&
                AreaGeometryProvider.TryResolveAll(_model.Combat.ZoneIds, _model.MapInternalNames,
                    out List<ObjectiveAreaPreview> areas))
            {
                foreach (ObjectiveAreaPreview area in areas) AddMapPreviewPage(area);
            }
            else
            {
                List<string> spatialZones = Conditions.SpatialObjectiveResolver.GetZoneIds(_condition);
                if (spatialZones.Count > 0 &&
                    !StaticObjectiveLocationProvider.TryGetLocations(_condition, out _) &&
                    AreaGeometryProvider.TryResolveAll(spatialZones,
                        _model != null ? _model.MapInternalNames : null, out List<ObjectiveAreaPreview> spatialAreas))
                {
                    foreach (ObjectiveAreaPreview area in spatialAreas) AddMapPreviewPage(area);
                    return BuildMapTooltip();
                }
                foreach (ObjectiveMapPreviewPoint point in DynamicMapsBridge.GetObjectivePreviewPoints(
                    _quest, _condition, _model != null ? _model.MapInternalNames : null))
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
                    _condition, _model.MapInternalNames))
                {
                    AddMapPreviewPage(AreaMapPreviewFactory.CreateExtractionMarker(point));
                }
            }
            if (_mapPreviewPages.Count == 0)
            {
                return DynamicMapsBridge.IsAvailable ? BuildMapTooltip() : BuildActionTooltip();
            }
            bool transit = _model.Action.ExitStatuses.Exists(status =>
                string.Equals(status, "Transit", StringComparison.OrdinalIgnoreCase));
            return "地图要求：" + DynamicMapsBridge.BuildMapDisplayNames(_model.MapInternalNames) +
                "\n地图收录" + (transit ? "转移点：" : "撤离点：") + _mapPreviewPages.Count + " 个" +
                (_mapPreviewPages.Count > 1 ? "，左侧自动轮播" : string.Empty) +
                "\n开放情况取决于出生点、阵营及撤离条件。\n" + BuildActionTooltip();
        }

        private Color GetActionBackground(bool mapFallback)
        {
            if (_model != null && _model.Action != null &&
                _model.Action.Kind == ObjectiveActionKind.Extraction)
            {
                return new Color(0.12f, 0.29f, 0.17f, 0.96f);
            }

            return mapFallback
                ? new Color(0.22f, 0.27f, 0.24f, 0.96f)
                : new Color(0.24f, 0.22f, 0.18f, 0.96f);
        }

        private void ApplyNativeActionIcon()
        {
            if (_model == null || _model.Action == null ||
                _model.Action.Kind != ObjectiveActionKind.Extraction ||
                !ExitIconResolver.TryGetSprite(out Sprite sprite))
            {
                return;
            }

            _actionIcon = EnsureImage(ActionIconName, 4f);
            _actionIcon.sprite = sprite;
            _actionIcon.color = Color.white;
            _actionIcon.preserveAspect = true;
            _actionIcon.raycastTarget = false;
            _actionIcon.enabled = true;
            if (_typeText != null)
            {
                _typeText.gameObject.SetActive(false);
            }
        }

        private string GetActionSymbol(bool mapFallback)
        {
            if (_model == null || _model.Action == null)
            {
                return mapFallback ? "◎" : "i";
            }

            switch (_model.Action.Kind)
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

        private void BindInfoPreview()
        {
            PrepareTypeButton("i", new Color(0.20f, 0.20f, 0.20f, 0.94f));
            _input.Configure(ShowCurrentTooltip, null, () => BuildComposedTooltip(
                _model != null ? _model.Description : string.Empty));
        }

        private void BindStatusPreview()
        {
            PrepareTypeButton(
                "状态",
                new Color(0.24f, 0.15f, 0.13f, 0.96f),
                Settings.ProgressCellSize);

            Sprite questIcon = TryGetNativeQuestIcon();
            Sprite nativeIcon;
            if (!HealthEffectIconResolver.TryGetPrimaryStatusSprite(
                _model.Status,
                questIcon,
                out nativeIcon))
            {
                nativeIcon = questIcon;
            }
            if (nativeIcon != null)
            {
                _actionIcon = EnsureImage(ActionIconName, 4f);
                _actionIcon.sprite = nativeIcon;
                _actionIcon.color = new Color(0.92f, 0.84f, 0.66f, 1f);
                _actionIcon.preserveAspect = true;
                _actionIcon.raycastTarget = false;
                _actionIcon.enabled = true;
                if (_typeText != null)
                {
                    _typeText.gameObject.SetActive(false);
                }
            }

            _input.Configure(ShowCurrentTooltip, null, () => BuildComposedTooltip(BuildStatusTooltip()));
        }

        private string BuildStatusTooltip()
        {
            string details = _model != null
                ? StatusObjectiveFormatter.Build(_model.Status, true)
                : string.Empty;
            string description = _model != null ? _model.Description : string.Empty;
            return "状态条件" +
                (string.IsNullOrEmpty(details) ? string.Empty : "\n" + details) +
                BuildFailureDetails() +
                (string.IsNullOrEmpty(description) ? string.Empty : "\n\n" + description);
        }

        private void BindProgressPreview()
        {
            string fallback;
            Color background;
            switch (_model.Progress.Kind)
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
                    fallback = _model.Progress.Kind == ProgressObjectiveKind.Level ? "等" : "转";
                    background = new Color(0.24f, 0.16f, 0.27f, 0.96f);
                    break;
                default:
                    fallback = "⌂";
                    background = new Color(0.17f, 0.24f, 0.19f, 0.96f);
                    break;
            }

            PrepareTypeButton(fallback, background, Settings.ProgressCellSize);
            _progressIcon = EnsureImage(ProgressIconName, 2f);
            _progressIcon.sprite = null;
            _progressIcon.color = Color.white;
            _progressIcon.preserveAspect = true;
            _progressIcon.raycastTarget = false;
            _progressIcon.enabled = false;
            _progressIconPending = true;
            if (_model.Progress.Kind == ProgressObjectiveKind.Level ||
                _model.Progress.Kind == ProgressObjectiveKind.PrestigeLevel)
            {
                ApplyProgressIcon(TryGetNativeQuestIcon(), _bindVersion);
            }
            RequestProgressIcon();
            Action openDestination = _model.Progress.Kind == ProgressObjectiveKind.HideoutArea ||
                _model.Progress.Kind == ProgressObjectiveKind.TraderLoyalty ||
                _model.Progress.Kind == ProgressObjectiveKind.TraderStanding
                ? (Action)OpenProgressDestination
                : null;
            _input.Configure(ShowCurrentTooltip, openDestination,
                () => BuildComposedTooltip(BuildProgressTooltip()));
        }

        private void BindQuestPreview()
        {
            float previewSize = Settings.ProgressCellSize;
            PrepareTypeButton(string.Empty, new Color(0.18f, 0.21f, 0.24f, 0.96f), previewSize);

            _progressIcon = EnsureImage(ProgressIconName, 2f);
            _progressIcon.sprite = null;
            _progressIcon.color = Color.white;
            _progressIcon.preserveAspect = true;
            _progressIcon.raycastTarget = false;
            _progressIcon.enabled = false;

            QuestObjectiveState initialState = QuestObjectiveResolver.Resolve(
                _model != null ? _model.Quest : null,
                _questController,
                _model != null ? _model.Description : null);
            Sprite initialFallback = initialState != null && initialState.QuestSprite != null
                ? initialState.QuestSprite
                : TryGetNativeQuestIcon();
            if (initialFallback != null)
            {
                ApplyQuestIcon(initialFallback, _bindVersion);
            }

            _questBadgeIcon = EnsureImage(QuestBadgeIconName, 0f);
            RectTransform badgeRect = _questBadgeIcon.rectTransform;
            badgeRect.anchorMin = Vector2.zero;
            badgeRect.anchorMax = Vector2.zero;
            badgeRect.pivot = Vector2.zero;
            float badgeSize = Mathf.Clamp(previewSize * 0.30f, 12f, 19f);
            badgeRect.sizeDelta = new Vector2(badgeSize, badgeSize);
            badgeRect.anchoredPosition = new Vector2(1f, 1f);
            _questBadgeIcon.sprite = TryGetNativeQuestIcon();
            _questBadgeIcon.color = new Color(0.96f, 0.83f, 0.42f, 1f);
            _questBadgeIcon.preserveAspect = true;
            _questBadgeIcon.raycastTarget = false;
            _questBadgeIcon.enabled = _questBadgeIcon.sprite != null;

            _progressIconPending = true;
            RequestProgressIcon();
            _input.Configure(ShowCurrentTooltip, OpenQuestTrader,
                () => BuildComposedTooltip(BuildQuestTooltip()));
        }

        private void BindArenaPreview()
        {
            float previewSize = Settings.ProgressCellSize;
            PrepareTypeButton("竞", new Color(0.13f, 0.18f, 0.25f, 0.96f), previewSize);

            Sprite nativeIcon = TryGetNativeQuestIcon();
            if (nativeIcon != null)
            {
                _actionIcon = EnsureImage(ActionIconName, 3f);
                _actionIcon.sprite = nativeIcon;
                _actionIcon.color = Color.white;
                _actionIcon.preserveAspect = true;
                _actionIcon.raycastTarget = false;
                _actionIcon.enabled = true;
                if (_typeText != null)
                {
                    _typeText.gameObject.SetActive(false);
                }
            }

            _countText = EnsureText(
                CountTextName,
                _view._description,
                TextAlignmentOptions.BottomRight,
                Mathf.Clamp(previewSize * 0.22f, 10f, 14f),
                Color.white);
            RefreshArenaProgress();
            _nextSellProgressRefresh = Time.unscaledTime + 0.5f;
            _input.Configure(ShowCurrentTooltip, null, () => BuildComposedTooltip(BuildArenaTooltip()));
        }

        private void RefreshArenaProgress()
        {
            if (_countText == null || _model == null || _model.Kind != ObjectivePreviewKind.Arena)
            {
                return;
            }
            _countText.text = string.Format(
                "{0}/{1}",
                Math.Floor(GetConditionProgress()),
                Math.Max(1, _model.RequiredCount));
        }

        private string BuildArenaTooltip()
        {
            if (_model == null || _model.Arena == null)
            {
                return string.Empty;
            }

            var lines = new List<string>
            {
                "竞技场目标",
                "允许模式：" + ArenaObjectiveFormatter.BuildModes(_model.Arena),
                string.Format(
                    "当前进度：{0}/{1}",
                    Math.Floor(GetConditionProgress()),
                    Math.Max(1, _model.RequiredCount))
            };
            lines.AddRange(ArenaObjectiveFormatter.BuildPlacementLines(_model.Arena));
            if (!string.IsNullOrEmpty(_model.Description))
            {
                lines.Add(string.Empty);
                lines.Add(_model.Description);
            }
            return string.Join("\n", lines.ToArray());
        }

        private void BindSpecialPreview()
        {
            float previewSize = Settings.ProgressCellSize;
            bool artillery = _model.Special.Kind == SpecialObjectiveKind.UnderArtilleryFire;
            PrepareTypeButton(
                artillery ? "炮" : "进",
                artillery
                    ? new Color(0.28f, 0.16f, 0.10f, 0.96f)
                    : new Color(0.16f, 0.20f, 0.24f, 0.96f),
                previewSize);

            Sprite nativeIcon = TryGetNativeQuestIcon();
            if (nativeIcon != null)
            {
                _actionIcon = EnsureImage(ActionIconName, 3f);
                _actionIcon.sprite = nativeIcon;
                _actionIcon.color = artillery
                    ? new Color(0.96f, 0.72f, 0.36f, 1f)
                    : Color.white;
                _actionIcon.preserveAspect = true;
                _actionIcon.raycastTarget = false;
                _actionIcon.enabled = true;
                if (_typeText != null)
                {
                    _typeText.gameObject.SetActive(false);
                }
            }

            _countText = EnsureText(
                CountTextName,
                _view._description,
                TextAlignmentOptions.BottomRight,
                Mathf.Clamp(previewSize * 0.22f, 10f, 14f),
                Color.white);
            RefreshSpecialProgress();
            _nextSellProgressRefresh = Time.unscaledTime + 0.5f;
            if (artillery)
            {
                _artilleryAreas.Clear();
                if (ArtilleryAreaProvider.TryResolveAll(
                    out List<ObjectiveAreaPreview> resolvedAreas))
                {
                    _artilleryAreas.AddRange(resolvedAreas);
                    _areaPreview = _artilleryAreas[0];
                    if (DynamicMapsBridge.IsAvailable)
                    {
                        PrepareMapPin(true);
                    }
                }
                _input.Configure(
                    ShowArtilleryTooltip,
                    null,
                    () => BuildComposedTooltip(BuildSpecialTooltip()),
                    ShowArtilleryTooltip,
                    HideArtilleryTooltip);
            }
            else
            {
                _input.Configure(ShowCurrentTooltip, null,
                    () => BuildComposedTooltip(BuildSpecialTooltip()));
            }
        }

        private void RefreshSpecialProgress()
        {
            if (_countText == null || _model == null || _model.Kind != ObjectivePreviewKind.Special)
            {
                return;
            }
            _countText.text = string.Format(
                "{0}/{1}",
                Math.Floor(GetConditionProgress()),
                Math.Max(1, _model.RequiredCount));
        }

        private string BuildSpecialTooltip()
        {
            if (_model == null || _model.Special == null)
            {
                return string.Empty;
            }

            bool artillery = _model.Special.Kind == SpecialObjectiveKind.UnderArtilleryFire;
            string title = artillery ? "特殊环境条件" : "系统进度目标";
            string requirement = artillery
                ? "要求：处于炮击影响范围内"
                : string.Format(
                    "当前值：{0} / 要求：{1} {2}",
                    Math.Floor(GetConditionProgress()),
                    ProgressObjectiveResolver.CompareSymbol(_model.Special.CompareMethod),
                    _model.Special.RequiredValue.ToString("0.##"));
            return string.Format(
                "{0}\n{1}\n当前进度：{2}/{3}{4}",
                title,
                requirement,
                Math.Floor(GetConditionProgress()),
                Math.Max(1, _model.RequiredCount),
                string.IsNullOrEmpty(_model.Description)
                    ? string.Empty
                    : "\n\n" + _model.Description);
        }

        private void ShowArtilleryTooltip()
        {
            if (_model == null || _hostIcon == null || _view == null)
            {
                return;
            }
            AreaObjectiveTooltip.Show(
                BuildComposedTooltip(BuildSpecialTooltip()),
                _view._description,
                _hostIcon.rectTransform,
                TryGetNativeQuestIcon(),
                _artilleryAreas);
        }

        private static void HideArtilleryTooltip()
        {
            AreaObjectiveTooltip.Hide();
        }

        private void BindSellPreview()
        {
            float previewSize = Settings.ProgressCellSize;
            PrepareTypeButton("售", new Color(0.22f, 0.20f, 0.14f, 0.96f), previewSize);
            _progressIcon = EnsureImage(ProgressIconName, 1f);
            _progressIcon.sprite = null;
            _progressIcon.color = Color.white;
            _progressIcon.preserveAspect = true;
            _progressIcon.raycastTarget = false;
            _progressIcon.enabled = false;

            _sellBadgeIcon = EnsureImage(SellBadgeIconName, 0f);
            RectTransform badgeRect = _sellBadgeIcon.rectTransform;
            badgeRect.anchorMin = Vector2.zero;
            badgeRect.anchorMax = Vector2.zero;
            badgeRect.pivot = Vector2.zero;
            float badgeSize = Mathf.Clamp(previewSize * 0.28f, 11f, 18f);
            badgeRect.sizeDelta = new Vector2(badgeSize, badgeSize);
            badgeRect.anchoredPosition = new Vector2(1f, 1f);
            _sellBadgeIcon.sprite = TryGetNativeQuestIcon();
            _sellBadgeIcon.color = new Color(0.96f, 0.83f, 0.42f, 1f);
            _sellBadgeIcon.preserveAspect = true;
            _sellBadgeIcon.raycastTarget = false;
            _sellBadgeIcon.enabled = _sellBadgeIcon.sprite != null;

            _countText = EnsureText(
                CountTextName,
                _view._description,
                TextAlignmentOptions.BottomRight,
                Mathf.Clamp(previewSize * 0.22f, 10f, 14f),
                Color.white);
            RefreshSellProgress();
            _nextSellProgressRefresh = Time.unscaledTime + 0.5f;
            _sellIconPending = true;
            RequestSellIcon();
            _input.Configure(ShowCurrentTooltip, OpenSellTrader,
                () => BuildComposedTooltip(BuildSellTooltip()));
        }

        private Sprite TryGetNativeQuestIcon()
        {
            try
            {
                return EFTHardSettings.Instance != null &&
                    EFTHardSettings.Instance.StaticIcons != null
                    ? EFTHardSettings.Instance.StaticIcons.GetQuestIcon(_condition)
                    : null;
            }
            catch
            {
                return null;
            }
        }

        private void RequestSellIcon()
        {
            _nextSellIconRetry = Time.unscaledTime + 1f;
            if (_model == null || _model.Sell == null || _progressIcon == null)
            {
                return;
            }

            ProgressObjectivePreview traderPreview = CreateSellTraderPreview();
            if (ProgressObjectiveResolver.TryGetIcon(traderPreview, out Sprite cached))
            {
                ApplySellIcon(cached, _bindVersion);
                return;
            }

            _sellIconRequestInFlight = true;
            int version = _bindVersion;
            ProgressObjectiveResolver.RequestTraderIcon(traderPreview, sprite =>
            {
                if (this == null || version != _bindVersion)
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
                TargetId = _model != null && _model.Sell != null
                    ? _model.Sell.TraderId
                    : string.Empty
            };
        }

        private void ApplySellIcon(Sprite sprite, int version)
        {
            if (this == null || version != _bindVersion || sprite == null ||
                _progressIcon == null || _model == null ||
                _model.Kind != ObjectivePreviewKind.Sell)
            {
                return;
            }
            _progressIcon.sprite = sprite;
            _progressIcon.color = Color.white;
            _progressIcon.enabled = true;
            _sellIconPending = false;
            _sellIconRequestInFlight = false;
            if (_typeText != null)
            {
                _typeText.gameObject.SetActive(false);
            }
        }

        private void RefreshSellProgress()
        {
            if (_countText == null || _model == null || _model.Kind != ObjectivePreviewKind.Sell)
            {
                return;
            }
            double current = GetConditionProgress();
            _countText.text = string.Format(
                "{0}/{1}",
                Math.Floor(current),
                Math.Max(1, _model.RequiredCount));
        }

        private double GetConditionProgress()
        {
            try
            {
                if (_quest != null && _condition != null &&
                    _quest.ProgressCheckers.TryGetValue(
                        _condition,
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
            if (_model == null || _model.Sell == null)
            {
                return string.Empty;
            }

            string traderName = _model.Sell.TraderId;
            ProgressObjectiveResolver.TryGetCurrent(
                CreateSellTraderPreview(),
                out double ignored,
                out traderName);
            return string.Format(
                "出售给：{0}\n已出售：{1}/{2}\n任务接受的物品模板：{3}\n{4}\n双击前往商人交易界面{5}",
                traderName,
                Math.Floor(GetConditionProgress()),
                Math.Max(1, _model.RequiredCount),
                _model.Sell.AcceptedTemplateCount,
                BuildOwnedSellItemsTooltip(),
                string.IsNullOrEmpty(_model.Description)
                    ? string.Empty
                    : "\n\n" + _model.Description);
        }

        private string BuildOwnedSellItemsTooltip()
        {
            if (_model == null || _model.Sell == null ||
                _model.Sell.AcceptedTemplateIds.Count == 0)
            {
                return "仓库中符合条件：暂无";
            }

            Inventory inventory = _questController != null &&
                _questController.InventoryController != null
                ? _questController.InventoryController.Inventory
                : null;
            if (inventory == null)
            {
                return "仓库中符合条件：读取中";
            }

            try
            {
                var accepted = new HashSet<string>(
                    _model.Sell.AcceptedTemplateIds,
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
            if (_model == null || _progressIcon == null)
            {
                return;
            }

            if (_model.Kind == ObjectivePreviewKind.Quest)
            {
                RequestQuestIcon();
                return;
            }
            if (_model.Progress == null)
            {
                return;
            }

            if (ProgressObjectiveResolver.TryGetIcon(_model.Progress, out Sprite sprite))
            {
                ApplyProgressIcon(sprite, _bindVersion);
                return;
            }

            if (_model.Progress.Kind != ProgressObjectiveKind.TraderLoyalty &&
                _model.Progress.Kind != ProgressObjectiveKind.TraderStanding)
            {
                return;
            }

            _progressIconRequestInFlight = true;
            int version = _bindVersion;
            ProgressObjectiveResolver.RequestTraderIcon(
                _model.Progress,
                loaded =>
                {
                    if (this == null || version != _bindVersion)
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
                _model != null ? _model.Quest : null,
                _questController,
                _model != null ? _model.Description : null);
            ProgressObjectivePreview traderPreview =
                QuestObjectiveResolver.CreateTraderPreview(state);
            if (traderPreview == null)
            {
                ApplyQuestIcon(
                    state != null && state.QuestSprite != null
                        ? state.QuestSprite
                        : TryGetNativeQuestIcon(),
                    _bindVersion);
                return;
            }

            if (ProgressObjectiveResolver.TryGetIcon(traderPreview, out Sprite cached))
            {
                ApplyQuestIcon(cached, _bindVersion);
                return;
            }

            _progressIconRequestInFlight = true;
            int version = _bindVersion;
            Sprite fallback = state != null && state.QuestSprite != null
                ? state.QuestSprite
                : TryGetNativeQuestIcon();
            ProgressObjectiveResolver.RequestTraderIcon(
                traderPreview,
                loaded =>
                {
                    if (this == null || version != _bindVersion)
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
            if (this == null || version != _bindVersion || _progressIcon == null ||
                _model == null || _model.Kind != ObjectivePreviewKind.Quest)
            {
                return;
            }

            _progressIconRequestInFlight = false;
            if (sprite == null)
            {
                return;
            }
            _progressIcon.sprite = sprite;
            _progressIcon.color = Color.white;
            _progressIcon.enabled = true;
            _progressIconPending = false;
            if (_typeText != null)
            {
                _typeText.gameObject.SetActive(false);
            }
        }

        private void ApplyProgressIcon(Sprite sprite, int version)
        {
            if (this == null || version != _bindVersion || sprite == null ||
                _progressIcon == null || _model == null ||
                _model.Kind != ObjectivePreviewKind.Progress)
            {
                return;
            }

            _progressIcon.sprite = sprite;
            _progressIcon.enabled = true;
            _progressIconPending = false;
            _progressIconRequestInFlight = false;
            _sellIconPending = false;
            _sellIconRequestInFlight = false;
            if (_typeText != null)
            {
                _typeText.gameObject.SetActive(false);
            }
        }

        private string BuildProgressTooltip()
        {
            if (_model == null || _model.Progress == null)
            {
                return string.Empty;
            }

            ProgressObjectivePreview preview = _model.Progress;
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
                string.IsNullOrEmpty(_model.Description) ? string.Empty : "\n\n" + _model.Description);
        }

        private string BuildQuestTooltip()
        {
            if (_model == null || _model.Quest == null)
            {
                return string.Empty;
            }

            QuestObjectiveState state = QuestObjectiveResolver.Resolve(
                _model.Quest,
                _questController,
                _model.Description);
            string satisfied = state.IsSatisfied
                ? "<color=#80D85A>已符合</color>"
                : "<color=#D9B45A>未符合</color>";
            string delay = _model.Quest.AvailableAfterSeconds > 0
                ? "\n状态保持后等待：" + FormatDuration(_model.Quest.AvailableAfterSeconds)
                : string.Empty;
            string explanation = QuestObjectiveResolver.BuildConstraintExplanation(_model.Quest);
            return string.Format(
                "任务关联：{0}\n发布商人：{1}\n当前状态：{2}\n要求状态：{3}{4}\n{5}{6}\n双击前往发布商人交易界面{7}{8}",
                state.QuestName,
                state.TraderName,
                state.CurrentStatus,
                QuestObjectiveResolver.BuildRequiredStatusText(_model.Quest),
                delay,
                state.CurrentStatusAvailable ? satisfied : "<color=#D9B45A>状态暂不可读取</color>",
                string.IsNullOrEmpty(explanation) ? string.Empty : "\n" + explanation,
                BuildFailureDetails(),
                string.IsNullOrEmpty(_model.Description)
                    ? string.Empty
                    : "\n\n" + _model.Description);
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

        private void BindCombatPreview(bool showBodyParts)
        {
            PrepareTypeButton(showBodyParts ? string.Empty : "K", showBodyParts
                ? new Color(0.12f, 0.20f, 0.14f, 0.96f)
                : new Color(0.28f, 0.10f, 0.09f, 0.96f));

            if (showBodyParts)
            {
                RequestBodyDiagram();
            }
            else
            {
                _killIcon = EnsureImage(KillIconName, 4f);
                _killIcon.sprite = null;
                _killIcon.color = Color.white;
                _killIcon.preserveAspect = true;
                _killIcon.raycastTarget = false;
                _killIcon.enabled = false;
                _killIconPending = true;
                int version = _bindVersion;
                _killIconCallback = sprite => OnKillIconLoaded(sprite, version);
                RequestKillIcon();

                if (BodyPartDiagramFactory.HasKillBodyPartRequirement(_model))
                {
                    RequestBodyDiagram();
                }
            }

            _input.Configure(
                ShowCombatTooltip,
                null,
                () => BuildComposedTooltip(
                    _model != null ? _model.Description : string.Empty),
                ShowCombatTooltip,
                HideCombatTooltip);

            if (_model.Combat != null && _model.Combat.ZoneIds.Count > 0 &&
                DynamicMapsBridge.IsAvailable &&
                AreaGeometryProvider.TryResolveAll(
                    _model.Combat.ZoneIds,
                    _model.MapInternalNames,
                    out _combatAreas))
            {
                _areaPreview = _combatAreas[0];
                PrepareMapPin(true);
            }
        }

        private void RequestBodyDiagram()
        {
            _nextBodyIconRetry = Time.unscaledTime + 0.5f;
            IList<string> bodyParts = null;
            float width = 24f;
            float height = 32f;
            if (_model != null && _model.Combat != null)
            {
                bodyParts = _model.Combat.BodyParts;
            }
            _bodyDiagram = BodyPartDiagramFactory.Build(
                _hostIcon.rectTransform,
                bodyParts,
                width,
                height);
            _bodyIconPending = _bodyDiagram == null;
            RefreshCombatThumbnailVisibility();
            if (_typeText != null)
            {
                if (BodyPartDiagramFactory.HasKillBodyPartRequirement(_model))
                {
                    bool hasKillVisual = _killIcon != null && _killIcon.enabled && _killIcon.sprite != null;
                    _typeText.text = "K";
                    _typeText.gameObject.SetActive(!hasKillVisual && _bodyDiagram == null);
                }
                else
                {
                    _typeText.text = _bodyIconPending ? "…" : string.Empty;
                    _typeText.gameObject.SetActive(_bodyIconPending);
                }
            }
        }

        private void RequestKillIcon()
        {
            _nextKillIconRetry = Time.unscaledTime + 0.5f;
            // Reuse this binding's delegate so retries do not accumulate callbacks.
            KillIconResolver.RequestSprite(_model != null ? _model.Combat : null, _killIconCallback);
        }

        private void OnKillIconLoaded(Sprite sprite, int version)
        {
            if (version != _bindVersion || this == null || _model == null || _model.Kind != ObjectivePreviewKind.Kill ||
                _killIcon == null || sprite == null)
            {
                return;
            }

            _killIcon.sprite = sprite;
            _killIcon.enabled = true;
            _killIconPending = false;
            RefreshCombatThumbnailVisibility();
            if (_typeText != null)
            {
                _typeText.gameObject.SetActive(false);
            }
        }

        private void UpdateCombatThumbnailRotation()
        {
            if (!BodyPartDiagramFactory.HasKillBodyPartRequirement(_model) ||
                _killIcon == null || !_killIcon.enabled || _killIcon.sprite == null ||
                _bodyDiagram == null)
            {
                return;
            }

            _combatThumbnailRotationElapsed += Time.unscaledDeltaTime;
            if (_combatThumbnailRotationElapsed < Settings.ItemRotationInterval)
            {
                return;
            }

            _combatThumbnailRotationElapsed = 0f;
            _combatThumbnailShowsBody = !_combatThumbnailShowsBody;
            RefreshCombatThumbnailVisibility();
        }

        private void RefreshCombatThumbnailVisibility()
        {
            if (!BodyPartDiagramFactory.HasKillBodyPartRequirement(_model))
            {
                return;
            }

            bool hasKillIcon = _killIcon != null && _killIcon.enabled && _killIcon.sprite != null;
            bool hasBodyDiagram = _bodyDiagram != null;
            if (!hasKillIcon && hasBodyDiagram)
            {
                _combatThumbnailShowsBody = true;
            }
            else if (hasKillIcon && !hasBodyDiagram)
            {
                _combatThumbnailShowsBody = false;
            }

            if (_killIcon != null)
            {
                _killIcon.gameObject.SetActive(hasKillIcon && !_combatThumbnailShowsBody);
            }
            if (_bodyDiagram != null)
            {
                _bodyDiagram.SetActive(hasBodyDiagram && _combatThumbnailShowsBody);
            }
        }

        private void ShowCombatTooltip()
        {
            if (_model == null || _view == null || _hostIcon == null)
            {
                return;
            }

            Inventory inventory = _questController != null &&
                _questController.InventoryController != null
                ? _questController.InventoryController.Inventory
                : null;
            CombatObjectiveTooltip.Show(
                _model,
                _view._description,
                _hostIcon.rectTransform,
                inventory,
                TryGetNativeQuestIcon());
        }

        private static void HideCombatTooltip()
        {
            CombatObjectiveTooltip.Hide();
        }

        private void PrepareRewardStyleCell()
        {
            float size = Settings.CellSize;
            _hostIcon.gameObject.SetActive(true);
            ConfigurePreviewHost(size);

            _hostIcon.sprite = null;
            _hostIcon.color = new Color(0.13f, 0.13f, 0.13f, 0.96f);
            _hostIcon.type = Image.Type.Simple;
            _hostIcon.preserveAspect = false;
            _hostIcon.raycastTarget = true;

            ConfigureOutline(new Color(0.48f, 0.46f, 0.39f, 0.9f));

            _itemImage = EnsureImage(ItemImageName, 0f);
            // A newly created Unity UI Image renders its default white texture when
            // no sprite has been assigned yet. Keep it disabled until the async item
            // icon render has produced a valid sprite.
            _itemImage.sprite = null;
            _itemImage.color = Color.white;
            _itemImage.enabled = false;
            _itemImage.preserveAspect = true;
            _itemImage.raycastTarget = false;
            ConfigureItemImageScale();

            TMP_Text styleSource = _view._description;
            _countText = EnsureText(CountTextName, styleSource, TextAlignmentOptions.BottomRight, 13f, Color.white);
            _moreText = EnsureText(MoreTextName, styleSource, TextAlignmentOptions.TopRight, 13f, new Color(0.95f, 0.82f, 0.35f));
            _firIcon = EnsureImage(FirIconName, 0f);
            RectTransform firRect = _firIcon.rectTransform;
            float firSize = Mathf.Clamp(size * 0.28f, 11f, 18f);
            firRect.anchorMin = Vector2.zero;
            firRect.anchorMax = Vector2.zero;
            firRect.pivot = Vector2.zero;
            firRect.sizeDelta = new Vector2(firSize, firSize);
            firRect.anchoredPosition = new Vector2(2f, 2f);
            _firIcon.color = Color.white;
            _firIcon.preserveAspect = true;
            _firIcon.raycastTarget = false;
            _firIcon.enabled = false;
            _doneText = EnsureText(DoneTextName, styleSource, TextAlignmentOptions.Center, size * 0.78f, new Color(0.55f, 0.95f, 0.35f, 0.95f));
            _doneText.text = "✓";
            _doneText.fontStyle = FontStyles.Bold;
            _doneText.outlineWidth = 0.18f;
            _doneText.outlineColor = new Color32(20, 20, 20, 230);
            _doneText.transform.SetAsLastSibling();
            EnsureInput();
        }

        private void ApplyFirIcon()
        {
            if (_firIcon == null)
            {
                return;
            }

            if (_model == null || !_model.FoundInRaid)
            {
                _firIcon.enabled = false;
                return;
            }

            if (FirIconResolver.TryGetSprite(out Sprite sprite))
            {
                _firIcon.sprite = sprite;
                _firIcon.enabled = true;
            }
            else
            {
                _firIcon.enabled = false;
                ObjectsPreviewPlugin.LogDebug("Native found-in-raid icon is not loaded yet; will retry after item icon rendering.");
            }
        }

        private void ConfigureItemImageScale()
        {
            float inset = (1f - Settings.ImageScale) * 0.5f;
            RectTransform rect = _itemImage.rectTransform;
            rect.anchorMin = new Vector2(inset, inset);
            rect.anchorMax = new Vector2(1f - inset, 1f - inset);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        private void PrepareTypeButton(string symbol, Color background, float size = 30f)
        {
            RestoreVisualChildren();
            _hostIcon.gameObject.SetActive(true);
            ConfigurePreviewHost(size);
            _hostIcon.sprite = null;
            _hostIcon.color = background;
            _hostIcon.type = Image.Type.Simple;
            _hostIcon.preserveAspect = false;
            _hostIcon.raycastTarget = true;

            ConfigureOutline(new Color(0.58f, 0.56f, 0.47f, 0.8f));

            _typeText = EnsureText(
                TypeTextName,
                _view._description,
                TextAlignmentOptions.Center,
                Mathf.Clamp(size * 0.6f, 18f, 32f),
                Color.white);
            _typeText.text = symbol;
            EnsureInput();
        }

        private Image EnsurePreviewHost(Image sourceIcon)
        {
            if (sourceIcon == null || sourceIcon.transform.parent == null)
            {
                return null;
            }

            Transform parent = sourceIcon.transform.parent;
            Transform existing = parent.Find(PreviewHostName);
            GameObject hostObject;
            if (existing != null)
            {
                hostObject = existing.gameObject;
            }
            else
            {
                hostObject = RuntimeApi.Create(PreviewHostName, typeof(RectTransform), typeof(Image));
                hostObject.transform.SetParent(parent, false);
                hostObject.SetActive(false);
            }

            int hostIndex = hostObject.transform.GetSiblingIndex();
            int sourceIndex = sourceIcon.transform.GetSiblingIndex();
            int targetIndex = hostIndex < sourceIndex ? sourceIndex - 1 : sourceIndex;
            hostObject.transform.SetSiblingIndex(Mathf.Max(0, targetIndex));

            Image image = hostObject.GetComponent<Image>();
            image.sprite = null;
            image.raycastTarget = true;
            return image;
        }

        private void ConfigurePreviewHost(float size)
        {
            RectTransform rect = _hostIcon.rectTransform;
            rect.sizeDelta = new Vector2(size, size);

            LayoutGroup layout = rect.parent != null ? rect.parent.GetComponent<LayoutGroup>() : null;
            if (layout != null)
            {
                _layoutElement = _hostIcon.GetComponent<LayoutElement>();
                if (_layoutElement == null)
                {
                    _layoutElement = _hostIcon.gameObject.AddComponent<LayoutElement>();
                    _ownsLayoutElement = true;
                }
                else if (!_ownsLayoutElement)
                {
                    _originalLayoutMinWidth = _layoutElement.minWidth;
                    _originalLayoutPreferredWidth = _layoutElement.preferredWidth;
                    _originalLayoutMinHeight = _layoutElement.minHeight;
                    _originalLayoutPreferredHeight = _layoutElement.preferredHeight;
                }

                // The slot is 2px wider than the visible cell so the 1px outline on the
                // right edge is not overlapped by the native icon that follows the cell.
                _layoutElement.minWidth = size + 2f;
                _layoutElement.preferredWidth = size + 2f;
                _layoutElement.minHeight = size;
                _layoutElement.preferredHeight = size;
                return;
            }

            // Some quest objective rows position their children manually instead of
            // using a LayoutGroup. Mirror the native icon's anchors and place the
            // independent preview immediately to its left without moving that icon.
            RectTransform sourceRect = _view._icon.rectTransform;
            rect.anchorMin = sourceRect.anchorMin;
            rect.anchorMax = sourceRect.anchorMax;
            rect.pivot = sourceRect.pivot;
            rect.localScale = sourceRect.localScale;
            rect.localRotation = sourceRect.localRotation;

            float sourceWidth = sourceRect.rect.width;
            if (sourceWidth <= 0f)
            {
                sourceWidth = Mathf.Max(1f, Mathf.Abs(sourceRect.sizeDelta.x));
            }

            float sourceHeight = sourceRect.rect.height;
            if (sourceHeight <= 0f)
            {
                sourceHeight = Mathf.Max(1f, Mathf.Abs(sourceRect.sizeDelta.y));
            }

            float x = sourceRect.anchoredPosition.x
                - sourceWidth * sourceRect.pivot.x
                - PreviewSpacing
                - size * (1f - rect.pivot.x);
            float sourceCenterY = sourceRect.anchoredPosition.y + (0.5f - sourceRect.pivot.y) * sourceHeight;
            float y = sourceCenterY - (0.5f - rect.pivot.y) * size;
            rect.anchoredPosition = new Vector2(x, y);
        }

        private void ConfigureOutline(Color color)
        {
            _outline = _hostIcon.GetComponent<Outline>();
            if (_outline == null)
            {
                _outline = _hostIcon.gameObject.AddComponent<Outline>();
                _ownsOutline = true;
            }
            else if (!_ownsOutline)
            {
                _originalOutlineEnabled = _outline.enabled;
                _originalOutlineColor = _outline.effectColor;
                _originalOutlineDistance = _outline.effectDistance;
            }

            _outline.enabled = true;
            _outline.effectColor = color;
            // Slightly thicker than 1px: at fractional row offsets a 1px outline edge can
            // be rounded away entirely, which removed the right border on some rows.
            _outline.effectDistance = new Vector2(1.5f, -1.5f);
        }

        private Image EnsureImage(string name, float padding)
        {
            Transform existing = _hostIcon.transform.Find(name);
            GameObject gameObject = existing != null ? existing.gameObject : RuntimeApi.Create(name, typeof(RectTransform), typeof(Image));
            gameObject.transform.SetParent(_hostIcon.transform, false);
            gameObject.SetActive(true);
            RectTransform rect = gameObject.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(padding, padding);
            rect.offsetMax = new Vector2(-padding, -padding);
            return gameObject.GetComponent<Image>();
        }

        private TMP_Text EnsureText(string name, TMP_Text source, TextAlignmentOptions alignment, float fontSize, Color color)
        {
            Transform existing = _hostIcon.transform.Find(name);
            GameObject gameObject = existing != null ? existing.gameObject : RuntimeApi.Create(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            gameObject.transform.SetParent(_hostIcon.transform, false);
            gameObject.SetActive(true);
            RectTransform rect = gameObject.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(2f, 1f);
            rect.offsetMax = new Vector2(-2f, -1f);
            TMP_Text text = gameObject.GetComponent<TMP_Text>();
            if (source != null)
            {
                text.font = source.font;
            }
            text.fontSize = fontSize;
            text.alignment = alignment;
            text.color = color;
            text.raycastTarget = false;
            text.enableWordWrapping = false;
            return text;
        }

        private void EnsureInput()
        {
            _input = _hostIcon.GetComponent<ObjectiveCellInput>();
            if (_input == null)
            {
                _input = _hostIcon.gameObject.AddComponent<ObjectiveCellInput>();
            }
        }

        private void SubscribeInventoryEvents()
        {
            if (_itemController == null)
            {
                return;
            }

            _added = OnInventoryItemAdded;
            _removed = OnInventoryItemRemoved;
            _refreshed = OnInventoryItemRefreshed;
            _itemController.AddItemEvent += _added;
            _itemController.RemoveItemEvent += _removed;
            _itemController.RefreshItemEvent += _refreshed;
        }

        private void UnsubscribeInventoryEvents()
        {
            _inventoryDirty = false;
            if (_itemController == null || _added == null)
            {
                return;
            }

            _itemController.AddItemEvent -= _added;
            _itemController.RemoveItemEvent -= _removed;
            _itemController.RefreshItemEvent -= _refreshed;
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
            if (_countText == null || _doneText == null || _model == null)
            {
                return;
            }

            int current = CountMatchingInventoryItems();
            int required = Math.Max(1, _model.RequiredCount);
            _countText.text = string.Format("{0}/{1}", current, required);
            // Having a beacon or placement item is only a readiness signal; it does
            // not mean the in-raid action itself has been completed. Keep the large
            // completion overlay exclusive to ordinary item acquisition/handover.
            bool isActionItem = _model.Action != null &&
                (_model.Action.Kind == ObjectiveActionKind.LeaveItemAtLocation ||
                 _model.Action.Kind == ObjectiveActionKind.PlaceBeacon);
            _doneText.gameObject.SetActive(!isActionItem && current >= required);
            if (_doneText.gameObject.activeSelf)
            {
                _doneText.transform.SetAsLastSibling();
            }
        }

        private int CountMatchingInventoryItems()
        {
            ConditionItem itemCondition = _condition as ConditionItem;
            if (_questController == null)
            {
                return 0;
            }

            try
            {
                ConditionWeaponAssembly assemblyCondition = _condition as ConditionWeaponAssembly;
                if (assemblyCondition != null)
                {
                    return CountMatchingWeaponAssemblies(assemblyCondition);
                }

                if (itemCondition != null)
                {
                    return CountItemStacks(_questController.GetItemsForCondition(itemCondition));
                }

                // LeaveItemAtLocation and PlaceBeacon contain item template targets but
                // derive from ConditionZone rather than ConditionItem in SPT 4.1. Count
                // their exact templates directly so the composite cell does not show 0/N.
                if (_model == null || _model.ItemTemplateIds.Count == 0 ||
                    _questController.InventoryController == null ||
                    _questController.InventoryController.Inventory == null)
                {
                    return 0;
                }

                long total = 0;
                for (int i = 0; i < _model.ItemTemplateIds.Count; i++)
                {
                    IEnumerable<Item> matchingItems =
                        _questController.InventoryController.Inventory.GetAllItemByTemplate(
                            _model.ItemTemplateIds[i]);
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
            InventoryController controller = _itemController as InventoryController ??
                (_questController != null ? _questController.InventoryController : null);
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
                    item.StackObjectsCount = _model.RequiredCount;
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
                ShowCurrentTooltip();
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
                ShowMessageTooltip("无法打开原生物品详情，详细原因已写入日志。\n" + BuildItemTooltip());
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

        private void OpenProgressDestination()
        {
            if (_model == null || _model.Progress == null)
            {
                return;
            }

            UnifiedObjectiveTooltip.Hide();
            ProgressObjectivePreview preview = _model.Progress;
            bool started;
            string message;
            if (preview.Kind == ProgressObjectiveKind.HideoutArea)
            {
                started = ObjectiveNavigationBridge.TryOpenHideoutArea(
                    _quest,
                    preview.HideoutAreaType,
                    out message);
            }
            else
            {
                started = ObjectiveNavigationBridge.TryOpenTrader(
                    _quest,
                    preview.TargetId,
                    out message);
            }

            if (!started)
            {
                ShowMessageTooltip(message);
            }
        }

        private void OpenSellTrader()
        {
            if (_model == null || _model.Sell == null)
            {
                return;
            }

            UnifiedObjectiveTooltip.Hide();
            if (!ObjectiveNavigationBridge.TryOpenTrader(
                _quest,
                _model.Sell.TraderId,
                out string message))
            {
                ShowMessageTooltip(message);
            }
        }

        private void OpenQuestTrader()
        {
            if (_model == null || _model.Quest == null)
            {
                return;
            }

            QuestObjectiveState state = QuestObjectiveResolver.Resolve(
                _model.Quest,
                _questController,
                _model.Description);
            UnifiedObjectiveTooltip.Hide();
            if (!ObjectiveNavigationBridge.TryOpenTrader(
                _quest,
                state.TraderId,
                out string message))
            {
                ShowMessageTooltip(message);
            }
        }

        private void FocusMap()
        {
            if (_model != null && _model.Special != null &&
                _model.Special.Kind == SpecialObjectiveKind.UnderArtilleryFire &&
                _artilleryAreas.Count > 0)
            {
                int selectedIndex = Math.Abs(_mapCandidateIndex) % _artilleryAreas.Count;
                _areaPreview = _artilleryAreas[selectedIndex];
                bool artilleryStarted = DynamicMapsBridge.TryFocusAreas(
                    _quest,
                    _condition,
                    _artilleryAreas,
                    selectedIndex,
                    out int nextAreaIndex,
                    out string artilleryMessage);
                if (artilleryStarted)
                {
                    _mapCandidateIndex = nextAreaIndex;
                }
                else
                {
                    ShowMessageTooltip(artilleryMessage);
                }
                return;
            }

            if (_model != null && _model.Combat != null && _model.Combat.ZoneIds.Count > 0 &&
                AreaGeometryProvider.TryResolveAll(
                    _model.Combat.ZoneIds,
                    _model.MapInternalNames,
                    out _combatAreas))
            {
                _areaPreview = _combatAreas[0];
            }

            if (_combatAreas.Count > 0 && _model != null && _model.Combat != null &&
                _model.Combat.ZoneIds.Count > 0)
            {
                bool areaStarted = DynamicMapsBridge.TryFocusAreas(
                    _quest,
                    _condition,
                    _combatAreas,
                    _mapCandidateIndex,
                    out int nextAreaIndex,
                    out string areaMessage);
                if (areaStarted)
                {
                    _mapCandidateIndex = nextAreaIndex;
                }
                else
                {
                    ShowMessageTooltip(areaMessage);
                }
                return;
            }

            bool started = DynamicMapsBridge.TryFocus(
                _quest,
                _condition,
                _model != null ? _model.MapInternalNames : null,
                _mapCandidateIndex,
                out _mapCandidateIndex,
                out string message);
            if (!started)
            {
                ShowMessageTooltip(message);
            }
        }

        private string BuildItemTooltip()
        {
            if (_item == null)
            {
                return _model != null ? _model.Description : string.Empty;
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

            string fir = _model.FoundInRaid
                ? "\n" + UnifiedObjectiveTooltip.FirRequirementToken
                : string.Empty;
            string more = _model.ItemTemplateIds.Count > 1
                ? "\n可选物品：共 " + _model.ItemTemplateIds.Count + " 种，符合条件的数量合计"
                : string.Empty;
            string action = BuildActionDetails();
            action += ItemRequirementFormatter.Build(_condition as ConditionItem,
                _previewItems.Exists(item => item is IRecodableItem));
            if (_model.Action != null &&
                (_model.Action.Kind == ObjectiveActionKind.LeaveItemAtLocation ||
                 _model.Action.Kind == ObjectiveActionKind.PlaceBeacon))
                action += "\n仓库持有仅供备货参考，放置 / 安装后才计入任务进度";
            int matchingCount = CountMatchingInventoryItems();
            if (_model != null && _model.Kind == ObjectivePreviewKind.WeaponAssembly)
            {
                return string.Format(
                    "{0}\n可提交：{1}/{2}\n{3}\n{4}{5}",
                    localizedName,
                    matchingCount,
                    _model.RequiredCount,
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
                _model.RequiredCount,
                fir,
                more,
                ItemDescriptionSuffix());
        }

        private string ItemDescriptionSuffix()
        {
            return _model != null && !string.IsNullOrWhiteSpace(_model.Description)
                ? "\n\n" + _model.Description.Trim()
                : string.Empty;
        }

        private void ShowItemTooltip()
        {
            if (_input == null || _hostIcon == null || _view == null ||
                _previewItems.Count <= 1)
            {
                ShowCurrentTooltip();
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
                BuildComposedTooltip(BuildItemTooltip()),
                _hostIcon.rectTransform,
                _view._description,
                pages,
                true);
        }

        private string BuildWeaponAssemblyChecks()
        {
            ConditionWeaponAssembly condition = _condition as ConditionWeaponAssembly;
            if (condition == null)
            {
                return _model != null ? _model.Description : string.Empty;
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
            InventoryController controller = _itemController as InventoryController;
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

        private string BuildMapTooltip()
        {
            if (_model != null && _model.Special != null &&
                _model.Special.Kind == SpecialObjectiveKind.UnderArtilleryFire &&
                _artilleryAreas.Count > 0)
            {
                var maps = new List<string>();
                int zones = 0;
                for (int i = 0; i < _artilleryAreas.Count; i++)
                {
                    maps.Add(_artilleryAreas[i].MapInternalName);
                    zones += _artilleryAreas[i].ZoneCount;
                }
                return string.Format(
                    "点击在 动态地图 中查看炮击区\n" +
                    "地图：{0}\n共 {1} 个计划炮击区\n" +
                    "进入后点击“下一炮击地图”，或使用地图下拉框查看全部范围{2}{3}",
                    DynamicMapsBridge.BuildMapDisplayNames(maps),
                    zones,
                    BuildFailureDetails(),
                    string.IsNullOrEmpty(_model.Description)
                        ? string.Empty
                        : "\n\n" + _model.Description);
            }

            if (_areaPreview != null)
            {
                string areaDescription = "点击在 动态地图 中查看\n" +
                    "打开对应区域、显示边界并自动居中\n" +
                    _areaPreview.DisplaySource;
                return areaDescription + BuildStatusDetails() + BuildFailureDetails() +
                    (string.IsNullOrEmpty(_model.Description) ? string.Empty : "\n" + _model.Description);
            }

            string prefix = DynamicMapsBridge.DescribeTarget(
                _quest,
                _condition,
                _model != null ? _model.MapInternalNames : null,
                _model != null && _model.LocationMapInferred);
            string action = BuildActionDetails();
            string status = BuildStatusDetails();
            return prefix + action + status + BuildFailureDetails() +
                (string.IsNullOrEmpty(_model.Description) ? string.Empty : "\n" + _model.Description);
        }

        private string BuildActionTooltip()
        {
            string action = BuildActionDetails() + BuildStatusDetails() + BuildFailureDetails();
            if (action.StartsWith("\n", StringComparison.Ordinal))
            {
                action = action.Substring(1);
            }

            string description = _model != null ? _model.Description : string.Empty;
            if (string.IsNullOrEmpty(action))
            {
                return description;
            }

            return action + (string.IsNullOrEmpty(description) ? string.Empty : "\n" + description);
        }

        private string BuildFailureDetails()
        {
            string failure = _model != null
                ? QuestFailureFormatter.Build(_model.Failure, _model.MapInternalNames)
                : string.Empty;
            return string.IsNullOrEmpty(failure) ? string.Empty : "\n" + failure;
        }

        private string BuildComposedTooltip(string rawContent)
        {
            string raw = (rawContent ?? string.Empty).Trim();
            string description = _model != null && !string.IsNullOrWhiteSpace(_model.Description)
                ? _model.Description.Trim()
                : string.Empty;
            string failure = _model != null
                ? QuestFailureFormatter.Build(_model.Failure, _model.MapInternalNames).Trim()
                : string.Empty;

            raw = RemoveRenderedBlock(raw, description);
            raw = RemoveRenderedBlock(raw, failure);

            string title;
            string body;
            int firstLineEnd = raw.IndexOf('\n');
            if (string.IsNullOrWhiteSpace(raw))
            {
                string conditionName = _model != null && _model.Composition != null &&
                    _model.Composition.Root != null
                    ? _model.Composition.Root.DisplayName
                    : string.Empty;
                title = string.IsNullOrEmpty(conditionName)
                    ? "任务目标"
                    : conditionName;
                body = string.Empty;
            }
            else if (firstLineEnd < 0)
            {
                title = raw;
                body = string.Empty;
            }
            else
            {
                title = raw.Substring(0, firstLineEnd).Trim();
                body = raw.Substring(firstLineEnd + 1).Trim();
            }

            var sections = new List<string> { title };
            if (!string.IsNullOrEmpty(failure))
            {
                sections.Add(failure);
            }
            string priority = ObjectiveCompositionFormatter.BuildPriorityBlock(_model);
            if (!string.IsNullOrEmpty(priority))
            {
                sections.Add(priority);
            }
            if (!string.IsNullOrEmpty(body))
            {
                sections.Add(body);
            }
            if (!string.IsNullOrEmpty(description))
            {
                sections.Add("<color=#8F8F88>任务原文</color>\n" + description);
            }
            return string.Join("\n\n", sections.ToArray());
        }

        private static string RemoveRenderedBlock(string content, string block)
        {
            if (string.IsNullOrWhiteSpace(content) || string.IsNullOrWhiteSpace(block))
            {
                return content ?? string.Empty;
            }

            if (string.Equals(content.Trim(), block.Trim(), StringComparison.Ordinal))
            {
                return string.Empty;
            }

            int index = content.IndexOf(block, StringComparison.Ordinal);
            if (index < 0)
            {
                return content;
            }
            return (content.Substring(0, index) + content.Substring(index + block.Length))
                .Trim('\r', '\n', ' ');
        }

        private string BuildStatusDetails()
        {
            string status = _model != null
                ? StatusObjectiveFormatter.Build(_model.Status, true)
                : string.Empty;
            return string.IsNullOrEmpty(status) ? string.Empty : "\n" + status;
        }

        private string BuildActionDetails()
        {
            if (_model == null || _model.Action == null)
            {
                return string.Empty;
            }

            ActionObjectivePreview action = _model.Action;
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

        private static string SafeLocalize(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return string.Empty;
            }

            try
            {
                string localized = value.Localized(null);
                return string.IsNullOrEmpty(localized) ? value : localized;
            }
            catch
            {
                return value;
            }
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

        private void ShowCurrentTooltip()
        {
            if (_input != null)
            {
                _input.ShowTooltip();
            }
        }

        private void ShowMessageTooltip(string message)
        {
            if (string.IsNullOrEmpty(message))
            {
                return;
            }

            RectTransform anchor = _hostIcon != null
                ? _hostIcon.rectTransform
                : (_view != null ? _view.transform as RectTransform : null);
            if (anchor != null)
            {
                UnifiedObjectiveTooltip.Show(
                    message,
                    anchor,
                    _view != null ? _view._description : null);
                return;
            }

            if (ItemUiContext.Instance != null && ItemUiContext.Instance.Tooltip != null)
            {
                ItemUiContext.Instance.Tooltip.Show(message, null, 0f, null);
            }
        }

        private void CaptureOriginalState()
        {
            _originalSprite = _hostIcon.sprite;
            _originalColor = _hostIcon.color;
            _originalImageType = _hostIcon.type;
            _originalPreserveAspect = _hostIcon.preserveAspect;
            _originalRaycastTarget = _hostIcon.raycastTarget;
            _originalActiveSelf = _hostIcon.gameObject.activeSelf;
            _originalSizeDelta = _hostIcon.rectTransform.sizeDelta;
        }

        private void ResetPresentation()
        {
            UnsubscribeInventoryEvents();
            HideCombatTooltip();
            HideArtilleryTooltip();
            _itemRotationPaused = false;
            _itemRotationElapsed = 0f;
            _usingRecommendedWeaponPreview = false;
            _killIconPending = false;
            _weaponBuildReport = null;
            _sellIconPending = false;
            _sellIconRequestInFlight = false;
            _bodyIconPending = false;
            _bodyDiagram = null;
            _combatThumbnailShowsBody = false;
            _combatThumbnailRotationElapsed = 0f;
            _progressIconPending = false;
            _killIconCallback = null;
            _progressIconRequestInFlight = false;
            _bindVersion++;
            if (_input != null)
            {
                _input.Configure(null, null, null);
                _input.HideTooltip();
            }

            if (_mapPinInput != null)
            {
                _mapPinInput.Configure(null, null, null);
                _mapPinInput.HideTooltip();
            }

            if (_buildButtonInput != null)
            {
                _buildButtonInput.Configure(null, null, null);
                _buildButtonInput.HideTooltip();
            }

            if (_hostIcon != null)
            {
                _hostIcon.sprite = _originalSprite;
                _hostIcon.color = _originalColor;
                _hostIcon.type = _originalImageType;
                _hostIcon.preserveAspect = _originalPreserveAspect;
                _hostIcon.raycastTarget = _originalRaycastTarget;
                _hostIcon.rectTransform.sizeDelta = _originalSizeDelta;
                _hostIcon.gameObject.SetActive(_originalActiveSelf);
            }

            if (_layoutElement != null)
            {
                if (_ownsLayoutElement)
                {
                    _layoutElement.minWidth = -1f;
                    _layoutElement.preferredWidth = -1f;
                    _layoutElement.minHeight = -1f;
                    _layoutElement.preferredHeight = -1f;
                }
                else
                {
                    _layoutElement.minWidth = _originalLayoutMinWidth;
                    _layoutElement.preferredWidth = _originalLayoutPreferredWidth;
                    _layoutElement.minHeight = _originalLayoutMinHeight;
                    _layoutElement.preferredHeight = _originalLayoutPreferredHeight;
                }
            }
            _layoutElement = null;

            if (_outline != null)
            {
                if (_ownsOutline)
                {
                    _outline.enabled = false;
                }
                else
                {
                    _outline.enabled = _originalOutlineEnabled;
                    _outline.effectColor = _originalOutlineColor;
                    _outline.effectDistance = _originalOutlineDistance;
                }
            }

            RestoreVisualChildren();
            _model = null;
            _hostIcon = null;
            _item = null;
            _areaPreview = null;
            _mapPreviewPages.Clear();
            _artilleryAreas.Clear();
            _previewItems.Clear();
            _combatAreas.Clear();
            _previewItemIndex = 0;
        }

        private void RestoreVisualChildren()
        {
            SetChildActive(ItemImageName, false);
            SetChildActive(CountTextName, false);
            SetChildActive(LegacyFirTextName, false);
            SetChildActive(FirIconName, false);
            SetChildActive(MoreTextName, false);
            SetChildActive(TypeTextName, false);
            SetChildActive(DoneTextName, false);
            SetChildActive(BodyDiagramName, false);
            SetChildActive(KillIconName, false);
            SetChildActive(ActionIconName, false);
            SetChildActive(ProgressIconName, false);
            SetChildActive(QuestBadgeIconName, false);
            SetChildActive(SellBadgeIconName, false);
            SetChildActive(MapPinName, false);
            SetChildActive(BuildButtonName, false);
            _itemImage = null;
            _firIcon = null;
            _countText = null;
            _moreText = null;
            _typeText = null;
            _doneText = null;
            _killIcon = null;
            _bodyDiagram = null;
            _actionIcon = null;
            _progressIcon = null;
            _questBadgeIcon = null;
            _sellBadgeIcon = null;
            _mapPin = null;
            _mapPinInput = null;
            _buildButton = null;
            _buildButtonInput = null;
        }

        private void SetChildActive(string name, bool active)
        {
            if (_hostIcon == null)
            {
                return;
            }
            if (name == MapPinName || name == BuildButtonName)
            {
                Transform slot = _hostIcon.transform.parent.Find(name + ".Slot");
                if (slot != null)
                {
                    slot.gameObject.SetActive(active);
                    return;
                }
            }
            Transform child = _hostIcon.transform.Find(name);
            if (child == null && (name == MapPinName || name == BuildButtonName))
                child = _hostIcon.transform.parent.Find(name);
            if (child != null)
            {
                child.gameObject.SetActive(active);
            }
        }
    }
}
