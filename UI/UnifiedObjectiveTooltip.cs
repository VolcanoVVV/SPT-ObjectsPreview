using System;
using System.Collections.Generic;
using EFT.UI;
using ObjectsPreview.Integrations;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ObjectsPreview.UI
{
    internal sealed class ObjectiveTooltipVisualPage
    {
        internal Sprite Sprite;
        internal string Title;
        internal string TemplateId;
        internal ObjectiveAreaPreview MapArea;
        internal DynamicMapPreviewLayer MapLayer;
    }

    /// <summary>
    /// Shared presentation for every non-combat tooltip created by this mod.
    /// Combat keeps its richer portrait/requirements layout, while this panel
    /// deliberately reuses the same palette, typography and screen positioning.
    /// </summary>
    internal static class UnifiedObjectiveTooltip
    {
        private const float VisualWidth = 180f;
        private const float MinimumHeight = 112f;
        private const float MaximumHeight = 620f;
        private const float HeaderHeight = 48f;
        private const float HorizontalPadding = 18f;
        private const float BottomPadding = 16f;
        private const float FirRowHeight = 30f;
        private const float StatusRowHeight = 30f;
        private const float ThumbnailStripHeight = 116f;
        internal const string FirRequirementToken = "{OBJECTS_PREVIEW_FIR_REQUIREMENT}";
        private const string StatusEffectTokenPrefix = "{OBJECTS_PREVIEW_STATUS_EFFECT:";
        private const string StatusBuffTokenPrefix = "{OBJECTS_PREVIEW_STATUS_BUFF:";
        private const string StatusTimeTokenPrefix = "{OBJECTS_PREVIEW_STATUS_TIME:";
        private static GameObject _current;

        private enum StructuredStatusKind
        {
            Effect,
            Buff,
            Time
        }

        private sealed class StructuredStatusRow
        {
            internal StructuredStatusKind Kind;
            internal string Id;
            internal string DisplayText;
        }

        internal static string BuildStatusEffectToken(string effectId)
        {
            return StatusEffectTokenPrefix + effectId + "}";
        }

        internal static string BuildStatusBuffToken(string buffId)
        {
            return StatusBuffTokenPrefix + buffId + "}";
        }

        internal static string BuildStatusTimeToken(string displayText)
        {
            return StatusTimeTokenPrefix + displayText + "}";
        }

        internal static void Show(string content, RectTransform anchor, TMP_Text styleSource)
        {
            Show(content, anchor, styleSource, null);
        }

        internal static void Show(
            string content,
            RectTransform anchor,
            TMP_Text styleSource,
            IList<ObjectiveTooltipVisualPage> suppliedVisualPages)
        {
            Show(content, anchor, styleSource, suppliedVisualPages, false);
        }

        internal static void Show(
            string content,
            RectTransform anchor,
            TMP_Text styleSource,
            IList<ObjectiveTooltipVisualPage> suppliedVisualPages,
            bool showThumbnailStrip)
        {
            Hide();
            if (string.IsNullOrWhiteSpace(content) || anchor == null)
            {
                return;
            }

            Canvas canvas = anchor.GetComponentInParent<Canvas>();
            if (canvas == null)
            {
                return;
            }

            bool showFirRequirement = content.IndexOf(
                FirRequirementToken,
                StringComparison.Ordinal) >= 0;
            content = content
                .Replace("\r\n" + FirRequirementToken, string.Empty)
                .Replace("\n" + FirRequirementToken, string.Empty)
                .Replace(FirRequirementToken, string.Empty);
            List<StructuredStatusRow> statusRows = ExtractStatusRows(ref content);
            SplitContent(
                content.Trim(),
                statusRows.Count > 0,
                out string titleText,
                out string bodyText);
            Sprite previewSprite = ResolvePreviewSprite(anchor);
            var visualPages = new List<ObjectiveTooltipVisualPage>();
            if (suppliedVisualPages != null)
            {
                for (int i = 0; i < suppliedVisualPages.Count; i++)
                {
                    ObjectiveTooltipVisualPage page = suppliedVisualPages[i];
                    if (page != null && (page.Sprite != null || !string.IsNullOrEmpty(page.TemplateId) ||
                        (page.MapArea != null && page.MapLayer != null && page.MapLayer.Sprite != null)))
                    {
                        visualPages.Add(page);
                    }
                }
            }
            if (visualPages.Count > 0)
            {
                previewSprite = visualPages[0].Sprite;
                if (!string.IsNullOrEmpty(visualPages[0].Title))
                {
                    titleText = visualPages[0].Title;
                }
            }
            Sprite firSprite = null;
            if (showFirRequirement)
            {
                FirIconResolver.TryGetSprite(out firSprite);
            }
            bool hasVisual = previewSprite != null || visualPages.Count > 0;
            bool itemCarousel = showThumbnailStrip && visualPages.Count > 1 &&
                visualPages.TrueForAll(page => !string.IsNullOrEmpty(page.TemplateId));
            float thumbnailHeight = itemCarousel ? ThumbnailStripHeight : 0f;
            float contentLeft = hasVisual ? VisualWidth + 28f : HorizontalPadding;
            Vector2 available = TooltipFrame.Available(canvas);
            float width = TooltipLayout.Width(available.x, hasVisual ? 496f : 340f);
            float bodyWidth = width - contentLeft - HorizontalPadding;
            _current = TooltipFrame.Create("ObjectsPreview.UnifiedTooltip", canvas);
            var panel = (RectTransform)_current.transform;
            TMP_FontAsset font = styleSource != null ? styleSource.font : null;
            RectTransform contentRoot = CreateRect("Content", panel);
            if (showFirRequirement)
            {
                RectTransform firRow = CreateRect("FirRequirement", contentRoot);
                firRow.anchorMin = new Vector2(0f, 1f);
                firRow.anchorMax = new Vector2(1f, 1f);
                firRow.pivot = new Vector2(0.5f, 1f);
                firRow.offsetMin = new Vector2(0f, -FirRowHeight);
                firRow.offsetMax = Vector2.zero;

                TMP_Text firText = CreateText(
                    "FirText",
                    firRow,
                    font,
                    TextAlignmentOptions.MidlineLeft,
                    17f,
                    new Color(0.90f, 0.90f, 0.87f));
                firText.rectTransform.anchorMin = Vector2.zero;
                firText.rectTransform.anchorMax = Vector2.one;
                firText.rectTransform.offsetMin = Vector2.zero;
                firText.rectTransform.offsetMax = new Vector2(-28f, 0f);
                firText.text = "战局中发现物";

                if (firSprite != null)
                {
                    Image firDetailIcon = CreateImage("FirDetailIcon", firRow);
                    firDetailIcon.rectTransform.anchorMin = new Vector2(0f, 0.5f);
                    firDetailIcon.rectTransform.anchorMax = new Vector2(0f, 0.5f);
                    firDetailIcon.rectTransform.pivot = new Vector2(0f, 0.5f);
                    firDetailIcon.rectTransform.sizeDelta = new Vector2(22f, 22f);
                    firDetailIcon.rectTransform.anchoredPosition = new Vector2(116f, 0f);
                    firDetailIcon.sprite = firSprite;
                    firDetailIcon.color = Color.white;
                    firDetailIcon.preserveAspect = true;
                }
            }

            float completedRowsHeight = showFirRequirement ? FirRowHeight : 0f;
            for (int statusIndex = 0; statusIndex < statusRows.Count; statusIndex++)
            {
                StructuredStatusRow descriptor = statusRows[statusIndex];
                RectTransform statusRow = CreateRect("Status." + descriptor.Kind, contentRoot);
                statusRow.anchorMin = new Vector2(0f, 1f);
                statusRow.anchorMax = new Vector2(1f, 1f);
                statusRow.pivot = new Vector2(0.5f, 1f);
                statusRow.offsetMax = new Vector2(0f, -completedRowsHeight);

                TMP_Text statusText = CreateText(
                    "StatusText",
                    statusRow,
                    font,
                    TextAlignmentOptions.MidlineLeft,
                    17f,
                    new Color(0.90f, 0.90f, 0.87f));
                statusText.rectTransform.anchorMin = Vector2.zero;
                statusText.rectTransform.anchorMax = Vector2.one;
                statusText.rectTransform.offsetMin = Vector2.zero;
                statusText.rectTransform.offsetMax = new Vector2(-30f, 0f);
                statusText.text = descriptor.DisplayText;
                float rowHeight = Mathf.Max(StatusRowHeight, TooltipFrame.Measure(statusText, bodyWidth - 30f));
                statusRow.offsetMin = new Vector2(0f, -completedRowsHeight - rowHeight);

                if (TryResolveStatusRowSprite(
                    descriptor,
                    previewSprite,
                    out Sprite statusSprite))
                {
                    Image effectIcon = CreateImage("NativeEffectIcon", statusRow);
                    effectIcon.rectTransform.anchorMin = new Vector2(0f, 0.5f);
                    effectIcon.rectTransform.anchorMax = new Vector2(0f, 0.5f);
                    effectIcon.rectTransform.pivot = new Vector2(0f, 0.5f);
                    effectIcon.rectTransform.sizeDelta = new Vector2(24f, 24f);
                    float textWidth = statusText.GetPreferredValues(statusText.text).x;
                    effectIcon.rectTransform.anchoredPosition = new Vector2(Mathf.Min(textWidth + 7f, bodyWidth - 24f), 0f);
                    effectIcon.sprite = statusSprite;
                    effectIcon.color = Color.white;
                    effectIcon.preserveAspect = true;
                }

                completedRowsHeight += rowHeight;
            }

            float contentHeight = completedRowsHeight;
            if (!string.IsNullOrEmpty(bodyText))
            {
                TMP_Text body = CreateText("Text", contentRoot, font, TextAlignmentOptions.TopLeft,
                    17f, new Color(0.90f, 0.90f, 0.87f));
                body.text = bodyText;
                body.rectTransform.anchorMin = Vector2.zero;
                body.rectTransform.anchorMax = Vector2.one;
                body.rectTransform.offsetMin = Vector2.zero;
                body.rectTransform.offsetMax = new Vector2(0f, -completedRowsHeight);
                contentHeight += TooltipFrame.Measure(body, bodyWidth);
            }
            float top = HeaderHeight + 10f;
            float bottom = BottomPadding + thumbnailHeight;
            float minimum = visualPages.Exists(page => page.MapArea != null) ? 300f : MinimumHeight + thumbnailHeight;
            float height = TooltipLayout.Height(Mathf.Min(MaximumHeight, top + bottom + contentHeight),
                available.y, minimum);
            TooltipFrame.Size(panel, canvas, width, height);
            TooltipFrame.Clip(panel, contentRoot, contentHeight, contentLeft, HorizontalPadding, top, bottom);
            var visualObjects = new List<GameObject>();
            TMP_Text visualCounter = null;
            Image itemPreview = null;
            if (hasVisual)
            {
                RectTransform visualRoot = CreateRect("Visual", panel);
                visualRoot.anchorMin = new Vector2(0f, 0f);
                visualRoot.anchorMax = new Vector2(0f, 1f);
                visualRoot.pivot = new Vector2(0f, 0.5f);
                visualRoot.anchoredPosition = new Vector2(12f, 0f);
                visualRoot.sizeDelta = new Vector2(VisualWidth, -24f);

                int pageCount = itemCarousel ? 1 : visualPages.Count > 0 ? visualPages.Count : 1;
                for (int i = 0; i < pageCount; i++)
                {
                    ObjectiveTooltipVisualPage page = visualPages.Count > 0 ? visualPages[i] : null;
                    if (page != null && page.MapArea != null)
                    {
                        GameObject map = AreaMapPreviewFactory.Build(visualRoot, page.MapArea, font,
                            page.MapLayer, VisualWidth - 16f, height - 96f);
                        if (map != null)
                        {
                            map.SetActive(i == 0);
                            visualObjects.Add(map);
                            continue;
                        }
                    }
                    Image preview = CreateImage("Preview." + i, visualRoot);
                    preview.rectTransform.anchorMin = Vector2.zero;
                    preview.rectTransform.anchorMax = Vector2.one;
                    preview.rectTransform.offsetMin = new Vector2(8f, 8f);
                    preview.rectTransform.offsetMax = new Vector2(-8f, -8f);
                    preview.sprite = visualPages.Count > 0
                        ? visualPages[i].Sprite
                        : previewSprite;
                    preview.enabled = preview.sprite != null;
                    if (itemCarousel) itemPreview = preview;
                    preview.color = Color.white;
                    preview.preserveAspect = true;
                    preview.gameObject.SetActive(i == 0);
                    visualObjects.Add(preview.gameObject);
                }

                if (visualObjects.Count > 1 || itemCarousel)
                {
                    visualCounter = CreateText(
                        "VisualCounter",
                        visualRoot,
                        font,
                        TextAlignmentOptions.TopRight,
                        14f,
                        new Color(0.96f, 0.82f, 0.38f));
                    visualCounter.rectTransform.anchorMin = Vector2.zero;
                    visualCounter.rectTransform.anchorMax = Vector2.one;
                    visualCounter.rectTransform.offsetMin = new Vector2(8f, 8f);
                    visualCounter.rectTransform.offsetMax = new Vector2(-8f, -8f);
                    visualCounter.text = "1/" + visualPages.Count;
                }

                if (firSprite != null)
                {
                    Image firBadge = CreateImage("FirPreviewBadge", visualRoot);
                    firBadge.rectTransform.anchorMin = new Vector2(1f, 0f);
                    firBadge.rectTransform.anchorMax = new Vector2(1f, 0f);
                    firBadge.rectTransform.pivot = new Vector2(1f, 0f);
                    firBadge.rectTransform.sizeDelta = new Vector2(28f, 28f);
                    firBadge.rectTransform.anchoredPosition = new Vector2(-10f, 10f);
                    firBadge.sprite = firSprite;
                    firBadge.color = Color.white;
                    firBadge.preserveAspect = true;
                }
            }

            RectTransform titleViewport = CreateRect("TitleViewport", panel);
            titleViewport.gameObject.AddComponent<RectMask2D>();
            titleViewport.anchorMin = new Vector2(0f, 1f);
            titleViewport.anchorMax = new Vector2(1f, 1f);
            titleViewport.pivot = new Vector2(0.5f, 1f);
            titleViewport.offsetMin = new Vector2(contentLeft, -HeaderHeight);
            titleViewport.offsetMax = new Vector2(-HorizontalPadding, 0f);

            TMP_Text title = CreateText(
                "Title",
                titleViewport,
                font,
                TextAlignmentOptions.MidlineLeft,
                24f,
                new Color(0.86f, 0.82f, 0.67f));
            title.rectTransform.anchorMin = new Vector2(0f, 0f);
            title.rectTransform.anchorMax = new Vector2(0f, 1f);
            title.rectTransform.pivot = new Vector2(0f, 0.5f);
            title.rectTransform.sizeDelta = new Vector2(0f, 0f);
            title.enableWordWrapping = false;
            title.overflowMode = TextOverflowModes.Overflow;
            title.text = titleText;
            ScrollingTitle.Attach(title, titleViewport);
            if (visualObjects.Count > 1)
            {
                _current.AddComponent<ObjectiveTooltipVisualRotator>().Initialize(
                    visualObjects,
                    visualPages,
                    title,
                    visualCounter);
            }
            if (itemCarousel)
            {
                CreateThumbnailStrip(panel, font, visualPages, contentLeft, itemPreview, title, visualCounter);
            }

            Image divider = CreateImage("Divider", panel);
            divider.color = new Color(0.52f, 0.50f, 0.42f, 0.7f);
            divider.rectTransform.anchorMin = new Vector2(0f, 1f);
            divider.rectTransform.anchorMax = new Vector2(1f, 1f);
            divider.rectTransform.pivot = new Vector2(0.5f, 1f);
            divider.rectTransform.offsetMin = new Vector2(contentLeft, -HeaderHeight - 1f);
            divider.rectTransform.offsetMax = new Vector2(-HorizontalPadding, -HeaderHeight + 1f);
        }

        private static void CreateThumbnailStrip(
            RectTransform panel,
            TMP_FontAsset font,
            IList<ObjectiveTooltipVisualPage> pages,
            float contentLeft, Image preview, TMP_Text title, TMP_Text counter)
        {
            RectTransform strip = CreateRect("ThumbnailStrip", panel);
            strip.anchorMin = new Vector2(0f, 0f);
            strip.anchorMax = new Vector2(1f, 0f);
            strip.pivot = new Vector2(0.5f, 0f);
            strip.offsetMin = new Vector2(contentLeft, 10f);
            strip.offsetMax = new Vector2(-HorizontalPadding, ThumbnailStripHeight - 8f);

            TMP_Text label = CreateText(
                "ThumbnailLabel",
                strip,
                font,
                TextAlignmentOptions.TopLeft,
                14f,
                new Color(0.96f, 0.82f, 0.38f));
            label.rectTransform.anchorMin = new Vector2(0f, 1f);
            label.rectTransform.anchorMax = new Vector2(1f, 1f);
            label.rectTransform.pivot = new Vector2(0.5f, 1f);
            label.rectTransform.offsetMin = new Vector2(0f, -22f);
            label.rectTransform.offsetMax = Vector2.zero;
            label.text = "任选物品（数量合计）";

            TMP_Text range = CreateText(
                "ThumbnailRange",
                strip,
                font,
                TextAlignmentOptions.TopRight,
                13f,
                new Color(0.78f, 0.78f, 0.72f));
            range.rectTransform.anchorMin = new Vector2(0f, 1f);
            range.rectTransform.anchorMax = new Vector2(1f, 1f);
            range.rectTransform.pivot = new Vector2(0.5f, 1f);
            range.rectTransform.offsetMin = new Vector2(0f, -22f);
            range.rectTransform.offsetMax = Vector2.zero;

            var icons = new List<Image>();
            var names = new List<TMP_Text>();
            const float gap = 5f;
            float available = panel.sizeDelta.x - contentLeft - HorizontalPadding;
            int columns = TooltipLayout.Columns(available);
            float cellWidth = (available - gap * (columns - 1)) / columns;
            for (int slot = 0; slot < columns; slot++)
            {
                Image background = CreateImage("Thumbnail." + slot, strip);
                RectTransform cell = background.rectTransform;
                cell.anchorMin = Vector2.zero;
                cell.anchorMax = new Vector2(0f, 1f);
                cell.pivot = new Vector2(0f, 0.5f);
                cell.sizeDelta = new Vector2(cellWidth, -24f);
                cell.anchoredPosition = new Vector2(slot * (cellWidth + gap), -12f);
                background.color = new Color(0.12f, 0.105f, 0.065f, 0.96f);
                Outline outline = cell.gameObject.AddComponent<Outline>();
                outline.effectColor = new Color(0.92f, 0.72f, 0.08f, 0.95f);
                outline.effectDistance = new Vector2(1f, -1f);
                Image icon = CreateImage("Icon", cell);
                icon.rectTransform.anchorMin = Vector2.zero;
                icon.rectTransform.anchorMax = Vector2.one;
                icon.rectTransform.offsetMin = new Vector2(5f, 5f);
                icon.rectTransform.offsetMax = new Vector2(-5f, -5f);
                icon.color = Color.white;
                icon.preserveAspect = true;
                TMP_Text name = CreateText("Name", cell, font, TextAlignmentOptions.Center,
                    13f, new Color(0.78f, 0.78f, 0.72f));
                name.rectTransform.anchorMin = Vector2.zero;
                name.rectTransform.anchorMax = Vector2.one;
                name.rectTransform.offsetMin = new Vector2(4f, 4f);
                name.rectTransform.offsetMax = new Vector2(-4f, -4f);
                name.enableWordWrapping = true;
                name.overflowMode = TextOverflowModes.Ellipsis;
                icons.Add(icon);
                names.Add(name);
            }
            if (preview != null)
                _current.AddComponent<ItemTooltipCarousel>().Initialize(
                    pages, icons, names, preview, title, counter, range);
        }

        internal static void Hide()
        {
            if (_current == null)
            {
                return;
            }

            GameObject old = _current;
            _current = null;
            old.SetActive(false);
            UnityEngine.Object.Destroy(old);
        }

        internal static void Shutdown()
        {
            Hide();
        }

        private static void SplitContent(
            string content,
            bool singleLineIsTitle,
            out string title,
            out string body)
        {
            int newline = content.IndexOf('\n');
            if (newline < 0)
            {
                title = singleLineIsTitle ? content : "任务目标";
                body = singleLineIsTitle ? string.Empty : content;
                return;
            }

            title = content.Substring(0, newline).Trim();
            body = content.Substring(newline + 1).Trim();
            if (string.IsNullOrEmpty(title))
            {
                title = "任务目标";
            }
        }

        private static List<StructuredStatusRow> ExtractStatusRows(ref string content)
        {
            var rows = new List<StructuredStatusRow>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            string[] lines = content.Replace("\r", string.Empty).Split('\n');
            var retained = new List<string>(lines.Length);
            for (int i = 0; i < lines.Length; i++)
            {
                string trimmed = lines[i].Trim();
                if (TryParseStatusRow(trimmed, out StructuredStatusRow row))
                {
                    string key = row.Kind + "|" + row.Id;
                    if (seen.Add(key))
                    {
                        rows.Add(row);
                    }
                    continue;
                }

                retained.Add(lines[i]);
            }

            content = string.Join("\n", retained.ToArray());
            return rows;
        }

        private static bool TryParseStatusRow(
            string line,
            out StructuredStatusRow row)
        {
            row = null;
            if (TryReadToken(line, StatusEffectTokenPrefix, out string effectId))
            {
                row = new StructuredStatusRow
                {
                    Kind = StructuredStatusKind.Effect,
                    Id = effectId,
                    DisplayText = "自身状态：" + StatusObjectiveFormatter.LocalizeEffect(effectId)
                };
                return true;
            }
            if (TryReadToken(line, StatusBuffTokenPrefix, out string buffId))
            {
                row = new StructuredStatusRow
                {
                    Kind = StructuredStatusKind.Buff,
                    Id = buffId,
                    DisplayText = "所需增益：" + StatusObjectiveFormatter.LocalizeBuff(buffId)
                };
                return true;
            }
            if (TryReadToken(line, StatusTimeTokenPrefix, out string timeText))
            {
                row = new StructuredStatusRow
                {
                    Kind = StructuredStatusKind.Time,
                    Id = timeText,
                    DisplayText = timeText
                };
                return true;
            }
            return false;
        }

        private static bool TryReadToken(string line, string prefix, out string value)
        {
            value = null;
            if (!line.StartsWith(prefix, StringComparison.Ordinal) ||
                !line.EndsWith("}", StringComparison.Ordinal))
            {
                return false;
            }

            value = line.Substring(prefix.Length, line.Length - prefix.Length - 1);
            return !string.IsNullOrEmpty(value);
        }

        private static bool TryResolveStatusRowSprite(
            StructuredStatusRow row,
            Sprite timeFallback,
            out Sprite sprite)
        {
            switch (row.Kind)
            {
                case StructuredStatusKind.Effect:
                    return HealthEffectIconResolver.TryGetSprite(row.Id, out sprite);
                case StructuredStatusKind.Buff:
                    return HealthEffectIconResolver.TryGetBuffSprite(row.Id, out sprite);
                case StructuredStatusKind.Time:
                    sprite = timeFallback;
                    return sprite != null;
                default:
                    sprite = null;
                    return false;
            }
        }

        private static TMP_Text CreateText(
            string name,
            Transform parent,
            TMP_FontAsset font,
            TextAlignmentOptions alignment,
            float fontSize,
            Color color)
        {
            var gameObject = RuntimeApi.Create(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            gameObject.transform.SetParent(parent, false);
            TMP_Text text = gameObject.GetComponent<TMP_Text>();
            if (font != null)
            {
                text.font = font;
            }
            text.alignment = alignment;
            text.fontSize = fontSize;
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

        private static Sprite ResolvePreviewSprite(RectTransform anchor)
        {
            Image[] images = anchor.GetComponentsInChildren<Image>(false);
            string[] preferredNames =
            {
                "ObjectsPreview.ItemImage",
                "ObjectsPreview.ProgressIcon",
                "ObjectsPreview.ActionIcon"
            };
            for (int preferred = 0; preferred < preferredNames.Length; preferred++)
            {
                for (int i = 0; i < images.Length; i++)
                {
                    Image image = images[i];
                    if (image != null && image.enabled && image.sprite != null &&
                        string.Equals(image.gameObject.name, preferredNames[preferred], StringComparison.Ordinal))
                    {
                        return image.sprite;
                    }
                }
            }

            Image host = anchor.GetComponent<Image>();
            if (host != null && host.enabled && host.sprite != null)
            {
                return host.sprite;
            }

            QuestObjectiveView view = anchor.GetComponentInParent<QuestObjectiveView>();
            return view != null && view._icon != null && view._icon.enabled
                ? view._icon.sprite
                : null;
        }

    }

    internal sealed class ObjectiveTooltipVisualRotator : MonoBehaviour
    {
#if IL2CPP
        public ObjectiveTooltipVisualRotator(System.IntPtr pointer) : base(pointer) { }
#endif
        private readonly List<GameObject> _objects = new List<GameObject>();
        private readonly List<ObjectiveTooltipVisualPage> _pages =
            new List<ObjectiveTooltipVisualPage>();
        private TMP_Text _title;
        private TMP_Text _counter;
        private int _index;
        private float _nextRotation;

        internal void Initialize(
            IList<GameObject> objects,
            IList<ObjectiveTooltipVisualPage> pages,
            TMP_Text title,
            TMP_Text counter)
        {
            _objects.AddRange(objects);
            if (pages != null)
            {
                _pages.AddRange(pages);
            }
            _title = title;
            _counter = counter;
            _nextRotation = Time.unscaledTime + Settings.ItemRotationInterval;
        }

        private void Update()
        {
            if (_objects.Count <= 1 || Time.unscaledTime < _nextRotation)
            {
                return;
            }
            _objects[_index].SetActive(false);
            _index = (_index + 1) % _objects.Count;
            _objects[_index].SetActive(true);
            if (_title != null && _index < _pages.Count &&
                !string.IsNullOrEmpty(_pages[_index].Title))
            {
                _title.text = _pages[_index].Title;
            }
            if (_counter != null)
            {
                _counter.text = (_index + 1) + "/" + _objects.Count;
            }
            _nextRotation = Time.unscaledTime + Settings.ItemRotationInterval;
        }
    }

}
