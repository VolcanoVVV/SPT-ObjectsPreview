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
    internal sealed class DynamicMapPreviewLayer
    {
        internal Sprite Sprite;
        internal Vector2 ImageMin;
        internal Vector2 ImageMax;
        internal float CoordinateRotation;
        internal int Level;
        internal string DisplayName;
    }

    internal static partial class DynamicMapsBridge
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
                Type questUtils = DynamicMapsApi.QuestUtils;
                MethodInfo getPositions = questUtils != null
                    ? DynamicMapsApi.Method(questUtils, "GetPositionsForCondition")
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
            DynamicMapsApi.Reset();
            ObjectsPreviewPlugin.LogDebug("Dynamic Maps availability: " + IsAvailable);
        }

        internal static void Shutdown()
        {
            TryRemoveTemporaryMarker();
            TryRemoveTemporaryAreaOverlay();
            ClearReturnSession();
            DynamicMapsApi.Reset();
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
                DynamicMapsApi.Method(mapView.GetType(), "SelectLevelByCoords")?.Invoke(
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

                if (!DynamicMapsApi.Center(GetMapScreen(), mapView, mapPosition, FocusZoomNormalized))
                {
                    ObjectsPreviewPlugin.LogWarning(
                        "The installed Dynamic Maps version does not support automatic centering.");
                    return;
                }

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
    }
}
