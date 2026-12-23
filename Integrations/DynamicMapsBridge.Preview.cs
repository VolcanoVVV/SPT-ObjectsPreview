using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
#if IL2CPP
using Il2CppSystem.Threading.Tasks;
using QuestListItem = EFT.UI.QuestListItemView;
#else
using System.Threading.Tasks;
#endif
using BepInEx.Bootstrap;
using Comfort.Common;
using EFT;
using EFT.Quests;
using EFT.Trading;
using EFT.UI;
using EFT.UI.Screens;
using ObjectsPreview.Conditions;
using UnityEngine;

namespace ObjectsPreview.Integrations
{
    internal static partial class DynamicMapsBridge
    {
        internal static bool TryGetPreviewLayer(
            string mapInternalName,
            Vector3 mapPosition,
            out DynamicMapPreviewLayer preview)
        {
            preview = null;
            if (!IsAvailable || string.IsNullOrEmpty(mapInternalName))
            {
                return false;
            }

            try
            {
                IEnumerable mapDefs = DynamicMapsApi.Definitions(GetMapScreen(), Time.frameCount);
                if (mapDefs == null)
                {
                    return false;
                }

                object selectedMap = null;
                var requestedNames = new List<string> { mapInternalName };
                foreach (object mapDef in mapDefs)
                {
                    if (MapMatches(mapDef, requestedNames))
                    {
                        selectedMap = mapDef;
                        break;
                    }
                }

                if (selectedMap == null)
                {
                    return false;
                }

                Type mapType = selectedMap.GetType();
                var layers = DynamicMapsApi.Property(mapType, "Layers")?.GetValue(selectedMap, null) as IDictionary;
                int defaultLevel = ReadIntProperty(selectedMap, "DefaultLevel");
                object selectedLayer = null;
                object defaultLayer = null;
                float selectedVolume = float.MaxValue;
                if (layers != null)
                {
                    foreach (DictionaryEntry entry in layers)
                    {
                        object layer = entry.Value;
                        if (layer == null)
                        {
                            continue;
                        }

                        int level = ReadIntProperty(layer, "Level");
                        if (defaultLayer == null && level == defaultLevel)
                        {
                            defaultLayer = layer;
                        }

                        IEnumerable gameBounds = DynamicMapsApi.Property(layer.GetType(), "GameBounds")
                            ?.GetValue(layer, null) as IEnumerable;
                        if (gameBounds == null)
                        {
                            continue;
                        }

                        foreach (object bound in gameBounds)
                        {
                            if (!TryReadVector3Range(bound, out Vector3 min, out Vector3 max) ||
                                mapPosition.x < min.x || mapPosition.x > max.x ||
                                mapPosition.y < min.y || mapPosition.y > max.y ||
                                mapPosition.z < min.z || mapPosition.z > max.z)
                            {
                                continue;
                            }

                            float volume = Mathf.Abs(
                                (max.x - min.x) * (max.y - min.y) * (max.z - min.z));
                            if (volume < selectedVolume)
                            {
                                selectedVolume = volume;
                                selectedLayer = layer;
                            }
                        }
                    }
                }

                selectedLayer = selectedLayer ?? defaultLayer;
                if (selectedLayer == null ||
                    !TryReadVector2Range(
                        DynamicMapsApi.Property(selectedLayer.GetType(), "ImageBounds")
                            ?.GetValue(selectedLayer, null),
                        out Vector2 imageMin,
                        out Vector2 imageMax))
                {
                    return false;
                }

                Sprite sprite = DynamicMapsApi.LoadLayer(selectedLayer);
                if (sprite == null)
                {
                    return false;
                }

                preview = new DynamicMapPreviewLayer
                {
                    Sprite = sprite,
                    ImageMin = imageMin,
                    ImageMax = imageMax,
                    CoordinateRotation = ReadFloatProperty(selectedMap, "CoordinateRotation"),
                    Level = ReadIntProperty(selectedLayer, "Level"),
                    DisplayName = DynamicMapsApi.Property(mapType, "DisplayName")
                        ?.GetValue(selectedMap, null) as string ?? mapInternalName
                };
                return true;
            }
            catch (Exception ex)
            {
                ObjectsPreviewPlugin.LogDebug("Unable to prepare Dynamic Maps preview layer: " + ex.Message);
                return false;
            }
        }

        private static int ReadIntProperty(object instance, string propertyName)
        {
            PropertyInfo property = instance != null
                ? DynamicMapsApi.Property(instance.GetType(), propertyName)
                : null;
            return property != null ? Convert.ToInt32(property.GetValue(instance, null)) : 0;
        }

        private static float ReadFloatProperty(object instance, string propertyName)
        {
            PropertyInfo property = instance != null
                ? DynamicMapsApi.Property(instance.GetType(), propertyName)
                : null;
            return property != null ? Convert.ToSingle(property.GetValue(instance, null)) : 0f;
        }

        private static bool TryReadVector2Range(object range, out Vector2 min, out Vector2 max)
        {
            min = Vector2.zero;
            max = Vector2.zero;
            if (range == null)
            {
                return false;
            }

            PropertyInfo minProperty = DynamicMapsApi.Property(range.GetType(), "Min");
            PropertyInfo maxProperty = DynamicMapsApi.Property(range.GetType(), "Max");
            if (minProperty == null || maxProperty == null)
            {
                return false;
            }

            min = (Vector2)minProperty.GetValue(range, null);
            max = (Vector2)maxProperty.GetValue(range, null);
            return true;
        }

        private static bool TryReadVector3Range(object range, out Vector3 min, out Vector3 max)
        {
            min = Vector3.zero;
            max = Vector3.zero;
            if (range == null)
            {
                return false;
            }

            PropertyInfo minProperty = DynamicMapsApi.Property(range.GetType(), "Min");
            PropertyInfo maxProperty = DynamicMapsApi.Property(range.GetType(), "Max");
            if (minProperty == null || maxProperty == null)
            {
                return false;
            }

            min = (Vector3)minProperty.GetValue(range, null);
            max = (Vector3)maxProperty.GetValue(range, null);
            return true;
        }

        internal static string DescribeTarget(
            Quest quest,
            Condition condition,
            IList<string> mapInternalNames,
            bool mapInferred = false)
        {
            try
            {
                if (!IsAvailable)
                {
                    return "未检测到 Dynamic Maps 动态地图，地图定位不可用";
                }

                if (!TryResolvePositions(
                    quest,
                    condition,
                    mapInternalNames,
                    out List<ResolvedPosition> positions,
                    out string error))
                {
                    string mapText = mapInternalNames != null && mapInternalNames.Count > 0
                        ? (mapInferred ? "地图提示：" : "地图要求：") + BuildMapDisplayNames(mapInternalNames) + "\n"
                        : "目标地图暂未确定\n";
                    bool hasSpatialTarget = Conditions.SpatialObjectiveResolver.GetZoneIds(condition).Count > 0;
                    return mapText + (hasSpatialTarget
                        ? "目标区域已识别；尚无局外坐标"
                        : "暂无坐标收录，请在战局中查看");
                }

                return positions.Count > 1
                    ? string.Format(
                        "点击在 动态地图 中查看\n共 {0} 个位置",
                        positions.Count)
                    : "点击在 动态地图 中查看\n显示目标标记并自动居中";
            }
            catch (Exception ex)
            {
                ObjectsPreviewPlugin.LogDebug("Unable to describe Dynamic Maps target: " + ex.Message);
                return "目标坐标尚不可用；详细原因已写入日志";
            }
        }

        internal static string BuildMapDisplayNames(IList<string> mapInternalNames)
        {
            var displayNames = new List<string>();
            bool hasFactoryDay = ContainsMapName(mapInternalNames, "factory4_day");
            bool hasFactoryNight = ContainsMapName(mapInternalNames, "factory4_night");
            bool hasLegacyFactoryId = ContainsFactoryLocationId(mapInternalNames);
            for (int i = 0; i < mapInternalNames.Count; i++)
            {
                string mapName = mapInternalNames[i];
                if (!Conditions.SpatialObjectiveResolver.IsSpecificMap(mapName) &&
                    System.Linq.Enumerable.Any(mapInternalNames, Conditions.SpatialObjectiveResolver.IsSpecificMap)) continue;
                // Quest-level GUID plus converted map name are one fallback value,
                // not two requirements. Preserve a specific day/night value when it
                // exists; otherwise keep the legacy time-neutral Factory label.
                if ((IsFactoryLocationId(mapName) && hasFactoryNight) ||
                    (hasLegacyFactoryId && hasFactoryDay && !hasFactoryNight &&
                        string.Equals(mapName, "factory4_day", StringComparison.OrdinalIgnoreCase)))
                {
                    continue;
                }
                string displayName = ResolveMapDisplayName(mapName);
                if (string.IsNullOrEmpty(displayName))
                {
                    continue;
                }

                bool duplicate = false;
                for (int existing = 0; existing < displayNames.Count; existing++)
                {
                    if (string.Equals(
                        displayNames[existing],
                        displayName,
                        StringComparison.OrdinalIgnoreCase))
                    {
                        duplicate = true;
                        break;
                    }
                }
                if (!duplicate)
                {
                    displayNames.Add(displayName);
                }
            }
            return displayNames.Count > 0
                ? string.Join(" / ", displayNames.ToArray())
                : "未知地图";
        }

        internal static string ResolveMapDisplayName(string mapName)
        {
            if (string.IsNullOrEmpty(mapName))
            {
                return string.Empty;
            }

            string locationId = QuestLocationIdFromMapName(mapName) ?? mapName;
            string localizationKey = locationId + " Name";
            try
            {
                string localized = localizationKey.Localized(null);
                if (!string.IsNullOrEmpty(localized) &&
                    !string.Equals(localized, localizationKey, StringComparison.OrdinalIgnoreCase))
                {
                    return QualifyFactoryDisplayName(mapName, localized);
                }
            }
            catch
            {
                // Dynamic Maps' own display name is the next fallback.
            }

            if (TryGetDynamicMapDisplayName(mapName, out string dynamicName))
            {
                return QualifyFactoryDisplayName(mapName, dynamicName);
            }

            return LooksLikeMongoId(mapName)
                ? "未知地图"
                : QualifyFactoryDisplayName(mapName, mapName);
        }

        private static string QualifyFactoryDisplayName(string mapName, string displayName)
        {
            if (string.Equals(mapName, "factory4_day", StringComparison.OrdinalIgnoreCase))
            {
                return displayName + "（白天）";
            }
            if (string.Equals(mapName, "factory4_night", StringComparison.OrdinalIgnoreCase))
            {
                return displayName + "（夜间）";
            }
            return displayName;
        }

        private static bool IsFactoryLocationId(string mapName)
        {
            return string.Equals(mapName, "55f2d3fd4bdc2d5f408b4567", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(mapName, "59fc81d786f774390775787e", StringComparison.OrdinalIgnoreCase);
        }

        private static bool ContainsMapName(IList<string> maps, string expected)
        {
            for (int i = 0; i < maps.Count; i++)
            {
                if (string.Equals(maps[i], expected, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }

        private static bool ContainsFactoryLocationId(IList<string> maps)
        {
            for (int i = 0; i < maps.Count; i++)
            {
                if (IsFactoryLocationId(maps[i]))
                {
                    return true;
                }
            }
            return false;
        }

        private static string QuestLocationIdFromMapName(string mapName)
        {
            switch (mapName.ToLowerInvariant())
            {
                case "factory4_day": return "55f2d3fd4bdc2d5f408b4567";
                case "factory4_night": return "59fc81d786f774390775787e";
                case "bigmap": return "56f40101d2720b2a4d8b45d6";
                case "woods": return "5704e3c2d2720bac5b8b4567";
                case "lighthouse": return "5704e4dad2720bb55b8b4567";
                case "shoreline": return "5704e554d2720bac5b8b456e";
                case "rezervbase": return "5704e5fad2720bc05b8b4567";
                case "interchange": return "5714dbc024597771384a510d";
                case "tarkovstreets": return "5714dc692459777137212e12";
                case "laboratory": return "5b0fc42d86f7744a585f9105";
                case "sandbox": return "653e6760052c01c1c805532f";
                case "labyrinth": return "6733700029c367a3d40b02af";
                default: return null;
            }
        }

        private static bool TryGetDynamicMapDisplayName(string mapName, out string displayName)
        {
            displayName = null;
            try
            {
                IEnumerable mapDefs = DynamicMapsApi.Definitions(GetMapScreen(), Time.frameCount);
                if (mapDefs == null)
                {
                    return false;
                }

                var requested = new List<string> { mapName };
                foreach (object mapDef in mapDefs)
                {
                    if (!MapMatches(mapDef, requested))
                    {
                        continue;
                    }
                    displayName = DynamicMapsApi.Property(mapDef.GetType(), "DisplayName")
                        ?.GetValue(mapDef, null) as string;
                    return !string.IsNullOrEmpty(displayName);
                }
            }
            catch (Exception ex)
            {
                ObjectsPreviewPlugin.LogDebug("Unable to resolve Dynamic Maps display name: " + ex.Message);
            }
            return false;
        }

        private static bool LooksLikeMongoId(string value)
        {
            if (value == null || value.Length != 24)
            {
                return false;
            }
            for (int i = 0; i < value.Length; i++)
            {
                char character = value[i];
                if (!((character >= '0' && character <= '9') ||
                    (character >= 'a' && character <= 'f') ||
                    (character >= 'A' && character <= 'F')))
                {
                    return false;
                }
            }
            return true;
        }
    }
}
