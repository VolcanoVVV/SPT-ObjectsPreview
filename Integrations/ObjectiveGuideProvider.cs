using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json.Linq;
using ObjectsPreview.Models;

namespace ObjectsPreview.Integrations
{
    internal static class ObjectiveGuideProvider
    {
        private const string FileName = "objective_guides.jsonc";
        private static readonly Dictionary<string, List<ObjectiveGuideEntry>> ByQuest =
            new Dictionary<string, List<ObjectiveGuideEntry>>(StringComparer.OrdinalIgnoreCase);
        private static DateTime _lastWriteUtc = DateTime.MinValue;
        private static string _loadedPath;

        internal static void Apply(ObjectivePreviewModel model)
        {
            if (model == null || string.IsNullOrEmpty(model.QuestId))
            {
                return;
            }
            EnsureLoaded();
            if (!ByQuest.TryGetValue(model.QuestId, out List<ObjectiveGuideEntry> entries))
            {
                return;
            }

            ObjectiveGuideEntry fallback = null;
            ObjectiveGuideEntry match = null;
            for (int i = 0; i < entries.Count; i++)
            {
                ObjectiveGuideEntry entry = entries[i];
                if (!string.IsNullOrEmpty(entry.ConditionId) &&
                    string.Equals(entry.ConditionId, model.ConditionId, StringComparison.OrdinalIgnoreCase))
                {
                    match = entry;
                    break;
                }
                if (string.IsNullOrEmpty(entry.ConditionId) && fallback == null)
                {
                    fallback = entry;
                }
            }
            match = match ?? fallback;
            if (match == null)
            {
                return;
            }

            string guideText = BuildGuideText(match);
            if (string.IsNullOrEmpty(guideText))
            {
                return;
            }
            model.Description = match.ReplaceOriginal || string.IsNullOrWhiteSpace(model.Description)
                ? guideText
                : model.Description.TrimEnd() + "\n\n" + guideText;
        }

        private static string BuildGuideText(ObjectiveGuideEntry entry)
        {
            var lines = new List<string>();
            if (!string.IsNullOrWhiteSpace(entry.Title))
            {
                lines.Add("【" + entry.Title.Trim() + "】");
            }
            if (!string.IsNullOrWhiteSpace(entry.Description))
            {
                lines.Add(entry.Description.Trim());
            }
            if (entry.Steps.Count > 0)
            {
                lines.Add("操作步骤：");
                for (int i = 0; i < entry.Steps.Count; i++)
                {
                    lines.Add((i + 1) + ". " + entry.Steps[i]);
                }
            }
            return string.Join("\n", lines.ToArray());
        }

        private static void EnsureLoaded()
        {
            string directory = Path.GetDirectoryName(typeof(ObjectiveGuideProvider).Assembly.Location);
            string path = Path.Combine(Path.Combine(directory, "data"), FileName);
            DateTime writeUtc = File.Exists(path)
                ? File.GetLastWriteTimeUtc(path)
                : DateTime.MinValue;
            if (string.Equals(path, _loadedPath, StringComparison.OrdinalIgnoreCase) &&
                writeUtc == _lastWriteUtc)
            {
                return;
            }

            _loadedPath = path;
            _lastWriteUtc = writeUtc;
            ByQuest.Clear();
            if (!File.Exists(path))
            {
                ObjectsPreviewPlugin.LogWarning("Objective guide file was not found: " + path);
                return;
            }

            try
            {
                JObject root = JObject.Parse(File.ReadAllText(path));
                JArray guides = root["guides"] as JArray;
                if (guides == null)
                {
                    ObjectsPreviewPlugin.LogWarning("Objective guide file has no 'guides' array: " + path);
                    return;
                }
                for (int i = 0; i < guides.Count; i++)
                {
                    ReadEntry(guides[i] as JObject);
                }
                ObjectsPreviewPlugin.LogDebug(
                    "Loaded custom objective guides: quests=" + ByQuest.Count);
            }
            catch (Exception ex)
            {
                ObjectsPreviewPlugin.LogWarning("Unable to load objective guides: " + ex);
            }
        }

        private static void ReadEntry(JObject source)
        {
            if (source == null)
            {
                return;
            }
            string questId = Value(source, "questId", "QuestId");
            if (string.IsNullOrWhiteSpace(questId))
            {
                return;
            }

            var entry = new ObjectiveGuideEntry
            {
                QuestId = questId.Trim(),
                ConditionId = (Value(source, "conditionId", "ConditionId") ?? string.Empty).Trim(),
                Title = Value(source, "title", "Title") ?? string.Empty,
                Description = Value(source, "description", "Description") ?? string.Empty,
                ReplaceOriginal = source.Value<bool?>("replaceOriginal") ?? false
            };
            JArray steps = source["steps"] as JArray;
            if (steps != null)
            {
                for (int i = 0; i < steps.Count; i++)
                {
                    string step = steps[i] != null ? steps[i].ToString().Trim() : string.Empty;
                    if (!string.IsNullOrEmpty(step))
                    {
                        entry.Steps.Add(step);
                    }
                }
            }

            if (string.IsNullOrWhiteSpace(entry.Title) &&
                string.IsNullOrWhiteSpace(entry.Description) &&
                entry.Steps.Count == 0)
            {
                return;
            }
            if (!ByQuest.TryGetValue(entry.QuestId, out List<ObjectiveGuideEntry> entries))
            {
                entries = new List<ObjectiveGuideEntry>();
                ByQuest[entry.QuestId] = entries;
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

        private sealed class ObjectiveGuideEntry
        {
            internal string QuestId;
            internal string ConditionId;
            internal string Title;
            internal string Description;
            internal bool ReplaceOriginal;
            internal readonly List<string> Steps = new List<string>();
        }
    }
}
