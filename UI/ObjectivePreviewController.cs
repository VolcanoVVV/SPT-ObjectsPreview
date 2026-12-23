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
    internal sealed partial class ObjectivePreviewController : MonoBehaviour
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
        private ObjectivePreviewModel _model;
        private ObjectiveAreaPreview _areaPreview;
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
        private int _bindVersion;
        private Image _progressIcon;
        private Image _questBadgeIcon;
        private Image _sellBadgeIcon;

        // Only the current renderer receives frame updates. Keep renderer instances for row reuse.
        private abstract class Renderer
        {
            protected readonly ObjectivePreviewController Row;
            protected Renderer(ObjectivePreviewController row) { Row = row; }
            internal abstract void Render(ObjectivePreviewKind kind);
            internal virtual void Tick() { }
            internal abstract void Reset();
        }

        private Renderer _active;
        private ItemRenderer _itemRenderer;
        private ItemRenderer ItemView => _itemRenderer ?? (_itemRenderer = new ItemRenderer(this));
        private CombatRenderer _combatRenderer;
        private CombatRenderer CombatView => _combatRenderer ?? (_combatRenderer = new CombatRenderer(this));
        private LocationRenderer _locationRenderer;
        private LocationRenderer LocationView => _locationRenderer ?? (_locationRenderer = new LocationRenderer(this));
        private ProgressRenderer _progressRenderer;
        private ProgressRenderer ProgressView => _progressRenderer ?? (_progressRenderer = new ProgressRenderer(this));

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
            _itemRenderer?.UnsubscribeInventoryEvents();
        }

        private void Update() => _active?.Tick();

        private Renderer SelectRenderer(ObjectivePreviewKind kind)
        {
            switch (kind)
            {
                case ObjectivePreviewKind.Item:
                case ObjectivePreviewKind.WeaponAssembly:
                    return ItemView;
                case ObjectivePreviewKind.Kill:
                case ObjectivePreviewKind.Shot:
                    return CombatView;
                case ObjectivePreviewKind.Action:
                case ObjectivePreviewKind.Map:
                    return LocationView;
                default:
                    return ProgressView;
            }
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
            _hostIcon = EnsurePreviewHost(_view._icon);
            if (_hostIcon == null)
            {
                return;
            }

            CaptureOriginalState();

            _active = SelectRenderer(_model.Kind);
            _active.Render(_model.Kind);

            ObjectsPreviewPlugin.LogDebug(string.Format(
                "Bound preview quest={0}, condition={1}, kind={2}, targets={3}",
                _model.QuestId,
                _model.ConditionId,
                _model.Kind,
                _model.ItemTemplateIds.Count));
        }

        private void ResetPresentation()
        {
            _bindVersion++;
            _active?.Reset();
            if (_locationRenderer != _active) _locationRenderer?.Reset();
            _active = null;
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
            _areaPreview = null;
            _artilleryAreas.Clear();
            _combatAreas.Clear();
        }
    }
}
