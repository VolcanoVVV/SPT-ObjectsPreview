using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ObjectsPreview.UI
{
    // Dimensions are in canvas units. Keep room for the visual and at least
    // two thumbnails before scaling down the whole panel on small displays.
    internal static class TooltipLayout
    {
        internal static float Width(float available, float minimum) =>
            Math.Max(minimum, Math.Min(820f, Math.Min(available, 520f + available * 0.12f)));

        internal static float Height(float requested, float available, float minimum) =>
            Math.Max(minimum, Math.Min(available, requested));

        internal static float Fit(float width, float height, float availableWidth, float availableHeight) =>
            Math.Min(1f, Math.Min(availableWidth / width, availableHeight / height));

        internal static int Columns(float width) => Math.Max(2, Math.Min(4, (int)((width + 5f) / 103f)));

        internal static string Range(int start, int capacity, int total) =>
            string.Format("{0}–{1}/{2}", start + 1, Math.Min(total, start + capacity), total);

        internal static float Scroll(float elapsed, float overflow)
        {
            if (overflow <= 0f) return 0f;
            const float speed = 25f;
            const float pause = 2f;
            float phase = elapsed % (overflow / speed + pause * 2f);
            return Math.Max(0f, Math.Min(overflow, (phase - pause) * speed));
        }
    }

    internal static class TooltipFrame
    {
        internal static GameObject Create(string name, Canvas canvas)
        {
            var root = RuntimeApi.Create(name, typeof(RectTransform), typeof(CanvasRenderer),
                typeof(Image), typeof(Outline), typeof(CanvasGroup), typeof(TooltipPointerFollower));
            root.transform.SetParent(canvas.transform, false);
            root.transform.SetAsLastSibling();
            var panel = (RectTransform)root.transform;
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0.5f);
            panel.pivot = new Vector2(0f, 1f);
            Image background = root.GetComponent<Image>();
            background.color = new Color(0.055f, 0.06f, 0.06f, 0.985f);
            background.raycastTarget = false;

            Outline outline = root.GetComponent<Outline>();
            outline.effectColor = new Color(0.52f, 0.50f, 0.42f, 0.95f);
            outline.effectDistance = new Vector2(1f, -1f);

            CanvasGroup group = root.GetComponent<CanvasGroup>();
            group.interactable = false;
            group.blocksRaycasts = false;
            return root;
        }

        private static Rect Viewport(Canvas canvas)
        {
            Rect rect = canvas.pixelRect;
            return rect.width > 0f && rect.height > 0f ? rect : new Rect(0f, 0f, Screen.width, Screen.height);
        }

        internal static Vector2 Available(Canvas canvas)
        {
            Rect rect = Viewport(canvas);
            float scale = Mathf.Max(0.01f, canvas.scaleFactor);
            return new Vector2(Mathf.Max(1f, rect.width - 20f), Mathf.Max(1f, rect.height - 20f)) / scale;
        }

        internal static void Size(RectTransform panel, Canvas canvas, float width, float height)
        {
            panel.sizeDelta = new Vector2(width, height);
            panel.GetComponent<TooltipPointerFollower>().Initialize(panel, canvas);
        }

        internal static float Measure(TMP_Text body, float width)
        {
            body.enableWordWrapping = true;
            body.overflowMode = TextOverflowModes.Overflow;
            return Mathf.Ceil(body.GetPreferredValues(body.text, width, 100000f).y) + 4f;
        }

        // A clipped child moves independently of the title, map and item rows.
        // Do not capture wheel input from the quest list beneath the tooltip.
        internal static void Clip(RectTransform parent, RectTransform content, float height,
            float left, float right, float top, float bottom)
        {
            GameObject mask = RuntimeApi.Create("BodyViewport", typeof(RectTransform), typeof(RectMask2D));
            var viewport = (RectTransform)mask.transform;
            viewport.SetParent(parent, false);
            viewport.anchorMin = Vector2.zero;
            viewport.anchorMax = Vector2.one;
            viewport.offsetMin = new Vector2(left, bottom);
            viewport.offsetMax = new Vector2(-right, -top);
            content.SetParent(viewport, false);
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = Vector2.one;
            content.pivot = new Vector2(0.5f, 1f);
            content.sizeDelta = new Vector2(0f, height);
            content.anchoredPosition = Vector2.zero;
            float overflow = height - viewport.rect.height;
            if (overflow > 0.5f)
                parent.GetComponentInParent<TooltipPointerFollower>().ScrollBody(content, overflow);
        }

        internal static void PositionNearPointer(RectTransform panel, Canvas canvas)
        {
            Camera camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            RectTransform parent = panel != null ? panel.parent as RectTransform : null;
            if (panel == null || parent == null)
            {
                return;
            }

            // Avoid GetWorldCorners' per-frame array and IL2CPP array marshalling.
            Rect rect = panel.rect;
            Vector2 bottomLeft = RectTransformUtility.WorldToScreenPoint(camera, panel.TransformPoint(new Vector3(rect.xMin, rect.yMin, 0f)));
            Vector2 topLeft = RectTransformUtility.WorldToScreenPoint(camera, panel.position);
            Vector2 topRight = RectTransformUtility.WorldToScreenPoint(camera, panel.TransformPoint(new Vector3(rect.xMax, rect.yMax, 0f)));
            float panelWidth = Mathf.Abs(topRight.x - topLeft.x);
            float panelHeight = Mathf.Abs(topLeft.y - bottomLeft.y);
            if (panelWidth <= 0.01f || panelHeight <= 0.01f)
            {
                return;
            }

            const float pointerGap = 10f;
            const float margin = 8f;
            Rect viewport = Viewport(canvas);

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

    internal sealed class TooltipPointerFollower : MonoBehaviour
    {
#if IL2CPP
        public TooltipPointerFollower(IntPtr pointer) : base(pointer) { }
#endif
        private RectTransform _panel;
        private Canvas _canvas;
        private RectTransform _body;
        private float _started;
        private float _overflow;
        private Vector2 _available;

        internal void Initialize(RectTransform panel, Canvas canvas)
        {
            _panel = panel;
            _canvas = canvas;
            LateUpdate();
        }

        internal void ScrollBody(RectTransform body, float overflow)
        {
            _body = body;
            _overflow = overflow;
            _started = Time.unscaledTime;
        }

        private void LateUpdate()
        {
            if (_panel == null || _canvas == null) return;
            Vector2 available = TooltipFrame.Available(_canvas);
            if (available != _available)
            {
                _available = available;
                Vector2 size = _panel.sizeDelta;
                _panel.localScale = Vector3.one * TooltipLayout.Fit(size.x, size.y, available.x, available.y);
            }
            if (_body != null)
                _body.anchoredPosition = new Vector2(0f, TooltipLayout.Scroll(Time.unscaledTime - _started, _overflow));
            TooltipFrame.PositionNearPointer(_panel, _canvas);
        }
    }
}
