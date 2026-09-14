using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace ObjectsPreview.Integrations
{
    internal sealed class ObjectiveMapPreviewPoint
    {
        internal string MapInternalName;
        internal string Name;
        internal Vector3 MapPosition;
    }

    internal static class ExtractionPreviewProvider
    {
        // Only consume loaded map definitions; no navigation or changes to raid state.
        internal static List<ObjectiveMapPreviewPoint> Collect(
            IEnumerable definitions, IList<string> maps, IList<string> exits)
        {
            return CollectWithDescription(definitions, maps, exits, null);
        }

        internal static List<ObjectiveMapPreviewPoint> CollectWithDescription(
            IEnumerable definitions, IList<string> maps, IList<string> exits, string description)
        {
            var result = new List<ObjectiveMapPreviewPoint>();
            if (definitions == null || maps == null || maps.Count == 0)
            {
                return result;
            }
            var seenMaps = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (object definition in definitions)
            {
                IEnumerable names = Read(definition, "MapInternalNames") as IEnumerable;
                string matchedMap = null;
                if (names != null)
                {
                    foreach (object value in names)
                    {
                        string name = value as string;
                        for (int i = 0; i < maps.Count; i++)
                        {
                            if (!string.IsNullOrEmpty(name) && string.Equals(name, maps[i], StringComparison.OrdinalIgnoreCase))
                            {
                                matchedMap = name;
                                break;
                            }
                        }
                        if (matchedMap != null) break;
                    }
                }
                // Match the first definition selected by the existing layer resolver.
                if (matchedMap == null || !seenMaps.Add(CanonicalMap(matchedMap))) continue;
                IEnumerable markers = Read(definition, "StaticMarkers") as IEnumerable;
                if (markers == null) continue;
                foreach (object marker in markers)
                {
                    if (!string.Equals(Read(marker, "Category") as string, "Extract", StringComparison.OrdinalIgnoreCase)) continue;
                    string name = Read(marker, "Text") as string;
                    if (string.IsNullOrWhiteSpace(name) ||
                        (exits != null && exits.Count > 0 &&
                            !DynamicMapsBridge.AnyExitMatchesMarkerWithDescription(exits, name, description)) ||
                        !(Read(marker, "Position") is Vector3 position) || !IsFinite(position)) continue;
                    bool duplicate = result.Exists(p =>
                        string.Equals(CanonicalMap(p.MapInternalName), CanonicalMap(matchedMap), StringComparison.OrdinalIgnoreCase) &&
                        (p.MapPosition - position).sqrMagnitude < 0.01f);
                    if (!duplicate)
                    {
                        result.Add(new ObjectiveMapPreviewPoint { MapInternalName = matchedMap, Name = name, MapPosition = position });
                    }
                }
            }
            result.Sort((a, b) =>
            {
                int mapOrder = StringComparer.OrdinalIgnoreCase.Compare(a.MapInternalName, b.MapInternalName);
                return mapOrder != 0 ? mapOrder : StringComparer.OrdinalIgnoreCase.Compare(a.Name, b.Name);
            });
            return result;
        }

        private static string CanonicalMap(string map)
        {
            if (string.Equals(map, "Sandbox_high", StringComparison.OrdinalIgnoreCase)) return "Sandbox";
            if (string.Equals(map, "factory4_night", StringComparison.OrdinalIgnoreCase)) return "factory4_day";
            return map;
        }

        private static bool IsFinite(Vector3 point)
        {
            return !float.IsNaN(point.x) && !float.IsInfinity(point.x) &&
                !float.IsNaN(point.y) && !float.IsInfinity(point.y) &&
                !float.IsNaN(point.z) && !float.IsInfinity(point.z);
        }

        private static object Read(object source, string name)
        {
            return source?.GetType().GetProperty(name, BindingFlags.Public | BindingFlags.Instance)?.GetValue(source, null);
        }
    }
}
