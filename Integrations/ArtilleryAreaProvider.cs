using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Comfort.Common;
using EFT;
using UnityEngine;

namespace ObjectsPreview.Integrations
{
    /// <summary>
    /// Reads EFT's own artillery map configuration. Reflection keeps this code
    /// tolerant of small field/property changes between SPT client builds.
    /// </summary>
    internal static class ArtilleryAreaProvider
    {
        private static readonly Dictionary<Tuple<Type, string>, MemberInfo> Members =
            new Dictionary<Tuple<Type, string>, MemberInfo>();
        internal static bool TryResolveAll(out List<ObjectiveAreaPreview> previews)
        {
            previews = new List<ObjectiveAreaPreview>();
            try
            {
                GlobalConfiguration global = Singleton<GlobalConfiguration>.Instance;
                object artillery = ReadMember(global, "ArtilleryShelling");
                object configs = ReadMember(artillery, "ArtilleryMapsConfigs");
                if (!(configs is IEnumerable enumerable))
                {
                    return false;
                }

                foreach (object entry in enumerable)
                {
                    ReadEntry(entry, out string mapName, out object mapConfiguration);
                    ObjectiveAreaPreview preview = BuildPreview(mapName, mapConfiguration);
                    if (preview != null && preview.Shapes.Count > 0)
                    {
                        previews.Add(preview);
                    }
                }

                previews.Sort((left, right) =>
                    MapOrder(left.MapInternalName).CompareTo(MapOrder(right.MapInternalName)));
                ObjectsPreviewPlugin.LogDebug(string.Format(
                    "Resolved original artillery areas: maps={0}, zones={1}",
                    previews.Count,
                    CountZones(previews)));
                return previews.Count > 0;
            }
            catch (Exception ex)
            {
                ObjectsPreviewPlugin.LogWarning(
                    "Unable to read original artillery map configuration: " + ex.Message);
                previews.Clear();
                return false;
            }
        }

        private static ObjectiveAreaPreview BuildPreview(string mapName, object mapConfiguration)
        {
            if (mapConfiguration == null)
            {
                return null;
            }
            if (string.IsNullOrEmpty(mapName))
            {
                mapName = ReadMember(mapConfiguration, "MapId") as string ??
                    ReadMember(mapConfiguration, "MapName") as string;
            }

            object zonesValue = ReadMember(mapConfiguration, "ShellingZones");
            if (string.IsNullOrEmpty(mapName) || !(zonesValue is IEnumerable zones))
            {
                return null;
            }

            var preview = new ObjectiveAreaPreview
            {
                Kind = ObjectiveAreaKind.Artillery,
                MapInternalName = mapName,
                DisplaySource = "原版计划炮击区",
                IsExact = true
            };
            float totalX = 0f;
            float totalZ = 0f;
            float totalHeight = 0f;
            int pointCount = 0;

            foreach (object zone in zones)
            {
                if (zone == null || !ReadBool(zone, "UsedInPlanedShelling"))
                {
                    continue;
                }
                if (!TryRead(zone, "Center", out Vector3 center) ||
                    !TryRead(zone, "GridStep", out Vector2 gridStep) ||
                    !TryRead(zone, "Points", out Vector2 points))
                {
                    continue;
                }

                float halfX = Mathf.Max(0f, gridStep.x * Mathf.Max(0f, points.x - 1f) * 0.5f);
                float halfZ = Mathf.Max(0f, gridStep.y * Mathf.Max(0f, points.y - 1f) * 0.5f);
                if (halfX <= 0.01f || halfZ <= 0.01f)
                {
                    continue;
                }

                float rotation = ReadFloat(zone, "Rotate");
                Quaternion orientation = Quaternion.Euler(0f, rotation, 0f);
                Vector3[] localCorners =
                {
                    new Vector3(-halfX, 0f, -halfZ),
                    new Vector3(-halfX, 0f, halfZ),
                    new Vector3(halfX, 0f, halfZ),
                    new Vector3(halfX, 0f, -halfZ)
                };
                var shape = new ObjectiveAreaShape();
                for (int i = 0; i < localCorners.Length; i++)
                {
                    Vector3 world = center + orientation * localCorners[i];
                    shape.Points.Add(new Vector2(world.x, world.z));
                    totalX += world.x;
                    totalZ += world.z;
                    totalHeight += center.y;
                    pointCount++;
                }
                preview.Shapes.Add(shape);
                preview.ZoneCount++;
            }

            if (pointCount == 0)
            {
                return null;
            }
            preview.MapCenter = new Vector3(
                totalX / pointCount,
                totalZ / pointCount,
                totalHeight / pointCount);
            preview.DisplaySource += " · " + preview.ZoneCount + " 个区域";
            return preview;
        }

        private static void ReadEntry(object entry, out string key, out object value)
        {
            key = null;
            value = null;
            if (entry is DictionaryEntry dictionaryEntry)
            {
                key = dictionaryEntry.Key != null ? dictionaryEntry.Key.ToString() : null;
                value = dictionaryEntry.Value;
                return;
            }
            object keyValue = ReadMember(entry, "Key");
            key = keyValue != null ? keyValue.ToString() : null;
            value = ReadMember(entry, "Value");
        }

        private static object ReadMember(object source, string name)
        {
            if (source == null)
            {
                return null;
            }
            Type type = source.GetType();
            var key = Tuple.Create(type, name);
            if (!Members.TryGetValue(key, out MemberInfo member))
            {
                // A field is a normal alternative to a property, not a reflection
                // failure. Harmony's AccessTools logs warnings for each failed probe.
                const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public |
                    BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
                for (Type current = type; current != null; current = current.BaseType)
                {
                    PropertyInfo property = current.GetProperty(name, flags);
                    if (property != null && property.GetIndexParameters().Length == 0)
                    {
                        member = property;
                        break;
                    }
                    FieldInfo field = current.GetField(name, flags);
                    if (field != null)
                    {
                        member = field;
                        break;
                    }
                }
                // Cache missing optional members too, without hiding actual read errors.
                Members[key] = member;
            }
            if (member is PropertyInfo propertyInfo)
            {
                return propertyInfo.GetValue(source, null);
            }
            return member is FieldInfo fieldInfo ? fieldInfo.GetValue(source) : null;
        }

        private static bool TryRead<T>(object source, string name, out T value)
        {
            object raw = ReadMember(source, name);
            if (raw is T typed)
            {
                value = typed;
                return true;
            }
            value = default(T);
            return false;
        }

        private static bool ReadBool(object source, string name)
        {
            object value = ReadMember(source, name);
            return value is bool boolean && boolean;
        }

        private static float ReadFloat(object source, string name)
        {
            object value = ReadMember(source, name);
            try
            {
                return value != null ? Convert.ToSingle(value) : 0f;
            }
            catch
            {
                return 0f;
            }
        }

        private static int MapOrder(string mapName)
        {
            switch ((mapName ?? string.Empty).ToLowerInvariant())
            {
                case "bigmap": return 0;
                case "shoreline": return 1;
                case "woods": return 2;
                case "rezervbase": return 3;
                default: return 100;
            }
        }

        private static int CountZones(IList<ObjectiveAreaPreview> previews)
        {
            int count = 0;
            for (int i = 0; i < previews.Count; i++)
            {
                count += previews[i].ZoneCount;
            }
            return count;
        }
    }
}
