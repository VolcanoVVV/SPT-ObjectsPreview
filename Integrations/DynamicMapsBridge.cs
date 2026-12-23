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
using HarmonyLib;
using ObjectsPreview.Conditions;
using UnityEngine;

namespace ObjectsPreview.Integrations
{
    internal sealed class DynamicMapPreviewLayer
    {
        internal Sprite Sprite;
        internal Vector2 ImageMin;
        internal Vector2 ImageMax;
        internal float CoordinateRotation;
        internal int Level;
        internal string DisplayName;
    }

    internal static class DynamicMapsBridge
    {
        private const string PluginId = "com.mpstark.dynamicmaps";

        // Normalized zoom target when focusing an objective: 0 = ZoomMin, 1 = ZoomMax.
        // Mirrors Dynamic Maps' own "centering zoom reset point" formula.
        private const float FocusZoomNormalized = 0.7f;

        private static object _temporaryMarker;
        private static object _temporaryMarkerMapView;
        private static GameObject _temporaryAreaOverlay;
        private static GameObject _temporaryAreaOverlaySession;
        private static DynamicMapAreaOverlaySession _activeAreaOverlaySession;
        private static GameObject _areaCycleButtonObject;
        private static ReturnDestination _returnDestination;
        private static Quest _returnQuest;
        private static Trader _returnTrader;
        private static GameObject _returnButtonObject;
        private static bool _returnInProgress;
        private static object _returnButtonTabs;
        private static object _returnButtonMapTab;
#if IL2CPP
        private static PropertyInfo _returnButtonSelectedTabField;
#else
        private static FieldInfo _returnButtonSelectedTabField;
#endif

        private enum ReturnDestination
        {
            None,
            TraderTasks,
            PlayerTasks
        }

#if IL2CPP
        private static IDictionary<string, BepInEx.PluginInfo> Plugins =>
            BepInEx.Unity.IL2CPP.IL2CPPChainloader.Instance.Plugins;
        private const EInventoryTab QuestTab = EInventoryTab.Quests;
#else
        private static IDictionary<string, BepInEx.PluginInfo> Plugins => Chainloader.PluginInfos;
        private const EInventoryTab QuestTab = EInventoryTab.Notes;
#endif

        internal static bool IsAvailable => Settings.MapsEnabled && Plugins.ContainsKey(PluginId);

        internal static bool IsInRaid
        {
            get
            {
                try
                {
                    return Singleton<GameWorld>.Instantiated &&
                        Singleton<GameWorld>.Instance != null &&
                        Singleton<GameWorld>.Instance.MainPlayer != null;
                }
                catch
                {
                    return false;
                }
            }
        }

        internal static bool CanOfferLocations(Condition condition)
        {
            if (!IsAvailable || condition == null)
            {
                return false;
            }

            if (StaticObjectiveLocationProvider.TryGetLocations(condition, out _))
            {
                return true;
            }

            var exitNames = new List<string>();
            CollectExitNames(condition, exitNames, new HashSet<Condition>());
            if (exitNames.Count > 0)
            {
                return true;
            }

            // Being in a raid is not itself evidence that an objective has a location.
            // Ask Dynamic Maps for this exact condition so ordinary acquisition and
            // handover targets (ammo, barter items, categories, and so on) do not all
            // gain a misleading map button. Real world quest items and live zone
            // triggers still expose the entry as soon as Dynamic Maps has captured them.
            return IsInRaid && HasRuntimePosition(condition);
        }

        private static bool HasRuntimePosition(Condition condition)
        {
            try
            {
                Type questUtils = Type.GetType(
                    "DynamicMaps.Utils.QuestUtils, DynamicMaps",
                    false);
                MethodInfo getPositions = questUtils != null
                    ? AccessTools.Method(questUtils, "GetPositionsForCondition")
                    : null;
                IEnumerable values = getPositions != null
                    ? getPositions.Invoke(
                        null,
                        new object[]
                        {
                            condition,
                            string.Empty,
                            condition != null ? condition.FormattedDescription : string.Empty
                        }) as IEnumerable
                    : null;
                if (values == null)
                {
                    return false;
                }

                foreach (object value in values)
                {
                    if (value is Vector3)
                    {
                        return true;
                    }
                }
            }
            catch (Exception ex)
            {
                ObjectsPreviewPlugin.LogDebug(
                    "Unable to probe live coordinates for the map-entry button: " +
                    ex.Message);
            }
            return false;
        }

        internal static void RefreshAvailability()
        {
            ObjectsPreviewPlugin.LogDebug("Dynamic Maps availability: " + IsAvailable);
        }

        internal static void Shutdown()
        {
            TryRemoveTemporaryMarker();
            TryRemoveTemporaryAreaOverlay();
            ClearReturnSession();
        }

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
                object mapScreen = GetMapScreen();
                FieldInfo dropdownField = mapScreen != null
                    ? AccessTools.Field(mapScreen.GetType(), "_mapSelectDropdown")
                    : null;
                object dropdown = dropdownField != null ? dropdownField.GetValue(mapScreen) : null;
                MethodInfo getMapDefs = dropdown != null
                    ? AccessTools.Method(dropdown.GetType(), "GetMapDefs")
                    : null;
                IEnumerable mapDefs = getMapDefs != null
                    ? getMapDefs.Invoke(dropdown, null) as IEnumerable
                    : null;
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
                var layers = AccessTools.Property(mapType, "Layers")?.GetValue(selectedMap, null) as IDictionary;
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

                        IEnumerable gameBounds = AccessTools.Property(layer.GetType(), "GameBounds")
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
                        AccessTools.Property(selectedLayer.GetType(), "ImageBounds")
                            ?.GetValue(selectedLayer, null),
                        out Vector2 imageMin,
                        out Vector2 imageMax))
                {
                    return false;
                }

                Type svgUtils = Type.GetType("DynamicMaps.Utils.SvgUtils, DynamicMaps", false);
                MethodInfo getSprite = svgUtils != null
                    ? AccessTools.Method(svgUtils, "GetOrLoadCachedSprite")
                    : null;
                Sprite sprite = getSprite != null
                    ? getSprite.Invoke(null, new[] { selectedLayer }) as Sprite
                    : null;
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
                    DisplayName = AccessTools.Property(mapType, "DisplayName")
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
                ? AccessTools.Property(instance.GetType(), propertyName)
                : null;
            return property != null ? Convert.ToInt32(property.GetValue(instance, null)) : 0;
        }

        private static float ReadFloatProperty(object instance, string propertyName)
        {
            PropertyInfo property = instance != null
                ? AccessTools.Property(instance.GetType(), propertyName)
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

            PropertyInfo minProperty = AccessTools.Property(range.GetType(), "Min");
            PropertyInfo maxProperty = AccessTools.Property(range.GetType(), "Max");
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

            PropertyInfo minProperty = AccessTools.Property(range.GetType(), "Min");
            PropertyInfo maxProperty = AccessTools.Property(range.GetType(), "Max");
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
                object mapScreen = GetMapScreen();
                FieldInfo dropdownField = mapScreen != null
                    ? AccessTools.Field(mapScreen.GetType(), "_mapSelectDropdown")
                    : null;
                object dropdown = dropdownField != null ? dropdownField.GetValue(mapScreen) : null;
                MethodInfo getMapDefs = dropdown != null
                    ? AccessTools.Method(dropdown.GetType(), "GetMapDefs")
                    : null;
                IEnumerable mapDefs = getMapDefs != null
                    ? getMapDefs.Invoke(dropdown, null) as IEnumerable
                    : null;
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
                    displayName = AccessTools.Property(mapDef.GetType(), "DisplayName")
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

        internal static bool TryFocus(
            Quest quest,
            Condition condition,
            IList<string> mapInternalNames,
            int requestedCandidateIndex,
            out int nextCandidateIndex,
            out string message)
        {
            return TryFocusInternal(
                quest,
                condition,
                mapInternalNames,
                requestedCandidateIndex,
                null,
                null,
                null,
                out nextCandidateIndex,
                out message);
        }

        internal static bool TryFocusArea(
            Quest quest,
            Condition condition,
            ObjectiveAreaPreview area,
            out string message)
        {
            var mapNames = new List<string>();
            ResolvedPosition suppliedPosition = null;
            if (area != null)
            {
                if (!string.IsNullOrEmpty(area.MapInternalName))
                {
                    mapNames.Add(area.MapInternalName);
                }
                suppliedPosition = new ResolvedPosition(
                    area.MapCenter,
                    area.MapInternalName,
                    !area.IsExact);
            }

            return TryFocusInternal(
                quest,
                condition,
                mapNames,
                0,
                suppliedPosition,
                area,
                area != null
                    ? new List<ObjectiveAreaPreview> { area }
                    : null,
                out _,
                out message);
        }

        internal static bool TryFocusAreas(
            Quest quest,
            Condition condition,
            IList<ObjectiveAreaPreview> areas,
            int requestedAreaIndex,
            out int nextAreaIndex,
            out string message)
        {
            nextAreaIndex = 0;
            message = string.Empty;
            if (areas == null || areas.Count == 0)
            {
                message = "没有可显示的区域数据。";
                return false;
            }
            // Opening the map closes the quest view and clears its owned lists.
            // Keep the request's list alive across both navigation and its coroutine.
            areas = new List<ObjectiveAreaPreview>(areas);
            int selectedIndex = requestedAreaIndex;
            if (selectedIndex < 0 || selectedIndex >= areas.Count)
            {
                selectedIndex = 0;
            }
            ObjectiveAreaPreview area = areas[selectedIndex];
            var mapNames = new List<string>();
            if (area != null && !string.IsNullOrEmpty(area.MapInternalName))
            {
                mapNames.Add(area.MapInternalName);
            }
            ResolvedPosition position = area != null
                ? new ResolvedPosition(area.MapCenter, area.MapInternalName, !area.IsExact)
                : null;
            bool started = TryFocusInternal(
                quest,
                condition,
                mapNames,
                0,
                position,
                area,
                areas,
                out _,
                out message);
            nextAreaIndex = started ? (selectedIndex + 1) % areas.Count : selectedIndex;
            return started;
        }

        private static bool TryFocusInternal(
            Quest quest,
            Condition condition,
            IList<string> mapInternalNames,
            int requestedCandidateIndex,
            ResolvedPosition suppliedPosition,
            ObjectiveAreaPreview suppliedArea,
            IList<ObjectiveAreaPreview> suppliedAreas,
            out int nextCandidateIndex,
            out string message)
        {
            nextCandidateIndex = 0;
            message = string.Empty;
            if (!IsAvailable)
            {
                message = "未检测到 Dynamic Maps。";
                return false;
            }

            try
            {
                var positions = new List<ResolvedPosition>();
                string positionMessage = string.Empty;
                bool hasExactPositions;
                if (suppliedPosition != null)
                {
                    positions.Add(suppliedPosition);
                    hasExactPositions = true;
                }
                else
                {
                    hasExactPositions = TryResolvePositions(
                        quest,
                        condition,
                        mapInternalNames,
                        out positions,
                        out positionMessage);
                }

                if (GetMapScreen() == null)
                {
                    message = "Dynamic Maps 地图界面尚未初始化；请先打开一次地图。";
                    return false;
                }

                CaptureReturnDestination(quest);

                int selectedIndex = 0;
                ResolvedPosition selectedPosition = null;
                if (hasExactPositions)
                {
                    selectedIndex = requestedCandidateIndex;
                    if (selectedIndex < 0 || selectedIndex >= positions.Count)
                    {
                        selectedIndex = 0;
                    }

                    selectedPosition = positions[selectedIndex];
                    nextCandidateIndex = (selectedIndex + 1) % positions.Count;
                }

                var selectedMapNames = new List<string>();
                if (selectedPosition != null && !string.IsNullOrEmpty(selectedPosition.MapInternalName))
                {
                    selectedMapNames.Add(selectedPosition.MapInternalName);
                }
                else if (mapInternalNames != null)
                {
                    for (int i = 0; i < mapInternalNames.Count; i++)
                    {
                        selectedMapNames.Add(mapInternalNames[i]);
                    }
                }

                // Live in-raid positions carry no map name and some conditions provide no
                // location names either. Fall back to the current raid's map so that map
                // selection and centering still work in raid.
                if (selectedMapNames.Count == 0)
                {
                    string raidMapName = GetCurrentRaidMapInternalName();
                    if (!string.IsNullOrEmpty(raidMapName))
                    {
                        selectedMapNames.Add(raidMapName);
                    }
                }

                string questName = quest != null && quest.Template != null
                    ? quest.Template.Name
                    : string.Empty;
                string description = condition != null
                    ? condition.FormattedDescription
                    : string.Empty;

                bool mapTabRequested = TrySwitchToMapTab();
                Task<bool> traderScreenClose = null;
                bool needInventoryScreenRequest = false;
                if (!mapTabRequested && FindActiveInventoryScreen() == null)
                {
                    // When a trader screen is active the InventoryScreen does not exist yet.
                    // The trader screen stays in the screen stack as the previous screen, so
                    // the map's vanilla back button would return to the trader screen instead
                    // of the main menu. Close it back to the root first; the dedicated
                    // "return to quest" button still re-opens the trader tasks screen.
                    traderScreenClose = TryCloseTraderScreenToRoot();
                    needInventoryScreenRequest = true;
                }

                if (ObjectsPreviewPlugin.Instance == null)
                {
                    message = "插件协程宿主不可用，无法完成地图定位。";
                    return false;
                }

                string conditionId = condition != null ? condition.id.ToString() : "null";
                ObjectsPreviewPlugin.Instance.StartCoroutine(FocusAfterMapTabShown(
                    selectedPosition,
                    selectedMapNames,
                    selectedIndex,
                    positions.Count,
                    questName,
                    description,
                    conditionId,
                    suppliedArea,
                    suppliedAreas,
                    mapTabRequested,
                    traderScreenClose,
                    needInventoryScreenRequest));

                message = hasExactPositions
                    ? "正在切换到地图页并定位目标……"
                    : "正在打开任务所属地图；" + positionMessage;
                return true;
            }
            catch (Exception ex)
            {
                ObjectsPreviewPlugin.LogWarning("Dynamic Maps focus failed: " + ex);
                message = "地图定位失败，详细原因已写入日志。";
                return false;
            }
        }

        private static IEnumerator FocusAfterMapTabShown(
            ResolvedPosition selectedPosition,
            IList<string> selectedMapNames,
            int selectedIndex,
            int positionCount,
            string questName,
            string description,
            string conditionId,
            ObjectiveAreaPreview suppliedArea,
            IList<ObjectiveAreaPreview> suppliedAreas,
            bool mapTabRequested,
            Task<bool> traderScreenClose,
            bool needInventoryScreenRequest)
        {
            float flowStartTime = Time.realtimeSinceStartup;
            object mapScreen = null;
            object mapView = null;

            if (!mapTabRequested)
            {
                // Wait for the trader screen to finish closing before requesting the
                // Player screen; the screen manager rejects a show while another
                // close is still in progress.
                if (traderScreenClose != null)
                {
                    for (int frame = 0; frame < 90 && !traderScreenClose.IsCompleted; frame++)
                    {
                        yield return null;
                    }

                    if (traderScreenClose.IsFaulted || traderScreenClose.IsCanceled)
                    {
                        ObjectsPreviewPlugin.LogWarning("Closing the trader screen before opening the map did not complete cleanly.");
                    }
                }

                if (needInventoryScreenRequest && !TryRequestInventoryScreen())
                {
                    ObjectsPreviewPlugin.LogWarning("Unable to request the Player screen from the task bar.");
                    yield break;
                }

                // When invoked from a trader quest page the InventoryScreen does not
                // exist yet. The task-bar Player toggle creates it asynchronously.
                for (int frame = 0; frame < 90; frame++)
                {
                    if (TrySwitchToMapTab())
                    {
                        mapTabRequested = true;
                        break;
                    }

                    yield return null;
                }
            }

            if (!mapTabRequested)
            {
                ObjectsPreviewPlugin.LogWarning(
                    "The Player screen opened request did not produce an initialized InventoryScreen.");
                yield break;
            }

            // TabGroup switches controllers asynchronously. Waiting for the patched
            // EFT MapScreen.Show call prevents Dynamic Maps from building labels on
            // an inactive TMP hierarchy.
            float mapShownTime = 0f;
            for (int frame = 0; frame < 90; frame++)
            {
                mapScreen = GetMapScreen();
                mapView = mapScreen != null ? GetMapView(mapScreen) : null;
                if (mapScreen != null && mapView != null && IsMapScreenShowing(mapScreen))
                {
                    mapShownTime = Time.realtimeSinceStartup;
                    break;
                }

                yield return null;
            }

            if (mapScreen == null || mapView == null || !IsMapScreenShowing(mapScreen))
            {
                ObjectsPreviewPlugin.LogWarning(
                    "Dynamic Maps did not finish opening after switching to the map tab.");
                yield break;
            }

            EnsureReturnButton();

            if (!TryPrepareTargetMap(mapScreen, mapView, selectedMapNames))
            {
                yield break;
            }

            // ChangeMap rebuilds layers and marker containers synchronously today,
            // but one frame of separation keeps the bridge safe across map versions.
            yield return null;
            mapView = GetMapView(mapScreen);
            if (selectedPosition == null || mapView == null)
            {
                yield break;
            }

            TryCompleteFocus(
                mapView,
                selectedPosition,
                selectedIndex,
                positionCount,
                questName,
                description,
                conditionId,
                suppliedArea,
                suppliedAreas);

            float endTime = Time.realtimeSinceStartup;
            ObjectsPreviewPlugin.LogDebug(string.Format(
                "Map focus timing: tab-to-shown={0:0.###}s, shown-to-focused={1:0.###}s, total={2:0.###}s, condition={3}",
                mapShownTime - flowStartTime,
                endTime - mapShownTime,
                endTime - flowStartTime,
                conditionId));
        }

        private static bool TryPrepareTargetMap(
            object mapScreen,
            object mapView,
            IList<string> selectedMapNames)
        {
            try
            {
                TryRemoveTemporaryMarker();
                TryRemoveTemporaryAreaOverlay();
                if (TrySelectMap(mapScreen, mapView, selectedMapNames))
                {
                    return true;
                }

                ObjectsPreviewPlugin.LogWarning(
                    "Dynamic Maps has no map definition matching the selected quest objective.");
            }
            catch (Exception ex)
            {
                ObjectsPreviewPlugin.LogWarning("Unable to select the Dynamic Maps target map: " + ex);
            }

            return false;
        }

        private static void TryCompleteFocus(
            object mapView,
            ResolvedPosition selectedPosition,
            int selectedIndex,
            int positionCount,
            string questName,
            string description,
            string conditionId,
            ObjectiveAreaPreview suppliedArea,
            IList<ObjectiveAreaPreview> suppliedAreas)
        {
            try
            {
                Vector3 mapPosition = selectedPosition.MapPosition;
                Vector2 mapCoordinate = new Vector2(mapPosition.x, mapPosition.y);

                // Select the matching floor before adding markers and the area overlay.
                // Dynamic Maps uses Vector3.z as height in its map-coordinate convention.
                AccessTools.Method(mapView.GetType(), "SelectLevelByCoords")?.Invoke(
                    mapView,
                    new object[] { mapPosition });

                if (selectedPosition.IsStatic)
                {
                    TryAddTemporaryMarker(mapView, questName, description, mapPosition);
                }

                if (suppliedArea != null)
                {
                    TryAddTemporaryAreaOverlay(mapView, suppliedArea, suppliedAreas);
                }

                // Zoom in before shifting: ShiftMapToCoordinate computes its offset from
                // the current zoom, and Dynamic Maps' own centering flow zooms first.
                // Only ever zooms in; a manually chosen closer zoom is preserved.
                TryZoomToObjective(mapView);

                MethodInfo shift = AccessTools.Method(mapView.GetType(), "ShiftMapToCoordinate");
                if (shift == null)
                {
                    ObjectsPreviewPlugin.LogWarning(
                        "The installed Dynamic Maps version does not support automatic centering.");
                    return;
                }

                // The third parameter is isMiniMap; we always move the main map view.
                // Passing true would skip MainMapPos tracking and corrupt Dynamic Maps'
                // remembered map position.
                shift.Invoke(mapView, new object[]
                {
                    mapCoordinate,
                    0.25f,
                    false
                });

                ObjectsPreviewPlugin.LogDebug(string.Format(
                    "Focused Dynamic Maps candidate={0}/{1}, mapPosition={2}, coordinate={3}, condition={4}",
                    selectedIndex + 1,
                    positionCount,
                    mapPosition,
                    mapCoordinate,
                    conditionId));
            }
            catch (Exception ex)
            {
                ObjectsPreviewPlugin.LogWarning("Unable to finish Dynamic Maps focus: " + ex);
            }
        }

        private static void TryZoomToObjective(object mapView)
        {
            try
            {
                Type viewType = mapView.GetType();
                PropertyInfo zoomMinProperty = AccessTools.Property(viewType, "ZoomMin");
                PropertyInfo zoomMaxProperty = AccessTools.Property(viewType, "ZoomMax");
                PropertyInfo zoomCurrentProperty = AccessTools.Property(viewType, "ZoomCurrent");
                MethodInfo setZoom = AccessTools.Method(viewType, "SetMapZoom");
                if (zoomMinProperty == null || zoomMaxProperty == null || zoomCurrentProperty == null || setZoom == null)
                {
                    return;
                }

                float zoomMin = (float)zoomMinProperty.GetValue(mapView, null);
                float zoomMax = (float)zoomMaxProperty.GetValue(mapView, null);
                if (zoomMax <= zoomMin)
                {
                    return;
                }

                float target = zoomMin + FocusZoomNormalized * (zoomMax - zoomMin);
                float current = (float)zoomCurrentProperty.GetValue(mapView, null);
                if (current >= target)
                {
                    return;
                }

                setZoom.Invoke(mapView, new object[] { target, 0.25f, true, false });
            }
            catch (Exception ex)
            {
                ObjectsPreviewPlugin.LogDebug("Unable to zoom the Dynamic Maps view: " + ex.Message);
            }
        }

        private static bool TryResolvePositions(
            Quest quest,
            Condition condition,
            IList<string> mapInternalNames,
            out List<ResolvedPosition> positions,
            out string message)
        {
            positions = new List<ResolvedPosition>();
            message = string.Empty;

            Type questUtils = Type.GetType("DynamicMaps.Utils.QuestUtils, DynamicMaps", false);
            MethodInfo getPositions = questUtils != null
                ? AccessTools.Method(questUtils, "GetPositionsForCondition")
                : null;
            if (getPositions != null && IsInRaid)
            {
                try
                {
                    string raidMapName = GetCurrentRaidMapInternalName();
                    string questName = quest != null && quest.Template != null ? quest.Template.Name : string.Empty;
                    string description = condition != null ? condition.FormattedDescription : string.Empty;
                    var values = getPositions.Invoke(null, new object[] { condition, questName, description }) as IEnumerable;
                    if (values != null)
                    {
                        foreach (object value in values)
                        {
                            if (value is Vector3 position && !ContainsPosition(positions, position, null))
                            {
                                positions.Add(new ResolvedPosition(position, raidMapName, false));
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    // Runtime triggers can be unavailable while the raid is initializing.
                    // Continue with the static catalog.
                    ObjectsPreviewPlugin.LogDebug("Runtime quest coordinates unavailable: " + ex.Message);
                }
            }

            if (positions.Count > 0)
            {
                ObjectsPreviewPlugin.LogDebug(string.Format(
                    "Resolved {0} live position(s) for condition {1} ({2}).",
                    positions.Count,
                    condition != null ? condition.id.ToString() : "null",
                    condition != null ? condition.GetType().Name : "null"));
                return true;
            }

            // ExitName stores the game's internal extraction id. Outside a raid the
            // live resolver has no ExfiltrationController, but Dynamic Maps still has
            // the extraction markers in its map definition. Resolve the corresponding
            // marker so these objectives focus the named exit, not only the map.
            if (TryResolveExtractionMarker(
                condition,
                mapInternalNames,
                out ResolvedPosition extractionPosition))
            {
                positions.Add(extractionPosition);
                ObjectsPreviewPlugin.LogDebug(string.Format(
                    "Resolved Dynamic Maps extraction marker for condition {0} on {1}.",
                    condition != null ? condition.id.ToString() : "null",
                    extractionPosition.MapInternalName));
                return true;
            }

            // Transit quest conditions usually contain only an ExitStatus=Transit
            // and their source map. The destination is present in the localized
            // objective text, while Dynamic Maps keeps the actual out-of-raid transit
            // positions as static markers. Resolve that marker so a click focuses the
            // route itself instead of merely opening the source map.
            if (TryResolveTransitMarker(
                condition,
                mapInternalNames,
                out ResolvedPosition transitPosition))
            {
                positions.Add(transitPosition);
                ObjectsPreviewPlugin.LogDebug(string.Format(
                    "Resolved Dynamic Maps transit marker for condition {0} on {1}.",
                    condition != null ? condition.id.ToString() : "null",
                    transitPosition.MapInternalName));
                return true;
            }

            if (StaticObjectiveLocationProvider.TryGetLocations(
                condition,
                out List<StaticObjectiveLocation> staticLocations))
            {
                for (int i = 0; i < staticLocations.Count; i++)
                {
                    StaticObjectiveLocation location = staticLocations[i];
                    if (!ContainsPosition(positions, location.MapPosition, location.MapInternalName))
                    {
                        positions.Add(new ResolvedPosition(
                            location.MapPosition,
                            location.MapInternalName,
                            true));
                    }
                }

                ObjectsPreviewPlugin.LogDebug(string.Format(
                    "Resolved {0} static position(s) for condition {1} ({2}).",
                    positions.Count,
                    condition != null ? condition.id.ToString() : "null",
                    condition != null ? condition.GetType().Name : "null"));
                return positions.Count > 0;
            }

            // Preserve all existing live/static point candidates. Spatial targets
            // without catalog entries can additionally use persisted scene geometry.
            List<string> spatialIds = Conditions.SpatialObjectiveResolver.GetZoneIds(condition);
            if (spatialIds.Count > 0 && AreaGeometryProvider.TryResolveAll(
                spatialIds, mapInternalNames, out List<ObjectiveAreaPreview> learnedAreas))
            {
                foreach (ObjectiveAreaPreview area in learnedAreas)
                    positions.Add(new ResolvedPosition(area.MapCenter, area.MapInternalName, true));
                return positions.Count > 0;
            }

            ObjectsPreviewPlugin.LogDebug(string.Format(
                "No positions resolved for condition {0} ({1}); live resolver {2}, static catalog has no entry.",
                condition != null ? condition.id.ToString() : "null",
                condition != null ? condition.GetType().Name : "null",
                getPositions != null ? "available but returned nothing" : "unavailable"));

            message = "暂无坐标收录，请在战局中查看";
            return false;
        }

        internal static List<ObjectiveMapPreviewPoint> GetObjectivePreviewPoints(
            Quest quest, Condition condition, IList<string> maps)
        {
            var points = new List<ObjectiveMapPreviewPoint>();
            if (!IsAvailable || condition == null || !TryResolvePositions(quest, condition, maps,
                out List<ResolvedPosition> positions, out _)) return points;
            for (int i = 0; i < positions.Count; i++)
            {
                ResolvedPosition position = positions[i];
                // Never draw a live coordinate on a guessed map from another raid.
                if (string.IsNullOrEmpty(position.MapInternalName)) continue;
                points.Add(new ObjectiveMapPreviewPoint
                {
                    MapInternalName = position.MapInternalName,
                    MapPosition = position.MapPosition,
                    Name = positions.Count > 1 ? "任务位置 " + (i + 1) + "/" + positions.Count : "任务位置"
                });
            }
            return points;
        }

        internal static List<ObjectiveMapPreviewPoint> GetExtractionPreviewPoints(
            Condition condition, IList<string> maps)
        {
            var empty = new List<ObjectiveMapPreviewPoint>();
            if (!IsAvailable || condition == null || maps == null || maps.Count == 0) return empty;
            try
            {
                var exits = new List<string>();
                CollectExitNames(condition, exits, new HashSet<Condition>());
                object screen = GetMapScreen();
                object dropdown = screen?.GetType().GetField("_mapSelectDropdown",
                    BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)?.GetValue(screen);
                IEnumerable definitions = dropdown?.GetType().GetMethod("GetMapDefs",
                    BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)?.Invoke(dropdown, null) as IEnumerable;
                return ExtractionPreviewProvider.CollectWithDescription(
                    definitions,
                    maps,
                    exits,
                    condition.FormattedDescription);
            }
            catch (Exception ex)
            {
                ObjectsPreviewPlugin.LogDebug("Unable to prepare extraction previews: " + ex.Message);
                return empty;
            }
        }

        internal static List<ObjectiveMapPreviewPoint> GetTravelPreviewPoints(
            Condition condition, IList<string> maps)
        {
            var points = new List<ObjectiveMapPreviewPoint>();
            if (!IsAvailable || condition == null || maps == null || maps.Count == 0)
            {
                return points;
            }

            var exitStatuses = new List<string>();
            CollectExitStatuses(condition, exitStatuses, new HashSet<Condition>());
            bool allowsTransit = exitStatuses.Exists(status => string.Equals(
                status,
                "Transit",
                StringComparison.OrdinalIgnoreCase));

            // A mixed Survived + Transit condition accepts an ordinary extraction
            // as well as a map transfer.  Previously the presence of Transit alone
            // selected the transit-only branch and discarded every Extract marker.
            if (ShouldIncludeOrdinaryExtractionMarkers(exitStatuses))
            {
                points.AddRange(GetExtractionPreviewPoints(condition, maps));
            }

            // Transit markers require a directed route in the localized objective.
            // For a mixed generic objective the ordinary extracts above remain useful
            // even when no destination is named; for Transit-only objectives we still
            // avoid pretending that every ordinary extract satisfies the condition.
            if (allowsTransit &&
                TryResolveTransitMarker(condition, maps, out ResolvedPosition transit))
            {
                bool duplicate = points.Exists(point =>
                    string.Equals(
                        point.MapInternalName,
                        transit.MapInternalName,
                        StringComparison.OrdinalIgnoreCase) &&
                    (point.MapPosition - transit.MapPosition).sqrMagnitude < 0.01f);
                if (!duplicate)
                {
                    points.Add(new ObjectiveMapPreviewPoint
                    {
                        MapInternalName = transit.MapInternalName,
                        Name = "任务转移点",
                        MapPosition = transit.MapPosition
                    });
                }
            }
            return points;
        }

        internal static bool ShouldIncludeOrdinaryExtractionMarkers(
            IList<string> exitStatuses)
        {
            if (exitStatuses == null || exitStatuses.Count == 0)
            {
                return true;
            }
            for (int i = 0; i < exitStatuses.Count; i++)
            {
                if (!string.Equals(
                    exitStatuses[i],
                    "Transit",
                    StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }

        private static bool TryResolveExtractionMarker(
            Condition condition,
            IList<string> mapInternalNames,
            out ResolvedPosition position)
        {
            position = null;
            var exitNames = new List<string>();
            CollectExitNames(condition, exitNames, new HashSet<Condition>());
            if (exitNames.Count == 0 || mapInternalNames == null || mapInternalNames.Count == 0)
            {
                return false;
            }

            try
            {
                object mapScreen = GetMapScreen();
                FieldInfo dropdownField = mapScreen != null
                    ? AccessTools.Field(mapScreen.GetType(), "_mapSelectDropdown")
                    : null;
                object dropdown = dropdownField != null ? dropdownField.GetValue(mapScreen) : null;
                MethodInfo getMapDefs = dropdown != null
                    ? AccessTools.Method(dropdown.GetType(), "GetMapDefs")
                    : null;
                IEnumerable mapDefs = getMapDefs != null
                    ? getMapDefs.Invoke(dropdown, null) as IEnumerable
                    : null;
                if (mapDefs == null)
                {
                    return false;
                }

                foreach (object mapDef in mapDefs)
                {
                    if (!MapMatches(mapDef, mapInternalNames))
                    {
                        continue;
                    }
                    string mapName = ReadFirstMapInternalName(mapDef);
                    IEnumerable markers = AccessTools.Property(mapDef.GetType(), "StaticMarkers")
                        ?.GetValue(mapDef, null) as IEnumerable;
                    if (markers == null)
                    {
                        continue;
                    }
                    foreach (object marker in markers)
                    {
                        if (marker == null || !string.Equals(
                            AccessTools.Property(marker.GetType(), "Category")
                                ?.GetValue(marker, null) as string,
                            "Extract",
                            StringComparison.OrdinalIgnoreCase))
                        {
                            continue;
                        }
                        string markerText = AccessTools.Property(marker.GetType(), "Text")
                            ?.GetValue(marker, null) as string ?? string.Empty;
                        if (!AnyExitMatchesMarkerWithDescription(
                            exitNames,
                            markerText,
                            condition != null ? condition.FormattedDescription : null))
                        {
                            continue;
                        }
                        PropertyInfo positionProperty = AccessTools.Property(marker.GetType(), "Position");
                        if (positionProperty != null &&
                            positionProperty.GetValue(marker, null) is Vector3 markerPosition)
                        {
                            position = new ResolvedPosition(markerPosition, mapName, true);
                            return true;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                ObjectsPreviewPlugin.LogDebug(
                    "Unable to resolve a Dynamic Maps extraction marker: " + ex.Message);
            }
            return false;
        }

        private static void CollectExitNames(
            Condition condition,
            List<string> names,
            HashSet<Condition> visited)
        {
            if (condition == null || !visited.Add(condition))
            {
                return;
            }
            ConditionExitName exitName = condition as ConditionExitName;
            if (exitName != null && !string.IsNullOrEmpty(exitName.exitName) &&
                !names.Contains(exitName.exitName))
            {
                names.Add(exitName.exitName);
            }
            ConditionCounterCreator creator = condition as ConditionCounterCreator;
            if (creator != null)
            {
                CollectExitNames(creator.Conditions, names, visited);
            }
        }

        private static void CollectExitNames(
            IEnumerable conditions,
            List<string> names,
            HashSet<Condition> visited)
        {
            if (conditions == null)
            {
                return;
            }
            foreach (object value in conditions)
            {
                CollectExitNames(value as Condition, names, visited);
            }
        }

        internal static bool AnyExitMatchesMarker(IList<string> exitNames, string markerText)
        {
            return AnyExitMatchesMarkerWithDescription(exitNames, markerText, null);
        }

        internal static bool AnyExitMatchesMarkerWithDescription(
            IList<string> exitNames,
            string markerText,
            string description)
        {
            string normalizedMarker = NormalizeMarkerText(markerText);
            for (int i = 0; i < exitNames.Count; i++)
            {
                string[] aliases = ExtractionMarkerAliases(exitNames[i]);
                for (int aliasIndex = 0; aliasIndex < aliases.Length; aliasIndex++)
                {
                    string alias = aliases[aliasIndex];
                    if (MarkerTextEquals(normalizedMarker, alias) ||
                        MarkerTextEquals(normalizedMarker, SafeLocalizeMarkerName(alias)))
                    {
                        return true;
                    }
                }
            }

            // Unknown/modded exit IDs can still be matched without an adapter when
            // both the objective and Dynamic Maps expose the same localized label.
            // Compare the full marker and its qualifier-free stem against prose.
            string normalizedDescription = NormalizeMarkerText(description);
            string normalizedStem = NormalizeMarkerText(MarkerTextStem(markerText));
            if (!string.IsNullOrEmpty(normalizedDescription) &&
                ((!string.IsNullOrEmpty(normalizedMarker) && normalizedDescription.Contains(normalizedMarker)) ||
                 (!string.IsNullOrEmpty(normalizedStem) && normalizedDescription.Contains(normalizedStem))))
            {
                return true;
            }
            return false;
        }

        private static string MarkerTextStem(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return string.Empty;
            }
            int cut = value.IndexOfAny(new[] { '(', '（', '[', '【' });
            return cut > 0 ? value.Substring(0, cut).Trim() : value;
        }

        private static bool MarkerTextEquals(string normalizedMarker, string candidate)
        {
            return !string.IsNullOrEmpty(normalizedMarker) &&
                string.Equals(
                    normalizedMarker,
                    NormalizeMarkerText(candidate),
                    StringComparison.OrdinalIgnoreCase);
        }

        private static string SafeLocalizeMarkerName(string value)
        {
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

        private static string NormalizeMarkerText(string value)
        {
            return (value ?? string.Empty)
                .Replace(" ", string.Empty)
                .Replace("-", string.Empty)
                .Replace("_", string.Empty)
                .Replace("(", string.Empty)
                .Replace(")", string.Empty)
                .Trim()
                .ToLowerInvariant();
        }

        private static string[] ExtractionMarkerAliases(string exitName)
        {
            switch ((exitName ?? string.Empty).Trim().ToLowerInvariant())
            {
                case "e9_sniper": return new[] { "Klimov Street (Flare)" };
                case "south v-ex": return new[] { "Bridge V-Ex" };
                case "dorms v-ex": return new[] { "Dorms V-Ex" };
                case "pp exfil": return new[] { "Power Station V-Ex" };
                case "e7_car": return new[] { "Primorsky Ave Taxi V-Ex" };
                case "sandbox_vexit": return new[] { "Police Cordon V-Ex" };
                case "alpinist": return new[] { "Cliff Descent" };
                case "gate_o": return new[] { "Courtyard Gate" };
                case "customs_sniper_exit": return new[]
                {
                    "Railroad Passage (Flare)",
                    "铁路通道（信号棒）",
                    "铁路通道（信号弹）"
                };
                default: return new[] { exitName };
            }
        }

        private static bool TryResolveTransitMarker(
            Condition condition,
            IList<string> mapInternalNames,
            out ResolvedPosition position)
        {
            position = null;
            if (!ContainsTransitStatus(condition, new HashSet<Condition>()) ||
                mapInternalNames == null || mapInternalNames.Count == 0)
            {
                return false;
            }

            try
            {
                object mapScreen = GetMapScreen();
                FieldInfo dropdownField = mapScreen != null
                    ? AccessTools.Field(mapScreen.GetType(), "_mapSelectDropdown")
                    : null;
                object dropdown = dropdownField != null
                    ? dropdownField.GetValue(mapScreen)
                    : null;
                MethodInfo getMapDefs = dropdown != null
                    ? AccessTools.Method(dropdown.GetType(), "GetMapDefs")
                    : null;
                IEnumerable mapDefs = getMapDefs != null
                    ? getMapDefs.Invoke(dropdown, null) as IEnumerable
                    : null;
                if (mapDefs == null)
                {
                    return false;
                }

                string description = condition != null
                    ? condition.FormattedDescription ?? string.Empty
                    : string.Empty;
                if (!ObjectiveClassifier.TryGetTransitRouteMaps(
                    description, out _, out _))
                {
                    return false;
                }
                foreach (object mapDef in mapDefs)
                {
                    if (!MapMatches(mapDef, mapInternalNames))
                    {
                        continue;
                    }

                    string sourceMapName = ReadFirstMapInternalName(mapDef);
                    IEnumerable markers = AccessTools.Property(mapDef.GetType(), "StaticMarkers")
                        ?.GetValue(mapDef, null) as IEnumerable;
                    if (markers == null)
                    {
                        continue;
                    }

                    foreach (object marker in markers)
                    {
                        if (marker == null || !string.Equals(
                            AccessTools.Property(marker.GetType(), "Category")
                                ?.GetValue(marker, null) as string,
                            "Transit",
                            StringComparison.OrdinalIgnoreCase))
                        {
                            continue;
                        }

                        PropertyInfo positionProperty = AccessTools.Property(
                            marker.GetType(),
                            "Position");
                        if (positionProperty == null ||
                            !(positionProperty.GetValue(marker, null) is Vector3 markerPosition))
                        {
                            continue;
                        }

                        string markerText = AccessTools.Property(marker.GetType(), "Text")
                            ?.GetValue(marker, null) as string ?? string.Empty;
                        var candidate = new ResolvedPosition(
                            markerPosition,
                            sourceMapName,
                            true);
                        if (TransitMarkerMatchesDescription(markerText, description))
                        {
                            position = candidate;
                            return true;
                        }
                    }
                }

            }
            catch (Exception ex)
            {
                ObjectsPreviewPlugin.LogDebug(
                    "Unable to resolve a Dynamic Maps transit marker: " + ex.Message);
            }
            return false;
        }

        private static bool ContainsTransitStatus(
            Condition condition,
            HashSet<Condition> visited)
        {
            if (condition == null || !visited.Add(condition))
            {
                return false;
            }

            ConditionExitStatus exitStatus = condition as ConditionExitStatus;
            if (exitStatus != null && exitStatus.status != null)
            {
                for (int i = 0; i < exitStatus.status.Length; i++)
                {
                    if (string.Equals(
                        exitStatus.status[i].ToString(),
                        "Transit",
                        StringComparison.OrdinalIgnoreCase))
                    {
                        return true;
                    }
                }
            }

            ConditionCounterCreator creator = condition as ConditionCounterCreator;
            if (creator != null && ContainsTransitStatus(creator.Conditions, visited))
            {
                return true;
            }
            return false;
        }

        private static void CollectExitStatuses(
            Condition condition,
            List<string> statuses,
            HashSet<Condition> visited)
        {
            if (condition == null || statuses == null || !visited.Add(condition))
            {
                return;
            }

            ConditionExitStatus exitStatus = condition as ConditionExitStatus;
            if (exitStatus != null && exitStatus.status != null)
            {
                for (int i = 0; i < exitStatus.status.Length; i++)
                {
                    string value = exitStatus.status[i].ToString();
                    if (!statuses.Exists(existing => string.Equals(
                        existing,
                        value,
                        StringComparison.OrdinalIgnoreCase)))
                    {
                        statuses.Add(value);
                    }
                }
            }

            ConditionCounterCreator creator = condition as ConditionCounterCreator;
            if (creator == null || creator.Conditions == null)
            {
                return;
            }
            foreach (Condition child in creator.Conditions)
            {
                CollectExitStatuses(child, statuses, visited);
            }
        }

        private static bool ContainsTransitStatus(
            IEnumerable conditions,
            HashSet<Condition> visited)
        {
            if (conditions == null)
            {
                return false;
            }
            foreach (object value in conditions)
            {
                if (ContainsTransitStatus(value as Condition, visited))
                {
                    return true;
                }
            }
            return false;
        }

        private static string ReadFirstMapInternalName(object mapDef)
        {
            IEnumerable names = mapDef != null
                ? AccessTools.Property(mapDef.GetType(), "MapInternalNames")
                    ?.GetValue(mapDef, null) as IEnumerable
                : null;
            if (names != null)
            {
                foreach (object value in names)
                {
                    if (value is string name && !string.IsNullOrEmpty(name))
                    {
                        return name;
                    }
                }
            }
            return null;
        }

        private static bool TransitMarkerMatchesDescription(
            string markerText,
            string description)
        {
            if (string.IsNullOrEmpty(markerText) || string.IsNullOrEmpty(description))
            {
                return false;
            }

            string destination = markerText;
            const string prefix = "Transit to ";
            if (destination.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                destination = destination.Substring(prefix.Length);
            }

            return ObjectiveClassifier.TryGetTransitRouteMaps(
                description, out _, out List<string> destinations) &&
                ObjectiveClassifier.MapDescriptionMatches(destination, destinations);
        }

        private static bool ContainsPosition(
            List<ResolvedPosition> positions,
            Vector3 candidate,
            string mapInternalName)
        {
            for (int i = 0; i < positions.Count; i++)
            {
                if ((positions[i].MapPosition - candidate).sqrMagnitude < 0.01f &&
                    (string.IsNullOrEmpty(mapInternalName) ||
                     string.Equals(positions[i].MapInternalName, mapInternalName, StringComparison.OrdinalIgnoreCase)))
                {
                    return true;
                }
            }

            return false;
        }

        private static void TryAddTemporaryMarker(
            object mapView,
            string questName,
            string description,
            Vector3 mapPosition)
        {
            try
            {
                Type questUtils = Type.GetType("DynamicMaps.Utils.QuestUtils, DynamicMaps", false);
                MethodInfo createMarkerDef = questUtils != null
                    ? AccessTools.Method(questUtils, "CreateQuestMapMarkerDef")
                    : null;
                if (createMarkerDef == null)
                {
                    return;
                }

                object markerDef = createMarkerDef.Invoke(
                    null,
                    new object[] { mapPosition, questName, description });
                if (markerDef == null)
                {
                    return;
                }

                MethodInfo addMarker = AccessTools.Method(
                    mapView.GetType(),
                    "AddMapMarker",
                    new[] { markerDef.GetType() });
                if (addMarker == null)
                {
                    return;
                }

                _temporaryMarker = addMarker.Invoke(mapView, new[] { markerDef });
                _temporaryMarkerMapView = mapView;
            }
            catch (Exception ex)
            {
                ObjectsPreviewPlugin.LogDebug("Unable to add temporary Dynamic Maps marker: " + ex.Message);
            }
        }

        private static void TryRemoveTemporaryMarker()
        {
            if (_temporaryMarker == null || _temporaryMarkerMapView == null)
            {
                _temporaryMarker = null;
                _temporaryMarkerMapView = null;
                return;
            }

            try
            {
                MethodInfo removeMarker = AccessTools.Method(
                    _temporaryMarkerMapView.GetType(),
                    "RemoveMapMarker",
                    new[] { _temporaryMarker.GetType() });
                removeMarker?.Invoke(_temporaryMarkerMapView, new[] { _temporaryMarker });
            }
            catch (Exception ex)
            {
                ObjectsPreviewPlugin.LogDebug("Unable to remove previous Dynamic Maps marker: " + ex.Message);
            }
            finally
            {
                _temporaryMarker = null;
                _temporaryMarkerMapView = null;
            }
        }

        private static void TryAddTemporaryAreaOverlay(
            object mapView,
            ObjectiveAreaPreview area,
            IList<ObjectiveAreaPreview> areas)
        {
            TryRemoveTemporaryAreaOverlay();
            if (mapView == null || area == null || area.Shapes.Count == 0 ||
                ObjectsPreviewPlugin.Instance == null)
            {
                return;
            }

            var sessionObject = RuntimeApi.Create("ObjectsPreview.AreaBoundarySession");
            sessionObject.transform.SetParent(ObjectsPreviewPlugin.Instance.transform, false);
            _temporaryAreaOverlaySession = sessionObject;
            _activeAreaOverlaySession =
                sessionObject.AddComponent<DynamicMapAreaOverlaySession>();
            _activeAreaOverlaySession.Configure(
                mapView,
                area,
                areas);
            EnsureAreaCycleButton();
        }

        private static void RenderTemporaryAreaOverlay(
            object mapView,
            ObjectiveAreaPreview area)
        {
            if (mapView == null || area == null || area.Shapes.Count == 0)
            {
                return;
            }

            try
            {
                PropertyInfo markerContainerProperty = AccessTools.Property(
                    mapView.GetType(),
                    "MapMarkerContainer");
                GameObject markerContainer = markerContainerProperty != null
                    ? markerContainerProperty.GetValue(mapView, null) as GameObject
                    : null;
                if (markerContainer == null)
                {
                    ObjectsPreviewPlugin.LogWarning(
                        "Dynamic Maps marker container is unavailable; area boundary cannot be displayed.");
                    return;
                }

                var root = RuntimeApi.Create("ObjectsPreview.AreaBoundary", typeof(RectTransform));
                root.layer = markerContainer.layer;
                root.transform.SetParent(markerContainer.transform, false);
                RectTransform rootRect = root.GetComponent<RectTransform>();
                rootRect.anchorMin = new Vector2(0.5f, 0.5f);
                rootRect.anchorMax = new Vector2(0.5f, 0.5f);
                rootRect.pivot = new Vector2(0.5f, 0.5f);
                rootRect.sizeDelta = Vector2.zero;
                rootRect.anchoredPosition = Vector2.zero;

                bool artillery = area.Kind == ObjectiveAreaKind.Artillery;
                Color fill = artillery
                    ? new Color(1f, 0.28f, 0.025f, 0.28f)
                    : area.IsExact
                        ? new Color(0.98f, 0.06f, 0.025f, 0.30f)
                        : new Color(1f, 0.52f, 0.04f, 0.24f);
                Color stroke = artillery
                    ? new Color(1f, 0.60f, 0.08f, 0.98f)
                    : area.IsExact
                        ? new Color(1f, 0.13f, 0.055f, 0.98f)
                        : new Color(1f, 0.66f, 0.10f, 0.96f);

                float zoom = ReadFloatProperty(mapView, "ZoomCurrent");
                float strokeWidth = 2.5f / Mathf.Max(zoom, 0.01f);
                for (int i = 0; i < area.Shapes.Count; i++)
                {
                    ObjectiveAreaShape shape = area.Shapes[i];
                    if (shape == null || shape.Points.Count < 3)
                    {
                        continue;
                    }

                    var shapeObject = RuntimeApi.Create(
                        "Zone" + i,
                        typeof(RectTransform),
                        typeof(CanvasRenderer),
                        typeof(ObjectsPreview.UI.AreaPolygonGraphic));
                    shapeObject.layer = markerContainer.layer;
                    shapeObject.transform.SetParent(root.transform, false);
                    RectTransform shapeRect = shapeObject.GetComponent<RectTransform>();
                    shapeRect.anchorMin = new Vector2(0.5f, 0.5f);
                    shapeRect.anchorMax = new Vector2(0.5f, 0.5f);
                    shapeRect.pivot = new Vector2(0.5f, 0.5f);
                    shapeRect.sizeDelta = new Vector2(10000f, 10000f);
                    shapeRect.anchoredPosition = Vector2.zero;
                    shapeObject.GetComponent<ObjectsPreview.UI.AreaPolygonGraphic>().Set(
                        shape.Points,
                        fill,
                        stroke,
                        strokeWidth);
                }

                root.transform.SetAsFirstSibling();
                int selectedLevel = ReadIntProperty(mapView, "SelectedLevel");
                root.AddComponent<DynamicMapAreaOverlayLifetime>().Configure(mapView, selectedLevel);
                _temporaryAreaOverlay = root;
            }
            catch (Exception ex)
            {
                ObjectsPreviewPlugin.LogWarning(
                    "Unable to add Dynamic Maps area boundary overlay: " + ex);
            }
        }

        private static void TryRemoveTemporaryAreaOverlay()
        {
            RemoveTemporaryAreaOverlayRoot();
            RemoveAreaCycleButton();
            _activeAreaOverlaySession = null;
            if (_temporaryAreaOverlaySession != null)
            {
                GameObject session = _temporaryAreaOverlaySession;
                _temporaryAreaOverlaySession = null;
                UnityEngine.Object.Destroy(session);
            }
        }

        private static void RemoveTemporaryAreaOverlayRoot()
        {
            if (_temporaryAreaOverlay != null)
            {
                UnityEngine.Object.Destroy(_temporaryAreaOverlay);
            }
            _temporaryAreaOverlay = null;
        }

        private static void EnsureAreaCycleButton()
        {
            if (_activeAreaOverlaySession == null ||
                !_activeAreaOverlaySession.HasMultipleAreas ||
                _areaCycleButtonObject != null)
            {
                return;
            }

            InventoryScreen screen = FindActiveInventoryScreen();
            DefaultUIButton source = _returnButtonObject != null
                ? _returnButtonObject.GetComponent<DefaultUIButton>()
                : screen != null ? screen._backButton : null;
            if (source == null || source.transform.parent == null)
            {
                ObjectsPreviewPlugin.LogWarning(
                    "Unable to create the artillery map cycle button: source button was not found.");
                return;
            }

            try
            {
                GameObject clone = UnityEngine.Object.Instantiate(
                    source.gameObject,
                    source.transform.parent,
                    false);
                clone.name = "ObjectsPreview.NextArtilleryMap";
                MapReturnButtonLifetime inheritedLifetime =
                    clone.GetComponent<MapReturnButtonLifetime>();
                if (inheritedLifetime != null)
                {
                    UnityEngine.Object.Destroy(inheritedLifetime);
                }
                DefaultUIButton button = clone.GetComponent<DefaultUIButton>();
                if (button == null)
                {
                    UnityEngine.Object.Destroy(clone);
                    return;
                }

                button.OnClick.RemoveAllListeners();
                button.SetRawText(
                    _activeAreaOverlaySession.IsArtillery ? "下一炮击地图" : "下一区域地图",
                    source.HeaderSize > 0 ? source.HeaderSize : 24);
                button.SetTooltips("依次查看全部目标地图与范围", string.Empty);
                button.OnClick.AddListener(CycleAreaMap);

                RectTransform sourceRect = source.transform as RectTransform;
                RectTransform cycleRect = clone.transform as RectTransform;
                if (sourceRect != null && cycleRect != null)
                {
                    float offset = Mathf.Max(180f, sourceRect.rect.width + 24f);
                    cycleRect.anchoredPosition =
                        sourceRect.anchoredPosition + new Vector2(-offset, 0f);
                }

                clone.AddComponent<AreaCycleButtonLifetime>();
                clone.SetActive(true);
                _areaCycleButtonObject = clone;
            }
            catch (Exception ex)
            {
                ObjectsPreviewPlugin.LogWarning(
                    "Unable to create the artillery map cycle button: " + ex);
            }
        }

        private static void CycleAreaMap()
        {
            if (_activeAreaOverlaySession == null ||
                !_activeAreaOverlaySession.TryCycleArea())
            {
                ObjectsPreviewPlugin.LogDebug(
                    "The artillery map cycle request had no available next map.");
            }
        }

        private static void RemoveAreaCycleButton()
        {
            if (_areaCycleButtonObject == null)
            {
                return;
            }
            GameObject oldButton = _areaCycleButtonObject;
            _areaCycleButtonObject = null;
            UnityEngine.Object.Destroy(oldButton);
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
            catch (Exception ex)
            {
                ObjectsPreviewPlugin.LogDebug("Unable to resolve the current raid map: " + ex.Message);
                return null;
            }
        }

        private static object GetMapScreen()
        {
            if (!Plugins.TryGetValue(PluginId, out BepInEx.PluginInfo info) || info.Instance == null)
            {
                return null;
            }

            FieldInfo mapField = AccessTools.Field(info.Instance.GetType(), "Map");
            return mapField != null ? mapField.GetValue(info.Instance) : null;
        }

        private static bool IsMapScreenShowing(object mapScreen)
        {
            if (mapScreen == null)
            {
                return false;
            }

            PropertyInfo showingProperty = AccessTools.Property(mapScreen.GetType(), "IsShowingMapScreen");
            return showingProperty != null && (bool)showingProperty.GetValue(mapScreen, null);
        }

        private static bool TrySwitchToMapTab()
        {
            InventoryScreen[] inventoryScreens = Resources.FindObjectsOfTypeAll<InventoryScreen>();
            for (int i = 0; i < inventoryScreens.Length; i++)
            {
                InventoryScreen candidate = inventoryScreens[i];
                if (candidate != null &&
                    candidate.gameObject != null &&
                    candidate.gameObject.activeInHierarchy)
                {
                    if (TrySwitchToMapTab(candidate))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private static bool TrySwitchToMapTab(InventoryScreen activeScreen)
        {
            return TrySwitchToInventoryTab(activeScreen, EInventoryTab.Map);
        }

        private static bool TrySwitchToInventoryTab(
            InventoryScreen activeScreen,
            EInventoryTab targetTabId)
        {
            if (activeScreen == null)
            {
                return false;
            }

            var tabsField = RuntimeApi.Member(typeof(InventoryScreen), "_tabs");
            var dictionaryField = RuntimeApi.Member(typeof(InventoryScreen), "_tabDictionary");
            object tabs = tabsField != null ? tabsField.GetValue(activeScreen) : null;
            object dictionary = dictionaryField != null ? dictionaryField.GetValue(activeScreen) : null;
            if (tabs == null || dictionary == null)
            {
                return false;
            }

            object targetTab = null;
            var nonGenericDictionary = dictionary as IDictionary;
            if (nonGenericDictionary != null)
            {
                targetTab = nonGenericDictionary[targetTabId];
            }
            else
            {
                PropertyInfo itemProperty = AccessTools.Property(dictionary.GetType(), "Item");
                targetTab = itemProperty != null
                    ? itemProperty.GetValue(dictionary, new object[] { targetTabId })
                    : null;
            }

            if (targetTab == null)
            {
                return false;
            }

            return TrySelectInitializedTab(tabs, targetTab);
        }

        internal static bool TrySelectInitializedTab(object tabs, object targetTab)
        {
            if (tabs == null || targetTab == null)
            {
                return false;
            }

            Type tabType = AccessTools.TypeByName("Tab");
            if (tabType == null)
            {
                return false;
            }

            var selectedTabField = RuntimeApi.Member(tabs.GetType(), "_selectedTab");
            var changingSelectionField = RuntimeApi.Member(tabs.GetType(), "_isChangingSelection");
            var tabSelectedField = RuntimeApi.Member(tabType, "_selected");
            var controllerField = RuntimeApi.Member(tabType, "Controller");

            object selectedTab = selectedTabField != null
                ? selectedTabField.GetValue(tabs)
                : null;
            bool isChangingSelection = changingSelectionField != null &&
                (bool)changingSelectionField.GetValue(tabs);
            bool selectedTabIsShown = selectedTab != null &&
                tabSelectedField != null &&
                (bool)tabSelectedField.GetValue(selectedTab);
            bool targetControllerIsReady = controllerField != null &&
                controllerField.GetValue(targetTab) != null;

            // InventoryScreen initializes its tabs over multiple frames. Switching before the
            // initial tab is fully shown lets its delayed Gear.Show race with Map.Show, leaving
            // both controllers visible. Wait until that initialization has settled first.
            if (isChangingSelection || !selectedTabIsShown || !targetControllerIsReady)
            {
                return false;
            }

            if (ReferenceEquals(selectedTab, targetTab))
            {
                return true;
            }

            // Call the tab controller's navigation entry point directly. This is the method
            // used after a genuine click; it awaits TryHide() before selecting the new tab.
            MethodInfo selectionChanged = AccessTools.Method(
                tabs.GetType(),
                "SelectionChangedHandler",
                new[] { tabType, typeof(bool) });
            if (selectionChanged == null)
            {
                return false;
            }

            selectionChanged.Invoke(tabs, new[] { targetTab, (object)true });
            return true;
        }

        private static Task<bool> TryCloseTraderScreenToRoot()
        {
            return TryCloseScreenToRoot(EEftScreenType.Trader, EEftScreenType.Traders);
        }

        internal static Task<bool> TryCloseScreenToRoot(params EEftScreenType[] screenTypes)
        {
            try
            {
                EftScreenManager manager = EftScreenManager.Instance;
                IBaseScreenController<EEftScreenType> current = manager != null
                    ? manager.CurrentBaseScreenController
                    : null;
                if (current == null || screenTypes == null)
                {
                    return null;
                }

                for (int i = 0; i < screenTypes.Length; i++)
                {
                    if (current.ScreenType == screenTypes[i])
                    {
                        return manager.TryReturnToRootScreen();
                    }
                }
            }
            catch (Exception ex)
            {
                ObjectsPreviewPlugin.LogWarning("Unable to close the current screen before navigation: " + ex);
            }

            return null;
        }

        private static bool TryRequestInventoryScreen()
        {
            return TryRequestMenuScreen(EMenuType.Player);
        }

        internal static bool TryRequestMenuScreen(EMenuType menuType)
        {
            try
            {
                MenuTaskBar[] taskBars = Resources.FindObjectsOfTypeAll<MenuTaskBar>();
                for (int i = 0; i < taskBars.Length; i++)
                {
                    MenuTaskBar taskBar = taskBars[i];
                    if (taskBar == null ||
                        taskBar.gameObject == null ||
                        !taskBar.gameObject.activeInHierarchy)
                    {
                        continue;
                    }

                    // This delegate is the task bar's actual top-level navigation request.
                    // Calling it directly avoids manufacturing a UI click or toggle change.
#if IL2CPP
                    var pressed = taskBar.OnTaskBarButtonPressedField;
#else
                    var pressedField = RuntimeApi.Member(typeof(MenuTaskBar), "OnTaskBarButtonPressed");
                    var pressed = pressedField != null
                        ? pressedField.GetValue(taskBar) as Action<EMenuType, bool>
                        : null;
#endif
                    if (pressed != null)
                    {
                        pressed.Invoke(menuType, true);
                        ObjectsPreviewPlugin.LogDebug("Requested menu screen through the task-bar navigation event: " + menuType);
                        return true;
                    }

                    // Compatibility fallback for versions where the private navigation
                    // delegate has changed but the original task-bar toggle still exists.
#if IL2CPP
                    taskBar._toggleButtons.TryGetValue(menuType, out var toggle);
#else
                    var togglesField = RuntimeApi.Member(typeof(MenuTaskBar), "_toggleButtons");
                    object toggles = togglesField != null ? togglesField.GetValue(taskBar) : null;
                    var dictionary = toggles as IDictionary;
                    object toggleObject = dictionary != null ? dictionary[menuType] : null;
                    var toggle = toggleObject as UnityEngine.UI.Toggle;
#endif
                    if (toggle != null && !toggle.isOn)
                    {
                        toggle.isOn = true;
                        ObjectsPreviewPlugin.LogDebug("Requested menu screen through the task-bar toggle fallback: " + menuType);
                        return true;
                    }
                }
            }
            catch (Exception ex)
            {
                ObjectsPreviewPlugin.LogWarning("Unable to request a screen from MenuTaskBar: " + ex);
            }

            ObjectsPreviewPlugin.LogWarning("No active MenuTaskBar navigation action was found for " + menuType + ".");
            return false;
        }

        internal static void CaptureReturnDestination(Quest quest)
        {
            RemoveReturnButton();
            _returnDestination = ReturnDestination.None;
            _returnQuest = quest;
            _returnTrader = null;
            _returnInProgress = false;

            TraderScreensGroup[] traderScreens = Resources.FindObjectsOfTypeAll<TraderScreensGroup>();
            for (int i = 0; i < traderScreens.Length; i++)
            {
                TraderScreensGroup candidate = traderScreens[i];
                if (candidate != null &&
                    candidate.gameObject != null &&
                    candidate.gameObject.activeInHierarchy &&
                    candidate._questsScreen != null &&
                    candidate._questsScreen.gameObject.activeInHierarchy)
                {
                    _returnDestination = ReturnDestination.TraderTasks;
                    _returnTrader = candidate.Trader;
                    return;
                }
            }

            InventoryScreen[] inventoryScreens = Resources.FindObjectsOfTypeAll<InventoryScreen>();
            for (int i = 0; i < inventoryScreens.Length; i++)
            {
                InventoryScreen candidate = inventoryScreens[i];
                if (candidate != null &&
                    candidate.gameObject != null &&
                    candidate.gameObject.activeInHierarchy &&
                    candidate._tasksScreen != null &&
                    candidate._tasksScreen.gameObject.activeInHierarchy)
                {
                    _returnDestination = ReturnDestination.PlayerTasks;
                    return;
                }
            }
        }

        private static void EnsureReturnButton()
        {
            if (_returnDestination == ReturnDestination.None || _returnButtonObject != null)
            {
                return;
            }

            InventoryScreen screen = FindActiveInventoryScreen();
            DefaultUIButton source = screen != null ? screen._backButton : null;
            if (source == null || source.transform.parent == null)
            {
                ObjectsPreviewPlugin.LogWarning("Unable to create the map return button: InventoryScreen back button was not found.");
                return;
            }

            try
            {
                GameObject clone = UnityEngine.Object.Instantiate(
                    source.gameObject,
                    source.transform.parent,
                    false);
                clone.name = "ObjectsPreview.ReturnToQuest";

                DefaultUIButton button = clone.GetComponent<DefaultUIButton>();
                if (button == null)
                {
                    UnityEngine.Object.Destroy(clone);
                    return;
                }

                button.OnClick.RemoveAllListeners();
                button.SetRawText("返回任务", source.HeaderSize > 0 ? source.HeaderSize : 24);
                button.SetTooltips("返回刚才查看的任务", string.Empty);
                button.OnClick.AddListener(ReturnToCapturedQuest);

                RectTransform sourceRect = source.transform as RectTransform;
                RectTransform returnRect = clone.transform as RectTransform;
                if (sourceRect != null && returnRect != null)
                {
                    float offset = Mathf.Max(150f, sourceRect.rect.width + 24f);
                    returnRect.anchoredPosition = sourceRect.anchoredPosition + new Vector2(-offset, 0f);
                }

                clone.AddComponent<MapReturnButtonLifetime>();
                clone.SetActive(true);
                CacheReturnButtonTabState(screen);
                _returnButtonObject = clone;
            }
            catch (Exception ex)
            {
                ObjectsPreviewPlugin.LogWarning("Unable to create the map return button: " + ex);
            }
        }

        internal static void EnsureExternalReturnButton(
            DefaultUIButton source,
            GameObject destinationRoot)
        {
            if (_returnDestination == ReturnDestination.None || source == null ||
                source.transform.parent == null || destinationRoot == null)
            {
                return;
            }
            RemoveReturnButton();
            try
            {
                GameObject clone = UnityEngine.Object.Instantiate(
                    source.gameObject,
                    source.transform.parent,
                    false);
                clone.name = "ObjectsPreview.ReturnToQuest.External";
                DefaultUIButton button = clone.GetComponent<DefaultUIButton>();
                if (button == null)
                {
                    UnityEngine.Object.Destroy(clone);
                    return;
                }
                button.OnClick.RemoveAllListeners();
                button.SetRawText("返回任务", source.HeaderSize > 0 ? source.HeaderSize : 24);
                button.SetTooltips("返回刚才查看的任务", string.Empty);
                button.OnClick.AddListener(ReturnToCapturedQuest);

                RectTransform sourceRect = source.transform as RectTransform;
                RectTransform returnRect = clone.transform as RectTransform;
                if (sourceRect != null && returnRect != null)
                {
                    float offset = Mathf.Max(150f, sourceRect.rect.width + 24f);
                    returnRect.anchoredPosition =
                        sourceRect.anchoredPosition + new Vector2(-offset, 0f);
                }
                clone.AddComponent<ExternalReturnButtonLifetime>().Configure(destinationRoot);
                clone.SetActive(true);
                _returnButtonObject = clone;
            }
            catch (Exception ex)
            {
                ObjectsPreviewPlugin.LogWarning(
                    "Unable to create the external return button: " + ex);
            }
        }

        internal static void ReturnToCapturedQuest()
        {
            if (_returnInProgress || _returnDestination == ReturnDestination.None || ObjectsPreviewPlugin.Instance == null)
            {
                return;
            }

            _returnInProgress = true;
            RemoveReturnButton();
            ObjectsPreviewPlugin.Instance.StartCoroutine(ReturnToCapturedQuestCoroutine());
        }

        private static IEnumerator ReturnToCapturedQuestCoroutine()
        {
            ReturnDestination destination = _returnDestination;
            Quest quest = _returnQuest;
            Trader trader = _returnTrader;
            bool taskPageOpened = false;

            if (destination == ReturnDestination.PlayerTasks)
            {
                if (FindActiveInventoryScreen() == null)
                {
                    Task<bool> targetScreenClose = TryCloseScreenToRoot(
                        EEftScreenType.Hideout,
                        EEftScreenType.Trader,
                        EEftScreenType.Traders);
                    if (targetScreenClose != null)
                    {
                        for (int frame = 0; frame < 90 && !targetScreenClose.IsCompleted; frame++)
                        {
                            yield return null;
                        }
                    }
                    TryRequestMenuScreen(EMenuType.Player);
                }

                for (int frame = 0; frame < 120; frame++)
                {
                    InventoryScreen screen = FindActiveInventoryScreen();
                    if (screen != null && TrySwitchToInventoryTab(screen, QuestTab))
                    {
                        taskPageOpened = true;
                        break;
                    }

                    yield return null;
                }

                if (taskPageOpened && quest != null)
                {
                    for (int frame = 0; frame < 90; frame++)
                    {
                        if (TryRestorePlayerQuest(quest))
                        {
                            break;
                        }

                        yield return null;
                    }
                }
            }
            else if (destination == ReturnDestination.TraderTasks)
            {
                // Close the inventory/map screen back to the root first; otherwise the
                // trader screen opens with the map screen as its previous screen and the
                // trader screen's own back button would return to the map instead of the
                // main menu.
                Task<bool> mapScreenClose = TryCloseScreenToRoot(
                    EEftScreenType.Inventory,
                    EEftScreenType.Hideout,
                    EEftScreenType.Trader,
                    EEftScreenType.Traders);
                if (mapScreenClose != null)
                {
                    for (int frame = 0; frame < 90 && !mapScreenClose.IsCompleted; frame++)
                    {
                        yield return null;
                    }
                }

                if (TryRequestMenuScreen(EMenuType.Trade))
                {
                    TraderScreensGroup traderScreen = null;
                    bool traderPrepared = false;
                    for (int frame = 0; frame < 150; frame++)
                    {
                        traderScreen = FindActiveTraderScreen();
                        if (traderScreen != null)
                        {
                            if (!traderPrepared)
                            {
                                if (trader != null && !ReferenceEquals(traderScreen.Trader, trader))
                                {
                                    traderScreen.SelectTrader(trader);
                                }

                                traderPrepared = true;
                            }

                            var tabsField = RuntimeApi.Member(typeof(TraderScreensGroup), "_tabsHeader");
                            object tabs = tabsField != null ? tabsField.GetValue(traderScreen) : null;
                            if (TrySelectInitializedTab(tabs, traderScreen._tasksTab))
                            {
                                taskPageOpened = true;
                                break;
                            }
                        }

                        yield return null;
                    }

                    if (taskPageOpened && quest != null)
                    {
                        for (int frame = 0; frame < 120; frame++)
                        {
                            if (TryRestoreTraderQuest(traderScreen, quest))
                            {
                                break;
                            }

                            yield return null;
                        }
                    }
                }
            }

            if (!taskPageOpened)
            {
                ObjectsPreviewPlugin.LogWarning("Unable to return from Dynamic Maps to the captured task page.");
            }

            ClearReturnSession();
        }

        internal static InventoryScreen FindActiveInventoryScreen()
        {
            InventoryScreen[] screens = Resources.FindObjectsOfTypeAll<InventoryScreen>();
            for (int i = 0; i < screens.Length; i++)
            {
                InventoryScreen screen = screens[i];
                if (screen != null && screen.gameObject != null && screen.gameObject.activeInHierarchy)
                {
                    return screen;
                }
            }

            return null;
        }

        internal static TraderScreensGroup FindActiveTraderScreen()
        {
            TraderScreensGroup[] screens = Resources.FindObjectsOfTypeAll<TraderScreensGroup>();
            for (int i = 0; i < screens.Length; i++)
            {
                TraderScreensGroup screen = screens[i];
                if (screen != null && screen.gameObject != null && screen.gameObject.activeInHierarchy)
                {
                    return screen;
                }
            }

            return null;
        }

        private static bool TryRestoreTraderQuest(TraderScreensGroup traderScreen, Quest quest)
        {
            if (traderScreen == null || quest == null || traderScreen._questsScreen == null ||
                !traderScreen._questsScreen.gameObject.activeInHierarchy)
            {
                return false;
            }

            QuestListItem[] items = Resources.FindObjectsOfTypeAll<QuestListItem>();
            for (int i = 0; i < items.Length; i++)
            {
                QuestListItem item = items[i];
                if (item != null && item.gameObject.activeInHierarchy &&
                    item.transform.IsChildOf(traderScreen.transform) &&
                    item.Quest != null && string.Equals(item.Quest.Id, quest.Id, StringComparison.Ordinal))
                {
                    traderScreen._questsScreen._questsListView.OnQuestSelected(item);
                    return true;
                }
            }

            return false;
        }

        private static bool TryRestorePlayerQuest(Quest quest)
        {
            NotesTask[] tasks = Resources.FindObjectsOfTypeAll<NotesTask>();
            var questField = RuntimeApi.Member(typeof(NotesTask), "_quest");
            for (int i = 0; i < tasks.Length; i++)
            {
                NotesTask task = tasks[i];
                Quest taskQuest = task != null && questField != null
                    ? questField.GetValue(task) as Quest
                    : null;
                if (task != null && task.gameObject.activeInHierarchy && taskQuest != null &&
                    string.Equals(taskQuest.Id, quest.Id, StringComparison.Ordinal))
                {
                    task.OpenTask();
                    return true;
                }
            }

            return false;
        }

        private static void CacheReturnButtonTabState(InventoryScreen screen)
        {
            _returnButtonTabs = null;
            _returnButtonMapTab = null;
            _returnButtonSelectedTabField = null;
            if (screen == null)
            {
                return;
            }

            try
            {
                var tabsField = RuntimeApi.Member(typeof(InventoryScreen), "_tabs");
                var dictionaryField = RuntimeApi.Member(typeof(InventoryScreen), "_tabDictionary");
                _returnButtonTabs = tabsField != null ? tabsField.GetValue(screen) : null;
#if IL2CPP
                if (screen._tabDictionary.TryGetValue(EInventoryTab.Map, out var mapTab))
                    _returnButtonMapTab = mapTab;
#else
                var dictionary = dictionaryField != null
                    ? dictionaryField.GetValue(screen) as IDictionary
                    : null;
                if (dictionary != null && dictionary.Contains(EInventoryTab.Map))
                {
                    _returnButtonMapTab = dictionary[EInventoryTab.Map];
                }

#endif
                _returnButtonSelectedTabField = _returnButtonTabs != null
                    ? RuntimeApi.Member(_returnButtonTabs.GetType(), "_selectedTab")
                    : null;
            }
            catch (Exception ex)
            {
                ObjectsPreviewPlugin.LogDebug("Unable to cache the map tab state for the return button: " + ex.Message);
            }
        }

        internal static bool IsReturnButtonValid(GameObject buttonObject)
        {
            if (buttonObject == null ||
                !ReferenceEquals(_returnButtonObject, buttonObject) ||
                _returnDestination == ReturnDestination.None ||
                _returnInProgress)
            {
                return false;
            }

            // This runs every frame while the button is visible. It must stay cheap:
            // the button lives inside the inventory screen hierarchy, so comparing the
            // cached map tab with the cached tab group is enough. Do NOT reintroduce
            // Resources.FindObjectsOfTypeAll here; it scans the whole raid scene and
            // stalls the map screen.
            if (_returnButtonTabs == null || _returnButtonMapTab == null || _returnButtonSelectedTabField == null)
            {
                return true;
            }

            try
            {
                return ReferenceEquals(
                    _returnButtonSelectedTabField.GetValue(_returnButtonTabs),
                    _returnButtonMapTab);
            }
            catch (Exception)
            {
                return true;
            }
        }

        internal static void NotifyReturnButtonDestroyed(GameObject buttonObject)
        {
            if (ReferenceEquals(_returnButtonObject, buttonObject))
            {
                _returnButtonObject = null;
            }
        }

        private static void RemoveReturnButton()
        {
            _returnButtonTabs = null;
            _returnButtonMapTab = null;
            _returnButtonSelectedTabField = null;
            if (_returnButtonObject != null)
            {
                GameObject oldButton = _returnButtonObject;
                _returnButtonObject = null;
                UnityEngine.Object.Destroy(oldButton);
            }
        }

        private static void ClearReturnSession()
        {
            TryRemoveTemporaryMarker();
            TryRemoveTemporaryAreaOverlay();
            RemoveReturnButton();
            _returnDestination = ReturnDestination.None;
            _returnQuest = null;
            _returnTrader = null;
            _returnInProgress = false;
        }

        private static object GetMapView(object mapScreen)
        {
            PropertyInfo mapViewProperty = AccessTools.Property(mapScreen.GetType(), "MapView");
            return mapViewProperty != null ? mapViewProperty.GetValue(mapScreen, null) : null;
        }

        private static bool TrySelectMap(
            object mapScreen,
            object mapView,
            IList<string> mapInternalNames)
        {
            if (mapInternalNames == null || mapInternalNames.Count == 0)
            {
                return false;
            }

            PropertyInfo currentMapProperty = AccessTools.Property(mapView.GetType(), "CurrentMapDef");
            object currentMap = currentMapProperty != null ? currentMapProperty.GetValue(mapView, null) : null;
            if (MapMatches(currentMap, mapInternalNames))
            {
                return true;
            }

            FieldInfo dropdownField = AccessTools.Field(mapScreen.GetType(), "_mapSelectDropdown");
            object dropdown = dropdownField != null ? dropdownField.GetValue(mapScreen) : null;
            MethodInfo getMapDefs = dropdown != null ? AccessTools.Method(dropdown.GetType(), "GetMapDefs") : null;
            IEnumerable mapDefs = getMapDefs != null ? getMapDefs.Invoke(dropdown, null) as IEnumerable : null;
            if (mapDefs == null)
            {
                return false;
            }

            foreach (object mapDef in mapDefs)
            {
                if (!MapMatches(mapDef, mapInternalNames))
                {
                    continue;
                }

                MethodInfo changeMap = AccessTools.Method(mapScreen.GetType(), "ChangeMap");
                changeMap?.Invoke(mapScreen, new[] { mapDef });
                return changeMap != null;
            }

            return false;
        }

        private static bool MapMatches(object mapDef, IList<string> mapInternalNames)
        {
            if (mapDef == null)
            {
                return false;
            }

            PropertyInfo namesProperty = AccessTools.Property(mapDef.GetType(), "MapInternalNames");
            IEnumerable names = namesProperty != null ? namesProperty.GetValue(mapDef, null) as IEnumerable : null;
            if (names == null)
            {
                return false;
            }

            foreach (object value in names)
            {
                string mapName = value as string;
                for (int i = 0; i < mapInternalNames.Count; i++)
                {
                    if (string.Equals(mapName, mapInternalNames[i], StringComparison.OrdinalIgnoreCase))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private sealed class MapReturnButtonLifetime : MonoBehaviour
        {
#if IL2CPP
            public MapReturnButtonLifetime(System.IntPtr pointer) : base(pointer) { }
#endif
            private void Update()
            {
                if (!IsReturnButtonValid(gameObject))
                {
                    UnityEngine.Object.Destroy(gameObject);
                }
            }

            private void OnDestroy()
            {
                NotifyReturnButtonDestroyed(gameObject);
            }
        }

        private sealed class AreaCycleButtonLifetime : MonoBehaviour
        {
#if IL2CPP
            public AreaCycleButtonLifetime(System.IntPtr pointer) : base(pointer) { }
#endif
            private void Update()
            {
                if (!ReferenceEquals(_areaCycleButtonObject, gameObject) ||
                    _activeAreaOverlaySession == null)
                {
                    UnityEngine.Object.Destroy(gameObject);
                }
            }

            private void OnDestroy()
            {
                if (ReferenceEquals(_areaCycleButtonObject, gameObject))
                {
                    _areaCycleButtonObject = null;
                }
            }
        }

        private sealed class ExternalReturnButtonLifetime : MonoBehaviour
        {
#if IL2CPP
            public ExternalReturnButtonLifetime(System.IntPtr pointer) : base(pointer) { }
#endif
            private GameObject _destinationRoot;

            internal void Configure(GameObject destinationRoot)
            {
                _destinationRoot = destinationRoot;
            }

            private void Update()
            {
                if (_destinationRoot == null || !_destinationRoot.activeInHierarchy ||
                    _returnDestination == ReturnDestination.None)
                {
                    UnityEngine.Object.Destroy(gameObject);
                }
            }

            private void OnDestroy()
            {
                NotifyReturnButtonDestroyed(gameObject);
            }
        }

        private sealed class DynamicMapAreaOverlaySession : MonoBehaviour
        {
#if IL2CPP
            public DynamicMapAreaOverlaySession(System.IntPtr pointer) : base(pointer) { }
#endif
            private object _mapView;
            private ObjectiveAreaPreview _initialArea;
            private readonly List<ObjectiveAreaPreview> _areas =
                new List<ObjectiveAreaPreview>();
            private object _lastMapDefinition;
            private GameObject _lastMarkerContainer;
            private ObjectiveAreaPreview _lastArea;
            private bool _firstRefresh = true;

            internal bool HasMultipleAreas => _areas.Count > 1;
            internal bool IsArtillery => _initialArea != null && _initialArea.Kind == ObjectiveAreaKind.Artillery;

            internal void Configure(
                object mapView,
                ObjectiveAreaPreview initialArea,
                IList<ObjectiveAreaPreview> areas)
            {
                _mapView = mapView;
                _initialArea = initialArea;
                if (areas != null)
                {
                    for (int i = 0; i < areas.Count; i++)
                    {
                        if (areas[i] != null)
                        {
                            _areas.Add(areas[i]);
                        }
                    }
                }
                if (_areas.Count == 0 && initialArea != null)
                {
                    _areas.Add(initialArea);
                }
                RefreshOverlay();
            }

            internal bool TryCycleArea()
            {
                if (_mapView == null || _areas.Count < 2)
                {
                    return false;
                }

                object mapScreen = GetMapScreen();
                object currentMap = AccessTools.Property(_mapView.GetType(), "CurrentMapDef")
                    ?.GetValue(_mapView, null);
                int currentIndex = -1;
                for (int i = 0; i < _areas.Count; i++)
                {
                    ObjectiveAreaPreview candidate = _areas[i];
                    if (candidate != null && MapMatches(
                        currentMap,
                        new List<string> { candidate.MapInternalName }))
                    {
                        currentIndex = i;
                        break;
                    }
                }

                int nextIndex = (currentIndex + 1) % _areas.Count;
                ObjectiveAreaPreview nextArea = _areas[nextIndex];
                if (mapScreen == null || nextArea == null || !TrySelectMap(
                    mapScreen,
                    _mapView,
                    new List<string> { nextArea.MapInternalName }))
                {
                    return false;
                }

                // ChangeMap rebuilds the marker container. Invalidate the cheap
                // reference cache so the next frame redraws and centers the new area.
                _lastMapDefinition = null;
                _lastMarkerContainer = null;
                _lastArea = null;
                return true;
            }

            private void Update()
            {
                object mapScreen = GetMapScreen();
                if (_mapView == null || mapScreen == null || !IsMapScreenShowing(mapScreen))
                {
                    TryRemoveTemporaryAreaOverlay();
                    return;
                }
                RefreshOverlay();
            }

            private void RefreshOverlay()
            {
                if (_mapView == null)
                {
                    return;
                }
                object currentMap = AccessTools.Property(_mapView.GetType(), "CurrentMapDef")
                    ?.GetValue(_mapView, null);
                GameObject markerContainer = AccessTools.Property(
                    _mapView.GetType(),
                    "MapMarkerContainer")?.GetValue(_mapView, null) as GameObject;
                bool cachedRootValid = _lastArea == null
                    ? _temporaryAreaOverlay == null
                    : _temporaryAreaOverlay != null;
                if (!_firstRefresh && cachedRootValid &&
                    ReferenceEquals(currentMap, _lastMapDefinition) &&
                    ReferenceEquals(markerContainer, _lastMarkerContainer))
                {
                    return;
                }

                bool shouldCenter = _firstRefresh ||
                    !ReferenceEquals(currentMap, _lastMapDefinition);

                ObjectiveAreaPreview area = FindArea(currentMap);
                if (_firstRefresh && area == null)
                {
                    area = _initialArea;
                }

                _firstRefresh = false;
                _lastMapDefinition = currentMap;
                _lastMarkerContainer = markerContainer;
                _lastArea = area;
                RemoveTemporaryAreaOverlayRoot();
                if (area == null || markerContainer == null)
                {
                    return;
                }

                try
                {
                    AccessTools.Method(_mapView.GetType(), "SelectLevelByCoords")?.Invoke(
                        _mapView,
                        new object[] { area.MapCenter });
                }
                catch (Exception ex)
                {
                    ObjectsPreviewPlugin.LogDebug(
                        "Unable to select the artillery overlay floor: " + ex.Message);
                }
                RenderTemporaryAreaOverlay(_mapView, area);
                if (shouldCenter)
                {
                    CenterArea(area);
                }
                ObjectsPreviewPlugin.LogDebug(
                    "Refreshed area overlay for map " + area.MapInternalName + ".");
            }

            private void CenterArea(ObjectiveAreaPreview area)
            {
                try
                {
                    TryZoomToObjective(_mapView);
                    AccessTools.Method(_mapView.GetType(), "ShiftMapToCoordinate")?.Invoke(
                        _mapView,
                        new object[]
                        {
                            new Vector2(area.MapCenter.x, area.MapCenter.y),
                            0.25f,
                            false
                        });
                }
                catch (Exception ex)
                {
                    ObjectsPreviewPlugin.LogDebug(
                        "Unable to center the selected artillery map: " + ex.Message);
                }
            }

            private ObjectiveAreaPreview FindArea(object currentMap)
            {
                if (currentMap == null)
                {
                    return null;
                }
                for (int i = 0; i < _areas.Count; i++)
                {
                    ObjectiveAreaPreview candidate = _areas[i];
                    if (candidate != null && MapMatches(
                        currentMap,
                        new List<string> { candidate.MapInternalName }))
                    {
                        return candidate;
                    }
                }
                return null;
            }
        }

        private sealed class DynamicMapAreaOverlayLifetime : MonoBehaviour
        {
#if IL2CPP
            public DynamicMapAreaOverlayLifetime(System.IntPtr pointer) : base(pointer) { }
#endif
            private object _mapView;
            private EventInfo _levelSelectedEvent;
            private Action<int> _levelSelectedHandler;
            private int _targetLevel;

            internal void Configure(object mapView, int targetLevel)
            {
                _mapView = mapView;
                _targetLevel = targetLevel;
                _levelSelectedEvent = mapView != null
                    ? mapView.GetType().GetEvent(
                        "OnLevelSelected",
                        BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                    : null;
                if (_levelSelectedEvent != null)
                {
                    _levelSelectedHandler = HandleLevelSelected;
                    _levelSelectedEvent.AddEventHandler(_mapView, _levelSelectedHandler);
                }
                HandleLevelSelected(targetLevel);
            }

            private void HandleLevelSelected(int level)
            {
                if (gameObject != null)
                {
                    gameObject.SetActive(level == _targetLevel);
                }
            }

            private void OnDestroy()
            {
                if (_levelSelectedEvent != null && _mapView != null && _levelSelectedHandler != null)
                {
                    try
                    {
                        _levelSelectedEvent.RemoveEventHandler(_mapView, _levelSelectedHandler);
                    }
                    catch
                    {
                        // The Dynamic Maps view may already have been destroyed.
                    }
                }
                _mapView = null;
                _levelSelectedEvent = null;
                _levelSelectedHandler = null;
            }
        }

        private sealed class ResolvedPosition
        {
            internal ResolvedPosition(Vector3 mapPosition, string mapInternalName, bool isStatic)
            {
                MapPosition = mapPosition;
                MapInternalName = mapInternalName;
                IsStatic = isStatic;
            }

            internal Vector3 MapPosition { get; }

            internal string MapInternalName { get; }

            internal bool IsStatic { get; }
        }
    }
}
