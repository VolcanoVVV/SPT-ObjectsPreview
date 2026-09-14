using System;
using System.Collections.Generic;
using System.IO;
using BepInEx;
using Comfort.Common;
using EFT;
using EFT.Interactive;
using Newtonsoft.Json;
using UnityEngine;

namespace ObjectsPreview.Integrations
{
    internal enum ObjectiveAreaKind
    {
        Objective,
        Artillery,
        ExtractionPoint,
        LocationPoint
    }

    internal sealed class ObjectiveAreaShape
    {
        internal readonly List<Vector2> Points = new List<Vector2>();
    }

    internal sealed class ObjectiveAreaPreview
    {
        internal ObjectiveAreaKind Kind;
        internal string MapInternalName;
        internal string DisplaySource;
        internal bool IsExact;
        internal int ZoneCount;
        internal Vector3 MapCenter;
        internal readonly List<ObjectiveAreaShape> Shapes = new List<ObjectiveAreaShape>();
    }

    internal static class AreaGeometryProvider
    {
        private const string CacheDirectoryName = "ObjectsPreview";
        private const string CacheFileName = "area_geometry.learned.json";
        private const string KnownZonesFileName = "combat_area_zones.jsonc";
        private static readonly Dictionary<string, AreaRecord> Records =
            new Dictionary<string, AreaRecord>(StringComparer.OrdinalIgnoreCase);
        private static readonly HashSet<string> KnownZoneIds =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static bool _loaded;
        private static bool _knownZonesLoaded;
        private static int _serverRevision = -1;
        private static GameWorld _pendingCaptureWorld;
        private static bool _currentWorldCaptured;
        private static float _captureAt;

        internal static void RegisterZones(IEnumerable<string> zoneIds)
        {
            if (zoneIds == null) return;
            bool added = false;
            foreach (string id in zoneIds)
                if (!string.IsNullOrWhiteSpace(id)) added |= KnownZoneIds.Add(id);
            // Metadata can arrive after the initial raid scan. Capture new IDs once.
            if (added) _currentWorldCaptured = false;
        }

        internal static void AddKnownMaps(IList<string> zoneIds, List<string> output)
        {
            if (zoneIds == null || zoneIds.Count == 0) return;
            EnsureLoaded();
            MergeServerZoneGeometry();
            var requested = new HashSet<string>(zoneIds, StringComparer.OrdinalIgnoreCase);
            foreach (AreaRecord record in Records.Values)
                if (record != null && record.Shapes != null && record.Shapes.Count > 0 &&
                    requested.Contains(record.ZoneId) && !string.IsNullOrEmpty(record.MapInternalName) &&
                    !output.Exists(map => string.Equals(map, record.MapInternalName, StringComparison.OrdinalIgnoreCase)))
                    output.Add(record.MapInternalName);
        }

        internal static void Tick()
        {
            if (!DynamicMapsBridge.IsAvailable || !DynamicMapsBridge.IsInRaid)
            {
                _pendingCaptureWorld = null;
                _currentWorldCaptured = false;
                return;
            }

            GameWorld world;
            try
            {
                world = Singleton<GameWorld>.Instance;
            }
            catch
            {
                return;
            }

            if (!ReferenceEquals(world, _pendingCaptureWorld))
            {
                _pendingCaptureWorld = world;
                _currentWorldCaptured = false;
                _captureAt = Time.unscaledTime + 8f;
            }

            if (_currentWorldCaptured || Time.unscaledTime < _captureAt)
            {
                return;
            }

            _currentWorldCaptured = true;
            EnsureKnownZonesLoaded();
            if (KnownZoneIds.Count > 0)
            {
                try
                {
                    CaptureLiveGeometry(new List<string>(KnownZoneIds));
                }
                catch (Exception ex)
                {
                    ObjectsPreviewPlugin.LogWarning("Unable to scan objective areas in the current raid: " + ex.Message);
                }
            }
        }

        internal static bool TryResolveAll(
            IList<string> zoneIds,
            IList<string> mapInternalNames,
            out List<ObjectiveAreaPreview> previews)
        {
            previews = new List<ObjectiveAreaPreview>();
            if (zoneIds == null || zoneIds.Count == 0)
            {
                return false;
            }

            EnsureLoaded();
            MergeServerZoneGeometry();
            if (DynamicMapsBridge.IsInRaid)
            {
                try
                {
                    CaptureLiveGeometry(zoneIds);
                }
                catch (Exception ex)
                {
                    ObjectsPreviewPlugin.LogWarning("Unable to capture requested area geometry: " + ex.Message);
                }
            }

            previews = BuildResolvedPreviews(zoneIds, mapInternalNames);
            return previews.Count > 0;
        }

        private static List<ObjectiveAreaPreview> BuildResolvedPreviews(
            IList<string> zoneIds,
            IList<string> mapInternalNames)
        {
            var byMap = new Dictionary<string, List<ObjectiveAreaPreview>>(StringComparer.OrdinalIgnoreCase);
            var visitedZones = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            int missingZones = 0;
            for (int i = 0; i < zoneIds.Count; i++)
            {
                if (string.IsNullOrEmpty(zoneIds[i]) || !visitedZones.Add(zoneIds[i]))
                {
                    continue;
                }
                var zoneByMap = new Dictionary<string, ObjectiveAreaPreview>(StringComparer.OrdinalIgnoreCase);
                foreach (AreaRecord record in Records.Values)
                {
                    if (record != null && !string.IsNullOrEmpty(record.MapInternalName) &&
                        string.Equals(record.ZoneId, zoneIds[i], StringComparison.OrdinalIgnoreCase) &&
                        MapMatches(record.MapInternalName, mapInternalNames))
                    {
                        ObjectiveAreaPreview learned = BuildLearnedPreview(record);
                        if (learned.Shapes.Count > 0)
                        {
                            zoneByMap[record.MapInternalName] = learned;
                        }
                    }
                }
                // A learned zone on one map must not hide static candidates on another.
                StaticObjectiveLocationProvider.TryGetLocationsByZoneIds(
                    new List<string> { zoneIds[i] }, out List<StaticObjectiveLocation> locations);
                foreach (StaticObjectiveLocation location in locations)
                {
                    if (!string.IsNullOrEmpty(location.MapInternalName) &&
                        MapMatches(location.MapInternalName, mapInternalNames) &&
                        !zoneByMap.ContainsKey(location.MapInternalName))
                    {
                        ObjectiveAreaPreview fallback = BuildFallbackPreview(
                            locations, new List<string> { location.MapInternalName });
                        // Several locations may describe one zone; count the zone once.
                        fallback.ZoneCount = 1;
                        zoneByMap[location.MapInternalName] = fallback;
                    }
                }
                if (zoneByMap.Count == 0)
                {
                    missingZones++;
                }
                foreach (KeyValuePair<string, ObjectiveAreaPreview> zone in zoneByMap)
                {
                    if (!byMap.TryGetValue(zone.Key, out List<ObjectiveAreaPreview> parts))
                    {
                        parts = new List<ObjectiveAreaPreview>();
                        byMap.Add(zone.Key, parts);
                    }
                    parts.Add(zone.Value);
                }
            }

            var previews = new List<ObjectiveAreaPreview>();
            foreach (KeyValuePair<string, List<ObjectiveAreaPreview>> map in byMap)
            {
                var preview = new ObjectiveAreaPreview { MapInternalName = map.Key, IsExact = true };
                int exactZones = 0;
                foreach (ObjectiveAreaPreview part in map.Value)
                {
                    preview.Shapes.AddRange(part.Shapes);
                    preview.MapCenter += part.MapCenter;
                    preview.ZoneCount += part.ZoneCount;
                    preview.IsExact &= part.IsExact;
                    if (part.IsExact)
                    {
                        exactZones += part.ZoneCount;
                    }
                }
                preview.MapCenter /= map.Value.Count;
                preview.DisplaySource = string.Format("精确 {0} 区域 · 近似 {1} 区域",
                    exactZones, preview.ZoneCount - exactZones);
                if (missingZones > 0)
                {
                    preview.IsExact = false;
                    preview.DisplaySource += " · 另有 " + missingZones + " 区域暂无位置";
                }
                previews.Add(preview);
            }
            previews.Sort((a, b) => StringComparer.OrdinalIgnoreCase.Compare(a.MapInternalName, b.MapInternalName));
            return previews;
        }

        private static ObjectiveAreaPreview BuildLearnedPreview(AreaRecord record)
        {
            var preview = new ObjectiveAreaPreview
            {
                MapInternalName = record.MapInternalName,
                IsExact = record.Exact,
                ZoneCount = 1
            };
            if (record.Shapes == null)
            {
                return preview;
            }

            float centerX = 0f;
            float centerZ = 0f;
            float centerY = 0f;
            int pointCount = 0;
            for (int j = 0; j < record.Shapes.Count; j++)
            {
                ShapeRecord sourceShape = record.Shapes[j];
                if (sourceShape == null || sourceShape.Points == null ||
                    sourceShape.Points.Count < 3 || sourceShape.Points.Exists(p => p == null))
                {
                    continue;
                }
                var shape = new ObjectiveAreaShape();
                for (int k = 0; k < sourceShape.Points.Count; k++)
                {
                    PointRecord point = sourceShape.Points[k];
                    shape.Points.Add(new Vector2(point.X, point.Z));
                    centerX += point.X;
                    centerZ += point.Z;
                    centerY += record.CenterY;
                    pointCount++;
                }
                preview.Shapes.Add(shape);
            }

            if (pointCount > 0)
            {
                preview.MapCenter = new Vector3(
                    centerX / pointCount,
                    centerZ / pointCount,
                    centerY / pointCount);
            }

            return preview;
        }

        private static ObjectiveAreaPreview BuildFallbackPreview(
            List<StaticObjectiveLocation> locations,
            IList<string> mapInternalNames)
        {
            StaticObjectiveLocation first = null;
            for (int i = 0; i < locations.Count; i++)
            {
                if (MapMatches(locations[i].MapInternalName, mapInternalNames))
                {
                    first = locations[i];
                    break;
                }
            }
            if (first == null)
            {
                return null;
            }

            var preview = new ObjectiveAreaPreview
            {
                MapInternalName = first.MapInternalName,
                DisplaySource = "静态中心点（进入该地图后自动学习精确边界）",
                IsExact = false,
                MapCenter = first.MapPosition,
                ZoneCount = 0
            };

            const float fallbackRadius = 28f;
            for (int i = 0; i < locations.Count; i++)
            {
                StaticObjectiveLocation location = locations[i];
                if (!string.Equals(
                    location.MapInternalName,
                    first.MapInternalName,
                    StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var shape = new ObjectiveAreaShape();
                for (int segment = 0; segment < 24; segment++)
                {
                    float radians = segment * Mathf.PI * 2f / 24f;
                    shape.Points.Add(new Vector2(
                        location.MapPosition.x + Mathf.Cos(radians) * fallbackRadius,
                        location.MapPosition.y + Mathf.Sin(radians) * fallbackRadius));
                }
                preview.Shapes.Add(shape);
                preview.ZoneCount++;
            }
            return preview;
        }

        private static void CaptureLiveGeometry(IList<string> requestedZoneIds)
        {
            EnsureLoaded();
            string mapInternalName = GetCurrentRaidMapInternalName();
            if (string.IsNullOrEmpty(mapInternalName))
            {
                return;
            }

            var requested = new HashSet<string>(requestedZoneIds, StringComparer.OrdinalIgnoreCase);
            TriggerWithId[] triggers = Resources.FindObjectsOfTypeAll<TriggerWithId>();
            var captured = new Dictionary<string, AreaRecord>(StringComparer.OrdinalIgnoreCase);
            bool changed = false;
            for (int i = 0; i < triggers.Length; i++)
            {
                TriggerWithId trigger = triggers[i];
                if (trigger == null || string.IsNullOrEmpty(trigger.Id) || !requested.Contains(trigger.Id) ||
                    trigger.gameObject == null || !trigger.gameObject.scene.IsValid())
                {
                    continue;
                }

                if (!captured.TryGetValue(trigger.Id, out AreaRecord record))
                {
                    record = new AreaRecord
                    {
                        ZoneId = trigger.Id,
                        MapInternalName = mapInternalName,
                        CapturedUtc = DateTime.UtcNow.ToString("o"),
                        Exact = true
                    };
                    captured[trigger.Id] = record;
                }

                Collider[] colliders = trigger.GetComponentsInChildren<Collider>(true);
                for (int j = 0; j < colliders.Length; j++)
                {
                    Collider collider = colliders[j];
                    if (collider == null)
                    {
                        continue;
                    }

                    ShapeRecord shape = BuildShape(collider, out bool exact);
                    if (shape != null && shape.Points.Count >= 3)
                    {
                        record.Shapes.Add(shape);
                        record.Exact &= exact;
                        record.CenterY += collider.bounds.center.y;
                        record.CenterSampleCount++;
                    }
                }
            }

            foreach (AreaRecord record in captured.Values)
            {
                if (record.Shapes.Count == 0)
                {
                    continue;
                }
                record.CenterY = record.CenterSampleCount > 0
                    ? record.CenterY / record.CenterSampleCount
                    : 0f;
                string key = MakeKey(mapInternalName, record.ZoneId);
                if (!Records.TryGetValue(key, out AreaRecord existing) || !GeometryEquals(existing, record))
                {
                    Records[key] = record;
                    changed = true;
                    ObjectsPreviewPlugin.LogDebug(string.Format(
                        "Learned {0} area shape(s) for zone {1} on {2}; exact={3}.",
                        record.Shapes.Count,
                        record.ZoneId,
                        record.MapInternalName,
                        record.Exact));
                }
            }

            if (changed)
            {
                Save();
            }
        }

        private static ShapeRecord BuildShape(Collider collider, out bool exact)
        {
            exact = collider is BoxCollider;
            var candidates = new List<Vector2>();
            var box = collider as BoxCollider;
            if (box != null)
            {
                Vector3 half = box.size * 0.5f;
                for (int x = -1; x <= 1; x += 2)
                {
                    for (int y = -1; y <= 1; y += 2)
                    {
                        for (int z = -1; z <= 1; z += 2)
                        {
                            Vector3 local = box.center + Vector3.Scale(
                                half,
                                new Vector3(x, y, z));
                            Vector3 world = box.transform.TransformPoint(local);
                            candidates.Add(new Vector2(world.x, world.z));
                        }
                    }
                }
            }
            else
            {
                Bounds bounds = collider.bounds;
                candidates.Add(new Vector2(bounds.min.x, bounds.min.z));
                candidates.Add(new Vector2(bounds.min.x, bounds.max.z));
                candidates.Add(new Vector2(bounds.max.x, bounds.max.z));
                candidates.Add(new Vector2(bounds.max.x, bounds.min.z));
            }

            List<Vector2> hull = ConvexHull(candidates);
            if (hull.Count < 3)
            {
                return null;
            }

            var result = new ShapeRecord();
            for (int i = 0; i < hull.Count; i++)
            {
                result.Points.Add(new PointRecord { X = hull[i].x, Z = hull[i].y });
            }
            return result;
        }

        private static List<Vector2> ConvexHull(List<Vector2> points)
        {
            points.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
            var unique = new List<Vector2>();
            for (int i = 0; i < points.Count; i++)
            {
                if (unique.Count == 0 || (unique[unique.Count - 1] - points[i]).sqrMagnitude > 0.0001f)
                {
                    unique.Add(points[i]);
                }
            }
            if (unique.Count <= 2)
            {
                return unique;
            }

            var hull = new List<Vector2>();
            for (int i = 0; i < unique.Count; i++)
            {
                while (hull.Count >= 2 && Cross(
                    hull[hull.Count - 2], hull[hull.Count - 1], unique[i]) <= 0f)
                {
                    hull.RemoveAt(hull.Count - 1);
                }
                hull.Add(unique[i]);
            }

            int lowerCount = hull.Count;
            for (int i = unique.Count - 2; i >= 0; i--)
            {
                while (hull.Count > lowerCount && Cross(
                    hull[hull.Count - 2], hull[hull.Count - 1], unique[i]) <= 0f)
                {
                    hull.RemoveAt(hull.Count - 1);
                }
                hull.Add(unique[i]);
            }
            hull.RemoveAt(hull.Count - 1);
            return hull;
        }

        private static float Cross(Vector2 origin, Vector2 a, Vector2 b)
        {
            return (a.x - origin.x) * (b.y - origin.y) -
                (a.y - origin.y) * (b.x - origin.x);
        }

        private static bool GeometryEquals(AreaRecord left, AreaRecord right)
        {
            if (left == null || right == null || left.Shapes == null || right.Shapes == null ||
                left.Exact != right.Exact || Math.Abs(left.CenterY - right.CenterY) > 0.01f ||
                left.Shapes.Count != right.Shapes.Count)
            {
                return false;
            }
            for (int i = 0; i < left.Shapes.Count; i++)
            {
                if (left.Shapes[i] == null || right.Shapes[i] == null ||
                    left.Shapes[i].Points == null || right.Shapes[i].Points == null ||
                    left.Shapes[i].Points.Count != right.Shapes[i].Points.Count)
                {
                    return false;
                }
                for (int j = 0; j < left.Shapes[i].Points.Count; j++)
                {
                    PointRecord a = left.Shapes[i].Points[j];
                    PointRecord b = right.Shapes[i].Points[j];
                    if (a == null || b == null ||
                        Mathf.Abs(a.X - b.X) > 0.01f || Mathf.Abs(a.Z - b.Z) > 0.01f)
                    {
                        return false;
                    }
                }
            }
            return true;
        }

        private static bool MapMatches(string map, IList<string> requestedMaps)
        {
            if (requestedMaps == null || !System.Linq.Enumerable.Any(requestedMaps,
                Conditions.SpatialObjectiveResolver.IsSpecificMap))
            {
                return true;
            }
            for (int i = 0; i < requestedMaps.Count; i++)
            {
                if (string.Equals(map, requestedMaps[i], StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }

        private static string GetCurrentRaidMapInternalName()
        {
            try
            {
                if (!Singleton<GameWorld>.Instantiated || Singleton<GameWorld>.Instance == null)
                {
                    return null;
                }
                Player player = Singleton<GameWorld>.Instance.MainPlayer;
                return player != null ? player.Location : null;
            }
            catch
            {
                return null;
            }
        }

        private static void EnsureLoaded()
        {
            if (_loaded)
            {
                return;
            }
            _loaded = true;
            try
            {
                string path = GetCachePath();
                if (!File.Exists(path))
                {
                    return;
                }
                AreaCacheFile cache = JsonConvert.DeserializeObject<AreaCacheFile>(File.ReadAllText(path));
                if (cache == null || cache.Areas == null)
                {
                    return;
                }
                for (int i = 0; i < cache.Areas.Count; i++)
                {
                    AreaRecord record = cache.Areas[i];
                    if (record != null && !string.IsNullOrEmpty(record.ZoneId) &&
                        !string.IsNullOrEmpty(record.MapInternalName) && record.Shapes.Count > 0)
                    {
                        Records[MakeKey(record.MapInternalName, record.ZoneId)] = record;
                    }
                }
                ObjectsPreviewPlugin.LogDebug("Loaded learned area geometries: " + Records.Count);
            }
            catch (Exception ex)
            {
                ObjectsPreviewPlugin.LogWarning("Unable to load learned area geometry: " + ex.Message);
            }
        }

        private static void MergeServerZoneGeometry()
        {
            if (!ServerMetadataProvider.TryGetZonesAfter(
                _serverRevision,
                out int revision,
                out List<ServerZoneMetadata> zones))
            {
                return;
            }

            int merged = 0;
            for (int i = 0; i < zones.Count; i++)
            {
                ServerZoneMetadata zone = zones[i];
                if (zone == null || string.IsNullOrEmpty(zone.Id) || string.IsNullOrEmpty(zone.Map))
                {
                    continue;
                }

                var record = new AreaRecord
                {
                    ZoneId = zone.Id,
                    MapInternalName = zone.Map,
                    CapturedUtc = DateTime.UtcNow.ToString("o"),
                    Exact = true
                };
                AddServerBox(record, zone.Position, zone.Rotation, zone.Scale);
                if (zone.Groups != null)
                {
                    for (int groupIndex = 0; groupIndex < zone.Groups.Count; groupIndex++)
                    {
                        ServerZoneBoxMetadata group = zone.Groups[groupIndex];
                        if (group != null)
                        {
                            AddServerBox(record, group.Position, group.Rotation, group.Scale);
                        }
                    }
                }
                if (record.Shapes.Count == 0)
                {
                    continue;
                }
                record.CenterY /= record.CenterSampleCount;
                Records[MakeKey(zone.Map, zone.Id)] = record;
                merged++;
            }

            _serverRevision = revision;
            ObjectsPreviewPlugin.LogDebug(
                "Merged exact server quest-zone geometry: " + merged);
        }

        private static void AddServerBox(
            AreaRecord record,
            ServerTransformMetadata position,
            ServerTransformMetadata rotation,
            ServerTransformMetadata scale)
        {
            if (record == null || position == null || scale == null ||
                scale.X <= 0.01d || scale.Z <= 0.01d)
            {
                return;
            }

            var shape = new ShapeRecord();
            double radians = (rotation != null ? rotation.Y : 0d) * Math.PI / 180d;
            double cosine = Math.Cos(radians);
            double sine = Math.Sin(radians);
            for (int corner = 0; corner < 4; corner++)
            {
                float localX = (corner == 0 || corner == 3)
                    ? (float)-scale.X * 0.5f
                    : (float)scale.X * 0.5f;
                float localZ = corner < 2
                    ? (float)-scale.Z * 0.5f
                    : (float)scale.Z * 0.5f;
                float rotatedX = (float)(localX * cosine + localZ * sine);
                float rotatedZ = (float)(-localX * sine + localZ * cosine);
                shape.Points.Add(new PointRecord
                {
                    X = (float)position.X + rotatedX,
                    Z = (float)position.Z + rotatedZ
                });
            }
            record.Shapes.Add(shape);
            record.CenterY += (float)position.Y;
            record.CenterSampleCount++;
        }

        private static void EnsureKnownZonesLoaded()
        {
            if (_knownZonesLoaded)
            {
                return;
            }
            _knownZonesLoaded = true;
            try
            {
                string pluginDirectory = Path.GetDirectoryName(typeof(AreaGeometryProvider).Assembly.Location);
                string path = Path.Combine(pluginDirectory, "data", KnownZonesFileName);
                if (!File.Exists(path))
                {
                    ObjectsPreviewPlugin.LogWarning("Known combat area catalog was not found: " + path);
                    return;
                }

                KnownZonesFile data = JsonConvert.DeserializeObject<KnownZonesFile>(File.ReadAllText(path));
                if (data == null || data.ZoneIds == null)
                {
                    return;
                }
                for (int i = 0; i < data.ZoneIds.Count; i++)
                {
                    if (!string.IsNullOrEmpty(data.ZoneIds[i]))
                    {
                        KnownZoneIds.Add(data.ZoneIds[i]);
                    }
                }
                ObjectsPreviewPlugin.LogDebug("Loaded known combat area zone IDs: " + KnownZoneIds.Count);
            }
            catch (Exception ex)
            {
                ObjectsPreviewPlugin.LogWarning("Unable to load combat area zone catalog: " + ex.Message);
            }
        }

        private static void Save()
        {
            try
            {
                string path = GetCachePath();
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                var cache = new AreaCacheFile { Version = 1, Areas = new List<AreaRecord>(Records.Values) };
                File.WriteAllText(path, JsonConvert.SerializeObject(cache, Formatting.Indented));
            }
            catch (Exception ex)
            {
                ObjectsPreviewPlugin.LogWarning("Unable to save learned area geometry: " + ex.Message);
            }
        }

        private static string GetCachePath()
        {
            return Path.Combine(BepInEx.Paths.ConfigPath, CacheDirectoryName, CacheFileName);
        }

        private static string MakeKey(string map, string zoneId)
        {
            return (map ?? string.Empty) + "|" + (zoneId ?? string.Empty);
        }

        private sealed class AreaCacheFile
        {
            [JsonProperty("version")]
            public int Version { get; set; }

            [JsonProperty("areas")]
            public List<AreaRecord> Areas { get; set; }
        }

        private sealed class KnownZonesFile
        {
            [JsonProperty("zoneIds")]
            public List<string> ZoneIds { get; set; }
        }

        private sealed class AreaRecord
        {
            [JsonProperty("zoneId")]
            public string ZoneId { get; set; }

            [JsonProperty("map")]
            public string MapInternalName { get; set; }

            [JsonProperty("centerY")]
            public float CenterY { get; set; }

            [JsonProperty("exact")]
            public bool Exact { get; set; }

            [JsonProperty("capturedUtc")]
            public string CapturedUtc { get; set; }

            [JsonProperty("shapes")]
            public List<ShapeRecord> Shapes { get; set; } = new List<ShapeRecord>();

            [JsonIgnore]
            public int CenterSampleCount { get; set; }
        }

        private sealed class ShapeRecord
        {
            [JsonProperty("points")]
            public List<PointRecord> Points { get; set; } = new List<PointRecord>();
        }

        private sealed class PointRecord
        {
            [JsonProperty("x")]
            public float X { get; set; }

            [JsonProperty("z")]
            public float Z { get; set; }
        }
    }
}
