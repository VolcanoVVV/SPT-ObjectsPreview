using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Comfort.Common;
using EFT;
using EFT.HandBook;
using EFT.InventoryLogic;
using EFT.Quests;
using EFT.UI;
using EFT.UI.DragAndDrop;
using ObjectsPreview.Integrations;
using ObjectsPreview.Models;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ObjectsPreview.UI
{
    internal static class CombatObjectiveTooltip
    {
        private static GameObject _current;

        internal static void Show(
            ObjectivePreviewModel model,
            TMP_Text styleSource,
            RectTransform anchor,
            Inventory inventory,
            Sprite conditionIcon)
        {
            Hide();
            UnifiedObjectiveTooltip.Hide();
            if (model == null || model.Combat == null || anchor == null)
            {
                return;
            }

            Canvas canvas = anchor.GetComponentInParent<Canvas>();
            if (canvas == null)
            {
                return;
            }

            _current = RuntimeApi.Create(
                "ObjectsPreview.CombatTooltip",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Image),
                typeof(Outline),
                typeof(CanvasGroup),
                typeof(CombatTooltipView),
                typeof(TooltipPointerFollower));
            _current.transform.SetParent(canvas.transform, false);
            _current.transform.SetAsLastSibling();
            _current.GetComponent<CombatTooltipView>().Initialize(
                model,
                styleSource,
                anchor,
                canvas,
                inventory,
                conditionIcon);
            _current.GetComponent<TooltipPointerFollower>().Initialize(
                _current.transform as RectTransform,
                canvas);
        }

        internal static void Hide()
        {
            if (_current != null)
            {
                GameObject old = _current;
                _current = null;
                old.SetActive(false);
                UnityEngine.Object.Destroy(old);
            }
        }

        internal static void Shutdown()
        {
            Hide();
            CombatPortraitProvider.Shutdown();
        }

        internal static bool CanAdvanceWeaponPage(
            bool pageReady,
            float now,
            float nextRotation,
            float loadDeadline)
        {
            return pageReady ? now >= nextRotation : now >= loadDeadline;
        }

        private sealed class CombatTooltipView : MonoBehaviour
        {
#if IL2CPP
            public CombatTooltipView(System.IntPtr pointer) : base(pointer) { }
#endif
            private const float Width = 680f;
            private const float Height = 440f;
            private const float VisualWidth = 225f;
            private const int WeaponSlotCount = 4;
            private const float WeaponCellSize = 84f;
            private const float WeaponCellSpacing = 90f;
            private const float RequirementRowHeight = 110f;
            private readonly TooltipPageLoadState _weaponLoad = new TooltipPageLoadState();
            private readonly TooltipPageLoadState _weaponModLoad = new TooltipPageLoadState();
            private readonly TooltipPageLoadState _equipmentLoad = new TooltipPageLoadState();
            private int _version;
            private int _weaponRenderVersion;
            private int _equipmentRenderVersion;
            private TMP_FontAsset _font;
            private ObjectivePreviewModel _model;
            private Inventory _inventory;
            private Image _portraitImage;
            private TMP_Text _portraitFallback;
            private bool _rotateAnyPortrait;
            private float _nextPortraitRotation;
            private GameObject _primaryVisual;
            private ObjectiveAreaPreview _areaPreview;
            private readonly List<GameObject> _visualPages = new List<GameObject>();
            private int _visualPage;
            private float _nextVisualRotation;
            private readonly List<Image> _weaponCells = new List<Image>();
            private readonly List<Image> _weaponIcons = new List<Image>();
            private readonly List<TMP_Text> _weaponFallbacks = new List<TMP_Text>();
            private TMP_Text _weaponPageText;
            private int _weaponPage;
            private readonly List<WeaponModPage> _weaponModPages = new List<WeaponModPage>();
            private readonly List<Image> _weaponModCells = new List<Image>();
            private readonly List<Image> _weaponModIcons = new List<Image>();
            private readonly List<TMP_Text> _weaponModFallbacks = new List<TMP_Text>();
            private readonly List<TMP_Text> _weaponModBanMarks = new List<TMP_Text>();
            private readonly List<Outline> _weaponModBorders = new List<Outline>();
            private TMP_Text _weaponModLabel;
            private TMP_Text _weaponModPageText;
            private int _weaponModPage;
            private int _weaponModRenderVersion;
            private readonly List<EquipmentPage> _equipmentPages = new List<EquipmentPage>();
            private readonly List<Image> _equipmentCells = new List<Image>();
            private readonly List<Image> _equipmentIcons = new List<Image>();
            private readonly List<TMP_Text> _equipmentFallbacks = new List<TMP_Text>();
            private readonly List<TMP_Text> _equipmentBanMarks = new List<TMP_Text>();
            private readonly List<Outline> _equipmentBorders = new List<Outline>();
            private TMP_Text _equipmentLabel;
            private TMP_Text _equipmentPageText;
            private int _equipmentPage;

            private sealed class EquipmentPage
            {
                internal string Label;
                internal bool ConditionSatisfied;
                internal bool StatusAvailable;
                internal bool IsExclusive;
                internal RequirementVisualKind VisualKind;
                internal readonly List<string> TemplateIds = new List<string>();
            }

            private sealed class WeaponModPage
            {
                internal string Label;
                internal bool IsExclusive;
                internal RequirementVisualKind VisualKind;
                internal readonly List<string> TemplateIds = new List<string>();
            }

            private enum RequirementVisualKind
            {
                Supported,
                Disabled,
                Special
            }

            internal void Initialize(
                ObjectivePreviewModel model,
                TMP_Text styleSource,
                RectTransform anchor,
                Canvas canvas,
                Inventory inventory,
                Sprite conditionIcon)
            {
                _version++;
                _model = model;
                _inventory = inventory;
                _font = styleSource != null ? styleSource.font : null;

                BuildEquipmentPages();
                BuildWeaponModPages();
                bool hasWeapons = model.Combat.WeaponTemplateIds.Count > 0;
                bool hasWeaponMods = _weaponModPages.Count > 0;
                bool hasEquipment = _equipmentPages.Count > 0;
                int requirementRows = (hasWeapons ? 1 : 0) +
                    (hasWeaponMods ? 1 : 0) +
                    (hasEquipment ? 1 : 0);
                float panelHeight = Height + Math.Max(0, requirementRows - 1) * RequirementRowHeight;
                panelHeight = UnifiedObjectiveTooltip.ClampHeightToViewport(
                    panelHeight,
                    canvas,
                    Height);

                RectTransform panel = transform as RectTransform;
                panel.anchorMin = new Vector2(0.5f, 0.5f);
                panel.anchorMax = new Vector2(0.5f, 0.5f);
                panel.pivot = new Vector2(0f, 1f);
                panel.sizeDelta = new Vector2(Width, panelHeight);

                Image background = GetComponent<Image>();
                background.color = new Color(0.055f, 0.06f, 0.06f, 0.985f);
                background.raycastTarget = false;

                Outline outline = GetComponent<Outline>();
                outline.effectColor = new Color(0.52f, 0.50f, 0.42f, 0.95f);
                outline.effectDistance = new Vector2(1f, -1f);

                CanvasGroup group = GetComponent<CanvasGroup>();
                group.interactable = false;
                group.blocksRaycasts = false;

                bool isShot = model.Kind == ObjectivePreviewKind.Shot;
                RectTransform visualRoot = CreateRect("Visual", panel);
                visualRoot.anchorMin = new Vector2(0f, 0f);
                visualRoot.anchorMax = new Vector2(0f, 1f);
                visualRoot.pivot = new Vector2(0f, 0.5f);
                visualRoot.anchoredPosition = new Vector2(12f, 0f);
                visualRoot.sizeDelta = new Vector2(VisualWidth, -24f);

                RectTransform primaryVisual = CreateRect("PrimaryVisual", visualRoot);
                Stretch(primaryVisual, 0f);
                _primaryVisual = primaryVisual.gameObject;
                _visualPages.Add(_primaryVisual);

                string portraitName = string.Empty;
                if (isShot)
                {
                    BodyPartDiagramFactory.Build(
                        primaryVisual,
                        model.Combat.BodyParts,
                        VisualWidth,
                        panelHeight - 38f);
                }
                else
                {
                    _portraitImage = CreateImage("Portrait", primaryVisual);
                    Stretch(_portraitImage.rectTransform, 0f);
                    _portraitImage.color = Color.white;
                    _portraitImage.preserveAspect = true;
                    _portraitImage.enabled = false;

                    _portraitFallback = CreateText(
                        "PortraitFallback",
                        primaryVisual,
                        TextAlignmentOptions.Center,
                        34f,
                        new Color(0.78f, 0.78f, 0.72f));
                    Stretch(_portraitFallback.rectTransform, 0f);
                    _portraitFallback.text = "KILL";

                    _rotateAnyPortrait = IsAnyTarget(model.Combat);
                    if (_rotateAnyPortrait)
                    {
                        portraitName = "任意";
                        RotateAnyPortrait();
                        _nextPortraitRotation = Time.unscaledTime + Settings.ItemRotationInterval;
                    }
                    else
                    {
                        string seed = model.ConditionId + "|" +
                            string.Join(",", model.Combat.WeaponTemplateIds.ToArray());
                        if (CombatPortraitProvider.TryGetPortrait(
                            model.Combat,
                            seed,
                            out Sprite portrait,
                            out portraitName))
                        {
                            ApplyPortrait(portrait);
                        }
                    }
                }

                if (BodyPartDiagramFactory.HasKillBodyPartRequirement(model))
                {
                    RectTransform hitLocationVisual = CreateRect("HitLocationVisual", visualRoot);
                    Stretch(hitLocationVisual, 0f);
                    GameObject diagram = BodyPartDiagramFactory.Build(
                        hitLocationVisual,
                        model.Combat.BodyParts,
                        VisualWidth - 20f,
                        panelHeight - 86f);
                    if (diagram != null)
                    {
                        TMP_Text caption = CreateText(
                            "HitLocationCaption",
                            hitLocationVisual,
                            TextAlignmentOptions.Bottom,
                            15f,
                            new Color(0.96f, 0.42f, 0.30f));
                        caption.rectTransform.anchorMin = new Vector2(0f, 0f);
                        caption.rectTransform.anchorMax = new Vector2(1f, 0f);
                        caption.rectTransform.pivot = new Vector2(0.5f, 0f);
                        caption.rectTransform.anchoredPosition = new Vector2(0f, 4f);
                        caption.rectTransform.sizeDelta = new Vector2(0f, 22f);
                        caption.text = "要求命中部位";
                        hitLocationVisual.gameObject.SetActive(false);
                        _visualPages.Add(hitLocationVisual.gameObject);
                    }
                    else
                    {
                        UnityEngine.Object.Destroy(hitLocationVisual.gameObject);
                    }
                }

                if (model.Status != null &&
                    HealthEffectIconResolver.TryGetPrimaryStatusSprite(
                        model.Status,
                        conditionIcon,
                        out Sprite nativeStatusSprite))
                {
                    RectTransform statusIconVisual = CreateRect("StatusIconVisual", visualRoot);
                    Stretch(statusIconVisual, 0f);

                    Image statusIcon = CreateImage("NativeStatusIcon", statusIconVisual);
                    statusIcon.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
                    statusIcon.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                    statusIcon.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                    statusIcon.rectTransform.anchoredPosition = new Vector2(0f, 12f);
                    statusIcon.rectTransform.sizeDelta = GetCrispNativeIconSize(nativeStatusSprite);
                    statusIcon.sprite = nativeStatusSprite;
                    statusIcon.color = Color.white;
                    statusIcon.preserveAspect = true;

                    TMP_Text caption = CreateText(
                        "StatusIconCaption",
                        statusIconVisual,
                        TextAlignmentOptions.Bottom,
                        16f,
                        new Color(0.88f, 0.66f, 0.35f));
                    caption.rectTransform.anchorMin = new Vector2(0f, 0f);
                    caption.rectTransform.anchorMax = new Vector2(1f, 0f);
                    caption.rectTransform.pivot = new Vector2(0.5f, 0f);
                    caption.rectTransform.anchoredPosition = new Vector2(0f, 18f);
                    caption.rectTransform.sizeDelta = new Vector2(0f, 26f);
                    caption.text = GetPrimaryStatusLabel(model.Status);

                    statusIconVisual.gameObject.SetActive(false);
                    _visualPages.Add(statusIconVisual.gameObject);
                }

                if (model.Combat.ZoneIds.Count > 0 &&
                    AreaGeometryProvider.TryResolveAll(
                        model.Combat.ZoneIds,
                        model.MapInternalNames,
                        out List<ObjectiveAreaPreview> areas))
                {
                    _areaPreview = areas[0];
                    foreach (ObjectiveAreaPreview area in areas)
                    {
                        GameObject visual = AreaMapPreviewFactory.Build(visualRoot, area, _font);
                        if (visual != null)
                        {
                            visual.SetActive(false);
                            _visualPages.Add(visual);
                        }
                    }
                }
                if (_visualPages.Count > 1)
                {
                    _visualPage = 0;
                    _nextVisualRotation = Time.unscaledTime + Settings.ItemRotationInterval;
                }

                RectTransform detailsRoot = CreateRect("Details", panel);
                detailsRoot.anchorMin = new Vector2(0f, 0f);
                detailsRoot.anchorMax = new Vector2(1f, 1f);
                detailsRoot.offsetMin = new Vector2(VisualWidth + 28f, 12f);
                detailsRoot.offsetMax = new Vector2(-14f, -12f);

                RectTransform titleViewport = CreateRect("TitleViewport", detailsRoot);
                titleViewport.gameObject.AddComponent<RectMask2D>();
                titleViewport.anchorMin = new Vector2(0f, 1f);
                titleViewport.anchorMax = new Vector2(1f, 1f);
                titleViewport.pivot = new Vector2(0.5f, 1f);
                titleViewport.sizeDelta = new Vector2(0f, 38f);
                titleViewport.anchoredPosition = Vector2.zero;

                TMP_Text title = CreateText(
                    "Title",
                    titleViewport,
                    TextAlignmentOptions.MidlineLeft,
                    24f,
                    new Color(0.86f, 0.82f, 0.67f));
                title.rectTransform.anchorMin = new Vector2(0f, 0f);
                title.rectTransform.anchorMax = new Vector2(0f, 1f);
                title.rectTransform.pivot = new Vector2(0f, 0.5f);
                title.rectTransform.sizeDelta = new Vector2(0f, 0f);
                title.enableWordWrapping = false;
                title.overflowMode = TextOverflowModes.Overflow;
                title.text = BuildTitle(model, portraitName);
                ScrollingTitle.Attach(title, titleViewport);
                CreateSummaryBadges(model, detailsRoot, conditionIcon);

                TMP_Text details = CreateText(
                    "Text",
                    detailsRoot,
                    TextAlignmentOptions.TopLeft,
                    17f,
                    new Color(0.90f, 0.90f, 0.87f));
                details.enableWordWrapping = true;
                details.overflowMode = TextOverflowModes.Ellipsis;
                details.rectTransform.anchorMin = new Vector2(0f, 0f);
                details.rectTransform.anchorMax = new Vector2(1f, 1f);
                details.rectTransform.offsetMin = new Vector2(
                    0f,
                    12f + requirementRows * RequirementRowHeight);
                details.rectTransform.offsetMax = new Vector2(0f, -86f);
                details.text = BuildDetails(model);
                CreateInlineStatusIcons(details, model.Status);

                float weaponBottom = (hasWeaponMods ? RequirementRowHeight : 0f) +
                    (hasEquipment ? RequirementRowHeight : 0f);
                CreateWeaponRow(model, detailsRoot, weaponBottom);
                CreateWeaponModRow(detailsRoot, hasEquipment ? RequirementRowHeight : 0f);
                CreateEquipmentRow(detailsRoot);
                PositionNearPointer(panel, canvas);
            }

            private static Vector2 GetCrispNativeIconSize(Sprite sprite)
            {
                if (sprite == null)
                {
                    return new Vector2(32f, 32f);
                }

                // HUD status sprites are intentionally small. Showing them at
                // their source-pixel size avoids the heavy bilinear blur caused
                // by the former fixed 88 px preview.
                float width = Mathf.Max(1f, sprite.rect.width);
                float height = Mathf.Max(1f, sprite.rect.height);
                float shrink = Mathf.Min(1f, 56f / Mathf.Max(width, height));
                return new Vector2(
                    Mathf.Round(width * shrink),
                    Mathf.Round(height * shrink));
            }

            private static void CreateInlineStatusIcons(
                TMP_Text details,
                StatusObjectivePreview status)
            {
                if (details == null || status == null)
                {
                    return;
                }

                var renderedNames = new HashSet<string>(StringComparer.Ordinal);
                int iconIndex = 0;
                for (int requirementIndex = 0;
                    requirementIndex < status.Effects.Count;
                    requirementIndex++)
                {
                    StatusEffectRequirement requirement = status.Effects[requirementIndex];
                    if (requirement == null)
                    {
                        continue;
                    }
                    for (int effectIndex = 0;
                        effectIndex < requirement.Effects.Count;
                        effectIndex++)
                    {
                        string effectId = requirement.Effects[effectIndex];
                        string displayName = StatusObjectiveFormatter.LocalizeEffect(effectId);
                        if (string.IsNullOrEmpty(displayName) ||
                            !renderedNames.Add("effect:" + displayName) ||
                            !HealthEffectIconResolver.TryGetSprite(effectId, out Sprite sprite))
                        {
                            continue;
                        }

                        Image icon = CreateImage(
                            "InlineStatusIcon." + iconIndex++,
                            details.rectTransform);
                        icon.sprite = sprite;
                        icon.color = Color.white;
                        icon.preserveAspect = true;
                        icon.raycastTarget = false;
                        InlineTextIconLayout.Attach(
                            details,
                            icon,
                            "自身状态：" + displayName,
                            new Vector2(20f, 20f),
                            new Vector2(5f, 0f));
                    }
                }

                for (int i = 0; i < status.BuffIds.Count; i++)
                {
                    string buffId = status.BuffIds[i];
                    string displayName = StatusObjectiveFormatter.LocalizeBuff(buffId);
                    if (string.IsNullOrEmpty(displayName) ||
                        !renderedNames.Add("buff:" + displayName) ||
                        !HealthEffectIconResolver.TryGetBuffSprite(buffId, out Sprite sprite))
                    {
                        continue;
                    }

                    Image icon = CreateImage("InlineBuffIcon." + iconIndex++, details.rectTransform);
                    icon.sprite = sprite;
                    icon.color = Color.white;
                    icon.preserveAspect = true;
                    icon.raycastTarget = false;
                    InlineTextIconLayout.Attach(
                        details,
                        icon,
                        "所需增益：" + displayName,
                        new Vector2(20f, 20f),
                        new Vector2(5f, 0f));
                }
            }

            private void CreateWeaponRow(
                ObjectivePreviewModel model,
                RectTransform parent,
                float bottomOffset)
            {
                if (model.Combat.WeaponTemplateIds.Count == 0)
                {
                    return;
                }

                TMP_Text label = CreateText(
                    "WeaponLabel",
                    parent,
                    TextAlignmentOptions.BottomLeft,
                    15f,
                    model.Combat.WeaponTemplateIds.Count == 1
                        ? RequirementColor(RequirementVisualKind.Supported)
                        : RequirementColor(RequirementVisualKind.Special));
                label.rectTransform.anchorMin = new Vector2(0f, 0f);
                label.rectTransform.anchorMax = new Vector2(1f, 0f);
                label.rectTransform.pivot = new Vector2(0f, 0f);
                label.rectTransform.anchoredPosition = new Vector2(0f, bottomOffset + 92f);
                label.rectTransform.sizeDelta = new Vector2(0f, 22f);
                label.text = "任务要求武器";

                int count = Math.Min(WeaponSlotCount, model.Combat.WeaponTemplateIds.Count);
                for (int i = 0; i < count; i++)
                {
                    Image cell = CreateImage("Weapon" + i, parent);
                    RectTransform rect = cell.rectTransform;
                    rect.anchorMin = Vector2.zero;
                    rect.anchorMax = Vector2.zero;
                    rect.pivot = Vector2.zero;
                    rect.sizeDelta = new Vector2(WeaponCellSize, WeaponCellSize);
                    rect.anchoredPosition = new Vector2(i * WeaponCellSpacing, bottomOffset + 2f);
                    cell.color = new Color(0.14f, 0.14f, 0.13f, 0.96f);
                    var border = cell.gameObject.AddComponent<Outline>();
                    border.effectColor = model.Combat.WeaponTemplateIds.Count == 1
                        ? RequirementColor(RequirementVisualKind.Supported)
                        : RequirementColor(RequirementVisualKind.Special);
                    border.effectDistance = new Vector2(1f, -1f);

                    Image icon = CreateImage("Icon", rect);
                    Stretch(icon.rectTransform, 4f);
                    icon.enabled = false;

                    TMP_Text fallback = CreateText(
                        "Fallback",
                        rect,
                        TextAlignmentOptions.Center,
                        12f,
                        new Color(0.78f, 0.76f, 0.67f));
                    Stretch(fallback.rectTransform, 5f);
                    fallback.text = "加载中";
                    _weaponCells.Add(cell);
                    _weaponIcons.Add(icon);
                    _weaponFallbacks.Add(fallback);
                }

                if (model.Combat.WeaponTemplateIds.Count > WeaponSlotCount)
                {
                    _weaponPageText = CreateText(
                        "WeaponPage",
                        parent,
                        TextAlignmentOptions.BottomRight,
                        14f,
                        new Color(0.72f, 0.72f, 0.68f));
                    _weaponPageText.rectTransform.anchorMin = new Vector2(0f, 0f);
                    _weaponPageText.rectTransform.anchorMax = new Vector2(1f, 0f);
                    _weaponPageText.rectTransform.pivot = new Vector2(1f, 0f);
                    _weaponPageText.rectTransform.anchoredPosition = new Vector2(0f, bottomOffset + 92f);
                    _weaponPageText.rectTransform.sizeDelta = new Vector2(0f, 22f);
                }

                _weaponPage = 0;
                ShowWeaponPage();
            }

            private void ShowWeaponPage()
            {
                if (_model == null || _model.Combat == null || _weaponIcons.Count == 0)
                {
                    return;
                }

                IList<string> templateIds = _model.Combat.WeaponTemplateIds;
                int start = _weaponPage * WeaponSlotCount;
                _weaponRenderVersion++;
                _weaponLoad.Begin(Math.Min(WeaponSlotCount, templateIds.Count - start),
                    Time.unscaledTime, Settings.ItemRotationInterval);
                for (int slot = 0; slot < _weaponIcons.Count; slot++)
                {
                    int itemIndex = start + slot;
                    bool visible = itemIndex < templateIds.Count;
                    _weaponCells[slot].gameObject.SetActive(visible);
                    Image icon = _weaponIcons[slot];
                    TMP_Text fallback = _weaponFallbacks[slot];
                    icon.sprite = null;
                    icon.enabled = false;
                    fallback.gameObject.SetActive(visible);
                    if (visible)
                    {
                        string templateId = templateIds[itemIndex];
                        fallback.text = SafeEquipmentName(templateId);
                        if (ItemIconCache.TryGet(templateId, out Sprite cached))
                        {
                            ApplyEquipmentIcon(icon, fallback, cached);
                            _weaponLoad.Complete(_weaponRenderVersion, Time.unscaledTime, Settings.ItemRotationInterval);
                        }
                        else
                        {
                            RequestWeaponIcon(
                                templateId,
                                icon,
                                fallback,
                                _version,
                                _weaponRenderVersion);
                        }
                    }
                }


                if (_weaponPageText != null)
                {
                    int end = Math.Min(start + WeaponSlotCount, templateIds.Count);
                    _weaponPageText.text = string.Format("{0}–{1}/{2}", start + 1, end, templateIds.Count);
                }

                PrefetchNextWeaponPage(templateIds);
            }

            private void RequestWeaponIcon(
                string templateId,
                Image target,
                TMP_Text fallback,
                int version,
                int renderVersion)
            {
                ItemIconCache.Request(templateId, sprite =>
                {
                    if (this == null || version != _version)
                    {
                        return;
                    }

                    if (renderVersion != _weaponRenderVersion || target == null || fallback == null)
                    {
                        return;
                    }

                    if (sprite != null)
                    {
                        ApplyEquipmentIcon(target, fallback, sprite);
                    }
                    _weaponLoad.Complete(renderVersion, Time.unscaledTime, Settings.ItemRotationInterval);
                }, true);
            }

            private void PrefetchNextWeaponPage(IList<string> templateIds)
            {
                if (templateIds == null || templateIds.Count <= WeaponSlotCount)
                {
                    return;
                }

                int pageCount = (templateIds.Count + WeaponSlotCount - 1) / WeaponSlotCount;
                int nextPage = (_weaponPage + 1) % pageCount;
                int start = nextPage * WeaponSlotCount;
                int end = Math.Min(start + WeaponSlotCount, templateIds.Count);
                for (int index = start; index < end; index++)
                {
                    if (!ItemIconCache.TryGet(templateIds[index], out Sprite ignored))
                    {
                        ItemIconCache.Request(templateIds[index], null, false);
                    }
                }
            }

            private static void PrefetchTemplates(IList<string> templateIds)
            {
                for (int i = 0; i < templateIds.Count; i++)
                    ItemIconCache.Request(templateIds[i], null, false);
            }

            private void BuildEquipmentPages()
            {
                _equipmentPages.Clear();
                if (_model == null || _model.Combat == null)
                {
                    return;
                }

                IList<ConditionEquipment> conditions = _model.Combat.PlayerEquipmentConditions;
                for (int conditionIndex = 0; conditionIndex < conditions.Count; conditionIndex++)
                {
                    ConditionEquipment condition = conditions[conditionIndex];
                    if (condition == null)
                    {
                        continue;
                    }

                    bool statusAvailable = TryEquipmentSatisfied(condition, out bool satisfied);
                    AddEquipmentPages(
                        RuntimeApi.Groups(condition.equipmentInclusive),
                        "必须",
                        false,
                        conditionIndex,
                        conditions.Count,
                        statusAvailable,
                        satisfied);
                    AddEquipmentPages(
                        RuntimeApi.Groups(condition.equipmentExclusive),
                        "禁止",
                        true,
                        conditionIndex,
                        conditions.Count,
                        statusAvailable,
                        satisfied);
                }
            }

            private void BuildWeaponModPages()
            {
                _weaponModPages.Clear();
                if (_model == null || _model.Combat == null)
                {
                    return;
                }
                AddWeaponModPages(_model.Combat.WeaponModsInclusive, false);
                AddWeaponModPages(_model.Combat.WeaponModsExclusive, true);
            }

            private void AddWeaponModPages(
                IList<List<string>> groups,
                bool isExclusive)
            {
                if (groups == null || groups.Count == 0)
                {
                    return;
                }

                bool singletonAlternatives = groups.All(group =>
                    group == null || group.Count <= 1);
                if (singletonAlternatives)
                {
                    List<string> ids = groups
                        .Where(group => group != null && group.Count == 1)
                        .Select(group => group[0])
                        .ToList();
                    AddChunkedWeaponModPages(
                        ids,
                        isExclusive
                            ? "武器配件 · 禁止列表"
                            : ids.Count == 1
                                ? "武器配件 · 必须使用"
                                : "武器配件 · 必须（任选其一）",
                        isExclusive,
                        isExclusive
                            ? RequirementVisualKind.Disabled
                            : ids.Count == 1
                                ? RequirementVisualKind.Supported
                                : RequirementVisualKind.Special);
                    return;
                }

                for (int groupIndex = 0; groupIndex < groups.Count; groupIndex++)
                {
                    List<string> group = groups[groupIndex];
                    if (group == null || group.Count == 0)
                    {
                        continue;
                    }
                    AddChunkedWeaponModPages(
                        group,
                        string.Format(
                            "武器配件 · {0}组合 {1}/{2}",
                            isExclusive ? "禁止" : "必须",
                            groupIndex + 1,
                            groups.Count),
                        isExclusive,
                        isExclusive
                            ? RequirementVisualKind.Disabled
                            : RequirementVisualKind.Special);
                }
            }

            private void AddChunkedWeaponModPages(
                IList<string> ids,
                string label,
                bool isExclusive,
                RequirementVisualKind visualKind)
            {
                for (int start = 0; start < ids.Count; start += WeaponSlotCount)
                {
                    var page = new WeaponModPage
                    {
                        Label = label,
                        IsExclusive = isExclusive,
                        VisualKind = visualKind
                    };
                    int end = Math.Min(start + WeaponSlotCount, ids.Count);
                    for (int i = start; i < end; i++)
                    {
                        page.TemplateIds.Add(ids[i]);
                    }
                    _weaponModPages.Add(page);
                }
            }

            private void CreateWeaponModRow(RectTransform parent, float bottomOffset)
            {
                if (_weaponModPages.Count == 0)
                {
                    return;
                }

                _weaponModLabel = CreateText(
                    "WeaponModLabel",
                    parent,
                    TextAlignmentOptions.BottomLeft,
                    15f,
                    new Color(0.72f, 0.72f, 0.68f));
                _weaponModLabel.rectTransform.anchorMin = new Vector2(0f, 0f);
                _weaponModLabel.rectTransform.anchorMax = new Vector2(1f, 0f);
                _weaponModLabel.rectTransform.pivot = new Vector2(0f, 0f);
                _weaponModLabel.rectTransform.anchoredPosition =
                    new Vector2(0f, bottomOffset + 92f);
                _weaponModLabel.rectTransform.sizeDelta = new Vector2(0f, 22f);

                for (int i = 0; i < WeaponSlotCount; i++)
                {
                    Image cell = CreateImage("WeaponMod" + i, parent);
                    RectTransform rect = cell.rectTransform;
                    rect.anchorMin = Vector2.zero;
                    rect.anchorMax = Vector2.zero;
                    rect.pivot = Vector2.zero;
                    rect.sizeDelta = new Vector2(WeaponCellSize, WeaponCellSize);
                    rect.anchoredPosition = new Vector2(
                        i * WeaponCellSpacing,
                        bottomOffset + 2f);
                    cell.color = new Color(0.14f, 0.14f, 0.13f, 0.96f);
                    Outline border = cell.gameObject.AddComponent<Outline>();
                    border.effectDistance = new Vector2(1f, -1f);

                    Image icon = CreateImage("Icon", rect);
                    Stretch(icon.rectTransform, 4f);
                    icon.enabled = false;

                    TMP_Text fallback = CreateText(
                        "Fallback",
                        rect,
                        TextAlignmentOptions.Center,
                        13f,
                        new Color(0.78f, 0.76f, 0.67f));
                    Stretch(fallback.rectTransform, 4f);
                    fallback.text = "配件";

                    TMP_Text banMark = CreateText(
                        "BanMark",
                        rect,
                        TextAlignmentOptions.TopRight,
                        23f,
                        new Color(0.96f, 0.22f, 0.16f, 1f));
                    RectTransform banRect = banMark.rectTransform;
                    banRect.anchorMin = new Vector2(0.56f, 0.56f);
                    banRect.anchorMax = Vector2.one;
                    banRect.offsetMin = Vector2.zero;
                    banRect.offsetMax = new Vector2(-3f, -1f);
                    banMark.text = "×";
                    banMark.fontStyle = FontStyles.Bold;
                    banMark.outlineWidth = 0.18f;
                    banMark.outlineColor = new Color32(20, 20, 20, 235);
                    banMark.gameObject.SetActive(false);

                    _weaponModCells.Add(cell);
                    _weaponModIcons.Add(icon);
                    _weaponModFallbacks.Add(fallback);
                    _weaponModBanMarks.Add(banMark);
                    _weaponModBorders.Add(border);
                }

                _weaponModPageText = CreateText(
                    "WeaponModPage",
                    parent,
                    TextAlignmentOptions.BottomRight,
                    14f,
                    new Color(0.72f, 0.72f, 0.68f));
                _weaponModPageText.rectTransform.anchorMin = new Vector2(0f, 0f);
                _weaponModPageText.rectTransform.anchorMax = new Vector2(1f, 0f);
                _weaponModPageText.rectTransform.pivot = new Vector2(1f, 0f);
                _weaponModPageText.rectTransform.anchoredPosition =
                    new Vector2(0f, bottomOffset + 92f);
                _weaponModPageText.rectTransform.sizeDelta = new Vector2(0f, 22f);

                _weaponModPage = 0;
                ShowWeaponModPage();
            }

            private void ShowWeaponModPage()
            {
                if (_weaponModPages.Count == 0 || _weaponModIcons.Count == 0)
                {
                    return;
                }

                WeaponModPage page = _weaponModPages[_weaponModPage];
                Color ruleColor = RequirementColor(page.VisualKind);
                _weaponModLabel.text = page.Label;
                _weaponModLabel.color = ruleColor;
                _weaponModRenderVersion++;
                _weaponModLoad.Begin(page.TemplateIds.Count, Time.unscaledTime, Settings.ItemRotationInterval);

                for (int slot = 0; slot < _weaponModIcons.Count; slot++)
                {
                    bool visible = slot < page.TemplateIds.Count;
                    _weaponModCells[slot].gameObject.SetActive(visible);
                    _weaponModBorders[slot].effectColor = ruleColor;
                    Image icon = _weaponModIcons[slot];
                    TMP_Text fallback = _weaponModFallbacks[slot];
                    TMP_Text banMark = _weaponModBanMarks[slot];
                    icon.sprite = null;
                    icon.enabled = false;
                    fallback.gameObject.SetActive(visible);
                    banMark.gameObject.SetActive(visible && page.IsExclusive);
                    if (!visible)
                    {
                        continue;
                    }

                    string templateId = page.TemplateIds[slot];
                    fallback.text = SafeEquipmentName(templateId);
                    if (ItemIconCache.TryGet(templateId, out Sprite cached))
                    {
                        ApplyEquipmentIcon(icon, fallback, cached);
                        _weaponModLoad.Complete(_weaponModRenderVersion, Time.unscaledTime, Settings.ItemRotationInterval);
                    }
                    else
                    {
                        RequestWeaponModIcon(
                            templateId,
                            icon,
                            fallback,
                            _version,
                            _weaponModRenderVersion);
                    }
                }

                _weaponModPageText.text = _weaponModPages.Count > 1
                    ? string.Format("{0}/{1}", _weaponModPage + 1, _weaponModPages.Count)
                    : string.Empty;
                if (_weaponModPages.Count > 1)
                    PrefetchTemplates(_weaponModPages[(_weaponModPage + 1) % _weaponModPages.Count].TemplateIds);
            }

            private void RequestWeaponModIcon(
                string templateId,
                Image icon,
                TMP_Text fallback,
                int version,
                int renderVersion)
            {
                ItemIconCache.Request(templateId, sprite =>
                {
                    if (this == null || version != _version ||
                        renderVersion != _weaponModRenderVersion ||
                        icon == null || fallback == null)
                    {
                        return;
                    }
                    ApplyEquipmentIcon(icon, fallback, sprite);
                    _weaponModLoad.Complete(renderVersion, Time.unscaledTime, Settings.ItemRotationInterval);
                }, true);
            }

            private void AddEquipmentPages(
                string[][] groups,
                string ruleKind,
                bool isExclusive,
                int conditionIndex,
                int conditionCount,
                bool statusAvailable,
                bool satisfied)
            {
                if (groups == null || groups.Length == 0)
                {
                    return;
                }

                string conditionSuffix = conditionCount > 1
                    ? string.Format(" {0}/{1}", conditionIndex + 1, conditionCount)
                    : string.Empty;
                bool alternatives = true;
                for (int i = 0; i < groups.Length; i++)
                {
                    if (groups[i] != null && groups[i].Length > 1)
                    {
                        alternatives = false;
                        break;
                    }
                }

                if (alternatives)
                {
                    var ids = new List<string>();
                    for (int i = 0; i < groups.Length; i++)
                    {
                        if (groups[i] != null && groups[i].Length == 1 &&
                            !string.IsNullOrEmpty(groups[i][0]))
                        {
                            ids.Add(groups[i][0]);
                        }
                    }
                    AddChunkedEquipmentPages(
                        ids,
                        "自身装备 · " + (ruleKind == "必须"
                            ? ids.Count == 1
                                ? "必须使用"
                                : "必须（任选其一）"
                            : "禁止列表") + conditionSuffix,
                        statusAvailable,
                        satisfied,
                        isExclusive,
                        isExclusive
                            ? RequirementVisualKind.Disabled
                            : ids.Count == 1
                                ? RequirementVisualKind.Supported
                                : RequirementVisualKind.Special);
                    return;
                }

                for (int groupIndex = 0; groupIndex < groups.Length; groupIndex++)
                {
                    string[] group = groups[groupIndex];
                    if (group == null || group.Length == 0)
                    {
                        continue;
                    }
                    var ids = new List<string>();
                    for (int i = 0; i < group.Length; i++)
                    {
                        if (!string.IsNullOrEmpty(group[i]))
                        {
                            ids.Add(group[i]);
                        }
                    }
                    AddChunkedEquipmentPages(
                        ids,
                        string.Format(
                            "自身装备 · {0}组合 {1}/{2}{3}",
                            ruleKind,
                            groupIndex + 1,
                            groups.Length,
                            conditionSuffix),
                        statusAvailable,
                        satisfied,
                        isExclusive,
                        isExclusive
                            ? RequirementVisualKind.Disabled
                            : RequirementVisualKind.Special);
                }
            }

            private void AddChunkedEquipmentPages(
                IList<string> ids,
                string label,
                bool statusAvailable,
                bool satisfied,
                bool isExclusive,
                RequirementVisualKind visualKind)
            {
                for (int start = 0; start < ids.Count; start += WeaponSlotCount)
                {
                    var page = new EquipmentPage
                    {
                        Label = label,
                        StatusAvailable = statusAvailable,
                        ConditionSatisfied = satisfied,
                        IsExclusive = isExclusive,
                        VisualKind = visualKind
                    };
                    int end = Math.Min(start + WeaponSlotCount, ids.Count);
                    for (int i = start; i < end; i++)
                    {
                        page.TemplateIds.Add(ids[i]);
                    }
                    _equipmentPages.Add(page);
                }
            }

            private bool TryEquipmentSatisfied(ConditionEquipment condition, out bool satisfied)
            {
                satisfied = false;
                if (_inventory == null || condition == null)
                {
                    return false;
                }
                try
                {
                    satisfied = new ConditionEquipmentProgressChecker(condition).Test(_inventory);
                    return true;
                }
                catch (Exception ex)
                {
                    ObjectsPreviewPlugin.LogDebug("Unable to evaluate player equipment rule: " + ex.Message);
                    return false;
                }
            }

            private string BuildEquipmentProblemDetails(IList<ConditionEquipment> conditions)
            {
                var messages = new List<string>();
                for (int conditionIndex = 0; conditionIndex < conditions.Count; conditionIndex++)
                {
                    ConditionEquipment condition = conditions[conditionIndex];
                    if (condition == null ||
                        !TryEquipmentSatisfied(condition, out bool conditionSatisfied) ||
                        conditionSatisfied ||
                        !TryGetPlayerEquipment(condition, out List<string> equipped))
                    {
                        continue;
                    }

                    string[][] exclusive = RuntimeApi.Groups(condition.equipmentExclusive);
                    if (exclusive != null)
                    {
                        var conflicts = new List<string>();
                        for (int groupIndex = 0; groupIndex < exclusive.Length; groupIndex++)
                        {
                            string[] group = exclusive[groupIndex];
                            if (group != null && group.Length > 0 &&
                                group.All(templateId => equipped.Contains(templateId)))
                            {
                                conflicts.AddRange(group);
                            }
                        }
                        if (conflicts.Count > 0)
                        {
                            messages.Add("冲突禁用装备：\n" +
                                FormatEquipmentNamesLines(conflicts));
                        }
                    }

                    string[][] inclusive = RuntimeApi.Groups(condition.equipmentInclusive);
                    if (inclusive == null || inclusive.Length == 0)
                    {
                        continue;
                    }

                    var missingByGroup = new List<List<string>>();
                    bool oneGroupSatisfied = false;
                    for (int groupIndex = 0; groupIndex < inclusive.Length; groupIndex++)
                    {
                        string[] group = inclusive[groupIndex];
                        if (group == null || group.Length == 0)
                        {
                            continue;
                        }
                        List<string> missing = group
                            .Where(templateId => !IsRequiredEquipmentPresent(
                                templateId,
                                equipped,
                                condition.TargetIsCategory))
                            .ToList();
                        if (missing.Count == 0)
                        {
                            oneGroupSatisfied = true;
                            break;
                        }
                        missingByGroup.Add(missing);
                    }
                    if (oneGroupSatisfied || missingByGroup.Count == 0)
                    {
                        continue;
                    }

                    bool singletonAlternatives = inclusive.All(group =>
                        group == null || group.Length <= 1);
                    if (singletonAlternatives)
                    {
                        IEnumerable<string> alternatives = inclusive
                            .Where(group => group != null && group.Length == 1)
                            .Select(group => group[0]);
                        messages.Add("需要装备其中之一：" + FormatEquipmentNames(alternatives));
                    }
                    else
                    {
                        List<string> closestMissing = missingByGroup
                            .OrderBy(group => group.Count)
                            .First();
                        messages.Add("最接近的允许组合仍缺：" +
                            FormatEquipmentNames(closestMissing));
                    }
                }
                return string.Join("\n", messages.ToArray());
            }

            private bool TryGetPlayerEquipment(
                ConditionEquipment condition,
                out List<string> equipped)
            {
                equipped = null;
                if (_inventory == null || condition == null)
                {
                    return false;
                }
                try
                {
                    equipped = condition.IncludeNotEquippedItems
                        ? _inventory.GetPlayerItems(EPlayerItems.Equipment)
                            .Select(item => item.StringTemplateId)
                            .ToList()
                        : new List<string>(_inventory.EquippedInSlotsTemplateIds);
                    return true;
                }
                catch (Exception ex)
                {
                    ObjectsPreviewPlugin.LogDebug("Unable to enumerate player equipment: " + ex.Message);
                    return false;
                }
            }

            private static bool IsRequiredEquipmentPresent(
                string templateId,
                IList<string> equipped,
                bool targetIsCategory)
            {
                if (equipped.Contains(templateId))
                {
                    return true;
                }
                if (!targetIsCategory)
                {
                    return false;
                }
                try
                {
                    IBaseHandbook handbook = Singleton<IBaseHandbook>.Instance;
                    return handbook != null && equipped.Any(value =>
                        handbook.IsChildOf(value, templateId));
                }
                catch
                {
                    return false;
                }
            }

            private static string FormatEquipmentNames(IEnumerable<string> templateIds)
            {
                const int maximumNames = 4;
                List<string> ids = templateIds
                    .Where(value => !string.IsNullOrEmpty(value))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();
                var names = new List<string>();
                int shown = Math.Min(maximumNames, ids.Count);
                for (int i = 0; i < shown; i++)
                {
                    names.Add(SafeEquipmentDisplayName(ids[i]));
                }
                string result = string.Join(" / ", names.ToArray());
                if (ids.Count > shown)
                {
                    result += string.Format(" 等 {0} 项", ids.Count);
                }
                return result;
            }

            private static string FormatEquipmentNamesLines(IEnumerable<string> templateIds)
            {
                List<string> names = templateIds
                    .Where(value => !string.IsNullOrEmpty(value))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .Select(value => "  • " + SafeEquipmentDisplayName(value))
                    .ToList();
                return string.Join("\n", names.ToArray());
            }

            private static string BuildWeaponModDetails(CombatObjectivePreview combat)
            {
                var lines = new List<string>();
                AddWeaponModDetailLine(lines, combat.WeaponModsInclusive, false);
                AddWeaponModDetailLine(lines, combat.WeaponModsExclusive, true);
                return string.Join("\n", lines.ToArray());
            }

            private static void AddWeaponModDetailLine(
                List<string> lines,
                IList<List<string>> groups,
                bool isExclusive)
            {
                if (groups == null || groups.Count == 0)
                {
                    return;
                }

                bool singletonAlternatives = groups.All(group =>
                    group == null || group.Count <= 1);
                if (singletonAlternatives)
                {
                    IEnumerable<string> ids = groups
                        .Where(group => group != null && group.Count == 1)
                        .Select(group => group[0]);
                    lines.Add((isExclusive
                        ? "禁止安装："
                        : "必须安装（任选其一）：") + FormatEquipmentNames(ids));
                    return;
                }

                List<string> firstGroup = groups.FirstOrDefault(group =>
                    group != null && group.Count > 0);
                if (firstGroup == null)
                {
                    return;
                }
                string suffix = groups.Count > 1
                    ? string.Format("（另有 {0} 种可选组合）", groups.Count - 1)
                    : string.Empty;
                lines.Add((isExclusive
                    ? "禁止同时安装："
                    : "必须同时安装：") +
                    FormatEquipmentNames(firstGroup) + suffix);
            }

            private static string SafeEquipmentDisplayName(string templateId)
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

            private static Color RequirementColor(RequirementVisualKind kind)
            {
                switch (kind)
                {
                    case RequirementVisualKind.Disabled:
                        return new Color(0.86f, 0.25f, 0.18f, 0.96f);
                    case RequirementVisualKind.Supported:
                        return new Color(0.39f, 0.78f, 0.24f, 0.96f);
                    default:
                        return new Color(0.90f, 0.72f, 0.24f, 0.96f);
                }
            }

            private static string Colorize(string text, Color color)
            {
                return "<color=#" + ColorUtility.ToHtmlStringRGB(color) + ">" +
                    text + "</color>";
            }

            private void CreateEquipmentRow(RectTransform parent)
            {
                if (_equipmentPages.Count == 0)
                {
                    return;
                }

                _equipmentLabel = CreateText(
                    "EquipmentLabel",
                    parent,
                    TextAlignmentOptions.BottomLeft,
                    15f,
                    new Color(0.72f, 0.72f, 0.68f));
                _equipmentLabel.rectTransform.anchorMin = new Vector2(0f, 0f);
                _equipmentLabel.rectTransform.anchorMax = new Vector2(1f, 0f);
                _equipmentLabel.rectTransform.pivot = new Vector2(0f, 0f);
                _equipmentLabel.rectTransform.anchoredPosition = new Vector2(0f, 92f);
                _equipmentLabel.rectTransform.sizeDelta = new Vector2(0f, 22f);

                for (int i = 0; i < WeaponSlotCount; i++)
                {
                    Image cell = CreateImage("Equipment" + i, parent);
                    RectTransform rect = cell.rectTransform;
                    rect.anchorMin = Vector2.zero;
                    rect.anchorMax = Vector2.zero;
                    rect.pivot = Vector2.zero;
                    rect.sizeDelta = new Vector2(WeaponCellSize, WeaponCellSize);
                    rect.anchoredPosition = new Vector2(i * WeaponCellSpacing, 2f);
                    cell.color = new Color(0.14f, 0.14f, 0.13f, 0.96f);
                    Outline border = cell.gameObject.AddComponent<Outline>();
                    border.effectDistance = new Vector2(1f, -1f);

                    Image icon = CreateImage("Icon", rect);
                    Stretch(icon.rectTransform, 4f);
                    icon.enabled = false;

                    TMP_Text fallback = CreateText(
                        "Fallback",
                        rect,
                        TextAlignmentOptions.Center,
                        13f,
                        new Color(0.78f, 0.76f, 0.67f));
                    Stretch(fallback.rectTransform, 4f);
                    fallback.text = "装备";

                    TMP_Text banMark = CreateText(
                        "BanMark",
                        rect,
                        TextAlignmentOptions.TopRight,
                        23f,
                        new Color(0.96f, 0.22f, 0.16f, 1f));
                    RectTransform banRect = banMark.rectTransform;
                    banRect.anchorMin = new Vector2(0.56f, 0.56f);
                    banRect.anchorMax = Vector2.one;
                    banRect.offsetMin = Vector2.zero;
                    banRect.offsetMax = new Vector2(-3f, -1f);
                    banMark.text = "×";
                    banMark.fontStyle = FontStyles.Bold;
                    banMark.outlineWidth = 0.18f;
                    banMark.outlineColor = new Color32(20, 20, 20, 235);
                    banMark.gameObject.SetActive(false);

                    _equipmentCells.Add(cell);
                    _equipmentIcons.Add(icon);
                    _equipmentFallbacks.Add(fallback);
                    _equipmentBanMarks.Add(banMark);
                    _equipmentBorders.Add(border);
                }

                _equipmentPageText = CreateText(
                    "EquipmentPage",
                    parent,
                    TextAlignmentOptions.BottomRight,
                    14f,
                    new Color(0.72f, 0.72f, 0.68f));
                _equipmentPageText.rectTransform.anchorMin = new Vector2(0f, 0f);
                _equipmentPageText.rectTransform.anchorMax = new Vector2(1f, 0f);
                _equipmentPageText.rectTransform.pivot = new Vector2(1f, 0f);
                _equipmentPageText.rectTransform.anchoredPosition = new Vector2(0f, 92f);
                _equipmentPageText.rectTransform.sizeDelta = new Vector2(0f, 22f);

                _equipmentPage = 0;
                ShowEquipmentPage();
            }

            private void ShowEquipmentPage()
            {
                if (_equipmentPages.Count == 0 || _equipmentIcons.Count == 0)
                {
                    return;
                }

                EquipmentPage page = _equipmentPages[_equipmentPage];
                string state = !page.StatusAvailable
                    ? "读取中"
                    : page.ConditionSatisfied ? "已符合" : "未符合";
                Color statusColor = !page.StatusAvailable
                    ? new Color(0.55f, 0.55f, 0.52f, 0.9f)
                    : page.ConditionSatisfied
                        ? new Color(0.40f, 0.78f, 0.25f, 0.95f)
                        : new Color(0.82f, 0.34f, 0.24f, 0.95f);
                _equipmentLabel.text = page.Label + " · " +
                    Colorize(state, statusColor);
                Color ruleColor = RequirementColor(page.VisualKind);
                _equipmentLabel.color = ruleColor;

                _equipmentRenderVersion++;
                _equipmentLoad.Begin(page.TemplateIds.Count, Time.unscaledTime, Settings.ItemRotationInterval);
                for (int slot = 0; slot < _equipmentIcons.Count; slot++)
                {
                    bool visible = slot < page.TemplateIds.Count;
                    _equipmentCells[slot].gameObject.SetActive(visible);
                    _equipmentBorders[slot].effectColor = ruleColor;
                    Image icon = _equipmentIcons[slot];
                    TMP_Text fallback = _equipmentFallbacks[slot];
                    TMP_Text banMark = _equipmentBanMarks[slot];
                    icon.sprite = null;
                    icon.enabled = false;
                    fallback.gameObject.SetActive(visible);
                    banMark.gameObject.SetActive(visible && page.IsExclusive);
                    if (!visible)
                    {
                        continue;
                    }

                    string templateId = page.TemplateIds[slot];
                    fallback.text = SafeEquipmentName(templateId);
                    if (ItemIconCache.TryGet(templateId, out Sprite cached))
                    {
                        ApplyEquipmentIcon(icon, fallback, cached);
                        _equipmentLoad.Complete(_equipmentRenderVersion, Time.unscaledTime, Settings.ItemRotationInterval);
                    }
                    else
                    {
                        RequestEquipmentIcon(
                            templateId,
                            icon,
                            fallback,
                            _version,
                            _equipmentRenderVersion);
                    }
                }

                _equipmentPageText.text = _equipmentPages.Count > 1
                    ? string.Format("{0}/{1}", _equipmentPage + 1, _equipmentPages.Count)
                    : string.Empty;
                if (_equipmentPages.Count > 1)
                    PrefetchTemplates(_equipmentPages[(_equipmentPage + 1) % _equipmentPages.Count].TemplateIds);
            }

            private void RequestEquipmentIcon(
                string templateId,
                Image icon,
                TMP_Text fallback,
                int version,
                int renderVersion)
            {
                ItemIconCache.Request(templateId, sprite =>
                {
                    if (this == null || version != _version ||
                        renderVersion != _equipmentRenderVersion || icon == null || fallback == null)
                    {
                        return;
                    }
                    ApplyEquipmentIcon(icon, fallback, sprite);
                    _equipmentLoad.Complete(renderVersion, Time.unscaledTime, Settings.ItemRotationInterval);
                }, true);
            }

            private static void ApplyEquipmentIcon(Image icon, TMP_Text fallback, Sprite sprite)
            {
                if (sprite == null)
                {
                    return;
                }
                icon.sprite = sprite;
                icon.color = Color.white;
                icon.preserveAspect = true;
                icon.enabled = true;
                fallback.gameObject.SetActive(false);
            }

            private static string SafeEquipmentName(string templateId)
            {
                try
                {
                    string shortName = (templateId + " ShortName").Localized(null);
                    if (!string.IsNullOrEmpty(shortName) && shortName != templateId + " ShortName")
                        return shortName;
                    string name = (templateId + " Name").Localized(null);
                    if (!string.IsNullOrEmpty(name) && name != templateId + " Name")
                    {
                        return name.Length > 18 ? name.Substring(0, 17) + "…" : name;
                    }
                }
                catch
                {
                    // Category identifiers do not always have a loaded item template.
                }
                return "装备/类别";
            }

            private void Update()
            {
                float now = Time.unscaledTime;
                if (_visualPages.Count > 1 && now >= _nextVisualRotation)
                {
                    _visualPages[_visualPage].SetActive(false);
                    _visualPage = (_visualPage + 1) % _visualPages.Count;
                    _visualPages[_visualPage].SetActive(true);
                    _nextVisualRotation = now + Settings.ItemRotationInterval;
                }

                if (_rotateAnyPortrait && now >= _nextPortraitRotation)
                {
                    RotateAnyPortrait();
                    _nextPortraitRotation = now + Settings.ItemRotationInterval;
                }

                if (_equipmentPages.Count > 1 && _equipmentLoad.CanAdvance(now))
                {
                    _equipmentPage = (_equipmentPage + 1) % _equipmentPages.Count;
                    ShowEquipmentPage();
                }

                if (_weaponModPages.Count > 1 && _weaponModLoad.CanAdvance(now))
                {
                    _weaponModPage = (_weaponModPage + 1) % _weaponModPages.Count;
                    ShowWeaponModPage();
                }

                if (_model == null || _model.Combat == null ||
                    _model.Combat.WeaponTemplateIds.Count <= WeaponSlotCount ||
                    !_weaponLoad.CanAdvance(now))
                {
                    return;
                }

                int pageCount = (_model.Combat.WeaponTemplateIds.Count + WeaponSlotCount - 1) / WeaponSlotCount;
                _weaponPage = (_weaponPage + 1) % pageCount;
                ShowWeaponPage();
            }

            private void RotateAnyPortrait()
            {
                Sprite previous = _portraitImage != null ? _portraitImage.sprite : null;
                if (CombatPortraitProvider.TryGetRandomPortrait(previous, out Sprite portrait, out string ignoredName))
                {
                    ApplyPortrait(portrait);
                }
            }

            private void ApplyPortrait(Sprite portrait)
            {
                if (_portraitImage == null || portrait == null)
                {
                    return;
                }

                _portraitImage.sprite = portrait;
                _portraitImage.enabled = true;
                if (_portraitFallback != null)
                {
                    _portraitFallback.gameObject.SetActive(false);
                }
            }

            private static bool IsAnyTarget(CombatObjectivePreview combat)
            {
                return combat != null && combat.SavageRoles.Count == 0 &&
                    string.Equals(combat.Target, "Any", StringComparison.OrdinalIgnoreCase);
            }

            private string BuildTitle(ObjectivePreviewModel model, string portraitName)
            {
                if (model.Kind == ObjectivePreviewKind.Shot)
                {
                    return "命中部位";
                }

                return string.IsNullOrEmpty(portraitName)
                    ? "击杀目标"
                    : "击杀目标 · " + portraitName;
            }

            private void CreateSummaryBadges(
                ObjectivePreviewModel model,
                RectTransform parent,
                Sprite conditionIcon)
            {
                CombatObjectivePreview combat = model.Combat;
                RectTransform row = CreateRect("SummaryBadges", parent);
                row.anchorMin = new Vector2(0f, 1f);
                row.anchorMax = new Vector2(1f, 1f);
                row.pivot = new Vector2(0f, 1f);
                row.anchoredPosition = new Vector2(0f, -40f);
                row.sizeDelta = new Vector2(0f, 36f);

                Color countBorder = model.Kind == ObjectivePreviewKind.Shot
                    ? new Color(0.30f, 0.62f, 0.58f, 0.95f)
                    : new Color(0.66f, 0.30f, 0.22f, 0.95f);
                RectTransform countBadge = CreateSummaryBadge(
                    "CountBadge",
                    row,
                    0f,
                    132f,
                    new Color(0.12f, 0.13f, 0.12f, 0.98f),
                    countBorder);

                float countTextLeft = 10f;
                if (conditionIcon != null)
                {
                    Image icon = CreateImage("ConditionIcon", countBadge);
                    icon.rectTransform.anchorMin = new Vector2(0f, 0.5f);
                    icon.rectTransform.anchorMax = new Vector2(0f, 0.5f);
                    icon.rectTransform.pivot = new Vector2(0f, 0.5f);
                    icon.rectTransform.anchoredPosition = new Vector2(8f, 0f);
                    icon.rectTransform.sizeDelta = new Vector2(24f, 24f);
                    icon.sprite = conditionIcon;
                    icon.color = new Color(0.92f, 0.88f, 0.74f, 1f);
                    icon.preserveAspect = true;
                    countTextLeft = 38f;
                }

                TMP_Text countText = CreateText(
                    "Count",
                    countBadge,
                    TextAlignmentOptions.MidlineLeft,
                    16f,
                    new Color(0.92f, 0.90f, 0.84f));
                Stretch(countText.rectTransform, 0f);
                countText.rectTransform.offsetMin = new Vector2(countTextLeft, 0f);
                countText.rectTransform.offsetMax = new Vector2(-8f, 0f);
                countText.text = string.Format(
                    "{0} × {1}",
                    model.Kind == ObjectivePreviewKind.Shot ? "命中" : "击杀",
                    Math.Max(1, model.RequiredCount));

                if (combat.DaytimeFrom == 0 && combat.DaytimeTo == 0)
                {
                    return;
                }

                bool isNight = IsNightTimeRange(combat.DaytimeFrom, combat.DaytimeTo);
                Color timeColor = isNight
                    ? new Color(0.35f, 0.48f, 0.76f, 1f)
                    : new Color(0.88f, 0.66f, 0.24f, 1f);
                RectTransform timeBadge = CreateSummaryBadge(
                    "TimeBadge",
                    row,
                    140f,
                    218f,
                    new Color(0.12f, 0.13f, 0.12f, 0.98f),
                    timeColor);

                Image accent = CreateImage("TimeAccent", timeBadge);
                accent.rectTransform.anchorMin = new Vector2(0f, 0.5f);
                accent.rectTransform.anchorMax = new Vector2(0f, 0.5f);
                accent.rectTransform.pivot = new Vector2(0f, 0.5f);
                accent.rectTransform.anchoredPosition = new Vector2(7f, 0f);
                accent.rectTransform.sizeDelta = new Vector2(5f, 22f);
                accent.color = timeColor;

                TMP_Text timeText = CreateText(
                    "Time",
                    timeBadge,
                    TextAlignmentOptions.MidlineLeft,
                    16f,
                    new Color(0.92f, 0.90f, 0.84f));
                Stretch(timeText.rectTransform, 0f);
                timeText.rectTransform.offsetMin = new Vector2(19f, 0f);
                timeText.rectTransform.offsetMax = new Vector2(-8f, 0f);
                timeText.text = string.Format(
                    "{0}  {1:00}:00–{2:00}:00",
                    isNight ? "夜间" : "日间",
                    combat.DaytimeFrom,
                    combat.DaytimeTo);
            }

            private static RectTransform CreateSummaryBadge(
                string name,
                Transform parent,
                float x,
                float width,
                Color background,
                Color borderColor)
            {
                Image badge = CreateImage(name, parent);
                RectTransform rect = badge.rectTransform;
                rect.anchorMin = new Vector2(0f, 0.5f);
                rect.anchorMax = new Vector2(0f, 0.5f);
                rect.pivot = new Vector2(0f, 0.5f);
                rect.anchoredPosition = new Vector2(x, 0f);
                rect.sizeDelta = new Vector2(width, 32f);
                badge.color = background;

                Image top = CreateImage("TopBorder", rect);
                top.rectTransform.anchorMin = new Vector2(0f, 1f);
                top.rectTransform.anchorMax = new Vector2(1f, 1f);
                top.rectTransform.pivot = new Vector2(0.5f, 1f);
                top.rectTransform.anchoredPosition = Vector2.zero;
                top.rectTransform.sizeDelta = new Vector2(0f, 1.5f);
                top.color = borderColor;

                Image bottom = CreateImage("BottomBorder", rect);
                bottom.rectTransform.anchorMin = new Vector2(0f, 0f);
                bottom.rectTransform.anchorMax = new Vector2(1f, 0f);
                bottom.rectTransform.pivot = new Vector2(0.5f, 0f);
                bottom.rectTransform.anchoredPosition = Vector2.zero;
                bottom.rectTransform.sizeDelta = new Vector2(0f, 1.5f);
                bottom.color = borderColor;

                Image left = CreateImage("LeftBorder", rect);
                left.rectTransform.anchorMin = new Vector2(0f, 0f);
                left.rectTransform.anchorMax = new Vector2(0f, 1f);
                left.rectTransform.pivot = new Vector2(0f, 0.5f);
                left.rectTransform.anchoredPosition = Vector2.zero;
                left.rectTransform.sizeDelta = new Vector2(1.5f, 0f);
                left.color = borderColor;

                Image right = CreateImage("RightBorder", rect);
                right.rectTransform.anchorMin = new Vector2(1f, 0f);
                right.rectTransform.anchorMax = new Vector2(1f, 1f);
                right.rectTransform.pivot = new Vector2(1f, 0.5f);
                right.rectTransform.anchoredPosition = Vector2.zero;
                right.rectTransform.sizeDelta = new Vector2(1.5f, 0f);
                right.color = borderColor;
                return rect;
            }

            private string BuildDetails(ObjectivePreviewModel model)
            {
                CombatObjectivePreview combat = model.Combat;
                var builder = new StringBuilder();

                string failureDetails = QuestFailureFormatter.Build(
                    model.Failure,
                    model.MapInternalNames);
                if (!string.IsNullOrEmpty(failureDetails))
                {
                    builder.AppendLine(failureDetails).AppendLine();
                }
                string compositionDetails = ObjectiveCompositionFormatter.BuildPriorityBlock(model);
                if (!string.IsNullOrEmpty(compositionDetails))
                {
                    builder.AppendLine(compositionDetails).AppendLine();
                }

                List<string> roles = new List<string>();
                for (int i = 0; i < combat.SavageRoles.Count; i++)
                {
                    AddUniqueDisplayName(
                        roles,
                        CombatPortraitProvider.GetDisplayName(combat.SavageRoles[i]));
                }
                if (roles.Count > 0)
                {
                    builder.Append("角色：").Append(string.Join(" / ", roles.ToArray())).AppendLine();
                }
                else if (!string.IsNullOrEmpty(combat.Target))
                {
                    builder.Append("目标：")
                        .Append(CombatPortraitProvider.GetDisplayName(combat.Target))
                        .AppendLine();
                }

                if (model.MapInternalNames.Count > 0)
                {
                    builder.Append("地图要求：")
                        .Append(DynamicMapsBridge.BuildMapDisplayNames(model.MapInternalNames))
                        .AppendLine();
                }
                if (model.DescriptionMentionsUnstructuredArea)
                {
                    builder.AppendLine(
                        "<color=#D9B45A>位置说明：任务文案提到具体区域，但结构化条件没有区域 ID；游戏只判定整张地图。</color>");
                }

                if (combat.BodyParts.Count > 0)
                {
                    builder.Append("部位：").Append(JoinBodyParts(combat.BodyParts)).AppendLine();
                }
                if (combat.Distance > 0)
                {
                    builder.Append("距离：")
                        .Append(StatusObjectiveFormatter.CompareSymbol(combat.DistanceCompareMethod))
                        .Append(combat.Distance)
                        .Append(" 米")
                        .AppendLine();
                }
                if (combat.WeaponCategoryIds.Count > 0)
                {
                    builder.Append("武器类别限制：")
                        .Append(combat.WeaponCategoryIds.Count)
                        .Append(" 项")
                        .AppendLine();
                }
                if (combat.InclusiveWeaponModGroups > 0 || combat.ExclusiveWeaponModGroups > 0)
                {
                    builder.Append("武器配件限制：包含 ")
                        .Append(combat.InclusiveWeaponModGroups)
                        .Append(" 组 / 排除 ")
                        .Append(combat.ExclusiveWeaponModGroups)
                        .Append(" 组")
                        .AppendLine();
                    // The paging row below already shows every allowed/forbidden
                    // attachment with its semantic border and ban mark. Keep the
                    // long text list only as a fallback when no visual page exists.
                    if (_weaponModPages.Count == 0)
                    {
                        string weaponModDetails = BuildWeaponModDetails(combat);
                        if (!string.IsNullOrEmpty(weaponModDetails))
                        {
                            builder.Append(weaponModDetails).AppendLine();
                        }
                    }
                }
                if (combat.InclusiveEnemyEquipmentGroups > 0 || combat.ExclusiveEnemyEquipmentGroups > 0)
                {
                    builder.Append("敌人装备限制：包含 ")
                        .Append(combat.InclusiveEnemyEquipmentGroups)
                        .Append(" 组 / 排除 ")
                        .Append(combat.ExclusiveEnemyEquipmentGroups)
                        .Append(" 组")
                        .AppendLine();
                }
                if (combat.PlayerEquipmentConditions.Count > 0)
                {
                    int inclusiveGroups = 0;
                    int exclusiveGroups = 0;
                    bool available = _inventory != null;
                    bool satisfied = true;
                    for (int i = 0; i < combat.PlayerEquipmentConditions.Count; i++)
                    {
                        ConditionEquipment equipment = combat.PlayerEquipmentConditions[i];
                        inclusiveGroups += equipment.equipmentInclusive != null
                            ? equipment.equipmentInclusive.Length
                            : 0;
                        exclusiveGroups += equipment.equipmentExclusive != null
                            ? equipment.equipmentExclusive.Length
                            : 0;
                        if (!TryEquipmentSatisfied(equipment, out bool conditionSatisfied))
                        {
                            available = false;
                        }
                        else
                        {
                            satisfied &= conditionSatisfied;
                        }
                    }
                    string status = !available
                        ? "读取中"
                        : satisfied
                            ? "<color=#80D85A>已符合</color>"
                            : "<color=#E06A52>未符合</color>";
                    builder.Append("自身装备：")
                        .Append(status)
                        .Append("（必须 ")
                        .Append(inclusiveGroups)
                        .Append(" 组 / 禁止 ")
                        .Append(exclusiveGroups)
                        .Append(" 组）")
                        .AppendLine();
                    if (available && !satisfied)
                    {
                        string problemDetails = BuildEquipmentProblemDetails(
                            combat.PlayerEquipmentConditions);
                        if (!string.IsNullOrEmpty(problemDetails))
                        {
                            builder.Append("<color=#E06A52>")
                                .Append(problemDetails)
                                .Append("</color>")
                                .AppendLine();
                        }
                    }
                }
                if (combat.ResetOnSessionEnd &&
                    (model.Composition == null || model.Composition.Root == null ||
                     model.Composition.Root.Condition == null ||
                     !RuntimeApi.Resets(model.Composition.Root.Condition)))
                {
                    builder.AppendLine("限制：必须在单局内完成");
                }
                if (combat.ZoneIds.Count > 0)
                {
                    builder.Append("限定区域：")
                        .Append(combat.ZoneIds.Count)
                        .Append(" 个");
                    if (_areaPreview != null)
                    {
                        builder.Append("（").Append(_areaPreview.DisplaySource).Append("）");
                    }
                    builder.AppendLine();
                }
                string statusDetails = StatusObjectiveFormatter.Build(model.Status);
                if (!string.IsNullOrEmpty(statusDetails))
                {
                    builder.AppendLine("状态条件：");
                    builder.AppendLine(statusDetails);
                }
                if (!string.IsNullOrEmpty(model.Description))
                {
                    builder.AppendLine()
                        .AppendLine("<color=#8F8F88>任务原文</color>")
                        .Append(model.Description);
                }
                return builder.ToString();
            }

            private static bool IsNightTimeRange(int fromHour, int toHour)
            {
                return fromHour >= 18 || toHour <= 6;
            }

            private static string GetPrimaryStatusLabel(StatusObjectivePreview status)
            {
                if (status == null)
                {
                    return "状态条件";
                }

                for (int requirementIndex = 0;
                    requirementIndex < status.Effects.Count;
                    requirementIndex++)
                {
                    StatusEffectRequirement requirement = status.Effects[requirementIndex];
                    if (requirement != null && requirement.Effects.Count > 0)
                    {
                        return StatusObjectiveFormatter.LocalizeEffect(requirement.Effects[0]);
                    }
                }

                if (status.BuffIds.Count > 0)
                {
                    return StatusObjectiveFormatter.LocalizeBuff(status.BuffIds[0]);
                }
                if (status.Times.Count > 0)
                {
                    return "持续时间条件";
                }
                return "状态条件";
            }

            private static void AddUniqueDisplayName(List<string> values, string value)
            {
                if (string.IsNullOrEmpty(value))
                {
                    return;
                }

                for (int i = 0; i < values.Count; i++)
                {
                    if (string.Equals(values[i], value, StringComparison.OrdinalIgnoreCase))
                    {
                        return;
                    }
                }
                values.Add(value);
            }

            private TMP_Text CreateText(
                string name,
                Transform parent,
                TextAlignmentOptions alignment,
                float size,
                Color color)
            {
                var gameObject = RuntimeApi.Create(name, typeof(RectTransform), typeof(TextMeshProUGUI));
                gameObject.transform.SetParent(parent, false);
                TMP_Text text = gameObject.GetComponent<TMP_Text>();
                if (_font != null)
                {
                    text.font = _font;
                }
                text.fontSize = size;
                text.alignment = alignment;
                text.color = color;
                text.raycastTarget = false;
                return text;
            }

            private static Image CreateImage(string name, Transform parent)
            {
                var gameObject = RuntimeApi.Create(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                gameObject.transform.SetParent(parent, false);
                Image image = gameObject.GetComponent<Image>();
                image.raycastTarget = false;
                return image;
            }

            private static RectTransform CreateRect(string name, Transform parent)
            {
                var gameObject = RuntimeApi.Create(name, typeof(RectTransform));
                gameObject.transform.SetParent(parent, false);
                return gameObject.GetComponent<RectTransform>();
            }

            private static void Stretch(RectTransform rect, float inset)
            {
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.offsetMin = new Vector2(inset, inset);
                rect.offsetMax = new Vector2(-inset, -inset);
            }

            private static void PositionNearPointer(RectTransform panel, Canvas canvas)
            {
                UnifiedObjectiveTooltip.PositionNearPointer(panel, canvas);
            }

            private static string JoinBodyParts(IList<string> parts)
            {
                var names = new List<string>();
                for (int i = 0; i < parts.Count; i++)
                {
                    names.Add(BodyPartDiagramFactory.LocalizedName(parts[i]));
                }
                return string.Join(" / ", names.ToArray());
            }

            private void OnDestroy()
            {
                _version++;
            }
        }
    }

    internal static class BodyPartDiagramFactory
    {
        private static readonly Color HealthyColor = new Color(0.42f, 0.90f, 0.28f, 0.96f);
        private static readonly Color TargetColor = new Color(0.96f, 0.18f, 0.12f, 1f);
        private static NativeDiagramSnapshot _nativeSnapshot;
        private static bool _reportedMissingBattleHud;

        internal static bool HasKillBodyPartRequirement(ObjectivePreviewModel model)
        {
            return model != null &&
                model.Kind == ObjectivePreviewKind.Kill &&
                model.Combat != null &&
                model.Combat.BodyParts.Count > 0;
        }

        internal static GameObject Build(
            RectTransform parent,
            IList<string> targetParts,
            float width,
            float height)
        {
            Transform existing = parent.Find("ObjectsPreview.BodyDiagram");
            if (existing != null)
            {
                UnityEngine.Object.Destroy(existing.gameObject);
            }

            var rootObject = RuntimeApi.Create("ObjectsPreview.BodyDiagram", typeof(RectTransform));
            rootObject.transform.SetParent(parent, false);
            RectTransform root = rootObject.GetComponent<RectTransform>();
            root.anchorMin = new Vector2(0.5f, 0.5f);
            root.anchorMax = new Vector2(0.5f, 0.5f);
            root.pivot = new Vector2(0.5f, 0.5f);
            root.sizeDelta = new Vector2(width, height);
            root.anchoredPosition = Vector2.zero;

            var targets = new HashSet<string>(targetParts ?? new string[0], StringComparer.OrdinalIgnoreCase);
            if (targets.Contains("Common"))
            {
                targets.UnionWith(new[]
                {
                    "Head", "Chest", "Stomach", "LeftArm", "RightArm", "LeftLeg", "RightLeg"
                });
            }
            if (!TryBuildFromNativeHealthPanel(root, targets))
            {
                if (!_reportedMissingBattleHud)
                {
                    _reportedMissingBattleHud = true;
                    ObjectsPreviewPlugin.LogWarning(
                        "Battle HUD CharacterHealthPanel sprites are not loaded yet; using the built-in seven-part fallback diagram.");
                }
                BuildFallbackDiagram(root, targets);
            }
            return rootObject;
        }

        internal static IList<FallbackPartDefinition> GetFallbackParts()
        {
            return new[]
            {
                new FallbackPartDefinition("Head",     0.50f, 0.89f, 0.22f, 0.14f,   0f),
                new FallbackPartDefinition("Chest",    0.50f, 0.69f, 0.38f, 0.22f,   0f),
                new FallbackPartDefinition("Stomach",  0.50f, 0.51f, 0.29f, 0.13f,   0f),
                new FallbackPartDefinition("LeftArm",  0.25f, 0.64f, 0.12f, 0.34f, -10f),
                new FallbackPartDefinition("RightArm", 0.75f, 0.64f, 0.12f, 0.34f,  10f),
                new FallbackPartDefinition("LeftLeg",  0.39f, 0.25f, 0.14f, 0.39f,  -4f),
                new FallbackPartDefinition("RightLeg", 0.61f, 0.25f, 0.14f, 0.39f,   4f)
            };
        }

        private static void BuildFallbackDiagram(RectTransform targetRoot, HashSet<string> targets)
        {
            IList<FallbackPartDefinition> parts = GetFallbackParts();
            for (int i = 0; i < parts.Count; i++)
            {
                FallbackPartDefinition part = parts[i];
                var gameObject = RuntimeApi.Create(
                    "Fallback." + part.Name,
                    typeof(RectTransform),
                    typeof(CanvasRenderer),
                    typeof(Image),
                    typeof(Outline));
                gameObject.transform.SetParent(targetRoot, false);

                RectTransform rect = gameObject.GetComponent<RectTransform>();
                rect.anchorMin = new Vector2(part.CenterX, part.CenterY);
                rect.anchorMax = rect.anchorMin;
                rect.pivot = new Vector2(0.5f, 0.5f);
                rect.sizeDelta = new Vector2(
                    part.Width * targetRoot.rect.width,
                    part.Height * targetRoot.rect.height);
                rect.localRotation = Quaternion.Euler(0f, 0f, part.Rotation);

                Image image = gameObject.GetComponent<Image>();
                image.color = targets.Contains(part.Name) ? TargetColor : HealthyColor;
                image.raycastTarget = false;

                Outline outline = gameObject.GetComponent<Outline>();
                outline.effectColor = new Color(0.05f, 0.06f, 0.06f, 0.90f);
                outline.effectDistance = new Vector2(1f, -1f);
                outline.useGraphicAlpha = true;
            }
        }

        internal static string LocalizedName(string bodyPart)
        {
            switch (bodyPart)
            {
                case "Head": return "头部";
                case "Chest": return "胸部";
                case "Stomach": return "腹部";
                case "LeftArm": return "左臂";
                case "RightArm": return "右臂";
                case "LeftLeg": return "左腿";
                case "RightLeg": return "右腿";
                default: return bodyPart ?? string.Empty;
            }
        }

        private static bool TryBuildFromNativeHealthPanel(RectTransform targetRoot, HashSet<string> targets)
        {
            if (_nativeSnapshot != null && _nativeSnapshot.IsValid)
            {
                BuildNativeSnapshot(targetRoot, targets, _nativeSnapshot);
                return true;
            }

            CharacterHealthPanel[] panels = Resources.FindObjectsOfTypeAll<CharacterHealthPanel>();
            for (int i = 0; i < panels.Length; i++)
            {
                CharacterHealthPanel panel = panels[i];
                RectTransform sourceRoot = panel != null ? panel.transform as RectTransform : null;
                if (sourceRoot == null)
                {
                    continue;
                }

                var parts = new Dictionary<string, BodyPartImage>
                {
                    { "Head", panel._headImage },
                    { "Chest", panel._chestImage },
                    { "Stomach", panel._stomachImage },
                    { "LeftArm", panel._leftHandImage },
                    { "RightArm", panel._rightHandImage },
                    { "LeftLeg", panel._leftLegImage },
                    { "RightLeg", panel._rightLegImage }
                };

                var snapshot = new NativeDiagramSnapshot();
                float minX = float.MaxValue;
                float minY = float.MaxValue;
                float maxX = float.MinValue;
                float maxY = float.MinValue;
                foreach (KeyValuePair<string, BodyPartImage> pair in parts)
                {
                    Image sourceImage = pair.Value != null ? pair.Value._bodyPartImage : null;
                    if (sourceImage == null || sourceImage.sprite == null)
                    {
                        continue;
                    }

                    RectTransform sourceRect = sourceImage.rectTransform;
                    Bounds bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(sourceRoot, sourceRect);
                    Vector3 center = bounds.center;
                    float partWidth = Mathf.Abs(bounds.size.x);
                    float partHeight = Mathf.Abs(bounds.size.y);
                    if (partWidth <= 0.01f || partHeight <= 0.01f)
                    {
                        center = sourceRoot.InverseTransformPoint(sourceRect.position);
                        partWidth = Mathf.Abs(sourceRect.sizeDelta.x);
                        partHeight = Mathf.Abs(sourceRect.sizeDelta.y);
                    }
                    var part = new NativePartSnapshot
                    {
                        Name = pair.Key,
                        Sprite = sourceImage.sprite,
                        ImageType = sourceImage.type,
                        PreserveAspect = sourceImage.preserveAspect,
                        NormalizedPosition = new Vector2(center.x, center.y),
                        NormalizedSize = new Vector2(partWidth, partHeight),
                        Rotation = sourceRect.localRotation
                    };
                    snapshot.Parts.Add(part);
                    minX = Mathf.Min(minX, center.x - partWidth * 0.5f);
                    maxX = Mathf.Max(maxX, center.x + partWidth * 0.5f);
                    minY = Mathf.Min(minY, center.y - partHeight * 0.5f);
                    maxY = Mathf.Max(maxY, center.y + partHeight * 0.5f);
                }

                float bodyWidth = maxX - minX;
                float bodyHeight = maxY - minY;
                if (snapshot.Parts.Count > 0 && bodyWidth > 0.01f && bodyHeight > 0.01f)
                {
                    for (int partIndex = 0; partIndex < snapshot.Parts.Count; partIndex++)
                    {
                        NativePartSnapshot part = snapshot.Parts[partIndex];
                        Vector2 rawCenter = part.NormalizedPosition;
                        Vector2 rawSize = part.NormalizedSize;
                        part.NormalizedPosition = new Vector2(
                            (rawCenter.x - minX) / bodyWidth,
                            (rawCenter.y - minY) / bodyHeight);
                        part.NormalizedSize = new Vector2(
                            rawSize.x / bodyWidth,
                            rawSize.y / bodyHeight);
                    }
                }

                if (snapshot.IsValid)
                {
                    _nativeSnapshot = snapshot;
                    ObjectsPreviewPlugin.LogDebug(string.Format(
                        "Captured native battle HUD body-part sprites; first={0}, bodyParts={1}",
                        snapshot.Parts[0].Sprite.name,
                        snapshot.Parts.Count));
                    BuildNativeSnapshot(targetRoot, targets, snapshot);
                    return true;
                }
            }

            return false;
        }

        private static void BuildNativeSnapshot(
            RectTransform targetRoot,
            HashSet<string> targets,
            NativeDiagramSnapshot snapshot)
        {
            for (int i = 0; i < snapshot.Parts.Count; i++)
            {
                NativePartSnapshot part = snapshot.Parts[i];
                CopyNativePart(targetRoot, part, targets.Contains(part.Name));
            }
        }

        private static void CopyNativePart(
            RectTransform targetRoot,
            NativePartSnapshot part,
            bool isTarget)
        {
            var gameObject = RuntimeApi.Create(part.Name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            gameObject.transform.SetParent(targetRoot, false);
            RectTransform rect = gameObject.GetComponent<RectTransform>();
            rect.anchorMin = part.NormalizedPosition;
            rect.anchorMax = rect.anchorMin;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(
                part.NormalizedSize.x * targetRoot.rect.width,
                part.NormalizedSize.y * targetRoot.rect.height);
            rect.localRotation = part.Rotation;

            Image image = gameObject.GetComponent<Image>();
            image.sprite = part.Sprite;
            image.type = part.ImageType;
            image.preserveAspect = part.PreserveAspect;
            image.color = isTarget ? TargetColor : HealthyColor;
            image.raycastTarget = false;
        }

        private sealed class NativeDiagramSnapshot
        {
            internal readonly List<NativePartSnapshot> Parts = new List<NativePartSnapshot>();
            internal bool IsValid => Parts.Count == 7;
        }

        internal sealed class FallbackPartDefinition
        {
            internal FallbackPartDefinition(
                string name,
                float centerX,
                float centerY,
                float width,
                float height,
                float rotation)
            {
                Name = name;
                CenterX = centerX;
                CenterY = centerY;
                Width = width;
                Height = height;
                Rotation = rotation;
            }

            internal string Name { get; }
            internal float CenterX { get; }
            internal float CenterY { get; }
            internal float Width { get; }
            internal float Height { get; }
            internal float Rotation { get; }
        }

        private sealed class NativePartSnapshot
        {
            internal string Name;
            internal Sprite Sprite;
            internal Image.Type ImageType;
            internal bool PreserveAspect;
            internal Vector2 NormalizedPosition;
            internal Vector2 NormalizedSize;
            internal Quaternion Rotation;
        }

    }
}
