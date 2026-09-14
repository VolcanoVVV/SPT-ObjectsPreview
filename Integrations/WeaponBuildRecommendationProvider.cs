using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json.Linq;
using ObjectsPreview.Models;

namespace ObjectsPreview.Integrations
{
    internal static class WeaponBuildRecommendationProvider
    {
        private const string FileName = "weapon_build_recommendations.jsonc";
        private static readonly Dictionary<string, List<WeaponBuildRecommendation>> ByQuest =
            new Dictionary<string, List<WeaponBuildRecommendation>>(StringComparer.OrdinalIgnoreCase);
        private static bool _loaded;

        internal static bool TryGet(
            string questId,
            string conditionId,
            IList<string> targetWeaponIds,
            IList<string> conditionRequiredParts,
            out WeaponBuildRecommendation recommendation)
        {
            EnsureLoaded();
            recommendation = null;
            if (string.IsNullOrEmpty(questId) || !ByQuest.TryGetValue(questId, out List<WeaponBuildRecommendation> entries))
            {
                return TryCreateFromCondition(
                    questId,
                    conditionId,
                    targetWeaponIds,
                    conditionRequiredParts,
                    out recommendation);
            }

            WeaponBuildRecommendation fallback = null;
            for (int i = 0; i < entries.Count; i++)
            {
                WeaponBuildRecommendation entry = entries[i];
                if (!string.IsNullOrEmpty(entry.ConditionId) &&
                    string.Equals(entry.ConditionId, conditionId, StringComparison.OrdinalIgnoreCase))
                {
                    recommendation = CloneForTarget(entry, targetWeaponIds);
                    return true;
                }
                if (string.IsNullOrEmpty(entry.ConditionId) && fallback == null)
                {
                    fallback = entry;
                }
            }

            if (fallback == null)
            {
                return TryCreateFromCondition(
                    questId,
                    conditionId,
                    targetWeaponIds,
                    conditionRequiredParts,
                    out recommendation);
            }
            recommendation = CloneForTarget(fallback, targetWeaponIds);
            return true;
        }

        private static bool TryCreateFromCondition(
            string questId,
            string conditionId,
            IList<string> targetWeaponIds,
            IList<string> requiredParts,
            out WeaponBuildRecommendation recommendation)
        {
            recommendation = null;
            if (targetWeaponIds == null || targetWeaponIds.Count == 0 ||
                requiredParts == null || requiredParts.Count == 0)
            {
                return false;
            }
            recommendation = new WeaponBuildRecommendation
            {
                QuestId = questId ?? string.Empty,
                ConditionId = conditionId ?? string.Empty,
                Name = "根据任务条件生成的推荐配装",
                WeaponTemplateId = targetWeaponIds[0]
            };
            for (int i = 0; i < requiredParts.Count; i++)
            {
                string id = requiredParts[i];
                if (!string.IsNullOrEmpty(id) &&
                    !recommendation.RequiredParts.Contains(id))
                {
                    recommendation.RequiredParts.Add(id);
                }
            }
            return recommendation.RequiredParts.Count > 0;
        }

        private static WeaponBuildRecommendation CloneForTarget(
            WeaponBuildRecommendation source,
            IList<string> targetWeaponIds)
        {
            var clone = new WeaponBuildRecommendation
            {
                QuestId = source.QuestId,
                ConditionId = source.ConditionId,
                Name = source.Name,
                WeaponTemplateId = source.WeaponTemplateId
            };
            clone.RequiredParts.AddRange(source.RequiredParts);
            if (string.IsNullOrEmpty(clone.WeaponTemplateId) && targetWeaponIds != null && targetWeaponIds.Count > 0)
            {
                clone.WeaponTemplateId = targetWeaponIds[0];
            }
            return clone;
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
                string directory = Path.GetDirectoryName(typeof(WeaponBuildRecommendationProvider).Assembly.Location);
                string path = Path.Combine(Path.Combine(directory, "data"), FileName);
                if (!File.Exists(path))
                {
                    ObjectsPreviewPlugin.LogWarning("Weapon build recommendations were not found: " + path);
                    return;
                }

                JObject root = JObject.Parse(File.ReadAllText(path));
                JArray builds = root["builds"] as JArray;
                if (builds != null)
                {
                    for (int i = 0; i < builds.Count; i++)
                    {
                        ReadEntry(builds[i] as JObject, null);
                    }
                }
                else
                {
                    // Compatibility with ExpandedTaskText's quest-id keyed data and
                    // a convenient compact format for small third-party quest packs.
                    foreach (JProperty property in root.Properties())
                    {
                        ReadEntry(property.Value as JObject, property.Name);
                    }
                }

                ObjectsPreviewPlugin.LogDebug("Loaded weapon build recommendations: quests=" + ByQuest.Count);
            }
            catch (Exception ex)
            {
                ObjectsPreviewPlugin.LogWarning("Unable to load weapon build recommendations: " + ex);
            }
        }

        private static void ReadEntry(JObject source, string keyedQuestId)
        {
            if (source == null)
            {
                return;
            }

            string questId = Value(source, "questId", "QuestId") ?? keyedQuestId;
            JArray parts = source["requiredParts"] as JArray ?? source["RequiredParts"] as JArray;
            if (string.IsNullOrEmpty(questId) || parts == null || parts.Count == 0)
            {
                return;
            }

            var entry = new WeaponBuildRecommendation
            {
                QuestId = questId,
                ConditionId = Value(source, "conditionId", "ConditionId") ?? string.Empty,
                Name = Value(source, "name", "Name", "QuestName") ?? string.Empty,
                WeaponTemplateId = Value(source, "weaponTemplateId", "WeaponTemplateId") ?? string.Empty
            };
            for (int i = 0; i < parts.Count; i++)
            {
                string id = parts[i] != null ? parts[i].ToString() : string.Empty;
                if (!string.IsNullOrEmpty(id))
                {
                    entry.RequiredParts.Add(id);
                }
            }

            if (!ByQuest.TryGetValue(questId, out List<WeaponBuildRecommendation> entries))
            {
                entries = new List<WeaponBuildRecommendation>();
                ByQuest[questId] = entries;
            }
            entries.Add(entry);
        }

        private static string Value(JObject source, params string[] names)
        {
            for (int i = 0; i < names.Length; i++)
            {
                JToken token = source[names[i]];
                if (token != null && token.Type != JTokenType.Null)
                {
                    return token.ToString();
                }
            }
            return null;
        }
    }
}
