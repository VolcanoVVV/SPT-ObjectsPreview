using System;
using System.Collections.Generic;
using System.Reflection;
using ObjectsPreview.Integrations;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ObjectsPreview.UI
{
    internal static class AreaMapPreviewFactory
    {
        internal static ObjectiveAreaPreview CreateExtractionMarker(ObjectiveMapPreviewPoint point)
        {
            return CreatePointMarker(point, ObjectiveAreaKind.ExtractionPoint);
        }

        internal static ObjectiveAreaPreview CreatePointMarker(ObjectiveMapPreviewPoint point,
            ObjectiveAreaKind kind = ObjectiveAreaKind.LocationPoint)
        {
            var area = new ObjectiveAreaPreview
            {
                Kind = kind,
                MapInternalName = point.MapInternalName,
                MapCenter = point.MapPosition,
                DisplaySource = point.Name,
                IsExact = true
            };
            var marker = new ObjectiveAreaShape();
            for (int i = 0; i < 24; i++)
            {
                double angle = i * Math.PI * 2d / 24;
                marker.Points.Add(new Vector2(point.MapPosition.x + (float)Math.Cos(angle) * 4f,
                    point.MapPosition.y + (float)Math.Sin(angle) * 4f));
            }
            area.Shapes.Add(marker);
            return area;
        }

        internal static GameObject Build(
            RectTransform parent,
            ObjectiveAreaPreview area,
            TMP_FontAsset font,
            DynamicMapPreviewLayer suppliedLayer = null,
            float usableWidth = 215f,
            float usableHeight = 355f)
        {
            DynamicMapPreviewLayer layer = suppliedLayer;
            if (parent == null || area == null || area.Shapes.Count == 0 ||
                (layer == null && !DynamicMapsBridge.TryGetPreviewLayer(
                    area.MapInternalName,
                    area.MapCenter,
                    out layer)))
            {
                return null;
            }

            var viewportObject = RuntimeApi.Create(
                "ObjectsPreview.AreaMap",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Image),
                typeof(RectMask2D));
            viewportObject.transform.SetParent(parent, false);
            RectTransform viewport = viewportObject.GetComponent<RectTransform>();
            viewport.anchorMin = Vector2.zero;
            viewport.anchorMax = Vector2.one;
            viewport.offsetMin = Vector2.zero;
            viewport.offsetMax = Vector2.zero;
            Image background = viewportObject.GetComponent<Image>();
            background.color = new Color(0.025f, 0.04f, 0.05f, 1f);
            background.raycastTarget = false;

            RectTransform mapRoot = CreateRect("MapRoot", viewport);
            mapRoot.anchorMin = new Vector2(0.5f, 0.5f);
            mapRoot.anchorMax = new Vector2(0.5f, 0.5f);
            mapRoot.pivot = new Vector2(0.5f, 0.5f);
            mapRoot.sizeDelta = Vector2.zero;
            mapRoot.localRotation = Quaternion.Euler(0f, 0f, layer.CoordinateRotation);

            RectTransform imageRect = CreateMapImage("DynamicMapsLayer", mapRoot, layer.Sprite);
            imageRect.anchorMin = new Vector2(0.5f, 0.5f);
            imageRect.anchorMax = new Vector2(0.5f, 0.5f);
            imageRect.pivot = new Vector2(0.5f, 0.5f);
            imageRect.sizeDelta = RotatedSize(
                layer.ImageMax - layer.ImageMin,
                -layer.CoordinateRotation);
            imageRect.anchoredPosition = (layer.ImageMin + layer.ImageMax) * 0.5f;
            imageRect.localRotation = Quaternion.Euler(0f, 0f, -layer.CoordinateRotation);

            bool artillery = area.Kind == ObjectiveAreaKind.Artillery;
            bool pointPreview = area.Kind == ObjectiveAreaKind.ExtractionPoint || area.Kind == ObjectiveAreaKind.LocationPoint;
            Color fill = artillery
                ? new Color(1f, 0.30f, 0.035f, 0.34f)
                : area.IsExact
                    ? new Color(0.98f, 0.08f, 0.04f, 0.38f)
                    : new Color(1f, 0.55f, 0.08f, 0.30f);
            Color stroke = artillery
                ? new Color(1f, 0.62f, 0.10f, 0.98f)
                : area.IsExact
                    ? new Color(1f, 0.16f, 0.08f, 0.98f)
                    : new Color(1f, 0.68f, 0.12f, 0.95f);
            if (pointPreview)
            {
                fill = new Color(0.14f, 0.9f, 0.5f, 0.95f);
                stroke = Color.white;
            }

            GetBounds(area.Shapes, out Vector2 min, out Vector2 max);
            Vector2 center = (min + max) * 0.5f;
            Vector2 size = max - min;
            float cropWidth = Mathf.Max(pointPreview ? 160f : 80f, size.x * 1.65f);
            float cropHeight = Mathf.Max(pointPreview ? 160f : 80f, size.y * 1.65f);
            float scale = Mathf.Min(usableWidth / cropWidth, usableHeight / cropHeight);
            scale = Mathf.Clamp(scale, 0.06f, 4f);

            for (int i = 0; i < area.Shapes.Count; i++)
            {
                ObjectiveAreaShape source = area.Shapes[i];
                var graphicObject = RuntimeApi.Create(
                    "Zone" + i,
                    typeof(RectTransform),
                    typeof(CanvasRenderer),
                    typeof(AreaPolygonGraphic));
                graphicObject.transform.SetParent(mapRoot, false);
                RectTransform graphicRect = graphicObject.GetComponent<RectTransform>();
                graphicRect.anchorMin = new Vector2(0.5f, 0.5f);
                graphicRect.anchorMax = new Vector2(0.5f, 0.5f);
                graphicRect.pivot = new Vector2(0.5f, 0.5f);
                graphicRect.sizeDelta = new Vector2(10000f, 10000f);
                graphicRect.anchoredPosition = Vector2.zero;
                graphicObject.GetComponent<AreaPolygonGraphic>().Set(
                    source.Points,
                    fill,
                    stroke,
                    2.2f / scale);
            }

            Vector2 rotatedCenter = Rotate(center, layer.CoordinateRotation);
            mapRoot.localScale = new Vector3(scale, scale, 1f);
            mapRoot.anchoredPosition = -rotatedCenter * scale + new Vector2(0f, pointPreview ? 30f : 18f);

            TMP_Text caption = CreateText("Caption", viewport, font);
            caption.rectTransform.anchorMin = new Vector2(0f, 0f);
            caption.rectTransform.anchorMax = new Vector2(1f, 0f);
            caption.rectTransform.pivot = new Vector2(0.5f, 0f);
            caption.rectTransform.anchoredPosition = new Vector2(0f, 4f);
            caption.rectTransform.sizeDelta = new Vector2(-8f, pointPreview ? 64f : 42f);
            caption.alignment = TextAlignmentOptions.Bottom;
            caption.fontSize = 13f;
            caption.color = artillery
                ? new Color(1f, 0.72f, 0.28f)
                : area.IsExact
                    ? new Color(0.92f, 0.94f, 0.91f)
                    : new Color(1f, 0.72f, 0.28f);
            caption.text = string.Format(
                "{0} · {1}层\n{2}",
                layer.DisplayName,
                layer.Level,
                area.DisplaySource);
            if (pointPreview)
            {
                Image labelBackground = CreateImage("ExtractionLabelBackground", viewport);
                labelBackground.rectTransform.anchorMin = Vector2.zero;
                labelBackground.rectTransform.anchorMax = new Vector2(1f, 0f);
                labelBackground.rectTransform.pivot = new Vector2(0.5f, 0f);
                labelBackground.rectTransform.sizeDelta = new Vector2(0f, 72f);
                labelBackground.color = new Color(0.025f, 0.04f, 0.05f, 0.94f);
                labelBackground.transform.SetSiblingIndex(caption.transform.GetSiblingIndex());
                caption.text = DynamicMapsBridge.ResolveMapDisplayName(area.MapInternalName) + "\n" + area.DisplaySource;
                caption.enableAutoSizing = true;
                caption.fontSizeMin = 10f;
                caption.fontSizeMax = 13f;
            }

            return viewportObject;
        }

        private static void GetBounds(
            IList<ObjectiveAreaShape> shapes,
            out Vector2 min,
            out Vector2 max)
        {
            min = new Vector2(float.MaxValue, float.MaxValue);
            max = new Vector2(float.MinValue, float.MinValue);
            for (int i = 0; i < shapes.Count; i++)
            {
                for (int j = 0; j < shapes[i].Points.Count; j++)
                {
                    min = Vector2.Min(min, shapes[i].Points[j]);
                    max = Vector2.Max(max, shapes[i].Points[j]);
                }
            }
        }

        private static Vector2 Rotate(Vector2 value, float degrees)
        {
            float radians = degrees * Mathf.Deg2Rad;
            float sine = Mathf.Sin(radians);
            float cosine = Mathf.Cos(radians);
            return new Vector2(
                value.x * cosine - value.y * sine,
                value.x * sine + value.y * cosine);
        }

        private static Vector2 RotatedSize(Vector2 size, float degrees)
        {
            float radians = degrees * Mathf.Deg2Rad;
            float sine = Mathf.Abs(Mathf.Sin(radians));
            float cosine = Mathf.Abs(Mathf.Cos(radians));
            return new Vector2(
                size.x * cosine + size.y * sine,
                size.x * sine + size.y * cosine);
        }

        private static RectTransform CreateRect(string name, Transform parent)
        {
            var gameObject = RuntimeApi.Create(name, typeof(RectTransform));
            gameObject.transform.SetParent(parent, false);
            return gameObject.GetComponent<RectTransform>();
        }

        private static Image CreateImage(string name, Transform parent)
        {
            var gameObject = RuntimeApi.Create(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            gameObject.transform.SetParent(parent, false);
            Image image = gameObject.GetComponent<Image>();
            image.raycastTarget = false;
            return image;
        }

        private static RectTransform CreateMapImage(string name, Transform parent, Sprite sprite)
        {
            var gameObject = RuntimeApi.Create(name, typeof(RectTransform), typeof(CanvasRenderer));
            gameObject.transform.SetParent(parent, false);
            Type svgImageType = Type.GetType("Unity.VectorGraphics.SVGImage, Unity.VectorGraphics", false);
            if (svgImageType != null && typeof(Graphic).IsAssignableFrom(svgImageType))
            {
                Component component = gameObject.AddComponent(svgImageType);
                Graphic graphic = component as Graphic;
                graphic.color = new Color(0.92f, 0.96f, 0.96f, 0.92f);
                graphic.raycastTarget = false;
                PropertyInfo spriteProperty = svgImageType.GetProperty(
                    "sprite",
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.IgnoreCase);
                spriteProperty?.SetValue(component, sprite, null);
                PropertyInfo preserveProperty = svgImageType.GetProperty(
                    "preserveAspect",
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.IgnoreCase);
                preserveProperty?.SetValue(component, false, null);
            }
            else
            {
                Image image = gameObject.AddComponent<Image>();
                image.sprite = sprite;
                image.type = Image.Type.Simple;
                image.preserveAspect = false;
                image.color = new Color(0.92f, 0.96f, 0.96f, 0.92f);
                image.raycastTarget = false;
            }

            return gameObject.GetComponent<RectTransform>();
        }

        private static TMP_Text CreateText(string name, Transform parent, TMP_FontAsset font)
        {
            var gameObject = RuntimeApi.Create(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            gameObject.transform.SetParent(parent, false);
            TMP_Text text = gameObject.GetComponent<TMP_Text>();
            if (font != null)
            {
                text.font = font;
            }
            text.raycastTarget = false;
            return text;
        }
    }

    internal sealed class AreaPolygonGraphic : MaskableGraphic
    {
#if IL2CPP
        public AreaPolygonGraphic(System.IntPtr pointer) : base(pointer) { }
#endif
        private readonly List<Vector2> _points = new List<Vector2>();
        private Color _fill;
        private Color _stroke;
        private float _strokeWidth;

        internal void Set(IList<Vector2> points, Color fill, Color stroke, float strokeWidth)
        {
            _points.Clear();
            if (points != null)
            {
                for (int i = 0; i < points.Count; i++)
                {
                    _points.Add(points[i]);
                }
            }
            _fill = fill;
            _stroke = stroke;
            _strokeWidth = strokeWidth;
            raycastTarget = false;
            SetVerticesDirty();
        }

#if IL2CPP
        public override void OnPopulateMesh(VertexHelper helper)
#else
        protected override void OnPopulateMesh(VertexHelper helper)
#endif
        {
            helper.Clear();
            if (_points.Count < 3)
            {
                return;
            }

            Vector2 center = Vector2.zero;
            for (int i = 0; i < _points.Count; i++)
            {
                center += _points[i];
            }
            center /= _points.Count;

            int centerIndex = AddVertex(helper, center, _fill);
            for (int i = 0; i < _points.Count; i++)
            {
                AddVertex(helper, _points[i], _fill);
            }
            for (int i = 0; i < _points.Count; i++)
            {
                int next = (i + 1) % _points.Count;
                helper.AddTriangle(centerIndex, i + 1, next + 1);
            }

            for (int i = 0; i < _points.Count; i++)
            {
                Vector2 a = _points[i];
                Vector2 b = _points[(i + 1) % _points.Count];
                Vector2 direction = (b - a).normalized;
                Vector2 normal = new Vector2(-direction.y, direction.x) * (_strokeWidth * 0.5f);
                int start = helper.currentVertCount;
                AddVertex(helper, a - normal, _stroke);
                AddVertex(helper, a + normal, _stroke);
                AddVertex(helper, b + normal, _stroke);
                AddVertex(helper, b - normal, _stroke);
                helper.AddTriangle(start, start + 1, start + 2);
                helper.AddTriangle(start, start + 2, start + 3);
            }
        }

        private static int AddVertex(VertexHelper helper, Vector2 position, Color color)
        {
            int index = helper.currentVertCount;
            helper.AddVert(position, color, Vector2.zero);
            return index;
        }
    }
}
