#if DEBUG
using System;
using System.Reflection;
using EFT.Quests;
using ObjectsPreview.Conditions;
using ObjectsPreview.Models;
using ObjectsPreview.Integrations;
using ObjectsPreview.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ObjectsPreview
{
    // Explicit opt-in. Exercise native wrappers without opening a profile or editing quests.
    internal static class NativeSmoke
    {
        internal static void Run()
        {
            GameObject host = null;
            try
            {
                host = RuntimeApi.Create("ObjectsPreview.Test", typeof(RectTransform), typeof(Image));
                var input = host.AddComponent<ObjectiveCellInput>();
                Check(host.transform is RectTransform, "RectTransform");
                Check(input == host.GetComponent<ObjectiveCellInput>(), "component identity");
                Check(ExecuteEvents.CanHandleEvent<IPointerClickHandler>(host), "click handler");
                Check(ExecuteEvents.CanHandleEvent<IPointerEnterHandler>(host), "enter handler");
                Check(ExecuteEvents.CanHandleEvent<IPointerExitHandler>(host), "exit handler");

                const string itemId = "68dbc04cd700686fbf0d77bd";
                var item = new ConditionCompletableItem { target = itemId };
                var held = new ConditionHasItem { target = new[] { itemId } };
                var trigger = new ConditionLocationTrigger { target = "location_trigger" };
                var destroy = new ConditionSearchAndDestroy { target = new[] { "a", "b" } };
                var beacon = new ConditionPlaceBeacon { zoneIds = new[] { "x", "y" } };
                var root = new ConditionCounterCreator
                {
                    VisibilityConditions = new Condition[] { item, held, trigger, destroy, beacon }
                };
                var children = root.VisibilityConditions;
                Check(children[0] is ConditionCompletableItem, "polymorphic condition");
                for (int index = 0; index < 2; ++index)
                {
                    var model = ObjectiveClassifier.Classify(null, children[index]);
                    Check(model.Kind == ObjectivePreviewKind.Item && model.ItemTemplateIds.Contains(itemId),
                        children[index].GetType().Name);
                }
                Check(SpatialObjectiveResolver.GetZoneIds(children[2]).Contains("location_trigger"), "trigger");
                Check(SpatialObjectiveResolver.GetZoneIds(children[3]).Count == 2, "multiple targets");
                Check(SpatialObjectiveResolver.GetZoneIds(children[4]).Count == 2, "multiple beacon zones");
                Check(CombatPortraitProvider.TryGetPortrait(
                    new CombatObjectivePreview { Target = "AnyPmc" }, "smoke", out var portrait, out _) &&
                    portrait != null, "portrait texture");
                Check(CombatPortraitProvider.GetDisplayName("AnyPmc") == "PMC", "portrait manifest");
                Check(StaticObjectiveLocationProvider.TryGetLocationsByZoneIds(
                    new[] { "E9_sniper" }, out var points) && points.Count > 0, "offline coordinates");
                var row = RuntimeApi.Create("TestRow", typeof(RectTransform));
                row.transform.SetParent(host.transform, false);
                row.SetActive(false);
                var view = row.AddComponent<EFT.UI.QuestObjectiveView>();
                var icon = RuntimeApi.Create("Icon", typeof(RectTransform), typeof(Image));
                icon.transform.SetParent(row.transform, false);
                view._icon = icon.GetComponent<Image>();
                ObjectivePreviewController.AttachOrRefresh(view, null, trigger, null, null);
                var slot = row.transform.Find("ObjectsPreview.PreviewHost");
                Check(slot != null && slot.gameObject.activeSelf, "preview visible");
                ObjectivePreviewController.AttachOrRefresh(view, null, destroy, null, null);
                Check(row.transform.Find("ObjectsPreview.PreviewHost") == slot, "host reuse");
                ObjectivePreviewController.Release(view);
                Check(!slot.gameObject.activeSelf, "release");
                ObjectivePreviewController.RefreshAll();
                Check(!slot.gameObject.activeSelf, "closed row stays released after refresh");
                ObjectivePreviewController.AttachOrRefresh(view, null, trigger, null, null);
                Check(slot.gameObject.activeSelf, "reopen pooled row");
                ObjectivePreviewController.Release(view);
                CheckTooltipFrame(host);
                CheckMapController();
                ObjectsPreviewPlugin.LogInfo("Native smoke PASS");
            }
            catch (Exception ex)
            {
                ObjectsPreviewPlugin.LogError("Native smoke failed: " + ex);
            }
            finally
            {
                if (host != null) UnityEngine.Object.Destroy(host);
            }
        }

        private static void CheckTooltipFrame(GameObject host)
        {
            var canvas = host.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var frame = TooltipFrame.Create("Test.Frame", canvas);
            var panel = (RectTransform)frame.transform;
            TooltipFrame.Size(panel, canvas, 530f, 300f);
            var content = (RectTransform)RuntimeApi.Create("Test.Content", typeof(RectTransform)).transform;
            TooltipFrame.Clip(panel, content, 700f, 200f, 20f, 50f, 10f);
            var viewport = (RectTransform)content.parent;
            Check(viewport.GetComponent<RectMask2D>() != null &&
                Mathf.Abs(viewport.rect.width - 310f) < 0.01f &&
                Mathf.Abs(viewport.rect.height - 240f) < 0.01f, "clipped body");
            Check(!frame.GetComponent<CanvasGroup>().blocksRaycasts, "tooltip input passthrough");
        }

        // Exercise the installed map controller in isolation. No live screen,
        // player, map state or saved zoom is needed.
        private sealed class MapScreenProbe
        {
            public object _mainController;
            public MapScreenProbe MapView => this;
            public int SelectedLevel => 3;
        }

        private static void CheckMapController()
        {
            Type type = Type.GetType("DynamicMaps.UI.Components.MainMapController, DynamicMaps", false);
            if (type == null) return;
            const BindingFlags constructors = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
            object controller = Activator.CreateInstance(type, constructors, null, new object[] { false }, null);
            Type layer = type.Assembly.GetType("DynamicMaps.Data.MapLayerDef", true);
            Type textures = type.Assembly.GetType("DynamicMaps.Utils.TextureUtils", true);
            Check(DynamicMapsApi.Method(textures, "GetOrLoadMapSprite", new[] { layer }) != null,
                "layer sprite signature");
            Check(DynamicMapsApi.Method(DynamicMapsApi.QuestUtils, "CreateQuestMapMarkerDef",
                new[] { typeof(Vector3), typeof(string) }) != null, "marker signature");
            var screen = new MapScreenProbe { _mainController = controller };
            Check(DynamicMapsApi.Center(screen, screen, new Vector3(42f, -51f, 8f), 0.7f), "map center");
            object viewport = DynamicMapsApi.Field(type, "_viewport").GetValue(controller);
            object state = DynamicMapsApi.Read(controller, "State");
            var center = (Vector2)DynamicMapsApi.Field(state.GetType(), "Center").GetValue(state);
            Check(center == new Vector2(42f, -51f), "map axes");
            Check((int)DynamicMapsApi.Field(state.GetType(), "Level").GetValue(state) == 3, "map floor");
            Check((float)DynamicMapsApi.Read(viewport, "NormalizedZoom") >= 0.699f, "map zoom");
            Check(DynamicMapsApi.Center(screen, screen, Vector3.zero, 0.4f) &&
                (float)DynamicMapsApi.Read(viewport, "NormalizedZoom") >= 0.699f, "preserve closer zoom");
            ObjectsPreviewPlugin.LogInfo("Native smoke Dynamic Maps controller PASS");
        }

        private static void Check(bool success, string name)
        {
            if (!success) throw new InvalidOperationException(name);
        }
    }
}
#endif
