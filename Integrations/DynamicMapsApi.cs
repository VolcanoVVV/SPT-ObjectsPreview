using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace ObjectsPreview.Integrations
{
    // Optional dependency. All calls run on the UI thread. Cache misses too, since
    // an older plugin will never gain a newer method while its assembly is loaded.
    internal static class DynamicMapsApi
    {
        private const BindingFlags All = BindingFlags.Instance | BindingFlags.Static |
            BindingFlags.NonPublic | BindingFlags.Public;
        private static readonly Dictionary<(Type, string), PropertyInfo> Properties = new();
        private static readonly Dictionary<(Type, string), FieldInfo> Fields = new();
        private static readonly Dictionary<(Type, string), EventInfo> Events = new();
        private static readonly Dictionary<(Type, string, Type, Type, Type), MethodInfo> Methods = new();
        private static readonly Dictionary<string, Type> Types = new();
        private static ConditionalWeakTable<object, Snapshot> _definitions = new();

        private sealed class Snapshot
        {
            internal int Frame;
            internal List<object> Maps;
        }

        internal static void Reset()
        {
            _definitions = new ConditionalWeakTable<object, Snapshot>();
            Types.Clear();
            Properties.Clear();
            Fields.Clear();
            Events.Clear();
            Methods.Clear();
        }

        private static Type Utility(string name)
        {
            if (!Types.TryGetValue(name, out Type type))
                Types[name] = type = Type.GetType("DynamicMaps.Utils." + name + ", DynamicMaps", false);
            return type;
        }

        internal static Type QuestUtils => Utility("QuestUtils");

        private static T Find<T>(Type type, string name, Func<Type, string, T> lookup) where T : MemberInfo
        {
            for (; type != null; type = type.BaseType)
            {
                T member = lookup(type, name);
                if (member != null) return member;
            }
            return null;
        }

        internal static FieldInfo Field(Type type, string name)
        {
            if (!Fields.TryGetValue((type, name), out FieldInfo value))
                Fields[(type, name)] = value = Find(type, name, (t, n) => t.GetField(n, All | BindingFlags.DeclaredOnly));
            return value;
        }

        internal static PropertyInfo Property(Type type, string name)
        {
            if (!Properties.TryGetValue((type, name), out PropertyInfo value))
                Properties[(type, name)] = value = Find(type, name, (t, n) => t.GetProperty(n, All | BindingFlags.DeclaredOnly));
            return value;
        }

        internal static EventInfo Event(Type type, string name)
        {
            if (!Events.TryGetValue((type, name), out EventInfo value))
                Events[(type, name)] = value = type.GetEvent(name, All);
            return value;
        }

        // A name alone is used for unique methods. Overloads are keyed by each
        // argument type, in particular AddMapMarker(MapMarkerDef) vs (MapMarker).
        internal static MethodInfo Method(Type type, string name, Type[] signature = null)
        {
            if (type == null) return null;
            int count = signature?.Length ?? 0;
            if (signature != null && (count == 0 || count > 3))
                return type.GetMethod(name, All, null, signature, null);
            var key = (type, name, count > 0 ? signature[0] : null,
                count > 1 ? signature[1] : null, count > 2 ? signature[2] : null);
            if (!Methods.TryGetValue(key, out MethodInfo value))
                Methods[key] = value = signature == null ? Find(type, name, (t, n) => t.GetMethod(n, All | BindingFlags.DeclaredOnly)) :
                    type.GetMethod(name, All, null, signature, null);
            return value;
        }

#if IL2CPP
        internal static PropertyInfo NativeMember(Type type, string name) => Property(type, name);
#else
        internal static FieldInfo NativeMember(Type type, string name) => Field(type, name);
#endif

        internal static object Read(object source, string name) =>
            source == null ? null : Property(source.GetType(), name)?.GetValue(source, null);

        private static object ReadField(object source, string name) =>
            source == null ? null : Field(source.GetType(), name)?.GetValue(source);

        // Dropdowns belong to a screen. Never pin an obsolete screen or carry its
        // lazily enumerated definitions over to another screen or another frame.
        internal static IEnumerable Definitions(object screen, int frame)
        {
            object dropdown = ReadField(screen, "_mapSelectDropdown");
            if (dropdown == null) return null;
            Snapshot snapshot = _definitions.GetOrCreateValue(dropdown);
            if (snapshot.Maps != null && snapshot.Frame == frame) return snapshot.Maps;
            if (!(Method(dropdown.GetType(), "GetMapDefs")?.Invoke(dropdown, null) is IEnumerable source))
                return null;
            var maps = new List<object>();
            foreach (object definition in source) maps.Add(definition);
            snapshot.Frame = frame;
            return snapshot.Maps = maps;
        }

        internal static Sprite LoadLayer(object layer)
        {
            var signature = new[] { layer.GetType() };
            MethodInfo load = Method(Utility("TextureUtils"), "GetOrLoadMapSprite", signature)
                ?? Method(Utility("SvgUtils"), "GetOrLoadCachedSprite", signature);
            return load?.Invoke(null, new[] { layer }) as Sprite;
        }

        internal static object CreateMarker(Vector3 position, string name, string description)
        {
            const string factory = "CreateQuestMapMarkerDef";
            MethodInfo legacy = Method(QuestUtils, factory, new[] { typeof(Vector3), typeof(string), typeof(string) });
            if (legacy != null) return legacy.Invoke(null, new object[] { position, name, description });
            return Method(QuestUtils, factory, new[] { typeof(Vector3), typeof(string) })
                ?.Invoke(null, new object[] { position, name });
        }

        private static void ZoomLegacy(object mapView, float targetZoom)
        {
            try
            {
                Type viewType = mapView.GetType();
                PropertyInfo zoomMinProperty = Property(viewType, "ZoomMin");
                PropertyInfo zoomMaxProperty = Property(viewType, "ZoomMax");
                PropertyInfo zoomCurrentProperty = Property(viewType, "ZoomCurrent");
                MethodInfo setZoom = Method(viewType, "SetMapZoom");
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

                float target = zoomMin + targetZoom * (zoomMax - zoomMin);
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

        internal static bool Center(object screen, object view, Vector3 map, float targetZoom)
        {
            MethodInfo shift = Method(view.GetType(), "ShiftMapToCoordinate");
            if (shift != null)
            {
                ZoomLegacy(view, targetZoom);
                shift.Invoke(view, new object[] { new Vector2(map.x, map.y), 0.25f, false });
                return true;
            }

            // 1.4 owns position and floor on the controller. Center expects world
            // coordinates and may reset zoom, so restore the closer zoom afterwards.
            object controller = ReadField(screen, "_mainController");
            MethodInfo center = Method(controller?.GetType(), "Center");
            if (center == null || !ReferenceEquals(Read(screen, "MapView"), view)) return false;
            object viewport = ReadField(controller, "_viewport");
            // Controller.NormalizedZoom may expose a pending config value before Open.
            float previous = Read(viewport, "NormalizedZoom") is float zoom ? zoom : 0f;
            if (Read(view, "SelectedLevel") is int floor)
                Method(controller.GetType(), "ChangeLevel")?.Invoke(controller, new object[] { floor });
            center.Invoke(controller, new object[] { new Vector3(map.x, map.z, map.y), false });
            if (viewport != null && Read(viewport, "NormalizedZoom") is float current)
            {
                float desired = Math.Max(previous, targetZoom);
                if (current < desired)
                    Method(viewport.GetType(), "SetNormalizedZoom")?.Invoke(viewport, new object[] { desired });
            }
            return true;
        }
    }
}
