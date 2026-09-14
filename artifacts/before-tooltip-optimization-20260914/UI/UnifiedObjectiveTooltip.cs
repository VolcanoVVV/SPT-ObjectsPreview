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
        private const float Width = 680f;
        private const float VisualWidth = 180f;
        private const float MinimumHeight = 112f;
        private const float MaximumHeight = 620f;
        private const float HeaderHeight = 48f;
        private const float HorizontalPadding = 18f;
        private const float BottomPadding = 16f;
        private const float FirRowHeight = 30f;
        private const float StatusRowHeight = 30f;
        private const float ThumbnailStripHeight = 116f;
        private const int ThumbnailsPerPage = 4;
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
            float extraRowsHeight =
                (showFirRequirement ? FirRowHeight : 0f) +
                statusRows.Count * StatusRowHeight;
            float thumbnailHeight = showThumbnailStrip ? ThumbnailStripHeight : 0f;
            float height = CalculateHeight(bodyText, extraRowsHeight + thumbnailHeight);
            Sprite previewSprite = ResolvePreviewSprite(anchor);
            var visualPages = new List<ObjectiveTooltipVisualPage>();
            if (suppliedVisualPages != null)
            {
                for (int i = 0; i < suppliedVisualPages.Count; i++)
                {
                    ObjectiveTooltipVisualPage page = suppliedVisualPages[i];
                    if (page != null && (page.Sprite != null ||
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
            if (visualPages.Exists(page => page.MapArea != null))
            {
                height = Mathf.Max(height, 300f);
            }
            height = ClampHeightToViewport(height, canvas, MinimumHeight);
            float contentLeft = hasVisual ? VisualWidth + 28f : HorizontalPadding;

            _current = new GameObject(
                "ObjectsPreview.UnifiedTooltip",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Image),
                typeof(Outline),
                typeof(CanvasGroup),
                typeof(TooltipPointerFollower));
            _current.transform.SetParent(canvas.transform, false);
            _current.transform.SetAsLastSibling();

            RectTransform panel = (RectTransform)_current.transform;
            panel.anchorMin = new Vector2(0.5f, 0.5f);
            panel.anchorMax = new Vector2(0.5f, 0.5f);
            panel.pivot = new Vector2(0f, 1f);
            panel.sizeDelta = new Vector2(Width, height);

            Image background = _current.GetComponent<Image>();
            background.color = new Color(0.055f, 0.06f, 0.06f, 0.985f);
            background.raycastTarget = false;

            Outline outline = _current.GetComponent<Outline>();
            outline.effectColor = new Color(0.52f, 0.50f, 0.42f, 0.95f);
            outline.effectDistance = new Vector2(1f, -1f);

            CanvasGroup group = _current.GetComponent<CanvasGroup>();
            group.interactable = false;
            group.blocksRaycasts = false;

            TMP_FontAsset font = styleSource != null ? styleSource.font : null;
            var visualObjects = new List<GameObject>();
            TMP_Text visualCounter = null;
            if (hasVisual)
            {
                RectTransform visualRoot = CreateRect("Visual", panel);
                visualRoot.anchorMin = new Vector2(0f, 0f);
                visualRoot.anchorMax = new Vector2(0f, 1f);
                visualRoot.pivot = new Vector2(0f, 0.5f);
                visualRoot.anchoredPosition = new Vector2(12f, 0f);
                visualRoot.sizeDelta = new Vector2(VisualWidth, -24f);

                int pageCount = visualPages.Count > 0 ? visualPages.Count : 1;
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
                    preview.color = Color.white;
                    preview.preserveAspect = true;
                    preview.gameObject.SetActive(i == 0);
                    visualObjects.Add(preview.gameObject);
                }

                if (visualObjects.Count > 1)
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
                    visualCounter.text = "1/" + visualObjects.Count;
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
            if (showThumbnailStrip && visualPages.Count > 1)
            {
                CreateThumbnailStrip(panel, font, visualPages, contentLeft);
            }

            Image divider = CreateImage("Divider", panel);
            divider.color = new Color(0.52f, 0.50f, 0.42f, 0.7f);
            divider.rectTransform.anchorMin = new Vector2(0f, 1f);
            divider.rectTransform.anchorMax = new Vector2(1f, 1f);
            divider.rectTransform.pivot = new Vector2(0.5f, 1f);
            divider.rectTransform.offsetMin = new Vector2(contentLeft, -HeaderHeight - 1f);
            divider.rectTransform.offsetMax = new Vector2(-HorizontalPadding, -HeaderHeight + 1f);

            if (showFirRequirement)
            {
                RectTransform firRow = CreateRect("FirRequirement", panel);
                firRow.anchorMin = new Vector2(0f, 1f);
                firRow.anchorMax = new Vector2(1f, 1f);
                firRow.pivot = new Vector2(0.5f, 1f);
                firRow.offsetMin = new Vector2(
                    contentLeft,
                    -HeaderHeight - 8f - FirRowHeight);
                firRow.offsetMax = new Vector2(
                    -HorizontalPadding,
                    -HeaderHeight - 8f);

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
                RectTransform statusRow = CreateRect("Status." + descriptor.Kind, panel);
                statusRow.anchorMin = new Vector2(0f, 1f);
                statusRow.anchorMax = new Vector2(1f, 1f);
                statusRow.pivot = new Vector2(0.5f, 1f);
                statusRow.offsetMin = new Vector2(
                    contentLeft,
                    -HeaderHeight - 8f - completedRowsHeight - StatusRowHeight);
                statusRow.offsetMax = new Vector2(
                    -HorizontalPadding,
                    -HeaderHeight - 8f - completedRowsHeight);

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
                    effectIcon.rectTransform.anchoredPosition = new Vector2(textWidth + 7f, 0f);
                    effectIcon.sprite = statusSprite;
                    effectIcon.color = Color.white;
                    effectIcon.preserveAspect = true;
                }

                completedRowsHeight += StatusRowHeight;
            }

            if (!string.IsNullOrEmpty(bodyText))
            {
                TMP_Text body = CreateText(
                    "Text",
                    panel,
                    font,
                    TextAlignmentOptions.TopLeft,
                    17f,
                    new Color(0.90f, 0.90f, 0.87f));
                body.enableWordWrapping = true;
                body.overflowMode = TextOverflowModes.Ellipsis;
                body.rectTransform.anchorMin = Vector2.zero;
                body.rectTransform.anchorMax = Vector2.one;
                body.rectTransform.offsetMin = new Vector2(
                    contentLeft,
                    BottomPadding + thumbnailHeight);
                body.rectTransform.offsetMax = new Vector2(
                    -HorizontalPadding,
                    -HeaderHeight - 10f - extraRowsHeight);
                body.text = bodyText;
            }

            PositionNearPointer(panel, canvas);
            _current.GetComponent<TooltipPointerFollower>().Initialize(panel, canvas);
        }

        private static void CreateThumbnailStrip(
            RectTransform panel,
            TMP_FontAsset font,
            IList<ObjectiveTooltipVisualPage> pages,
            float contentLeft)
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
            label.text = "可接受物品";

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

            int pageCount = (pages.Count + ThumbnailsPerPage - 1) / ThumbnailsPerPage;
            var pageObjects = new List<GameObject>();
            for (int pageIndex = 0; pageIndex < pageCount; pageIndex++)
            {
                RectTransform page = CreateRect("ThumbnailPage." + pageIndex, strip);
                page.anchorMin = Vector2.zero;
                page.anchorMax = Vector2.one;
                page.offsetMin = Vector2.zero;
                page.offsetMax = new Vector2(0f, -24f);
                int start = pageIndex * ThumbnailsPerPage;
                int count = Math.Min(ThumbnailsPerPage, pages.Count - start);
                const float gap = 5f;
                float cellWidth = (Width - contentLeft - HorizontalPadding -
                    gap * (ThumbnailsPerPage - 1)) / ThumbnailsPerPage;
                for (int cellIndex = 0; cellIndex < count; cellIndex++)
                {
                    GameObject cellObject = new GameObject(
                        "Thumbnail." + (start + cellIndex),
                        typeof(RectTransform),
                        typeof(CanvasRenderer),
                        typeof(Image),
                        typeof(Outline));
                    cellObject.transform.SetParent(page, false);
                    RectTransform cell = (RectTransform)cellObject.transform;
                    cell.anchorMin = new Vector2(0f, 0f);
                    cell.anchorMax = new Vector2(0f, 1f);
                    cell.pivot = new Vector2(0f, 0.5f);
                    cell.sizeDelta = new Vector2(cellWidth, 0f);
                    cell.anchoredPosition = new Vector2(cellIndex * (cellWidth + gap), 0f);
                    Image background = cellObject.GetComponent<Image>();
                    background.color = new Color(0.12f, 0.105f, 0.065f, 0.96f);
                    background.raycastTarget = false;
                    Outline outline = cellObject.GetComponent<Outline>();
                    outline.effectColor = new Color(0.92f, 0.72f, 0.08f, 0.95f);
                    outline.effectDistance = new Vector2(1f, -1f);

                    Image thumbnail = CreateImage("Icon", cell);
                    thumbnail.rectTransform.anchorMin = Vector2.zero;
                    thumbnail.rectTransform.anchorMax = Vector2.one;
                    thumbnail.rectTransform.offsetMin = new Vector2(5f, 5f);
                    thumbnail.rectTransform.offsetMax = new Vector2(-5f, -5f);
                    thumbnail.sprite = pages[start + cellIndex].Sprite;
                    thumbnail.color = Color.white;
                    thumbnail.preserveAspect = true;
                }
                page.gameObject.SetActive(pageIndex == 0);
                pageObjects.Add(page.gameObject);
            }

            range.text = BuildThumbnailRange(0, pages.Count);
            if (pageObjects.Count > 1)
            {
                _current.AddComponent<ObjectiveTooltipThumbnailRotator>().Initialize(
                    pageObjects,
                    pages.Count,
                    range);
            }
        }

        internal static string BuildThumbnailRange(int pageIndex, int itemCount)
        {
            int start = pageIndex * ThumbnailsPerPage + 1;
            int end = Math.Min(itemCount, start + ThumbnailsPerPage - 1);
            return string.Format("{0}–{1}/{2}", start, end, itemCount);
        }

        internal static void Hide()
        {
            if (_current == null)
            {
                return;
            }

            GameObject old = _current;
            _current = null;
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

        private static float CalculateHeight(string body, float extraRowsHeight)
        {
            if (string.IsNullOrEmpty(body))
            {
                return Mathf.Min(MaximumHeight, MinimumHeight + extraRowsHeight);
            }

            string[] lines = body.Replace("\r", string.Empty).Split('\n');
            int visualLines = 0;
            for (int i = 0; i < lines.Length; i++)
            {
                // Rough wrapping estimate for the 544px body width. TMP performs the
                // final wrapping; this only determines a stable panel height.
                visualLines += Math.Max(1, (lines[i].Length + 37) / 38);
            }
            float baseHeight = Mathf.Clamp(
                HeaderHeight + BottomPadding + 16f + visualLines * 23f,
                MinimumHeight,
                MaximumHeight);
            return Mathf.Min(MaximumHeight, baseHeight + extraRowsHeight);
        }

        internal static float ClampHeightToViewport(
            float requestedHeight,
            Canvas canvas,
            float minimumHeight)
        {
            if (canvas == null)
            {
                return Mathf.Max(minimumHeight, requestedHeight);
            }
            float scaleFactor = Mathf.Max(0.01f, canvas.scaleFactor);
            float available = canvas.pixelRect.height / scaleFactor - 24f;
            return Mathf.Clamp(
                requestedHeight,
                Mathf.Min(minimumHeight, available),
                Mathf.Max(minimumHeight, available));
        }

        private static TMP_Text CreateText(
            string name,
            Transform parent,
            TMP_FontAsset font,
            TextAlignmentOptions alignment,
            float fontSize,
            Color color)
        {
            var gameObject = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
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
            var gameObject = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            gameObject.transform.SetParent(parent, false);
            Image image = gameObject.GetComponent<Image>();
            image.raycastTarget = false;
            return image;
        }

        private static RectTransform CreateRect(string name, Transform parent)
        {
            var gameObject = new GameObject(name, typeof(RectTransform));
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

        internal static void PositionNearPointer(RectTransform panel, Canvas canvas)
        {
            Camera camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            RectTransform parent = panel != null ? panel.parent as RectTransform : null;
            if (panel == null || parent == null)
            {
                return;
            }

            var corners = new Vector3[4];
            panel.GetWorldCorners(corners);
            Vector2 bottomLeft = RectTransformUtility.WorldToScreenPoint(camera, corners[0]);
            Vector2 topLeft = RectTransformUtility.WorldToScreenPoint(camera, corners[1]);
            Vector2 topRight = RectTransformUtility.WorldToScreenPoint(camera, corners[2]);
            float panelWidth = Mathf.Abs(topRight.x - topLeft.x);
            float panelHeight = Mathf.Abs(topLeft.y - bottomLeft.y);
            if (panelWidth <= 0.01f || panelHeight <= 0.01f)
            {
                return;
            }

            const float pointerGap = 10f;
            const float margin = 8f;
            Rect viewport = canvas.pixelRect;
            if (viewport.width <= 0f || viewport.height <= 0f)
            {
                viewport = new Rect(0f, 0f, Screen.width, Screen.height);
            }

            Vector2 pointer = Input.mousePosition;
            float left = pointer.x + pointerGap;
            float top = pointer.y + pointerGap + panelHeight;
            if (left + panelWidth > viewport.xMax - margin)
            {
                left = pointer.x - pointerGap - panelWidth;
            }
            if (top > viewport.yMax - margin)
            {
                top = pointer.y - pointerGap;
            }

            float minimumLeft = viewport.xMin + margin;
            float maximumLeft = Mathf.Max(minimumLeft, viewport.xMax - margin - panelWidth);
            float minimumTop = viewport.yMin + margin + panelHeight;
            float maximumTop = Mathf.Max(minimumTop, viewport.yMax - margin);
            left = Mathf.Clamp(left, minimumLeft, maximumLeft);
            top = Mathf.Clamp(top, minimumTop, maximumTop);

            if (RectTransformUtility.ScreenPointToWorldPointInRectangle(
                parent,
                new Vector2(left, top),
                camera,
                out Vector3 worldPoint))
            {
                panel.position = worldPoint;
            }
        }
    }

    internal sealed class ObjectiveTooltipVisualRotator : MonoBehaviour
    {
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

    internal sealed class ObjectiveTooltipThumbnailRotator : MonoBehaviour
    {
        private readonly List<GameObject> _pages = new List<GameObject>();
        private TMP_Text _range;
        private int _itemCount;
        private int _index;
        private float _nextRotation;

        internal void Initialize(IList<GameObject> pages, int itemCount, TMP_Text range)
        {
            _pages.AddRange(pages);
            _itemCount = itemCount;
            _range = range;
            _nextRotation = Time.unscaledTime + Settings.ItemRotationInterval;
        }

        private void Update()
        {
            if (_pages.Count <= 1 || Time.unscaledTime < _nextRotation)
            {
                return;
            }
            _pages[_index].SetActive(false);
            _index = (_index + 1) % _pages.Count;
            _pages[_index].SetActive(true);
            if (_range != null)
            {
                _range.text = UnifiedObjectiveTooltip.BuildThumbnailRange(_index, _itemCount);
            }
            _nextRotation = Time.unscaledTime + Settings.ItemRotationInterval;
        }
    }

    internal sealed class TooltipPointerFollower : MonoBehaviour
    {
        private RectTransform _panel;
        private Canvas _canvas;

        internal void Initialize(RectTransform panel, Canvas canvas)
        {
            _panel = panel;
            _canvas = canvas;
        }

        private void LateUpdate()
        {
            if (_panel != null && _canvas != null)
            {
                UnifiedObjectiveTooltip.PositionNearPointer(_panel, _canvas);
            }
        }
    }
}
